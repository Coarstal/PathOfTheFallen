using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;

namespace WeaponAttributesMod
{
    /// <summary>
    /// Implements 16 Blessed Idols (10% drop from Hunt Champions by biome; on failure at Forge of Potential, saves item and resets quality to 1)
    /// and 16 Idols of Destruction (25% drop from Main Biome Bosses; on failure at Forge of Potential, neither breaks item nor reduces quality).
    /// Preserves 100% of the inner vanilla Valheim 1.0 Idol artwork while adding only an outer golden-yellow or crimson-destructive outline.
    /// </summary>
    public static class SacredIdolsSystem
    {
        public const int TierCount = 8; // 0 = Wooden .. 7 = Bloodgold
        public const int MaxWeaponSacredIdolQuality = 15;
        public const int MaxWeaponForgeQuality = 16;
        public const int MaxArmorSacredIdolQuality = 11;
        public const int MaxArmorForgeQuality = 12;
        public const float DestructionIdolUpgradeChance = 0.30f;

        // Backwards-compatible aliases for weapon ceiling
        public const int MaxSacredIdolQuality = 15;
        public const int MaxForgeOfPotentialQuality = 16;
        public const string BlessedPrefix = "Blessed";
        public const string DestructionPrefix = "Destruction";
        public const string CustomRecipeBlessedPrefix = "Recipe_PotF_IdolBlessed__";
        public const string CustomRecipeDestrPrefix = "Recipe_PotF_IdolDestr__";

        private static readonly MethodInfo s_playerUpdateModifiersMethod = typeof(Player).GetMethod("UpdateModifiers", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static bool IsArmorSpeedPiece(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            ItemDrop.ItemData.ItemType t = item.m_shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.Helmet ||
                   t == ItemDrop.ItemData.ItemType.Chest ||
                   t == ItemDrop.ItemData.ItemType.Legs ||
                   t == ItemDrop.ItemData.ItemType.Shoulder;
        }

        public static bool IsShieldItem(ItemDrop.ItemData item)
        {
            return item != null && item.m_shared != null && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
        }

        public static bool IsArmorOrShieldItem(ItemDrop.ItemData item)
        {
            return IsArmorSpeedPiece(item) || IsShieldItem(item);
        }

        public static int GetMaxForgeQuality(ItemDrop.ItemData item)
        {
            if (FinalMod.Pirates.ZakenEarringItems.IsZakenEarring(item)) return FinalMod.Pirates.ZakenEarringStats.MaxForgeQuality;
            return IsArmorOrShieldItem(item) ? MaxArmorForgeQuality : MaxWeaponForgeQuality;
        }

        public static int GetMaxSacredIdolQuality(ItemDrop.ItemData item)
        {
            if (FinalMod.Pirates.ZakenEarringItems.IsZakenEarring(item)) return FinalMod.Pirates.ZakenEarringStats.MaxSacredIdolQuality;
            return IsArmorOrShieldItem(item) ? MaxArmorSacredIdolQuality : MaxWeaponSacredIdolQuality;
        }

        public static bool HasPlus16WeaponSpeedBonus(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null || item.m_quality < MaxWeaponForgeQuality) return false;
            return WeaponAttributesPlugin.IsWeapon(item) ||
                   item.m_shared.m_skillType == Skills.SkillType.ElementalMagic ||
                   item.m_shared.m_skillType == Skills.SkillType.BloodMagic;
        }

        public static void RefreshPlayerEquipmentModifiers(Player player)
        {
            if (player == null || s_playerUpdateModifiersMethod == null) return;
            try
            {
                s_playerUpdateModifiersMethod.Invoke(player, null);
            }
            catch (Exception) { }
        }

        public static ConfigEntry<float> ChampionBlessedIdolDropChance;
        public static ConfigEntry<float> BossDestructionIdolDropChance;
        public static ConfigEntry<float> Star1MonsterIdolDropChance;
        public static ConfigEntry<float> Star2MonsterIdolDropChance;
        public static ConfigEntry<bool> CursedDungeonGuaranteedBlessedIdol;

        private static bool s_prefabsRegistered;
        private static readonly Dictionary<string, string> s_vanillaToBlessedPrefab = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_vanillaToDestrPrefab = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> s_generatedIcons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Recipe> s_customUpgraderRecipes = new Dictionary<string, Recipe>(StringComparer.Ordinal);

