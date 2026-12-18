using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace DvergrCasino
{
    public struct EnchantTrophyCatalogEntry
    {
        public int Index;
        public string PrefabName;
        public string SharedNameToken;
        public int BossTierIndex;
        public string ElemToken;
        public bool RequiresQueenDefeated;
    }

    public struct BossTrophyCatalogEntry
    {
        public int Index;
        public string PrefabName;
        public string SharedNameToken;
        public int BossTierIndex;
        public string ElemToken;
        public string DefeatedGlobalKey;
    }

    public struct GemstoneCatalogEntry
    {
        public int PoolIndex; // 0 = Ashlands (post-Fader), 1 = Deep North (post-FrozenKing)
        public int SlotIndex;
        public string CandidatePrefabName;
        public string SharedNameToken;
        public string SharedDescToken;
    }

    /// <summary>
    /// 3rd-Floor Hazardor Sanctum of Relics System & Server-Synced Stock Manager:
    /// - Tab 0 (Sacred Idols): All 16 Blessed Idols & 16 Idols of Destruction (5/5 stock per biome tier, refilled by slaying that biome's Boss).
    /// - Tab 1 (Enchantment Trophies): All 7 Mob Trophies for Boss Soul Enchantment upgrades Lv. I..V (x1 / x5 buy buttons, unlimited stock).
    /// - Tab 2 (Gemstones): 3 Ashlands Gemstones (unlocked after Fader, 5/5 shared stock refilled by Fader) &
    ///   4 Deep North Ancient Gemstones (unlocked after The Frozen King, 5/5 shared stock refilled by The Frozen King).
    /// - Beggar Branch B ("Fortune's Favorite") receives a -15% Chip discount across Hazardor's entire shop.
    /// </summary>
    public static class HazardorIdolShopSystem
    {
        public const int TierCount = 8;
        public const int BossTrophyCount = 7;
        public const int GemPoolCount = 2; // 0 = Ashlands, 1 = Deep North

        public const string GlobalKeyUsedPrefix = "cas_idolused_t";
        public const string GlobalKeyBossTrophyUsedPrefix = "cas_bosstrophyused_b";
        public const string GlobalKeyGemUsedPrefix = "cas_gemused_p";

        public const string RpcRequestBuyIdol = "CAS_ReqBuyIdol";
        public const string RpcBuyIdolResponse = "CAS_ResBuyIdol";
        public const string RpcBossRestockNotice = "CAS_BossRestockNotice";
        public const string RpcRequestBuyGem = "CAS_ReqBuyGem";
        public const string RpcBuyGemResponse = "CAS_ResBuyGem";
        public const string RpcGemRestockNotice = "CAS_GemRestockNotice";
        public const string RpcConsumeIdolStock = "CAS_ConsumeIdolStock";
        public const string RpcConsumeGemStock = "CAS_ConsumeGemStock";
        public const string RpcConsumeBossTrophyStock = "CAS_ConsumeBossTrophy";
        public const string RpcPaidRestockAll = "CAS_PaidRestockAll";
        public const string RpcPaidRestockNotice = "CAS_PaidRestockNotice";

        public static readonly EnchantTrophyCatalogEntry[] TrophyCatalog = new EnchantTrophyCatalogEntry[7]
        {
            new EnchantTrophyCatalogEntry { Index = 0, PrefabName = "TrophyDeer",        SharedNameToken = "$item_trophy_deer",        BossTierIndex = 0, ElemToken = "$cas_shop_elem_eikthyr",  RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 1, PrefabName = "TrophyForestTroll", SharedNameToken = "$item_trophy_foresttroll", BossTierIndex = 1, ElemToken = "$cas_shop_elem_elder",    RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 2, PrefabName = "TrophyBlob",        SharedNameToken = "$item_trophy_blob",        BossTierIndex = 2, ElemToken = "$cas_shop_elem_bonemass", RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 3, PrefabName = "TrophyHatchling",   SharedNameToken = "$item_trophy_hatchling",   BossTierIndex = 3, ElemToken = "$cas_shop_elem_moder",    RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 4, PrefabName = "TrophyDeathsquito", SharedNameToken = "$item_trophy_deathsquito", BossTierIndex = 4, ElemToken = "$cas_shop_elem_yagluth",  RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 5, PrefabName = "TrophySeeker",      SharedNameToken = "$item_trophy_seeker",      BossTierIndex = 5, ElemToken = "$cas_shop_elem_queen",    RequiresQueenDefeated = false },
            new EnchantTrophyCatalogEntry { Index = 6, PrefabName = "TrophyAsksvin",     SharedNameToken = "$item_trophy_asksvin",     BossTierIndex = 6, ElemToken = "$cas_shop_elem_fader",    RequiresQueenDefeated = true  }
        };

        public static readonly BossTrophyCatalogEntry[] BossTrophyCatalog = new BossTrophyCatalogEntry[BossTrophyCount]
        {
            new BossTrophyCatalogEntry { Index = 0, PrefabName = "TrophyEikthyr",     SharedNameToken = "$item_trophy_eikthyr",     BossTierIndex = 0, ElemToken = "$cas_shop_elem_eikthyr",  DefeatedGlobalKey = "defeated_eikthyr"    },
            new BossTrophyCatalogEntry { Index = 1, PrefabName = "TrophyTheElder",    SharedNameToken = "$item_trophy_elder",       BossTierIndex = 1, ElemToken = "$cas_shop_elem_elder",    DefeatedGlobalKey = "defeated_gdking"     },
            new BossTrophyCatalogEntry { Index = 2, PrefabName = "TrophyBonemass",    SharedNameToken = "$item_trophy_bonemass",    BossTierIndex = 2, ElemToken = "$cas_shop_elem_bonemass", DefeatedGlobalKey = "defeated_bonemass"   },
            new BossTrophyCatalogEntry { Index = 3, PrefabName = "TrophyDragonQueen", SharedNameToken = "$item_trophy_dragonqueen", BossTierIndex = 3, ElemToken = "$cas_shop_elem_moder",    DefeatedGlobalKey = "defeated_dragon"     },
            new BossTrophyCatalogEntry { Index = 4, PrefabName = "TrophyGoblinKing",  SharedNameToken = "$item_trophy_goblinking",  BossTierIndex = 4, ElemToken = "$cas_shop_elem_yagluth",  DefeatedGlobalKey = "defeated_goblinking" },
            new BossTrophyCatalogEntry { Index = 5, PrefabName = "TrophySeekerQueen", SharedNameToken = "$item_trophy_seekerqueen", BossTierIndex = 5, ElemToken = "$cas_shop_elem_queen",    DefeatedGlobalKey = "defeated_queen"      },
            new BossTrophyCatalogEntry { Index = 6, PrefabName = "TrophyFader",       SharedNameToken = "$item_trophy_fader",       BossTierIndex = 6, ElemToken = "$cas_shop_elem_fader",    DefeatedGlobalKey = "defeated_fader"      }
        };

        public static readonly GemstoneCatalogEntry[] AshlandsGemCatalog = new GemstoneCatalogEntry[3]
        {
            new GemstoneCatalogEntry { PoolIndex = 0, SlotIndex = 0, CandidatePrefabName = "GemstoneGreen", SharedNameToken = "$item_gemstone_green", SharedDescToken = "$item_gemstone_green_description" },
            new GemstoneCatalogEntry { PoolIndex = 0, SlotIndex = 1, CandidatePrefabName = "GemstoneBlue",  SharedNameToken = "$item_gemstone_blue",  SharedDescToken = "$item_gemstone_blue_description"  },
            new GemstoneCatalogEntry { PoolIndex = 0, SlotIndex = 2, CandidatePrefabName = "GemstoneRed",   SharedNameToken = "$item_gemstone_red",   SharedDescToken = "$item_gemstone_red_description"   }
        };

        public static readonly GemstoneCatalogEntry[] DeepNorthGemCatalog = new GemstoneCatalogEntry[4]
        {
            new GemstoneCatalogEntry { PoolIndex = 1, SlotIndex = 0, CandidatePrefabName = "AncientGemstoneGreen",  SharedNameToken = "$item_ancientgemstone_green",  SharedDescToken = "$item_ancientgemstone_green_description"  },
            new GemstoneCatalogEntry { PoolIndex = 1, SlotIndex = 1, CandidatePrefabName = "AncientGemstoneOrange", SharedNameToken = "$item_ancientgemstone_orange", SharedDescToken = "$item_ancientgemstone_orange_description" },
            new GemstoneCatalogEntry { PoolIndex = 1, SlotIndex = 2, CandidatePrefabName = "AncientGemstonePurple", SharedNameToken = "$item_ancientgemstone_purple", SharedDescToken = "$item_ancientgemstone_purple_description" },
            new GemstoneCatalogEntry { PoolIndex = 1, SlotIndex = 3, CandidatePrefabName = "AncientGemstoneBlack",  SharedNameToken = "$item_ancientgemstone_black",  SharedDescToken = "$item_ancientgemstone_black_description"  }
        };

        private static ZRoutedRpc s_registeredRpcInstance;
        private static bool s_fallbackChecked;
        private static readonly Dictionary<string, GameObject> s_sharedTokenPrefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private static readonly System.Reflection.MethodInfo s_getServerPeerId =
            AccessTools.Method(typeof(ZRoutedRpc), "GetServerPeerID");

        public static void Init()
        {
            PrefabManager.OnPrefabsRegistered += EnsureIdolPrefabsAvailableOrFallback;
        }

        public static void Shutdown()
        {
            PrefabManager.OnPrefabsRegistered -= EnsureIdolPrefabsAvailableOrFallback;
            s_registeredRpcInstance = null;
            s_fallbackChecked = false;
            s_sharedTokenPrefabCache.Clear();
        }

        public static void EnsureRoutedRpcsRegistered()
        {
            if (ZRoutedRpc.instance == null || s_registeredRpcInstance == ZRoutedRpc.instance) return;
            try
            {
                ZRoutedRpc.instance.Register<int, string, int>(RpcRequestBuyIdol, OnServerReceiveBuyRequest);
                ZRoutedRpc.instance.Register<ZPackage>(RpcBuyIdolResponse, OnClientReceiveBuyResponse);
                ZRoutedRpc.instance.Register<int>(RpcBossRestockNotice, OnClientReceiveBossRestockNotice);
                ZRoutedRpc.instance.Register<int, string, int>(RpcRequestBuyGem, OnServerReceiveBuyGemRequest);
                ZRoutedRpc.instance.Register<ZPackage>(RpcBuyGemResponse, OnClientReceiveBuyGemResponse);
                ZRoutedRpc.instance.Register<int>(RpcGemRestockNotice, OnClientReceiveGemRestockNotice);
                ZRoutedRpc.instance.Register<int>(RpcConsumeIdolStock, OnServerReceiveConsumeIdolStock);
                ZRoutedRpc.instance.Register<int>(RpcConsumeGemStock, OnServerReceiveConsumeGemStock);
                ZRoutedRpc.instance.Register<int>(RpcConsumeBossTrophyStock, OnServerReceiveConsumeBossTrophyStock);
                ZRoutedRpc.instance.Register<string>(RpcPaidRestockAll, OnServerReceivePaidRestockAll);
                ZRoutedRpc.instance.Register<string>(RpcPaidRestockNotice, OnClientReceivePaidRestockNotice);
                s_registeredRpcInstance = ZRoutedRpc.instance;
            }
            catch (Exception ex)
            {
                CasinoModule.LogWarn("RoutedRPC registration note: " + ex.Message);
            }
        }

        private static void EnsureIdolPrefabsAvailableOrFallback()
        {
            if (!CasinoModule.IsActive || s_fallbackChecked) return;
            s_fallbackChecked = true;
            s_sharedTokenPrefabCache.Clear();

            if (PrefabManager.Instance.GetPrefab("BlessedUpgrader0Weapon") != null)
            {
                CasinoModule.LogInfo("Linked directly to 32 Blessed & Destruction Idol prefabs.");
                return;
            }

            for (int t = 0; t < TierCount; t++)
            {
                EnsureSingleFallbackIdol(t, true, false);
                EnsureSingleFallbackIdol(t, false, false);
                EnsureSingleFallbackIdol(t, true, true);
                EnsureSingleFallbackIdol(t, false, true);
            }
        }

        private static void EnsureSingleFallbackIdol(int tier, bool isWeapon, bool isDestruction)
        {
            string prefabName = GetIdolPrefabName(tier, isWeapon, isDestruction);
            if (PrefabManager.Instance.GetPrefab(prefabName) != null) return;

            string vanName = string.Format("Upgrader{0}{1}", tier, isWeapon ? "Weapon" : "Armor");
            GameObject donor = PrefabManager.Instance.GetPrefab(vanName);
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Ruby");
            if (donor == null) return;

            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(prefabName, donor);
            if (clone == null) return;

            ItemDrop id = clone.GetComponent<ItemDrop>();
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null)
            {
                id.m_itemData.m_dropPrefab = clone;
                id.m_itemData.m_shared.m_name = GetFallbackDisplayName(tier, isWeapon, isDestruction);
                id.m_itemData.m_shared.m_teleportable = true;
            }

            ItemManager.Instance.AddItem(new CustomItem(clone, false, new ItemConfig
            {
                Name = GetFallbackDisplayName(tier, isWeapon, isDestruction),
                Enabled = false
            }));
        }

        // ====================================================================
        // PREFAB & ICON / LOCALIZATION RESOLVERS (IDOLS, TROPHIES, GEMSTONES)
        // ====================================================================
        public static GameObject ResolvePrefabByNameOrSharedToken(string candidatePrefabName, string sharedNameToken)
        {
            if (!string.IsNullOrEmpty(candidatePrefabName))
            {
                GameObject byName = CasinoChipSystem.ResolveItemPrefab(candidatePrefabName);
                if (byName != null) return byName;
            }

            if (string.IsNullOrEmpty(sharedNameToken)) return null;

            GameObject cached;
            if (s_sharedTokenPrefabCache.TryGetValue(sharedNameToken, out cached) && cached != null)
            {
                return cached;
            }

            if (ObjectDB.instance != null && ObjectDB.instance.m_items != null)
            {
                for (int i = 0; i < ObjectDB.instance.m_items.Count; i++)
                {
                    GameObject go = ObjectDB.instance.m_items[i];
                    if (go == null) continue;
                    ItemDrop id = go.GetComponent<ItemDrop>();
                    if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null &&
                        string.Equals(id.m_itemData.m_shared.m_name, sharedNameToken, StringComparison.OrdinalIgnoreCase))
                    {
                        s_sharedTokenPrefabCache[sharedNameToken] = go;
                        return go;
                    }
                }
            }

            return null;
        }

        public static string GetIdolPrefabName(int tier, bool isWeapon, bool isDestruction)
        {
            int c = Mathf.Clamp(tier, 0, TierCount - 1);
            return string.Format("{0}Upgrader{1}{2}",
                isDestruction ? "Destruction" : "Blessed",
                c,
                isWeapon ? "Weapon" : "Armor");
        }

        public static GameObject ResolveIdolPrefab(int tier, bool isWeapon, bool isDestruction)
        {
            return CasinoChipSystem.ResolveItemPrefab(GetIdolPrefabName(tier, isWeapon, isDestruction));
        }

        public static string GetFallbackDisplayName(int tier, bool isWeapon, bool isDestruction)
        {
            string biomeLabel = CasinoLocalization.Loc("$cas_biome_t" + Mathf.Clamp(tier, 0, 7));
            string role = isWeapon ? "Battle Idol" : "Protection Idol";
            return isDestruction
                ? (biomeLabel + " " + role + " of Destruction")
                : ("Blessed " + biomeLabel + " " + role);
        }

        public static string GetLocalizedIdolName(int tier, bool isWeapon, bool isDestruction)
        {
            GameObject prefab = ResolveIdolPrefab(tier, isWeapon, isDestruction);
            ItemDrop id = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null && !string.IsNullOrEmpty(id.m_itemData.m_shared.m_name))
            {
                return CasinoLocalization.Loc(id.m_itemData.m_shared.m_name);
            }
            return GetFallbackDisplayName(tier, isWeapon, isDestruction);
        }

        public static Sprite GetIdolIcon(int tier, bool isWeapon, bool isDestruction)
        {
            GameObject prefab = ResolveIdolPrefab(tier, isWeapon, isDestruction);
            return GetPrefabIconOrChipFallback(prefab);
        }

        public static Sprite GetPrefabIconOrChipFallback(GameObject prefab)
        {
            ItemDrop id = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (id != null && id.m_itemData != null)
            {
                try
                {
                    Sprite sp = id.m_itemData.GetIcon();
                    if (sp != null) return sp;
                }
                catch { }
                if (id.m_itemData.m_shared != null && id.m_itemData.m_shared.m_icons != null && id.m_itemData.m_shared.m_icons.Length > 0)
                {
                    if (id.m_itemData.m_shared.m_icons[0] != null) return id.m_itemData.m_shared.m_icons[0];
                }
            }
            return CasinoChipSystem.GetChipSprite();
        }

        public static string GetPrefabLocalizedName(GameObject prefab, string fallbackToken)
        {
            ItemDrop id = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null && !string.IsNullOrEmpty(id.m_itemData.m_shared.m_name))
            {
                return CasinoLocalization.Loc(id.m_itemData.m_shared.m_name);
            }
            return !string.IsNullOrEmpty(fallbackToken) ? CasinoLocalization.Loc(fallbackToken) : (prefab != null ? prefab.name : "");
        }

        public static string GetPrefabLocalizedDesc(GameObject prefab, string fallbackDescToken)
        {
            string raw = "";
            ItemDrop id = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null && !string.IsNullOrEmpty(id.m_itemData.m_shared.m_description))
            {
                raw = CasinoLocalization.Loc(id.m_itemData.m_shared.m_description);
            }
            else if (!string.IsNullOrEmpty(fallbackDescToken))
            {
                raw = CasinoLocalization.Loc(fallbackDescToken);
            }
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Replace("\r", "").Replace("\n\n", "\n").Trim();
        }

        // ====================================================================
        // PROGRESSION GATING, PRICING & WORLD STOCK (IDOLS & GEMSTONES)
        // ====================================================================
        public static bool IsTierUnlocked(int tier, out string lockReasonToken)
        {
            lockReasonToken = "";
            if (tier <= 5) return true;

            if (ZoneSystem.instance == null) return false;
            if (tier == 6)
            {
                if (ZoneSystem.instance.GetGlobalKey("defeated_queen")) return true;
                lockReasonToken = "$cas_shop_locked_queen";
                return false;
            }
            if (tier == 7)
            {
                if (ZoneSystem.instance.GetGlobalKey("defeated_fader")) return true;
                lockReasonToken = "$cas_shop_locked_fader";
                return false;
            }
            return true;
        }

        public static bool IsTrophyUnlocked(int trophyIndex, out string lockReasonToken)
        {
            lockReasonToken = "";
            int clamped = Mathf.Clamp(trophyIndex, 0, TrophyCatalog.Length - 1);
            if (!TrophyCatalog[clamped].RequiresQueenDefeated) return true;

            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey("defeated_queen"))
            {
                return true;
            }
            lockReasonToken = "$cas_shop_locked_queen";
            return false;
        }

        public static bool IsBossTrophyUnlocked(int bossIndex, out string lockText)
        {
            lockText = "";
            int clamped = Mathf.Clamp(bossIndex, 0, BossTrophyCatalog.Length - 1);
            BossTrophyCatalogEntry entry = BossTrophyCatalog[clamped];
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(entry.DefeatedGlobalKey))
            {
                return true;
            }
            string bossName = CasinoLocalization.Loc("$cas_boss_t" + entry.BossTierIndex);
            lockText = CasinoLocalization.LocFmt("$cas_shop_locked_boss_fmt", bossName);
            return false;
        }

        public static bool IsGemPoolUnlocked(int gemPool, out string lockReasonToken)
        {
            lockReasonToken = "";
            if (ZoneSystem.instance == null)
            {
                lockReasonToken = (gemPool == 1) ? "$cas_shop_locked_frozenking" : "$cas_shop_locked_fader";
                return false;
            }

            if (gemPool == 1)
            {
                if (ZoneSystem.instance.GetGlobalKey("defeated_frozenking")) return true;
                lockReasonToken = "$cas_shop_locked_frozenking";
                return false;
            }

            if (ZoneSystem.instance.GetGlobalKey("defeated_fader")) return true;
            lockReasonToken = "$cas_shop_locked_fader";
            return false;
        }

        public static int ApplyBeggarDiscountIfEligible(Player buyer, int rawChipPrice, out bool hasBeggarDiscount)
        {
            hasBeggarDiscount = FinalMod.PathOfTheFallenPlugin.HasBeggarCasinoRelicDiscount(buyer);
            if (hasBeggarDiscount)
            {
                return Mathf.Max(1, Mathf.RoundToInt(rawChipPrice * 0.85f));
            }
            return Mathf.Max(1, rawChipPrice);
        }

        public static int GetEffectiveIdolChipPrice(Player buyer, int tier, bool isDestruction, out int basePrice, out bool hasBeggarDiscount)
        {
            basePrice = isDestruction
                ? CasinoConfig.GetDestructionChipPrice(tier)
                : CasinoConfig.GetBlessedChipPrice(tier);
            return ApplyBeggarDiscountIfEligible(buyer, basePrice, out hasBeggarDiscount);
        }

        public static int GetEffectiveTrophyChipPrice(Player buyer, int trophyIndex, int quantity, out bool hasBeggarDiscount)
        {
            int unitBase = CasinoConfig.GetEnchantTrophyChipPrice(trophyIndex);
            int unitEff = ApplyBeggarDiscountIfEligible(buyer, unitBase, out hasBeggarDiscount);
            return Mathf.Max(1, unitEff * Mathf.Max(1, quantity));
        }

        public static int GetEffectiveBossTrophyChipPrice(Player buyer, int bossIndex, out int basePrice, out bool hasBeggarDiscount)
        {
            basePrice = CasinoConfig.GetBossTrophyChipPrice(bossIndex);
            return ApplyBeggarDiscountIfEligible(buyer, basePrice, out hasBeggarDiscount);
        }

        public static int GetEffectiveGemstoneChipPrice(Player buyer, int gemPool, out int basePrice, out bool hasBeggarDiscount)
        {
            basePrice = CasinoConfig.GetGemstoneChipPrice(gemPool);
            return ApplyBeggarDiscountIfEligible(buyer, basePrice, out hasBeggarDiscount);
        }

        public static int GetMaxTierStock()
        {
            return CasinoConfig.BiomeTierStockLimit != null
                ? Mathf.Clamp(CasinoConfig.BiomeTierStockLimit.Value, 1, 50)
                : 5;
        }

        public static int GetMaxGemPoolStock()
        {
            return CasinoConfig.GemstoneStockLimit != null
                ? Mathf.Clamp(CasinoConfig.GemstoneStockLimit.Value, 1, 50)
                : 5;
        }

        public static int GetMaxBossTrophyStock()
        {
            return CasinoConfig.BossTrophyStockLimit != null
                ? Mathf.Clamp(CasinoConfig.BossTrophyStockLimit.Value, 1, 20)
                : 1;
        }

        private static int ReadUsedCountFromGlobalKeyPrefix(string prefix)
        {
            if (ZoneSystem.instance == null) return 0;
            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys == null) return 0;

            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                if (k != null && k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    int used;
                    if (int.TryParse(k.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out used))
                    {
                        return Mathf.Max(0, used);
                    }
                }
            }
            return 0;
        }

        private static void WriteUsedCountToGlobalKeyPrefix(string prefix, int newUsed)
        {
            if (ZoneSystem.instance == null) return;
            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys != null)
            {
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    if (keys[i] != null && keys[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        ZoneSystem.instance.RemoveGlobalKey(keys[i]);
                    }
                }
            }
            if (newUsed > 0)
            {
                ZoneSystem.instance.SetGlobalKey(prefix + newUsed.ToString(CultureInfo.InvariantCulture));
            }
        }

        public static int GetUsedTierStock(int tier)
        {
            return ReadUsedCountFromGlobalKeyPrefix(GlobalKeyUsedPrefix + Mathf.Clamp(tier, 0, 7) + "_");
        }

        public static int GetRemainingTierStock(int tier)
        {
            int max = GetMaxTierStock();
            int used = GetUsedTierStock(tier);
            return Mathf.Clamp(max - used, 0, max);
        }

        public static void SetUsedTierStockOnServer(int tier, int newUsed)
        {
            WriteUsedCountToGlobalKeyPrefix(GlobalKeyUsedPrefix + Mathf.Clamp(tier, 0, 7) + "_", newUsed);
        }

        public static int GetUsedGemPoolStock(int gemPool)
        {
            return ReadUsedCountFromGlobalKeyPrefix(GlobalKeyGemUsedPrefix + Mathf.Clamp(gemPool, 0, 1) + "_");
        }

        public static int GetRemainingGemPoolStock(int gemPool)
        {
            int max = GetMaxGemPoolStock();
            int used = GetUsedGemPoolStock(gemPool);
            return Mathf.Clamp(max - used, 0, max);
        }

        public static void SetUsedGemPoolStockOnServer(int gemPool, int newUsed)
        {
            WriteUsedCountToGlobalKeyPrefix(GlobalKeyGemUsedPrefix + Mathf.Clamp(gemPool, 0, 1) + "_", newUsed);
        }

        public static int GetUsedBossTrophyStock(int bossIndex)
        {
            return ReadUsedCountFromGlobalKeyPrefix(GlobalKeyBossTrophyUsedPrefix + Mathf.Clamp(bossIndex, 0, BossTrophyCount - 1) + "_");
        }

        public static int GetRemainingBossTrophyStock(int bossIndex)
        {
            int max = GetMaxBossTrophyStock();
            int used = GetUsedBossTrophyStock(bossIndex);
            return Mathf.Clamp(max - used, 0, max);
        }

        public static void SetUsedBossTrophyStockOnServer(int bossIndex, int newUsed)
        {
            WriteUsedCountToGlobalKeyPrefix(GlobalKeyBossTrophyUsedPrefix + Mathf.Clamp(bossIndex, 0, BossTrophyCount - 1) + "_", newUsed);
        }

        public static void RestockBossTrophyOnServer(int bossIndex)
        {
            if (ZoneSystem.instance == null) return;
            SetUsedBossTrophyStockOnServer(Mathf.Clamp(bossIndex, 0, BossTrophyCount - 1), 0);
        }

        public static bool HasAnyDepletedUnlockedStock()
        {
            string lockStr;
            for (int t = 0; t < TierCount; t++)
            {
                if (IsTierUnlocked(t, out lockStr) && GetRemainingTierStock(t) < GetMaxTierStock()) return true;
            }
            for (int b = 0; b < BossTrophyCount; b++)
            {
                if (IsBossTrophyUnlocked(b, out lockStr) && GetRemainingBossTrophyStock(b) < GetMaxBossTrophyStock()) return true;
            }
            for (int g = 0; g < GemPoolCount; g++)
            {
                if (IsGemPoolUnlocked(g, out lockStr) && GetRemainingGemPoolStock(g) < GetMaxGemPoolStock()) return true;
            }
            return false;
        }

        public static void RestockEntireShopAssortment()
        {
            for (int t = 0; t < TierCount; t++) SetUsedTierStockOnServer(t, 0);
            for (int b = 0; b < BossTrophyCount; b++) SetUsedBossTrophyStockOnServer(b, 0);
            for (int g = 0; g < GemPoolCount; g++) SetUsedGemPoolStockOnServer(g, 0);
        }

        public static void RestockTierOnServer(int tier, bool announceBossKill)
        {
            if (ZoneSystem.instance == null) return;
            int clamped = Mathf.Clamp(tier, 0, 7);
            SetUsedTierStockOnServer(clamped, 0);

            if (announceBossKill)
            {
                EnsureRoutedRpcsRegistered();
                if (ZRoutedRpc.instance != null)
                {
                    ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcBossRestockNotice, clamped);
                }
                else
                {
                    ShowLocalBossRestockNotice(clamped);
                }
            }
        }

        public static void RestockGemPoolOnServer(int gemPool, bool announceBossKill)
        {
            if (ZoneSystem.instance == null) return;
            int clamped = Mathf.Clamp(gemPool, 0, 1);
            SetUsedGemPoolStockOnServer(clamped, 0);

            if (announceBossKill)
            {
                EnsureRoutedRpcsRegistered();
                if (ZRoutedRpc.instance != null)
                {
                    ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcGemRestockNotice, clamped);
                }
                else
                {
                    ShowLocalGemRestockNotice(clamped);
                }
            }
        }

        // ====================================================================
        // BUY HANDLERS (IDOLS, TROPHIES, GEMSTONES)
        // ====================================================================
        private static long ResolveServerPeerId()
        {
            long serverPeer = ZRoutedRpc.Everybody;
            if (s_getServerPeerId != null && ZRoutedRpc.instance != null)
            {
                try { serverPeer = (long)s_getServerPeerId.Invoke(ZRoutedRpc.instance, null); } catch { }
            }
            return serverPeer;
        }

        public static void RequestBuyIdolFromClient(int tier, bool isWeapon, bool isDestruction)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            string lockReason;
            if (!IsTierUnlocked(tier, out lockReason))
            {
                local.Message(MessageHud.MessageType.Center, lockReason);
                return;
            }

            int remBefore = GetRemainingTierStock(tier);
            if (remBefore <= 0)
            {
                string bossName = CasinoLocalization.Loc("$cas_boss_t" + tier);
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", bossName, GetMaxTierStock()));
                return;
            }

            string prefabName = GetIdolPrefabName(tier, isWeapon, isDestruction);
            GameObject prefab = CasinoChipSystem.ResolveItemPrefab(prefabName);
            if (prefab == null)
            {
                EnsureSingleFallbackIdol(tier, isWeapon, isDestruction);
                prefab = CasinoChipSystem.ResolveItemPrefab(prefabName);
            }
            if (prefab == null)
            {
                CasinoModule.LogWarn("Could not resolve Idol prefab before spending chips: " + prefabName);
                return;
            }

            int basePrice;
            bool beggarDisc;
            int price = GetEffectiveIdolChipPrice(local, tier, isDestruction, out basePrice, out beggarDisc);

            if (!CasinoChipSystem.TrySpendChips(local, price))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            // Grant the Idol item synchronously in the EXACT same frame so chips can NEVER be lost!
            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, 1);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            EnsureRoutedRpcsRegistered();
            int remAfter;
            if (ZNet.instance != null && !ZNet.instance.IsServer() && ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ResolveServerPeerId(), RpcConsumeIdolStock, tier);
                remAfter = Mathf.Max(0, remBefore - 1);
            }
            else
            {
                TryConsumeOneTierStockOnServer(tier);
                remAfter = GetRemainingTierStock(tier);
            }

            string itemName = GetPrefabLocalizedName(prefab, "");
            string biomeName = CasinoLocalization.Loc("$cas_biome_t" + tier);
            int max = GetMaxTierStock();
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_msg", itemName, price, biomeName, remAfter, max));
        }

        public static void RequestBuyEnchantTrophyFromClient(int trophyIndex, int quantity)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int clampedIdx = Mathf.Clamp(trophyIndex, 0, TrophyCatalog.Length - 1);
            int qty = Mathf.Clamp(quantity, 1, 50);

            string lockReason;
            if (!IsTrophyUnlocked(clampedIdx, out lockReason))
            {
                local.Message(MessageHud.MessageType.Center, lockReason);
                return;
            }

            EnchantTrophyCatalogEntry entry = TrophyCatalog[clampedIdx];
            GameObject prefab = ResolvePrefabByNameOrSharedToken(entry.PrefabName, entry.SharedNameToken);
            if (prefab == null) return;

            bool beggarDisc;
            int totalCost = GetEffectiveTrophyChipPrice(local, clampedIdx, qty, out beggarDisc);
            if (!CasinoChipSystem.TrySpendChips(local, totalCost))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, qty);
            CasinoMusicAndSfx.PlayChipClink();

            string itemName = GetPrefabLocalizedName(prefab, entry.SharedNameToken);
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_trophy_msg", itemName, qty, totalCost));
        }

        public static void RequestBuyBossTrophyFromClient(int bossIndex)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int clampedIdx = Mathf.Clamp(bossIndex, 0, BossTrophyCatalog.Length - 1);
            string lockText;
            if (!IsBossTrophyUnlocked(clampedIdx, out lockText))
            {
                local.Message(MessageHud.MessageType.Center, lockText);
                return;
            }

            int remBefore = GetRemainingBossTrophyStock(clampedIdx);
            int max = GetMaxBossTrophyStock();
            BossTrophyCatalogEntry entry = BossTrophyCatalog[clampedIdx];
            string bossName = CasinoLocalization.Loc("$cas_boss_t" + entry.BossTierIndex);
            if (remBefore <= 0)
            {
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", bossName, max));
                return;
            }

            GameObject prefab = ResolvePrefabByNameOrSharedToken(entry.PrefabName, entry.SharedNameToken);
            if (prefab == null) return;

            int basePrice;
            bool beggarDisc;
            int price = GetEffectiveBossTrophyChipPrice(local, clampedIdx, out basePrice, out beggarDisc);
            if (!CasinoChipSystem.TrySpendChips(local, price))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, 1);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            EnsureRoutedRpcsRegistered();
            int remAfter;
            if (ZNet.instance != null && !ZNet.instance.IsServer() && ZRoutedRpc.instance != null)
            {
                TryConsumeOneBossTrophyStockOnServer(clampedIdx);
                ZRoutedRpc.instance.InvokeRoutedRPC(ResolveServerPeerId(), RpcConsumeBossTrophyStock, clampedIdx);
                remAfter = Mathf.Max(0, remBefore - 1);
            }
            else
            {
                TryConsumeOneBossTrophyStockOnServer(clampedIdx);
                remAfter = GetRemainingBossTrophyStock(clampedIdx);
            }

            string itemName = GetPrefabLocalizedName(prefab, entry.SharedNameToken);
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_msg", itemName, price, bossName, remAfter, max));
        }

        public static void RequestPaidRestockEntireShopFromClient()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            if (!HasAnyDepletedUnlockedStock())
            {
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.Loc("$cas_shop_btn_restock_full"));
                return;
            }

            int cost = CasinoConfig.GetFullShopRestockChipPrice();
            if (!CasinoChipSystem.TrySpendChips(local, cost))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            RestockEntireShopAssortment();
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            string pName = local.GetPlayerName() ?? "Viking";
            EnsureRoutedRpcsRegistered();
            if (ZNet.instance != null && !ZNet.instance.IsServer() && ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ResolveServerPeerId(), RpcPaidRestockAll, pName);
            }
            else if (ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcPaidRestockNotice, pName);
            }
            else
            {
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_paid_restock_msg", pName));
            }
        }

        public static void RequestBuyGemstoneFromClient(int gemPool, int slotIndex)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int clampedPool = Mathf.Clamp(gemPool, 0, 1);
            string lockReason;
            if (!IsGemPoolUnlocked(clampedPool, out lockReason))
            {
                local.Message(MessageHud.MessageType.Center, lockReason);
                return;
            }

            int remBefore = GetRemainingGemPoolStock(clampedPool);
            if (remBefore <= 0)
            {
                string bossName = CasinoLocalization.Loc(clampedPool == 1 ? "$cas_boss_t7" : "$cas_boss_t6");
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", bossName, GetMaxGemPoolStock()));
                return;
            }

            GemstoneCatalogEntry[] list = (clampedPool == 1) ? DeepNorthGemCatalog : AshlandsGemCatalog;
            if (slotIndex < 0 || slotIndex >= list.Length) return;
            GemstoneCatalogEntry entry = list[slotIndex];

            GameObject prefab = ResolvePrefabByNameOrSharedToken(entry.CandidatePrefabName, entry.SharedNameToken);
            if (prefab == null) return;

            int basePrice;
            bool beggarDisc;
            int price = GetEffectiveGemstoneChipPrice(local, clampedPool, out basePrice, out beggarDisc);

            if (!CasinoChipSystem.TrySpendChips(local, price))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            // Grant the Gemstone synchronously in the EXACT same frame so chips can NEVER be lost!
            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, 1);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            EnsureRoutedRpcsRegistered();
            int remAfter;
            if (ZNet.instance != null && !ZNet.instance.IsServer() && ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ResolveServerPeerId(), RpcConsumeGemStock, clampedPool);
                remAfter = Mathf.Max(0, remBefore - 1);
            }
            else
            {
                TryConsumeOneGemStockOnServer(clampedPool);
                remAfter = GetRemainingGemPoolStock(clampedPool);
            }

            string itemName = GetPrefabLocalizedName(prefab, entry.SharedNameToken);
            string poolName = CasinoLocalization.Loc("$cas_gem_pool_" + clampedPool);
            int max = GetMaxGemPoolStock();
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_msg", itemName, price, poolName, remAfter, max));
        }

        private static void OnServerReceiveConsumeIdolStock(long senderPeer, int tier)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            TryConsumeOneTierStockOnServer(tier);
        }

        private static void OnServerReceiveConsumeGemStock(long senderPeer, int gemPool)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            TryConsumeOneGemStockOnServer(gemPool);
        }

        private static void OnServerReceiveConsumeBossTrophyStock(long senderPeer, int bossIdx)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            TryConsumeOneBossTrophyStockOnServer(bossIdx);
        }

        private static void OnServerReceivePaidRestockAll(long senderPeer, string buyerName)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            RestockEntireShopAssortment();
            if (ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcPaidRestockNotice, buyerName ?? "Viking");
            }
        }

        private static void OnClientReceivePaidRestockNotice(long senderPeer, string buyerName)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_paid_restock_msg", string.IsNullOrEmpty(buyerName) ? "Viking" : buyerName));
        }

        private static bool TryConsumeOneBossTrophyStockOnServer(int bossIdx)
        {
            int max = GetMaxBossTrophyStock();
            int used = GetUsedBossTrophyStock(bossIdx);
            if (used >= max) return false;
            SetUsedBossTrophyStockOnServer(bossIdx, used + 1);
            return true;
        }

        private static bool TryConsumeOneTierStockOnServer(int tier)
        {
            int max = GetMaxTierStock();
            int used = GetUsedTierStock(tier);
            if (used >= max) return false;
            SetUsedTierStockOnServer(tier, used + 1);
            return true;
        }

        private static bool TryConsumeOneGemStockOnServer(int gemPool)
        {
            int max = GetMaxGemPoolStock();
            int used = GetUsedGemPoolStock(gemPool);
            if (used >= max) return false;
            SetUsedGemPoolStockOnServer(gemPool, used + 1);
            return true;
        }

        private static void OnServerReceiveBuyRequest(long senderPeer, int tier, string prefabName, int pricePaid)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            bool ok = TryConsumeOneTierStockOnServer(tier);
            if (ZRoutedRpc.instance != null)
            {
                ZPackage pkg = new ZPackage();
                pkg.Write(ok);
                pkg.Write(tier);
                pkg.Write(prefabName ?? "");
                pkg.Write(pricePaid);
                ZRoutedRpc.instance.InvokeRoutedRPC(senderPeer, RpcBuyIdolResponse, pkg);
            }
        }

        private static void OnClientReceiveBuyResponse(long senderPeer, ZPackage pkg)
        {
            if (pkg == null) return;
            bool approved = pkg.ReadBool();
            int tier = pkg.ReadInt();
            string prefabName = pkg.ReadString();
            int pricePaid = pkg.ReadInt();
            CompletePurchaseLocally(approved, tier, prefabName, pricePaid);
        }

        private static void OnServerReceiveBuyGemRequest(long senderPeer, int gemPool, string prefabName, int pricePaid)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            bool ok = TryConsumeOneGemStockOnServer(gemPool);
            if (ZRoutedRpc.instance != null)
            {
                ZPackage pkg = new ZPackage();
                pkg.Write(ok);
                pkg.Write(gemPool);
                pkg.Write(prefabName ?? "");
                pkg.Write(pricePaid);
                ZRoutedRpc.instance.InvokeRoutedRPC(senderPeer, RpcBuyGemResponse, pkg);
            }
        }

        private static void OnClientReceiveBuyGemResponse(long senderPeer, ZPackage pkg)
        {
            if (pkg == null) return;
            bool approved = pkg.ReadBool();
            int gemPool = pkg.ReadInt();
            string prefabName = pkg.ReadString();
            int pricePaid = pkg.ReadInt();
            CompleteGemPurchaseLocally(approved, gemPool, prefabName, pricePaid);
        }

        private static void CompletePurchaseLocally(bool approved, int tier, string prefabName, int pricePaid)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            if (!approved)
            {
                CasinoChipSystem.GiveChips(local, pricePaid);
                string bossName = CasinoLocalization.Loc("$cas_boss_t" + tier);
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", bossName, GetMaxTierStock()));
                return;
            }

            GameObject prefab = CasinoChipSystem.ResolveItemPrefab(prefabName);
            if (prefab == null)
            {
                CasinoChipSystem.GiveChips(local, pricePaid);
                return;
            }

            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, 1);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            string itemName = GetPrefabLocalizedName(prefab, "");
            string biomeName = CasinoLocalization.Loc("$cas_biome_t" + tier);
            int rem = GetRemainingTierStock(tier);
            int max = GetMaxTierStock();

            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_msg", itemName, pricePaid, biomeName, rem, max));
        }

        private static void CompleteGemPurchaseLocally(bool approved, int gemPool, string prefabName, int pricePaid)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            if (!approved)
            {
                CasinoChipSystem.GiveChips(local, pricePaid);
                string bossName = CasinoLocalization.Loc(gemPool == 1 ? "$cas_boss_t7" : "$cas_boss_t6");
                local.Message(MessageHud.MessageType.Center,
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", bossName, GetMaxGemPoolStock()));
                return;
            }

            GameObject prefab = CasinoChipSystem.ResolveItemPrefab(prefabName);
            if (prefab == null)
            {
                GemstoneCatalogEntry[] list = (gemPool == 1) ? DeepNorthGemCatalog : AshlandsGemCatalog;
                for (int i = 0; i < list.Length; i++)
                {
                    GameObject cand = ResolvePrefabByNameOrSharedToken(list[i].CandidatePrefabName, list[i].SharedNameToken);
                    if (cand != null && string.Equals(cand.name, prefabName, StringComparison.OrdinalIgnoreCase))
                    {
                        prefab = cand;
                        break;
                    }
                }
            }

            if (prefab == null)
            {
                CasinoChipSystem.GiveChips(local, pricePaid);
                return;
            }

            CasinoChipSystem.GiveItemPrefabSafe(local, prefab, 1);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, true);

            string itemName = GetPrefabLocalizedName(prefab, "");
            string poolName = CasinoLocalization.Loc("$cas_gem_pool_" + Mathf.Clamp(gemPool, 0, 1));
            int rem = GetRemainingGemPoolStock(gemPool);
            int max = GetMaxGemPoolStock();

            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_bought_msg", itemName, pricePaid, poolName, rem, max));
        }

        private static void OnClientReceiveBossRestockNotice(long senderPeer, int tier)
        {
            ShowLocalBossRestockNotice(tier);
        }

        private static void ShowLocalBossRestockNotice(int tier)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            string bossName = CasinoLocalization.Loc("$cas_boss_t" + tier);
            string biomeName = CasinoLocalization.Loc("$cas_biome_t" + tier);
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_boss_restocked", bossName, biomeName, GetMaxTierStock()));
        }

        private static void OnClientReceiveGemRestockNotice(long senderPeer, int gemPool)
        {
            ShowLocalGemRestockNotice(gemPool);
        }

        private static void ShowLocalGemRestockNotice(int gemPool)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            string bossName = CasinoLocalization.Loc(gemPool == 1 ? "$cas_boss_t7" : "$cas_boss_t6");
            string poolName = CasinoLocalization.Loc("$cas_gem_pool_" + Mathf.Clamp(gemPool, 0, 1));
            local.Message(MessageHud.MessageType.Center,
                CasinoLocalization.LocFmt("$cas_shop_boss_restocked", bossName, poolName, GetMaxGemPoolStock()));
        }

        public static int GetMainBossTier(Character boss)
        {
            if (boss == null || boss.IsPlayer()) return -1;
            string clean = Utils.GetPrefabName(boss.gameObject);
            if (string.IsNullOrEmpty(clean)) return -1;
            string low = clean.Trim().ToLowerInvariant();

            if (low.Contains("hildir") || low.Contains("goblinbrutebros")) return -1;

            if (low == "eikthyr") return 0;
            if (low == "gd_king") return 1;
            if (low == "bonemass") return 2;
            if (low == "dragon") return 3;
            if (low == "goblinking") return 4;
            if (low == "seekerqueen") return 5;
            if (low == "fader") return 6;

            if (low.StartsWith("frozenking", StringComparison.Ordinal) ||
                (boss.IsBoss() && WorldGenerator.instance != null && WorldGenerator.instance.GetBiome(boss.transform.position) == Heightmap.Biome.DeepNorth))
            {
                CharacterDrop cd = boss.GetComponent<CharacterDrop>();
                if (low == "frozenking_p3" || (cd != null && cd.m_drops != null && cd.m_drops.Count > 0))
                {
                    return 7;
                }
            }
            return -1;
        }
    }

    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    public static class Patch_ZNetScene_Awake_CasinoRpcs
    {
        public static void Postfix()
        {
            if (CasinoModule.IsActive)
            {
                HazardorIdolShopSystem.EnsureRoutedRpcsRegistered();
                CasinoBuildingGenerator.EnsurePinRpcRegistered();
                CasinoLedgerSystem.EnsureRoutedRpcsRegistered();
            }
        }
    }

    [HarmonyPatch(typeof(Character), "OnDeath")]
    public static class Patch_Character_OnDeath_HazardorBossRestock
    {
        public static void Prefix(Character __instance)
        {
            if (!CasinoModule.IsActive || __instance == null) return;
            int tier = HazardorIdolShopSystem.GetMainBossTier(__instance);
            if (tier < 0) return;

            bool isServer = (ZNet.instance == null || ZNet.instance.IsServer());
            if (!isServer) return;

            if (HazardorIdolShopSystem.GetUsedTierStock(tier) > 0)
            {
                HazardorIdolShopSystem.RestockTierOnServer(tier, true);
            }

            if (tier >= 0 && tier < HazardorIdolShopSystem.BossTrophyCount &&
                HazardorIdolShopSystem.GetUsedBossTrophyStock(tier) > 0)
            {
                HazardorIdolShopSystem.RestockBossTrophyOnServer(tier);
            }

            // Fader (tier 6) refills Ashlands Gemstones (pool 0); Frozen King (tier 7) refills Deep North Ancient Gemstones (pool 1)!
            if (tier == 6 && HazardorIdolShopSystem.GetUsedGemPoolStock(0) > 0)
            {
                HazardorIdolShopSystem.RestockGemPoolOnServer(0, true);
            }
            else if (tier == 7 && HazardorIdolShopSystem.GetUsedGemPoolStock(1) > 0)
            {
                HazardorIdolShopSystem.RestockGemPoolOnServer(1, true);
            }
        }
    }

    // ========================================================================
    // 3RD-FLOOR HAZARDOR VIP RELIC VAULT UI (3 TOP TABS: IDOLS | TROPHIES | GEMSTONES)
    // ========================================================================
    public static class HazardorIdolShopUI
    {
        public enum ShopCategoryTab
        {
            Idols = 0,
            Trophies = 1,
            BossTrophies = 2,
            Gemstones = 3
        }

        private class IdolShowcaseCard
        {
            public bool IsWeapon;
            public bool IsDestruction;
            public Image IconImage;
            public Text NameText;
            public Text DescText;
            public Button BuyButton;
            public Text BuyBtnText;
        }

        private class TrophyShowcaseCard
        {
            public int TrophyIndex;
            public Image IconImage;
            public Text NameText;
            public Text SubText;
            public Button Buy1Button;
            public Text Buy1BtnText;
            public Button Buy5Button;
            public Text Buy5BtnText;
        }

        private class GemstoneShowcaseCard
        {
            public GameObject RootObj;
            public int SlotIndex;
            public Image IconImage;
            public Text NameText;
            public Text DescText;
            public Button BuyButton;
            public Text BuyBtnText;
        }

        private class BossTrophyShowcaseCard
        {
            public int BossIndex;
            public Image IconImage;
            public Text NameText;
            public Text SubText;
            public Button BuyButton;
            public Text BuyBtnText;
        }

        private static GameObject s_canvasObj;
        private static GameObject s_panelRoot;
        private static bool s_isOpen;
        private static bool s_inputBlocked;
        private static CasinoNpcController s_activeNpc;

        private static ShopCategoryTab s_activeTab = ShopCategoryTab.Idols;
        private static int s_selectedTier = 5; // Default to Mistlands (T5) on Idols tab
        private static int s_selectedGemPool = 0; // 0 = Ashlands, 1 = Deep North

        private static Text s_titleText;
        private static Text s_subtitleText;
        private static Text s_walletText;
        private static Button s_restockAllBtn;
        private static Text s_restockAllBtnText;

        private static readonly Button[] s_topTabBtns = new Button[4];
        private static readonly Text[] s_topTabTexts = new Text[4];

        // Tab 0: Idols
        private static GameObject s_idolsRoot;
        private static Text s_tierHeaderText;
        private static Text s_tierStockBannerText;
        private static readonly Button[] s_tierTabBtns = new Button[8];
        private static readonly Text[] s_tierTabTexts = new Text[8];
        private static readonly IdolShowcaseCard[] s_idolCards = new IdolShowcaseCard[4];

        // Tab 1: Enchantment Trophies
        private static GameObject s_trophiesRoot;
        private static Text s_trophiesBannerText;
        private static readonly TrophyShowcaseCard[] s_trophyCards = new TrophyShowcaseCard[7];

        // Tab 2: Boss Trophies (post-Boss defeat, limited stock)
        private static GameObject s_bossTrophiesRoot;
        private static Text s_bossTrophiesBannerText;
        private static readonly BossTrophyShowcaseCard[] s_bossTrophyCards = new BossTrophyShowcaseCard[7];

        // Tab 2: Gemstones
        private static GameObject s_gemsRoot;
        private static Text s_gemHeaderText;
        private static Text s_gemStockBannerText;
        private static readonly Button[] s_gemPoolBtns = new Button[2];
        private static readonly Text[] s_gemPoolTexts = new Text[2];
        private static readonly GemstoneShowcaseCard[] s_gemCards = new GemstoneShowcaseCard[4];

        public static bool IsOpen
        {
            get { return s_isOpen && s_canvasObj != null && s_canvasObj.activeSelf; }
        }

        public static void Open(CasinoNpcController npc)
        {
            if (Player.m_localPlayer == null) return;
            if (VegasirCashierUI.IsOpen) VegasirCashierUI.Close();
            if (CasinoGamesUI.IsOpen) CasinoGamesUI.Close();
            if (CasinoNoticeBoardUI.IsOpen) CasinoNoticeBoardUI.Close();

            HazardorIdolShopSystem.EnsureRoutedRpcsRegistered();
            EnsureBuilt();
            s_activeNpc = npc;

            s_canvasObj.SetActive(true);
            s_isOpen = true;
            if (!s_inputBlocked)
            {
                s_inputBlocked = true;
                GUIManager.BlockInput(true);
            }

            if (npc != null)
            {
                npc.SayOverhead(CasinoLocalization.Loc("$cas_bark_hazardor_1"));
            }

            RefreshView();
        }

        public static void Close()
        {
            s_activeNpc = null;
            if (s_canvasObj != null) s_canvasObj.SetActive(false);
            s_isOpen = false;
            if (s_inputBlocked)
            {
                s_inputBlocked = false;
                GUIManager.BlockInput(false);
            }
        }

        public static void DestroyUI()
        {
            s_isOpen = false;
            s_activeNpc = null;
            if (s_inputBlocked)
            {
                s_inputBlocked = false;
                GUIManager.BlockInput(false);
            }
            if (s_canvasObj != null)
            {
                UnityEngine.Object.Destroy(s_canvasObj);
                s_canvasObj = null;
            }
        }

        public static void UpdateTick()
        {
            if (!IsOpen)
            {
                if (s_inputBlocked)
                {
                    s_inputBlocked = false;
                    GUIManager.BlockInput(false);
                }
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead() ||
                (s_activeNpc != null && Vector3.Distance(local.transform.position, s_activeNpc.transform.position) > 8.0f))
            {
                Close();
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            RefreshView();
        }

        private static void SwitchCategoryTab(ShopCategoryTab tab)
        {
            s_activeTab = tab;
            CasinoMusicAndSfx.PlayChipClink();
            RefreshView();
        }

        private static void ApplyButtonNineSlice(Button btn, string spriteName, bool enabledTint = true)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img == null) return;
            Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(spriteName, 18f);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.color = enabledTint ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.8f);
            }
        }

        private static void RefreshView()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int myChips = CasinoChipSystem.CountChips(local);

            s_titleText.text = CasinoLocalization.Loc("$cas_shop_title");
            s_subtitleText.text = CasinoLocalization.Loc("$cas_shop_subtitle");
            s_walletText.text = string.Format("<color=#FFD740><b>{0}: {1:N0}</b></color>",
                CasinoLocalization.Loc("$cas_ui_chips"), myChips);

            if (s_restockAllBtn != null)
            {
                int restockCost = CasinoConfig.GetFullShopRestockChipPrice();
                bool hasDepleted = HazardorIdolShopSystem.HasAnyDepletedUnlockedStock();
                bool canRestock = hasDepleted && myChips >= restockCost;
                s_restockAllBtn.interactable = hasDepleted;
                if (!hasDepleted)
                {
                    s_restockAllBtnText.text = "<color=#9EE6B8>" + CasinoLocalization.Loc("$cas_shop_btn_restock_full") + "</color>";
                }
                else
                {
                    string rCol = (myChips >= restockCost) ? "#FFF4C8" : "#FF8888";
                    s_restockAllBtnText.text = string.Format("<color={0}>{1}</color>",
                        rCol, CasinoLocalization.LocFmt("$cas_shop_btn_restock_all", restockCost));
                }
                ApplyButtonNineSlice(s_restockAllBtn, canRestock ? "Ui_BtnGold.png" : "Ui_BtnSlate.png", canRestock);
            }

            // Top 4 Category Tabs
            string[] tabTokens = new string[4] { "$cas_shop_tab_idols", "$cas_shop_tab_trophies", "$cas_shop_tab_bosstrophies", "$cas_shop_tab_gems" };
            string[] tabIcons = new string[4] { "🗿  ", "🏆  ", "👑  ", "💎  " };
            for (int i = 0; i < 4; i++)
            {
                bool active = ((int)s_activeTab == i);
                s_topTabTexts[i].text = tabIcons[i] + CasinoLocalization.Loc(tabTokens[i]);
                s_topTabTexts[i].color = active ? new Color(1.0f, 0.96f, 0.82f) : new Color(0.78f, 0.80f, 0.84f);
                ApplyButtonNineSlice(s_topTabBtns[i], active ? "Ui_BtnCrimson.png" : "Ui_BtnSlate.png", true);
            }

            s_idolsRoot.SetActive(s_activeTab == ShopCategoryTab.Idols);
            s_trophiesRoot.SetActive(s_activeTab == ShopCategoryTab.Trophies);
            s_bossTrophiesRoot.SetActive(s_activeTab == ShopCategoryTab.BossTrophies);
            s_gemsRoot.SetActive(s_activeTab == ShopCategoryTab.Gemstones);

            if (s_activeTab == ShopCategoryTab.Idols)
            {
                RefreshIdolsTab(local, myChips);
            }
            else if (s_activeTab == ShopCategoryTab.Trophies)
            {
                RefreshTrophiesTab(local, myChips);
            }
            else if (s_activeTab == ShopCategoryTab.BossTrophies)
            {
                RefreshBossTrophiesTab(local, myChips);
            }
            else
            {
                RefreshGemstonesTab(local, myChips);
            }
        }

        private static void RefreshIdolsTab(Player local, int myChips)
        {
            int maxStock = HazardorIdolShopSystem.GetMaxTierStock();

            for (int t = 0; t < 8; t++)
            {
                string lockTok;
                bool unlocked = HazardorIdolShopSystem.IsTierUnlocked(t, out lockTok);
                int rem = HazardorIdolShopSystem.GetRemainingTierStock(t);
                string biomeName = CasinoLocalization.Loc("$cas_biome_t" + t);

                string badge;
                if (!unlocked)
                {
                    badge = "<color=#B88484>[" + CasinoLocalization.Loc(lockTok) + "]</color>";
                }
                else if (rem <= 0)
                {
                    badge = string.Format("<color=#FF5858><b>[ 0/{0} ]</b></color>", maxStock);
                }
                else
                {
                    badge = string.Format("<color=#68F0A0><b>[ {0}/{1} ]</b></color>", rem, maxStock);
                }

                s_tierTabTexts[t].text = string.Format("{0}\n<size=12>{1}</size>", biomeName, badge);
                ApplyButtonNineSlice(s_tierTabBtns[t], (t == s_selectedTier) ? "Ui_BtnCrimson.png" : "Ui_BtnSlate.png", true);
            }

            string selLockTok;
            bool selUnlocked = HazardorIdolShopSystem.IsTierUnlocked(s_selectedTier, out selLockTok);
            int selRem = HazardorIdolShopSystem.GetRemainingTierStock(s_selectedTier);
            string selBiome = CasinoLocalization.Loc("$cas_biome_t" + s_selectedTier);
            string selBoss = CasinoLocalization.Loc("$cas_boss_t" + s_selectedTier);

            s_tierHeaderText.text = selBiome;
            if (!selUnlocked)
            {
                s_tierStockBannerText.text = "<color=#FF7070><b>" + CasinoLocalization.Loc(selLockTok) + "</b></color>";
            }
            else if (selRem <= 0)
            {
                s_tierStockBannerText.text = "<color=#FF6060><b>" +
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", selBoss, maxStock) + "</b></color>";
            }
            else
            {
                s_tierStockBannerText.text = string.Format(
                    "<color=#68F0A0><b>{0}</b></color>   <color=#C8C0A8>({1})</color>",
                    CasinoLocalization.LocFmt("$cas_shop_stock_fmt", selRem, maxStock), selBoss);
            }

            for (int c = 0; c < 4; c++)
            {
                IdolShowcaseCard card = s_idolCards[c];
                card.IconImage.sprite = HazardorIdolShopSystem.GetIdolIcon(s_selectedTier, card.IsWeapon, card.IsDestruction);
                card.NameText.text = HazardorIdolShopSystem.GetLocalizedIdolName(s_selectedTier, card.IsWeapon, card.IsDestruction);

                string noteTok = card.IsDestruction ? "$wa_upgrader_note_destr" : "$wa_upgrader_note_blessed";
                string noteText = CasinoLocalization.Loc(noteTok);
                if (noteText == noteTok)
                {
                    noteText = card.IsDestruction
                        ? "Safe attempt at Forge of Potential: preserves item & current level on failure."
                        : "Blessed protection at Forge of Potential: prevents item destruction (resets to Lv. 1).";
                }
                card.DescText.text = noteText;

                int basePrice;
                bool hasBeggarDiscount;
                int price = HazardorIdolShopSystem.GetEffectiveIdolChipPrice(local, s_selectedTier, card.IsDestruction, out basePrice, out hasBeggarDiscount);

                bool canBuy = selUnlocked && selRem > 0 && myChips >= price;
                card.BuyButton.interactable = selUnlocked && selRem > 0;

                if (!selUnlocked)
                {
                    card.BuyBtnText.text = CasinoLocalization.Loc(selLockTok);
                }
                else if (selRem <= 0)
                {
                    card.BuyBtnText.text = "0 / " + maxStock;
                }
                else if (hasBeggarDiscount)
                {
                    string priceCol = (myChips >= price) ? "#78F8A8" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        priceCol, CasinoLocalization.LocFmt("$cas_shop_btn_buy_disc", price));
                }
                else
                {
                    string priceCol = (myChips >= price) ? "#FFF4D0" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        priceCol, CasinoLocalization.LocFmt("$cas_shop_btn_buy", price));
                }

                string res = !canBuy ? "Ui_BtnSlate.png" : (card.IsDestruction ? "Ui_BtnCrimson.png" : "Ui_BtnGold.png");
                ApplyButtonNineSlice(card.BuyButton, res, canBuy);
            }
        }

        private static void RefreshTrophiesTab(Player local, int myChips)
        {
            s_trophiesBannerText.text = CasinoLocalization.Loc("$cas_shop_trophies_banner");

            for (int i = 0; i < 7; i++)
            {
                TrophyShowcaseCard card = s_trophyCards[i];
                EnchantTrophyCatalogEntry entry = HazardorIdolShopSystem.TrophyCatalog[i];
                GameObject prefab = HazardorIdolShopSystem.ResolvePrefabByNameOrSharedToken(entry.PrefabName, entry.SharedNameToken);

                card.IconImage.sprite = HazardorIdolShopSystem.GetPrefabIconOrChipFallback(prefab);
                card.NameText.text = HazardorIdolShopSystem.GetPrefabLocalizedName(prefab, entry.SharedNameToken);

                string bossLabel = CasinoLocalization.Loc("$cas_boss_t" + entry.BossTierIndex);
                string elemLabel = CasinoLocalization.Loc(entry.ElemToken);
                card.SubText.text = CasinoLocalization.LocFmt("$cas_shop_trophy_for_fmt", bossLabel, elemLabel);

                string lockTok;
                bool unlocked = HazardorIdolShopSystem.IsTrophyUnlocked(i, out lockTok);

                bool hasDisc1;
                bool hasDisc5;
                int cost1 = HazardorIdolShopSystem.GetEffectiveTrophyChipPrice(local, i, 1, out hasDisc1);
                int cost5 = HazardorIdolShopSystem.GetEffectiveTrophyChipPrice(local, i, 5, out hasDisc5);

                bool can1 = unlocked && prefab != null && myChips >= cost1;
                bool can5 = unlocked && prefab != null && myChips >= cost5;

                card.Buy1Button.interactable = unlocked && prefab != null;
                card.Buy5Button.interactable = unlocked && prefab != null;

                if (!unlocked)
                {
                    string lockedLabel = CasinoLocalization.Loc(lockTok);
                    card.Buy1BtnText.text = "<size=13>" + lockedLabel + "</size>";
                    card.Buy5BtnText.text = "—";
                    card.Buy5Button.interactable = false;
                }
                else
                {
                    string c1Col = (myChips >= cost1) ? (hasDisc1 ? "#78F8A8" : "#FFF4D0") : "#FF8888";
                    string c5Col = (myChips >= cost5) ? (hasDisc5 ? "#78F8A8" : "#D6FFE4") : "#FF8888";

                    card.Buy1BtnText.text = string.Format("<color={0}>{1}</color>",
                        c1Col, CasinoLocalization.LocFmt(hasDisc1 ? "$cas_shop_btn_buy_qty_disc" : "$cas_shop_btn_buy_qty", 1, cost1));
                    card.Buy5BtnText.text = string.Format("<color={0}>{1}</color>",
                        c5Col, CasinoLocalization.LocFmt(hasDisc5 ? "$cas_shop_btn_buy_qty_disc" : "$cas_shop_btn_buy_qty", 5, cost5));
                }

                ApplyButtonNineSlice(card.Buy1Button, can1 ? "Ui_BtnGold.png" : "Ui_BtnSlate.png", can1);
                ApplyButtonNineSlice(card.Buy5Button, can5 ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png", can5);
            }
        }

        private static void RefreshBossTrophiesTab(Player local, int myChips)
        {
            int maxStock = HazardorIdolShopSystem.GetMaxBossTrophyStock();
            s_bossTrophiesBannerText.text = CasinoLocalization.LocFmt("$cas_shop_bosstrophies_banner", maxStock);

            for (int i = 0; i < HazardorIdolShopSystem.BossTrophyCount; i++)
            {
                BossTrophyShowcaseCard card = s_bossTrophyCards[i];
                BossTrophyCatalogEntry entry = HazardorIdolShopSystem.BossTrophyCatalog[i];
                GameObject prefab = HazardorIdolShopSystem.ResolvePrefabByNameOrSharedToken(entry.PrefabName, entry.SharedNameToken);

                card.IconImage.sprite = HazardorIdolShopSystem.GetPrefabIconOrChipFallback(prefab);
                card.NameText.text = HazardorIdolShopSystem.GetPrefabLocalizedName(prefab, entry.SharedNameToken);

                string lockText;
                bool unlocked = HazardorIdolShopSystem.IsBossTrophyUnlocked(i, out lockText);
                int rem = HazardorIdolShopSystem.GetRemainingBossTrophyStock(i);
                string elemLabel = CasinoLocalization.Loc(entry.ElemToken);

                string stockBadge = !unlocked
                    ? ("<color=#B88484>" + lockText + "</color>")
                    : (rem > 0
                        ? string.Format("<color=#68F0A0><b>{0}/{1}</b></color>", rem, maxStock)
                        : string.Format("<color=#FF5858><b>0/{0}</b></color>", maxStock));
                card.SubText.text = CasinoLocalization.LocFmt("$cas_shop_bosstrophy_sub_fmt", elemLabel, stockBadge);

                int basePrice;
                bool hasDisc;
                int price = HazardorIdolShopSystem.GetEffectiveBossTrophyChipPrice(local, i, out basePrice, out hasDisc);
                bool canBuy = unlocked && rem > 0 && prefab != null && myChips >= price;
                card.BuyButton.interactable = unlocked && rem > 0 && prefab != null;

                if (!unlocked)
                {
                    card.BuyBtnText.text = "<size=13>" + lockText + "</size>";
                }
                else if (rem <= 0)
                {
                    card.BuyBtnText.text = "0 / " + maxStock;
                }
                else if (hasDisc)
                {
                    string col = (myChips >= price) ? "#78F8A8" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        col, CasinoLocalization.LocFmt("$cas_shop_btn_buy_disc", price.ToString("N0", CultureInfo.InvariantCulture)));
                }
                else
                {
                    string col = (myChips >= price) ? "#FFF4D0" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        col, CasinoLocalization.LocFmt("$cas_shop_btn_buy", price.ToString("N0", CultureInfo.InvariantCulture)));
                }

                ApplyButtonNineSlice(card.BuyButton, canBuy ? "Ui_BtnCrimson.png" : "Ui_BtnSlate.png", canBuy);
            }
        }

        private static void RefreshGemstonesTab(Player local, int myChips)
        {
            int maxStock = HazardorIdolShopSystem.GetMaxGemPoolStock();

            for (int p = 0; p < 2; p++)
            {
                string lockTok;
                bool unlocked = HazardorIdolShopSystem.IsGemPoolUnlocked(p, out lockTok);
                int rem = HazardorIdolShopSystem.GetRemainingGemPoolStock(p);
                string poolName = CasinoLocalization.Loc("$cas_gem_pool_" + p);

                string badge;
                if (!unlocked)
                {
                    badge = "<color=#B88484>[" + CasinoLocalization.Loc(lockTok) + "]</color>";
                }
                else if (rem <= 0)
                {
                    badge = string.Format("<color=#FF5858><b>[ 0/{0} ]</b></color>", maxStock);
                }
                else
                {
                    badge = string.Format("<color=#68F0A0><b>[ {0}/{1} ]</b></color>", rem, maxStock);
                }

                s_gemPoolTexts[p].text = string.Format("{0}\n<size=13>{1}</size>", poolName, badge);
                ApplyButtonNineSlice(s_gemPoolBtns[p], (p == s_selectedGemPool) ? "Ui_BtnCrimson.png" : "Ui_BtnSlate.png", true);
            }

            string selLockTok;
            bool selUnlocked = HazardorIdolShopSystem.IsGemPoolUnlocked(s_selectedGemPool, out selLockTok);
            int selRem = HazardorIdolShopSystem.GetRemainingGemPoolStock(s_selectedGemPool);
            string selPoolName = CasinoLocalization.Loc("$cas_gem_pool_" + s_selectedGemPool);
            string selBoss = CasinoLocalization.Loc(s_selectedGemPool == 1 ? "$cas_boss_t7" : "$cas_boss_t6");

            s_gemHeaderText.text = selPoolName;
            if (!selUnlocked)
            {
                s_gemStockBannerText.text = "<color=#FF7070><b>" + CasinoLocalization.Loc(selLockTok) + "</b></color>";
            }
            else if (selRem <= 0)
            {
                s_gemStockBannerText.text = "<color=#FF6060><b>" +
                    CasinoLocalization.LocFmt("$cas_shop_restock_hint", selBoss, maxStock) + "</b></color>";
            }
            else
            {
                s_gemStockBannerText.text = string.Format(
                    "<color=#68F0A0><b>{0}</b></color>   <color=#C8C0A8>({1})</color>",
                    CasinoLocalization.LocFmt("$cas_shop_stock_fmt", selRem, maxStock), selBoss);
            }

            GemstoneCatalogEntry[] catalog = (s_selectedGemPool == 1)
                ? HazardorIdolShopSystem.DeepNorthGemCatalog
                : HazardorIdolShopSystem.AshlandsGemCatalog;

            for (int c = 0; c < 4; c++)
            {
                GemstoneShowcaseCard card = s_gemCards[c];
                if (c >= catalog.Length)
                {
                    card.RootObj.SetActive(false);
                    continue;
                }

                card.RootObj.SetActive(true);
                GemstoneCatalogEntry entry = catalog[c];
                GameObject prefab = HazardorIdolShopSystem.ResolvePrefabByNameOrSharedToken(entry.CandidatePrefabName, entry.SharedNameToken);

                card.IconImage.sprite = HazardorIdolShopSystem.GetPrefabIconOrChipFallback(prefab);
                card.NameText.text = HazardorIdolShopSystem.GetPrefabLocalizedName(prefab, entry.SharedNameToken);
                card.DescText.text = HazardorIdolShopSystem.GetPrefabLocalizedDesc(prefab, entry.SharedDescToken);

                int basePrice;
                bool hasBeggarDiscount;
                int price = HazardorIdolShopSystem.GetEffectiveGemstoneChipPrice(local, s_selectedGemPool, out basePrice, out hasBeggarDiscount);

                bool canBuy = selUnlocked && selRem > 0 && prefab != null && myChips >= price;
                card.BuyButton.interactable = selUnlocked && selRem > 0 && prefab != null;

                if (!selUnlocked)
                {
                    card.BuyBtnText.text = CasinoLocalization.Loc(selLockTok);
                }
                else if (selRem <= 0)
                {
                    card.BuyBtnText.text = "0 / " + maxStock;
                }
                else if (hasBeggarDiscount)
                {
                    string priceCol = (myChips >= price) ? "#78F8A8" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        priceCol, CasinoLocalization.LocFmt("$cas_shop_btn_buy_disc", price));
                }
                else
                {
                    string priceCol = (myChips >= price) ? "#FFF4D0" : "#FF8888";
                    card.BuyBtnText.text = string.Format("<color={0}>{1}</color>",
                        priceCol, CasinoLocalization.LocFmt("$cas_shop_btn_buy", price));
                }

                ApplyButtonNineSlice(card.BuyButton, canBuy ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png", canBuy);
            }
        }

        private static void EnsureBuilt()
        {
            if (s_canvasObj != null) return;

            s_canvasObj = CasinoUiBuilder.CreateFullscreenCanvas("DvergrCasino_HazardorShopCanvas", 62, true);
            s_panelRoot = CasinoUiBuilder.CreateOrnatePanel(s_canvasObj.transform, "HazardorVaultPanel", Vector2.zero, new Vector2(1180f, 772f), false);

            // 1) Top Header Plaque
            GameObject hdrPlaque = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "HeaderPlaque", new Vector2(0f, 326f), new Vector2(1116f, 80f), false);
            CasinoUiBuilder.CreateSpriteIcon(hdrPlaque.transform, "CrownCrest", CasinoAssetAtlas.GetSlotSymbolSprite(4), new Vector2(-506f, 0f), new Vector2(54f, 54f));

            s_titleText = CasinoUiBuilder.CreateLabel(hdrPlaque.transform, "Title", "", 23, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.84f, 0.44f), new Vector2(-235f, 13f), new Vector2(450f, 34f));
            s_subtitleText = CasinoUiBuilder.CreateLabel(hdrPlaque.transform, "Subtitle", "", 13, TextAnchor.MiddleLeft,
                new Color(0.86f, 0.80f, 0.74f), new Vector2(-235f, -15f), new Vector2(450f, 22f));

            s_restockAllBtn = CasinoUiBuilder.CreateStyledButton(hdrPlaque.transform, "BtnRestockAll", "", 13,
                new Vector2(114f, 0f), new Vector2(236f, 46f), CasinoBtnStyle.Gold,
                HazardorIdolShopSystem.RequestPaidRestockEntireShopFromClient);
            s_restockAllBtnText = s_restockAllBtn.GetComponentInChildren<Text>();

            CasinoUiBuilder.CreateSpriteIcon(hdrPlaque.transform, "WalletChipIcon", CasinoAssetAtlas.GetChipSprite(100), new Vector2(256f, 0f), new Vector2(34f, 34f));
            s_walletText = CasinoUiBuilder.CreateLabel(hdrPlaque.transform, "Wallet", "", 19, TextAnchor.MiddleRight,
                Color.white, new Vector2(376f, 0f), new Vector2(198f, 38f));

            CasinoUiBuilder.CreateStyledButton(hdrPlaque.transform, "BtnClose", "✕", 20,
                new Vector2(514f, 0f), new Vector2(50f, 46f), CasinoBtnStyle.Crimson, Close);

            // 2) Top 4-Tab Category Switcher Bar (Sacred Idols | Enchant Trophies | Boss Trophies | Gemstones)
            float[] tabXs = new float[4] { -423f, -141f, 141f, 423f };
            for (int i = 0; i < 4; i++)
            {
                ShopCategoryTab tabVal = (ShopCategoryTab)i;
                Button btn = CasinoUiBuilder.CreateStyledButton(s_panelRoot.transform, "TopCategoryTab_" + i, "", 15,
                    new Vector2(tabXs[i], 254f), new Vector2(270f, 46f), CasinoBtnStyle.Slate,
                    () => SwitchCategoryTab(tabVal));
                s_topTabBtns[i] = btn;
                s_topTabTexts[i] = btn.GetComponentInChildren<Text>();
            }

            BuildIdolsTabView();
            BuildTrophiesTabView();
            BuildBossTrophiesTabView();
            BuildGemstonesTabView();

            s_canvasObj.SetActive(false);
        }

        private static GameObject CreateTabRoot(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(s_panelRoot.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1180f, 772f);
            return go;
        }

        private static void BuildIdolsTabView()
        {
            s_idolsRoot = CreateTabRoot("Tab0_SacredIdols");

            // Left Sidebar: 8 Biome Tiers (T0..T7)
            for (int t = 0; t < 8; t++)
            {
                int tierIdx = t;
                Button tb = CasinoUiBuilder.CreateStyledButton(s_idolsRoot.transform, "TierTab_" + tierIdx, "", 14,
                    new Vector2(-416f, 184f - tierIdx * 69f), new Vector2(286f, 62f), CasinoBtnStyle.Slate,
                    () => { s_selectedTier = tierIdx; CasinoMusicAndSfx.PlayChipClink(); });
                s_tierTabBtns[tierIdx] = tb;
                s_tierTabTexts[tierIdx] = tb.GetComponentInChildren<Text>();
            }

            // Right Area: Selected Biome Header & 2x2 Sacred Idol Showcase Cards
            GameObject tierBanner = CasinoUiBuilder.CreateOrnatePanel(s_idolsRoot.transform, "TierBanner", new Vector2(154f, 182f), new Vector2(792f, 68f), true);
            s_tierHeaderText = CasinoUiBuilder.CreateLabel(tierBanner.transform, "TierHdr", "", 21, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.88f, 0.50f), new Vector2(10f, 13f), new Vector2(742f, 28f));
            s_tierStockBannerText = CasinoUiBuilder.CreateLabel(tierBanner.transform, "TierStockBanner", "", 14, TextAnchor.MiddleLeft,
                Color.white, new Vector2(10f, -14f), new Vector2(742f, 22f));

            bool[] isWeapArr = new bool[] { true, false, true, false };
            bool[] isDestrArr = new bool[] { false, false, true, true };
            Vector2[] cardPositions = new Vector2[]
            {
                new Vector2(-46f, 24f),
                new Vector2(354f, 24f),
                new Vector2(-46f, -206f),
                new Vector2(354f, -206f)
            };

            for (int c = 0; c < 4; c++)
            {
                int idx = c;
                bool isW = isWeapArr[idx];
                bool isD = isDestrArr[idx];

                Color borderCol = isD ? new Color(0.92f, 0.26f, 0.26f, 0.9f) : new Color(0.95f, 0.78f, 0.28f, 0.9f);
                GameObject cardGo = CasinoUiBuilder.CreateOrnatePanel(s_idolsRoot.transform, "IdolCard_" + idx,
                    cardPositions[idx], new Vector2(388f, 214f), !isD);

                GameObject iconFrame = CasinoUiBuilder.CreatePanel(cardGo.transform, "IconBg", new Vector2(74f, 74f), new Color(0.06f, 0.06f, 0.08f, 0.96f));
                iconFrame.GetComponent<RectTransform>().anchoredPosition = new Vector2(-136f, 50f);
                CasinoUiBuilder.AddGoldOutline(iconFrame, borderCol, 1.5f);

                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconFrame.transform, false);
                iconObj.GetComponent<RectTransform>().sizeDelta = new Vector2(62f, 62f);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;

                Text nameTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Name", "", 17, TextAnchor.MiddleLeft,
                    isD ? new Color(1.0f, 0.66f, 0.62f) : new Color(1.0f, 0.90f, 0.52f),
                    new Vector2(42f, 52f), new Vector2(256f, 64f));

                Text descTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Desc", "", 13, TextAnchor.UpperLeft,
                    new Color(0.88f, 0.86f, 0.80f), new Vector2(0f, -15f), new Vector2(348f, 62f));

                Button buyBtn = CasinoUiBuilder.CreateStyledButton(cardGo.transform, "BtnBuy", "Buy", 16,
                    new Vector2(0f, -74f), new Vector2(348f, 46f),
                    isD ? CasinoBtnStyle.Crimson : CasinoBtnStyle.Gold,
                    () => HazardorIdolShopSystem.RequestBuyIdolFromClient(s_selectedTier, isW, isD));

                s_idolCards[idx] = new IdolShowcaseCard
                {
                    IsWeapon = isW,
                    IsDestruction = isD,
                    IconImage = iconImg,
                    NameText = nameTxt,
                    DescText = descTxt,
                    BuyButton = buyBtn,
                    BuyBtnText = buyBtn.GetComponentInChildren<Text>()
                };
            }
        }

        private static void BuildTrophiesTabView()
        {
            s_trophiesRoot = CreateTabRoot("Tab1_EnchantTrophies");

            GameObject banner = CasinoUiBuilder.CreateOrnatePanel(s_trophiesRoot.transform, "TrophiesBanner",
                new Vector2(0f, 186f), new Vector2(1116f, 54f), true);
            s_trophiesBannerText = CasinoUiBuilder.CreateLabel(banner.transform, "BannerTxt", "", 17, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.90f, 0.62f), Vector2.zero, new Vector2(1060f, 40f));

            Vector2[] trophyCardPositions = new Vector2[7]
            {
                new Vector2(-418f,  26f),
                new Vector2(-139f,  26f),
                new Vector2( 139f,  26f),
                new Vector2( 418f,  26f),
                new Vector2(-279f, -226f),
                new Vector2(   0f, -226f),
                new Vector2( 279f, -226f)
            };

            for (int i = 0; i < 7; i++)
            {
                int tIdx = i;
                GameObject cardGo = CasinoUiBuilder.CreateOrnatePanel(s_trophiesRoot.transform, "TrophyCard_" + tIdx,
                    trophyCardPositions[tIdx], new Vector2(268f, 236f), false);

                GameObject iconFrame = CasinoUiBuilder.CreatePanel(cardGo.transform, "IconBg", new Vector2(68f, 68f), new Color(0.06f, 0.06f, 0.08f, 0.96f));
                iconFrame.GetComponent<RectTransform>().anchoredPosition = new Vector2(-84f, 66f);
                CasinoUiBuilder.AddGoldOutline(iconFrame, new Color(0.95f, 0.78f, 0.28f, 0.9f), 1.5f);

                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconFrame.transform, false);
                iconObj.GetComponent<RectTransform>().sizeDelta = new Vector2(58f, 58f);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;

                Text nameTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Name", "", 16, TextAnchor.MiddleLeft,
                    new Color(1.0f, 0.92f, 0.62f), new Vector2(36f, 76f), new Vector2(156f, 46f));

                Text subTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Sub", "", 13, TextAnchor.UpperLeft,
                    new Color(0.86f, 0.84f, 0.78f), new Vector2(0f, 12f), new Vector2(236f, 40f));

                Button buy1Btn = CasinoUiBuilder.CreateStyledButton(cardGo.transform, "BtnBuy1", "x1", 15,
                    new Vector2(0f, -34f), new Vector2(236f, 40f), CasinoBtnStyle.Gold,
                    () => HazardorIdolShopSystem.RequestBuyEnchantTrophyFromClient(tIdx, 1));

                Button buy5Btn = CasinoUiBuilder.CreateStyledButton(cardGo.transform, "BtnBuy5", "x5", 15,
                    new Vector2(0f, -82f), new Vector2(236f, 40f), CasinoBtnStyle.Emerald,
                    () => HazardorIdolShopSystem.RequestBuyEnchantTrophyFromClient(tIdx, 5));

                s_trophyCards[tIdx] = new TrophyShowcaseCard
                {
                    TrophyIndex = tIdx,
                    IconImage = iconImg,
                    NameText = nameTxt,
                    SubText = subTxt,
                    Buy1Button = buy1Btn,
                    Buy1BtnText = buy1Btn.GetComponentInChildren<Text>(),
                    Buy5Button = buy5Btn,
                    Buy5BtnText = buy5Btn.GetComponentInChildren<Text>()
                };
            }
        }

        private static void BuildBossTrophiesTabView()
        {
            s_bossTrophiesRoot = CreateTabRoot("Tab2_BossTrophies");

            GameObject banner = CasinoUiBuilder.CreateOrnatePanel(s_bossTrophiesRoot.transform, "BossTrophiesBanner",
                new Vector2(0f, 186f), new Vector2(1116f, 54f), true);
            s_bossTrophiesBannerText = CasinoUiBuilder.CreateLabel(banner.transform, "BannerTxt", "", 16, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.52f), Vector2.zero, new Vector2(1060f, 40f));

            Vector2[] cardPositions = new Vector2[7]
            {
                new Vector2(-418f,  26f),
                new Vector2(-139f,  26f),
                new Vector2( 139f,  26f),
                new Vector2( 418f,  26f),
                new Vector2(-279f, -226f),
                new Vector2(   0f, -226f),
                new Vector2( 279f, -226f)
            };

            for (int i = 0; i < 7; i++)
            {
                int bIdx = i;
                GameObject cardGo = CasinoUiBuilder.CreateOrnatePanel(s_bossTrophiesRoot.transform, "BossTrophyCard_" + bIdx,
                    cardPositions[bIdx], new Vector2(268f, 236f), true);

                GameObject iconFrame = CasinoUiBuilder.CreatePanel(cardGo.transform, "IconBg", new Vector2(74f, 74f), new Color(0.06f, 0.05f, 0.07f, 0.96f));
                iconFrame.GetComponent<RectTransform>().anchoredPosition = new Vector2(-82f, 60f);
                CasinoUiBuilder.AddGoldOutline(iconFrame, new Color(0.96f, 0.44f, 0.34f, 0.95f), 1.5f);

                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconFrame.transform, false);
                iconObj.GetComponent<RectTransform>().sizeDelta = new Vector2(62f, 62f);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;

                Text nameTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Name", "", 16, TextAnchor.MiddleLeft,
                    new Color(1.0f, 0.86f, 0.56f), new Vector2(38f, 60f), new Vector2(154f, 58f));

                Text subTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Sub", "", 13, TextAnchor.UpperLeft,
                    new Color(0.88f, 0.85f, 0.78f), new Vector2(0f, -4f), new Vector2(236f, 44f));

                Button buyBtn = CasinoUiBuilder.CreateStyledButton(cardGo.transform, "BtnBuyBossTrophy", "Buy", 15,
                    new Vector2(0f, -72f), new Vector2(236f, 46f), CasinoBtnStyle.Crimson,
                    () => HazardorIdolShopSystem.RequestBuyBossTrophyFromClient(bIdx));

                s_bossTrophyCards[bIdx] = new BossTrophyShowcaseCard
                {
                    BossIndex = bIdx,
                    IconImage = iconImg,
                    NameText = nameTxt,
                    SubText = subTxt,
                    BuyButton = buyBtn,
                    BuyBtnText = buyBtn.GetComponentInChildren<Text>()
                };
            }
        }

        private static void BuildGemstonesTabView()
        {
            s_gemsRoot = CreateTabRoot("Tab2_Gemstones");

            // Left Sidebar: 2 Gemstone Realms (0 = Ashlands post-Fader, 1 = Deep North post-FrozenKing)
            for (int p = 0; p < 2; p++)
            {
                int poolIdx = p;
                Button pb = CasinoUiBuilder.CreateStyledButton(s_gemsRoot.transform, "GemPoolTab_" + poolIdx, "", 15,
                    new Vector2(-416f, 170f - poolIdx * 102f), new Vector2(286f, 88f), CasinoBtnStyle.Slate,
                    () => { s_selectedGemPool = poolIdx; CasinoMusicAndSfx.PlayChipClink(); });
                s_gemPoolBtns[poolIdx] = pb;
                s_gemPoolTexts[poolIdx] = pb.GetComponentInChildren<Text>();
            }

            GameObject gemBanner = CasinoUiBuilder.CreateOrnatePanel(s_gemsRoot.transform, "GemBanner", new Vector2(154f, 182f), new Vector2(792f, 68f), true);
            s_gemHeaderText = CasinoUiBuilder.CreateLabel(gemBanner.transform, "GemHdr", "", 21, TextAnchor.MiddleLeft,
                new Color(0.56f, 0.96f, 0.78f), new Vector2(10f, 13f), new Vector2(742f, 28f));
            s_gemStockBannerText = CasinoUiBuilder.CreateLabel(gemBanner.transform, "GemStockBanner", "", 14, TextAnchor.MiddleLeft,
                Color.white, new Vector2(10f, -14f), new Vector2(742f, 22f));

            Vector2[] cardPositions = new Vector2[]
            {
                new Vector2(-46f, 24f),
                new Vector2(354f, 24f),
                new Vector2(-46f, -206f),
                new Vector2(354f, -206f)
            };

            for (int c = 0; c < 4; c++)
            {
                int slotIdx = c;
                GameObject cardGo = CasinoUiBuilder.CreateOrnatePanel(s_gemsRoot.transform, "GemCard_" + slotIdx,
                    cardPositions[slotIdx], new Vector2(388f, 214f), true);

                GameObject iconFrame = CasinoUiBuilder.CreatePanel(cardGo.transform, "IconBg", new Vector2(74f, 74f), new Color(0.06f, 0.06f, 0.08f, 0.96f));
                iconFrame.GetComponent<RectTransform>().anchoredPosition = new Vector2(-136f, 50f);
                CasinoUiBuilder.AddGoldOutline(iconFrame, new Color(0.42f, 0.92f, 0.68f, 0.9f), 1.5f);

                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconFrame.transform, false);
                iconObj.GetComponent<RectTransform>().sizeDelta = new Vector2(62f, 62f);
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;

                Text nameTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Name", "", 18, TextAnchor.MiddleLeft,
                    new Color(0.72f, 1.0f, 0.86f), new Vector2(42f, 52f), new Vector2(256f, 64f));

                Text descTxt = CasinoUiBuilder.CreateLabel(cardGo.transform, "Desc", "", 13, TextAnchor.UpperLeft,
                    new Color(0.88f, 0.88f, 0.84f), new Vector2(0f, -15f), new Vector2(348f, 62f));

                Button buyBtn = CasinoUiBuilder.CreateStyledButton(cardGo.transform, "BtnBuyGem", "Buy", 16,
                    new Vector2(0f, -74f), new Vector2(348f, 46f), CasinoBtnStyle.Emerald,
                    () => HazardorIdolShopSystem.RequestBuyGemstoneFromClient(s_selectedGemPool, slotIdx));

                s_gemCards[slotIdx] = new GemstoneShowcaseCard
                {
                    RootObj = cardGo,
                    SlotIndex = slotIdx,
                    IconImage = iconImg,
                    NameText = nameTxt,
                    DescText = descTxt,
                    BuyButton = buyBtn,
                    BuyBtnText = buyBtn.GetComponentInChildren<Text>()
                };
            }
        }
    }
}
