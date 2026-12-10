using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using UniHTN;

public sealed class MatchBootstrap : MonoBehaviour
{
    public static MatchBootstrap Instance { get; private set; }

    Domain _domain;
    MatchUi _ui;
    GameObject _smokeTemplate;
    GameObject _fragTemplate;
    bool _started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (SceneManager.GetActiveScene().name != "FPS AI Game")
        {
            return;
        }

        if (FindObjectOfType<MatchBootstrap>() != null)
        {
            return;
        }

        var root = new GameObject("Match");
        root.AddComponent<MatchBootstrap>();
    }

    void Awake()
    {
        Instance = this;
        _domain = Resources.Load<Domain>("Match");
        CacheEffects();
        PrepareLevel();
        _ui = gameObject.AddComponent<MatchUi>();
        _ui.Build(this);
        _ui.ShowIdle();
        FrameMap();
    }

    void Update()
    {
        if (!_started)
        {
            return;
        }

        MatchWorld.Tick(Time.deltaTime);
        _ui.Tick();
    }

    public void StartMatch()
    {
        if (_domain == null)
        {
            Debug.LogError("没有找到 Resources/Match Domain。");
            return;
        }

        ClearBots();
        MatchWorld.BeginRound();
        SpawnTeam(MatchSide.Attack, "Character_Red", new Vector3(0f, 0f, -36f), 0f);
        SpawnTeam(MatchSide.Defense, "Character_Blue", new Vector3(0f, 0f, 46f), 180f);
        _started = true;
        _ui.ShowLive();
    }

    public void Restart()
    {
        StartMatch();
    }

    void SpawnTeam(MatchSide side, string prefabName, Vector3 origin, float yaw)
    {
        GameObject prefab = Resources.Load<GameObject>(prefabName);
        BotRole[] roles = { BotRole.Entry, BotRole.Support, BotRole.Sniper, BotRole.Lurker };
        for (int i = 0; i < roles.Length; i++)
        {
            Vector3 position = origin + new Vector3((i - 1.5f) * 1.3f, 0f, side == MatchSide.Attack ? -0.4f : 0.4f);
            GameObject bot = prefab != null
                ? Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f))
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            if (prefab == null)
            {
                bot.transform.position = position + Vector3.up;
                bot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            bot.name = (side == MatchSide.Attack ? "T_" : "CT_") + BotMotor.RoleName(roles[i]);
            BotMotor motor = bot.AddComponent<BotMotor>();
            motor.Boot(side, roles[i], i, _smokeTemplate, _fragTemplate);
            MatchWorld.Register(motor);
            HtnSystem.CreateAgent(_domain, bot);
            HtnSystem.EnableAgent(bot);
        }
    }

    void ClearBots()
    {
        for (int i = MatchWorld.Bots.Count - 1; i >= 0; i--)
        {
            BotMotor bot = MatchWorld.Bots[i];
            if (bot == null)
            {
                continue;
            }

            HtnSystem.DestroyAgent(bot.gameObject);
            Destroy(bot.gameObject);
        }

        MatchWorld.Bots.Clear();
    }

    void CacheEffects()
    {
        Transform demo = GameObject.Find("WeaponVFX")?.transform;
        if (demo == null)
        {
            return;
        }

        _smokeTemplate = demo.Find("SmokeGrenade")?.gameObject;
        _fragTemplate = demo.Find("FragGrenade")?.gameObject;
        var demoScript = demo.GetComponent<WeaponVfxDemo>();
        if (demoScript != null)
        {
            demoScript.enabled = false;
        }

        demo.gameObject.SetActive(false);
    }

    void PrepareLevel()
    {
        GameObject blockout = GameObject.Find("FPS_Blockout");
        if (blockout != null)
        {
            foreach (MeshFilter filter in blockout.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null)
                {
                    continue;
                }

                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
            }

            BakeNavMesh(blockout);
        }

        GameObject characters = GameObject.Find("Characters");
        if (characters != null)
        {
            characters.SetActive(false);
        }
    }

    static void BakeNavMesh(GameObject blockout)
    {
        NavMeshSurface surface = blockout.GetComponent<NavMeshSurface>();
        if (surface != null && surface.navMeshData != null)
        {
            return;
        }

        if (surface == null)
        {
            surface = blockout.AddComponent<NavMeshSurface>();
        }

        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.minRegionArea = 0.4f;
        surface.BuildNavMesh();
    }

    void FrameMap()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        camera.transform.position = new Vector3(-6f, 32f, -18f);
        camera.transform.rotation = Quaternion.LookRotation(new Vector3(4f, 0f, 8f) - camera.transform.position);
        camera.fieldOfView = 50f;
        if (camera.GetComponent<SceneRoam>() == null)
        {
            camera.gameObject.AddComponent<SceneRoam>();
        }
    }
}