        private static MethodInfo s_addRecipeToListMethod;
        private static FieldInfo s_availableRecipesField = typeof(InventoryGui).GetField("m_availableRecipes", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_recipeListBaseSizeField = typeof(InventoryGui).GetField("m_recipeListBaseSize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_craftTimerField = typeof(InventoryGui).GetField("m_craftTimer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_craftRecipeField = typeof(InventoryGui).GetField("m_craftRecipe", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_craftUpgradeItemField = typeof(InventoryGui).GetField("m_craftUpgradeItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_multiCraftingField = typeof(InventoryGui).GetField("m_multiCrafting", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static FieldInfo s_touchMultiCraftingField = typeof(InventoryGui).GetField("m_touchMultiCrafting", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static MethodInfo s_invChangedMethod = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void BindConfigs(ConfigFile config)
        {
            ConfigurationManagerAttributes adminAttr = new ConfigurationManagerAttributes { IsAdminOnly = true };
            ChampionBlessedIdolDropChance = config.Bind(
                "02. Weapon Attributes",
                "ChampionBlessedIdolDropChance",
                10f,
                new ConfigDescription("Percentage chance (0-100%) for a slain Hunt Champion to drop a Blessed Idol (Battle or Protection) matching its biome tier (default 10%).", null, adminAttr));
            BossDestructionIdolDropChance = config.Bind(
                "02. Weapon Attributes",
                "BossDestructionIdolDropChance",
                25f,
                new ConfigDescription("Percentage chance (0-100%) for a slain Main Biome Boss to drop an Idol of Destruction (Battle or Protection) matching its biome tier (default 25%).", null, adminAttr));
            Star1MonsterIdolDropChance = config.Bind(
                "02. Weapon Attributes",
                "Star1MonsterIdolDropChance",
                3f,
                new ConfigDescription("Percentage chance (0-100%) for a slain 1-star (Level 2) hostile monster to drop a regular regional Upgrade Idol (Battle or Protection) matching its biome tier (default 3%).", null, adminAttr));
            Star2MonsterIdolDropChance = config.Bind(
                "02. Weapon Attributes",
                "Star2MonsterIdolDropChance",
                8f,
                new ConfigDescription("Percentage chance (0-100%) for a slain 2-star+ (Level 3+) hostile monster to drop a regular regional Upgrade Idol (Battle or Protection) matching its biome tier (default 8%).", null, adminAttr));
            CursedDungeonGuaranteedBlessedIdol = config.Bind(
                "02. Weapon Attributes",
                "CursedDungeonGuaranteedBlessedIdol",
                true,
                new ConfigDescription("Guarantee 1x regional Blessed Idol (Battle or Protection) drop upon slaying the Warden Champion to cleanse a Sealed Cursed Dungeon (default true).", null, adminAttr));
        }

        public static void Init()
        {
            BuildPrefabLookupMaps();
            PrefabManager.OnVanillaPrefabsAvailable += RegisterAllIdolPrefabs;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterAllIdolPrefabs;
            s_prefabsRegistered = false;
            s_customUpgraderRecipes.Clear();
        }

        private static void BuildPrefabLookupMaps()
        {
            s_vanillaToBlessedPrefab.Clear();
            s_vanillaToDestrPrefab.Clear();
            for (int tier = 0; tier < TierCount; tier++)
            {
                string vanW = string.Format("Upgrader{0}Weapon", tier);
                string vanA = string.Format("Upgrader{0}Armor", tier);
                s_vanillaToBlessedPrefab[vanW] = BlessedPrefix + vanW;
                s_vanillaToBlessedPrefab[vanA] = BlessedPrefix + vanA;
                s_vanillaToDestrPrefab[vanW] = DestructionPrefix + vanW;
                s_vanillaToDestrPrefab[vanA] = DestructionPrefix + vanA;
            }
        }

        public static bool IsBlessedIdolRecipe(Recipe recipe)
        {
            return recipe != null && recipe.name != null && recipe.name.StartsWith(CustomRecipeBlessedPrefix, StringComparison.Ordinal);
        }

        public static bool IsDestructionIdolRecipe(Recipe recipe)
        {
            return recipe != null && recipe.name != null && recipe.name.StartsWith(CustomRecipeDestrPrefix, StringComparison.Ordinal);
        }

        public static bool IsCustomIdolRecipe(Recipe recipe)
        {
            return IsBlessedIdolRecipe(recipe) || IsDestructionIdolRecipe(recipe);
        }

        public static int GetTierForBiome(Heightmap.Biome biome)
        {
            switch (biome)
            {
                case Heightmap.Biome.Meadows: return 0;
                case Heightmap.Biome.BlackForest: return 1;
                case Heightmap.Biome.Swamp: return 2;
                case Heightmap.Biome.Mountain: return 3;
                case Heightmap.Biome.Plains:
                case Heightmap.Biome.Ocean: return 4;
                case Heightmap.Biome.Mistlands: return 5;
                case Heightmap.Biome.AshLands: return 6;
                case Heightmap.Biome.DeepNorth: return 7;
                default: return 1;
            }
        }

        /// <summary>
        /// Returns 0..7 if `boss` is one of the 8 Main Biome Bosses (excluding Hildir quest mini-bosses and intermediate FrozenKing phases), or -1 otherwise.
        /// </summary>
        public static int GetMainBossTier(Character boss)
        {
            if (boss == null || boss.IsPlayer()) return -1;
            string clean = Utils.GetPrefabName(boss.gameObject);
            if (string.IsNullOrEmpty(clean)) return -1;
            string low = clean.Trim().ToLowerInvariant();

            // Never treat Hildir mini-bosses as main Forsaken Bosses
            if (low.Contains("hildir") || low.Contains("goblinbrutebros"))
            {
                return -1;
            }

            if (low == "eikthyr") return 0;
            if (low == "gd_king") return 1;
            if (low == "bonemass") return 2;
            if (low == "dragon") return 3;
            if (low == "goblinking") return 4;
            if (low == "seekerqueen") return 5;
            if (low == "fader") return 6;

            // Deep North 8th Boss (FrozenKing final phase drops loot via CharacterDrop)
            if (low.StartsWith("frozenking", StringComparison.Ordinal) || (boss.IsBoss() && WorldGenerator.instance != null && WorldGenerator.instance.GetBiome(boss.transform.position) == Heightmap.Biome.DeepNorth))
            {
                CharacterDrop cd = boss.GetComponent<CharacterDrop>();
                if (low == "frozenking_p3" || (cd != null && cd.m_drops != null && cd.m_drops.Count > 0))
                {
                    return 7;
                }
                return -1;
            }

            return -1;
        }

        public static GameObject ResolveIdolPrefab(bool isDestruction, int tier, bool isWeapon)
        {
            int clamped = Mathf.Clamp(tier, 0, TierCount - 1);
            string suffix = isWeapon ? "Weapon" : "Armor";
            string prefabName = string.Format("{0}Upgrader{1}{2}", isDestruction ? DestructionPrefix : BlessedPrefix, clamped, suffix);

            GameObject go = null;
            if (ZNetScene.instance != null)
            {
                go = ZNetScene.instance.GetPrefab(prefabName);
            }
            if (go == null && ObjectDB.instance != null)
            {
                go = ObjectDB.instance.GetItemPrefab(prefabName);
            }
            if (go == null && PrefabManager.Instance != null)
            {
                go = PrefabManager.Instance.GetPrefab(prefabName);
            }
            return go;
        }

        public static GameObject ResolveVanillaIdolPrefab(int tier, bool isWeapon)
        {
            int clamped = Mathf.Clamp(tier, 0, TierCount - 1);
            string prefabName = string.Format("Upgrader{0}{1}", clamped, isWeapon ? "Weapon" : "Armor");

            GameObject go = null;
            if (ZNetScene.instance != null)
            {
                go = ZNetScene.instance.GetPrefab(prefabName);
            }
            if (go == null && ObjectDB.instance != null)
            {
                go = ObjectDB.instance.GetItemPrefab(prefabName);
            }
            if (go == null && PrefabManager.Instance != null)
            {
                go = PrefabManager.Instance.GetPrefab(prefabName);
            }
            return go;
        }

        public static void TryDropChampionBlessedIdol(Character champion, Heightmap.Biome biome, Vector3 dropCenter)
        {
            if (!WeaponAttributesPlugin.IsActive || champion == null) return;

            // Sealed Cursed Dungeon Wardens already drop a guaranteed 1x Blessed Idol in DropGuaranteedCursedDungeonBlessedIdol!
            if (CursedDungeonGuaranteedBlessedIdol == null || CursedDungeonGuaranteedBlessedIdol.Value)
            {
                ZNetView nv = champion.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid() && nv.GetZDO() != null &&
                    nv.GetZDO().GetBool(CoarstalsEnemyOverhaul.ChampionSystem.ZdoIsDungeonWarden, false))
                {
                    return;
                }
            }

            float chancePct = ChampionBlessedIdolDropChance != null ? Mathf.Clamp(ChampionBlessedIdolDropChance.Value, 0f, 100f) : 10f;
            if (CoarstalsRPClasses.RPBeggarEvolutionCombat.HasNearbyBeggarWithNode(
                champion.transform.position, 35f, CoarstalsRPClasses.RPClassEvolutionManager.NodeB2))
            {
                chancePct = Mathf.Min(100f, chancePct * 1.35f);
            }
            if (chancePct <= 0f || UnityEngine.Random.Range(0f, 100f) >= chancePct)
            {
                return;
            }

            int tier = GetTierForBiome(biome);
            bool isWeapon = (UnityEngine.Random.value < 0.5f);
            GameObject idolPrefab = ResolveIdolPrefab(false, tier, isWeapon);
            if (idolPrefab != null)
            {
                SpawnWorldIdolDrop(idolPrefab, dropCenter);
            }
        }

        public static void DropGuaranteedCursedDungeonBlessedIdol(Character warden, Heightmap.Biome biome)
        {
            if (!WeaponAttributesPlugin.IsActive || warden == null) return;
            if (CursedDungeonGuaranteedBlessedIdol != null && !CursedDungeonGuaranteedBlessedIdol.Value) return;

            int tier = GetTierForBiome(biome);
            bool isWeapon = (UnityEngine.Random.value < 0.5f);
            GameObject idolPrefab = ResolveIdolPrefab(false, tier, isWeapon);
            if (idolPrefab != null)
            {
                Vector3 dropCenter = warden.GetCenterPoint() + Vector3.up * 0.40f;
                SpawnWorldIdolDrop(idolPrefab, dropCenter);
            }
        }

        public static void TryDropStarredMonsterRegularIdol(Character creature)
        {
            if (!WeaponAttributesPlugin.IsActive || creature == null) return;
            int level = creature.GetLevel();
            if (level < 2) return; // Level 1 = 0★, Level 2 = 1★, Level 3+ = 2★+
            if (!CoarstalsEnemyOverhaul.ChampionSystem.IsEligibleHuntSpecies(creature)) return;

            float chancePct = (level >= 3)
                ? (Star2MonsterIdolDropChance != null ? Mathf.Clamp(Star2MonsterIdolDropChance.Value, 0f, 100f) : 8f)
                : (Star1MonsterIdolDropChance != null ? Mathf.Clamp(Star1MonsterIdolDropChance.Value, 0f, 100f) : 3f);

            if (CoarstalsRPClasses.RPBeggarEvolutionCombat.HasNearbyBeggarWithNode(
                creature.transform.position, 35f, CoarstalsRPClasses.RPClassEvolutionManager.NodeB2))
            {
                chancePct = Mathf.Min(100f, chancePct * 1.35f);
            }

            if (chancePct <= 0f || UnityEngine.Random.Range(0f, 100f) >= chancePct)
            {
                return;
            }

            Vector3 pos = creature.transform.position;
            Heightmap.Biome biome = WorldGenerator.instance != null
                ? WorldGenerator.instance.GetBiome(new Vector3(pos.x, 0f, pos.z))
                : Heightmap.Biome.Meadows;

            int tier = GetTierForBiome(biome);
            bool isWeapon = (UnityEngine.Random.value < 0.5f);
            GameObject vanillaIdol = ResolveVanillaIdolPrefab(tier, isWeapon);
            if (vanillaIdol != null)
            {
                Vector3 dropCenter = creature.GetCenterPoint() + Vector3.up * 0.35f;
                SpawnWorldIdolDrop(vanillaIdol, dropCenter);
            }
        }

        public static void TryDropBossDestructionIdol(Character boss)
        {
            if (!WeaponAttributesPlugin.IsActive || boss == null) return;
            int tier = GetMainBossTier(boss);
            if (tier < 0) return;

            float chancePct = BossDestructionIdolDropChance != null ? Mathf.Clamp(BossDestructionIdolDropChance.Value, 0f, 100f) : 25f;
            if (chancePct <= 0f || UnityEngine.Random.Range(0f, 100f) >= chancePct)
            {
                return;
            }

            bool isWeapon = (UnityEngine.Random.value < 0.5f);
            GameObject idolPrefab = ResolveIdolPrefab(true, tier, isWeapon);
            if (idolPrefab != null)
            {
                Vector3 dropCenter = boss.GetCenterPoint() + Vector3.up * 0.5f;
                SpawnWorldIdolDrop(idolPrefab, dropCenter);
            }
        }

        private static void SpawnWorldIdolDrop(GameObject itemPrefab, Vector3 center)
        {
            if (itemPrefab == null) return;
            Vector2 rnd = UnityEngine.Random.insideUnitCircle * 0.65f;
            Vector3 pos = center + new Vector3(rnd.x, 0.30f, rnd.y);
            GameObject dropped = UnityEngine.Object.Instantiate(itemPrefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            ItemDrop id = dropped.GetComponent<ItemDrop>();
            if (id != null)
            {
                id.SetStack(1);
            }
            Rigidbody rb = dropped.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = new Vector3(rnd.x * 2.2f, 4.2f, rnd.y * 2.2f);
            }
        }

        private static void RegisterAllIdolPrefabs()
        {
            if (!WeaponAttributesPlugin.IsActive) return;
            try
            {
                if (s_prefabsRegistered && PrefabManager.Instance.GetPrefab("BlessedUpgrader0Weapon") != null)
                {
                    SyncAllCustomIdolsWithDonors();
                    return;
                }

                BuildPrefabLookupMaps();

                for (int tier = 0; tier < TierCount; tier++)
                {
                    RegisterIdolPairForVanilla(tier, true);
                    RegisterIdolPairForVanilla(tier, false);
                }

                s_prefabsRegistered = true;
                SyncAllCustomIdolsWithDonors();
            }
            catch (Exception ex)
            {
                Debug.LogError("[WeaponAttributes] Failed registering Blessed & Destruction Idols: " + ex);
            }
        }

        private static void RegisterIdolPairForVanilla(int tier, bool isWeapon)
        {
            string catSuffix = isWeapon ? "Weapon" : "Armor";
            string vanillaPrefabName = string.Format("Upgrader{0}{1}", tier, catSuffix);

            string donorToClone = vanillaPrefabName;
            if (PrefabManager.Instance.GetPrefab(donorToClone) == null)
            {
                donorToClone = "Ruby";
                if (PrefabManager.Instance.GetPrefab(donorToClone) == null) return;
            }

            RegisterSingleCustomIdol(
                string.Format("{0}Upgrader{1}{2}", BlessedPrefix, tier, catSuffix),
                donorToClone,
                vanillaPrefabName,
                tier,
                isWeapon,
                false);

            RegisterSingleCustomIdol(
                string.Format("{0}Upgrader{1}{2}", DestructionPrefix, tier, catSuffix),
                donorToClone,
                vanillaPrefabName,
                tier,
                isWeapon,
                true);
        }

        private static void RegisterSingleCustomIdol(
            string newPrefabName,
            string donorToClone,
            string vanillaIdolName,
            int tier,
            bool isWeapon,
            bool isDestruction)
        {
            if (PrefabManager.Instance.GetPrefab(newPrefabName) != null) return;

            GameObject cloned = PrefabManager.Instance.CreateClonedPrefab(newPrefabName, donorToClone);
            if (cloned == null) return;

            string nameTok = string.Format(
                isDestruction ? "$wa_idol_destr_t{0}_{1}" : "$wa_idol_blessed_t{0}_{1}",
                tier,
                isWeapon ? "weapon" : "armor");
            string descTok = isDestruction ? "$wa_idol_destr_desc" : "$wa_idol_blessed_desc";

            // Subtle sacred golden or crimson world-drop point light (without altering the vanilla 3D idol mesh/materials!)
            Transform existingGlow = cloned.transform.Find("CustomIdolAuraLight");
            if (existingGlow == null)
            {
                GameObject lGo = new GameObject("CustomIdolAuraLight");
                lGo.transform.SetParent(cloned.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                Light pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = isDestruction ? new Color(1.0f, 0.20f, 0.22f, 1f) : new Color(1.0f, 0.84f, 0.32f, 1f);
                pt.range = 1.8f;
                pt.intensity = 0.85f;
                pt.shadows = LightShadows.None;
            }

            Sprite outlinedIcon = null;
            GameObject vanObj = PrefabManager.Instance.GetPrefab(vanillaIdolName);
            ItemDrop vanDrop = vanObj != null ? vanObj.GetComponent<ItemDrop>() : null;
            if (vanDrop != null && vanDrop.m_itemData != null && vanDrop.m_itemData.m_shared != null)
            {
                Sprite baseSp = vanDrop.m_itemData.GetIcon();
                if (baseSp != null)
                {
                    outlinedIcon = GetOrCreateOutlinedSprite(newPrefabName, baseSp, isDestruction);
                }
            }

            ItemDrop drop = cloned.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                drop.m_itemData.m_dropPrefab = cloned;
                ItemDrop.ItemData.SharedData sh = drop.m_itemData.m_shared;
                sh.m_name = nameTok;
                sh.m_description = descTok;
                sh.m_itemType = ItemDrop.ItemData.ItemType.Material;
                sh.m_maxStackSize = 20;
                sh.m_teleportable = true;
                sh.m_breakChance = 0f;
                if (vanDrop != null && vanDrop.m_itemData != null && vanDrop.m_itemData.m_shared != null)
                {
                    sh.m_upgradeChance = isDestruction ? DestructionIdolUpgradeChance : vanDrop.m_itemData.m_shared.m_upgradeChance;
                    sh.m_successUpgradeSteps = vanDrop.m_itemData.m_shared.m_successUpgradeSteps;
                    sh.m_weight = vanDrop.m_itemData.m_shared.m_weight;
                }
                if (outlinedIcon != null)
                {
                    sh.m_icons = new Sprite[] { outlinedIcon };
                }
            }

            ItemConfig cfg = new ItemConfig();
            cfg.Name = nameTok;
            cfg.Description = descTok;
            cfg.Enabled = false; // Dropped by Champions (10%) and Main Bosses (25%)
            if (outlinedIcon != null)
            {
                cfg.Icons = new Sprite[] { outlinedIcon };
            }
            ItemManager.Instance.AddItem(new CustomItem(cloned, false, cfg));
        }

        public static void SyncAllCustomIdolsWithDonors()
        {
            if (ObjectDB.instance == null) return;
            for (int tier = 0; tier < TierCount; tier++)
            {
                SyncSinglePair(tier, true);
                SyncSinglePair(tier, false);
            }
        }

        private static void SyncSinglePair(int tier, bool isWeapon)
        {
            string catSuffix = isWeapon ? "Weapon" : "Armor";
            string vanName = string.Format("Upgrader{0}{1}", tier, catSuffix);
            GameObject vanGo = ObjectDB.instance.GetItemPrefab(vanName);
            if (vanGo == null && PrefabManager.Instance != null) vanGo = PrefabManager.Instance.GetPrefab(vanName);
            if (vanGo == null) return;

            ItemDrop vanDrop = vanGo.GetComponent<ItemDrop>();
            if (vanDrop == null || vanDrop.m_itemData == null || vanDrop.m_itemData.m_shared == null) return;
            Sprite baseIcon = vanDrop.m_itemData.GetIcon();

            string blessedName = BlessedPrefix + vanName;
            string destrName = DestructionPrefix + vanName;
            SyncCustomIdolFromDonor(blessedName, vanDrop.m_itemData.m_shared, baseIcon, false);
            SyncCustomIdolFromDonor(destrName, vanDrop.m_itemData.m_shared, baseIcon, true);
        }

        private static void SyncCustomIdolFromDonor(string customPrefabName, ItemDrop.ItemData.SharedData donorShared, Sprite donorIcon, bool isDestruction)
        {
            GameObject go = ObjectDB.instance.GetItemPrefab(customPrefabName);
            if (go == null && PrefabManager.Instance != null) go = PrefabManager.Instance.GetPrefab(customPrefabName);
            if (go == null) return;

            ItemDrop id = go.GetComponent<ItemDrop>();
            if (id == null || id.m_itemData == null || id.m_itemData.m_shared == null) return;

            ItemDrop.ItemData.SharedData sh = id.m_itemData.m_shared;
            sh.m_upgradeChance = isDestruction ? DestructionIdolUpgradeChance : donorShared.m_upgradeChance;
            sh.m_successUpgradeSteps = donorShared.m_successUpgradeSteps;
            sh.m_weight = donorShared.m_weight;
            sh.m_breakChance = 0f;

            if (donorIcon != null)
            {
                Sprite outlined = GetOrCreateOutlinedSprite(customPrefabName, donorIcon, isDestruction);
                if (outlined != null)
                {
                    sh.m_icons = new Sprite[] { outlined };
                }
            }
        }

        /// <summary>
        /// Reads the exact vanilla Idol sprite via RenderTexture (compatible with GPU-compressed non-readable textures & atlases),
        /// keeps 100% of the inner vanilla Idol pixels completely untouched, and adds ONLY the outer yellow or crimson-destructive outline!
        /// </summary>
        private static Sprite GetOrCreateOutlinedSprite(string cacheKey, Sprite baseSprite, bool isDestruction)
        {
            Sprite cached;
            if (s_generatedIcons.TryGetValue(cacheKey, out cached) && cached != null)
            {
                return cached;
            }

            if (baseSprite == null || baseSprite.texture == null) return baseSprite;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return baseSprite;
            }

            try
            {
                Texture2D srcTex = baseSprite.texture;
                Rect texRect = baseSprite.textureRect;
                int rx = Mathf.Clamp(Mathf.RoundToInt(texRect.x), 0, srcTex.width - 1);
                int ry = Mathf.Clamp(Mathf.RoundToInt(texRect.y), 0, srcTex.height - 1);
                int rw = Mathf.Clamp(Mathf.RoundToInt(texRect.width), 1, srcTex.width - rx);
                int rh = Mathf.Clamp(Mathf.RoundToInt(texRect.height), 1, srcTex.height - ry);

                RenderTexture rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                RenderTexture prev = RenderTexture.active;
                Graphics.Blit(srcTex, rt);
                RenderTexture.active = rt;

                Texture2D readable = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
                // In Unity ReadPixels, (0,0) depends on UV orientation; reading full atlas or flipped rect:
                // Graphics.Blit flips Y on Direct3D if not reading full texture, so read full texture once or test Y:
                Texture2D fullRead = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
                fullRead.ReadPixels(new Rect(0f, 0f, srcTex.width, srcTex.height), 0, 0);
                fullRead.Apply();

                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(readable);

                Color[] srcBlock = fullRead.GetPixels(rx, ry, rw, rh);
                UnityEngine.Object.Destroy(fullRead);

                int pad = 6;
                int W = rw + pad * 2;
                int H = rh + pad * 2;
                Color[] padded = new Color[W * H];
                bool[] solidMask = new bool[W * H];

                for (int y = 0; y < rh; y++)
                {
                    for (int x = 0; x < rw; x++)
                    {
                        Color c = srcBlock[y * rw + x];
                        int idx = (y + pad) * W + (x + pad);
                        padded[idx] = c;
                        if (c.a > 0.35f)
                        {
                            solidMask[idx] = true;
                        }
                    }
                }

                Color[] outPx = new Color[W * H];
                float cx = W * 0.5f;
                float cy = H * 0.5f;
                int searchR = 9;

                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        int idx = y * W + x;
                        Color src = padded[idx];

                        // Keep 100% of the vanilla idol's own pixels untouched!
                        if (src.a > 0.12f)
                        {
                            outPx[idx] = src;
                            continue;
                        }

                        float minD = 99f;
                        int yMin = Mathf.Max(0, y - searchR);
                        int yMax = Mathf.Min(H - 1, y + searchR);
                        int xMin = Mathf.Max(0, x - searchR);
                        int xMax = Mathf.Min(W - 1, x + searchR);

                        for (int yy = yMin; yy <= yMax; yy++)
                        {
                            int rowOff = yy * W;
                            int dy = yy - y;
                            int dy2 = dy * dy;
                            for (int xx = xMin; xx <= xMax; xx++)
                            {
                                if (solidMask[rowOff + xx])
                                {
                                    int dx = xx - x;
                                    float dSq = dx * dx + dy2;
                                    if (dSq < minD * minD)
                                    {
                                        minD = Mathf.Sqrt(dSq);
                                    }
                                }
                            }
                        }

                        if (!isDestruction)
                        {
                            // Blessed Idol: warm golden-yellow outline around the idol silhouette
                            if (minD <= 7.5f)
                            {
                                float core = Mathf.Clamp01((2.9f - minD) / 2.0f);
                                float halo = Mathf.Pow(Mathf.Clamp01((7.5f - minD) / 7.5f), 1.65f) * 0.75f;
                                float outA = Mathf.Clamp01(Mathf.Max(core * 0.95f, halo));
                                Color glowCol = Color.Lerp(new Color(0.94f, 0.71f, 0.15f, 1f), new Color(1.0f, 0.93f, 0.46f, 1f), core);
                                glowCol.a = outA;
                                outPx[idx] = BlendUnderOriginal(src, glowCol);
                            }
                            else
                            {
                                outPx[idx] = src;
                            }
                        }
                        else
                        {
                            // Idol of Destruction: jagged crimson-red outline & spiky destructive aura outside the silhouette
                            float ang = Mathf.Atan2(y - cy, x - cx);
                            float spike = 0.76f + 0.36f * Mathf.Sin(ang * 11f + Mathf.Sin(ang * 5f) * 1.7f);
                            float maxReach = 8.6f * spike;
                            if (minD <= maxReach)
                            {
                                float core = Mathf.Clamp01((3.1f - minD) / 2.1f);
                                float halo = Mathf.Pow(Mathf.Clamp01((maxReach - minD) / maxReach), 1.55f) * 0.84f;
                                float outA = Mathf.Clamp01(Mathf.Max(core * 0.97f, halo));
                                Color glowCol = Color.Lerp(new Color(0.68f, 0.05f, 0.08f, 1f), new Color(1.0f, 0.22f, 0.18f, 1f), core);
                                glowCol.a = outA;
                                outPx[idx] = BlendUnderOriginal(src, glowCol);
                            }
                            else
                            {
                                outPx[idx] = src;
                            }
                        }
                    }
                }

                // For Idol of Destruction: sprinkle subtle crimson destructive embers strictly in transparent space around the silhouette!
                if (isDestruction)
                {
                    int seed = cacheKey.GetHashCode();
                    for (int s = 0; s < 10; s++)
                    {
                        float a = (s * 0.6283f) + ((seed & 15) * 0.08f);
                        // Walk outward from center along ray `a` to find silhouette edge, then place ember 5..7px outside it!
                        int edgeStep = 0;
                        int maxStep = Mathf.Min(W, H) / 2 - 4;
                        for (int st = maxStep; st >= 4; st--)
                        {
                            int tx = Mathf.RoundToInt(cx + Mathf.Cos(a) * st);
                            int ty = Mathf.RoundToInt(cy + Mathf.Sin(a) * st);
                            if (tx >= 0 && tx < W && ty >= 0 && ty < H && solidMask[ty * W + tx])
                            {
                                edgeStep = st;
                                break;
                            }
                        }
                        if (edgeStep <= 0) continue;

                        float emberDist = edgeStep + 5.5f + (s % 3) * 1.4f;
                        float sx = cx + Mathf.Cos(a) * emberDist;
                        float sy = cy + Mathf.Sin(a) * emberDist;
                        float sr = (s % 2 == 0) ? 2.2f : 1.7f;

                        for (int yy = Mathf.FloorToInt(sy - 4f); yy <= Mathf.CeilToInt(sy + 4f); yy++)
                        {
                            if (yy < 0 || yy >= H) continue;
                            for (int xx = Mathf.FloorToInt(sx - 4f); xx <= Mathf.CeilToInt(sx + 4f); xx++)
                            {
                                if (xx < 0 || xx >= W) continue;
                                int pIdx = yy * W + xx;
                                if (padded[pIdx].a > 0.12f) continue; // Never draw on top of the vanilla idol!

                                float dd = Mathf.Abs(xx - sx) * 0.85f + Mathf.Abs(yy - sy) * 0.65f;
                                if (dd <= sr * 1.5f)
                                {
                                    float t = Mathf.Clamp01(1f - dd / (sr * 1.5f));
                                    Color cur = outPx[pIdx];
                                    float na = Mathf.Max(cur.a, 0.95f * t);
                                    Color sparkCol = Color.Lerp(new Color(0.65f, 0.04f, 0.06f, na), new Color(1.0f, 0.36f, 0.16f, na), t * t);
                                    sparkCol.a = na;
                                    outPx[pIdx] = sparkCol;
                                }
                            }
                        }
                    }
                }

                Texture2D finalTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                finalTex.name = "Tex_" + cacheKey;
                finalTex.filterMode = FilterMode.Bilinear;
                finalTex.wrapMode = TextureWrapMode.Clamp;
                finalTex.SetPixels(outPx);
                finalTex.Apply();

                Sprite finalSprite = Sprite.Create(finalTex, new Rect(0f, 0f, W, H), new Vector2(0.5f, 0.5f), baseSprite.pixelsPerUnit);
                finalSprite.name = "Spr_" + cacheKey;
                s_generatedIcons[cacheKey] = finalSprite;
                return finalSprite;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WeaponAttributes] Failed generating outlined idol icon for " + cacheKey + ": " + ex.Message);
                return baseSprite;
            }
        }

