using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.InventorySystem
{
    /// <summary>
    /// Native Player Inventory Gear, Simultaneous Utility Artifacts (Belt + Wisplight + Wishbone),
    /// Lineage 2 Jewelry Slots, Auto-Equip on Pickup, and Unlockable Wardrobe Collection Tracking:
    /// - Main Backpack stays 100% original vanilla 8x4 (32 slots, rows y = 0..3).
    /// - 12 Dedicated Slots (2x6 grid, flat indices 32..43):
    ///   Left Column (indices 0..5):
    ///     0 -> (0, 4) Helmet    (Шлем)
    ///     1 -> (1, 4) Chest     (Броня)
    ///     2 -> (2, 4) Legs      (Поножи)
    ///     3 -> (3, 4) Shoulder  (Плащ)
    ///     4 -> (4, 4) Belt      (Пояс Мегингъёрд / общие Utility)
    ///     5 -> (5, 4) Wisplight (Светлячок — Demister)
    ///   Right Column (indices 6..11):
    ///     6 -> (6, 4) Wishbone  (Дужка / Кость желаний)
    ///     7 -> (7, 4) Necklace  (Ожерелье — L2 Jewelry)
    ///     8 -> (0, 5) Earring I (Серьга I — L2 Jewelry)
    ///     9 -> (1, 5) Earring II(Серьга II — L2 Jewelry)
    ///    10 -> (2, 5) Ring I    (Кольцо I — L2 Jewelry)
    ///    11 -> (3, 5) Ring II   (Кольцо II — L2 Jewelry)
    /// - Cells (4..7, 5) (flat 44..47) are 4 hidden inactive padding cells.
    /// - Belt (slot 4), Wisplight (slot 5), and Wishbone (slot 6) can ALL be worn simultaneously and stack all effects!
    /// </summary>
    public static class PlayerInventorySystem
    {
        public const int BagWidth = 8;
        public const int BaseVanillaRows = 4;
        public const int MaxVanillaBagRows = 9;
        public const int DedicatedExtraRows = 2; // 12 dedicated gear/jewelry slots + 4 hidden padding cells
        public const int TotalInventoryRows = 6; // Legacy base 4+2 constant (use GetTotalInventoryHeight for dynamic bags)
        public const int MaxPossibleInventoryRows = 14;

        public const int ArmorAndArtifactSlotCount = 7; // 0..3 Armor + 4 Belt + 5 Amulet + 6 Wisplight/Wishbone
        public const int JewelryStartSlot = 7;          // 7..11 L2 Jewelry
        public const int JewelrySlotCount = 5;
        public const int TotalSpecialSlotCount = 12;

        public const int SlotHelmet = 0;
        public const int SlotChest = 1;
        public const int SlotLegs = 2;
        public const int SlotCape = 3;
        public const int SlotBelt = 4;
        public const int SlotAmulet = 5;
        public const int SlotWisplight = 6; // Shared Wisplight + Wishbone slot at top of Right Column ("Бижутерия")

        public const string CustomDataLockedSlots = "PotF_RunicLockedSlots";
        public const string CustomDataVanity = "PotF_ValkyrieIllusion";
        public const string CustomDataUnlockedWardrobe = "PotF_UnlockedWardrobe";
        public const string CustomDataJewelryType = "PotF_JewelryType";

        private static readonly HashSet<Inventory> s_playerInventories = new HashSet<Inventory>();
        private static readonly Dictionary<Inventory, Player> s_inventoryOwners = new Dictionary<Inventory, Player>();
        private static readonly Dictionary<Inventory, int> s_activeBagRows = new Dictionary<Inventory, int>();
        private static readonly HashSet<int> s_lockedSlotCodes = new HashSet<int>();
        private static Player s_lockedCacheOwner;

        // Simultaneous 3-slot Utility tracking per Player (4=Belt, 5=Amulet, 6=Wisplight/Wishbone)
        private static readonly Dictionary<Player, ItemDrop.ItemData[]> s_equippedUtilities =
            new Dictionary<Player, ItemDrop.ItemData[]>();
        private static readonly Dictionary<Player, HashSet<StatusEffect>> s_activeExtraUtilityEffects =
            new Dictionary<Player, HashSet<StatusEffect>>();

        // Permanent Wardrobe Collection unlock tracking for local Player
        private static readonly HashSet<string> s_unlockedWardrobePrefabs =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Player s_wardrobeCacheOwner;

        private static bool s_inTombstoneTransfer;
        private static bool s_suppressAutoRoute;
        private static bool s_inEquipCall;
        private static bool s_inEquipInventoryItems;

        private static readonly MethodInfo s_invChangedMethod =
            AccessTools.Method(typeof(Inventory), "Changed");
        private static readonly MethodInfo s_invFindFreeStackMethod =
            AccessTools.Method(typeof(Inventory), "FindFreeStackSpace", new Type[] { typeof(string), typeof(float) });
        private static readonly MethodInfo s_gridGetButtonPos =
            AccessTools.Method(typeof(InventoryGrid), "GetButtonPos", new Type[] { typeof(GameObject) });

        private static readonly FieldInfo s_helmetItemField = AccessTools.Field(typeof(Humanoid), "m_helmetItem");
        private static readonly FieldInfo s_chestItemField = AccessTools.Field(typeof(Humanoid), "m_chestItem");
        private static readonly FieldInfo s_legItemField = AccessTools.Field(typeof(Humanoid), "m_legItem");
        private static readonly FieldInfo s_shoulderItemField = AccessTools.Field(typeof(Humanoid), "m_shoulderItem");
        internal static readonly FieldInfo s_utilityItemField = AccessTools.Field(typeof(Humanoid), "m_utilityItem");
        private static readonly FieldInfo s_trinketItemField = AccessTools.Field(typeof(Humanoid), "m_trinketItem");
        private static readonly FieldInfo s_equipStatusEffectsField = AccessTools.Field(typeof(Humanoid), "m_equipmentStatusEffects");
        private static readonly FieldInfo s_semanField = AccessTools.Field(typeof(Character), "m_seman");
        private static readonly FieldInfo s_playerIsLoadingField = AccessTools.Field(typeof(Player), "m_isLoading");
        private static readonly MethodInfo s_setupEquipmentMethod = AccessTools.Method(typeof(Humanoid), "SetupEquipment", new Type[0]);
        private static readonly MethodInfo s_updateEquipStatusMethod = AccessTools.Method(typeof(Humanoid), "UpdateEquipmentStatusEffects", new Type[0]);

        public static bool IsActive
        {
            get { return InventorySystemModule.IsInventoryActive; }
        }

        public static void Shutdown()
        {
            s_playerInventories.Clear();
            s_inventoryOwners.Clear();
            s_activeBagRows.Clear();
            s_lockedSlotCodes.Clear();
            s_lockedCacheOwner = null;
            s_equippedUtilities.Clear();
            s_activeExtraUtilityEffects.Clear();
            s_unlockedWardrobePrefabs.Clear();
            s_wardrobeCacheOwner = null;
            s_inTombstoneTransfer = false;
            s_suppressAutoRoute = false;
            s_inEquipCall = false;
            s_inEquipInventoryItems = false;
        }

        public static bool IsPlayerCurrentlyLoading(Player player)
        {
            return player != null && s_playerIsLoadingField != null && (bool)s_playerIsLoadingField.GetValue(player);
        }

        public static void SetCachedBagRows(Inventory inv, int bagRows)
        {
            if (inv != null)
            {
                s_activeBagRows[inv] = Mathf.Clamp(bagRows, BaseVanillaRows, MaxVanillaBagRows);
            }
        }

        public static int GetCachedOrSavedBagRows(Player player)
        {
            if (player != null && player.GetInventory() != null)
            {
                int cached;
                if (s_activeBagRows.TryGetValue(player.GetInventory(), out cached))
                {
                    return Mathf.Clamp(cached, BaseVanillaRows, MaxVanillaBagRows);
                }
            }
            return GetBagRowCount(player);
        }

        public static int GetBagRowCount(Player player)
        {
            Player p = player != null ? player : Player.m_localPlayer;
            if (p != null)
            {
                string raw;
                int parsed;
                if (p.TryGetUniqueKeyValue("invrows", out raw) &&
                    !string.IsNullOrEmpty(raw) &&
                    int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    return Mathf.Clamp(parsed, BaseVanillaRows, MaxVanillaBagRows);
                }
                Inventory pInv = p.GetInventory();
                if (pInv != null)
                {
                    int cached;
                    if (s_activeBagRows.TryGetValue(pInv, out cached))
                    {
                        return Mathf.Clamp(cached, BaseVanillaRows, MaxVanillaBagRows);
                    }
                }
            }
            return BaseVanillaRows;
        }

        public static int GetBagRowCount()
        {
            return GetBagRowCount(Player.m_localPlayer);
        }

        public static int GetBagRowCountForInventory(Inventory inv)
        {
            Player owner = GetOwnerForInventory(inv);
            if (owner != null)
            {
                return GetBagRowCount(owner);
            }
            int cached;
            if (inv != null && s_activeBagRows.TryGetValue(inv, out cached))
            {
                return Mathf.Clamp(cached, BaseVanillaRows, MaxVanillaBagRows);
            }
            return GetBagRowCount(Player.m_localPlayer);
        }

        public static int GetTotalInventoryHeight(Player player)
        {
            int br = GetBagRowCount(player);
            return IsActive ? (br + DedicatedExtraRows) : br;
        }

        public static int GetTotalInventoryHeightForInventory(Inventory inv)
        {
            int br = GetBagRowCountForInventory(inv);
            return IsActive ? (br + DedicatedExtraRows) : br;
        }

        public static int GetTotalInventoryHeight()
        {
            return GetTotalInventoryHeight(Player.m_localPlayer);
        }

        public static Vector2i GetSpecialSlotGridPos(int specialIndex0To11, int bagRows)
        {
            int br = Mathf.Clamp(bagRows, BaseVanillaRows, MaxVanillaBagRows);
            int flat = br * BagWidth + specialIndex0To11;
            return new Vector2i(flat % BagWidth, flat / BagWidth);
        }

        public static Vector2i GetSpecialSlotGridPos(int specialIndex0To11)
        {
            return GetSpecialSlotGridPos(specialIndex0To11, GetBagRowCount());
        }

        public static int GetSpecialSlotIndexFromPos(Vector2i pos, int bagRows)
        {
            int br = Mathf.Clamp(bagRows, BaseVanillaRows, MaxVanillaBagRows);
            if (pos.x < 0 || pos.x >= BagWidth || pos.y < br || pos.y >= br + DedicatedExtraRows)
            {
                return -1;
            }
            int idx = (pos.y - br) * BagWidth + pos.x;
            return (idx >= 0 && idx < TotalSpecialSlotCount) ? idx : -1;
        }

        public static int GetSpecialSlotIndexFromPos(Vector2i pos)
        {
            return GetSpecialSlotIndexFromPos(pos, GetBagRowCount());
        }

        public static bool IsEquipmentOrArtifactSlotPos(Vector2i pos, int bagRows)
        {
            if (!IsActive) return false;
            int idx = GetSpecialSlotIndexFromPos(pos, bagRows);
            return idx >= 0 && idx < ArmorAndArtifactSlotCount;
        }

        public static bool IsEquipmentOrArtifactSlotPos(Vector2i pos)
        {
            return IsEquipmentOrArtifactSlotPos(pos, GetBagRowCount());
        }

        public static bool IsJewelrySlotPos(Vector2i pos, int bagRows)
        {
            if (!IsActive) return false;
            int idx = GetSpecialSlotIndexFromPos(pos, bagRows);
            return idx >= JewelryStartSlot && idx < TotalSpecialSlotCount;
        }

        public static bool IsJewelrySlotPos(Vector2i pos)
        {
            return IsJewelrySlotPos(pos, GetBagRowCount());
        }

        public static bool IsUnusedPaddingPos(Vector2i pos, int bagRows)
        {
            if (!IsActive) return false;
            int br = Mathf.Clamp(bagRows, BaseVanillaRows, MaxVanillaBagRows);
            if (pos.y < br) return false;
            return GetSpecialSlotIndexFromPos(pos, br) < 0;
        }

        public static bool IsUnusedPaddingPos(Vector2i pos)
        {
            return IsUnusedPaddingPos(pos, GetBagRowCount());
        }

        public static void ShiftSpecialItemsOnBagResize(Inventory inv, int oldBagRows, int newBagRows)
        {
            if (inv == null || !IsActive) return;
            int oldBr = Mathf.Clamp(oldBagRows, BaseVanillaRows, MaxVanillaBagRows);
            int newBr = Mathf.Clamp(newBagRows, BaseVanillaRows, MaxVanillaBagRows);
            if (oldBr == newBr)
            {
                SetCachedBagRows(inv, newBr);
                return;
            }

            inv.SetHeight(Mathf.Max(oldBr, newBr) + DedicatedExtraRows);
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDrop.ItemData it = items[i];
                    if (it == null) continue;
                    if (it.m_gridPos.x >= 0 && it.m_gridPos.x < BagWidth &&
                        it.m_gridPos.y >= oldBr && it.m_gridPos.y < oldBr + DedicatedExtraRows)
                    {
                        int spIdx = (it.m_gridPos.y - oldBr) * BagWidth + it.m_gridPos.x;
                        if (spIdx >= 0 && spIdx < TotalSpecialSlotCount)
                        {
                            it.m_gridPos = GetSpecialSlotGridPos(spIdx, newBr);
                        }
                    }
                }
            }
            SetCachedBagRows(inv, newBr);
        }

        public static bool IsWisplightItem(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            if (item.m_dropPrefab != null && string.Equals(item.m_dropPrefab.name, "Demister", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (string.Equals(item.m_shared.m_name, "$item_demister", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (item.m_shared.m_equipStatusEffect != null && item.m_shared.m_equipStatusEffect is SE_Demister)
            {
                return true;
            }
            return false;
        }

        public static bool IsWishboneItem(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            if (item.m_dropPrefab != null && string.Equals(item.m_dropPrefab.name, "Wishbone", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (string.Equals(item.m_shared.m_name, "$item_wishbone", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (item.m_shared.m_equipStatusEffect != null && item.m_shared.m_equipStatusEffect is SE_Finder)
            {
                return true;
            }
            return false;
        }

        public static bool IsNativeTrinketItem(ItemDrop.ItemData item)
        {
            return item != null && item.m_shared != null && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trinket;
        }

        public static bool IsAmuletItem(ItemDrop.ItemData item)
        {
            if (item == null) return false;
            if (IsNativeTrinketItem(item)) return true;
            if (item.m_customData != null)
            {
                string kind;
                if (item.m_customData.TryGetValue(CustomDataJewelryType, out kind) &&
                    (string.Equals(kind, "Amulet", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(kind, "Ward", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(kind, "Trinket", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
            if (item.m_dropPrefab != null)
            {
                string pName = item.m_dropPrefab.name;
                if (pName.StartsWith("PotF_Amulet_", StringComparison.OrdinalIgnoreCase) ||
                    pName.StartsWith("PotF_Trinket_", StringComparison.OrdinalIgnoreCase) ||
                    pName.StartsWith("PotF_Ward_", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Maps any wearable Armor, Trinket/Ward, or Utility Artifact to its exact dedicated slot 0..6:
        /// 0=Helmet, 1=Chest, 2=Legs, 3=Shoulder, 4=Belt, 5=Ward/Trinket (Оберег), 6=Wisplight/Wishbone (or -1 if not wearable gear).
        /// </summary>
        public static int GetEquipmentColumnForItem(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return -1;
            switch (item.m_shared.m_itemType)
            {
                case ItemDrop.ItemData.ItemType.Helmet:   return SlotHelmet;
                case ItemDrop.ItemData.ItemType.Chest:    return SlotChest;
                case ItemDrop.ItemData.ItemType.Legs:     return SlotLegs;
                case ItemDrop.ItemData.ItemType.Shoulder: return SlotCape;
                case ItemDrop.ItemData.ItemType.Trinket:  return SlotAmulet;
                case ItemDrop.ItemData.ItemType.Utility:
                    if (IsAmuletItem(item)) return SlotAmulet;
                    if (GetJewelryKindForItem(item) != null) return -1;
                    if (IsWisplightItem(item) || IsWishboneItem(item)) return SlotWisplight;
                    return SlotBelt;
                default:
                    return -1;
            }
        }

        public static bool IsUtilityArtifactSlot(int gearSlot)
        {
            return gearSlot >= SlotBelt && gearSlot <= SlotWisplight;
        }

        internal static ItemDrop.ItemData[] GetPlayerUtilityArray(Player p)
        {
            if (p == null) return null;
            ItemDrop.ItemData[] arr;
            if (!s_equippedUtilities.TryGetValue(p, out arr) || arr == null)
            {
                arr = new ItemDrop.ItemData[3]; // [0]=Belt(4), [1]=Amulet(5), [2]=Wisplight/Wishbone(6)
                s_equippedUtilities[p] = arr;
            }
            return arr;
        }

        public static ItemDrop.ItemData GetTrackedMultiUtilityItem(Player p, int gearSlot)
        {
            if (p == null || !IsUtilityArtifactSlot(gearSlot)) return null;
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData[] arr = GetPlayerUtilityArray(p);
            int idx = gearSlot - SlotBelt;
            ItemDrop.ItemData tracked = arr[idx];
            if (tracked != null && !IsNativeTrinketItem(tracked) && tracked.m_equipped && (inv == null || inv.ContainsItem(tracked)))
            {
                return tracked;
            }
            arr[idx] = null;
            return null;
        }

        public static ItemDrop.ItemData GetEquippedItemInGearSlot(Player p, int gearSlot0To6)
        {
            if (p == null || gearSlot0To6 < 0 || gearSlot0To6 >= ArmorAndArtifactSlotCount) return null;
            Inventory inv = p.GetInventory();

            switch (gearSlot0To6)
            {
                case SlotHelmet:   return s_helmetItemField != null ? s_helmetItemField.GetValue(p) as ItemDrop.ItemData : null;
                case SlotChest:    return s_chestItemField != null ? s_chestItemField.GetValue(p) as ItemDrop.ItemData : null;
                case SlotLegs:     return s_legItemField != null ? s_legItemField.GetValue(p) as ItemDrop.ItemData : null;
                case SlotCape:     return s_shoulderItemField != null ? s_shoulderItemField.GetValue(p) as ItemDrop.ItemData : null;
                case SlotBelt:
                case SlotAmulet:
                case SlotWisplight:
                    {
                        if (gearSlot0To6 == SlotAmulet && s_trinketItemField != null)
                        {
                            ItemDrop.ItemData trinket = s_trinketItemField.GetValue(p) as ItemDrop.ItemData;
                            if (trinket != null && trinket.m_equipped && (inv == null || inv.ContainsItem(trinket)))
                            {
                                return trinket;
                            }
                        }

                        return GetTrackedMultiUtilityItem(p, gearSlot0To6);
                    }
                default:
                    return null;
            }
        }

        internal static void RefreshPrimaryHumanoidUtilityField(Player p)
        {
            if (p == null || s_utilityItemField == null) return;
            // Prefer Belt (Slot 4) in m_utilityItem so Megingjord renders its 3D belt mesh on VisEquipment,
            // falling back to Amulet (Slot 5) or Wisplight/Wishbone (Slot 6)
            ItemDrop.ItemData primary = GetEquippedItemInGearSlot(p, SlotBelt);
            if (primary == null)
            {
                ItemDrop.ItemData slot5 = GetEquippedItemInGearSlot(p, SlotAmulet);
                if (slot5 != null && !IsNativeTrinketItem(slot5))
                {
                    primary = slot5;
                }
            }
            if (primary == null) primary = GetEquippedItemInGearSlot(p, SlotWisplight);
            s_utilityItemField.SetValue(p, primary);
        }

        internal static bool InEquipCall
        {
            get { return s_inEquipCall; }
            set { s_inEquipCall = value; }
        }

        internal static bool SuppressAutoRoute
        {
            get { return s_suppressAutoRoute; }
            set { s_suppressAutoRoute = value; }
        }

        internal static bool InEquipInventoryItems
        {
            get { return s_inEquipInventoryItems; }
            set { s_inEquipInventoryItems = value; }
        }

        internal static void SyncStackedUtilityStatusEffects(Player p)
        {
            if (!IsActive || p == null || s_semanField == null) return;
            SEMan seman = s_semanField.GetValue(p) as SEMan;
            if (seman == null) return;

            HashSet<StatusEffect> tracked;
            if (!s_activeExtraUtilityEffects.TryGetValue(p, out tracked) || tracked == null)
            {
                tracked = new HashSet<StatusEffect>();
                s_activeExtraUtilityEffects[p] = tracked;
            }

            ItemDrop.ItemData primaryUtil = s_utilityItemField != null ? s_utilityItemField.GetValue(p) as ItemDrop.ItemData : null;
            StatusEffect primarySe = (primaryUtil != null && primaryUtil.m_equipped && primaryUtil.m_shared != null)
                ? primaryUtil.m_shared.m_equipStatusEffect
                : null;

            HashSet<StatusEffect> desiredExtra = new HashSet<StatusEffect>();
            for (int uSlot = SlotBelt; uSlot <= SlotWisplight; uSlot++)
            {
                ItemDrop.ItemData ut = GetEquippedItemInGearSlot(p, uSlot);
                if (ut == null || !ut.m_equipped || ut.m_shared == null || IsNativeTrinketItem(ut)) continue;
                StatusEffect se = ut.m_shared.m_equipStatusEffect;
                if (se == null || se == primarySe) continue;
                desiredExtra.Add(se);
            }

            // Remove any extra utility effects that were just unequipped (without touching primarySe managed by vanilla)
            List<StatusEffect> toRemove = null;
            foreach (StatusEffect oldSe in tracked)
            {
                if (!desiredExtra.Contains(oldSe))
                {
                    if (toRemove == null) toRemove = new List<StatusEffect>();
                    toRemove.Add(oldSe);
                }
            }
            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    StatusEffect rem = toRemove[i];
                    tracked.Remove(rem);
                    if (rem != null && rem != primarySe)
                    {
                        seman.RemoveStatusEffect(rem, false);
                    }
                }
            }

            // Ensure every equipped extra utility effect is active in SEMan (without adding to m_equipmentStatusEffects so weapon swaps never flicker Wisplight!)
            foreach (StatusEffect se in desiredExtra)
            {
                if (seman.GetStatusEffect(se.NameHash()) == null)
                {
                    seman.AddStatusEffect(se, false, 0, 0f);
                }
                tracked.Add(se);
            }

            // Also ensure primarySe itself is active if worn
            if (primarySe != null && seman.GetStatusEffect(primarySe.NameHash()) == null)
            {
                seman.AddStatusEffect(primarySe, false, 0, 0f);
            }
        }

        public static string GetJewelryKindForItem(ItemDrop.ItemData item)
        {
            if (item == null) return null;
            if (item.m_customData != null)
            {
                string kind;
                if (item.m_customData.TryGetValue(CustomDataJewelryType, out kind) && !string.IsNullOrEmpty(kind))
                {
                    return kind;
                }
            }
            if (item.m_dropPrefab != null)
            {
                string pName = item.m_dropPrefab.name;
                if (pName.StartsWith("PotF_Amulet_", StringComparison.OrdinalIgnoreCase)) return "Amulet";
                if (pName.StartsWith("PotF_Necklace_", StringComparison.OrdinalIgnoreCase)) return "Necklace";
                if (pName.StartsWith("PotF_Earring_", StringComparison.OrdinalIgnoreCase)) return "Earring";
                if (pName.StartsWith("PotF_Ring_", StringComparison.OrdinalIgnoreCase)) return "Ring";
            }
            return null;
        }

        public static bool CanPlaceInJewelrySlot(ItemDrop.ItemData item, int specialSlotIndex7To11)
        {
            string kind = GetJewelryKindForItem(item);
            if (string.IsNullOrEmpty(kind)) return false;

            switch (specialSlotIndex7To11)
            {
                case 7:
                    return string.Equals(kind, "Necklace", StringComparison.OrdinalIgnoreCase);
                case 8:
                case 9:
                    return string.Equals(kind, "Earring", StringComparison.OrdinalIgnoreCase);
                case 10:
                case 11:
                    return string.Equals(kind, "Ring", StringComparison.OrdinalIgnoreCase);
                default:
                    return false;
            }
        }

        // ====================================================================
        // PERMANENT WARDROBE COLLECTION TRACKING ("Облик" Unlocked Armors)
        // ====================================================================
        private static void EnsureWardrobeUnlocksLoaded(Player player)
        {
            if (player == null) return;
            if (s_wardrobeCacheOwner == player) return;

            s_wardrobeCacheOwner = player;
            s_unlockedWardrobePrefabs.Clear();

            if (player.m_customData == null) return;
            string raw;
            if (!player.m_customData.TryGetValue(CustomDataUnlockedWardrobe, out raw) || string.IsNullOrEmpty(raw))
            {
                return;
            }

            string[] parts = raw.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                s_unlockedWardrobePrefabs.Add(parts[i].Trim());
            }
        }

        private static void SaveWardrobeUnlocks(Player player)
        {
            if (player == null) return;
            if (player.m_customData == null)
            {
                player.m_customData = new Dictionary<string, string>();
            }

            StringBuilder sb = new StringBuilder();
            foreach (string prefabName in s_unlockedWardrobePrefabs)
            {
                if (string.IsNullOrEmpty(prefabName)) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(prefabName);
            }
            player.m_customData[CustomDataUnlockedWardrobe] = sb.ToString();
        }

        public static bool IsArmorUnlockedInWardrobe(Player player, string prefabName)
        {
            if (player == null || string.IsNullOrEmpty(prefabName)) return false;
            if (player.NoCostCheat()) return true;
            EnsureWardrobeUnlocksLoaded(player);
            return s_unlockedWardrobePrefabs.Contains(prefabName);
        }

        public static void ScanInventoryForWardrobeUnlocks(Player player, bool showUnlockNotification)
        {
            if (player == null) return;
            Inventory inv = player.GetInventory();
            if (inv == null) return;

            EnsureWardrobeUnlocksLoaded(player);
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            if (all == null) return;

            bool addedAny = false;
            for (int i = 0; i < all.Count; i++)
            {
                ItemDrop.ItemData it = all[i];
                if (it == null || it.m_shared == null) continue;
                ItemDrop.ItemData.ItemType t = it.m_shared.m_itemType;
                if (t != ItemDrop.ItemData.ItemType.Helmet &&
                    t != ItemDrop.ItemData.ItemType.Chest &&
                    t != ItemDrop.ItemData.ItemType.Legs &&
                    t != ItemDrop.ItemData.ItemType.Shoulder)
                {
                    continue;
                }

                string pName = ResolveItemPrefabName(it);
                if (string.IsNullOrEmpty(pName)) continue;

                if (s_unlockedWardrobePrefabs.Add(pName))
                {
                    addedAny = true;
                    if (showUnlockNotification && Localization.instance != null)
                    {
                        string disp = Localization.instance.Localize(it.m_shared.m_name);
                        player.Message(
                            MessageHud.MessageType.TopLeft,
                            string.Format(InventoryLocalization.Loc("$potf_wardrobe_unlocked_new", "Unlocked appearance: {0}"), disp),
                            0,
                            it.GetIcon());
                    }
                }
            }

            if (addedAny)
            {
                SaveWardrobeUnlocks(player);
            }
        }

        public static string ResolveItemPrefabName(ItemDrop.ItemData it)
        {
            if (it == null) return null;
            if (it.m_dropPrefab != null && !string.IsNullOrEmpty(it.m_dropPrefab.name))
            {
                return it.m_dropPrefab.name;
            }
            if (ObjectDB.instance != null && it.m_shared != null && !string.IsNullOrEmpty(it.m_shared.m_name))
            {
                List<GameObject> dbItems = ObjectDB.instance.m_items;
                for (int i = 0; i < dbItems.Count; i++)
                {
                    GameObject go = dbItems[i];
                    if (go == null) continue;
                    ItemDrop id = go.GetComponent<ItemDrop>();
                    if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null &&
                        string.Equals(id.m_itemData.m_shared.m_name, it.m_shared.m_name, StringComparison.Ordinal))
                    {
                        return go.name;
                    }
                }
            }
            return null;
        }

        // ====================================================================
        // INVENTORY REGISTRATION, SYNC & SAFE RESCUE
        // ====================================================================
        public static bool IsPlayerInventory(Inventory inv)
        {
            if (inv == null) return false;
            if (s_playerInventories.Contains(inv)) return true;
            if (Player.m_localPlayer != null && Player.m_localPlayer.GetInventory() == inv)
            {
                s_playerInventories.Add(inv);
                return true;
            }
            return false;
        }

        public static Player GetOwnerForInventory(Inventory inv)
        {
            if (inv == null) return null;
            Player owner;
            if (s_inventoryOwners.TryGetValue(inv, out owner) && owner != null)
            {
                return owner;
            }
            if (Player.m_localPlayer != null && Player.m_localPlayer.GetInventory() == inv)
            {
                s_inventoryOwners[inv] = Player.m_localPlayer;
                return Player.m_localPlayer;
            }
            return null;
        }

        public static void RegisterPlayerInventory(Player player)
        {
            if (player == null) return;
            Inventory inv = player.GetInventory();
            if (inv == null) return;

            s_playerInventories.Add(inv);
            s_inventoryOwners[inv] = player;
            if (IsActive)
            {
                inv.SetHeight(GetTotalInventoryHeight(player));
            }
        }

        internal static void NotifyInventoryChanged(Inventory inv)
        {
            if (inv == null || s_invChangedMethod == null) return;
            ParameterInfo[] ps = s_invChangedMethod.GetParameters();
            if (ps.Length == 0)
            {
                s_invChangedMethod.Invoke(inv, null);
            }
            else if (ps.Length == 2)
            {
                s_invChangedMethod.Invoke(inv, new object[] { false, false });
            }
        }

        internal static int InvokeFindFreeStackSpace(Inventory inv, string sharedName, float worldLevel)
        {
            if (inv == null || s_invFindFreeStackMethod == null || string.IsNullOrEmpty(sharedName)) return 0;
            return (int)s_invFindFreeStackMethod.Invoke(inv, new object[] { sharedName, worldLevel });
        }

        public static void EnsureEquippedGearSynchronized(Player player, Inventory inv)
        {
            if (!IsActive || s_suppressAutoRoute || player == null || inv == null) return;

            int bagRows = GetBagRowCount(player);
            SetCachedBagRows(inv, bagRows);
            int targetH = GetTotalInventoryHeight(player);
            if (inv.GetHeight() != targetH)
            {
                inv.SetHeight(targetH);
            }

            ScanInventoryForWardrobeUnlocks(player, false);
            EnsureCoinsWeightless(inv);

            for (int eqIdx = 0; eqIdx < ArmorAndArtifactSlotCount; eqIdx++)
            {
                ItemDrop.ItemData eqItem = GetEquippedItemInGearSlot(player, eqIdx);
                if (eqItem == null || !eqItem.m_equipped) continue;
                if (!inv.ContainsItem(eqItem)) continue;

                Vector2i desired = GetSpecialSlotGridPos(eqIdx, bagRows);
                if (eqItem.m_gridPos == desired) continue;

                ItemDrop.ItemData blocker = inv.GetItemAt(desired.x, desired.y);
                if (blocker != null && blocker != eqItem)
                {
                    if (eqItem.m_gridPos.x >= 0 && eqItem.m_gridPos.x < BagWidth &&
                        eqItem.m_gridPos.y >= 0 && eqItem.m_gridPos.y < bagRows)
                    {
                        blocker.m_gridPos = eqItem.m_gridPos;
                    }
                    else
                    {
                        Vector2i freeCell = FindFreeBagSlotRaw(inv, bagRows, eqItem);
                        if (freeCell.x >= 0)
                        {
                            blocker.m_gridPos = freeCell;
                        }
                    }
                }
                eqItem.m_gridPos = desired;
            }
        }

        public static void EnsureCoinsWeightless(Inventory inv)
        {
            if (ObjectDB.instance != null)
            {
                GameObject coinsPrefab = ObjectDB.instance.GetItemPrefab("Coins");
                if (coinsPrefab != null)
                {
                    ItemDrop id = coinsPrefab.GetComponent<ItemDrop>();
                    if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null)
                    {
                        id.m_itemData.m_shared.m_weight = 0f;
                    }
                }
            }
            if (inv == null) return;
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                ItemDrop.ItemData it = all[i];
                if (it != null && it.m_shared != null &&
                    (string.Equals(it.m_shared.m_name, "$item_coins", StringComparison.Ordinal) ||
                     (it.m_dropPrefab != null && string.Equals(it.m_dropPrefab.name, "Coins", StringComparison.OrdinalIgnoreCase))))
                {
                    it.m_shared.m_weight = 0f;
                }
            }
        }

        public static void NormalizeAndRescueItemsAfterResize(Player owner, Inventory inv)
        {
            if (inv == null || !IsActive) return;
            EnsureCoinsWeightless(inv);

            int bagRows = owner != null ? GetBagRowCount(owner) : GetBagRowCountForInventory(inv);
            int totalH = IsActive ? (bagRows + DedicatedExtraRows) : bagRows;
            SetCachedBagRows(inv, bagRows);

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items == null)
            {
                inv.SetHeight(totalH);
                return;
            }

            if (owner != null)
            {
                ScanInventoryForWardrobeUnlocks(owner, false);
            }

            s_suppressAutoRoute = true;
            try
            {
                // 1) Route all equipped Armor + Belt + Amulet + Wisplight/Wishbone directly into slots 0..6
                bool[] occupiedGear = new bool[ArmorAndArtifactSlotCount];
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDrop.ItemData it = items[i];
                    if (it == null || !it.m_equipped) continue;
                    int eqIdx = GetEquipmentColumnForItem(it);
                    if (eqIdx < 0 || eqIdx >= ArmorAndArtifactSlotCount) continue;

                    // Safe migration if a save previously had BOTH Wisplight and Wishbone equipped simultaneously
                    if (occupiedGear[eqIdx])
                    {
                        it.m_equipped = false;
                        continue;
                    }
                    occupiedGear[eqIdx] = true;

                    Vector2i desired = GetSpecialSlotGridPos(eqIdx, bagRows);
                    if (it.m_gridPos == desired) continue;

                    ItemDrop.ItemData blocker = inv.GetItemAt(desired.x, desired.y);
                    if (blocker != null && blocker != it)
                    {
                        blocker.m_gridPos = it.m_gridPos;
                    }
                    it.m_gridPos = desired;
                }

                // 1b) If bagRows > 4, migrate any unequipped Jewelry sitting at legacy y=4..5 up to the shifted Jewelry slots
                if (bagRows > BaseVanillaRows)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        ItemDrop.ItemData it = items[i];
                        if (it == null || it.m_equipped) continue;
                        if (GetJewelryKindForItem(it) == null) continue;
                        int legIdx = GetSpecialSlotIndexFromPos(it.m_gridPos, BaseVanillaRows);
                        if (legIdx >= JewelryStartSlot && legIdx < TotalSpecialSlotCount && CanPlaceInJewelrySlot(it, legIdx))
                        {
                            Vector2i newJPos = GetSpecialSlotGridPos(legIdx, bagRows);
                            if (inv.GetItemAt(newJPos.x, newJPos.y) == null)
                            {
                                it.m_gridPos = newJPos;
                            }
                        }
                    }
                }

                // 2) Rescue any non-matching or old vanity/overflow items sitting outside y = 0..(bagRows-1)
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (i >= items.Count) continue;
                    ItemDrop.ItemData it = items[i];
                    if (it == null) continue;

                    bool validPos = false;
                    if (it.m_gridPos.x >= 0 && it.m_gridPos.x < BagWidth &&
                        it.m_gridPos.y >= 0 && it.m_gridPos.y < bagRows)
                    {
                        validPos = true;
                    }
                    else
                    {
                        int spIdx = GetSpecialSlotIndexFromPos(it.m_gridPos, bagRows);
                        if (spIdx >= 0 && spIdx < ArmorAndArtifactSlotCount)
                        {
                            validPos = (GetEquipmentColumnForItem(it) == spIdx);
                        }
                        else if (spIdx >= JewelryStartSlot && spIdx < TotalSpecialSlotCount)
                        {
                            validPos = CanPlaceInJewelrySlot(it, spIdx);
                        }
                    }

                    if (validPos) continue;

                    Vector2i freeCell = FindFreeBagSlotRaw(inv, bagRows, it);
                    if (freeCell.x >= 0)
                    {
                        it.m_gridPos = freeCell;
                    }
                    else if (owner != null)
                    {
                        owner.DropItem(inv, it, it.m_stack);
                    }
                }

                inv.SetHeight(totalH);
                NotifyInventoryChanged(inv);
            }
            finally
            {
                s_suppressAutoRoute = false;
            }
        }

        internal static Vector2i FindFreeBagSlotRaw(Inventory inv, int bagRows, ItemDrop.ItemData ignoreItem)
        {
            for (int y = 0; y < bagRows; y++)
            {
                for (int x = 0; x < BagWidth; x++)
                {
                    ItemDrop.ItemData at = inv.GetItemAt(x, y);
                    if (at == null || at == ignoreItem)
                    {
                        return new Vector2i(x, y);
                    }
                }
            }
            return new Vector2i(-1, -1);
        }

        internal static void AutoRouteEquippedGear(Player player, ItemDrop.ItemData item)
        {
            if (!IsActive || s_suppressAutoRoute || player == null || item == null || !item.m_equipped) return;

            int eqIdx = GetEquipmentColumnForItem(item);
            if (eqIdx < 0 || eqIdx >= ArmorAndArtifactSlotCount) return;

            Inventory inv = player.GetInventory();
            if (inv == null || !inv.ContainsItem(item)) return;

            int bagRows = GetBagRowCount(player);
            Vector2i target = GetSpecialSlotGridPos(eqIdx, bagRows);
            if (item.m_gridPos == target) return;

            ItemDrop.ItemData occupant = inv.GetItemAt(target.x, target.y);
            Vector2i oldPos = item.m_gridPos;
            if (occupant != null && occupant != item)
            {
                if (oldPos.y >= bagRows || oldPos.x < 0 || oldPos.x >= BagWidth)
                {
                    Vector2i freeBag = FindFreeBagSlotRaw(inv, bagRows, item);
                    occupant.m_gridPos = freeBag.x >= 0 ? freeBag : new Vector2i(0, 0);
                }
                else
                {
                    occupant.m_gridPos = oldPos;
                }
            }

            item.m_gridPos = target;
            NotifyInventoryChanged(inv);
        }

        // ====================================================================
        // RUNIC SLOT LOCKING, SORT & QUICK-STACK
        // ====================================================================
        private static int EncodeSlot(int x, int y)
        {
            return (y & 0xFF) * 32 + (x & 0x1F);
        }

        private static void EnsureLockedSlotsLoaded(Player player)
        {
            if (player == null) return;
            if (s_lockedCacheOwner == player) return;

            s_lockedCacheOwner = player;
            s_lockedSlotCodes.Clear();

            if (player.m_customData == null) return;
            string raw;
            if (!player.m_customData.TryGetValue(CustomDataLockedSlots, out raw) || string.IsNullOrEmpty(raw))
            {
                return;
            }

            string[] parts = raw.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string[] xy = parts[i].Split(',');
                if (xy.Length != 2) continue;
                int x, y;
                if (int.TryParse(xy[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) &&
                    int.TryParse(xy[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
                {
                    if (x >= 0 && x < BagWidth && y >= 0 && y < MaxVanillaBagRows)
                    {
                        s_lockedSlotCodes.Add(EncodeSlot(x, y));
                    }
                }
            }
        }

        private static void SaveLockedSlots(Player player)
        {
            if (player == null) return;
            if (player.m_customData == null)
            {
                player.m_customData = new Dictionary<string, string>();
            }

            StringBuilder sb = new StringBuilder();
            foreach (int code in s_lockedSlotCodes)
            {
                int y = code / 32;
                int x = code % 32;
                if (y >= MaxVanillaBagRows) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(x.ToString(CultureInfo.InvariantCulture));
                sb.Append(',');
                sb.Append(y.ToString(CultureInfo.InvariantCulture));
            }
            player.m_customData[CustomDataLockedSlots] = sb.ToString();
        }

        public static bool IsSlotLocked(Player player, Vector2i pos)
        {
            if (player == null || pos.x < 0 || pos.y < 0 || pos.y >= GetBagRowCount(player)) return false;
            EnsureLockedSlotsLoaded(player);
            return s_lockedSlotCodes.Contains(EncodeSlot(pos.x, pos.y));
        }

        public static bool IsItemProtectedByRunicLock(Player player, ItemDrop.ItemData item)
        {
            if (player == null || item == null) return false;
            return IsSlotLocked(player, item.m_gridPos);
        }

        public static bool ToggleSlotLock(Player player, Vector2i pos)
        {
            if (player == null || pos.x < 0 || pos.x >= BagWidth || pos.y < 0 || pos.y >= GetBagRowCount(player))
            {
                return false;
            }

            EnsureLockedSlotsLoaded(player);
            int code = EncodeSlot(pos.x, pos.y);
            bool nowLocked;
            if (s_lockedSlotCodes.Contains(code))
            {
                s_lockedSlotCodes.Remove(code);
                nowLocked = false;
            }
            else
            {
                s_lockedSlotCodes.Add(code);
                nowLocked = true;
            }

            SaveLockedSlots(player);
            return nowLocked;
        }

        public static void SortPlayerBackpack(Player player)
        {
            if (player == null) return;
            Inventory inv = player.GetInventory();
            if (inv == null) return;

            int bagRows = GetBagRowCount(player);
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            if (all == null || all.Count == 0) return;

            List<ItemDrop.ItemData> movable = new List<ItemDrop.ItemData>();
            List<Vector2i> availableCells = new List<Vector2i>();

            for (int y = 1; y < bagRows; y++)
            {
                for (int x = 0; x < BagWidth; x++)
                {
                    Vector2i cell = new Vector2i(x, y);
                    if (IsSlotLocked(player, cell)) continue;

                    ItemDrop.ItemData it = inv.GetItemAt(x, y);
                    if (it != null && it.m_equipped)
                    {
                        continue;
                    }

                    availableCells.Add(cell);
                    if (it != null)
                    {
                        movable.Add(it);
                    }
                }
            }

            if (movable.Count == 0) return;

            for (int i = 0; i < movable.Count; i++)
            {
                ItemDrop.ItemData a = movable[i];
                if (a == null || a.m_stack <= 0 || a.m_shared == null) continue;
                int maxStack = a.m_shared.m_maxStackSize;
                if (maxStack <= 1 || a.m_stack >= maxStack) continue;

                for (int j = i + 1; j < movable.Count && a.m_stack < maxStack; j++)
                {
                    ItemDrop.ItemData b = movable[j];
                    if (b == null || b.m_stack <= 0 || b.m_shared == null) continue;
                    if (!string.Equals(a.m_shared.m_name, b.m_shared.m_name, StringComparison.Ordinal)) continue;
                    if (a.m_quality != b.m_quality || a.m_worldLevel != b.m_worldLevel) continue;
                    if ((a.m_customData != null && a.m_customData.Count > 0) ||
                        (b.m_customData != null && b.m_customData.Count > 0))
                    {
                        continue;
                    }

                    int transfer = Mathf.Min(maxStack - a.m_stack, b.m_stack);
                    if (transfer > 0)
                    {
                        a.m_stack += transfer;
                        b.m_stack -= transfer;
                        if (b.m_stack <= 0)
                        {
                            inv.RemoveItem(b);
                            movable[j] = null;
                        }
                    }
                }
            }

            List<ItemDrop.ItemData> compacted = new List<ItemDrop.ItemData>();
            for (int i = 0; i < movable.Count; i++)
            {
                if (movable[i] != null && movable[i].m_stack > 0)
                {
                    compacted.Add(movable[i]);
                }
            }

            compacted.Sort(delegate (ItemDrop.ItemData a, ItemDrop.ItemData b)
            {
                int catA = GetSortCategoryOrder(a.m_shared.m_itemType);
                int catB = GetSortCategoryOrder(b.m_shared.m_itemType);
                if (catA != catB) return catA.CompareTo(catB);

                string nameA = Localization.instance != null ? Localization.instance.Localize(a.m_shared.m_name) : a.m_shared.m_name;
                string nameB = Localization.instance != null ? Localization.instance.Localize(b.m_shared.m_name) : b.m_shared.m_name;
                int cmpName = string.Compare(nameA, nameB, StringComparison.CurrentCultureIgnoreCase);
                if (cmpName != 0) return cmpName;

                if (a.m_quality != b.m_quality) return b.m_quality.CompareTo(a.m_quality);
                return b.m_stack.CompareTo(a.m_stack);
            });

            for (int i = 0; i < compacted.Count && i < availableCells.Count; i++)
            {
                compacted[i].m_gridPos = availableCells[i];
            }

            NotifyInventoryChanged(inv);
            player.Message(MessageHud.MessageType.TopLeft, InventoryLocalization.Loc("$potf_inv_msg_sorted", "Backpack sorted"), 0, null);
        }

        private static int GetSortCategoryOrder(ItemDrop.ItemData.ItemType t)
        {
            switch (t)
            {
                case ItemDrop.ItemData.ItemType.OneHandedWeapon:
                case ItemDrop.ItemData.ItemType.TwoHandedWeapon:
                case ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft:
                case ItemDrop.ItemData.ItemType.Bow:
                case ItemDrop.ItemData.ItemType.Shield:
                case ItemDrop.ItemData.ItemType.Torch:
                case ItemDrop.ItemData.ItemType.Tool:
                    return 0;
                case ItemDrop.ItemData.ItemType.Helmet:
                case ItemDrop.ItemData.ItemType.Chest:
                case ItemDrop.ItemData.ItemType.Legs:
                case ItemDrop.ItemData.ItemType.Shoulder:
                case ItemDrop.ItemData.ItemType.Utility:
                    return 1;
                case ItemDrop.ItemData.ItemType.Consumable:
                    return 2;
                case ItemDrop.ItemData.ItemType.Ammo:
                case ItemDrop.ItemData.ItemType.AmmoNonEquipable:
                    return 3;
                case ItemDrop.ItemData.ItemType.Trophy:
                    return 4;
                case ItemDrop.ItemData.ItemType.Material:
                    return 5;
                default:
                    return 6;
            }
        }

        public static void QuickStackToNearbyChests(Player player)
        {
            if (player == null) return;
            Inventory pInv = player.GetInventory();
            if (pInv == null) return;

            List<Container> chests = WorkshopChestSystem.GetNearbyContainers(player);
            if (chests == null || chests.Count == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft,
                    InventoryLocalization.Loc("$potf_inv_msg_stacked_none", "No matching chests nearby"), 0, null);
                return;
            }

            int bagRows = GetBagRowCount(player);
            int totalMovedCount = 0;
            HashSet<Container> dirtyContainers = new HashSet<Container>();

            List<ItemDrop.ItemData> snapshot = new List<ItemDrop.ItemData>(pInv.GetAllItems());
            for (int i = 0; i < snapshot.Count; i++)
            {
                ItemDrop.ItemData it = snapshot[i];
                if (it == null || it.m_stack <= 0 || it.m_equipped || it.m_shared == null) continue;
                if (it.m_gridPos.y <= 0 || it.m_gridPos.y >= bagRows) continue;
                if (IsSlotLocked(player, it.m_gridPos)) continue;

                string sharedName = it.m_shared.m_name;
                for (int c = 0; c < chests.Count && it.m_stack > 0; c++)
                {
                    Container cont = chests[c];
                    Inventory cInv = cont != null ? cont.GetInventory() : null;
                    if (cInv == null) continue;
                    if (!cInv.HaveItem(sharedName)) continue;

                    int before = it.m_stack;

                    List<ItemDrop.ItemData> cItems = cInv.GetAllItems();
                    for (int k = 0; k < cItems.Count && it.m_stack > 0; k++)
                    {
                        ItemDrop.ItemData dst = cItems[k];
                        if (dst == null || dst.m_shared == null) continue;
                        if (!string.Equals(dst.m_shared.m_name, sharedName, StringComparison.Ordinal)) continue;
                        if (dst.m_quality != it.m_quality || dst.m_worldLevel != it.m_worldLevel) continue;
                        int cap = dst.m_shared.m_maxStackSize;
                        if (cap <= 1 || dst.m_stack >= cap) continue;

                        int add = Mathf.Min(cap - dst.m_stack, it.m_stack);
                        if (add > 0)
                        {
                            dst.m_stack += add;
                            it.m_stack -= add;
                        }
                    }

                    if (it.m_stack > 0 && cInv.CanAddItem(it, it.m_stack))
                    {
                        int rem = it.m_stack;
                        ItemDrop.ItemData movedClone = it.Clone();
                        if (cInv.AddItem(movedClone))
                        {
                            it.m_stack = 0;
                            totalMovedCount += (before - rem) + rem;
                            pInv.RemoveItem(it);
                            dirtyContainers.Add(cont);
                            NotifyInventoryChanged(cInv);
                            break;
                        }
                    }

                    int delta = before - it.m_stack;
                    if (delta > 0)
                    {
                        totalMovedCount += delta;
                        dirtyContainers.Add(cont);
                        NotifyInventoryChanged(cInv);
                        if (it.m_stack <= 0)
                        {
                            pInv.RemoveItem(it);
                        }
                    }
                }
            }

            foreach (Container dirty in dirtyContainers)
            {
                WorkshopChestSystem.CommitContainerNetworkSave(dirty);
            }

            if (totalMovedCount > 0)
            {
                NotifyInventoryChanged(pInv);
                player.Message(MessageHud.MessageType.TopLeft,
                    string.Format(InventoryLocalization.Loc("$potf_inv_msg_stacked", "Stored: {0}"), totalMovedCount), 0, null);
            }
            else
            {
                player.Message(MessageHud.MessageType.TopLeft,
                    InventoryLocalization.Loc("$potf_inv_msg_stacked_none", "No matching chests nearby"), 0, null);
            }
        }

        internal static bool InTombstoneTransfer
        {
            get { return s_inTombstoneTransfer; }
            set { s_inTombstoneTransfer = value; }
        }

        internal static Vector2i TryGetGridButtonPos(InventoryGrid grid, GameObject go)
        {
            if (grid == null || go == null || s_gridGetButtonPos == null) return new Vector2i(-1, -1);
            return (Vector2i)s_gridGetButtonPos.Invoke(grid, new object[] { go });
        }

        internal static void TriggerEquipmentRefresh(Player p)
        {
            if (p == null) return;
            if (s_setupEquipmentMethod != null)
            {
                s_setupEquipmentMethod.Invoke(p, null);
            }
            else if (s_updateEquipStatusMethod != null)
            {
                s_updateEquipStatusMethod.Invoke(p, null);
            }
        }
    }

    // ========================================================================
    // HARMONY PATCHES: 8x4 Bag, Simultaneous Belt+Wisplight+Wishbone, Auto-Equip & Unlocks
    // ========================================================================
    [HarmonyPatch(typeof(Player), "Awake", new Type[0])]
    public static class Patch_Player_Awake_ExtendedInv
    {
        public static void Postfix(Player __instance)
        {
            PlayerInventorySystem.RegisterPlayerInventory(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "SetInventorySize", new Type[] { typeof(int) })]
    public static class Patch_Player_SetInventorySize_PreserveSpecialRows
    {
        public static bool Prefix(Player __instance, int rows)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null) return true;

            int clamped = Mathf.Clamp(rows, PlayerInventorySystem.BaseVanillaRows, PlayerInventorySystem.MaxVanillaBagRows);
            Inventory inv = __instance.GetInventory();
            int oldBagRows = PlayerInventorySystem.GetCachedOrSavedBagRows(__instance);
            __instance.AddUniqueKeyValue("invrows", clamped.ToString(CultureInfo.InvariantCulture));
            PlayerInventorySystem.RegisterPlayerInventory(__instance);
            if (inv != null && oldBagRows != clamped)
            {
                PlayerInventorySystem.ShiftSpecialItemsOnBagResize(inv, oldBagRows, clamped);
            }
            PlayerInventorySystem.SetCachedBagRows(inv, clamped);
            PlayerInventorySystem.NormalizeAndRescueItemsAfterResize(__instance, inv);
            if (__instance == Player.m_localPlayer && InventoryGui.instance != null)
            {
                InventorySidePanelAndHudUI.SyncPlayerPanelBagSize(InventoryGui.instance, true);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Player), "Load", new Type[] { typeof(ZPackage) })]
    public static class Patch_Player_Load_FinalizeBagAndSpecialRows
    {
        public static void Postfix(Player __instance)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null) return;
            Inventory inv = __instance.GetInventory();
            int bagRows = PlayerInventorySystem.GetBagRowCount(__instance);
            PlayerInventorySystem.SetCachedBagRows(inv, bagRows);
            PlayerInventorySystem.NormalizeAndRescueItemsAfterResize(__instance, inv);
            if (__instance == Player.m_localPlayer && InventoryGui.instance != null)
            {
                InventorySidePanelAndHudUI.SyncPlayerPanelBagSize(InventoryGui.instance, true);
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "DropInvalidItems", new Type[0])]
    public static class Patch_Humanoid_DropInvalidItems_PreserveSpecialRows
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(Humanoid __instance)
        {
            if (!PlayerInventorySystem.IsActive) return;
            Player p = __instance as Player;
            if (p != null)
            {
                Inventory inv = p.GetInventory();
                int targetH = PlayerInventorySystem.GetTotalInventoryHeight(p);
                if (inv != null && inv.GetHeight() < targetH)
                {
                    inv.SetHeight(targetH);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Player), "OnInventoryChanged", new Type[0])]
    public static class Patch_Player_OnInventoryChanged_WardrobeUnlock
    {
        public static void Postfix(Player __instance)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null || __instance != Player.m_localPlayer) return;
            bool isLoading = false;
            FieldInfo loadField = AccessTools.Field(typeof(Player), "m_isLoading");
            if (loadField != null)
            {
                isLoading = (bool)loadField.GetValue(__instance);
            }
            PlayerInventorySystem.ScanInventoryForWardrobeUnlocks(__instance, !isLoading);
        }
    }

    [HarmonyPatch(typeof(Inventory), "Load", new Type[] { typeof(ZPackage) })]
    public static class Patch_Inventory_Load1_ExtendedInv
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(Inventory __instance)
        {
            if (!PlayerInventorySystem.IsActive || !PlayerInventorySystem.IsPlayerInventory(__instance)) return;
            __instance.SetHeight(PlayerInventorySystem.MaxPossibleInventoryRows);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Inventory __instance)
        {
            if (!PlayerInventorySystem.IsActive || !PlayerInventorySystem.IsPlayerInventory(__instance)) return;
            Player owner = PlayerInventorySystem.GetOwnerForInventory(__instance);
            if (owner != null && PlayerInventorySystem.IsPlayerCurrentlyLoading(owner)) return;
            PlayerInventorySystem.NormalizeAndRescueItemsAfterResize(owner, __instance);
        }
    }

    [HarmonyPatch(typeof(Inventory), "Load", new Type[] { typeof(ZPackage), typeof(bool) })]
    public static class Patch_Inventory_Load2_ExtendedInv
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(Inventory __instance)
        {
            if (!PlayerInventorySystem.IsActive || !PlayerInventorySystem.IsPlayerInventory(__instance)) return;
            __instance.SetHeight(PlayerInventorySystem.MaxPossibleInventoryRows);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Inventory __instance)
        {
            if (!PlayerInventorySystem.IsActive || !PlayerInventorySystem.IsPlayerInventory(__instance)) return;
            Player owner = PlayerInventorySystem.GetOwnerForInventory(__instance);
            if (owner != null && PlayerInventorySystem.IsPlayerCurrentlyLoading(owner)) return;
            PlayerInventorySystem.NormalizeAndRescueItemsAfterResize(owner, __instance);
        }
    }

    [HarmonyPatch(typeof(Inventory), "FindEmptySlot", new Type[] { typeof(bool) })]
    public static class Patch_Inventory_FindEmptySlot_ExcludeSpecialRows
    {
        public static bool Prefix(Inventory __instance, bool topFirst, ref Vector2i __result)
        {
            if (!PlayerInventorySystem.IsActive || PlayerInventorySystem.InTombstoneTransfer) return true;
            if (!PlayerInventorySystem.IsPlayerInventory(__instance)) return true;

            int bagRows = PlayerInventorySystem.GetBagRowCountForInventory(__instance);
            int width = __instance.GetWidth();

            if (topFirst)
            {
                for (int y = 0; y < bagRows; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (__instance.GetItemAt(x, y) == null)
                        {
                            __result = new Vector2i(x, y);
                            return false;
                        }
                    }
                }
            }
            else
            {
                for (int y = bagRows - 1; y >= 0; y--)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (__instance.GetItemAt(x, y) == null)
                        {
                            __result = new Vector2i(x, y);
                            return false;
                        }
                    }
                }
            }

            __result = new Vector2i(-1, -1);
            return false;
        }
    }

    [HarmonyPatch(typeof(Inventory), "GetEmptySlots", new Type[0])]
    public static class Patch_Inventory_GetEmptySlots_ExcludeSpecialRows
    {
        public static bool Prefix(Inventory __instance, ref int __result)
        {
            if (!PlayerInventorySystem.IsActive || PlayerInventorySystem.InTombstoneTransfer) return true;
            if (!PlayerInventorySystem.IsPlayerInventory(__instance)) return true;

            int bagRows = PlayerInventorySystem.GetBagRowCountForInventory(__instance);
            int width = __instance.GetWidth();
            int occupiedBag = 0;
            List<ItemDrop.ItemData> all = __instance.GetAllItems();
            for (int i = 0; i < all.Count; i++)
            {
                ItemDrop.ItemData it = all[i];
                if (it != null && it.m_gridPos.y >= 0 && it.m_gridPos.y < bagRows && it.m_gridPos.x >= 0 && it.m_gridPos.x < width)
                {
                    occupiedBag++;
                }
            }

            __result = Mathf.Max(0, width * bagRows - occupiedBag);
            return false;
        }
    }

    [HarmonyPatch(typeof(Inventory), "HaveEmptySlot", new Type[0])]
    public static class Patch_Inventory_HaveEmptySlot_ExcludeSpecialRows
    {
        public static bool Prefix(Inventory __instance, ref bool __result)
        {
            if (!PlayerInventorySystem.IsActive || PlayerInventorySystem.InTombstoneTransfer) return true;
            if (!PlayerInventorySystem.IsPlayerInventory(__instance)) return true;

            __result = __instance.GetEmptySlots() > 0;
            return false;
        }
    }

    [HarmonyPatch(typeof(Inventory), "CanAddItem", new Type[] { typeof(ItemDrop.ItemData), typeof(int) })]
    public static class Patch_Inventory_CanAddItem_ExcludeSpecialRows
    {
        public static bool Prefix(Inventory __instance, ItemDrop.ItemData item, int stack, ref bool __result)
        {
            if (!PlayerInventorySystem.IsActive || PlayerInventorySystem.InTombstoneTransfer || item == null || item.m_shared == null)
            {
                return true;
            }
            if (!PlayerInventorySystem.IsPlayerInventory(__instance)) return true;

            if (stack <= 0) stack = item.m_stack;
            int freeStackSpace = PlayerInventorySystem.InvokeFindFreeStackSpace(__instance, item.m_shared.m_name, (float)item.m_worldLevel);
            int emptyBagSlots = __instance.GetEmptySlots();
            __result = (freeStackSpace + emptyBagSlots * item.m_shared.m_maxStackSize) >= stack;
            return false;
        }
    }

    // ========================================================================
    // SIMULTANEOUS BELT + WISPLIGHT + WISHBONE STACKING PATCHES
    // ========================================================================
    [HarmonyPatch(typeof(Humanoid), "IsItemEquiped", new Type[] { typeof(ItemDrop.ItemData) })]
    public static class Patch_Humanoid_IsItemEquiped_MultiUtility
    {
        public static void Postfix(Humanoid __instance, ItemDrop.ItemData item, ref bool __result)
        {
            if (__result || !PlayerInventorySystem.IsActive || PlayerInventorySystem.InEquipInventoryItems || item == null || !item.m_equipped) return;
            Player p = __instance as Player;
            if (p == null) return;

            int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(item);
            if (PlayerInventorySystem.IsUtilityArtifactSlot(gearSlot) && !PlayerInventorySystem.IsNativeTrinketItem(item))
            {
                if (PlayerInventorySystem.GetTrackedMultiUtilityItem(p, gearSlot) == item)
                {
                    __result = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "EquipItem", new Type[] { typeof(ItemDrop.ItemData), typeof(bool) })]
    public static class Patch_Humanoid_EquipItem_MultiUtilityAndRoute
    {
        private static readonly FieldInfo s_utilityField = AccessTools.Field(typeof(Humanoid), "m_utilityItem");

        public static void Prefix(Humanoid __instance, ItemDrop.ItemData item, bool triggerEquipEffects)
        {
            if (!PlayerInventorySystem.IsActive || item == null) return;
            Player p = __instance as Player;
            if (p == null) return;

            PlayerInventorySystem.InEquipCall = true;
            if (s_utilityField == null) return;

            int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(item);
            if (!PlayerInventorySystem.IsUtilityArtifactSlot(gearSlot) || PlayerInventorySystem.IsNativeTrinketItem(item)) return;

            // Only unequip an existing item in THIS SAME sub-slot (e.g. Belt replaces Belt, NOT Wisplight or Wishbone!)
            ItemDrop.ItemData prevInSameSubSlot = PlayerInventorySystem.GetTrackedMultiUtilityItem(p, gearSlot);
            if (prevInSameSubSlot != null && prevInSameSubSlot != item)
            {
                p.UnequipItem(prevInSameSubSlot, triggerEquipEffects);
            }

            // Temporarily clear m_utilityItem so vanilla EquipItem does NOT unequip our OTHER active utility artifacts!
            s_utilityField.SetValue(p, null);
        }

        public static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool __result)
        {
            if (!PlayerInventorySystem.IsActive) return;
            Player p = __instance as Player;
            if (p == null) return;

            PlayerInventorySystem.InEquipCall = false;

            int gearSlot = item != null ? PlayerInventorySystem.GetEquipmentColumnForItem(item) : -1;
            bool isMultiUtil = item != null && PlayerInventorySystem.IsUtilityArtifactSlot(gearSlot) && !PlayerInventorySystem.IsNativeTrinketItem(item);
            if (__result && isMultiUtil)
            {
                ItemDrop.ItemData[] arr = PlayerInventorySystem.GetPlayerUtilityArray(p);
                arr[gearSlot - PlayerInventorySystem.SlotBelt] = item;
                item.m_equipped = true;
            }

            if (isMultiUtil)
            {
                PlayerInventorySystem.RefreshPrimaryHumanoidUtilityField(p);
                PlayerInventorySystem.SyncStackedUtilityStatusEffects(p);
            }

            if (__result && item != null)
            {
                PlayerInventorySystem.AutoRouteEquippedGear(p, item);
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "UnequipItem", new Type[] { typeof(ItemDrop.ItemData), typeof(bool) })]
    public static class Patch_Humanoid_UnequipItem_MultiUtility
    {
        private static readonly FieldInfo s_utilityField = AccessTools.Field(typeof(Humanoid), "m_utilityItem");

        public static void Prefix(Humanoid __instance, ItemDrop.ItemData item)
        {
            if (!PlayerInventorySystem.IsActive || item == null) return;
            Player p = __instance as Player;
            if (p == null) return;

            int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(item);
            if (!PlayerInventorySystem.IsUtilityArtifactSlot(gearSlot) || PlayerInventorySystem.IsNativeTrinketItem(item)) return;

            ItemDrop.ItemData[] arr = PlayerInventorySystem.GetPlayerUtilityArray(p);
            int idx = gearSlot - PlayerInventorySystem.SlotBelt;
            if (arr[idx] == item)
            {
                arr[idx] = null;
                if (s_utilityField != null)
                {
                    s_utilityField.SetValue(p, item);
                }
            }
        }

        public static void Postfix(Humanoid __instance, ItemDrop.ItemData item)
        {
            if (!PlayerInventorySystem.IsActive || item == null) return;
            Player p = __instance as Player;
            if (p == null) return;

            int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(item);
            if (PlayerInventorySystem.IsUtilityArtifactSlot(gearSlot) && !PlayerInventorySystem.IsNativeTrinketItem(item))
            {
                ItemDrop.ItemData[] arr = PlayerInventorySystem.GetPlayerUtilityArray(p);
                int idx = gearSlot - PlayerInventorySystem.SlotBelt;
                if (arr[idx] == item)
                {
                    arr[idx] = null;
                }
                item.m_equipped = false;

                PlayerInventorySystem.RefreshPrimaryHumanoidUtilityField(p);
                PlayerInventorySystem.SyncStackedUtilityStatusEffects(p);
                PlayerInventorySystem.TriggerEquipmentRefresh(p);
            }

            // When manually unequipping (right-click) an item sitting in a dedicated equipment slot 0..6, return it to a free 8x4 backpack cell
            int bagRows = PlayerInventorySystem.GetBagRowCount(p);
            if (!PlayerInventorySystem.InEquipCall &&
                !PlayerInventorySystem.SuppressAutoRoute &&
                gearSlot >= 0 &&
                gearSlot < PlayerInventorySystem.ArmorAndArtifactSlotCount &&
                !item.m_equipped &&
                PlayerInventorySystem.IsEquipmentOrArtifactSlotPos(item.m_gridPos, bagRows))
            {
                Inventory inv = p.GetInventory();
                if (inv != null && inv.ContainsItem(item))
                {
                    Vector2i freeCell = PlayerInventorySystem.FindFreeBagSlotRaw(inv, bagRows, item);
                    if (freeCell.x >= 0)
                    {
                        item.m_gridPos = freeCell;
                        PlayerInventorySystem.NotifyInventoryChanged(inv);
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Player), "EquipInventoryItems", new Type[0])]
    public static class Patch_Player_EquipInventoryItems_MultiUtility
    {
        public static void Prefix(Player __instance)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null) return;
            PlayerInventorySystem.InEquipInventoryItems = true;
            ItemDrop.ItemData[] arr = PlayerInventorySystem.GetPlayerUtilityArray(__instance);
            arr[0] = null;
            arr[1] = null;
            arr[2] = null;
            if (PlayerInventorySystem.s_utilityItemField != null)
            {
                PlayerInventorySystem.s_utilityItemField.SetValue(__instance, null);
            }
        }

        public static void Postfix(Player __instance)
        {
            PlayerInventorySystem.InEquipInventoryItems = false;
            if (!PlayerInventorySystem.IsActive || __instance == null) return;

            // Self-heal any valid gear item left unequipped inside dedicated equipment slots 0..6 (e.g. saves affected by prior relog bug)
            Inventory inv = __instance.GetInventory();
            if (inv != null)
            {
                int bagRows = PlayerInventorySystem.GetBagRowCount(__instance);
                for (int eqIdx = 0; eqIdx < PlayerInventorySystem.ArmorAndArtifactSlotCount; eqIdx++)
                {
                    Vector2i pos = PlayerInventorySystem.GetSpecialSlotGridPos(eqIdx, bagRows);
                    ItemDrop.ItemData gear = inv.GetItemAt(pos.x, pos.y);
                    if (gear != null &&
                        !gear.m_equipped &&
                        PlayerInventorySystem.GetEquipmentColumnForItem(gear) == eqIdx &&
                        PlayerInventorySystem.GetEquippedItemInGearSlot(__instance, eqIdx) == null)
                    {
                        __instance.EquipItem(gear, false);
                    }
                }
            }

            PlayerInventorySystem.RefreshPrimaryHumanoidUtilityField(__instance);
            PlayerInventorySystem.SyncStackedUtilityStatusEffects(__instance);
        }
    }

    [HarmonyPatch(typeof(Humanoid), "UnequipAllItems", new Type[0])]
    public static class Patch_Humanoid_UnequipAllItems_MultiUtility
    {
        public static void Prefix(Humanoid __instance, out bool __state)
        {
            __state = PlayerInventorySystem.SuppressAutoRoute;
            if (PlayerInventorySystem.IsActive && (__instance is Player))
            {
                PlayerInventorySystem.SuppressAutoRoute = true;
            }
        }

        public static void Postfix(Humanoid __instance, bool __state)
        {
            try
            {
                if (PlayerInventorySystem.IsActive)
                {
                    Player p = __instance as Player;
                    if (p != null)
                    {
                        ItemDrop.ItemData[] arr = PlayerInventorySystem.GetPlayerUtilityArray(p);
                        for (int i = 0; i < arr.Length; i++)
                        {
                            ItemDrop.ItemData rem = arr[i];
                            arr[i] = null;
                            if (rem != null)
                            {
                                p.UnequipItem(rem, false);
                            }
                        }
                        PlayerInventorySystem.SyncStackedUtilityStatusEffects(p);
                    }
                }
            }
            finally
            {
                PlayerInventorySystem.SuppressAutoRoute = __state;
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "UpdateEquipmentStatusEffects", new Type[0])]
    public static class Patch_Humanoid_UpdateEquipmentStatusEffects_MultiUtility
    {
        public static void Postfix(Humanoid __instance)
        {
            if (!PlayerInventorySystem.IsActive) return;
            Player p = __instance as Player;
            if (p != null)
            {
                PlayerInventorySystem.RefreshPrimaryHumanoidUtilityField(p);
                PlayerInventorySystem.SyncStackedUtilityStatusEffects(p);
            }
        }
    }

    // ========================================================================
    // AUTO-EQUIP ARMOR, BELT, WISPLIGHT & WISHBONE ON PICKUP (IF SLOT EMPTY)
    // ========================================================================
    [HarmonyPatch(typeof(Humanoid), "Pickup", new Type[] { typeof(GameObject), typeof(bool), typeof(bool) })]
    public static class Patch_Humanoid_Pickup_AutoEquipEmptyGear
    {
        public static void Prefix(Humanoid __instance, GameObject go, out string __state)
        {
            __state = null;
            if (!PlayerInventorySystem.IsActive || go == null) return;
            Player p = __instance as Player;
            if (p == null || p != Player.m_localPlayer) return;

            ItemDrop drop = go.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(drop.m_itemData);
                if (gearSlot >= 0 && gearSlot < PlayerInventorySystem.ArmorAndArtifactSlotCount)
                {
                    __state = drop.m_itemData.m_shared.m_name;
                }
            }
        }

        public static void Postfix(Humanoid __instance, bool autoequip, bool __result, string __state)
        {
            if (!__result || !autoequip || string.IsNullOrEmpty(__state) || !PlayerInventorySystem.IsActive) return;
            if (PlayerInventorySystem.InTombstoneTransfer) return;

            Player p = __instance as Player;
            if (p == null || p != Player.m_localPlayer) return;

            Inventory inv = p.GetInventory();
            if (inv == null) return;

            List<ItemDrop.ItemData> all = inv.GetAllItems();
            for (int i = all.Count - 1; i >= 0; i--)
            {
                ItemDrop.ItemData it = all[i];
                if (it == null || it.m_equipped || it.m_shared == null) continue;
                if (!string.Equals(it.m_shared.m_name, __state, StringComparison.Ordinal)) continue;

                int gearSlot = PlayerInventorySystem.GetEquipmentColumnForItem(it);
                if (gearSlot >= 0 && gearSlot < PlayerInventorySystem.ArmorAndArtifactSlotCount)
                {
                    // Auto-equip ONLY if that dedicated slot is currently empty!
                    if (PlayerInventorySystem.GetEquippedItemInGearSlot(p, gearSlot) == null)
                    {
                        p.EquipItem(it, true);
                    }
                    break;
                }
            }
        }
    }

    // ========================================================================
    // GRID VALIDATION, RUNIC LOCK & TOMBSTONE RESTORE
    // ========================================================================
    [HarmonyPatch(typeof(InventoryGrid), "DropItem", new Type[] { typeof(Inventory), typeof(ItemDrop.ItemData), typeof(int), typeof(Vector2i) })]
    public static class Patch_InventoryGrid_DropItem_GearAndJewelryValidation
    {
        public static bool Prefix(InventoryGrid __instance, Inventory fromInventory, ItemDrop.ItemData item, int amount, Vector2i pos, ref bool __result)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null || item == null) return true;
            if (InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid) return true;

            if (PlayerInventorySystem.IsUnusedPaddingPos(pos))
            {
                __result = false;
                return false;
            }

            int spIdx = PlayerInventorySystem.GetSpecialSlotIndexFromPos(pos);
            if (spIdx >= 0 && spIdx < PlayerInventorySystem.ArmorAndArtifactSlotCount)
            {
                if (PlayerInventorySystem.GetEquipmentColumnForItem(item) != spIdx)
                {
                    if (spIdx == PlayerInventorySystem.SlotAmulet && Player.m_localPlayer != null)
                    {
                        Player.m_localPlayer.Message(
                            MessageHud.MessageType.TopLeft,
                            InventoryLocalization.Loc("$potf_inv_msg_amulet_only", "Ячейка предназначена для оберега"),
                            0,
                            null);
                    }
                    __result = false;
                    return false;
                }
            }
            else if (spIdx >= PlayerInventorySystem.JewelryStartSlot && spIdx < PlayerInventorySystem.TotalSpecialSlotCount)
            {
                if (!PlayerInventorySystem.CanPlaceInJewelrySlot(item, spIdx))
                {
                    if (Player.m_localPlayer != null)
                    {
                        Player.m_localPlayer.Message(
                            MessageHud.MessageType.TopLeft,
                            InventoryLocalization.Loc("$potf_inv_msg_jewelry_only", "Slot reserved for Jewelry"),
                            0,
                            null);
                    }
                    __result = false;
                    return false;
                }
            }

            return true;
        }

        public static void Postfix(InventoryGrid __instance, ItemDrop.ItemData item, Vector2i pos, bool __result)
        {
            if (!__result || !PlayerInventorySystem.IsActive || __instance == null || Player.m_localPlayer == null) return;
            if (InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid) return;

            Inventory pInv = Player.m_localPlayer.GetInventory();
            if (pInv == null) return;

            if (PlayerInventorySystem.IsEquipmentOrArtifactSlotPos(pos))
            {
                ItemDrop.ItemData placed = pInv.GetItemAt(pos.x, pos.y);
                if (placed != null && !placed.m_equipped)
                {
                    Player.m_localPlayer.EquipItem(placed, true);
                }
            }
            else if (pos.y >= 0 && pos.y < PlayerInventorySystem.GetBagRowCount(Player.m_localPlayer))
            {
                ItemDrop.ItemData moved = pInv.GetItemAt(pos.x, pos.y);
                if (moved != null && moved.m_equipped && PlayerInventorySystem.GetEquipmentColumnForItem(moved) >= 0)
                {
                    Player.m_localPlayer.UnequipItem(moved, true);
                }
            }
        }
    }

    [HarmonyPatch(typeof(InventoryGrid), "OnLeftClick", new Type[] { typeof(UIInputHandler) })]
    public static class Patch_InventoryGrid_OnLeftClick_AltRunicLock
    {
        private static readonly FieldInfo s_dragGoField = AccessTools.Field(typeof(InventoryGui), "m_dragGo");

        public static bool Prefix(InventoryGrid __instance, UIInputHandler clickHandler)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null || clickHandler == null || Player.m_localPlayer == null)
            {
                return true;
            }
            if (InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid)
            {
                return true;
            }
            if (!Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))
            {
                return true;
            }
            if (s_dragGoField != null && s_dragGoField.GetValue(InventoryGui.instance) != null)
            {
                return true;
            }

            Vector2i pos = PlayerInventorySystem.TryGetGridButtonPos(__instance, clickHandler.gameObject);
            if (pos.x >= 0 && pos.y >= 0 && pos.y < PlayerInventorySystem.GetBagRowCount(Player.m_localPlayer))
            {
                PlayerInventorySystem.ToggleSlotLock(Player.m_localPlayer, pos);
                Player.m_localPlayer.PlayButtonSound();
                InventorySidePanelAndHudUI.RefreshGridOverlays(__instance);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TombStone), "Interact", new Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    public static class Patch_TombStone_Interact_ExtendedInv
    {
        public static void Prefix()
        {
            if (PlayerInventorySystem.IsActive)
            {
                PlayerInventorySystem.InTombstoneTransfer = true;
            }
        }

        public static void Postfix(Humanoid character)
        {
            PlayerInventorySystem.InTombstoneTransfer = false;
            if (!PlayerInventorySystem.IsActive) return;

            Player p = character as Player;
            if (p == null || p.GetInventory() == null) return;

            Inventory inv = p.GetInventory();
            int bagRows = PlayerInventorySystem.GetBagRowCount(p);
            for (int eqIdx = 0; eqIdx < PlayerInventorySystem.ArmorAndArtifactSlotCount; eqIdx++)
            {
                Vector2i pos = PlayerInventorySystem.GetSpecialSlotGridPos(eqIdx, bagRows);
                ItemDrop.ItemData gear = inv.GetItemAt(pos.x, pos.y);
                if (gear != null && !gear.m_equipped && PlayerInventorySystem.GetEquipmentColumnForItem(gear) == eqIdx)
                {
                    p.EquipItem(gear, false);
                }
            }
        }
    }

    // ========================================================================
    // VALHEIM 1.0 DOUBLE-ZNetView SANITIZER (fixes vfx_Place_bed RemoveObjects NRE)
    // ========================================================================
    [HarmonyPatch(typeof(ZNetScene), "Awake", new Type[0])]
    public static class Patch_ZNetScene_Awake_SanitizeDuplicateEffectZNetViews
    {
        public static void Postfix(ZNetScene __instance)
        {
            if (__instance == null || __instance.m_prefabs == null) return;

            for (int i = 0; i < __instance.m_prefabs.Count; i++)
            {
                GameObject prefab = __instance.m_prefabs[i];
                if (prefab == null) continue;

                bool isEffect = prefab.name.StartsWith("vfx_", StringComparison.OrdinalIgnoreCase) ||
                                prefab.name.StartsWith("sfx_", StringComparison.OrdinalIgnoreCase);
                ZNetView[] views = isEffect
                    ? prefab.GetComponentsInChildren<ZNetView>(true)
                    : prefab.GetComponents<ZNetView>();
                if (views != null && views.Length > 1)
                {
                    for (int k = 1; k < views.Length; k++)
                    {
                        if (views[k] != null)
                        {
                            UnityEngine.Object.DestroyImmediate(views[k]);
                        }
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(ZNetScene), "Destroy", new Type[] { typeof(GameObject) })]
    public static class Patch_ZNetScene_Destroy_CleanAllChildZNetViews
    {
        private static readonly FieldInfo s_instancesField = AccessTools.Field(typeof(ZNetScene), "m_instances");

        public static void Prefix(ZNetScene __instance, GameObject go)
        {
            if (__instance == null || go == null || s_instancesField == null) return;

            ZNetView[] views = go.GetComponentsInChildren<ZNetView>(true);
            if (views == null || views.Length <= 1) return;

            ZNetView primary = go.GetComponent<ZNetView>();
            Dictionary<ZDO, ZNetView> dict = s_instancesField.GetValue(__instance) as Dictionary<ZDO, ZNetView>;
            for (int i = 0; i < views.Length; i++)
            {
                ZNetView v = views[i];
                if (v == null || v == primary) continue;

                ZDO zdo = v.GetZDO();
                if (zdo != null)
                {
                    v.ResetZDO();
                    if (dict != null)
                    {
                        dict.Remove(zdo);
                    }
                    if (ZDOMan.instance != null && zdo.IsOwner())
                    {
                        ZDOMan.instance.DestroyZDO(zdo);
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(ZNetScene), "RemoveObjects", new Type[] { typeof(List<ZDO>), typeof(List<ZDO>) })]
    public static class Patch_ZNetScene_RemoveObjects_PurgeDeadViews
    {
        private static readonly FieldInfo s_instancesField = AccessTools.Field(typeof(ZNetScene), "m_instances");
        private static readonly List<ZDO> s_deadZdoBuffer = new List<ZDO>();

        public static void Prefix(ZNetScene __instance)
        {
            if (__instance == null || s_instancesField == null) return;
            Dictionary<ZDO, ZNetView> dict = s_instancesField.GetValue(__instance) as Dictionary<ZDO, ZNetView>;
            if (dict == null || dict.Count == 0) return;

            s_deadZdoBuffer.Clear();
            foreach (KeyValuePair<ZDO, ZNetView> kvp in dict)
            {
                ZNetView nv = kvp.Value;
                if ((object)nv == null || nv == null || nv.GetZDO() == null)
                {
                    s_deadZdoBuffer.Add(kvp.Key);
                }
            }

            if (s_deadZdoBuffer.Count > 0)
            {
                for (int i = 0; i < s_deadZdoBuffer.Count; i++)
                {
                    ZDO zdo = s_deadZdoBuffer[i];
                    dict.Remove(zdo);
                    if (zdo != null && !zdo.Persistent && zdo.IsOwner() && ZDOMan.instance != null)
                    {
                        ZDOMan.instance.DestroyZDO(zdo);
                    }
                }
                s_deadZdoBuffer.Clear();
            }
        }
    }
}
