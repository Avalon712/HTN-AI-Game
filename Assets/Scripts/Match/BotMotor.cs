using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UniHTN;

public sealed class BotMotor : MonoBehaviour
{
    public MatchSide Side;
    public BotRole Role;
    public int Slot;
    public const int MaxHp = 150;
    public int Hp = MaxHp;
    public bool Alive = true;
    public bool HasTarget;
    public bool LowHp;
    public bool AtGoal;
    public bool RouteDone;
    public bool BombCarrier;
    public bool CanPlant;
    public bool CanDefuse;
    public bool ShouldSmoke;
    public bool HasSmoke;
    public bool HasFrag;
    public bool HoldReady;
    public bool NeedRotate;

    public Vector3 Eye => transform.position + Vector3.up * 1.5f;

    readonly List<int> _path = new List<int>();
    BotMotor _target;
    Vector3 _destination;
    Vector3 _lookPoint;
    float _nextShot;
    float _plant;
    float _defuse;
    float _watch;
    float _retreatLeft;
    bool _retreating;
    int _currentNode = -1;
    Transform _bar;
    TextMesh _label;
    LineRenderer _tracer;
    float _tracerUntil;
    GameObject _smokeTemplate;
    GameObject _fragTemplate;
    NavMeshAgent _agent;
    int _goalNode = -1;
    float _stuck;
    float _angleSince;
    float _hurtTime = -10f;
    float _coverUntil;
    Vector3 _stuckPos;
    Vector3 _coverPoint;

    public BotMotor EngagedTarget => HasTarget ? _target : null;

