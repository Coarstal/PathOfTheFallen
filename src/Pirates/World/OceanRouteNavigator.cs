using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Builds a connected deep-ocean waypoint graph from WorldGenerator height samples so Naglfar
    /// patrols continuously around islands across the entire world without crossing land or trapping in lakes.
    /// </summary>
    public static class OceanRouteNavigator
    {
        public struct RouteNode
        {
            public Vector3 Position;
            public int[] Neighbors;
        }

        private const float SeaLevel = 30.0f;
        private const float GridStep = 240.0f;
        private const float MinWorldRadius = 1100.0f;
        private const float MaxWorldRadius = 8000.0f;
        private const float MaxExtremeZ = 7200.0f;
        private const float NodeMaxBedHeight = 18.5f;   // > 11.5m deep at node center
        private const float RingMaxBedHeight = 21.0f;   // > 9m deep at 60m clearance ring
        private const float EdgeMaxBedHeight = 20.8f;   // > 9.2m deep along connecting edge
        private const float EdgeMaxDistance = 360.0f;

        private static RouteNode[] s_nodes = new RouteNode[0];
        private static int s_builtForSeed = int.MinValue;
        private static bool s_isBuilt;
        private static readonly List<Leviathan> s_activeLeviathans = new List<Leviathan>(16);

        public static bool IsBuilt
        {
            get { return s_isBuilt && s_nodes != null && s_nodes.Length > 0; }
        }

        public static int NodeCount
        {
            get { return s_nodes != null ? s_nodes.Length : 0; }
        }

        public static void Reset()
        {
            s_nodes = new RouteNode[0];
            s_builtForSeed = int.MinValue;
            s_isBuilt = false;
            s_activeLeviathans.Clear();
        }

        public static void RegisterLeviathan(Leviathan lev)
        {
            if (lev != null && !s_activeLeviathans.Contains(lev))
            {
                s_activeLeviathans.Add(lev);
            }
        }

        public static void UnregisterLeviathan(Leviathan lev)
        {
            if (lev != null)
            {
                s_activeLeviathans.Remove(lev);
            }
        }

        public static bool IsNearAnyLeviathan(float wx, float wz, float clearanceRadius)
        {
            float rSq = clearanceRadius * clearanceRadius;
            for (int i = s_activeLeviathans.Count - 1; i >= 0; i--)
            {
                Leviathan lev = s_activeLeviathans[i];
                if (lev == null)
                {
                    s_activeLeviathans.RemoveAt(i);
                    continue;
                }
                if (!lev.gameObject.activeInHierarchy) continue;
                Vector3 lp = lev.transform.position;
                float dx = wx - lp.x;
                float dz = wz - lp.z;
                if (dx * dx + dz * dz < rSq) return true;
            }
            return false;
        }

        public static bool IsClearOceanWater(float wx, float wz, float maxBedHeight, float leviathanClearance)
        {
            return IsDeepWater(wx, wz, maxBedHeight) && !IsNearAnyLeviathan(wx, wz, leviathanClearance);
        }

        public static bool TryGetThreateningLeviathan(
            Vector3 shipPos,
            Vector3 courseDir,
            float directRadius,
            float lookAheadDist,
            float corridorHalfWidth,
            out Vector3 bestLevPos,
            out float bestDist)
        {
            bestLevPos = Vector3.zero;
            bestDist = float.MaxValue;
            bool found = false;

            for (int i = s_activeLeviathans.Count - 1; i >= 0; i--)
            {
                Leviathan lev = s_activeLeviathans[i];
                if (lev == null)
                {
                    s_activeLeviathans.RemoveAt(i);
                    continue;
                }
                if (!lev.gameObject.activeInHierarchy) continue;

                Vector3 lp = lev.transform.position;
                Vector3 toLev = lp - shipPos;
                toLev.y = 0f;
                float dist = toLev.magnitude;
                if (dist > lookAheadDist + corridorHalfWidth) continue;

                bool threatens = false;
                if (dist < directRadius)
                {
                    threatens = true;
                }
                else if (courseDir.sqrMagnitude > 0.01f)
                {
                    float along = Vector3.Dot(toLev, courseDir);
                    if (along > -10f && along < lookAheadDist)
                    {
                        Vector3 perp = toLev - courseDir * along;
                        if (perp.magnitude < corridorHalfWidth)
                        {
                            threatens = true;
                        }
                    }
                }

                if (threatens && dist < bestDist)
                {
                    bestDist = dist;
                    bestLevPos = lp;
                    found = true;
                }
            }
            return found;
        }

        public static void EnsureBuilt()
        {
            WorldGenerator wg = WorldGenerator.instance;
            if (wg == null) return;

            int seed = 0;
            if (ZNet.instance != null && ZNet.instance.GetWorld() != null)
            {
                seed = ZNet.instance.GetWorld().m_seed;
            }
            if (s_isBuilt && s_builtForSeed == seed && s_nodes.Length > 0) return;

            BuildGraph(wg, seed);
        }

        private static void BuildGraph(WorldGenerator wg, int seed)
        {
            float startTime = Time.realtimeSinceStartup;
            Dictionary<long, int> gridToTempIdx = new Dictionary<long, int>();
            List<Vector3> tempPositions = new List<Vector3>(1024);

            int halfCells = Mathf.CeilToInt(MaxWorldRadius / GridStep);
            for (int gx = -halfCells; gx <= halfCells; gx++)
            {
                for (int gz = -halfCells; gz <= halfCells; gz++)
                {
                    float wx = gx * GridStep;
                    float wz = gz * GridStep;
                    if (Mathf.Abs(wz) > MaxExtremeZ) continue;

                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    if (r < MinWorldRadius || r > MaxWorldRadius) continue;

                    if (WorldGenerator.IsAshlands(wx, wz) || WorldGenerator.IsDeepnorth(wx, wz)) continue;

                    float h = wg.GetHeight(wx, wz);
                    if (h >= NodeMaxBedHeight) continue;

                    bool clearRing = true;
                    for (int k = 0; k < 8; k++)
                    {
                        float ang = k * (Mathf.PI * 0.25f);
                        float sx = wx + Mathf.Cos(ang) * 60.0f;
                        float sz = wz + Mathf.Sin(ang) * 60.0f;
                        if (wg.GetHeight(sx, sz) >= RingMaxBedHeight)
                        {
                            clearRing = false;
                            break;
                        }
                    }
                    if (!clearRing) continue;

                    long key = PackGridKey(gx, gz);
                    gridToTempIdx[key] = tempPositions.Count;
                    tempPositions.Add(new Vector3(wx, SeaLevel, wz));
                }
            }

            int tempCount = tempPositions.Count;
            if (tempCount == 0)
            {
                PiratesModule.LogWarn("OceanRouteNavigator found 0 valid deep-ocean nodes; using circular fallback.");
                BuildFallbackCircle();
                s_builtForSeed = seed;
                s_isBuilt = true;
                return;
            }

            List<int>[] adj = new List<int>[tempCount];
            for (int i = 0; i < tempCount; i++) adj[i] = new List<int>(8);

            // Check 8-neighborhood cells within EdgeMaxDistance
            int[] dx = new int[] { 1, 1, 0, -1 };
            int[] dz = new int[] { 0, 1, 1, 1 };

            for (int gx = -halfCells; gx <= halfCells; gx++)
            {
                for (int gz = -halfCells; gz <= halfCells; gz++)
                {
                    int idxA;
                    if (!gridToTempIdx.TryGetValue(PackGridKey(gx, gz), out idxA)) continue;
                    Vector3 posA = tempPositions[idxA];

                    for (int d = 0; d < 4; d++)
                    {
                        int idxB;
                        if (!gridToTempIdx.TryGetValue(PackGridKey(gx + dx[d], gz + dz[d]), out idxB)) continue;
                        Vector3 posB = tempPositions[idxB];
                        if (Vector3.Distance(posA, posB) > EdgeMaxDistance) continue;

                        if (IsSegmentDeepWater(wg, posA, posB, 30.0f, EdgeMaxBedHeight))
                        {
                            adj[idxA].Add(idxB);
                            adj[idxB].Add(idxA);
                        }
                    }
                }
            }

            // Extract largest connected component via BFS
            int[] compId = new int[tempCount];
            for (int i = 0; i < tempCount; i++) compId[i] = -1;

            int bestComp = -1;
            int bestSize = 0;
            int nextComp = 0;
            List<int> q = new List<int>(256);

            for (int i = 0; i < tempCount; i++)
            {
                if (compId[i] != -1 || adj[i].Count == 0) continue;
                int size = 0;
                compId[i] = nextComp;
                q.Clear();
                q.Add(i);
                int qHead = 0;
                while (qHead < q.Count)
                {
                    int cur = q[qHead++];
                    size++;
                    List<int> nbs = adj[cur];
                    for (int j = 0; j < nbs.Count; j++)
                    {
                        int nb = nbs[j];
                        if (compId[nb] == -1)
                        {
                            compId[nb] = nextComp;
                            q.Add(nb);
                        }
                    }
                }
                if (size > bestSize)
                {
                    bestSize = size;
                    bestComp = nextComp;
                }
                nextComp++;
            }

            if (bestComp == -1 || bestSize < 8)
            {
                PiratesModule.LogWarn("OceanRouteNavigator largest component too small (" + bestSize + "); using circular fallback.");
                BuildFallbackCircle();
                s_builtForSeed = seed;
                s_isBuilt = true;
                return;
            }

            int[] remap = new int[tempCount];
            for (int i = 0; i < tempCount; i++) remap[i] = -1;

            List<Vector3> finalPos = new List<Vector3>(bestSize);
            for (int i = 0; i < tempCount; i++)
            {
                if (compId[i] == bestComp)
                {
                    remap[i] = finalPos.Count;
                    finalPos.Add(tempPositions[i]);
                }
            }

            RouteNode[] nodes = new RouteNode[finalPos.Count];
            for (int i = 0; i < tempCount; i++)
            {
                int ni = remap[i];
                if (ni < 0) continue;
                List<int> srcNbs = adj[i];
                List<int> mapped = new List<int>(srcNbs.Count);
                for (int j = 0; j < srcNbs.Count; j++)
                {
                    int mn = remap[srcNbs[j]];
                    if (mn >= 0) mapped.Add(mn);
                }
                nodes[ni] = new RouteNode
                {
                    Position = finalPos[ni],
                    Neighbors = mapped.ToArray()
                };
            }

            s_nodes = nodes;
            s_builtForSeed = seed;
            s_isBuilt = true;

            float elapsedMs = (Time.realtimeSinceStartup - startTime) * 1000f;
            PiratesModule.LogInfo(string.Format("Built connected deep-ocean route graph: {0} nodes (from {1} raw) in {2:0.0} ms.",
                s_nodes.Length, tempCount, elapsedMs));
        }

        private static void BuildFallbackCircle()
        {
            const int count = 24;
            RouteNode[] nodes = new RouteNode[count];
            for (int i = 0; i < count; i++)
            {
                float ang = (float)i / count * Mathf.PI * 2f;
                nodes[i] = new RouteNode
                {
                    Position = new Vector3(Mathf.Cos(ang) * 4200f, SeaLevel, Mathf.Sin(ang) * 4200f),
                    Neighbors = new int[] { (i + 1) % count, (i + count - 1) % count }
                };
            }
            s_nodes = nodes;
        }

        private static long PackGridKey(int gx, int gz)
        {
            return ((long)gx << 32) ^ (uint)gz;
        }

        public static bool IsSegmentDeepWater(WorldGenerator wg, Vector3 a, Vector3 b, float step, float maxBedHeight)
        {
            float dist = Vector3.Distance(a, b);
            int steps = Mathf.Max(2, Mathf.CeilToInt(dist / step));
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                float x = Mathf.Lerp(a.x, b.x, t);
                float z = Mathf.Lerp(a.z, b.z, t);
                if (wg.GetHeight(x, z) >= maxBedHeight) return false;
            }
            return true;
        }

        public static bool IsDeepWater(float wx, float wz, float maxBedHeight)
        {
            WorldGenerator wg = WorldGenerator.instance;
            if (wg == null) return true;
            return wg.GetHeight(wx, wz) < maxBedHeight;
        }

        public static Vector3 GetNodePosition(int idx)
        {
            EnsureBuilt();
            if (s_nodes.Length == 0) return new Vector3(2500f, SeaLevel, 0f);
            return s_nodes[Mathf.Clamp(idx, 0, s_nodes.Length - 1)].Position;
        }

        public static int PickRandomRouteStart(out int nextNode)
        {
            EnsureBuilt();
            if (s_nodes.Length == 0)
            {
                nextNode = 0;
                return 0;
            }
            int idx = UnityEngine.Random.Range(0, s_nodes.Length);
            nextNode = PickNextWaypoint(idx, -1);
            return idx;
        }

        public static int PickNextWaypoint(int currentIdx, int prevIdx)
        {
            EnsureBuilt();
            if (s_nodes.Length == 0) return 0;
            currentIdx = Mathf.Clamp(currentIdx, 0, s_nodes.Length - 1);
            int[] nbs = s_nodes[currentIdx].Neighbors;
            if (nbs == null || nbs.Length == 0) return currentIdx;
            if (nbs.Length == 1) return nbs[0];

            // Prefer forward heading relative to previous waypoint with occasional branching
            Vector3 curPos = s_nodes[currentIdx].Position;
            Vector3 fwd = Vector3.zero;
            bool hasFwd = false;
            if (prevIdx >= 0 && prevIdx < s_nodes.Length && prevIdx != currentIdx)
            {
                fwd = curPos - s_nodes[prevIdx].Position;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1f)
                {
                    fwd.Normalize();
                    hasFwd = true;
                }
            }

            float totalWeight = 0f;
            float[] weights = new float[nbs.Length];
            for (int i = 0; i < nbs.Length; i++)
            {
                int nb = nbs[i];
                if (nb == prevIdx)
                {
                    weights[i] = 0.05f;
                }
                else if (hasFwd)
                {
                    Vector3 dir = s_nodes[nb].Position - curPos;
                    dir.y = 0f;
                    dir.Normalize();
                    float dot = Vector3.Dot(fwd, dir);
                    weights[i] = Mathf.Max(0.25f, (dot + 1.15f) * (dot + 1.15f));
                }
                else
                {
                    weights[i] = 1.0f;
                }
                totalWeight += weights[i];
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float acc = 0f;
            for (int i = 0; i < nbs.Length; i++)
            {
                acc += weights[i];
                if (roll <= acc) return nbs[i];
            }
            return nbs[0];
        }

        public static int FindClosestNode(Vector3 worldPos)
        {
            EnsureBuilt();
            if (s_nodes.Length == 0) return 0;
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < s_nodes.Length; i++)
            {
                float dx = s_nodes[i].Position.x - worldPos.x;
                float dz = s_nodes[i].Position.z - worldPos.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }

        public static Vector3 FindNearestDeepWaterPoint(Vector3 nearPos, float minDist, float maxDist)
        {
            WorldGenerator wg = WorldGenerator.instance;
            if (wg == null)
            {
                return new Vector3(nearPos.x + minDist, SeaLevel, nearPos.z);
            }

            // First try rings expanding outward from minDist to maxDist
            for (float r = minDist; r <= maxDist; r += 15f)
            {
                int samples = Mathf.Max(12, Mathf.CeilToInt(r * 0.35f));
                float baseAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                for (int i = 0; i < samples; i++)
                {
                    float ang = baseAng + (float)i / samples * Mathf.PI * 2f;
                    float x = nearPos.x + Mathf.Cos(ang) * r;
                    float z = nearPos.z + Mathf.Sin(ang) * r;
                    if (wg.GetHeight(x, z) < 21.5f && !IsNearAnyLeviathan(x, z, 54f))
                    {
                        bool room = true;
                        for (int k = 0; k < 4; k++)
                        {
                            float ka = k * Mathf.PI * 0.5f;
                            if (wg.GetHeight(x + Mathf.Cos(ka) * 18f, z + Mathf.Sin(ka) * 18f) >= 24.0f)
                            {
                                room = false;
                                break;
                            }
                        }
                        if (room)
                        {
                            return new Vector3(x, SeaLevel, z);
                        }
                    }
                }
            }

            // Fallback to closest graph node
            return GetNodePosition(FindClosestNode(nearPos));
        }
    }

    [HarmonyPatch(typeof(Leviathan), "Awake")]
    public static class Patch_Leviathan_Awake_TrackNaglfarAvoidance
    {
        public static void Postfix(Leviathan __instance)
        {
            OceanRouteNavigator.RegisterLeviathan(__instance);
        }
    }

    [HarmonyPatch(typeof(Leviathan), "OnDestroy")]
    public static class Patch_Leviathan_OnDestroy_TrackNaglfarAvoidance
    {
        public static void Prefix(Leviathan __instance)
        {
            OceanRouteNavigator.UnregisterLeviathan(__instance);
        }
    }
}
