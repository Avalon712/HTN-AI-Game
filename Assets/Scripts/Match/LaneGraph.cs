using System.Collections.Generic;
using UnityEngine;

public static class LaneGraph
{
    public const int TSpawn = 0;
    public const int MidSouth = 1;
    public const int Mid = 2;
    public const int MidUpper = 3;
    public const int CtMid = 4;
    public const int CtSpawn = 5;
    public const int LongSouth = 6;
    public const int LongMid = 7;
    public const int LongNorth = 8;
    public const int ASite = 9;
    public const int APit = 10;
    public const int Cat = 11;
    public const int MidCat = 12;
    public const int TunnelSouth = 13;
    public const int TunnelMid = 14;
    public const int BWindow = 15;
    public const int BSite = 16;
    public const int BBack = 17;
    public const int CtLink = 18;

    static readonly Vector3[] Points =
    {
        new Vector3(0f, 0f, -36f),
        new Vector3(0f, 0f, -18f),
        new Vector3(0f, 0f, -4f),
        new Vector3(0f, 0f, 12f),
        new Vector3(0f, 0f, 30f),
        new Vector3(0f, 0f, 46f),
        new Vector3(-18f, 0f, -22f),
        new Vector3(-18f, 0f, -2f),
        new Vector3(-18f, 0f, 10f),
        new Vector3(-16.5f, 0.75f, 22f),
        new Vector3(-23f, 0.75f, 24f),
        new Vector3(-6f, 0.75f, 13f),
        new Vector3(-6f, 0.35f, 5f),
        new Vector3(20f, 0f, -26f),
        new Vector3(20f, 0f, -4f),
        new Vector3(20f, 0f, 10f),
        new Vector3(23.5f, 0f, 19f),
        new Vector3(22f, 0f, 30f),
        new Vector3(18f, 0f, 34f)
    };

    static readonly int[][] Links =
    {
        new[] { MidSouth },
        new[] { TSpawn, Mid, LongSouth, TunnelSouth },
        new[] { MidSouth, MidUpper, LongMid, MidCat, TunnelMid },
        new[] { Mid, CtMid, Cat, BWindow },
        new[] { MidUpper, CtSpawn, BBack, Cat },
        new[] { CtMid, CtLink },
        new[] { MidSouth, LongMid },
        new[] { LongSouth, LongNorth, Mid, MidCat },
        new[] { LongMid, ASite },
        new[] { LongNorth, APit, Cat },
        new[] { ASite },
        new[] { ASite, MidCat, MidUpper, CtMid },
        new[] { Cat, Mid, LongMid },
        new[] { MidSouth, TunnelMid },
        new[] { TunnelSouth, Mid, BWindow },
        new[] { TunnelMid, MidUpper, BSite },
        new[] { BWindow, BBack },
        new[] { BSite, CtMid, CtLink },
        new[] { BBack, CtSpawn }
    };

    public static int Count => Points.Length;

    public static Vector3 Point(int index)
    {
        return Points[index];
    }

    public static bool IsAngle(int index)
    {
        return index == LongMid || index == TunnelMid || index == MidUpper;
    }

    public static bool IsChoke(int index)
    {
        return index == LongNorth || index == Cat || index == BWindow || index == Mid || index == TunnelMid;
    }

    public static int Nearest(Vector3 position)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < Points.Length; i++)
        {
            float distance = FlatDistance(position, Points[i]);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    public static int SiteNear(Vector3 position)
    {
        return FlatDistance(position, Points[ASite]) <= FlatDistance(position, Points[BSite]) ? ASite : BSite;
    }

    public static void FillPath(int from, int to, List<int> result)
    {
        result.Clear();
        if (from < 0 || to < 0 || from >= Points.Length || to >= Points.Length)
        {
            return;
        }

        if (from == to)
        {
            result.Add(to);
            return;
        }

        var open = new List<int> { from };
        var came = new int[Points.Length];
        var cost = new float[Points.Length];
        for (int i = 0; i < cost.Length; i++)
        {
            came[i] = -1;
            cost[i] = float.MaxValue;
        }

        cost[from] = 0f;
        while (open.Count > 0)
        {
            int current = open[0];
            float currentScore = cost[current] + FlatDistance(Points[current], Points[to]);
            for (int i = 1; i < open.Count; i++)
            {
                float score = cost[open[i]] + FlatDistance(Points[open[i]], Points[to]);
                if (score < currentScore)
                {
                    current = open[i];
                    currentScore = score;
                }
            }

            open.Remove(current);
            if (current == to)
            {
                break;
            }

            int[] next = Links[current];
            for (int i = 0; i < next.Length; i++)
            {
                int neighbor = next[i];
                float step = cost[current] + FlatDistance(Points[current], Points[neighbor]);
                if (step >= cost[neighbor])
                {
                    continue;
                }

                cost[neighbor] = step;
                came[neighbor] = current;
                if (!open.Contains(neighbor))
                {
                    open.Add(neighbor);
                }
            }
        }

        if (came[to] < 0 && from != to)
        {
            result.Add(to);
            return;
        }

        var stack = new List<int>();
        for (int node = to; node >= 0; node = came[node])
        {
            stack.Add(node);
            if (node == from)
            {
                break;
            }
        }

        for (int i = stack.Count - 1; i >= 0; i--)
        {
            result.Add(stack[i]);
        }
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
