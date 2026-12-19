using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace FinalMod.InventorySystem
{
    /// <summary>
    /// Native Workshop Chest Crafting & Station Loader:
    /// - Automatically uses all accessible player-built chests (and optionally carts/ships) within radius.
    /// - Zero per-chest on/off toggle: every accessible base container always works seamlessly.
    /// - Powers all Crafting/Upgrading stations, Boss Soul Enchanting Table, Hammer/Hoe/Cultivator building,
    ///   Cooking Stations, Ovens, Fermenters, Smelters, Kilns, Windmills, Spinning Wheels, Eitr Refineries,
    ///   Fireplaces/Hearths/Torches, Ballistas, and Shield Generators (including Shift+E fill-to-max!).
    /// </summary>
    public static class WorkshopChestSystem
    {
        private static readonly List<Container> s_trackedContainers = new List<Container>();
        private static readonly List<Container> s_cachedNearby = new List<Container>();
        private static float s_cachedNearbyAtTime = -10f;
        private static Vector3 s_cachedNearbyPos = new Vector3(-99999f, -99999f, -99999f);

        private static readonly MethodInfo s_containerCheckAccess =
            AccessTools.Method(typeof(Container), "CheckAccess", new Type[] { typeof(long) });
        private static readonly MethodInfo s_containerSave =
            AccessTools.Method(typeof(Container), "Save", new Type[0]);
        private static readonly FieldInfo s_containerNview =
            AccessTools.Field(typeof(Container), "m_nview");

        private static readonly MethodInfo s_smelterGetQueueSize =
            AccessTools.Method(typeof(Smelter), "GetQueueSize", new Type[0]);
        private static readonly MethodInfo s_smelterGetFuel =
            AccessTools.Method(typeof(Smelter), "GetFuel", new Type[0]);
        private static readonly MethodInfo s_smelterIsItemAllowed =
            AccessTools.Method(typeof(Smelter), "IsItemAllowed", new Type[] { typeof(string) });
        private static readonly FieldInfo s_smelterNview =
            AccessTools.Field(typeof(Smelter), "m_nview");

        private static readonly FieldInfo s_fireplaceNview =
            AccessTools.Field(typeof(Fireplace), "m_nview");

        private static readonly MethodInfo s_cookingGetFreeSlot =
            AccessTools.Method(typeof(CookingStation), "GetFreeSlot", new Type[0]);
        private static readonly MethodInfo s_cookingIsFireLit =
            AccessTools.Method(typeof(CookingStation), "IsFireLit", new Type[0]);
        private static readonly MethodInfo s_cookingGetFuel =
            AccessTools.Method(typeof(CookingStation), "GetFuel", new Type[0]);
        private static readonly FieldInfo s_cookingNview =
            AccessTools.Field(typeof(CookingStation), "m_nview");

        private static readonly MethodInfo s_fermenterGetStatus =
            AccessTools.Method(typeof(Fermenter), "GetStatus", new Type[0]);
        private static readonly FieldInfo s_fermenterNview =
            AccessTools.Field(typeof(Fermenter), "m_nview");

        private static readonly MethodInfo s_turretIsItemAllowed =
            AccessTools.Method(typeof(Turret), "IsItemAllowed", new Type[] { typeof(string) });
        private static readonly FieldInfo s_turretNview =
            AccessTools.Field(typeof(Turret), "m_nview");

        private static readonly MethodInfo s_shieldGetFuel =
            AccessTools.Method(typeof(ShieldGenerator), "GetFuel", new Type[0]);
        private static readonly FieldInfo s_shieldMaxFuel =
            AccessTools.Field(typeof(ShieldGenerator), "m_maxFuel");
        private static readonly FieldInfo s_shieldFuelItems =
            AccessTools.Field(typeof(ShieldGenerator), "m_fuelItems");
        private static readonly FieldInfo s_shieldNview =
            AccessTools.Field(typeof(ShieldGenerator), "m_nview");

        private static readonly MethodInfo s_playerKnownMaterial =
            AccessTools.Method(typeof(Player), "IsKnownMaterial", new Type[] { typeof(string) });
        private static readonly MethodInfo s_humanoidInteractAnim =
            AccessTools.Method(typeof(Humanoid), "DoInteractAnimation", new Type[] { typeof(GameObject) });

        private static void PlayInteractAnim(Player player, GameObject targetGo)
        {
            if (player != null && targetGo != null && s_humanoidInteractAnim != null)
            {
                s_humanoidInteractAnim.Invoke(player, new object[] { targetGo });
            }
        }

        public static bool IsActive
        {
            get { return InventorySystemModule.IsWorkshopActive; }
        }

        public static float SearchRadius
        {
            get
            {
                return InventorySystemConfig.ContainerSearchRadius != null
                    ? Mathf.Clamp(InventorySystemConfig.ContainerSearchRadius.Value, 5f, 60f)
                    : 20f;
            }
        }

        public static void Shutdown()
        {
            s_trackedContainers.Clear();
            s_cachedNearby.Clear();
            s_cachedNearbyAtTime = -10f;
        }

        internal static void TrackContainer(Container c)
        {
            if (c == null) return;
            if (s_trackedContainers.Count > 2048)
            {
                for (int i = s_trackedContainers.Count - 1; i >= 0; i--)
                {
                    if (s_trackedContainers[i] == null) s_trackedContainers.RemoveAt(i);
                }
            }
            if (!s_trackedContainers.Contains(c))
            {
                s_trackedContainers.Add(c);
            }
            InvalidateCache();
        }

        public static void InvalidateCache()
        {
            s_cachedNearbyAtTime = -10f;
        }

        public static List<Container> GetNearbyContainers(Player player)
        {
            if (!IsActive || player == null)
            {
                s_cachedNearby.Clear();
                return s_cachedNearby;
            }

            Vector3 origin = player.transform.position;
            float now = Time.unscaledTime;
            if (now - s_cachedNearbyAtTime <= 0.15f && (origin - s_cachedNearbyPos).sqrMagnitude <= 0.6f)
            {
                return s_cachedNearby;
            }

            s_cachedNearby.Clear();
            s_cachedNearbyAtTime = now;
            s_cachedNearbyPos = origin;

            float r = SearchRadius;
            float rSq = r * r;
            long playerId = player.GetPlayerID();
            bool includeVehicles = InventorySystemConfig.IncludeCartsAndShips == null ||
                                   InventorySystemConfig.IncludeCartsAndShips.Value;

            for (int i = s_trackedContainers.Count - 1; i >= 0; i--)
            {
                Container c = s_trackedContainers[i];
                if (c == null || c.gameObject == null)
                {
                    s_trackedContainers.RemoveAt(i);
                    continue;
                }
                if (!c.gameObject.activeInHierarchy) continue;

                Vector3 cPos = c.transform.position;
                if ((cPos - origin).sqrMagnitude > rSq) continue;

                // Never pull from Tombstones
                if (c.GetComponent<TombStone>() != null) continue;

                // Only pull from player-built storage chests or nearby carts/ships (never wild dungeon/ruin loot chests)
                bool isBuiltPiece = c.GetComponent<Piece>() != null;
                bool isVehicle = includeVehicles &&
                                 (c.GetComponentInParent<Vagon>() != null || c.GetComponentInParent<Ship>() != null);
                if (!isBuiltPiece && !isVehicle) continue;

                ZNetView znv = s_containerNview != null ? s_containerNview.GetValue(c) as ZNetView : c.GetComponent<ZNetView>();
                if (znv == null || !znv.IsValid()) continue;

                // Skip containers currently being edited by ANOTHER player over the network
                if (c.IsInUse() && !(InventoryGui.instance != null && InventoryGui.IsVisible() && InventoryGui.instance.IsContainerOpen()))
                {
                    // Note: if another remote player has it locked open (`m_inUse` via ZDO), skip to prevent ZDO race
                    if (!znv.IsOwner()) continue;
                }

                // Respect Personal Chest privacy & Ward (PrivateArea) access
                if (s_containerCheckAccess != null)
                {
                    bool hasAccess = (bool)s_containerCheckAccess.Invoke(c, new object[] { playerId });
                    if (!hasAccess) continue;
                }
                if (c.m_checkGuardStone && !PrivateArea.CheckAccess(cPos, 0f, false, false))
                {
                    continue;
                }

                Inventory cInv = c.GetInventory();
                if (cInv == null) continue;

                s_cachedNearby.Add(c);
            }

            return s_cachedNearby;
        }

        public static int CountInNearbyChests(Player player, string sharedName, int quality = -1, bool matchWorldLevel = false)
        {
            if (!IsActive || player == null || string.IsNullOrEmpty(sharedName)) return 0;
            List<Container> list = GetNearbyContainers(player);
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Inventory inv = list[i].GetInventory();
                if (inv != null)
                {
                    total += inv.CountItems(sharedName, quality, matchWorldLevel);
                }
            }
            return total;
        }

        public static int CountTotalAvailable(Player player, string sharedName, int quality = -1, bool matchWorldLevel = false)
        {
            if (player == null || string.IsNullOrEmpty(sharedName)) return 0;
            Inventory pInv = player.GetInventory();
            int inBag = pInv != null ? pInv.CountItems(sharedName, quality, matchWorldLevel) : 0;
            return inBag + CountInNearbyChests(player, sharedName, quality, matchWorldLevel);
        }

        public static int CountPrefabInNearbyChests(Player player, string prefabName)
        {
            if (!IsActive || player == null || string.IsNullOrEmpty(prefabName)) return 0;
            List<Container> list = GetNearbyContainers(player);
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Inventory inv = list[i].GetInventory();
                if (inv == null) continue;
                List<ItemDrop.ItemData> items = inv.GetAllItems();
                for (int k = 0; k < items.Count; k++)
                {
                    ItemDrop.ItemData it = items[k];
                    if (it != null && it.m_dropPrefab != null &&
                        string.Equals(it.m_dropPrefab.name, prefabName, StringComparison.OrdinalIgnoreCase))
                    {
                        total += it.m_stack;
                    }
                }
            }
            return total;
        }

        public static int ConsumePrefabFromBagThenChests(Player player, string prefabName, int needed)
        {
            if (player == null || string.IsNullOrEmpty(prefabName) || needed <= 0) return 0;
            int remaining = needed;

            // 1) Take from player inventory first (skipping Runic-Locked slots unless unlocked slots run out)
            Inventory pInv = player.GetInventory();
            if (pInv != null)
            {
                List<ItemDrop.ItemData> pItems = pInv.GetAllItems();
                for (int pass = 0; pass < 2 && remaining > 0; pass++)
                {
                    for (int i = pItems.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        if (i >= pItems.Count) continue;
                        ItemDrop.ItemData it = pItems[i];
                        if (it == null || it.m_dropPrefab == null) continue;
                        if (!string.Equals(it.m_dropPrefab.name, prefabName, StringComparison.OrdinalIgnoreCase)) continue;
                        bool locked = PlayerInventorySystem.IsSlotLocked(player, it.m_gridPos);
                        if (pass == 0 && locked) continue;

                        int take = Mathf.Min(it.m_stack, remaining);
                        pInv.RemoveItem(it, take);
                        remaining -= take;
                    }
                }
            }

            if (remaining <= 0 || !IsActive) return needed - remaining;

            // 2) Pull remainder from nearby chests and commit Container.Save()
            List<Container> chests = GetNearbyContainers(player);
            for (int c = 0; c < chests.Count && remaining > 0; c++)
            {
                Container cont = chests[c];
                Inventory cInv = cont.GetInventory();
                if (cInv == null) continue;

                bool changed = false;
                List<ItemDrop.ItemData> cItems = cInv.GetAllItems();
                for (int i = cItems.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    if (i >= cItems.Count) continue;
                    ItemDrop.ItemData it = cItems[i];
                    if (it != null && it.m_dropPrefab != null &&
                        string.Equals(it.m_dropPrefab.name, prefabName, StringComparison.OrdinalIgnoreCase))
                    {
                        int take = Mathf.Min(it.m_stack, remaining);
                        cInv.RemoveItem(it, take);
                        remaining -= take;
                        changed = true;
                    }
                }

                if (changed)
                {
                    CommitContainerNetworkSave(cont);
                }
            }

            return needed - remaining;
        }

        public static int ConsumeSharedNameFromBagThenChests(Player player, string sharedName, int needed, int quality = -1, bool worldLevelBased = false)
        {
            if (player == null || string.IsNullOrEmpty(sharedName) || needed <= 0) return 0;
            int remaining = needed;

            Inventory pInv = player.GetInventory();
            if (pInv != null)
            {
                int haveInBag = pInv.CountItems(sharedName, quality, worldLevelBased);
                if (haveInBag > 0)
                {
                    int takeBag = Mathf.Min(haveInBag, remaining);
                    pInv.RemoveItem(sharedName, takeBag, quality, worldLevelBased);
                    remaining -= takeBag;
                }
            }

            if (remaining <= 0 || !IsActive) return needed - remaining;

            List<Container> chests = GetNearbyContainers(player);
            for (int c = 0; c < chests.Count && remaining > 0; c++)
            {
                Container cont = chests[c];
                Inventory cInv = cont.GetInventory();
                if (cInv == null) continue;

                int haveChest = cInv.CountItems(sharedName, quality, worldLevelBased);
                if (haveChest <= 0) continue;

                int takeChest = Mathf.Min(haveChest, remaining);
                cInv.RemoveItem(sharedName, takeChest, quality, worldLevelBased);
                remaining -= takeChest;
                CommitContainerNetworkSave(cont);
            }

            return needed - remaining;
        }

        public static void CommitContainerNetworkSave(Container cont)
        {
            if (cont == null) return;
            try
            {
                ZNetView znv = s_containerNview != null ? s_containerNview.GetValue(cont) as ZNetView : cont.GetComponent<ZNetView>();
                if (znv != null && znv.IsValid() && !znv.IsOwner())
                {
                    znv.ClaimOwnership();
                }
                if (s_containerSave != null)
                {
                    s_containerSave.Invoke(cont, null);
                }
            }
            catch (Exception ex)
            {
                InventorySystemModule.LogWarn("CommitContainerNetworkSave note: " + ex.Message);
            }
        }

        internal static bool InDoCrafting;

        internal static bool ShouldSkipUpgraderRequirement(Player player, Piece.Requirement req, bool discover)
        {
            if (player == null || req == null) return false;
            CraftingStation station = player.GetCurrentCraftingStation();
            if (!discover && station != null && station.m_upgrader != req.m_upgraderResource)
            {
                return true;
            }
            if (station == null && req.m_upgraderResource)
            {
                return true;
            }
            return false;
        }

        internal static bool CheckRecipeRequirementsWithChests(Player player, Recipe recipe, bool discover, int qualityLevel, int multiplier)
        {
            if (player == null || recipe == null || recipe.m_resources == null) return false;
            if (player.NoCostCheat()) return true;

            Piece.Requirement[] reqs = recipe.m_resources;
            bool onlyOne = recipe.m_requireOnlyOneIngredient;
            int mult = Mathf.Max(1, multiplier);

            for (int i = 0; i < reqs.Length; i++)
            {
                Piece.Requirement req = reqs[i];
                if (req == null) continue;
                if (ShouldSkipUpgraderRequirement(player, req, discover)) continue;
                if (req.m_resItem == null || req.m_resItem.m_itemData == null || req.m_resItem.m_itemData.m_shared == null)
                {
                    continue;
                }

                string resName = req.m_resItem.m_itemData.m_shared.m_name;
                if (discover)
                {
                    if (req.m_amount <= 0) continue;
                    bool known = s_playerKnownMaterial != null && (bool)s_playerKnownMaterial.Invoke(player, new object[] { resName });
                    if (onlyOne)
                    {
                        if (known) return true;
                    }
                    else if (!known)
                    {
                        return false;
                    }
                }
                else
                {
                    int needed = req.GetAmount(qualityLevel) * mult;
                    if (needed <= 0) continue;

                    int maxQ = Mathf.Max(1, req.m_resItem.m_itemData.m_shared.m_maxQuality);
                    int bestHave = 0;
                    for (int q = 1; q <= maxQ; q++)
                    {
                        int hq = CountTotalAvailable(player, resName, q, true);
                        if (hq > bestHave) bestHave = hq;
                    }
                    int hAny = CountTotalAvailable(player, resName, -1, false);
                    if (hAny > bestHave) bestHave = hAny;

                    if (onlyOne)
                    {
                        if (bestHave >= needed) return true;
                    }
                    else if (bestHave < needed)
                    {
                        return false;
                    }
                }
            }

            return !onlyOne;
        }

        internal static bool CheckRequirementsWithChests(Player player, Piece.Requirement[] reqs, bool discover, int qualityLevel, int multiplier)
        {
            if (player == null || reqs == null) return false;
            if (player.NoCostCheat()) return true;

            int mult = Mathf.Max(1, multiplier);
            for (int i = 0; i < reqs.Length; i++)
            {
                Piece.Requirement req = reqs[i];
                if (req == null || req.m_resItem == null || req.m_resItem.m_itemData == null || req.m_resItem.m_itemData.m_shared == null)
                {
                    continue;
                }
                if (req.m_upgraderResource) continue;

                string resName = req.m_resItem.m_itemData.m_shared.m_name;
                int needed = req.GetAmount(qualityLevel) * mult;
                if (needed <= 0) continue;

                if (discover)
                {
                    bool known = s_playerKnownMaterial != null && (bool)s_playerKnownMaterial.Invoke(player, new object[] { resName });
                    if (!known) return false;
                }
                else
                {
                    int totalHave = CountTotalAvailable(player, resName);
                    if (totalHave < needed) return false;
                }
            }
            return true;
        }

        internal static ItemDrop.ItemData FindFirstMatchingItemAcrossBagAndChests(Player player, string sharedName, int quality)
        {
            if (player == null || string.IsNullOrEmpty(sharedName)) return null;
            Inventory pInv = player.GetInventory();
            if (pInv != null)
            {
                ItemDrop.ItemData bagItem = pInv.GetItem(sharedName, quality, false);
                if (bagItem != null) return bagItem;
            }
            List<Container> chests = GetNearbyContainers(player);
            for (int c = 0; c < chests.Count; c++)
            {
                Inventory cInv = chests[c] != null ? chests[c].GetInventory() : null;
                if (cInv == null) continue;
                ItemDrop.ItemData chestItem = cInv.GetItem(sharedName, quality, false);
                if (chestItem != null) return chestItem;
            }
            return null;
        }

        // ====================================================================
        // Station & Smelter Auto-Pull + Shift+E Fill-To-Max Helpers
        // ====================================================================
        public static bool CanPullForStations()
        {
            return IsActive &&
                   (InventorySystemConfig.PullForStationsAndSmelters == null ||
                    InventorySystemConfig.PullForStationsAndSmelters.Value);
        }

        public static bool IsShiftFillHeld()
        {
            if (InventorySystemConfig.ShiftFillMaxOnStations != null &&
                !InventorySystemConfig.ShiftFillMaxOnStations.Value)
            {
                return false;
            }
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        /// <summary>
        /// Finds the first item (in player bag first, then nearby chests) matching `predicate` and consumes 1 unit,
        /// returning its prefab name (e.g. "CopperOre") and shared name, or null if none exists.
        /// </summary>
        public static ItemDrop.ItemData TryConsumeOneMatchingItem(Player player, Func<ItemDrop.ItemData, bool> predicate, out string prefabName)
        {
            prefabName = null;
            if (player == null || predicate == null) return null;

            Inventory pInv = player.GetInventory();
            if (pInv != null)
            {
                List<ItemDrop.ItemData> pItems = pInv.GetAllItems();
                for (int i = 0; i < pItems.Count; i++)
                {
                    ItemDrop.ItemData it = pItems[i];
                    if (it != null && it.m_stack > 0 && !it.m_equipped && predicate(it))
                    {
                        prefabName = it.m_dropPrefab != null ? it.m_dropPrefab.name : null;
                        ItemDrop.ItemData snapshot = it.Clone();
                        snapshot.m_stack = 1;
                        pInv.RemoveOneItem(it);
                        return snapshot;
                    }
                }
            }

            if (!CanPullForStations()) return null;

            List<Container> chests = GetNearbyContainers(player);
            for (int c = 0; c < chests.Count; c++)
            {
                Container cont = chests[c];
                Inventory cInv = cont.GetInventory();
                if (cInv == null) continue;

                List<ItemDrop.ItemData> cItems = cInv.GetAllItems();
                for (int i = 0; i < cItems.Count; i++)
                {
                    ItemDrop.ItemData it = cItems[i];
                    if (it != null && it.m_stack > 0 && predicate(it))
                    {
                        prefabName = it.m_dropPrefab != null ? it.m_dropPrefab.name : null;
                        ItemDrop.ItemData snapshot = it.Clone();
                        snapshot.m_stack = 1;
                        cInv.RemoveOneItem(it);
                        CommitContainerNetworkSave(cont);
                        return snapshot;
                    }
                }
            }

            return null;
        }

        public static int CountMatchingAcrossBagAndChests(Player player, Func<ItemDrop.ItemData, bool> predicate)
        {
            if (player == null || predicate == null) return 0;
            int total = 0;

            Inventory pInv = player.GetInventory();
            if (pInv != null)
            {
                List<ItemDrop.ItemData> pItems = pInv.GetAllItems();
                for (int i = 0; i < pItems.Count; i++)
                {
                    ItemDrop.ItemData it = pItems[i];
                    if (it != null && it.m_stack > 0 && !it.m_equipped && predicate(it))
                    {
                        total += it.m_stack;
                    }
                }
            }

            if (CanPullForStations())
            {
                List<Container> chests = GetNearbyContainers(player);
                for (int c = 0; c < chests.Count; c++)
                {
                    Inventory cInv = chests[c].GetInventory();
                    if (cInv == null) continue;
                    List<ItemDrop.ItemData> cItems = cInv.GetAllItems();
                    for (int i = 0; i < cItems.Count; i++)
                    {
                        ItemDrop.ItemData it = cItems[i];
                        if (it != null && it.m_stack > 0 && predicate(it))
                        {
                            total += it.m_stack;
                        }
                    }
                }
            }
            return total;
        }

        internal static bool HandleSmelterAddOre(Smelter smelter, Humanoid user, ItemDrop.ItemData explicitItem)
        {
            Player player = user as Player;
            if (smelter == null || player == null || s_smelterGetQueueSize == null || s_smelterIsItemAllowed == null) return false;

            ZNetView znv = s_smelterNview != null ? s_smelterNview.GetValue(smelter) as ZNetView : smelter.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            int curQueue = (int)s_smelterGetQueueSize.Invoke(smelter, null);
            int space = smelter.m_maxOre - curQueue;
            if (space <= 0) return false;

            int wantToAdd = (explicitItem == null && IsShiftFillHeld()) ? space : 1;
            int added = 0;

            for (int n = 0; n < wantToAdd; n++)
            {
                string prefabName = null;
                ItemDrop.ItemData consumed;

                if (n == 0 && explicitItem != null)
                {
                    string exName = explicitItem.m_dropPrefab != null ? explicitItem.m_dropPrefab.name : string.Empty;
                    if (string.IsNullOrEmpty(exName) || !(bool)s_smelterIsItemAllowed.Invoke(smelter, new object[] { exName }))
                    {
                        return false;
                    }
                    Inventory pInv = player.GetInventory();
                    if (pInv == null || !pInv.RemoveOneItem(explicitItem)) return false;
                    prefabName = exName;
                    consumed = explicitItem;
                }
                else
                {
                    consumed = TryConsumeOneMatchingItem(player, delegate (ItemDrop.ItemData candidate)
                    {
                        if (candidate.m_dropPrefab == null) return false;
                        return (bool)s_smelterIsItemAllowed.Invoke(smelter, new object[] { candidate.m_dropPrefab.name });
                    }, out prefabName);
                }

                if (consumed == null || string.IsNullOrEmpty(prefabName)) break;

                znv.InvokeRPC("RPC_AddOre", new object[] { prefabName, consumed.m_crafterID == -1L });
                added++;
            }

            if (added > 0)
            {
                PlayInteractAnim(player, smelter.gameObject);
                if (smelter.m_oreAddedEffects != null)
                {
                    smelter.m_oreAddedEffects.Create(smelter.transform.position, smelter.transform.rotation, null, 1f, -1);
                }
                if (added > 1)
                {
                    player.Message(MessageHud.MessageType.TopLeft,
                        string.Format(InventoryLocalization.Loc("$potf_ws_loaded_batch", "Loaded x{0}"), added), 0, null);
                }
                return true;
            }
            return false;
        }

        internal static bool HandleSmelterAddFuel(Smelter smelter, Humanoid user)
        {
            Player player = user as Player;
            if (smelter == null || player == null || smelter.m_fuelItem == null || s_smelterGetFuel == null) return false;

            ZNetView znv = s_smelterNview != null ? s_smelterNview.GetValue(smelter) as ZNetView : smelter.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            float curFuel = (float)s_smelterGetFuel.Invoke(smelter, null);
            int space = smelter.m_maxFuel - Mathf.CeilToInt(curFuel);
            if (space <= 0 && curFuel > smelter.m_maxFuel - 1f) return false;
            if (space <= 0) space = 1;

            string fuelShared = smelter.m_fuelItem.m_itemData.m_shared.m_name;
            int totalAvail = CanPullForStations()
                ? CountTotalAvailable(player, fuelShared)
                : (player.GetInventory() != null ? player.GetInventory().CountItems(fuelShared) : 0);
            if (totalAvail <= 0) return false;

            int want = IsShiftFillHeld() ? Mathf.Min(space, totalAvail) : 1;
            int taken = ConsumeSharedNameFromBagThenChests(player, fuelShared, want);
            if (taken <= 0) return false;

            for (int i = 0; i < taken; i++)
            {
                znv.InvokeRPC("RPC_AddFuel", Array.Empty<object>());
            }

            PlayInteractAnim(player, smelter.gameObject);
            if (smelter.m_fuelAddedEffects != null)
            {
                smelter.m_fuelAddedEffects.Create(smelter.transform.position, smelter.transform.rotation, smelter.transform, 1f, -1);
            }
            if (taken > 1)
            {
                player.Message(MessageHud.MessageType.TopLeft,
                    string.Format(InventoryLocalization.Loc("$potf_ws_loaded_batch", "Loaded x{0}"), taken), 0, null);
            }
            return true;
        }

        internal static bool HandleFireplaceRefuel(Fireplace fp, Humanoid user)
        {
            Player player = user as Player;
            if (fp == null || player == null || fp.m_infiniteFuel || !fp.m_canRefill || fp.m_fuelItem == null) return false;

            ZNetView znv = s_fireplaceNview != null ? s_fireplaceNview.GetValue(fp) as ZNetView : fp.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid() || znv.GetZDO() == null) return false;

            float curFuel = znv.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
            int space = Mathf.FloorToInt(fp.m_maxFuel - curFuel);
            if (curFuel >= fp.m_maxFuel - 0.01f) return false;
            if (space < 1) space = 1;

            string fuelShared = fp.m_fuelItem.m_itemData.m_shared.m_name;
            bool inBag = player.GetInventory() != null && player.GetInventory().HaveItem(fuelShared);
            if (!IsShiftFillHeld() && inBag)
            {
                // Vanilla handles single wood from player bag natively
                return false;
            }

            int avail = CanPullForStations()
                ? CountTotalAvailable(player, fuelShared)
                : (player.GetInventory() != null ? player.GetInventory().CountItems(fuelShared) : 0);
            if (avail <= 0) return false;

            int want = IsShiftFillHeld() ? Mathf.Min(space, avail) : 1;
            int taken = ConsumeSharedNameFromBagThenChests(player, fuelShared, want);
            if (taken <= 0) return false;

            znv.InvokeRPC("RPC_AddFuelAmount", new object[] { (float)taken });
            PlayInteractAnim(player, fp.gameObject);
            if (fp.m_fuelAddedEffects != null)
            {
                fp.m_fuelAddedEffects.Create(fp.transform.position, fp.transform.rotation, null, 1f, -1);
            }
            if (taken > 1)
            {
                player.Message(MessageHud.MessageType.TopLeft,
                    string.Format(InventoryLocalization.Loc("$potf_ws_loaded_batch", "Loaded x{0}"), taken), 0, null);
            }
            return true;
        }

        internal static bool HandleCookingAddFood(CookingStation cs, Humanoid user)
        {
            Player player = user as Player;
            if (cs == null || player == null || s_cookingGetFreeSlot == null || s_cookingIsFireLit == null) return false;
            if (cs.m_requireFire && !(bool)s_cookingIsFireLit.Invoke(cs, null)) return false;

            ZNetView znv = s_cookingNview != null ? s_cookingNview.GetValue(cs) as ZNetView : cs.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            int freeSlot = (int)s_cookingGetFreeSlot.Invoke(cs, null);
            if (freeSlot == -1) return false;

            int maxSlots = cs.m_slots != null ? cs.m_slots.Length : 1;
            int maxTries = IsShiftFillHeld() ? maxSlots : 1;
            int added = 0;

            for (int n = 0; n < maxTries; n++)
            {
                if (n > 0)
                {
                    // After RPC_AddItem on local owner, slot updates immediately; if remote owner, add 1 safely
                    if (!znv.IsOwner()) break;
                    if ((int)s_cookingGetFreeSlot.Invoke(cs, null) == -1) break;
                }

                string prefabName;
                ItemDrop.ItemData consumed = TryConsumeOneMatchingItem(player, delegate (ItemDrop.ItemData candidate)
                {
                    if (candidate.m_dropPrefab == null || cs.m_conversion == null) return false;
                    string candName = candidate.m_dropPrefab.name;
                    for (int k = 0; k < cs.m_conversion.Count; k++)
                    {
                        CookingStation.ItemConversion conv = cs.m_conversion[k];
                        if (conv != null && conv.m_from != null &&
                            string.Equals(conv.m_from.gameObject.name, candName, StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }
                    return false;
                }, out prefabName);

                if (consumed == null || string.IsNullOrEmpty(prefabName)) break;

                znv.InvokeRPC("RPC_AddItem", new object[] { prefabName, consumed.m_crafterID == -1L });
                added++;
            }

            if (added > 0)
            {
                PlayInteractAnim(player, cs.gameObject);
                if (cs.m_addEffect != null && cs.m_spawnPoint != null)
                {
                    cs.m_addEffect.Create(cs.m_spawnPoint.position, cs.transform.rotation, null, 1f, -1);
                }
                return true;
            }
            return false;
        }

        internal static bool HandleCookingAddFuel(CookingStation cs, Humanoid user)
        {
            Player player = user as Player;
            if (cs == null || player == null || !cs.m_useFuel || cs.m_fuelItem == null || s_cookingGetFuel == null) return false;

            ZNetView znv = s_cookingNview != null ? s_cookingNview.GetValue(cs) as ZNetView : cs.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            float cur = (float)s_cookingGetFuel.Invoke(cs, null);
            int space = cs.m_maxFuel - Mathf.CeilToInt(cur);
            if (cur > cs.m_maxFuel - 1f) return false;
            if (space < 1) space = 1;

            string fuelShared = cs.m_fuelItem.m_itemData.m_shared.m_name;
            int avail = CanPullForStations()
                ? CountTotalAvailable(player, fuelShared)
                : (player.GetInventory() != null ? player.GetInventory().CountItems(fuelShared) : 0);
            if (avail <= 0) return false;

            int want = IsShiftFillHeld() ? Mathf.Min(space, avail) : 1;
            int taken = ConsumeSharedNameFromBagThenChests(player, fuelShared, want);
            if (taken <= 0) return false;

            for (int i = 0; i < taken; i++)
            {
                znv.InvokeRPC("RPC_AddFuel", Array.Empty<object>());
            }
            PlayInteractAnim(player, cs.gameObject);
            if (cs.m_fuelAddedEffects != null)
            {
                cs.m_fuelAddedEffects.Create(cs.transform.position, cs.transform.rotation, cs.transform, 1f, -1);
            }
            return true;
        }

        internal static bool HandleFermenterFromChests(Fermenter ferm, Humanoid user)
        {
            Player player = user as Player;
            if (ferm == null || player == null || !CanPullForStations() || s_fermenterGetStatus == null) return false;

            // Status 0 == Fermenter.Status.Empty
            int status = Convert.ToInt32(s_fermenterGetStatus.Invoke(ferm, null));
            if (status != 0) return false;

            // Let vanilla handle it if player already carries a MeadBase in bag
            Inventory pInv = player.GetInventory();
            if (pInv != null && ferm.m_conversion != null)
            {
                for (int i = 0; i < ferm.m_conversion.Count; i++)
                {
                    Fermenter.ItemConversion conv = ferm.m_conversion[i];
                    if (conv != null && conv.m_from != null && pInv.HaveItem(conv.m_from.m_itemData.m_shared.m_name))
                    {
                        return false;
                    }
                }
            }

            ZNetView znv = s_fermenterNview != null ? s_fermenterNview.GetValue(ferm) as ZNetView : ferm.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            string prefabName;
            ItemDrop.ItemData consumed = TryConsumeOneMatchingItem(player, delegate (ItemDrop.ItemData candidate)
            {
                if (candidate.m_dropPrefab == null || ferm.m_conversion == null) return false;
                string candName = candidate.m_dropPrefab.name;
                for (int k = 0; k < ferm.m_conversion.Count; k++)
                {
                    Fermenter.ItemConversion conv = ferm.m_conversion[k];
                    if (conv != null && conv.m_from != null &&
                        string.Equals(conv.m_from.gameObject.name, candName, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
                return false;
            }, out prefabName);

            if (consumed == null || string.IsNullOrEmpty(prefabName)) return false;

            znv.InvokeRPC("RPC_AddItem", new object[] { StringExtensionMethods.GetStableHashCode(prefabName), consumed.m_crafterID == -1L });
            PlayInteractAnim(player, ferm.gameObject);
            if (ferm.m_addedEffects != null)
            {
                ferm.m_addedEffects.Create(ferm.transform.position, ferm.transform.rotation, null, 1f, -1);
            }
            return true;
        }

        internal static bool HandleTurretReload(Turret turret, Humanoid character)
        {
            Player player = character as Player;
            if (turret == null || player == null || s_turretIsItemAllowed == null) return false;

            int curAmmo = turret.GetAmmo();
            int space = turret.m_maxAmmo - curAmmo;
            if (space <= 0) return false;

            ZNetView znv = s_turretNview != null ? s_turretNview.GetValue(turret) as ZNetView : turret.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            string lockedType = curAmmo > 0 ? turret.GetAmmoType() : null;
            int want = IsShiftFillHeld() ? space : 1;

            // If not holding Shift and player already has valid ammo in bag, let vanilla handle single load
            if (!IsShiftFillHeld() && player.GetInventory() != null)
            {
                List<ItemDrop.ItemData> pItems = player.GetInventory().GetAllItems();
                for (int i = 0; i < pItems.Count; i++)
                {
                    ItemDrop.ItemData it = pItems[i];
                    if (it != null && it.m_dropPrefab != null)
                    {
                        string pName = it.m_dropPrefab.name;
                        if ((string.IsNullOrEmpty(lockedType) || lockedType == pName) &&
                            (bool)s_turretIsItemAllowed.Invoke(turret, new object[] { pName }))
                        {
                            return false;
                        }
                    }
                }
                if (!CanPullForStations()) return false;
            }

            int added = 0;
            for (int n = 0; n < want; n++)
            {
                string prefabName;
                ItemDrop.ItemData consumed = TryConsumeOneMatchingItem(player, delegate (ItemDrop.ItemData candidate)
                {
                    if (candidate.m_dropPrefab == null) return false;
                    string cName = candidate.m_dropPrefab.name;
                    if (!string.IsNullOrEmpty(lockedType) && !string.Equals(lockedType, cName, StringComparison.Ordinal))
                    {
                        return false;
                    }
                    return (bool)s_turretIsItemAllowed.Invoke(turret, new object[] { cName });
                }, out prefabName);

                if (consumed == null || string.IsNullOrEmpty(prefabName)) break;

                if (string.IsNullOrEmpty(lockedType))
                {
                    lockedType = prefabName;
                }
                znv.InvokeRPC("RPC_AddAmmo", new object[] { prefabName });
                added++;
            }

            if (added > 0)
            {
                PlayInteractAnim(player, turret.gameObject);
                if (added > 1)
                {
                    player.Message(MessageHud.MessageType.TopLeft,
                        string.Format(InventoryLocalization.Loc("$potf_ws_loaded_batch", "Loaded x{0}"), added), 0, null);
                }
                return true;
            }
            return false;
        }

        internal static bool HandleShieldGeneratorFuel(ShieldGenerator sg, Humanoid user)
        {
            Player player = user as Player;
            if (sg == null || player == null || s_shieldGetFuel == null || s_shieldMaxFuel == null || s_shieldFuelItems == null)
            {
                return false;
            }

            ZNetView znv = s_shieldNview != null ? s_shieldNview.GetValue(sg) as ZNetView : sg.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) return false;

            float curFuel = (float)s_shieldGetFuel.Invoke(sg, null);
            int maxFuel = Convert.ToInt32(s_shieldMaxFuel.GetValue(sg));
            int space = maxFuel - Mathf.CeilToInt(curFuel);
            if (curFuel >= maxFuel - 0.01f) return false;
            if (space < 1) space = 1;

            List<ItemDrop> allowedFuels = s_shieldFuelItems.GetValue(sg) as List<ItemDrop>;
            if (allowedFuels == null || allowedFuels.Count == 0) return false;

            int want = IsShiftFillHeld() ? space : 1;
            if (!IsShiftFillHeld() && player.GetInventory() != null)
            {
                for (int i = 0; i < allowedFuels.Count; i++)
                {
                    if (allowedFuels[i] != null && player.GetInventory().HaveItem(allowedFuels[i].m_itemData.m_shared.m_name))
                    {
                        return false;
                    }
                }
                if (!CanPullForStations()) return false;
            }

            int added = 0;
            for (int n = 0; n < want; n++)
            {
                string prefabName;
                ItemDrop.ItemData consumed = TryConsumeOneMatchingItem(player, delegate (ItemDrop.ItemData candidate)
                {
                    for (int k = 0; k < allowedFuels.Count; k++)
                    {
                        if (allowedFuels[k] != null &&
                            string.Equals(allowedFuels[k].m_itemData.m_shared.m_name, candidate.m_shared.m_name, StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }
                    return false;
                }, out prefabName);

                if (consumed == null) break;
                znv.InvokeRPC("RPC_AddFuel", Array.Empty<object>());
                added++;
            }

            if (added > 0)
            {
                PlayInteractAnim(player, sg.gameObject);
                if (added > 1)
                {
                    player.Message(MessageHud.MessageType.TopLeft,
                        string.Format(InventoryLocalization.Loc("$potf_ws_loaded_batch", "Loaded x{0}"), added), 0, null);
                }
                return true;
            }
            return false;
        }
    }

    // ========================================================================
    // HARMONY PATCHES: Container Tracking, Crafting, Building & Stations
    // ========================================================================
    [HarmonyPatch(typeof(Container), "Awake", new Type[0])]
    public static class Patch_Container_Awake_WorkshopTrack
    {
        public static void Prefix(Container __instance)
        {
            // Ensure TombStones ALWAYS accommodate our expanded inventory + equipment/quick rows on zone reload!
            if (__instance != null && __instance.GetComponent<TombStone>() != null)
            {
                int minGraveRows = Mathf.Max(10, PlayerInventorySystem.GetTotalInventoryHeight());
                if (__instance.m_height < minGraveRows)
                {
                    __instance.m_height = minGraveRows;
                }
            }
        }

        public static void Postfix(Container __instance)
        {
            WorkshopChestSystem.TrackContainer(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "HaveRequirementItems", new Type[] { typeof(Recipe), typeof(bool), typeof(int), typeof(int) })]
    public static class Patch_Player_HaveRequirementItems_Workshop
    {
        public static void Postfix(Player __instance, Recipe piece, bool discover, int qualityLevel, int amount, ref bool __result)
        {
            if (__result || !WorkshopChestSystem.IsActive || __instance == null || piece == null) return;
            if (__instance != Player.m_localPlayer) return;
            if (discover) return;

            __result = WorkshopChestSystem.CheckRecipeRequirementsWithChests(__instance, piece, false, qualityLevel, amount);
        }
    }

    [HarmonyPatch(typeof(Player), "GetFirstRequiredItem")]
    public static class Patch_Player_GetFirstRequiredItem_Workshop
    {
        public static void Postfix(Player __instance, Recipe recipe, int qualityLevel, ref int amount, ref int extraAmount, int craftMultiplier, ref ItemDrop.ItemData __result)
        {
            if (__result != null || !WorkshopChestSystem.IsActive || __instance == null || recipe == null || recipe.m_resources == null)
            {
                return;
            }
            if (__instance != Player.m_localPlayer) return;

            int mult = Mathf.Max(1, craftMultiplier);
            for (int i = 0; i < recipe.m_resources.Length; i++)
            {
                Piece.Requirement req = recipe.m_resources[i];
                if (req == null || WorkshopChestSystem.ShouldSkipUpgraderRequirement(__instance, req, false)) continue;
                if (req.m_resItem == null || req.m_resItem.m_itemData == null || req.m_resItem.m_itemData.m_shared == null) continue;

                int needed = req.GetAmount(qualityLevel) * mult;
                if (needed <= 0) continue;

                string resName = req.m_resItem.m_itemData.m_shared.m_name;
                int maxQ = req.m_resItem.m_itemData.m_shared.m_maxQuality;
                for (int q = 0; q <= maxQ; q++)
                {
                    if (WorkshopChestSystem.CountTotalAvailable(__instance, resName, q, true) >= needed)
                    {
                        ItemDrop.ItemData found = WorkshopChestSystem.FindFirstMatchingItemAcrossBagAndChests(__instance, resName, q);
                        if (found != null)
                        {
                            amount = needed;
                            extraAmount = req.m_extraAmountOnlyOneIngredient;
                            __result = found;
                            return;
                        }
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "DoCrafting", new Type[] { typeof(Player) })]
    public static class Patch_InventoryGui_DoCrafting_WorkshopFlag
    {
        public static void Prefix()
        {
            WorkshopChestSystem.InDoCrafting = true;
        }

        public static void Postfix()
        {
            WorkshopChestSystem.InDoCrafting = false;
        }
    }

    [HarmonyPatch(typeof(Inventory), "RemoveItem", new Type[] { typeof(string), typeof(int), typeof(int), typeof(bool) })]
    public static class Patch_Inventory_RemoveItem_SingleIngWorkshop
    {
        private static bool s_reentrant;

        public static bool Prefix(Inventory __instance, string name, int amount, int itemQuality, bool worldLevelBased)
        {
            if (s_reentrant || !WorkshopChestSystem.InDoCrafting || !WorkshopChestSystem.IsActive) return true;
            if (Player.m_localPlayer == null || __instance != Player.m_localPlayer.GetInventory()) return true;
            if (string.IsNullOrEmpty(name) || amount <= 0) return true;

            int inBag = __instance.CountItems(name, itemQuality, worldLevelBased);
            if (inBag >= amount) return true;

            s_reentrant = true;
            try
            {
                int taken = WorkshopChestSystem.ConsumeSharedNameFromBagThenChests(Player.m_localPlayer, name, amount, itemQuality, worldLevelBased);
                if (taken < amount)
                {
                    WorkshopChestSystem.ConsumeSharedNameFromBagThenChests(Player.m_localPlayer, name, amount - taken, itemQuality, false);
                }
            }
            finally
            {
                s_reentrant = false;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Player), "HaveRequirements", new Type[] { typeof(Piece), typeof(Player.RequirementMode) })]
    public static class Patch_Player_HaveRequirementsPiece_Workshop
    {
        public static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
        {
            if (__result || !WorkshopChestSystem.IsActive || __instance == null || piece == null) return;
            if (__instance != Player.m_localPlayer) return;
            if (mode != Player.RequirementMode.CanBuild) return;

            if (piece.m_craftingStation != null)
            {
                if (!CraftingStation.HaveBuildStationInRange(piece.m_craftingStation.m_name, __instance.transform.position))
                {
                    return;
                }
            }
            if (piece.m_dlc != null && piece.m_dlc.Length > 0 && !DLCMan.instance.IsDLCInstalled(piece.m_dlc))
            {
                return;
            }

            __result = WorkshopChestSystem.CheckRequirementsWithChests(__instance, piece.m_resources, false, 1, 1);
        }
    }

    [HarmonyPatch(typeof(Player), "ConsumeResources", new Type[] { typeof(Piece.Requirement[]), typeof(int), typeof(int), typeof(int) })]
    public static class Patch_Player_ConsumeResources_Workshop
    {
        public static bool Prefix(Player __instance, Piece.Requirement[] requirements, int qualityLevel, int itemQuality, int multiplier)
        {
            if (!WorkshopChestSystem.IsActive || __instance == null || requirements == null) return true;
            if (__instance != Player.m_localPlayer) return true;
            if (__instance.NoCostCheat()) return false;

            int mult = Mathf.Max(1, multiplier);
            for (int i = 0; i < requirements.Length; i++)
            {
                Piece.Requirement req = requirements[i];
                if (req == null) continue;
                if (WorkshopChestSystem.ShouldSkipUpgraderRequirement(__instance, req, false)) continue;
                if (req.m_resItem == null || req.m_resItem.m_itemData == null || req.m_resItem.m_itemData.m_shared == null)
                {
                    continue;
                }

                int amount = req.GetAmount(qualityLevel) * mult;
                if (amount <= 0) continue;

                string resName = req.m_resItem.m_itemData.m_shared.m_name;
                int taken = WorkshopChestSystem.ConsumeSharedNameFromBagThenChests(__instance, resName, amount, itemQuality, true);
                if (taken < amount)
                {
                    WorkshopChestSystem.ConsumeSharedNameFromBagThenChests(__instance, resName, amount - taken, itemQuality, false);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "SetupRequirement", new Type[] { typeof(Transform), typeof(Piece.Requirement), typeof(Player), typeof(bool), typeof(int), typeof(int) })]
    public static class Patch_InventoryGui_SetupRequirement_Workshop
    {
        public static void Postfix(Transform elementRoot, Piece.Requirement req, Player player, bool craft, int quality, int craftMultiplier, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || elementRoot == null || req == null || req.m_resItem == null || player == null)
            {
                return;
            }

            int mult = Mathf.Max(1, craftMultiplier);
            int needed = req.GetAmount(quality) * mult;
            if (needed <= 0) return;

            string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
            int inBag = player.GetInventory() != null ? player.GetInventory().CountItems(sharedName) : 0;
            int inChests = WorkshopChestSystem.CountInNearbyChests(player, sharedName);
            int total = inBag + inChests;

            Transform amtTr = elementRoot.transform.Find("res_amount");
            TMP_Text amtText = amtTr != null ? amtTr.GetComponent<TMP_Text>() : null;
            if (amtText != null && inChests > 0 && !player.NoCostCheat())
            {
                amtText.textWrappingMode = TextWrappingModes.NoWrap;
                amtText.overflowMode = TextOverflowModes.Overflow;
                RectTransform amtRt = amtTr as RectTransform;
                if (amtRt != null && amtRt.sizeDelta.x < 70f)
                {
                    amtRt.sizeDelta = new Vector2(70f, amtRt.sizeDelta.y);
                }
                amtText.enableAutoSizing = true;
                amtText.fontSizeMin = 10f;
                amtText.fontSizeMax = 15f;
            }

            if (total >= needed && !player.NoCostCheat())
            {
                __result = true;
                if (amtText != null)
                {
                    amtText.color = Color.white;
                    if (inChests > 0 && inBag < needed)
                    {
                        amtText.richText = true;
                        amtText.text = string.Format("{0}<color=#88F0B8>+{1}</color>/{2}", inBag, inChests, needed);
                    }
                }
            }
            else if (amtText != null && inChests > 0 && !player.NoCostCheat())
            {
                amtText.richText = true;
                amtText.text = string.Format("{0}<color=#88F0B8>+{1}</color>/{2}", inBag, inChests, needed);
            }
        }
    }

    [HarmonyPatch(typeof(Smelter), "OnAddOre", new Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    public static class Patch_Smelter_OnAddOre_Workshop
    {
        public static bool Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive) return true;
            if (item == null && (WorkshopChestSystem.CanPullForStations() || WorkshopChestSystem.IsShiftFillHeld()))
            {
                if (WorkshopChestSystem.HandleSmelterAddOre(__instance, user, null))
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Smelter), "OnAddFuel", new Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    public static class Patch_Smelter_OnAddFuel_Workshop
    {
        public static bool Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || item != null) return true;
            if (WorkshopChestSystem.CanPullForStations() || WorkshopChestSystem.IsShiftFillHeld())
            {
                if (WorkshopChestSystem.HandleSmelterAddFuel(__instance, user))
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Smelter), "OnHoverAddOre", new Type[0])]
    public static class Patch_Smelter_OnHoverAddOre_Workshop
    {
        private static readonly MethodInfo s_isAllowed = AccessTools.Method(typeof(Smelter), "IsItemAllowed", new Type[] { typeof(string) });

        public static void Postfix(Smelter __instance, ref string __result)
        {
            if (!WorkshopChestSystem.IsActive || __instance == null || Player.m_localPlayer == null || string.IsNullOrEmpty(__result)) return;
            if (InventorySystemConfig.ShiftFillMaxOnStations != null && !InventorySystemConfig.ShiftFillMaxOnStations.Value) return;
            if (s_isAllowed == null) return;

            int avail = WorkshopChestSystem.CountMatchingAcrossBagAndChests(Player.m_localPlayer, delegate (ItemDrop.ItemData it)
            {
                return it.m_dropPrefab != null && (bool)s_isAllowed.Invoke(__instance, new object[] { it.m_dropPrefab.name });
            });
            if (avail > 0)
            {
                __result += "\n" + string.Format(InventoryLocalization.Loc("$potf_ws_shift_fill"), avail);
            }
        }
    }

    [HarmonyPatch(typeof(Smelter), "OnHoverAddFuel", new Type[0])]
    public static class Patch_Smelter_OnHoverAddFuel_Workshop
    {
        public static void Postfix(Smelter __instance, ref string __result)
        {
            if (!WorkshopChestSystem.IsActive || __instance == null || __instance.m_fuelItem == null || Player.m_localPlayer == null || string.IsNullOrEmpty(__result))
            {
                return;
            }
            if (InventorySystemConfig.ShiftFillMaxOnStations != null && !InventorySystemConfig.ShiftFillMaxOnStations.Value) return;

            int avail = WorkshopChestSystem.CountTotalAvailable(Player.m_localPlayer, __instance.m_fuelItem.m_itemData.m_shared.m_name);
            if (avail > 0)
            {
                __result += "\n" + string.Format(InventoryLocalization.Loc("$potf_ws_shift_fill"), avail);
            }
        }
    }

    [HarmonyPatch(typeof(Fireplace), "Interact", new Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    public static class Patch_Fireplace_Interact_Workshop
    {
        public static bool Prefix(Fireplace __instance, Humanoid user, bool hold, ref bool __result)
        {
            if (hold || !WorkshopChestSystem.IsActive) return true;
            if (WorkshopChestSystem.HandleFireplaceRefuel(__instance, user))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Fireplace), "GetHoverText", new Type[0])]
    public static class Patch_Fireplace_GetHoverText_Workshop
    {
        public static void Postfix(Fireplace __instance, ref string __result)
        {
            if (!WorkshopChestSystem.IsActive || __instance == null || __instance.m_infiniteFuel || !__instance.m_canRefill ||
                __instance.m_fuelItem == null || Player.m_localPlayer == null || string.IsNullOrEmpty(__result))
            {
                return;
            }
            if (InventorySystemConfig.ShiftFillMaxOnStations != null && !InventorySystemConfig.ShiftFillMaxOnStations.Value) return;

            int avail = WorkshopChestSystem.CountTotalAvailable(Player.m_localPlayer, __instance.m_fuelItem.m_itemData.m_shared.m_name);
            if (avail > 0)
            {
                __result += "\n" + string.Format(InventoryLocalization.Loc("$potf_ws_shift_fill"), avail);
            }
        }
    }

    [HarmonyPatch(typeof(CookingStation), "OnAddFoodSwitch", new Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    public static class Patch_CookingStation_OnAddFoodSwitch_Workshop
    {
        public static bool Prefix(CookingStation __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || item != null) return true;
            if (WorkshopChestSystem.CanPullForStations() || WorkshopChestSystem.IsShiftFillHeld())
            {
                if (WorkshopChestSystem.HandleCookingAddFood(__instance, user))
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CookingStation), "OnInteract", new Type[] { typeof(Humanoid) })]
    public static class Patch_CookingStation_OnInteract_Workshop
    {
        private static readonly MethodInfo s_haveDone = AccessTools.Method(typeof(CookingStation), "HaveDoneItem", new Type[0]);

        public static bool Prefix(CookingStation __instance, Humanoid user, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || __instance == null || __instance.m_addFoodSwitch != null) return true;
            if (s_haveDone != null && (bool)s_haveDone.Invoke(__instance, null)) return true;

            if (WorkshopChestSystem.CanPullForStations() || WorkshopChestSystem.IsShiftFillHeld())
            {
                if (WorkshopChestSystem.HandleCookingAddFood(__instance, user))
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch", new Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    public static class Patch_CookingStation_OnAddFuelSwitch_Workshop
    {
        public static bool Prefix(CookingStation __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || item != null) return true;
            if (WorkshopChestSystem.CanPullForStations() || WorkshopChestSystem.IsShiftFillHeld())
            {
                if (WorkshopChestSystem.HandleCookingAddFuel(__instance, user))
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Fermenter), "Interact", new Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    public static class Patch_Fermenter_Interact_Workshop
    {
        public static bool Prefix(Fermenter __instance, Humanoid user, bool hold, ref bool __result)
        {
            if (hold || !WorkshopChestSystem.IsActive) return true;
            if (WorkshopChestSystem.HandleFermenterFromChests(__instance, user))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Turret), "Interact", new Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    public static class Patch_Turret_Interact_Workshop
    {
        public static bool Prefix(Turret __instance, Humanoid character, bool hold, ref bool __result)
        {
            if (hold || !WorkshopChestSystem.IsActive) return true;
            if (WorkshopChestSystem.HandleTurretReload(__instance, character))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ShieldGenerator), "OnAddFuel", new Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    public static class Patch_ShieldGenerator_OnAddFuel_Workshop
    {
        public static bool Prefix(ShieldGenerator __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            if (!WorkshopChestSystem.IsActive || item != null) return true;
            if (WorkshopChestSystem.HandleShieldGeneratorFuel(__instance, user))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}
