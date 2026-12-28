using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Live magnetic needle component on dropped/displayed 3D Zaken Compass instances.
    /// Smoothly turns the cyan North pointer toward Zaken's Ship when active on the ocean.
    /// </summary>
    public class ZakenCompassWorldNeedle : MonoBehaviour
    {
        public Transform NeedlePivot;
        private float m_currentYaw;

        private void Update()
        {
            if (NeedlePivot == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            if (NaglfarMapTracker.IsNaglfarActiveOnMap)
            {
                Vector3 toShip = NaglfarMapTracker.LastKnownPosition - transform.position;
                toShip.y = 0f;
                if (toShip.sqrMagnitude > 1.0f)
                {
                    float desiredWorldYaw = Mathf.Atan2(toShip.x, toShip.z) * Mathf.Rad2Deg;
                    float tremor = Mathf.Sin(Time.time * 2.3f) * 2.4f;
                    float targetLocalYaw = Mathf.DeltaAngle(transform.eulerAngles.y, desiredWorldYaw + tremor);
                    m_currentYaw = Mathf.LerpAngle(m_currentYaw, targetLocalYaw, Time.deltaTime * 3.5f);
                }
            }
            else
            {
                m_currentYaw += Time.deltaTime * 18.0f;
            }

            NeedlePivot.localEulerAngles = new Vector3(0f, m_currentYaw, 0f);
        }
    }

    /// <summary>
    /// Adds the 3D Cursed Compass of Zaken (prefab PotF_ZakenSeaChart for full save/config compatibility)
    /// sold by Haldor, Hildir (Coins), and Vegasir (Casino Chips) once Bonemass is defeated.
    /// While carried in inventory (or permanently memorized via Right-Click), it reveals Zaken's Ship
    /// roaming search area on the world map.
    /// </summary>
    public static class ZakenSeaChartSystem
    {
        public const string PrefabName = "PotF_ZakenSeaChart";
        public const string NameToken = "$pir_item_sea_chart";
        public const string DescToken = "$pir_item_sea_chart_desc";
        public const string LearnedCustomDataKey = "PotF_ZakenChartLearned";

        private const string ResBodyMesh = "ZakenCompassBodyMesh.bin.gz";
        private const string ResNeedleMesh = "ZakenCompassNeedleMesh.bin.gz";
        private const string ResIconPng = "ZakenCompassIcon.png";

        private static bool s_registered;
        private static Sprite s_chartSprite;
        private static bool s_cachedHasInInv;
        private static float s_nextInvScanTime;

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterSeaChartPrefab;
            PrefabManager.OnVanillaPrefabsAvailable += RegisterSeaChartPrefab;
            InvalidateInventoryCache();
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterSeaChartPrefab;
            s_registered = false;
            InvalidateInventoryCache();
        }

        public static void InvalidateInventoryCache()
        {
            s_nextInvScanTime = 0f;
        }

        private static void RegisterSeaChartPrefab()
        {
            if (!PiratesModule.IsActive) return;

            if (s_registered ||
                ItemManager.Instance.GetItem(PrefabName) != null ||
                PrefabManager.Instance.GetPrefab(PrefabName) != null)
            {
                s_registered = true;
                return;
            }

            try
            {
                GameObject donor = PrefabManager.Instance.GetPrefab("Ruby");
                if (donor == null) donor = PrefabManager.Instance.GetPrefab("AmberPearl");
                if (donor == null) donor = PrefabManager.Instance.GetPrefab("Coins");
                if (donor == null)
                {
                    PiratesModule.LogError("Could not find vanilla donor prefab for Cursed Compass of Zaken.");
                    return;
                }

                GameObject cloned = PrefabManager.Instance.CreateClonedPrefab(PrefabName, donor);
                if (cloned == null)
                {
                    PiratesModule.LogWarn("CreateClonedPrefab returned null for " + PrefabName);
                    return;
                }

                for (int i = cloned.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(cloned.transform.GetChild(i).gameObject);
                }

                MeshRenderer rootMr = cloned.GetComponent<MeshRenderer>();
                if (rootMr != null) UnityEngine.Object.DestroyImmediate(rootMr);
                MeshFilter rootMf = cloned.GetComponent<MeshFilter>();
                if (rootMf != null) UnityEngine.Object.DestroyImmediate(rootMf);
                Collider[] oldCols = cloned.GetComponents<Collider>();
                for (int i = 0; i < oldCols.Length; i++)
                {
                    if (oldCols[i] != null) UnityEngine.Object.DestroyImmediate(oldCols[i]);
                }
                ParticleSystem rootPs = cloned.GetComponent<ParticleSystem>();
                if (rootPs != null) UnityEngine.Object.DestroyImmediate(rootPs);
                Light rootLt = cloned.GetComponent<Light>();
                if (rootLt != null) UnityEngine.Object.DestroyImmediate(rootLt);

                BoxCollider box = cloned.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.042f, 0.025f);
                box.size = new Vector3(0.29f, 0.084f, 0.35f);

                Rigidbody rb = cloned.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.mass = 1.8f;
                    rb.drag = 1.1f;
                    rb.angularDrag = 3.8f;
                    rb.centerOfMass = new Vector3(0f, 0.012f, 0f);
                }

                GameObject attachGo = new GameObject("attach");
                attachGo.transform.SetParent(cloned.transform, false);
                attachGo.transform.localPosition = Vector3.zero;
                attachGo.transform.localRotation = Quaternion.identity;
                attachGo.transform.localScale = Vector3.one;

                GameObject bodyGo = new GameObject("CompassBody");
                bodyGo.transform.SetParent(attachGo.transform, false);
                bodyGo.transform.localPosition = Vector3.zero;
                bodyGo.transform.localRotation = Quaternion.identity;
                bodyGo.transform.localScale = Vector3.one;
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(bodyGo.transform, ResBodyMesh);

                GameObject needleGo = new GameObject("CompassNeedlePivot");
                needleGo.transform.SetParent(attachGo.transform, false);
                needleGo.transform.localPosition = new Vector3(0f, 0.047f, 0f);
                needleGo.transform.localRotation = Quaternion.identity;
                needleGo.transform.localScale = Vector3.one;
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(needleGo.transform, ResNeedleMesh);

                ZakenCompassWorldNeedle needleComp = attachGo.AddComponent<ZakenCompassWorldNeedle>();
                needleComp.NeedlePivot = needleGo.transform;

                GameObject glowObj = new GameObject("CompassGlow");
                glowObj.transform.SetParent(attachGo.transform, false);
                glowObj.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                Light pt = glowObj.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(0.24f, 0.94f, 0.80f, 1.0f);
                pt.range = 1.35f;
                pt.intensity = 0.55f;
                pt.shadows = LightShadows.None;

                Sprite icon = GetSeaChartSprite();
                ItemDrop drop = cloned.GetComponent<ItemDrop>();
                if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
                {
                    drop.m_itemData.m_dropPrefab = cloned;
                    ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
                    shared.m_name = NameToken;
                    shared.m_description = DescToken;
                    shared.m_icons = new Sprite[] { icon };
                    shared.m_itemType = ItemDrop.ItemData.ItemType.Consumable;
                    shared.m_maxStackSize = 5;
                    shared.m_weight = 0.4f;
                    shared.m_value = 0;
                    shared.m_food = 0f;
                    shared.m_foodStamina = 0f;
                    shared.m_foodEitr = 0f;
                    shared.m_foodBurnTime = 0f;
                    shared.m_foodRegen = 0f;
                    shared.m_consumeStatusEffect = null;
                    shared.m_teleportable = true;
                }

                ItemConfig cfg = new ItemConfig();
                cfg.Name = NameToken;
                cfg.Description = DescToken;
                cfg.Icons = new Sprite[] { icon };
                cfg.Enabled = false;

                ItemManager.Instance.AddItem(new CustomItem(cloned, false, cfg));
                s_registered = true;
                PiratesModule.LogInfo("Registered 3D Cursed Compass of Zaken prefab (" + PrefabName + ").");
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed registering Cursed Compass prefab: " + ex);
            }
        }

        private static Sprite LoadEmbeddedIconSprite(string resourceName, string spriteName)
        {
            try
            {
                Assembly asm = typeof(ZakenSeaChartSystem).Assembly;
                using (Stream st = asm.GetManifestResourceStream(resourceName))
                {
                    if (st == null) return null;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[8192];
                        int r;
                        while ((r = st.Read(buf, 0, buf.Length)) > 0)
                        {
                            ms.Write(buf, 0, r);
                        }
                        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                        if (ImageConversion.LoadImage(tex, ms.ToArray(), false))
                        {
                            tex.name = spriteName + "_Tex";
                            tex.wrapMode = TextureWrapMode.Clamp;
                            tex.filterMode = FilterMode.Bilinear;
                            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            Sprite sp = Sprite.Create(
                                tex,
                                new Rect(0f, 0f, tex.width, tex.height),
                                new Vector2(0.5f, 0.5f),
                                100f);
                            sp.name = spriteName;
                            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            return sp;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed loading compass icon " + resourceName + ": " + ex.Message);
            }
            return null;
        }

        public static Sprite GetSeaChartSprite()
        {
            if (s_chartSprite != null) return s_chartSprite;

            s_chartSprite = LoadEmbeddedIconSprite(ResIconPng, "Spr_PotF_ZakenCompass");
            if (s_chartSprite != null) return s_chartSprite;

            // Minimal procedural fallback if embedded PNG is missing
            const int w = 64;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 brass = new Color32(204, 158, 66, 255);
            Color32 dial = new Color32(18, 34, 42, 255);
            Color32 cyan = new Color32(52, 240, 206, 255);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - 31.5f;
                    float dy = y - 30.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 24f) px[y * w + x] = clear;
                    else if (d > 19f) px[y * w + x] = brass;
                    else if (Math.Abs(dx) + Math.Abs(dy) <= 4f || (dy > 0f && Math.Abs(dx) < 3f && dy < 15f)) px[y * w + x] = cyan;
                    else px[y * w + x] = dial;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            s_chartSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            s_chartSprite.name = "Spr_PotF_ZakenCompass_Fallback";
            return s_chartSprite;
        }

        public static bool IsSeaChartItem(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            if (item.m_dropPrefab != null && string.Equals(item.m_dropPrefab.name, PrefabName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return string.Equals(item.m_shared.m_name, NameToken, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsChartUnlockedInWorld()
        {
            if (PiratesConfig.RequireBonemassDefeated != null && !PiratesConfig.RequireBonemassDefeated.Value)
            {
                return true;
            }
            if (NaglfarMapTracker.IsNaglfarActiveOnMap)
            {
                return true;
            }
            return ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey("defeated_bonemass");
        }

        public static bool HasLearnedSeaChart(Player player)
        {
            if (player == null || player.m_customData == null) return false;
            string val;
            return player.m_customData.TryGetValue(LearnedCustomDataKey, out val) && val == "1";
        }

        public static void SetLearnedSeaChart(Player player, bool learned)
        {
            if (player == null) return;
            if (player.m_customData == null)
            {
                player.m_customData = new Dictionary<string, string>();
            }
            if (learned)
            {
                player.m_customData[LearnedCustomDataKey] = "1";
            }
            else if (player.m_customData.ContainsKey(LearnedCustomDataKey))
            {
                player.m_customData.Remove(LearnedCustomDataKey);
            }
            InvalidateInventoryCache();
        }

        public static bool HasSeaChartInInventory(Player player)
        {
            if (player == null) return false;
            Inventory inv = player.GetInventory();
            if (inv == null) return false;

            if (player == Player.m_localPlayer)
            {
                float now = Time.unscaledTime;
                if (now < s_nextInvScanTime)
                {
                    return s_cachedHasInInv;
                }
                s_nextInvScanTime = now + 0.5f;
                s_cachedHasInInv = ScanInventoryForChart(inv);
                return s_cachedHasInInv;
            }

            return ScanInventoryForChart(inv);
        }

        private static bool ScanInventoryForChart(Inventory inv)
        {
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                if (IsSeaChartItem(items[i])) return true;
            }
            return false;
        }

        public static bool CanPlayerTrackZaken(Player player)
        {
            if (PiratesConfig.RequireSeaChartForMap != null && !PiratesConfig.RequireSeaChartForMap.Value)
            {
                return true;
            }
            if (player == null) return false;
            return HasLearnedSeaChart(player) || HasSeaChartInInventory(player);
        }

        public static int GetTraderCoinPrice()
        {
            return PiratesConfig.SeaChartTraderPrice != null
                ? Mathf.Max(1, PiratesConfig.SeaChartTraderPrice.Value)
                : 1500;
        }

        public static int GetCasinoChipPrice(Player buyer)
        {
            int p = PiratesConfig.SeaChartCasinoChipPrice != null
                ? Mathf.Max(1, PiratesConfig.SeaChartCasinoChipPrice.Value)
                : 150;
            if (PathOfTheFallenPlugin.HasBeggarCasinoRelicDiscount(buyer))
            {
                p = Mathf.Max(1, Mathf.RoundToInt(p * 0.85f));
            }
            return p;
        }

        public static GameObject ResolveChartPrefab()
        {
            GameObject go = null;
            if (ObjectDB.instance != null)
            {
                go = ObjectDB.instance.GetItemPrefab(PrefabName);
            }
            if (go == null && PrefabManager.Instance != null)
            {
                go = PrefabManager.Instance.GetPrefab(PrefabName);
            }
            if (go == null && ZNetScene.instance != null)
            {
                go = ZNetScene.instance.GetPrefab(PrefabName);
            }
            return go;
        }

        public static bool CanAddChartToPlayer(Player player)
        {
            if (player == null) return false;
            Inventory inv = player.GetInventory();
            GameObject prefab = ResolveChartPrefab();
            if (inv == null || prefab == null) return false;
            return inv.CanAddItem(prefab, 1);
        }

        public static bool GiveSeaChartToPlayer(Player player, bool dropIfFull)
        {
            if (player == null) return false;
            GameObject prefab = ResolveChartPrefab();
            if (prefab == null) return false;
            ItemDrop id = prefab.GetComponent<ItemDrop>();
            if (id == null || id.m_itemData == null) return false;

            ItemDrop.ItemData clone = id.m_itemData.Clone();
            clone.m_dropPrefab = prefab;
            clone.m_stack = 1;

            Inventory inv = player.GetInventory();
            if (inv != null && inv.AddItem(clone))
            {
                InvalidateInventoryCache();
                return true;
            }

            if (dropIfFull)
            {
                Vector3 dropPos = player.transform.position + player.transform.forward * 1.1f + Vector3.up * 0.85f;
                ItemDrop.DropItem(clone, 1, dropPos, Quaternion.identity);
                InvalidateInventoryCache();
                return true;
            }

            return false;
        }

        public static string SpawnCompassOnGroundNearPlayer(Player player)
        {
            if (player == null) return "No local player found.";
            if (ZNetScene.instance == null) return "ZNetScene not ready.";

            GameObject prefab = ZNetScene.instance.GetPrefab(PrefabName);
            if (prefab == null) prefab = ResolveChartPrefab();
            if (prefab == null) return "Cursed Compass prefab is not registered yet.";

            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 pos = player.transform.position + fwd * 1.25f + Vector3.up * 0.55f;
            UnityEngine.Object.Instantiate(prefab, pos, Quaternion.LookRotation(fwd));
            return "Spawned 3D Cursed Compass of Zaken in front of player.";
        }
    }

    // ------------------------------------------------------------------------
    // HARMONY PATCHES: HALDOR / HILDIR SHOP, RIGHT-CLICK LEARN, TOOLTIP STATUS
    // ------------------------------------------------------------------------
    [HarmonyPatch(typeof(Trader), "GetAvailableItems")]
    public static class Patch_Trader_GetAvailableItems_ZakenSeaChart
    {
        public static void Postfix(Trader __instance, ref List<Trader.TradeItem> __result)
        {
            if (!PiratesModule.IsActive || __instance == null || __result == null) return;
            if (!ZakenSeaChartSystem.IsChartUnlockedInWorld()) return;

            string tName = __instance.m_name != null ? __instance.m_name : "";
            string goName = __instance.gameObject != null ? __instance.gameObject.name : "";
            bool isHaldorOrHildir =
                tName.IndexOf("haldor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.IndexOf("haldor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tName.IndexOf("hildir", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.IndexOf("hildir", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isHaldorOrHildir) return;

            GameObject chartPrefab = ZakenSeaChartSystem.ResolveChartPrefab();
            if (chartPrefab == null) return;
            ItemDrop chartDrop = chartPrefab.GetComponent<ItemDrop>();
            if (chartDrop == null) return;

            int price = ZakenSeaChartSystem.GetTraderCoinPrice();

            for (int i = 0; i < __result.Count; i++)
            {
                if (__result[i] != null && __result[i].m_prefab == chartDrop)
                {
                    __result[i].m_price = price;
                    return;
                }
            }

            Trader.TradeItem item = new Trader.TradeItem
            {
                m_prefab = chartDrop,
                m_stack = 1,
                m_price = price,
                m_requiredGlobalKey = "",
                m_name = ZakenSeaChartSystem.NameToken,
                m_tooltip = "",
                m_buyKey = "",
                m_incrementKey = "",
                m_incrementAmount = 1,
                m_buyPlayerEffects = new EffectList()
            };
            __result.Add(item);
        }
    }

    [HarmonyPatch(typeof(Player), "ConsumeItem")]
    public static class Patch_Player_ConsumeItem_ZakenSeaChart
    {
        public static bool Prefix(Player __instance, Inventory inventory, ItemDrop.ItemData item, ref bool __result)
        {
            if (!PiratesModule.IsActive || __instance == null || !ZakenSeaChartSystem.IsSeaChartItem(item))
            {
                return true;
            }

            if (ZakenSeaChartSystem.HasLearnedSeaChart(__instance))
            {
                __instance.Message(MessageHud.MessageType.Center, PiratesLocalization.Loc("$pir_msg_chart_already"));
                __result = false;
                return false;
            }

            ZakenSeaChartSystem.SetLearnedSeaChart(__instance, true);
            if (inventory != null)
            {
                inventory.RemoveOneItem(item);
            }

            if (ZNetScene.instance != null)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab("sfx_gui_craftitem_cauldron_end");
                if (sfx == null) sfx = ZNetScene.instance.GetPrefab("sfx_coins_placed");
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, __instance.transform.position, Quaternion.identity);
                }
            }

            string learnedMsg = PiratesLocalization.Loc("$pir_msg_chart_learned");
            string statusMsg = PiratesLocalization.Loc(
                NaglfarMapTracker.IsNaglfarActiveOnMap ? "$pir_chart_sea_alive" : "$pir_chart_sea_dormant");

            if (__instance == Player.m_localPlayer)
            {
                if (MessageHud.instance != null)
                {
                    MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, learnedMsg);
                }
                if (Chat.instance != null)
                {
                    Chat.instance.AddString("<color=#60f8de>[" + PiratesLocalization.Loc("$pir_map_label") + "]</color> " + learnedMsg + " " + statusMsg);
                }
            }

            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGrid), "CreateItemTooltip", new Type[] { typeof(ItemDrop.ItemData), typeof(UITooltip) })]
    public static class Patch_InventoryGrid_CreateItemTooltip_ZakenSeaChart
    {
        public static void Postfix(ItemDrop.ItemData item, UITooltip tooltip)
        {
            if (!PiratesModule.IsActive || tooltip == null || !ZakenSeaChartSystem.IsSeaChartItem(item))
            {
                return;
            }

            string navLine = PiratesLocalization.Loc(
                ZakenSeaChartSystem.HasLearnedSeaChart(Player.m_localPlayer)
                    ? "$pir_chart_status_learned"
                    : "$pir_chart_status_unlearned");
            string seaLine = PiratesLocalization.Loc(
                NaglfarMapTracker.IsNaglfarActiveOnMap
                    ? "$pir_chart_sea_alive"
                    : "$pir_chart_sea_dormant");

            tooltip.m_text = (tooltip.m_text != null ? tooltip.m_text : "") + "\n\n" + navLine + "\n" + seaLine;
        }
    }
}
