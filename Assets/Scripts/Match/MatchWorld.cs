using System.Collections.Generic;
using UnityEngine;

public sealed class SmokeCloud
{
    public Vector3 Position;
    public float Radius;
    public float Until;
}

public static class MatchWorld
{
    public static bool Live;
    public static bool Planted;
    public static bool CarrierDown;
    public static float RoundTimeLeft;
    public static float FuseLeft;
    public static int AttackSite = LaneGraph.ASite;
    public static Vector3 BombPosition;
    public static BotMotor Carrier;
    public static string Result = string.Empty;
    public static string Reason = string.Empty;
    public static int AttackAlive;
    public static int DefenseAlive;
    public static int ThreatSite = -1;
    public static float ThreatUntil;
    public static float RoundStart;

    public static readonly List<BotMotor> Bots = new List<BotMotor>();
    public static readonly List<SmokeCloud> Smokes = new List<SmokeCloud>();

    static float _heatA;
    static float _heatB;

    public static void BeginRound()
    {
        Live = true;
        Planted = false;
        CarrierDown = false;
        RoundTimeLeft = 80f;
        FuseLeft = 0f;
        Result = string.Empty;
        Reason = string.Empty;
        AttackSite = Random.value < 0.55f ? LaneGraph.ASite : LaneGraph.BSite;
        RoundStart = Time.time;
        ThreatSite = -1;
        ThreatUntil = 0f;
        BombPosition = LaneGraph.Point(LaneGraph.TSpawn);
        Carrier = null;
        Smokes.Clear();
        _heatA = 0f;
        _heatB = 0f;
        Bots.Clear();
    }

    public static void Stop()
    {
        Live = false;
    }

    public static void Register(BotMotor bot)
    {
        if (!Bots.Contains(bot))
        {
            Bots.Add(bot);
        }
    }

    public static int ActiveThreat()
    {
        if (Planted)
        {
            return LaneGraph.SiteNear(BombPosition);
        }

        if (Time.time <= ThreatUntil && ThreatSite >= 0)
        {
            return ThreatSite;
        }

        return HotSite();
    }

    public static void Blast(Vector3 point, MatchSide from, float radius, int maxDamage)
    {
        for (int i = 0; i < Bots.Count; i++)
        {
            BotMotor bot = Bots[i];
            if (bot == null || !bot.Alive || bot.Side == from)
            {
                continue;
            }

            float distance = Vector3.Distance(point, bot.transform.position + Vector3.up);
            if (distance > radius)
            {
                continue;
            }

            int amount = Mathf.Max(12, Mathf.RoundToInt(maxDamage * (1f - distance / radius)));
            bot.Damage(amount, point);
        }
    }

    public static void NoteContact(Vector3 position)
    {
        ThreatSite = LaneGraph.SiteNear(position);
        ThreatUntil = Time.time + 8f;
        if (ThreatSite == LaneGraph.ASite)
        {
            _heatA = Mathf.Min(4f, _heatA + 1f);
        }
        else
        {
            _heatB = Mathf.Min(4f, _heatB + 1f);
        }
    }

    public static int HotSite()
    {
        if (_heatA < 2f && _heatB < 2f)
        {
            return -1;
        }

        return _heatA >= _heatB ? LaneGraph.ASite : LaneGraph.BSite;
    }

    public static void AddSmoke(Vector3 position)
    {
        Smokes.Add(new SmokeCloud
        {
            Position = position,
            Radius = 3.6f,
            Until = Time.time + 8f
        });
    }

    public static bool SmokeBlocks(Vector3 from, Vector3 to)
    {
        for (int i = 0; i < Smokes.Count; i++)
        {
            SmokeCloud smoke = Smokes[i];
            if (Time.time > smoke.Until)
            {
                continue;
            }

            if (SegmentHitsSphere(from, to, smoke.Position, smoke.Radius))
            {
                return true;
            }
        }

        return false;
    }

    public static void Plant(Vector3 position)
    {
        Planted = true;
        CarrierDown = false;
        Carrier = null;
        BombPosition = position;
        FuseLeft = 12f;
    }

    public static void Defuse()
    {
        if (!Live || !Planted)
        {
            return;
        }

        Planted = false;
        Finish(false, "炸弹已被拆除");
    }

    public static void Tick(float deltaTime)
    {
        if (!Live)
        {
            return;
        }

        _heatA = Mathf.Max(0f, _heatA - deltaTime * 0.35f);
        _heatB = Mathf.Max(0f, _heatB - deltaTime * 0.35f);
        for (int i = Smokes.Count - 1; i >= 0; i--)
        {
            if (Time.time > Smokes[i].Until)
            {
                Smokes.RemoveAt(i);
            }
        }

        AttackAlive = 0;
        DefenseAlive = 0;
        for (int i = 0; i < Bots.Count; i++)
        {
            if (!Bots[i].Alive)
            {
                continue;
            }

            if (Bots[i].Side == MatchSide.Attack)
            {
                AttackAlive++;
            }
            else
            {
                DefenseAlive++;
            }
        }

        if (Carrier != null && Carrier.Alive)
        {
            BombPosition = Carrier.transform.position + Vector3.up * 0.9f;
        }

        if (!Planted)
        {
            RoundTimeLeft -= deltaTime;
            if (AttackAlive == 0)
            {
                Finish(false, "进攻方被全灭");
                return;
            }

            if (DefenseAlive == 0)
            {
                Finish(true, "防守方被全灭");
                return;
            }

            if (RoundTimeLeft <= 0f)
            {
                Finish(false, "时间耗尽");
            }

            return;
        }

        FuseLeft -= deltaTime;
        if (FuseLeft <= 0f)
        {
            Finish(true, "炸弹爆炸");
            return;
        }

        if (DefenseAlive == 0)
        {
            Finish(true, "防守方被全灭");
        }
    }

    public static void Finish(bool attackersWin, string reason)
    {
        if (!Live && !string.IsNullOrEmpty(Result))
        {
            return;
        }

        Live = false;
        Result = attackersWin ? "进攻方胜利" : "防守方胜利";
        Reason = reason;
    }

    static bool SegmentHitsSphere(Vector3 from, Vector3 to, Vector3 center, float radius)
    {
        Vector3 segment = to - from;
        float length = segment.magnitude;
        if (length < 0.001f)
        {
            return Vector3.Distance(from, center) <= radius;
        }

        float t = Mathf.Clamp01(Vector3.Dot(center - from, segment) / (length * length));
        return Vector3.Distance(from + segment * t, center) <= radius;
    }
}