    static readonly int[] AttackAEntry = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.LongSouth, LaneGraph.LongMid, LaneGraph.LongNorth, LaneGraph.APit, LaneGraph.ASite };
    static readonly int[] AttackASupport = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.LongSouth, LaneGraph.LongMid, LaneGraph.LongNorth, LaneGraph.Cat, LaneGraph.ASite };
    static readonly int[] AttackASniper = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.LongSouth, LaneGraph.LongMid };
    static readonly int[] AttackALurk = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.TunnelSouth, LaneGraph.TunnelMid, LaneGraph.BWindow, LaneGraph.BSite };
    static readonly int[] AttackBEntry = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.TunnelSouth, LaneGraph.TunnelMid, LaneGraph.BWindow, LaneGraph.BSite };
    static readonly int[] AttackBSniper = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.TunnelSouth, LaneGraph.TunnelMid };
    static readonly int[] AttackBLurk = { LaneGraph.TSpawn, LaneGraph.MidSouth, LaneGraph.LongSouth, LaneGraph.LongMid, LaneGraph.LongNorth, LaneGraph.ASite };
    static readonly int[] DefendEntry = { LaneGraph.CtSpawn, LaneGraph.CtMid, LaneGraph.Cat, LaneGraph.ASite, LaneGraph.APit };
    static readonly int[] DefendSupport = { LaneGraph.CtSpawn, LaneGraph.CtLink, LaneGraph.BBack };
    static readonly int[] DefendSniper = { LaneGraph.CtSpawn, LaneGraph.CtMid, LaneGraph.MidUpper };
    static readonly int[] DefendLurk = { LaneGraph.CtSpawn, LaneGraph.CtMid, LaneGraph.Cat };

    public void Boot(MatchSide side, BotRole role, int slot, GameObject smokeTemplate, GameObject fragTemplate)
    {
        Side = side;
        Role = role;
        Slot = slot;
        _smokeTemplate = smokeTemplate;
        _fragTemplate = fragTemplate;
        HasSmoke = role == BotRole.Support;
        HasFrag = role == BotRole.Entry || role == BotRole.Lurker;
        Hp = MaxHp;
        BombCarrier = side == MatchSide.Attack && role == BotRole.Entry;
        if (BombCarrier)
        {
            MatchWorld.Carrier = this;
        }

        BuildMarker();
        SetRoute(RouteFor(side, role, MatchWorld.AttackSite));
        _lookPoint = transform.position + transform.forward * 8f;
        EnsureAgent();
    }

    public void Refresh()
    {
        if (!Alive || !MatchWorld.Live)
        {
            HasTarget = false;
            LowHp = false;
            CanPlant = false;
            CanDefuse = false;
            ShouldSmoke = false;
            HoldReady = false;
            NeedRotate = false;
            return;
        }

        UpdateTarget();
        int visible = VisibleEnemies();
        bool commit = MustCommit();
        LowHp = !commit && (Hp <= 55 || (Hp <= 95 && visible >= 2 && NearbyAllies(7f) == 0));
        UpdateGoalFlags();
        UpdateBombFlags();
        UpdateRotate();
        if (Side == MatchSide.Attack && Role == BotRole.Sniper && AtGoal && LaneGraph.IsAngle(_currentNode) && !HasTarget)
        {
            _angleSince += Time.deltaTime;
        }
        else if (HasTarget || NeedRotate)
        {
            _angleSince = 0f;
        }

        HoldReady = Role == BotRole.Sniper && AtGoal && LaneGraph.IsAngle(_currentNode) && !NeedRotate && _angleSince < (MatchWorld.RoundTimeLeft < 50f ? 3f : 7f) && !ClockPressing();
        ShouldSmoke = HasSmoke && Role == BotRole.Support && WantsSmoke();
        Face(_target != null && HasTarget ? _target.Eye : _lookPoint);
        UpdateBar();
        if (_tracer != null && Time.time > _tracerUntil)
        {
            _tracer.enabled = false;
        }
    }

    public ETaskExecuteStatus TickShoot()
    {
        if (!Alive || _target == null || !_target.Alive || !CanSee(_target))
        {
            HasTarget = false;
            return ETaskExecuteStatus.Failed;
        }

        if (HasFrag && WantsFrag())
        {
            ThrowFrag();
        }

        if (UseCover())
        {
            float span = ClockPressing() ? 0.4f : 0.9f;
            if (Time.time >= _coverUntil)
            {
                _coverPoint = PickCover();
                _coverUntil = Time.time + span;
            }

            if (_coverUntil - Time.time > span * 0.42f)
            {
                StepToward(_coverPoint, Speed());
                _lookPoint = _target.Eye;
                Face(_target.Eye);
                return ETaskExecuteStatus.Running;
            }
        }

        HaltAgent();
        Face(_target.Eye);
        if (Time.time >= _nextShot)
        {
            _nextShot = Time.time + FireInterval();
            Fire();
        }

        return _target.Alive ? ETaskExecuteStatus.Running : ETaskExecuteStatus.Succeeded;
    }

    public ETaskExecuteStatus TickMove()
    {
        if (!Alive)
        {
            return ETaskExecuteStatus.Failed;
        }

        if (AtGoal || _path.Count == 0)
        {
            HaltAgent();
            _stuck = 0f;
            return ETaskExecuteStatus.Succeeded;
        }

        if (WaitForSmoke())
        {
            HaltAgent();
            _lookPoint = LaneGraph.Point(ExecuteChoke());
            Face(_lookPoint);
            return ETaskExecuteStatus.Running;
        }

        if (HasFrag && WantsFrag())
        {
            ThrowFrag();
        }

        RecoverIfStuck();
        float pace = Speed() * Separation();
        if (ClockPressing())
        {
            pace *= 1.28f;
        }

        StepToward(_destination, pace);
        return AtGoal ? ETaskExecuteStatus.Succeeded : ETaskExecuteStatus.Running;
    }

    public ETaskExecuteStatus TickRetreat()
    {
        if (!Alive)
        {
            return ETaskExecuteStatus.Failed;
        }

        if (!_retreating)
        {
            _retreating = true;
            _retreatLeft = 1.5f;
            Vector3 home = LaneGraph.Point(Side == MatchSide.Defense ? LaneGraph.CtSpawn : LaneGraph.TSpawn);
            Vector3 flee = home - transform.position;
            flee.y = 0f;
            if (flee.sqrMagnitude < 0.01f)
            {
                flee = -transform.forward;
            }

            _destination = Snap(transform.position + flee.normalized * 5.5f);
            _lookPoint = _target != null ? _target.Eye : transform.position - flee;
        }

        StepToward(_destination, Speed() * 0.85f);
        _retreatLeft -= Time.deltaTime;
        if (_retreatLeft <= 0f || Hp >= MaxHp - 40)
        {
            _retreating = false;
            return ETaskExecuteStatus.Succeeded;
        }

        return ETaskExecuteStatus.Running;
    }

    public ETaskExecuteStatus TickSmoke()
    {
        if (!HasSmoke)
        {
            return ETaskExecuteStatus.Failed;
        }

        Vector3 point = Snap(SmokeAim());
        point.y = transform.position.y + 0.35f;
        MatchWorld.AddSmoke(point);
        if (_smokeTemplate != null)
        {
            GameObject smoke = Instantiate(_smokeTemplate, point, Quaternion.identity);
            smoke.SetActive(true);
            Destroy(smoke, 8f);
        }

        HasSmoke = false;
        ShouldSmoke = false;
        return ETaskExecuteStatus.Succeeded;
    }

    public ETaskExecuteStatus TickPlant()
    {
        if (!CanPlantNow())
        {
            _plant = 0f;
            return ETaskExecuteStatus.Failed;
        }

        HaltAgent();
        _plant += Time.deltaTime;
        if (_plant < 3.2f)
        {
            return ETaskExecuteStatus.Running;
        }

        _plant = 0f;
        BombCarrier = false;
        MatchWorld.Plant(transform.position);
        return ETaskExecuteStatus.Succeeded;
    }

    public ETaskExecuteStatus TickDefuse()
    {
        if (!CanDefuseNow())
        {
            _defuse = 0f;
            return ETaskExecuteStatus.Failed;
        }

        HaltAgent();
        _defuse += Time.deltaTime;
        if (_defuse < 4f)
        {
            return ETaskExecuteStatus.Running;
        }

        _defuse = 0f;
        MatchWorld.Defuse();
        return ETaskExecuteStatus.Succeeded;
    }

    public ETaskExecuteStatus TickHold(bool watch)
    {
        if (!Alive)
        {
            return ETaskExecuteStatus.Failed;
        }

        HaltAgent();
        _lookPoint = transform.position + LookForward() * 10f;
        Face(_lookPoint);
        if (!watch)
        {
            return ETaskExecuteStatus.Running;
        }

        bool post = LaneGraph.IsAngle(_currentNode) || LaneGraph.IsChoke(_currentNode);
        if (!RouteDone && (!post || ClockPressing()))
        {
            AdvancePath();
            return ETaskExecuteStatus.Succeeded;
        }

        _watch += Time.deltaTime;
        if (_watch < 2.4f && !RouteDone)
        {
            return ETaskExecuteStatus.Running;
        }

        _watch = 0f;
        if (!RouteDone)
        {
            AdvancePath();
        }

        return ETaskExecuteStatus.Succeeded;
    }

    public ETaskExecuteStatus TickChoose()
    {
        if (NeedRotate)
        {
            CommitGoal(_goalNode >= 0 ? _goalNode : HotOrAttackSite());
        }
        else
        {
            AdvancePath();
        }

        AtGoal = _path.Count == 0;
        return ETaskExecuteStatus.Succeeded;
    }

    public void Damage(int amount, Vector3 from)
    {
        if (!Alive)
        {
            return;
        }

        Hp = Mathf.Max(0, Hp - amount);
        _hurtTime = Time.time;
        if (Hp > 0)
        {
            return;
        }

        Alive = false;
        HasTarget = false;
        BombCarrier = false;
        if (MatchWorld.Carrier == this)
        {
            MatchWorld.Carrier = null;
            MatchWorld.CarrierDown = true;
            MatchWorld.BombPosition = transform.position;
        }

        HaltAgent();
        if (_agent != null)
        {
            _agent.enabled = false;
        }

        HtnSystem.DestroyAgent(gameObject);
        if (_bar != null)
        {
            _bar.gameObject.SetActive(false);
        }

        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        transform.rotation = Quaternion.Euler(80f, transform.eulerAngles.y, 0f);
    }

    void UpdateTarget()
    {
        BotMotor shared = SharedTarget();
        BotMotor best = null;
        float bestDistance = Range();
        if (shared != null && CanSee(shared))
        {
            best = shared;
            bestDistance = Vector3.Distance(Eye, shared.Eye);
        }

        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor other = MatchWorld.Bots[i];
            if (other == this || !other.Alive || other.Side == Side)
            {
                continue;
            }

            float distance = Vector3.Distance(Eye, other.Eye);
            if (distance > Range() || !CanSee(other))
            {
                continue;
            }

            bool closer = best == null || distance < bestDistance * (best == shared ? 0.55f : 1f);
            if (!closer)
            {
                continue;
            }

            bestDistance = distance;
            best = other;
        }

        _target = best;
        HasTarget = best != null;
        if (HasTarget)
        {
            MatchWorld.NoteContact(_target.transform.position);
        }
    }

    void UpdateGoalFlags()
    {
        if (_retreating)
        {
            return;
        }

        if (_path.Count == 0)
        {
            RouteDone = true;
            AtGoal = true;
            return;
        }

        _currentNode = _path[0];
        _destination = HoldPoint(_currentNode);

        AtGoal = Reached(_destination);
        RouteDone = false;
    }

    void UpdateBombFlags()
    {
        if (MatchWorld.CarrierDown && Side == MatchSide.Attack && !MatchWorld.Planted && !BombCarrier)
        {
            if (LaneGraph.FlatDistance(transform.position, MatchWorld.BombPosition) < 1.5f)
            {
                BombCarrier = true;
                MatchWorld.Carrier = this;
                MatchWorld.CarrierDown = false;
            }
        }

        CanPlant = CanPlantNow();
        CanDefuse = CanDefuseNow();
    }

    void UpdateRotate()
    {
        if (!Alive || _retreating)
        {
            if (!_retreating)
            {
                NeedRotate = false;
            }

            return;
        }

        if (!SituationalNode(out int node))
        {
            NeedRotate = false;
            if (Side == MatchSide.Defense)
            {
                int home = DefensePost(-1);
                if (_goalNode >= 0 && _goalNode != home && LaneGraph.FlatDistance(transform.position, HoldPoint(home)) > 3f)
                {
                    CommitGoal(home);
                }
            }

            return;
        }

        bool there = LaneGraph.FlatDistance(transform.position, HoldPoint(node)) <= 2.6f;
        NeedRotate = !there && !HasTarget;
        if (_goalNode != node)
        {
            CommitGoal(node);
        }
    }

    bool CanPlantNow()
    {
        return Alive
            && Side == MatchSide.Attack
            && BombCarrier
            && !MatchWorld.Planted
            && LaneGraph.FlatDistance(transform.position, LaneGraph.Point(MatchWorld.AttackSite)) < 2.4f;
    }

    bool CanDefuseNow()
    {
        return Alive
            && Side == MatchSide.Defense
            && MatchWorld.Planted
            && LaneGraph.FlatDistance(transform.position, MatchWorld.BombPosition) < 2.2f;
    }

    void AdvancePath()
    {
        if (_path.Count > 0)
        {
            _path.RemoveAt(0);
        }

        RouteDone = _path.Count == 0;
        if (!RouteDone)
        {
            _currentNode = _path[0];
            _destination = HoldPoint(_currentNode);
            _lookPoint = _destination;
        }

        AtGoal = RouteDone;
    }

    void SetRoute(int[] route)
    {
        _path.Clear();
        for (int i = 1; i < route.Length; i++)
        {
            _path.Add(route[i]);
        }

        RouteDone = _path.Count == 0;
        if (!RouteDone)
        {
            _currentNode = _path[0];
            _destination = HoldPoint(_currentNode);
            _lookPoint = _destination;
        }

        if (route.Length > 0)
        {
            _goalNode = route[route.Length - 1];
        }
    }

    void EnsureAgent()
    {
        if (_agent == null)
        {
            _agent = GetComponent<NavMeshAgent>();
            if (_agent == null)
            {
                _agent = gameObject.AddComponent<NavMeshAgent>();
            }
        }

        _agent.radius = 0.4f;
        _agent.height = 2f;
        _agent.baseOffset = 0f;
        _agent.speed = Speed();
        _agent.acceleration = 28f;
        _agent.angularSpeed = 720f;
        _agent.stoppingDistance = 0.35f;
        _agent.autoBraking = true;
        _agent.updateRotation = false;
        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        _agent.avoidancePriority = 30 + Slot * 8;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            transform.position = hit.position;
            if (!_agent.isOnNavMesh)
            {
                _agent.Warp(hit.position);
            }
        }
    }

    void HaltAgent()
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            return;
        }

        _agent.isStopped = true;
        _agent.ResetPath();
    }

    bool Reached(Vector3 destination)
    {
        if (LaneGraph.FlatDistance(transform.position, destination) <= 0.9f)
        {
            return true;
        }

        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh || _agent.pathPending || !_agent.hasPath)
        {
            return false;
        }

        return _agent.remainingDistance <= _agent.stoppingDistance + 0.2f
            && LaneGraph.FlatDistance(transform.position, destination) <= 1.15f;
    }

    void StepToward(Vector3 destination, float speed)
    {
        EnsureAgent();
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            return;
        }

        _agent.isStopped = false;
        _agent.speed = speed;
        if (!_agent.hasPath || (_agent.destination - destination).sqrMagnitude > 0.2f)
        {
            _agent.SetDestination(destination);
        }

        _lookPoint = destination;
        Face(_lookPoint);
        AtGoal = Reached(destination);
    }

    void Fire()
    {
        Vector3 aim = _target.Eye - Eye;
        float spread = Spread();
        Vector3 shot = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * aim;
        Vector3 end = Eye + shot.normalized * Mathf.Min(aim.magnitude, Range());
        bool clear = !MatchWorld.SmokeBlocks(Eye, _target.Eye) && Vector3.Angle(shot, aim) <= spread + 1.2f;
        if (CastRay(Eye, shot.normalized, aim.magnitude, out RaycastHit hit))
        {
            end = hit.point;
            clear = clear && hit.collider.GetComponentInParent<BotMotor>() == _target;
        }

        if (clear)
        {
            _target.Damage(DamageOf(), Eye);
            end = _target.Eye;
        }

        ShowTracer(Eye, end);
    }

    bool CastRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        return ClosestOther(hits, out closest);
    }

    bool ClosestOther(RaycastHit[] hits, out RaycastHit closest)
    {
        closest = default;
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != null && hits[i].collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (hits[i].distance >= best)
            {
                continue;
            }

            best = hits[i].distance;
            closest = hits[i];
            found = true;
        }

        return found;
    }

    bool CanSee(BotMotor other)
    {
        Vector3 to = other.Eye - Eye;
        float distance = to.magnitude;
        if (distance > Range() || MatchWorld.SmokeBlocks(Eye, other.Eye))
        {
            return false;
        }

        if (!CastRay(Eye, to.normalized, distance, out RaycastHit hit))
        {
            return true;
        }

        return hit.collider.GetComponentInParent<BotMotor>() == other;
    }

    void Face(Vector3 worldPoint)
    {
        Vector3 flat = worldPoint - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion want = Quaternion.LookRotation(flat.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 360f * Time.deltaTime);
        if (_label != null && Camera.main != null)
        {
            _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - Camera.main.transform.position);
        }
    }

    Vector3 LookForward()
    {
        int node = _currentNode;
        Vector3 lookAt = transform.position + transform.forward * 8f;
        if (node == LaneGraph.ASite || node == LaneGraph.APit || node == LaneGraph.Cat || node == LaneGraph.LongNorth)
        {
            lookAt = LaneGraph.Point(LaneGraph.LongNorth);
        }
        else if (node == LaneGraph.MidUpper || node == LaneGraph.CtMid || node == LaneGraph.Mid)
        {
            lookAt = LaneGraph.Point(LaneGraph.Mid);
        }
        else if (node == LaneGraph.BBack || node == LaneGraph.BSite)
        {
            lookAt = LaneGraph.Point(LaneGraph.BWindow);
        }
        else if (node == LaneGraph.BWindow || node == LaneGraph.TunnelMid)
        {
            lookAt = LaneGraph.Point(node == LaneGraph.BWindow ? LaneGraph.TunnelMid : LaneGraph.BSite);
        }
        else if (node == LaneGraph.LongMid)
        {
            lookAt = LaneGraph.Point(LaneGraph.ASite);
        }

        Vector3 direction = lookAt - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = transform.forward;
        }

        return direction.normalized;
    }

    Vector3 HoldPoint(int node)
    {
        if (node < 0)
        {
            return transform.position;
        }

        Vector3 point = LaneGraph.Point(node);
        if (node == LaneGraph.BSite || node == LaneGraph.BBack || node == LaneGraph.BWindow || node == LaneGraph.CtLink)
        {
            point += Vector3.left * 2.4f;
        }
        else if (node == LaneGraph.APit || node == LaneGraph.LongSouth || node == LaneGraph.LongMid || node == LaneGraph.LongNorth)
        {
            point += Vector3.right * 1.8f;
        }

        point += Vector3.right * ((Slot - 1.5f) * 0.7f);
        return Snap(point);
    }

    Vector3 Snap(Vector3 point)
    {
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
        {
            return hit.position;
        }

        return point;
    }

    void CommitGoal(int node)
    {
        if (node < 0)
        {
            return;
        }

        _goalNode = node;
        var rebuilt = new List<int>();
        LaneGraph.FillPath(LaneGraph.Nearest(transform.position), node, rebuilt);
        if (rebuilt.Count > 1)
        {
            rebuilt.RemoveAt(0);
        }

        if (rebuilt.Count <= 1 && LaneGraph.FlatDistance(transform.position, LaneGraph.Point(node)) <= 2.4f)
        {
            _path.Clear();
            RouteDone = true;
            _currentNode = node;
            _destination = HoldPoint(node);
            AtGoal = true;
            return;
        }

        _path.Clear();
        _path.AddRange(rebuilt);
        RouteDone = _path.Count == 0;
        if (!RouteDone)
        {
            _currentNode = _path[0];
            _destination = HoldPoint(_currentNode);
            _lookPoint = _destination;
        }

        AtGoal = RouteDone;
    }

    bool SituationalNode(out int node)
    {
        node = -1;
        if (MatchWorld.Planted)
        {
            node = LaneGraph.Nearest(MatchWorld.BombPosition);
            return true;
        }

        if (Side == MatchSide.Defense)
        {
            int threat = MatchWorld.ActiveThreat();
            if (threat < 0 || (AliveOnSide() >= 3 && AnchorsOtherSite(threat)))
            {
                return false;
            }

            node = DefensePost(threat);
            return node != DefensePost(-1);
        }

        return AttackCollapse(out node);
    }

    bool AttackCollapse(out int node)
    {
        node = MatchWorld.AttackSite;
        if (ClockPressing())
        {
            return true;
        }

        if (Role == BotRole.Sniper && _angleSince >= (MatchWorld.RoundTimeLeft < 55f ? 3f : 7f))
        {
            return true;
        }

        if (Role == BotRole.Lurker && AlliesNear(MatchWorld.AttackSite, 12f) >= 2)
        {
            return true;
        }

        if (Role != BotRole.Lurker && FightingTeammate(out BotMotor mate))
        {
            float distance = LaneGraph.FlatDistance(transform.position, mate.transform.position);
            if (distance > 4f && distance < 18f)
            {
                node = LaneGraph.Nearest(mate.transform.position);
                return true;
            }
        }

        return false;
    }

    int DefensePost(int threat)
    {
        if (threat == LaneGraph.ASite)
        {
            if (Role == BotRole.Sniper) return LaneGraph.Cat;
            if (Role == BotRole.Support) return LaneGraph.ASite;
            if (Role == BotRole.Lurker) return LaneGraph.LongNorth;
            return LaneGraph.APit;
        }

        if (threat == LaneGraph.BSite)
        {
            if (Role == BotRole.Sniper) return LaneGraph.BWindow;
            if (Role == BotRole.Support) return LaneGraph.BSite;
            if (Role == BotRole.Lurker) return LaneGraph.TunnelMid;
            return LaneGraph.BBack;
        }

        if (Role == BotRole.Support) return LaneGraph.BBack;
        if (Role == BotRole.Sniper) return LaneGraph.MidUpper;
        if (Role == BotRole.Lurker) return LaneGraph.Cat;
        return LaneGraph.APit;
    }

    bool AnchorsOtherSite(int threat)
    {
        if (threat == LaneGraph.ASite)
        {
            return Role == BotRole.Support;
        }

        if (threat == LaneGraph.BSite)
        {
            return Role == BotRole.Entry;
        }

        return false;
    }

    int AliveOnSide()
    {
        int count = 0;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor bot = MatchWorld.Bots[i];
            if (bot.Alive && bot.Side == Side)
            {
                count++;
            }
        }

        return count;
    }

    int ExecuteChoke()
    {
        return MatchWorld.AttackSite == LaneGraph.ASite ? LaneGraph.LongNorth : LaneGraph.BWindow;
    }

    bool WantsSmoke()
    {
        if (Side == MatchSide.Attack)
        {
            float choke = LaneGraph.FlatDistance(transform.position, LaneGraph.Point(ExecuteChoke()));
            if (choke < 18f)
            {
                return true;
            }

            if (MatchWorld.RoundTimeLeft < 48f && LaneGraph.FlatDistance(transform.position, LaneGraph.Point(MatchWorld.AttackSite)) < 28f)
            {
                return true;
            }

            BotMotor entry = FindRole(BotRole.Entry);
            return entry != null && entry.Alive && entry.HasTarget && LaneGraph.FlatDistance(transform.position, entry.transform.position) < 16f;
        }

        if (!HasTarget && MatchWorld.ActiveThreat() < 0)
        {
            return false;
        }

        return LaneGraph.FlatDistance(transform.position, SmokeAim()) < 24f;
    }

    bool WaitForSmoke()
    {
        if (ClockPressing() || Side != MatchSide.Attack || Role != BotRole.Entry)
        {
            return false;
        }

        if (Time.time > MatchWorld.RoundStart + 12f || MatchWorld.RoundTimeLeft < 48f)
        {
            return false;
        }

        BotMotor support = FindRole(BotRole.Support);
        if (support == null || !support.Alive || !support.HasSmoke)
        {
            return false;
        }

        float distance = LaneGraph.FlatDistance(transform.position, LaneGraph.Point(ExecuteChoke()));
        return distance < 11f && distance > 3f;
    }

    bool ClockPressing()
    {
        return Side == MatchSide.Attack && !MatchWorld.Planted && MatchWorld.RoundTimeLeft < 42f;
    }

    bool MustCommit()
    {
        if (Side == MatchSide.Attack && !MatchWorld.Planted && MatchWorld.RoundTimeLeft < 24f)
        {
            return true;
        }

        return Side == MatchSide.Defense && MatchWorld.Planted && MatchWorld.FuseLeft < 8f;
    }

    bool UseCover()
    {
        return _target != null && !MustCommit() && Time.time - _hurtTime < 2.4f;
    }

    Vector3 PickCover()
    {
        Vector3 to = _target.transform.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f)
        {
            to = transform.forward;
        }

        Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
        Vector3 left = Snap(transform.position + side * 2.7f);
        Vector3 right = Snap(transform.position - side * 2.7f);
        bool leftSafe = !Exposed(left, _target);
        bool rightSafe = !Exposed(right, _target);
        if (leftSafe != rightSafe)
        {
            return leftSafe ? left : right;
        }

        return Slot % 2 == 0 ? left : right;
    }

    bool Exposed(Vector3 from, BotMotor other)
    {
        Vector3 origin = from + Vector3.up * 1.5f;
        Vector3 to = other.Eye - origin;
        float distance = to.magnitude;
        if (distance < 0.2f)
        {
            return true;
        }

        if (!CastRay(origin, to.normalized, distance, out RaycastHit hit))
        {
            return true;
        }

        return hit.collider.GetComponentInParent<BotMotor>() == other;
    }

    bool WantsFrag()
    {
        if (!HasFrag || _target == null && Side != MatchSide.Attack)
        {
            return false;
        }

        if (_target != null)
        {
            float distance = LaneGraph.FlatDistance(transform.position, _target.transform.position);
            if (distance > 6f && distance < 26f)
            {
                return true;
            }
        }

        if (Side != MatchSide.Attack)
        {
            return false;
        }

        float site = LaneGraph.FlatDistance(transform.position, LaneGraph.Point(MatchWorld.AttackSite));
        float choke = LaneGraph.FlatDistance(transform.position, LaneGraph.Point(ExecuteChoke()));
        return (site < 16f || choke < 12f) && (ClockPressing() || HasTarget);
    }

    void ThrowFrag()
    {
        if (!HasFrag)
        {
            return;
        }

        int aimNode = Side == MatchSide.Attack ? ExecuteChoke() : _currentNode;
        Vector3 aim = _target != null ? _target.transform.position : LaneGraph.Point(aimNode);
        Vector3 point = Snap(Vector3.Lerp(transform.position, aim, 0.75f));
        point.y = transform.position.y + 0.25f;
        HasFrag = false;
        if (_fragTemplate != null)
        {
            GameObject frag = Instantiate(_fragTemplate, point, Quaternion.identity);
            frag.SetActive(true);
            Destroy(frag, 3.5f);
        }

        MatchWorld.Blast(point, Side, 5.2f, 78);
    }

    Vector3 SmokeAim()
    {
        if (Side == MatchSide.Defense)
        {
            int threat = MatchWorld.ActiveThreat();
            int choke = threat == LaneGraph.BSite ? LaneGraph.BWindow : LaneGraph.LongNorth;
            Vector3 point = LaneGraph.Point(choke);
            if (_target != null)
            {
                point = Vector3.Lerp(point, _target.transform.position, 0.45f);
            }

            return point;
        }

        Vector3 chokePoint = LaneGraph.Point(ExecuteChoke());
        if (_target != null)
        {
            return Vector3.Lerp(chokePoint, _target.transform.position, 0.35f);
        }

        return chokePoint;
    }

    void RecoverIfStuck()
    {
        if (LaneGraph.FlatDistance(transform.position, _stuckPos) > 0.3f)
        {
            _stuck = 0f;
            _stuckPos = transform.position;
            return;
        }

        _stuck += Time.deltaTime;
        if (_stuck < 1.25f)
        {
            return;
        }

        _stuck = 0f;
        if (_path.Count > 1)
        {
            AdvancePath();
            return;
        }

        _destination = Snap(_destination + transform.right * (Slot % 2 == 0 ? 1.6f : -1.6f));
    }

    float Separation()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally == this || !ally.Alive || ally.Side != Side)
            {
                continue;
            }

            Vector3 to = ally.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude < 2.1f && Vector3.Dot(forward, to) > 0f)
            {
                return 0.35f;
            }
        }

        return 1f;
    }

    int VisibleEnemies()
    {
        int count = 0;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor other = MatchWorld.Bots[i];
            if (other == this || !other.Alive || other.Side == Side)
            {
                continue;
            }

            if (CanSee(other))
            {
                count++;
            }
        }

        return count;
    }

    int NearbyAllies(float radius)
    {
        int count = 0;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally == this || !ally.Alive || ally.Side != Side)
            {
                continue;
            }

            if (LaneGraph.FlatDistance(transform.position, ally.transform.position) <= radius)
            {
                count++;
            }
        }

        return count;
    }

    int AlliesNear(int node, float radius)
    {
        Vector3 point = LaneGraph.Point(node);
        int count = 0;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally == this || !ally.Alive || ally.Side != Side)
            {
                continue;
            }

            if (LaneGraph.FlatDistance(ally.transform.position, point) <= radius)
            {
                count++;
            }
        }

        return count;
    }

    bool FightingTeammate(out BotMotor mate)
    {
        mate = null;
        float best = 18f;
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally == this || !ally.Alive || ally.Side != Side || !ally.HasTarget)
            {
                continue;
            }

            float distance = LaneGraph.FlatDistance(transform.position, ally.transform.position);
            if (distance < best)
            {
                best = distance;
                mate = ally;
            }
        }

        return mate != null;
    }

    BotMotor SharedTarget()
    {
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally == this || !ally.Alive || ally.Side != Side)
            {
                continue;
            }

            BotMotor engaged = ally.EngagedTarget;
            if (engaged != null && engaged.Alive)
            {
                return engaged;
            }
        }

        return null;
    }

    BotMotor FindRole(BotRole role)
    {
        for (int i = 0; i < MatchWorld.Bots.Count; i++)
        {
            BotMotor ally = MatchWorld.Bots[i];
            if (ally.Alive && ally.Side == Side && ally.Role == role)
            {
                return ally;
            }
        }

        return null;
    }

    void ShowTracer(Vector3 from, Vector3 to)
    {
        if (_tracer == null)
        {
            return;
        }

        _tracer.enabled = true;
        _tracer.positionCount = 2;
        _tracer.SetPosition(0, from);
        _tracer.SetPosition(1, to);
        _tracer.startColor = Side == MatchSide.Attack ? new Color(1f, 0.45f, 0.15f) : new Color(0.45f, 0.75f, 1f);
        _tracer.endColor = _tracer.startColor;
        _tracerUntil = Time.time + 0.05f;
    }

    void BuildMarker()
    {
        var labelObject = new GameObject("Label");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        _label = labelObject.AddComponent<TextMesh>();
        _label.text = RoleName(Role);
        _label.characterSize = 0.12f;
        _label.anchor = TextAnchor.MiddleCenter;
        _label.color = Side == MatchSide.Attack ? new Color(1f, 0.45f, 0.35f) : new Color(0.55f, 0.75f, 1f);
        _label.fontSize = 48;

        var barObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barObject.name = "Hp";
        Destroy(barObject.GetComponent<Collider>());
        barObject.transform.SetParent(transform, false);
        barObject.transform.localPosition = new Vector3(0f, 1.95f, 0f);
        barObject.transform.localScale = new Vector3(0.7f, 0.06f, 0.04f);
        var renderer = barObject.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        renderer.material.color = _label.color;
        _bar = barObject.transform;

        var lineObject = new GameObject("Tracer");
        lineObject.transform.SetParent(transform, false);
        _tracer = lineObject.AddComponent<LineRenderer>();
        _tracer.positionCount = 2;
        _tracer.startWidth = 0.025f;
        _tracer.endWidth = 0.01f;
        _tracer.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _tracer.enabled = false;
    }

    void UpdateBar()
    {
        if (_bar == null)
        {
            return;
        }

        _bar.localScale = new Vector3(0.7f * Mathf.Clamp01(Hp / (float)MaxHp), 0.06f, 0.04f);
    }

    float Speed()
    {
        return Role == BotRole.Sniper ? 3.4f : Role == BotRole.Entry ? 4.8f : 4.3f;
    }

    float Range()
    {
        return Role == BotRole.Sniper ? 46f : Role == BotRole.Support ? 24f : 28f;
    }

    float Spread()
    {
        return Role == BotRole.Sniper ? 0.35f : Role == BotRole.Entry ? 1.4f : 1.8f;
    }

    float FireInterval()
    {
        return Role == BotRole.Sniper ? 0.9f : 0.18f;
    }

    int DamageOf()
    {
        if (Role == BotRole.Sniper) return 55;
        if (Role == BotRole.Lurker) return 26;
        if (Role == BotRole.Support) return 18;
        return 22;
    }

    int HotOrAttackSite()
    {
        int hot = MatchWorld.HotSite();
        return hot >= 0 ? hot : MatchWorld.AttackSite;
    }

    static int[] RouteFor(MatchSide side, BotRole role, int attackSite)
    {
        if (side == MatchSide.Defense)
        {
            if (role == BotRole.Support) return DefendSupport;
            if (role == BotRole.Sniper) return DefendSniper;
            if (role == BotRole.Lurker) return DefendLurk;
            return DefendEntry;
        }

        bool siteA = attackSite == LaneGraph.ASite;
        if (role == BotRole.Sniper) return siteA ? AttackASniper : AttackBSniper;
        if (role == BotRole.Lurker) return siteA ? AttackALurk : AttackBLurk;
        if (role == BotRole.Support) return siteA ? AttackASupport : AttackBEntry;
        return siteA ? AttackAEntry : AttackBEntry;
    }

    public static string RoleName(BotRole role)
    {
        switch (role)
        {
            case BotRole.Support: return "辅助";
            case BotRole.Sniper: return "狙击";
            case BotRole.Lurker: return "潜伏";
            default: return "突破";
        }
    }
}