        private static Color BlendUnderOriginal(Color origSoftEdge, Color outlineGlow)
        {
            if (origSoftEdge.a <= 0.005f) return outlineGlow;
            float invA = 1f - origSoftEdge.a;
            float outA = origSoftEdge.a + outlineGlow.a * invA;
            if (outA <= 0.001f) return Color.clear;
            return new Color(
                (origSoftEdge.r * origSoftEdge.a + outlineGlow.r * outlineGlow.a * invA) / outA,
                (origSoftEdge.g * origSoftEdge.a + outlineGlow.g * outlineGlow.a * invA) / outA,
                (origSoftEdge.b * origSoftEdge.a + outlineGlow.b * outlineGlow.a * invA) / outA,
                outA);
        }

        // ====================================================================================================
        // FORGE OF POTENTIAL (`station.m_upgrader == true`) UI & CRAFTING INTEGRATION
        // ====================================================================================================
        private class VanillaUpgradeEntry
        {
            public Recipe BaseRecipe;
            public ItemDrop.ItemData TargetItem;
            public Piece.Requirement UpgraderReq;
            public string VanillaIdolPrefabName;
        }

        private static Recipe GetOrCreateCustomUpgraderRecipe(Recipe baseRecipe, ItemDrop customIdolDrop, bool isDestruction)
        {
            if (baseRecipe == null || customIdolDrop == null) return null;
            string prefix = isDestruction ? CustomRecipeDestrPrefix : CustomRecipeBlessedPrefix;
            string key = prefix + baseRecipe.name + "__" + customIdolDrop.name;

            Recipe cached;
            if (s_customUpgraderRecipes.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            Recipe clone = ScriptableObject.CreateInstance<Recipe>();
            clone.name = key;
            clone.m_item = baseRecipe.m_item;
            clone.m_amount = baseRecipe.m_amount;
            clone.m_enabled = baseRecipe.m_enabled;
            clone.m_qualityResultAmountMultiplier = baseRecipe.m_qualityResultAmountMultiplier;
            clone.m_craftingStation = baseRecipe.m_craftingStation;
            clone.m_repairStation = baseRecipe.m_repairStation;
            clone.m_minStationLevel = baseRecipe.m_minStationLevel;
            clone.m_requireOnlyOneIngredient = baseRecipe.m_requireOnlyOneIngredient;

            List<Piece.Requirement> newReqs = new List<Piece.Requirement>();
            if (baseRecipe.m_resources != null)
            {
                for (int i = 0; i < baseRecipe.m_resources.Length; i++)
                {
                    Piece.Requirement src = baseRecipe.m_resources[i];
                    if (src == null) continue;
                    Piece.Requirement dst = new Piece.Requirement();
                    if (src.m_upgraderResource)
                    {
                        dst.m_resItem = customIdolDrop;
                        dst.m_amount = 1;
                        dst.m_amountPerLevel = 0;
                        dst.m_extraAmountOnlyOneIngredient = 0;
                        dst.m_recover = false;
                        dst.m_upgraderResource = true;
                    }
                    else
                    {
                        dst.m_resItem = src.m_resItem;
                        dst.m_amount = src.m_amount;
                        dst.m_amountPerLevel = src.m_amountPerLevel;
                        dst.m_extraAmountOnlyOneIngredient = src.m_extraAmountOnlyOneIngredient;
                        dst.m_recover = false;
                        dst.m_upgraderResource = false;
                    }
                    newReqs.Add(dst);
                }
            }
            clone.m_resources = newReqs.ToArray();
            s_customUpgraderRecipes[key] = clone;
            return clone;
        }

        public static void PopulateForgeOfPotentialIdolRows(InventoryGui gui, Player player, CraftingStation station)
        {
            if (gui == null || player == null || station == null || !station.m_upgrader || !gui.InUpradeTab()) return;
            if (s_availableRecipesField == null) return;

            if (s_addRecipeToListMethod == null)
            {
                s_addRecipeToListMethod = typeof(InventoryGui).GetMethod("AddRecipeToList", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }
            if (s_addRecipeToListMethod == null) return;

            IList avail = s_availableRecipesField.GetValue(gui) as IList;
            if (avail == null || avail.Count == 0) return;

            Inventory inv = player.GetInventory();
            if (inv == null) return;

            List<VanillaUpgradeEntry> entries = new List<VanillaUpgradeEntry>();
            PropertyInfo recProp = null;
            PropertyInfo itemProp = null;
            PropertyInfo elemProp = null;
            PropertyInfo canCraftProp = null;
            bool removedAnyMaxed = false;

            for (int i = avail.Count - 1; i >= 0; i--)
            {
                object pair = avail[i];
                if (pair == null) continue;
                if (recProp == null)
                {
                    Type pt = pair.GetType();
                    recProp = pt.GetProperty("Recipe");
                    itemProp = pt.GetProperty("ItemData");
                    elemProp = pt.GetProperty("InterfaceElement");
                    canCraftProp = pt.GetProperty("CanCraft");
                }
                if (itemProp == null) break;

                ItemDrop.ItemData it = itemProp.GetValue(pair, null) as ItemDrop.ItemData;
                if (it != null && it.m_quality >= GetMaxForgeQuality(it))
                {
                    if (elemProp != null)
                    {
                        GameObject el = elemProp.GetValue(pair, null) as GameObject;
                        if (el != null) UnityEngine.Object.Destroy(el);
                    }
                    avail.RemoveAt(i);
                    removedAnyMaxed = true;
                }
            }

            for (int i = 0; i < avail.Count; i++)
            {
                object pair = avail[i];
                if (pair == null) continue;
                if (recProp == null)
                {
                    Type pt = pair.GetType();
                    recProp = pt.GetProperty("Recipe");
                    itemProp = pt.GetProperty("ItemData");
                    elemProp = pt.GetProperty("InterfaceElement");
                    canCraftProp = pt.GetProperty("CanCraft");
                }
                if (recProp == null || itemProp == null) break;

                Recipe rec = recProp.GetValue(pair, null) as Recipe;
                ItemDrop.ItemData it = itemProp.GetValue(pair, null) as ItemDrop.ItemData;
                if (rec == null || it == null || IsCustomIdolRecipe(rec) || rec.m_resources == null) continue;
                // Blessed & Destruction Idols stop strictly at 15 (weapons) or 11 (armor/shields); final step uses regular vanilla Idol only!
                if (it.m_quality >= GetMaxSacredIdolQuality(it)) continue;

                for (int r = 0; r < rec.m_resources.Length; r++)
                {
                    Piece.Requirement req = rec.m_resources[r];
                    if (req != null && req.m_upgraderResource && req.m_resItem != null)
                    {
                        string idName = req.m_resItem.name;
                        if (s_vanillaToBlessedPrefab.ContainsKey(idName))
                        {
                            VanillaUpgradeEntry ve = new VanillaUpgradeEntry();
                            ve.BaseRecipe = rec;
                            ve.TargetItem = it;
                            ve.UpgraderReq = req;
                            ve.VanillaIdolPrefabName = idName;
                            entries.Add(ve);
                        }
                        break;
                    }
                }
            }

            if (entries.Count == 0 && !removedAnyMaxed) return;

            bool addedAny = false;
            bool freeCheat = player.NoCostCheat();

            for (int i = 0; i < entries.Count; i++)
            {
                VanillaUpgradeEntry ve = entries[i];
                int nextQual = ve.TargetItem.m_quality + 1;

                // 1) Idol of Destruction row (shown when player holds 1+ of this tier's Destruction Idol)
                string destrPrefabName;
                if (s_vanillaToDestrPrefab.TryGetValue(ve.VanillaIdolPrefabName, out destrPrefabName) && ObjectDB.instance != null)
                {
                    GameObject destrGo = ObjectDB.instance.GetItemPrefab(destrPrefabName);
                    ItemDrop destrDrop = destrGo != null ? destrGo.GetComponent<ItemDrop>() : null;
                    if (destrDrop != null && destrDrop.m_itemData != null && destrDrop.m_itemData.m_shared != null)
                    {
                        Recipe destrRec = GetOrCreateCustomUpgraderRecipe(ve.BaseRecipe, destrDrop, true);
                        if (destrRec != null)
                        {
                            bool hasDestr = freeCheat
                                || (inv.CountItems(destrDrop.m_itemData.m_shared.m_name) >= 1)
                                || player.HaveRequirements(destrRec, false, nextQual, 1);
                            if (hasDestr)
                            {
                                int prevCnt = avail.Count;
                                s_addRecipeToListMethod.Invoke(gui, new object[] { player, destrRec, ve.TargetItem, true });
                                DecorateUpgraderRow(gui, prevCnt, ve.TargetItem, true);
                                addedAny = true;
                            }
                        }
                    }
                }

                // 2) Blessed Idol row (shown when player holds 1+ of this tier's Blessed Idol)
                string blessedPrefabName;
                if (s_vanillaToBlessedPrefab.TryGetValue(ve.VanillaIdolPrefabName, out blessedPrefabName) && ObjectDB.instance != null)
                {
                    GameObject blGo = ObjectDB.instance.GetItemPrefab(blessedPrefabName);
                    ItemDrop blDrop = blGo != null ? blGo.GetComponent<ItemDrop>() : null;
                    if (blDrop != null && blDrop.m_itemData != null && blDrop.m_itemData.m_shared != null)
                    {
                        Recipe blRec = GetOrCreateCustomUpgraderRecipe(ve.BaseRecipe, blDrop, false);
                        if (blRec != null)
                        {
                            bool hasBlessed = freeCheat
                                || (inv.CountItems(blDrop.m_itemData.m_shared.m_name) >= 1)
                                || player.HaveRequirements(blRec, false, nextQual, 1);
                            if (hasBlessed)
                            {
                                int prevCnt = avail.Count;
                                s_addRecipeToListMethod.Invoke(gui, new object[] { player, blRec, ve.TargetItem, true });
                                DecorateUpgraderRow(gui, prevCnt, ve.TargetItem, false);
                                addedAny = true;
                            }
                        }
                    }
                }
            }

            if (!addedAny && !removedAnyMaxed) return;

            // Stable reorder: keep all craftable rows (including newly added [Blessed] / [Destruction] rows) above uncraftable gray rows!
            if (canCraftProp != null && elemProp != null)
            {
                List<object> craftableList = new List<object>(avail.Count);
                List<object> uncraftableList = new List<object>(avail.Count);
                for (int i = 0; i < avail.Count; i++)
                {
                    object p = avail[i];
                    bool cc = (bool)canCraftProp.GetValue(p, null);
                    if (cc) craftableList.Add(p);
                    else uncraftableList.Add(p);
                }

                avail.Clear();
                for (int i = 0; i < craftableList.Count; i++) avail.Add(craftableList[i]);
                for (int i = 0; i < uncraftableList.Count; i++) avail.Add(uncraftableList[i]);

                for (int i = 0; i < avail.Count; i++)
                {
                    GameObject el = elemProp.GetValue(avail[i], null) as GameObject;
                    if (el != null)
                    {
                        RectTransform rt = el.transform as RectTransform;
                        if (rt != null)
                        {
                            rt.anchoredPosition = new Vector2(0f, -(float)i * gui.m_recipeListSpace);
                        }
                    }
                }
            }

            if (gui.m_recipeListRoot != null)
            {
                float baseSize = s_recipeListBaseSizeField != null ? (float)s_recipeListBaseSizeField.GetValue(gui) : 0f;
                float targetH = Mathf.Max(baseSize, (float)avail.Count * gui.m_recipeListSpace);
                gui.m_recipeListRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetH);
            }
        }

        private static void DecorateUpgraderRow(InventoryGui gui, int prevAvailCount, ItemDrop.ItemData targetItem, bool isDestruction)
        {
            Transform row = Patch_InventoryGui_UpdateRecipeList.GetNewlyAddedRowTransform(gui, prevAvailCount);
            if (row == null || targetItem == null || targetItem.m_shared == null) return;

            Transform nameTr = row.Find("name");
            if (nameTr != null)
            {
                TMP_Text nt = nameTr.GetComponent<TMP_Text>();
                if (nt != null)
                {
                    string itemName = Localization.instance.Localize(targetItem.m_shared.m_name);
                    string tag = WeaponAttributesLocalization.Loc(isDestruction ? "$wa_upgrader_tag_destr" : "$wa_upgrader_tag_blessed");
                    string hex = isDestruction ? "#FF5A5A" : "#FFE066";
                    nt.text = string.Format("{0} <color={1}>[{2}]</color>", itemName, hex, tag);
                }
            }

            int enchLv = WeaponAttributesPlugin.GetEnchantLevel(targetItem);
            if (enchLv > 0)
            {
                Transform qualTr = row.Find("QualityLevel");
                if (qualTr != null)
                {
                    TMP_Text qt = qualTr.GetComponent<TMP_Text>();
                    if (qt != null)
                    {
                        string bossKey = WeaponAttributesPlugin.GetEnchantBossKey(targetItem);
                        string enchHex = SoulExtractionSystem.GetReadableBossColorHex(bossKey);
                        qt.textWrappingMode = TextWrappingModes.NoWrap;
                        qt.overflowMode = TextOverflowModes.Overflow;
                        qt.text = string.Format("{0}<color={1}>+{2}</color>", targetItem.m_quality, enchHex, enchLv);
                    }
                }
            }
        }

        public static void AppendSelectedRecipeDescription(InventoryGui gui, Recipe recipe, ItemDrop.ItemData targetItem)
        {
            if (gui == null || gui.m_recipeDecription == null || !IsCustomIdolRecipe(recipe)) return;
            bool isDestr = IsDestructionIdolRecipe(recipe);
            int maxSacred = GetMaxSacredIdolQuality(targetItem);
            string note = string.Format(
                WeaponAttributesLocalization.Loc(isDestr ? "$wa_upgrader_note_destr_fmt" : "$wa_upgrader_note_blessed_fmt"),
                maxSacred);
            string hex = isDestr ? "#FF6666" : "#FFE066";
            string cur = gui.m_recipeDecription.text ?? "";
            if (!cur.Contains(note))
            {
                gui.m_recipeDecription.text = string.Format("{0}\n<color={1}>{2}</color>", cur, hex, note);
            }
        }

        private static void ResetGuiCraftState(InventoryGui gui)
        {
            if (gui == null) return;
            try
            {
                if (s_craftTimerField != null) s_craftTimerField.SetValue(gui, -1f);
                if (s_craftRecipeField != null) s_craftRecipeField.SetValue(gui, null);
                if (s_craftUpgradeItemField != null) s_craftUpgradeItemField.SetValue(gui, null);
                if (s_multiCraftingField != null) s_multiCraftingField.SetValue(gui, false);
                if (s_touchMultiCraftingField != null) s_touchMultiCraftingField.SetValue(gui, false);
            }
            catch (Exception) { }
        }

        private static void NotifyInventoryChangedSafe(Inventory inv)
        {
            if (inv == null || s_invChangedMethod == null) return;
            try
            {
                ParameterInfo[] ps = s_invChangedMethod.GetParameters();
                if (ps == null || ps.Length == 0)
                {
                    s_invChangedMethod.Invoke(inv, null);
                }
                else
                {
                    object[] args = new object[ps.Length];
                    for (int i = 0; i < ps.Length; i++)
                    {
                        Type pt = ps[i].ParameterType;
                        args[i] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
                    }
                    s_invChangedMethod.Invoke(inv, args);
                }
            }
            catch (Exception) { }
        }

        private static ItemDrop.ItemData FindCustomIdolStackInInventory(Inventory inv, ItemDrop idolDrop)
        {
            if (inv == null || idolDrop == null || idolDrop.m_itemData == null || idolDrop.m_itemData.m_shared == null)
            {
                return null;
            }
            string sharedName = idolDrop.m_itemData.m_shared.m_name;
            string prefabName = idolDrop.name;
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it == null || it.m_stack <= 0 || it.m_shared == null) continue;
                if (string.Equals(it.m_shared.m_name, sharedName, StringComparison.Ordinal) ||
                    (it.m_dropPrefab != null && string.Equals(it.m_dropPrefab.name, prefabName, StringComparison.OrdinalIgnoreCase)))
                {
                    return it;
                }
            }
            return null;
        }

        public static bool ExecuteCustomIdolCrafting(
            InventoryGui gui,
            Player player,
            Recipe recipe,
            ItemDrop.ItemData upgradeItem,
            MethodInfo updateCraftingPanelMethod)
        {
            if (player == null || recipe == null || !IsCustomIdolRecipe(recipe)) return false;

            // Immediately stop active craft timer & clear pending craft state so a single click NEVER chains or repeats!
            ResetGuiCraftState(gui);

            try
            {
                Inventory inv = player.GetInventory();
                if (inv == null || upgradeItem == null || !inv.ContainsItem(upgradeItem))
                {
                    return true;
                }

                bool isDestr = IsDestructionIdolRecipe(recipe);
                int maxSacred = GetMaxSacredIdolQuality(upgradeItem);
                int maxForge = GetMaxForgeQuality(upgradeItem);
                int curQual = upgradeItem.m_quality;
                if (curQual >= maxSacred)
                {
                    player.Message(
                        MessageHud.MessageType.Center,
                        string.Format(WeaponAttributesLocalization.Loc("$wa_msg_sacred_max_fmt"), maxSacred, maxForge));
                    return true;
                }
                int nextQual = curQual + 1;

                Piece.Requirement idolReq = null;
                if (recipe.m_resources != null)
                {
                    for (int i = 0; i < recipe.m_resources.Length; i++)
                    {
                        Piece.Requirement r = recipe.m_resources[i];
                        if (r != null && r.m_upgraderResource && r.m_resItem != null)
                        {
                            idolReq = r;
                            break;
                        }
                    }
                }
                if (idolReq == null || idolReq.m_resItem == null || idolReq.m_resItem.m_itemData == null || idolReq.m_resItem.m_itemData.m_shared == null)
                {
                    return true;
                }

                ItemDrop idolDrop = idolReq.m_resItem;
                bool freeCheat = player.NoCostCheat() || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost));

                ItemDrop.ItemData invIdolStack = FindCustomIdolStackInInventory(inv, idolDrop);
                bool canPayFromContainers = (invIdolStack == null) && player.HaveRequirements(recipe, false, nextQual, 1);

                if (!freeCheat && invIdolStack == null && !canPayFromContainers)
                {
                    player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$msg_missingrequirement"));
                    return true;
                }

                // Deduct STRICTLY 1x Blessed Idol / Idol of Destruction per attempt!
                // Relic King (Beggar UltB): 35% chance not to consume the Idol!
                bool preserveIdol = !freeCheat && CoarstalsRPClasses.RPBeggarEvolutionCombat.RollIdolPreservation(player);
                if (!freeCheat && !preserveIdol)
                {
                    if (invIdolStack != null)
                    {
                        inv.RemoveOneItem(invIdolStack);
                    }
                    else
                    {
                        player.ConsumeResources(recipe.m_resources, nextQual, -1, 1);
                    }
                }

                // Roll exact vanilla Valheim 1.0 Upgrader RNG (`Player.GetItemUpgradeChance`)
                string basePrefabName = (recipe.m_item != null && recipe.m_item.gameObject != null)
                    ? recipe.m_item.gameObject.name
                    : WeaponAttributesPlugin.GetWeaponPrefabName(upgradeItem);
                int seedHash = StringExtensionMethods.GetStableHashCode(basePrefabName) + nextQual;
                float rng = player.GetItemUpgradeChance(seedHash);
                float upgradeChance = idolDrop.m_itemData.m_shared.m_upgradeChance;
                bool succeeded = (upgradeChance >= rng);

                CraftingStation station = player.GetCurrentCraftingStation();
                string itemDisplayName = Localization.instance.Localize(upgradeItem.m_shared.m_name);

                if (succeeded)
                {
                    int steps = Mathf.Max(1, idolDrop.m_itemData.m_shared.m_successUpgradeSteps);
                    upgradeItem.m_quality = Mathf.Min(maxSacred, curQual + steps);
                    if (upgradeItem.m_shared.m_useDurability)
                    {
                        upgradeItem.m_durability = upgradeItem.GetMaxDurability();
                    }

                    if (station != null && station.m_craftItemDoneEffects != null)
                    {
                        station.m_craftItemDoneEffects.Create(player.transform.position, Quaternion.identity, null, 1f, -1);
                    }
                    player.Message(
                        MessageHud.MessageType.Center,
                        Localization.instance.Localize("$msg_upgrader_success", new string[] { upgradeItem.m_shared.m_name, upgradeItem.m_quality.ToString() }));
                }
                else
                {
                    if (isDestr)
                    {
                        // Idol of Destruction: neither breaks item nor lowers quality!
                        if (station != null && station.m_craftItemDoneFailEffects != null)
                        {
                            station.m_craftItemDoneFailEffects.Create(player.transform.position, Quaternion.identity, null, 1f, -1);
                        }
                        player.Message(
                            MessageHud.MessageType.Center,
                            string.Format(WeaponAttributesLocalization.Loc("$wa_msg_destr_idol_saved"), itemDisplayName, curQual));
                    }
                    else
                    {
                        // Blessed Idol: saves item from destruction, resets upgrade quality back to Level 1 (keeping all Boss Soul enchantments!)
                        upgradeItem.m_quality = 1;
                        if (upgradeItem.m_shared.m_useDurability)
                        {
                            upgradeItem.m_durability = Mathf.Min(upgradeItem.m_durability, upgradeItem.GetMaxDurability());
                        }

                        if (station != null && station.m_craftItemDoneFailEffects != null)
                        {
                            station.m_craftItemDoneFailEffects.Create(player.transform.position, Quaternion.identity, null, 1f, -1);
                        }
                        player.Message(
                            MessageHud.MessageType.Center,
                            string.Format(WeaponAttributesLocalization.Loc("$wa_msg_blessed_idol_reset"), itemDisplayName));
                    }
                }

                RefreshPlayerEquipmentModifiers(player);
                NotifyInventoryChangedSafe(inv);

                if (updateCraftingPanelMethod != null)
                {
                    updateCraftingPanelMethod.Invoke(gui, new object[] { false });
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[WeaponAttributes] ExecuteCustomIdolCrafting failed: " + ex);
            }
            finally
            {
                ResetGuiCraftState(gui);
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "Awake", new Type[0])]
    public static class Patch_ObjectDB_Awake_SyncIdols
    {
        public static void Postfix()
        {
            if (WeaponAttributesPlugin.IsActive)
            {
                SacredIdolsSystem.SyncAllCustomIdolsWithDonors();
            }
        }
    }

    [HarmonyPatch(typeof(Character), "OnDeath", new Type[0])]
    public static class Patch_Character_OnDeath_BossDestructionIdol
    {
        public static void Prefix(Character __instance)
        {
            if (!WeaponAttributesPlugin.IsActive || __instance == null || __instance.IsPlayer()) return;
            if (CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(__instance)) return;

            ZNetView nv = __instance.GetComponent<ZNetView>();
            bool isOwner = (nv == null || !nv.IsValid() || nv.IsOwner());
            if (isOwner)
            {
                SacredIdolsSystem.TryDropBossDestructionIdol(__instance);
                SacredIdolsSystem.TryDropStarredMonsterRegularIdol(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateModifiers", new Type[0])]
    public static class Patch_Player_UpdateModifiers_ArmorPlus12Speed
    {
        private static readonly FieldInfo s_equipModValuesField = typeof(Player).GetField("m_equipmentModifierValues", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_helmetField = typeof(Humanoid).GetField("m_helmetItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_chestField = typeof(Humanoid).GetField("m_chestItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_legField = typeof(Humanoid).GetField("m_legItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_shoulderField = typeof(Humanoid).GetField("m_shoulderItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void Postfix(Player __instance)
        {
            if (__instance == null || !WeaponAttributesPlugin.IsActive || s_equipModValuesField == null) return;
            float[] vals = s_equipModValuesField.GetValue(__instance) as float[];
            if (vals == null || vals.Length == 0) return;

            int bonusCount = 0;
            ItemDrop.ItemData helm = s_helmetField != null ? s_helmetField.GetValue(__instance) as ItemDrop.ItemData : null;
            ItemDrop.ItemData chest = s_chestField != null ? s_chestField.GetValue(__instance) as ItemDrop.ItemData : null;
            ItemDrop.ItemData legs = s_legField != null ? s_legField.GetValue(__instance) as ItemDrop.ItemData : null;
            ItemDrop.ItemData cape = s_shoulderField != null ? s_shoulderField.GetValue(__instance) as ItemDrop.ItemData : null;

            if (helm != null && helm.m_quality >= SacredIdolsSystem.MaxArmorForgeQuality) bonusCount++;
            if (chest != null && chest.m_quality >= SacredIdolsSystem.MaxArmorForgeQuality) bonusCount++;
            if (legs != null && legs.m_quality >= SacredIdolsSystem.MaxArmorForgeQuality) bonusCount++;
            if (cape != null && cape.m_quality >= SacredIdolsSystem.MaxArmorForgeQuality) bonusCount++;

            if (bonusCount > 0)
            {
                vals[0] += bonusCount * 0.025f;
            }
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateFood", new Type[] { typeof(float), typeof(bool) })]
    public static class Patch_Player_UpdateFood_ShieldPlus12Regen
    {
        private static readonly FieldInfo s_foodRegenTimerField = typeof(Player).GetField("m_foodRegenTimer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void Prefix(Player __instance, float dt, bool forceUpdate, out bool __state)
        {
            __state = false;
            if (!forceUpdate && WeaponAttributesPlugin.IsActive && __instance != null && s_foodRegenTimerField != null)
            {
                float cur = (float)s_foodRegenTimerField.GetValue(__instance);
                if (cur + dt >= 10f)
                {
                    __state = true;
                }
            }
        }

        public static void Postfix(Player __instance, bool __state)
        {
            if (!__state || !WeaponAttributesPlugin.IsActive || __instance == null || __instance.IsDead()) return;

            ItemDrop.ItemData left = CoarstalsRPClasses.RPClassEvolutionManager.GetEquippedLeftItem(__instance);
            if (!SacredIdolsSystem.IsShieldItem(left) || left.m_quality < SacredIdolsSystem.MaxArmorForgeQuality) return;
            if (__instance.GetHealth() >= __instance.GetMaxHealth() - 0.01f) return;

            float mult = 1f;
            SEMan sem = __instance.GetSEMan();
            if (sem != null)
            {
                sem.ModifyHealthRegen(ref mult);
            }
            __instance.Heal(10f * mult, true);
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateAttackBowDraw", new Type[] { typeof(ItemDrop.ItemData), typeof(float) })]
    public static class Patch_Player_UpdateAttackBowDraw_WeaponPlus16
    {
        private static readonly FieldInfo s_attackDrawTimeField = typeof(Humanoid).GetField("m_attackDrawTime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void Postfix(Player __instance, ItemDrop.ItemData weapon, float dt)
        {
            if (!WeaponAttributesPlugin.IsActive || __instance == null || __instance != Player.m_localPlayer) return;
            if (weapon == null || weapon.m_quality < SacredIdolsSystem.MaxWeaponForgeQuality || s_attackDrawTimeField == null) return;
            if (!__instance.IsDrawingBow()) return;

            float cur = (float)s_attackDrawTimeField.GetValue(__instance);
            if (cur > 0f)
            {
                s_attackDrawTimeField.SetValue(__instance, cur + dt * 0.10f);
            }
        }
    }

    [HarmonyPatch(typeof(ItemDrop.ItemData), "GetWeaponLoadingTime", new Type[0])]
    public static class Patch_ItemData_GetWeaponLoadingTime_WeaponPlus16
    {
        public static void Postfix(ItemDrop.ItemData __instance, ref float __result)
        {
            if (!WeaponAttributesPlugin.IsActive || __instance == null) return;
            if (__instance.m_quality >= SacredIdolsSystem.MaxWeaponForgeQuality && __result > 0.01f)
            {
                __result /= 1.10f;
            }
        }
    }
}
