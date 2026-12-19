using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Homestead
{
    /// <summary>
    /// Controls building permissions inside dungeons and protected world locations:
    /// - Unlocks building pieces inside normal dungeons and already-cleansed Cursed Dungeons.
    /// - Blocks building inside active Sealed Cursed Dungeons until the Curse Warden is slain.
    /// - Allows building near vanilla protected locations (Sacrificial Stones, Haldor, Hildir, Bog Witch)
    ///   and inside the outer 12.9m..23.0m Casino Sanctuary Dome courtyard, while strictly preserving
    ///   no-build & anti-dismantle protection inside the 3-story Casino building itself.
    /// </summary>
    public static class BuildingFreedomSystem
    {
        private static readonly Dictionary<int, bool> s_origAllowedInDungeons = new Dictionary<int, bool>();

        private static int s_cachedCellX = int.MinValue;
        private static int s_cachedCellZ = int.MinValue;
        private static float s_cachedUntilTime = -1f;
        private static bool s_cachedActiveCursedResult;

        public static void Init()
        {
            PieceManager.OnPiecesRegistered -= ApplyPieceDungeonRules;
            PieceManager.OnPiecesRegistered += ApplyPieceDungeonRules;
            ApplyPieceDungeonRules();
        }

        public static void Shutdown()
        {
            PieceManager.OnPiecesRegistered -= ApplyPieceDungeonRules;
            RestoreVanillaPieceDungeonRules();
            InvalidateDungeonCache();
        }

        public static void InvalidateDungeonCache()
        {
            s_cachedUntilTime = -1f;
            s_cachedCellX = int.MinValue;
            s_cachedCellZ = int.MinValue;
            s_cachedActiveCursedResult = false;
        }

        public static void ApplyPieceDungeonRules()
        {
            bool allowInDungeons = HomesteadModule.IsBuildingActive &&
                                   HomesteadConfig.AllowBuildInDungeons != null &&
                                   HomesteadConfig.AllowBuildInDungeons.Value;

            List<PieceTable> tables = CollectAllPieceTables();
            for (int t = 0; t < tables.Count; t++)
            {
                PieceTable table = tables[t];
                if (table == null || table.m_pieces == null) continue;

                for (int i = 0; i < table.m_pieces.Count; i++)
                {
                    GameObject go = table.m_pieces[i];
                    if (go == null) continue;

                    Piece p = go.GetComponent<Piece>();
                    if (p == null) continue;

                    int id = p.GetInstanceID();
                    bool origVal;
                    if (!s_origAllowedInDungeons.TryGetValue(id, out origVal))
                    {
                        origVal = p.m_allowedInDungeons;
                        s_origAllowedInDungeons[id] = origVal;
                    }

                    p.m_allowedInDungeons = allowInDungeons ? true : origVal;
                }
            }
        }

        public static void RestoreVanillaPieceDungeonRules()
        {
            List<PieceTable> tables = CollectAllPieceTables();
            for (int t = 0; t < tables.Count; t++)
            {
                PieceTable table = tables[t];
                if (table == null || table.m_pieces == null) continue;

                for (int i = 0; i < table.m_pieces.Count; i++)
                {
                    GameObject go = table.m_pieces[i];
                    if (go == null) continue;

                    Piece p = go.GetComponent<Piece>();
                    if (p == null) continue;

                    bool origVal;
                    if (s_origAllowedInDungeons.TryGetValue(p.GetInstanceID(), out origVal))
                    {
                        p.m_allowedInDungeons = origVal;
                    }
                }
            }
        }

        internal static List<PieceTable> CollectAllPieceTables()
        {
            List<PieceTable> result = new List<PieceTable>();

            if (ObjectDB.instance != null && ObjectDB.instance.m_items != null)
            {
                List<GameObject> items = ObjectDB.instance.m_items;
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject itemGo = items[i];
                    if (itemGo == null) continue;
                    ItemDrop drop = itemGo.GetComponent<ItemDrop>();
                    if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null) continue;

                    PieceTable pt = drop.m_itemData.m_shared.m_buildPieces;
                    if (pt != null && !result.Contains(pt))
                    {
                        result.Add(pt);
                    }
                }
            }

            if (PieceManager.Instance != null)
            {
                List<PieceTable> jotunnTables = PieceManager.Instance.GetPieceTables();
                if (jotunnTables != null)
                {
                    for (int i = 0; i < jotunnTables.Count; i++)
                    {
                        PieceTable pt = jotunnTables[i];
                        if (pt != null && !result.Contains(pt))
                        {
                            result.Add(pt);
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Fast O(1)-cached check returning true ONLY when `worldPos` is inside an active Sealed Cursed Dungeon
        /// whose Curse Warden has not yet been slain.
        /// </summary>
        public static bool IsPointInsideActiveSealedCursedDungeon(Vector3 worldPos)
        {
            if (worldPos.y < 3000f) return false;

            if (FinalModulesConfig.EnableEnemyOverhaul == null || !FinalModulesConfig.EnableEnemyOverhaul.Value)
            {
                return false;
            }
            if (CoarstalsEnemyOverhaul.EnemyOverhaulConfig.EnableCursedDungeons == null ||
                !CoarstalsEnemyOverhaul.EnemyOverhaulConfig.EnableCursedDungeons.Value)
            {
                return false;
            }

            int cellX = Mathf.RoundToInt(worldPos.x / 64f);
            int cellZ = Mathf.RoundToInt(worldPos.z / 64f);
            float now = Time.unscaledTime;

            if (now <= s_cachedUntilTime && cellX == s_cachedCellX && cellZ == s_cachedCellZ)
            {
                return s_cachedActiveCursedResult;
            }

            bool isSealedCursed = false;
            try
            {
                CoarstalsEnemyOverhaul.CursedDungeonSystem.DungeonAnchor anchor;
                if (CoarstalsEnemyOverhaul.CursedDungeonSystem.TryResolveDungeonAt(worldPos, out anchor) && anchor.IsValid)
                {
                    int state = CoarstalsEnemyOverhaul.CursedDungeonSystem.GetOrInitDungeonCurseState(anchor);
                    isSealedCursed = (state == CoarstalsEnemyOverhaul.CursedDungeonSystem.StateCursedActive);
                }
            }
            catch
            {
                isSealedCursed = false;
            }

            s_cachedCellX = cellX;
            s_cachedCellZ = cellZ;
            s_cachedUntilTime = now + 0.20f;
            s_cachedActiveCursedResult = isSealedCursed;
            return isSealedCursed;
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "Awake", new Type[0])]
    public static class Patch_ObjectDB_Awake_HomesteadRules
    {
        public static void Postfix()
        {
            BuildingFreedomSystem.ApplyPieceDungeonRules();
            HomesteadFarmingSystem.ApplyCultivatorAndPlantRules();
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB", new Type[] { typeof(ObjectDB) })]
    public static class Patch_ObjectDB_CopyOtherDB_HomesteadRules
    {
        public static void Postfix()
        {
            BuildingFreedomSystem.ApplyPieceDungeonRules();
            HomesteadFarmingSystem.ApplyCultivatorAndPlantRules();
        }
    }

    [HarmonyPatch(typeof(Location), "IsInsideNoBuildLocation", new Type[] { typeof(Vector3) })]
    public static class Patch_Location_IsInsideNoBuildLocation_BuildingFreedom
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Vector3 point, ref bool __result)
        {
            // 1) Inside the physical 3-story Casino building walls & entrance stairs: ALWAYS block building & dismantling!
            if (DvergrCasino.CasinoModule.IsActive &&
                DvergrCasino.CasinoBarrierAndProtection.IsPositionInsideAnyCasinoBuilding(point, 0.45f))
            {
                __result = true;
                return;
            }

            // 2) Inside an active Sealed Cursed Dungeon while the Curse Warden is alive: block building portals/walls!
            if (HomesteadModule.IsBuildingActive &&
                HomesteadConfig.BlockBuildInActiveCursedDungeons != null &&
                HomesteadConfig.BlockBuildInActiveCursedDungeons.Value &&
                BuildingFreedomSystem.IsPointInsideActiveSealedCursedDungeon(point))
            {
                __result = true;
                return;
            }

            // 3) Near vanilla no-build locations (Start Temple, Haldor, Hildir, Bog Witch) & outer Casino dome courtyard: allow building!
            if (HomesteadModule.IsBuildingActive &&
                HomesteadConfig.AllowBuildInProtectedLocations != null &&
                HomesteadConfig.AllowBuildInProtectedLocations.Value)
            {
                __result = false;
            }
        }
    }
}
