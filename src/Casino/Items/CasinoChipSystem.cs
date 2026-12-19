using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    public static class CasinoChipSystem
    {
        public const string ChipPrefabName = "CasinoChip";
        public const string CoinsPrefabName = "Coins";
        public const int MaxCurrencyStackSize = 999999;
        public const string BankCustomDataKey = "PotF_VegasirBankChips";
        public const string LargeStackMetaKey = "potf_s32";

        private static bool s_registered;
        private static Sprite s_chipSprite;
        private static Sprite s_mapPinSprite;

        private static readonly MethodInfo s_invChangedMethod =
            typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable += RegisterCasinoChipPrefab;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterCasinoChipPrefab;
            s_registered = false;
        }

        public static Sprite GetChipSprite()
        {
            if (s_chipSprite == null)
            {
                Texture2D paintedTex = CasinoAssetAtlas.GetTexture("CasinoChip_Icon.png", false, false);
                if (paintedTex != null && paintedTex != Texture2D.whiteTexture && paintedTex.width >= 64)
                {
                    s_chipSprite = Sprite.Create(
                        paintedTex,
                        new Rect(0f, 0f, paintedTex.width, paintedTex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                    s_chipSprite.name = "Spr_CasinoChip_Icon";
                }
                else
                {
                    s_chipSprite = GenerateCasinoChipSprite(false);
                }
            }
            return s_chipSprite;
        }

        public static Sprite GetMapPinSprite()
        {
            if (s_mapPinSprite == null)
            {
                s_mapPinSprite = GenerateHaldorStylePlayingDiceMapPinSprite();
            }
            return s_mapPinSprite;
        }

        private static void RegisterCasinoChipPrefab()
        {
            if (!CasinoModule.IsActive) return;
            try
            {
                if (s_registered && PrefabManager.Instance.GetPrefab(ChipPrefabName) != null)
                {
                    return;
                }

                GameObject donor = PrefabManager.Instance.GetPrefab(CoinsPrefabName);
                if (donor != null)
                {
                    ApplyMaxStackToPrefab(donor, MaxCurrencyStackSize);
                }
                if (donor == null) donor = PrefabManager.Instance.GetPrefab("Ruby");
                if (donor == null) return;

                GameObject chipGo = PrefabManager.Instance.CreateClonedPrefab(ChipPrefabName, donor);
                if (chipGo == null) return;

                // Tint world mesh dark black-marble with golden metallic rim & warm point glow
                MeshRenderer[] renderers = chipGo.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr != null && mr.material != null)
                    {
                        Material mat = new Material(mr.material);
                        if (mat.HasProperty("_Color"))
                        {
                            mat.color = new Color(1.0f, 0.82f, 0.28f, 1f);
                        }
                        if (mat.HasProperty("_Metallic"))
                        {
                            mat.SetFloat("_Metallic", 0.85f);
                        }
                        if (mat.HasProperty("_Glossiness"))
                        {
                            mat.SetFloat("_Glossiness", 0.78f);
                        }
                        mr.material = mat;
                    }
                }

                if (chipGo.transform.Find("CasinoChipGlow") == null)
                {
                    GameObject lGo = new GameObject("CasinoChipGlow");
                    lGo.transform.SetParent(chipGo.transform, false);
                    lGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                    Light pt = lGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.82f, 0.26f, 1f);
                    pt.range = 1.4f;
                    pt.intensity = 0.75f;
                    pt.shadows = LightShadows.None;
                }

                Sprite icon = GetChipSprite();
                ItemDrop drop = chipGo.GetComponent<ItemDrop>();
                if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
                {
                    drop.m_itemData.m_dropPrefab = chipGo;
                    ItemDrop.ItemData.SharedData sh = drop.m_itemData.m_shared;
                    sh.m_name = "$cas_item_chip";
                    sh.m_description = "$cas_item_chip_desc";
                    sh.m_itemType = ItemDrop.ItemData.ItemType.Material;
                    sh.m_maxStackSize = MaxCurrencyStackSize;
                    sh.m_weight = 0f;
                    sh.m_value = 0; // Exchanged exclusively via Vegasir 1:1 for 10 Coins
                    sh.m_teleportable = true;
                    if (icon != null)
                    {
                        sh.m_icons = new Sprite[] { icon };
                    }
                }

                ItemConfig cfg = new ItemConfig
                {
                    Name = "$cas_item_chip",
                    Description = "$cas_item_chip_desc",
                    Enabled = false
                };
                if (icon != null)
                {
                    cfg.Icons = new Sprite[] { icon };
                }

                ItemManager.Instance.AddItem(new CustomItem(chipGo, false, cfg));
                EnforceCurrencyMaxStackSizes();
                s_registered = true;
                CasinoModule.LogInfo("Registered CasinoChip item prefab (stack 999999, weightless, teleportable) and updated Coins stack to 999999.");
            }
            catch (Exception ex)
            {
                CasinoModule.LogError("Failed registering CasinoChip prefab: " + ex);
            }
        }

        public static void ApplyMaxStackToPrefab(GameObject prefab, int maxStack)
        {
            if (prefab == null) return;
            ItemDrop drop = prefab.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                drop.m_itemData.m_shared.m_maxStackSize = maxStack;
                drop.m_itemData.m_shared.m_weight = 0f;
            }
        }

        public static void EnforceCurrencyMaxStackSizes()
        {
            ApplyMaxStackToPrefab(ResolveItemPrefab(CoinsPrefabName), MaxCurrencyStackSize);
            ApplyMaxStackToPrefab(ResolveItemPrefab(ChipPrefabName), MaxCurrencyStackSize);
            if (PrefabManager.Instance != null)
            {
                ApplyMaxStackToPrefab(PrefabManager.Instance.GetPrefab(CoinsPrefabName), MaxCurrencyStackSize);
                ApplyMaxStackToPrefab(PrefabManager.Instance.GetPrefab(ChipPrefabName), MaxCurrencyStackSize);
            }
        }

        public static GameObject ResolveItemPrefab(string prefabName)
        {
            GameObject go = null;
            if (ObjectDB.instance != null)
            {
                go = ObjectDB.instance.GetItemPrefab(prefabName);
            }
            if (go == null && ZNetScene.instance != null)
            {
                go = ZNetScene.instance.GetPrefab(prefabName);
            }
            if (go == null && PrefabManager.Instance != null)
            {
                go = PrefabManager.Instance.GetPrefab(prefabName);
            }
            return go;
        }

        public static string GetItemSharedName(string prefabName, string fallbackToken)
        {
            GameObject go = ResolveItemPrefab(prefabName);
            ItemDrop id = go != null ? go.GetComponent<ItemDrop>() : null;
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null && !string.IsNullOrEmpty(id.m_itemData.m_shared.m_name))
            {
                return id.m_itemData.m_shared.m_name;
            }
            return fallbackToken;
        }

        public static int CountCoins(Player player)
        {
            if (player == null || player.GetInventory() == null) return 0;
            string coinName = GetItemSharedName(CoinsPrefabName, "$item_coins");
            return player.GetInventory().CountItems(coinName);
        }

        public static int CountChips(Player player)
        {
            if (player == null || player.GetInventory() == null) return 0;
            string chipName = GetItemSharedName(ChipPrefabName, "$cas_item_chip");
            return player.GetInventory().CountItems(chipName);
        }

        public static bool TrySpendCoins(Player player, int amount)
        {
            if (amount <= 0) return true;
            if (player == null || player.GetInventory() == null) return false;
            Inventory inv = player.GetInventory();
            string coinName = GetItemSharedName(CoinsPrefabName, "$item_coins");
            if (inv.CountItems(coinName) < amount) return false;
            inv.RemoveItem(coinName, amount);
            NotifyInventoryChanged(inv);
            return true;
        }

        public static bool TrySpendChips(Player player, int amount)
        {
            if (amount <= 0) return true;
            if (player == null || player.GetInventory() == null) return false;
            Inventory inv = player.GetInventory();
            string chipName = GetItemSharedName(ChipPrefabName, "$cas_item_chip");
            if (inv.CountItems(chipName) < amount) return false;
            inv.RemoveItem(chipName, amount);
            NotifyInventoryChanged(inv);
            return true;
        }

        public static bool TrySpendChipsLong(Player player, long amount)
        {
            if (amount <= 0L) return true;
            if (player == null || player.GetInventory() == null) return false;
            Inventory inv = player.GetInventory();
            string chipName = GetItemSharedName(ChipPrefabName, "$cas_item_chip");
            long have = CountItemsLong(inv, chipName);
            if (have < amount) return false;
            long rem = amount;
            while (rem > 0L)
            {
                int chunk = (int)Math.Min(rem, 1000000000L);
                inv.RemoveItem(chipName, chunk);
                rem -= chunk;
            }
            NotifyInventoryChanged(inv);
            return true;
        }

        public static long GetBankedChips(Player player)
        {
            if (player == null || player.m_customData == null) return 0L;
            string raw;
            if (!player.m_customData.TryGetValue(BankCustomDataKey, out raw) || string.IsNullOrEmpty(raw))
            {
                return 0L;
            }
            long val;
            if (!long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
            {
                return 0L;
            }
            return Math.Max(0L, val);
        }

        public static void SetBankedChips(Player player, long amount)
        {
            if (player == null || player.m_customData == null) return;
            long clamped = Math.Max(0L, amount);
            player.m_customData[BankCustomDataKey] = clamped.ToString(CultureInfo.InvariantCulture);
        }

        public static bool TryDepositChipsToBank(Player player, long amount)
        {
            if (player == null || amount <= 0L) return false;
            if (!TrySpendChipsLong(player, amount)) return false;
            long cur = GetBankedChips(player);
            SetBankedChips(player, cur + amount);
            return true;
        }

        /// <summary>
        /// Safely withdraws up to 'requested' chips from Vegasir's Bank directly into the player's inventory.
        /// Never drops excess chips onto the ground: if inventory fills up, any remaining balance stays safely in the Bank!
        /// </summary>
        public static long WithdrawChipsFromBankSafe(Player player, long requested, out bool inventoryFilledUp)
        {
            inventoryFilledUp = false;
            if (player == null || requested <= 0L) return 0L;
            Inventory inv = player.GetInventory();
            GameObject prefab = ResolveItemPrefab(ChipPrefabName);
            if (inv == null || prefab == null) return 0L;

            long banked = GetBankedChips(player);
            long target = Math.Min(requested, banked);
            if (target <= 0L) return 0L;

            ItemDrop drop = prefab.GetComponent<ItemDrop>();
            int maxStack = (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
                ? Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize)
                : MaxCurrencyStackSize;
            string chipName = GetItemSharedName(ChipPrefabName, "$cas_item_chip");

            // Compute exact inventory capacity for CasinoChips (partial stacks + empty slots)
            long partialRoom = 0L;
            var all = inv.GetAllItems();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    ItemDrop.ItemData it = all[i];
                    if (it != null && it.m_shared != null && string.Equals(it.m_shared.m_name, chipName, StringComparison.Ordinal))
                    {
                        int stackCap = Mathf.Max(maxStack, it.m_shared.m_maxStackSize);
                        if (it.m_stack < stackCap) partialRoom += (stackCap - it.m_stack);
                    }
                }
            }
            int emptySlots = Mathf.Max(0, inv.GetEmptySlots());
            long maxFit = partialRoom + (long)emptySlots * maxStack;

            if (maxFit <= 0L)
            {
                inventoryFilledUp = true;
                return 0L;
            }

            if (target > maxFit)
            {
                target = maxFit;
                inventoryFilledUp = true;
            }

            long withdrawn = 0L;
            long rem = target;
            while (rem > 0L)
            {
                int chunk = (int)Math.Min(rem, maxStack);
                if (!inv.AddItem(prefab, chunk))
                {
                    inventoryFilledUp = true;
                    break;
                }
                withdrawn += chunk;
                rem -= chunk;
            }

            if (withdrawn > 0L)
            {
                SetBankedChips(player, Math.Max(0L, banked - withdrawn));
                NotifyInventoryChanged(inv);
            }
            return withdrawn;
        }

        public static bool TrySpendCoinsLong(Player player, long amount)
        {
            if (amount <= 0L) return true;
            if (player == null || player.GetInventory() == null) return false;
            Inventory inv = player.GetInventory();
            string coinName = GetItemSharedName(CoinsPrefabName, "$item_coins");
            long have = CountItemsLong(inv, coinName);
            if (have < amount) return false;
            long rem = amount;
            while (rem > 0L)
            {
                int chunk = (int)Math.Min(rem, 1000000000L);
                inv.RemoveItem(coinName, chunk);
                rem -= chunk;
            }
            NotifyInventoryChanged(inv);
            return true;
        }

        public static long CountCoinsLong(Player player)
        {
            if (player == null || player.GetInventory() == null) return 0L;
            string coinName = GetItemSharedName(CoinsPrefabName, "$item_coins");
            return CountItemsLong(player.GetInventory(), coinName);
        }

        public static long CountChipsLong(Player player)
        {
            if (player == null || player.GetInventory() == null) return 0L;
            string chipName = GetItemSharedName(ChipPrefabName, "$cas_item_chip");
            return CountItemsLong(player.GetInventory(), chipName);
        }

        private static long CountItemsLong(Inventory inv, string sharedName)
        {
            if (inv == null || string.IsNullOrEmpty(sharedName)) return 0L;
            long sum = 0L;
            var all = inv.GetAllItems();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    ItemDrop.ItemData it = all[i];
                    if (it != null && it.m_shared != null && string.Equals(it.m_shared.m_name, sharedName, StringComparison.Ordinal))
                    {
                        sum += it.m_stack;
                    }
                }
            }
            return sum;
        }

        public static void GiveCoinsLong(Player player, long amount)
        {
            if (player == null || amount <= 0L) return;
            long rem = amount;
            while (rem > 0L)
            {
                int chunk = (int)Math.Min(rem, 1000000000L);
                GiveCoins(player, chunk);
                rem -= chunk;
            }
        }

        public static void GiveCoins(Player player, int amount)
        {
            GiveCurrencyStackSafe(player, CoinsPrefabName, amount);
        }

        public static void GiveChips(Player player, int amount)
        {
            GiveCurrencyStackSafe(player, ChipPrefabName, amount);
        }

        public static void GiveItemPrefabSafe(Player player, GameObject prefab, int amount)
        {
            if (player == null || prefab == null || amount <= 0) return;
            Inventory inv = player.GetInventory();
            ItemDrop drop = prefab.GetComponent<ItemDrop>();
            int maxStack = (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
                ? Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize)
                : 1;

            int remaining = amount;
            while (remaining > 0)
            {
                int chunk = Mathf.Min(remaining, maxStack);
                bool added = false;
                if (inv != null)
                {
                    if (inv.AddItem(prefab, chunk))
                    {
                        added = true;
                    }
                }

                if (!added)
                {
                    Vector3 dropPos = player.transform.position + player.transform.forward * 0.9f + Vector3.up * 1.1f;
                    GameObject worldObj = UnityEngine.Object.Instantiate(prefab, dropPos, Quaternion.identity);
                    ItemDrop worldDrop = worldObj.GetComponent<ItemDrop>();
                    if (worldDrop != null)
                    {
                        worldDrop.SetStack(chunk);
                    }
                }

                remaining -= chunk;
            }

            if (inv != null)
            {
                NotifyInventoryChanged(inv);
            }
        }

        private static void GiveCurrencyStackSafe(Player player, string prefabName, int amount)
        {
            if (player == null || amount <= 0) return;
            GameObject prefab = ResolveItemPrefab(prefabName);
            if (prefab == null) return;
            GiveItemPrefabSafe(player, prefab, amount);
        }

        private static void NotifyInventoryChanged(Inventory inv)
        {
            if (inv == null || s_invChangedMethod == null) return;
            try
            {
                ParameterInfo[] ps = s_invChangedMethod.GetParameters();
                if (ps.Length == 0)
                {
                    s_invChangedMethod.Invoke(inv, null);
                }
            }
            catch { }
        }

        /// <summary>
        /// Procedural 64x64 Norse Black-Marble & Forged-Gold Casino Chip icon (with glowing Othala rune center).
        /// </summary>
        private static Sprite GenerateCasinoChipSprite(bool highContrastForMapPin)
        {
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = highContrastForMapPin ? "Tex_CasinoMapPin" : "Tex_CasinoChip";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            float cx = (S - 1) * 0.5f;
            float cy = (S - 1) * 0.5f;
            float outerR = highContrastForMapPin ? 28.5f : 27.5f;
            float rimInR = outerR - 6.2f;
            float goldRingR = rimInR - 2.3f;

            Color marbleDark = new Color(0.11f, 0.10f, 0.15f, 1f);
            Color marbleLight = new Color(0.20f, 0.17f, 0.26f, 1f);
            Color crimson = new Color(0.84f, 0.16f, 0.20f, 1f);
            Color goldBright = new Color(1.00f, 0.86f, 0.36f, 1f);
            Color goldDeep = new Color(0.76f, 0.54f, 0.14f, 1f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    if (r > outerR + 1.5f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    float aa = Mathf.Clamp01(outerR + 1.0f - r);
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    // Subtle directional bevel highlight from top-left
                    float lightDot = Mathf.Clamp01((-dx * 0.7f + dy * 0.7f) / outerR * 0.5f + 0.5f);
                    Color c;

                    if (r >= outerR - 1.7f)
                    {
                        // Outer forged gold bezel
                        c = Color.Lerp(goldDeep, goldBright, lightDot);
                    }
                    else if (r >= rimInR)
                    {
                        // 8 alternating casino edge stripes (crimson / dark marble / gold notch)
                        int sector = Mathf.FloorToInt((ang / (Mathf.PI * 2f)) * 16f) % 16;
                        if (sector % 2 == 0)
                        {
                            c = Color.Lerp(crimson * 0.8f, crimson, lightDot);
                        }
                        else
                        {
                            c = Color.Lerp(marbleDark, goldBright, 0.25f + lightDot * 0.25f);
                        }
                    }
                    else if (r >= goldRingR)
                    {
                        // Inner golden dashed ring
                        int dash = Mathf.FloorToInt((ang / (Mathf.PI * 2f)) * 24f) % 2;
                        c = (dash == 0)
                            ? Color.Lerp(goldDeep, goldBright, lightDot)
                            : Color.Lerp(marbleDark, marbleLight, lightDot);
                    }
                    else
                    {
                        // Inner black-marble medallion
                        float swirl = 0.5f + 0.5f * Mathf.Sin(dx * 0.35f + Mathf.Cos(dy * 0.35f) * 1.5f);
                        c = Color.Lerp(marbleDark, marbleLight, swirl * 0.55f + lightDot * 0.35f);
                    }

                    c.a = aa;
                    px[y * S + x] = c;
                }
            }

            // Draw glowing golden Othala / Diamond-Crown Casino Rune in center
            DrawThickLine(px, S, cx, cy + 12f, cx + 9f, cy + 2f, 2.2f, goldBright);
            DrawThickLine(px, S, cx, cy + 12f, cx - 9f, cy + 2f, 2.2f, goldBright);
            DrawThickLine(px, S, cx + 9f, cy + 2f, cx - 7f, cy - 11f, 2.2f, goldBright);
            DrawThickLine(px, S, cx - 9f, cy + 2f, cx + 7f, cy - 11f, 2.2f, goldBright);
            // Center gem dot
            DrawDisc(px, S, cx, cy + 2.2f, 2.6f, new Color(0.35f, 0.96f, 0.68f, 1f));

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 64f);
        }

        private static void DrawThickLine(Color[] px, int S, float x0, float y0, float x1, float y1, float radius, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - radius - 1f));
            int maxX = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - radius - 1f));
            int maxY = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + radius + 1f));

            float vx = x1 - x0;
            float vy = y1 - y0;
            float lenSq = Mathf.Max(0.0001f, vx * vx + vy * vy);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = Mathf.Clamp01(((x - x0) * vx + (y - y0) * vy) / lenSq);
                    float pxProj = x0 + t * vx;
                    float pyProj = y0 + t * vy;
                    float d = Mathf.Sqrt((x - pxProj) * (x - pxProj) + (y - pyProj) * (y - pyProj));
                    if (d <= radius + 0.8f)
                    {
                        float a = Mathf.Clamp01(radius + 0.8f - d);
                        int idx = y * S + x;
                        Color dst = px[idx];
                        px[idx] = Color.Lerp(dst, new Color(col.r, col.g, col.b, dst.a), a);
                    }
                }
            }
        }

        private static void DrawDisc(Color[] px, int S, float cx, float cy, float radius, Color col)
        {
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f)); y <= Mathf.Min(S - 1, Mathf.CeilToInt(cy + radius + 1f)); y++)
            {
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f)); x <= Mathf.Min(S - 1, Mathf.CeilToInt(cx + radius + 1f)); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= radius + 0.8f)
                    {
                        float a = Mathf.Clamp01(radius + 0.8f - d);
                        int idx = y * S + x;
                        Color dst = px[idx];
                        px[idx] = Color.Lerp(dst, new Color(col.r, col.g, col.b, dst.a), a);
                    }
                }
            }
        }

        /// <summary>
        /// Authentic Haldor / Hildir Valheim Map Icon Style:
        /// 128x128 2x2-supersampled 3D-sculpted alabaster-white Pair of Playing Dice (5-3-1 & 6-4-2)
        /// with soft rounded bevels, carved dark-charcoal concave pips, ambient occlusion, and soft drop-shadow.
        /// Paired with PinData.m_doubleSize = true to match Haldor's cauldron icon size & zoom scaling 1:1.
        /// </summary>
        private static Sprite GenerateHaldorStylePlayingDiceMapPinSprite()
        {
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "Tex_CasinoMapPin_DiceHaldor";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            float[,] alphaBuf = new float[S, S];
            float[,] lumBuf = new float[S, S];

            Vector3 camPos = new Vector3(0.14f, 3.35f, -4.60f);
            Vector3 target = new Vector3(0.01f, -0.02f, 0.0f);
            Vector3 fwd = (target - camPos).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right).normalized;
            Vector3 lightDir = new Vector3(-0.38f, 0.80f, -0.46f).normalized;
            Vector3 viewDir = (camPos - target).normalized;
            Vector3 halfVec = (lightDir + viewDir).normalized;

            const float orthoScale = 1.40f;

            // Note: In Unity Texture2D.SetPixels, y = 0 is the BOTTOM row and y = S-1 is the TOP row!
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float aSum = 0f;
                    float lSum = 0f;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = ((x + (sx * 0.5f + 0.25f)) / S * 2f - 1f) * orthoScale;
                            float v = ((y + (sy * 0.5f + 0.25f)) / S * 2f - 1f) * orthoScale;
                            Vector3 ro = camPos + right * u + up * v;

                            float t = 2.0f;
                            bool hit = false;
                            float pip = 0f;
                            float ao = 0f;
                            for (int step = 0; step < 56; step++)
                            {
                                Vector3 p = ro + fwd * t;
                                float d = EvalDicePairSceneSDF(p, out pip, out ao);
                                if (d < 0.0018f)
                                {
                                    hit = true;
                                    break;
                                }
                                t += d;
                                if (t > 9.0f) break;
                            }

                            if (hit)
                            {
                                Vector3 hp = ro + fwd * t;
                                Vector3 n = CalcDiceSceneNormal(hp);
                                float ndl = Mathf.Max(0f, Vector3.Dot(n, lightDir));
                                float rimTop = Mathf.Max(0f, n.y) * 0.16f;
                                float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, halfVec)), 20f) * 0.14f;

                                // Haldor sculpted white alabaster clay ramp (#AEAEAE shadow -> #EBEBEB mid -> #FFFFFF highlight)
                                float lit = 0.66f + ndl * 0.34f + rimTop + spec;
                                lit *= (1f - ao * 0.26f);
                                if (pip > 0.01f)
                                {
                                    float pipShade = 0.14f + 0.08f * ndl;
                                    float blend = Mathf.Min(1f, pip * 1.55f);
                                    lit = Mathf.Lerp(lit, pipShade, blend);
                                }
                                lSum += Mathf.Clamp(lit, 0.10f, 1.0f);
                                aSum += 1f;
                            }
                        }
                    }

                    if (aSum > 0f)
                    {
                        alphaBuf[x, y] = aSum * 0.25f;
                        lumBuf[x, y] = lSum / aSum;
                    }
                }
            }

            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float a = alphaBuf[x, y];
                    float sh = 0f;
                    if (a < 0.99f)
                    {
                        // Soft outer drop-shadow offset slightly down-right (+1px X, -2px Y in Unity bottom-up coords)
                        for (int dy = -2; dy <= 2; dy++)
                        {
                            int sy = Mathf.Clamp(y + 2 + dy, 0, S - 1);
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int sx = Mathf.Clamp(x - 1 + dx, 0, S - 1);
                                sh += alphaBuf[sx, sy];
                            }
                        }
                        sh = Mathf.Min(1f, (sh / 25f) * 1.25f) * 0.50f;
                    }

                    float outA = a + sh * (1f - a);
                    if (outA <= 0.004f)
                    {
                        px[y * S + x] = Color.clear;
                    }
                    else
                    {
                        float lum = (lumBuf[x, y] * a) / outA;
                        px[y * S + x] = new Color(lum, lum, lum, Mathf.Clamp01(outA));
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 128f);
        }

        private static Vector3 CalcDiceSceneNormal(Vector3 p)
        {
            const float e = 0.0025f;
            float dm, ao;
            float dx = EvalDicePairSceneSDF(new Vector3(p.x + e, p.y, p.z), out dm, out ao) -
                       EvalDicePairSceneSDF(new Vector3(p.x - e, p.y, p.z), out dm, out ao);
            float dy = EvalDicePairSceneSDF(new Vector3(p.x, p.y + e, p.z), out dm, out ao) -
                       EvalDicePairSceneSDF(new Vector3(p.x, p.y - e, p.z), out dm, out ao);
            float dz = EvalDicePairSceneSDF(new Vector3(p.x, p.y, p.z + e), out dm, out ao) -
                       EvalDicePairSceneSDF(new Vector3(p.x, p.y, p.z - e), out dm, out ao);
            return new Vector3(dx, dy, dz).normalized;
        }

        private static float EvalDicePairSceneSDF(Vector3 p, out float pipFactor, out float seamAO)
        {
            // Die 1: foreground lower-left die (shows 5 on top, 3 front-right, 1 ace front-left)
            Vector3 q1 = RotateYDeg(p - new Vector3(-0.44f, -0.26f, -0.34f), 38f);
            float pip1;
            float d1 = EvalSingleRoundedDieSDF(q1, true, out pip1);

            // Die 2: slightly tilted upper-right companion die (shows 6 on top, 4 front-left, 2 front-right)
            Vector3 q2 = (p - new Vector3(0.45f, 0.22f, 0.32f)) * 1.04f;
            q2 = RotateXDeg(RotateZDeg(RotateYDeg(q2, -25f), -11f), 9f);
            float pip2;
            float d2 = EvalSingleRoundedDieSDF(q2, false, out pip2);

            seamAO = Mathf.Exp(-Mathf.Max(0f, Mathf.Max(d1, d2)) * 9.5f);
            if (d1 < d2)
            {
                pipFactor = pip1;
                return d1;
            }
            pipFactor = pip2;
            return d2;
        }

        private static float EvalSingleRoundedDieSDF(Vector3 lp, bool firstDie, out float pipDepth)
        {
            const float B = 0.42f;
            const float R = 0.125f;
            const float surf = B + R; // 0.545f
            float qx = Mathf.Abs(lp.x) - B;
            float qy = Mathf.Abs(lp.y) - B;
            float qz = Mathf.Abs(lp.z) - B;
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            float oz = Mathf.Max(qz, 0f);
            float dBox = Mathf.Sqrt(ox * ox + oy * oy + oz * oz) + Mathf.Min(Mathf.Max(qx, Mathf.Max(qy, qz)), 0f) - R;

            pipDepth = 0f;
            if (dBox > 0.16f) return dBox;

            const float sp = 0.245f;
            const float pipR = 0.105f;
            float minPip = 99f;

            if (firstDie)
            {
                // Top (+Y): 5 pips
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, 0f, surf, 0f, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, surf, -sp, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp, surf, -sp, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, surf,  sp, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp, surf,  sp, pipR));

                // Front-Right (-Z): 3 diagonal pips
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, -sp, -surf, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  0f,  0f, -surf, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp,  sp, -surf, pipR));

                // Front-Left (-X): 1 prominent ace pip
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -surf, 0f, 0f, pipR * 1.18f));
            }
            else
            {
                // Top (+Y): 6 pips (2 rows of 3)
                float pr6 = pipR * 0.96f;
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, surf, -sp, pr6));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, surf,  0f, pr6));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp, surf,  sp, pr6));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp, surf, -sp, pr6));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp, surf,  0f, pr6));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp, surf,  sp, pr6));

                // Front-Left (-Z): 4 corner pips
                float sp4 = sp * 0.90f;
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp4, -sp4, -surf, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp4, -sp4, -surf, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, -sp4,  sp4, -surf, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp,  sp4,  sp4, -surf, pipR));

                // Front-Right (+X): 2 diagonal pips
                float sp2 = sp * 0.85f;
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, surf, -sp2, -sp2, pipR));
                minPip = Mathf.Min(minPip, DicePipSphereSDF(lp, surf,  sp2,  sp2, pipR));
            }

            if (minPip < 0f)
            {
                pipDepth = Mathf.Min(1f, -minPip / (pipR * 0.50f));
            }
            return Mathf.Max(dBox, -(minPip + 0.028f));
        }

        private static float DicePipSphereSDF(Vector3 p, float cx, float cy, float cz, float r)
        {
            float dx = p.x - cx;
            float dy = p.y - cy;
            float dz = p.z - cz;
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz) - r;
        }

        private static Vector3 RotateYDeg(Vector3 p, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            return new Vector3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
        }

        private static Vector3 RotateXDeg(Vector3 p, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            return new Vector3(p.x, p.y * c - p.z * s, p.y * s + p.z * c);
        }

        private static Vector3 RotateZDeg(Vector3 p, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            return new Vector3(p.x * c - p.y * s, p.x * s + p.y * c, p.z);
        }
    }

    [HarmonyPatch(typeof(ItemDrop.ItemData), "GetTooltip", new Type[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool) })]
    public static class Patch_ItemData_GetTooltip_CasinoChip
    {
        public static void Postfix(ItemDrop.ItemData item, ref string __result)
        {
            if (!CasinoModule.IsActive || item == null || item.m_shared == null || string.IsNullOrEmpty(__result)) return;
            if (string.Equals(item.m_shared.m_name, "$cas_item_chip", StringComparison.Ordinal))
            {
                int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
                __result = __result.Replace("{0}", rate.ToString());
            }
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "Awake")]
    public static class Patch_ObjectDB_Awake_CurrencyStack999999
    {
        [HarmonyPriority(Priority.First)]
        public static void Postfix()
        {
            if (!CasinoModule.IsActive) return;
            CasinoChipSystem.EnforceCurrencyMaxStackSizes();
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB")]
    public static class Patch_ObjectDB_CopyOtherDB_CurrencyStack999999
    {
        [HarmonyPriority(Priority.First)]
        public static void Postfix()
        {
            if (!CasinoModule.IsActive) return;
            CasinoChipSystem.EnforceCurrencyMaxStackSizes();
        }
    }

    /// <summary>
    /// Valheim 1.0+ serializes ItemData.m_stack as UInt16 ((ushort)m_stack, max 65,535) in ItemData.Save(ZPackage),
    /// causing any stack > 65,535 to wrap modulo 65,536 on relog/save!
    /// We preserve the exact 32-bit stack inside ItemData.m_customData["potf_s32"] during Save(ZPackage)
    /// (writing 65,000 into the UInt16 slot for binary compatibility) and restore it immediately on ItemData.Load.
    /// </summary>
    [HarmonyPatch(typeof(ItemDrop.ItemData), "Save", new Type[] { typeof(ZPackage) })]
    public static class Patch_ItemData_Save_LargeStack32
    {
        private const int SafeUshortCap = 65000;

        [HarmonyPriority(Priority.First)]
        public static void Prefix(ItemDrop.ItemData __instance, out int __state)
        {
            __state = 0;
            if (__instance == null) return;
            __state = __instance.m_stack;

            if (__state > SafeUshortCap)
            {
                if (__instance.m_customData == null)
                {
                    __instance.m_customData = new Dictionary<string, string>();
                }
                __instance.m_customData[CasinoChipSystem.LargeStackMetaKey] = __state.ToString(CultureInfo.InvariantCulture);
                __instance.m_stack = SafeUshortCap;
            }
            else if (__instance.m_customData != null && __instance.m_customData.ContainsKey(CasinoChipSystem.LargeStackMetaKey))
            {
                __instance.m_customData.Remove(CasinoChipSystem.LargeStackMetaKey);
            }
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(ItemDrop.ItemData __instance, int __state)
        {
            if (__instance == null || __state <= SafeUshortCap) return;
            __instance.m_stack = __state;
            if (__instance.m_customData != null)
            {
                __instance.m_customData.Remove(CasinoChipSystem.LargeStackMetaKey);
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_ItemData_Load_LargeStack32
    {
        public static MethodBase TargetMethod()
        {
            MethodInfo[] methods = typeof(ItemDrop.ItemData).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                if (string.Equals(methods[i].Name, "Load", StringComparison.Ordinal) && methods[i].GetParameters().Length == 3)
                {
                    return methods[i];
                }
            }
            return null;
        }

        [HarmonyPriority(Priority.First)]
        public static void Postfix(ItemDrop.ItemData itemData)
        {
            if (itemData == null || itemData.m_customData == null) return;
            string rawStack;
            if (itemData.m_customData.TryGetValue(CasinoChipSystem.LargeStackMetaKey, out rawStack))
            {
                itemData.m_customData.Remove(CasinoChipSystem.LargeStackMetaKey);
                int fullStack;
                if (int.TryParse(rawStack, NumberStyles.Integer, CultureInfo.InvariantCulture, out fullStack) && fullStack > 0)
                {
                    CasinoChipSystem.EnforceCurrencyMaxStackSizes();
                    itemData.m_stack = fullStack;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Inventory), "Load", new Type[] { typeof(ZPackage), typeof(bool) })]
    public static class Patch_Inventory_Load2_CurrencyStack999999
    {
        public static void Postfix(Inventory __instance)
        {
            Patch_Inventory_Load_CurrencyStack999999.Apply(__instance);
        }
    }

    [HarmonyPatch(typeof(Inventory), "Load", new Type[] { typeof(ZPackage) })]
    public static class Patch_Inventory_Load_CurrencyStack999999
    {
        public static void Postfix(Inventory __instance)
        {
            Apply(__instance);
        }

        public static void Apply(Inventory inv)
        {
            if (!CasinoModule.IsActive || inv == null) return;
            var list = inv.GetAllItems();
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                ItemDrop.ItemData it = list[i];
                if (it != null && it.m_shared != null &&
                    (string.Equals(it.m_shared.m_name, "$item_coins", StringComparison.Ordinal) ||
                     string.Equals(it.m_shared.m_name, "$cas_item_chip", StringComparison.Ordinal)))
                {
                    it.m_shared.m_maxStackSize = CasinoChipSystem.MaxCurrencyStackSize;
                    it.m_shared.m_weight = 0f;
                }
            }
        }
    }
}
