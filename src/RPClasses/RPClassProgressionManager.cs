using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CoarstalsRPClasses
{
    public struct RPClassLevelRequirement
    {
        public int TargetLevel;
        public int RequiredXp;
        public string TrophyPrefab;

        public RPClassLevelRequirement(int targetLevel, int requiredXp, string trophyPrefab)
        {
            TargetLevel = targetLevel;
            RequiredXp = requiredXp;
            TrophyPrefab = trophyPrefab;
        }
    }

    /// <summary>
    /// Manages the 7-Level Class Progression system:
    /// - Biome-scaled combat XP from Monsters, Hunt Champions, and Bosses (shared within 40m party radius)
    /// - 100% XP cap per level gated by sacrificing 1 regional Elite Trophy inside the Class Tree [K]
    /// - Unlocked Class Levels (0..7) persist across Talent Respecs and Rebirth Scroll class changes!
    /// </summary>
    public static class RPClassProgressionManager
    {
        public const int MaxClassLevel = 7;
        public const string CustomDataLevelKey = "CRP_ClassLevel";
        public const string CustomDataXpKey = "CRP_ClassXP";
        public const string RpcGrantClassXp = "CRP_RPC_GrantClassXP";

        private static readonly RPClassLevelRequirement[] s_levelSteps = new RPClassLevelRequirement[]
        {
            new RPClassLevelRequirement(1, 250,    "TrophyGreydwarfBrute"), // Early Black Forest
            new RPClassLevelRequirement(2, 400,    "TrophyForestTroll"),    // Late Black Forest
            new RPClassLevelRequirement(3, 1250,   "TrophyDraugrElite"),    // Swamp
            new RPClassLevelRequirement(4, 6000,   "TrophySGolem"),         // Mountain
            new RPClassLevelRequirement(5, 25000,  "TrophyGoblinBrute"),    // Plains
            new RPClassLevelRequirement(6, 100000, "TrophyGjall"),          // Mistlands
            new RPClassLevelRequirement(7, 400000, "TrophyMorgen")          // Ashlands
        };

        private static readonly HashSet<string> s_passiveExcludedPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Boar", "Boar_piggy", "Deer", "Neck", "Hare", "Hen", "Chicken",
            "Wolf_cub", "Lox_Calf", "Asksvin_hatchling", "TrainingDummy",
            "Haldor", "Hildir", "BogWitch"
        };

        private static readonly Dictionary<int, Player> s_lastHitPlayerByVictim = new Dictionary<int, Player>();
        private static readonly Dictionary<int, float> s_lastHitTimeByVictim = new Dictionary<int, float>();
        private static readonly HashSet<int> s_xpAwardedVictims = new HashSet<int>();
        private static float s_nextCleanupTime;

        private static readonly MethodInfo s_invChangedMethod = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        // ====================================================================
        // STATE ACCESSORS
        // ====================================================================
        public static bool IsProgressionEnabled
        {
            get
            {
                return RPClassConfig.EnableClassProgression == null || RPClassConfig.EnableClassProgression.Value;
            }
        }

        public static int GetClassLevel(Player player)
        {
            if (player == null || player.m_customData == null) return 0;
            string raw;
            if (player.m_customData.TryGetValue(CustomDataLevelKey, out raw) && !string.IsNullOrEmpty(raw))
            {
                int parsed;
                if (int.TryParse(raw, out parsed))
                {
                    return Mathf.Clamp(parsed, 0, MaxClassLevel);
                }
            }
            return 0;
        }

        public static int GetCurrentXp(Player player)
        {
            if (player == null || player.m_customData == null) return 0;
            int level = GetClassLevel(player);
            if (level >= MaxClassLevel) return 0;

            int req = GetRequiredXpForNextLevel(level);
            string raw;
            if (player.m_customData.TryGetValue(CustomDataXpKey, out raw) && !string.IsNullOrEmpty(raw))
            {
                int parsed;
                if (int.TryParse(raw, out parsed))
                {
                    return Mathf.Clamp(parsed, 0, req);
                }
            }
            return 0;
        }

        public static void SetClassLevelAndXp(Player player, int level, int xp)
        {
            if (player == null || player.m_customData == null) return;
            int clampedLv = Mathf.Clamp(level, 0, MaxClassLevel);
            int maxForStep = clampedLv >= MaxClassLevel ? 0 : GetRequiredXpForNextLevel(clampedLv);
            int clampedXp = Mathf.Clamp(xp, 0, maxForStep);

            player.m_customData[CustomDataLevelKey] = clampedLv.ToString();
            player.m_customData[CustomDataXpKey] = clampedXp.ToString();
            RPClassEvolutionManager.InvalidateCache();
        }

        public static int GetRequiredXpForNextLevel(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= s_levelSteps.Length) return 0;
            return s_levelSteps[currentLevel].RequiredXp;
        }

        public static string GetRequiredTrophyPrefabForNextLevel(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= s_levelSteps.Length) return "";
            return s_levelSteps[currentLevel].TrophyPrefab;
        }

        public static bool IsAtXpCapWaitingForBreakthrough(Player player)
        {
            if (player == null) return false;
            int lv = GetClassLevel(player);
            if (lv >= MaxClassLevel) return false;
            int req = GetRequiredXpForNextLevel(lv);
            return req > 0 && GetCurrentXp(player) >= req;
        }

        // ====================================================================
        // TROPHY HELPERS & BREAKTHROUGH EXECUTION
        // ====================================================================
        public static ItemDrop GetTrophyItemDrop(string trophyPrefabName)
        {
            if (string.IsNullOrEmpty(trophyPrefabName)) return null;
            if (ObjectDB.instance != null)
            {
                GameObject prefab = ObjectDB.instance.GetItemPrefab(trophyPrefabName);
                if (prefab != null) return prefab.GetComponent<ItemDrop>();
            }
            if (ZNetScene.instance != null)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(trophyPrefabName);
                if (prefab != null) return prefab.GetComponent<ItemDrop>();
            }
            return null;
        }

        public static Sprite GetTrophyIcon(string trophyPrefabName)
        {
            ItemDrop drop = GetTrophyItemDrop(trophyPrefabName);
            if (drop != null && drop.m_itemData != null)
            {
                try
                {
                    return drop.m_itemData.GetIcon();
                }
                catch
                {
                }
            }
            return null;
        }

        public static string GetLocalizedTrophyName(string trophyPrefabName)
        {
            ItemDrop drop = GetTrophyItemDrop(trophyPrefabName);
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                string token = drop.m_itemData.m_shared.m_name;
                if (Localization.instance != null && !string.IsNullOrEmpty(token))
                {
                    return Localization.instance.Localize(token);
                }
                return token;
            }
            return trophyPrefabName;
        }

        public static int CountTrophyInInventory(Player player, string trophyPrefabName)
        {
            if (player == null || string.IsNullOrEmpty(trophyPrefabName)) return 0;
            Inventory inv = player.GetInventory();
            if (inv == null) return 0;

            ItemDrop refDrop = GetTrophyItemDrop(trophyPrefabName);
            string targetSharedName = (refDrop != null && refDrop.m_itemData != null && refDrop.m_itemData.m_shared != null)
                ? refDrop.m_itemData.m_shared.m_name
                : "";

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items == null) return 0;

            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it == null || it.m_shared == null) continue;
                string pName = it.m_dropPrefab != null ? it.m_dropPrefab.name : "";
                if (string.Equals(pName, trophyPrefabName, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(targetSharedName) && string.Equals(it.m_shared.m_name, targetSharedName, StringComparison.Ordinal)))
                {
                    count += Mathf.Max(0, it.m_stack);
                }
            }
            return count;
        }

        private static bool ConsumeOneTrophy(Player player, string trophyPrefabName)
        {
            if (player == null || string.IsNullOrEmpty(trophyPrefabName)) return false;
            Inventory inv = player.GetInventory();
            if (inv == null) return false;

            ItemDrop refDrop = GetTrophyItemDrop(trophyPrefabName);
            string targetSharedName = (refDrop != null && refDrop.m_itemData != null && refDrop.m_itemData.m_shared != null)
                ? refDrop.m_itemData.m_shared.m_name
                : "";

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items == null) return false;

            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it == null || it.m_shared == null || it.m_stack <= 0) continue;
                string pName = it.m_dropPrefab != null ? it.m_dropPrefab.name : "";
                if (string.Equals(pName, trophyPrefabName, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(targetSharedName) && string.Equals(it.m_shared.m_name, targetSharedName, StringComparison.Ordinal)))
                {
                    inv.RemoveOneItem(it);
                    if (s_invChangedMethod != null)
                    {
                        try { s_invChangedMethod.Invoke(inv, null); } catch { }
                    }
                    return true;
                }
            }
            return false;
        }

        public static bool CanPerformBreakthrough(Player player)
        {
            if (player == null || !IsProgressionEnabled) return false;
            int lv = GetClassLevel(player);
            if (lv >= MaxClassLevel) return false;
            if (!IsAtXpCapWaitingForBreakthrough(player)) return false;

            string trophy = GetRequiredTrophyPrefabForNextLevel(lv);
            if (player.NoCostCheat()) return true;
            return CountTrophyInInventory(player, trophy) >= 1;
        }

        public static bool TryPerformBreakthrough(Player player)
        {
            if (player == null || !IsProgressionEnabled) return false;
            int lv = GetClassLevel(player);
            if (lv >= MaxClassLevel) return false;
            if (!IsAtXpCapWaitingForBreakthrough(player)) return false;

            string trophy = GetRequiredTrophyPrefabForNextLevel(lv);
            if (!player.NoCostCheat())
            {
                if (!ConsumeOneTrophy(player, trophy))
                {
                    if (Localization.instance != null)
                    {
                        string tName = GetLocalizedTrophyName(trophy);
                        string msg = string.Format(Localization.instance.Localize("$rp_prog_msg_missing_trophy"), tName);
                        player.Message(MessageHud.MessageType.Center, msg, 0, GetTrophyIcon(trophy));
                    }
                    return false;
                }
            }

            int newLevel = lv + 1;
            SetClassLevelAndXp(player, newLevel, 0);

            PlayBreakthroughFeedback(player, newLevel);
            return true;
        }

        // ====================================================================
        // XP AWARDING & BIOME / MONSTER XP TABLE
        // ====================================================================
        public static void GrantXpLocal(Player player, int rawXp)
        {
            if (player == null || player.IsDead() || rawXp <= 0) return;
            if (!IsProgressionEnabled) return;

            RPClassType cls = RPPlayerClassManager.GetPlayerClass(player);
            if (cls == RPClassType.None) return;

            int lv = GetClassLevel(player);
            if (lv >= MaxClassLevel) return;

            int req = GetRequiredXpForNextLevel(lv);
            if (req <= 0) return;

            int before = GetCurrentXp(player);
            if (before >= req) return; // Hard-capped at 100% until Trophy Breakthrough!

            float mult = RPClassConfig.ClassXpMultiplier != null ? Mathf.Max(0.05f, RPClassConfig.ClassXpMultiplier.Value) : 1.0f;
            int scaledAdd = Mathf.Max(1, Mathf.RoundToInt(rawXp * mult));
            int after = Mathf.Min(req, before + scaledAdd);

            player.m_customData[CustomDataXpKey] = after.ToString();

            // Triumphant center notification ONLY at the exact moment XP hits 100%!
            if (before < req && after >= req && Localization.instance != null)
            {
                string trophyPrefab = GetRequiredTrophyPrefabForNextLevel(lv);
                string trophyName = GetLocalizedTrophyName(trophyPrefab);
                string keyStr = RPClassConfig.OpenClassTreeHotkey != null ? RPClassConfig.OpenClassTreeHotkey.Value.ToString() : "K";
                string msg = string.Format(Localization.instance.Localize("$rp_prog_msg_ready_breakthrough"), lv + 1, trophyName, keyStr);
                player.Message(MessageHud.MessageType.Center, msg, 0, GetTrophyIcon(trophyPrefab));
                PlayCapReachedChime(player.transform.position);
            }
        }

        private static Heightmap.Biome ResolveWorldBiome(Vector3 pos)
        {
            if (WorldGenerator.instance != null)
            {
                try
                {
                    Heightmap.Biome b = WorldGenerator.instance.GetBiome(pos.x, pos.z);
                    if (b != Heightmap.Biome.None) return b;
                }
                catch
                {
                }
            }
            return Heightmap.FindBiome(pos);
        }

        public static int ComputeKillXp(Character victim)
        {
            if (victim == null || victim.IsPlayer() || victim.IsTamed()) return 0;

            string prefab = Utils.GetPrefabName(victim.gameObject);
            if (string.IsNullOrEmpty(prefab)) return 0;
            if (s_passiveExcludedPrefabs.Contains(prefab)) return 0;
            if (prefab.StartsWith("Skeleton_Friendly", StringComparison.OrdinalIgnoreCase)) return 0;
            if (RPSorcererEvolutionCombat.IsFriendlySummonedSkeleton(victim, null)) return 0;

            Heightmap.Biome biome = ResolveWorldBiome(victim.transform.position);

            // 1. Hunt Champions (exact biome-tiered payout!)
            if (CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(victim))
            {
                switch (biome)
                {
                    case Heightmap.Biome.Meadows:     return 10;
                    case Heightmap.Biome.BlackForest: return 25;
                    case Heightmap.Biome.Swamp:       return 150;
                    case Heightmap.Biome.Mountain:    return 750;
                    case Heightmap.Biome.Plains:      return 3000;
                    case Heightmap.Biome.Mistlands:   return 12000;
                    case Heightmap.Biome.AshLands:
                    case Heightmap.Biome.DeepNorth:   return 50000;
                    default:                          return 25;
                }
            }

            // 2. Bosses & Hildir Mini-Bosses
            string low = prefab.ToLowerInvariant();
            switch (low)
            {
                case "eikthyr":                return 15;
                case "gd_king":                return 50;
                case "bonemass":               return 300;
                case "dragon":                 return 1500;
                case "goblinking":             return 6000;
                case "seekerqueen":            return 25000;
                case "fader":                  return 100000;
                case "skeleton_hildir":        return 150;
                case "fenring_cultist_hildir": return 800;
                case "goblinbrutebros":
                case "goblinshaman_hildir":    return 3500;
            }

            // 3. Exact Monster Species XP Table
            int baseXp = 0;
            switch (low)
            {
                // Black Forest
                case "greydwarf":        baseXp = 1; break;
                case "greydwarf_shaman": baseXp = 2; break;
                case "greydwarf_elite":  baseXp = 3; break;
                case "troll":            baseXp = 5; break;
                case "bjorn":            baseXp = 5; break;

                // Skeletons & Ghosts (context-sensitive between Black Forest Burial Chambers & Swamps!)
                case "skeleton":
                    baseXp = (biome == Heightmap.Biome.Swamp) ? 10 : 1;
                    break;
                case "skeleton_poison":
                    baseXp = (biome == Heightmap.Biome.Swamp) ? 15 : 3;
                    break;
                case "ghost":
                    baseXp = 50;
                    break;

                // Swamp
                case "draugr":
                case "draugr_ranged":
                case "leech":
                case "blob":
                case "surtling":
                    baseXp = 15;
                    break;
                case "draugr_elite":
                case "blobelite":
                    baseXp = 25;
                    break;
                case "wraith":
                    baseXp = 75;
                    break;
                case "abomination":
                case "unbjorn":
                    baseXp = 100;
                    break;

                // Ocean
                case "serpent":
                    baseXp = 120;
                    break;

                // Mountain
                case "bat":
                    baseXp = 15;
                    break;
                case "wolf":
                case "hatchling":
                case "ulv":
                    baseXp = 75;
                    break;
                case "fenring":
                case "fenring_cultist":
                    baseXp = 150;
                    break;
                case "stonegolem":
                    baseXp = 400;
                    break;

                // Plains
                case "goblin":
                case "goblinarcher":
                case "deathsquito":
                    baseXp = 300;
                    break;
                case "blobtar":
                    baseXp = 400;
                    break;
                case "goblinshaman":
                    baseXp = 500;
                    break;
                case "lox":
                    baseXp = 800;
                    break;
                case "goblinbrute":
                    baseXp = 1200;
                    break;

                // Mistlands
                case "seekerbrood":
                    baseXp = 200;
                    break;
                case "tick":
                    baseXp = 400;
                    break;
                case "seeker":
                case "dverger":
                case "dvergermage":
                case "dvergermagefire":
                case "dvergermageice":
                case "dvergermagesupport":
                    baseXp = 1200;
                    break;
                case "seekerbrute":
                    baseXp = 3500;
                    break;
                case "gjall":
                    baseXp = 5000;
                    break;

                // Ashlands
                case "volture":
                case "charred_twitcher":
                case "bloblava":
                    baseXp = 3000;
                    break;
                case "charred_melee":
                case "charred_archer":
                case "charred_mage":
                    baseXp = 5000;
                    break;
                case "asksvin":
                    baseXp = 8000;
                    break;
                case "fallenvalkyrie":
                case "morgen":
                case "bonemawserpent":
                    baseXp = 20000;
                    break;

                default:
                    // Modded hostile monster fallback by biome (never awards XP in Meadows to passive wildlife)
                    if (victim.GetComponent<MonsterAI>() != null)
                    {
                        switch (biome)
                        {
                            case Heightmap.Biome.BlackForest: baseXp = 1; break;
                            case Heightmap.Biome.Swamp:       baseXp = 15; break;
                            case Heightmap.Biome.Mountain:    baseXp = 75; break;
                            case Heightmap.Biome.Plains:      baseXp = 300; break;
                            case Heightmap.Biome.Mistlands:   baseXp = 1200; break;
                            case Heightmap.Biome.AshLands:
                            case Heightmap.Biome.DeepNorth:   baseXp = 5000; break;
                        }
                    }
                    break;
            }

            if (baseXp <= 0) return 0;

            // Star scaling for non-boss enemies (1★ = x1.5, 2★+ = x2.0)
            if (!victim.IsBoss())
            {
                int stars = victim.GetLevel();
                if (stars == 2)
                {
                    baseXp = Mathf.Max(baseXp + 1, Mathf.RoundToInt(baseXp * 1.5f));
                }
                else if (stars >= 3)
                {
                    baseXp *= 2;
                }
            }

            return baseXp;
        }

        // ====================================================================
        // AUDIO & VFX FEEDBACK
        // ====================================================================
        private static void PlayCapReachedChime(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            GameObject sfx = ZNetScene.instance.GetPrefab("sfx_gui_craftitem_cauldron_end");
            if (sfx == null) sfx = ZNetScene.instance.GetPrefab("sfx_coins_placed");
            if (sfx != null)
            {
                UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.2f, Quaternion.identity);
            }
        }

        private static void PlayBreakthroughFeedback(Player player, int newLevel)
        {
            if (player == null) return;

            if (Localization.instance != null)
            {
                string msg = string.Format(Localization.instance.Localize("$rp_prog_msg_level_up"), newLevel);
                RPClassType cls = RPPlayerClassManager.GetPlayerClass(player);
                player.Message(MessageHud.MessageType.Center, msg, 0, RPIcons.GetClassIcon(cls));
            }

            if (ZNetScene.instance != null)
            {
                string[] sfxNames = new string[] { "sfx_dverger_heal_finish", "sfx_gui_craftitem_cauldron_end", "sfx_coins_placed" };
                for (int i = 0; i < sfxNames.Length; i++)
                {
                    GameObject sfx = ZNetScene.instance.GetPrefab(sfxNames[i]);
                    if (sfx != null)
                    {
                        UnityEngine.Object.Instantiate(sfx, player.transform.position + Vector3.up * 1.2f, Quaternion.identity);
                        break;
                    }
                }
            }

            RPSorcererEvolutionCombat.SpawnArcaneBurstVfx(player.transform.position + Vector3.up * 1.0f, 3.8f, 44, necroticGreen: false);
        }

        // ====================================================================
        // HARMONY PATCHES FOR XP TRACKING & CO-OP DISTRIBUTION
        // ====================================================================
        [HarmonyPatch(typeof(Player), "Awake")]
        public static class Patch_Player_Awake_ProgressionRpc
        {
            public static void Postfix(Player __instance)
            {
                if (__instance == null) return;
                ZNetView nv = RPPlayerClassManager.GetNetView(__instance);
                if (nv == null || !nv.IsValid()) return;

                nv.Register<int>(RpcGrantClassXp, delegate (long sender, int xpAmount)
                {
                    if (__instance == Player.m_localPlayer)
                    {
                        GrantXpLocal(__instance, xpAmount);
                    }
                });
            }
        }

        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        public static class Patch_Character_RPC_Damage_TrackKiller
        {
            public static void Prefix(Character __instance, HitData hit)
            {
                if (__instance == null || hit == null || __instance.IsPlayer()) return;

                Character atk = hit.GetAttacker();
                Player atkPlayer = atk as Player;
                if (atkPlayer == null && atk != null && Player.m_localPlayer != null &&
                    RPSorcererEvolutionCombat.IsFriendlySummonedSkeleton(atk, Player.m_localPlayer))
                {
                    atkPlayer = Player.m_localPlayer;
                }

                if (atkPlayer != null)
                {
                    int id = __instance.GetInstanceID();
                    s_lastHitPlayerByVictim[id] = atkPlayer;
                    s_lastHitTimeByVictim[id] = Time.time;
                }
            }
        }

        [HarmonyPatch(typeof(Character), "OnDeath")]
        public static class Patch_Character_OnDeath_AwardClassXp
        {
            public static void Prefix(Character __instance)
            {
                if (__instance == null || __instance.IsPlayer() || !IsProgressionEnabled) return;

                int id = __instance.GetInstanceID();
                if (s_xpAwardedVictims.Contains(id)) return;

                ZNetView znv = RPPlayerClassManager.GetNetView(__instance);
                if (znv != null && znv.IsValid() && !znv.IsOwner()) return;

                if (Time.time >= s_nextCleanupTime)
                {
                    s_nextCleanupTime = Time.time + 45f;
                    if (s_xpAwardedVictims.Count > 512) s_xpAwardedVictims.Clear();
                    List<int> expired = null;
                    foreach (KeyValuePair<int, float> kv in s_lastHitTimeByVictim)
                    {
                        if (Time.time - kv.Value > 60f)
                        {
                            if (expired == null) expired = new List<int>();
                            expired.Add(kv.Key);
                        }
                    }
                    if (expired != null)
                    {
                        for (int i = 0; i < expired.Count; i++)
                        {
                            s_lastHitTimeByVictim.Remove(expired[i]);
                            s_lastHitPlayerByVictim.Remove(expired[i]);
                        }
                    }
                }

                int xp = ComputeKillXp(__instance);
                if (xp <= 0) return;

                Vector3 deathPos = __instance.transform.position;
                Player lastAttacker = null;
                float hitTime;
                if (s_lastHitTimeByVictim.TryGetValue(id, out hitTime) && Time.time - hitTime <= 30f)
                {
                    s_lastHitPlayerByVictim.TryGetValue(id, out lastAttacker);
                }

                List<Player> allPlayers = Player.GetAllPlayers();
                if (allPlayers == null || allPlayers.Count == 0) return;

                // Require either a player within 40m OR a player who recently damaged this enemy (prevents AFK cross-map infighting XP)
                bool anyPlayerInvolved = lastAttacker != null;
                if (!anyPlayerInvolved)
                {
                    for (int i = 0; i < allPlayers.Count; i++)
                    {
                        Player p = allPlayers[i];
                        if (p != null && !p.IsDead() && Vector3.Distance(p.transform.position, deathPos) <= 40f)
                        {
                            anyPlayerInvolved = true;
                            break;
                        }
                    }
                }
                if (!anyPlayerInvolved) return;

                s_xpAwardedVictims.Add(id);

                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player p = allPlayers[i];
                    if (p == null || p.IsDead()) continue;

                    float dist = Vector3.Distance(p.transform.position, deathPos);
                    bool inPartyRange = dist <= 40f;
                    bool isSniperAttacker = (p == lastAttacker && dist <= 95f);
                    if (!inPartyRange && !isSniperAttacker) continue;

                    if (p == Player.m_localPlayer)
                    {
                        GrantXpLocal(p, xp);
                    }
                    else
                    {
                        ZNetView pnv = RPPlayerClassManager.GetNetView(p);
                        if (pnv != null && pnv.IsValid())
                        {
                            pnv.InvokeRPC(RpcGrantClassXp, xp);
                        }
                    }
                }
            }
        }
    }
}
