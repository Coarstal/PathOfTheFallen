using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Non-staggering 4-second bleed DoT applied on enemy melee hits by Zaken's Earring.
    /// Wrapped in s_inBleedDotTick so ticks never re-trigger bleed or lifesteal.
    /// </summary>
    public class ZakenEnemyBleedTicker : MonoBehaviour
    {
        private const float TickInterval = 0.5f;
        private Character m_target;
        private Character m_attacker;
        private float m_tickDamage;
        private int m_ticksRemaining;
        private float m_timer;

        public static void Apply(Character target, float totalDamage, float duration, Character attacker)
        {
            if (target == null || target.IsDead() || totalDamage <= 0.2f) return;
            ZNetView nv = target.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid() && !nv.IsOwner()) return;

            int ticks = Mathf.Max(1, Mathf.RoundToInt(duration / TickInterval));
            ZakenEnemyBleedTicker existing = target.GetComponent<ZakenEnemyBleedTicker>();
            if (existing == null)
            {
                existing = target.gameObject.AddComponent<ZakenEnemyBleedTicker>();
            }
            existing.m_target = target;
            existing.m_attacker = attacker;
            existing.m_tickDamage = Mathf.Max(0.25f, totalDamage / (float)ticks);
            existing.m_ticksRemaining = ticks;
            existing.m_timer = TickInterval;
        }

        private void Update()
        {
            if (m_target == null || m_target.IsDead() || m_ticksRemaining <= 0)
            {
                UnityEngine.Object.Destroy(this);
                return;
            }

            m_timer -= Time.deltaTime;
            if (m_timer > 0f) return;
            m_timer = TickInterval;
            m_ticksRemaining--;

            HitData hit = new HitData();
            hit.m_damage.m_slash = m_tickDamage;
            hit.m_staggerMultiplier = 0f;
            hit.m_point = m_target.GetCenterPoint();
            if (m_attacker != null)
            {
                hit.SetAttacker(m_attacker);
            }

            bool prev = ZakenEarringStats.s_inBleedDotTick;
            try
            {
                ZakenEarringStats.s_inBleedDotTick = true;
                m_target.Damage(hit);
            }
            finally
            {
                ZakenEarringStats.s_inBleedDotTick = prev;
            }

            if (m_ticksRemaining <= 0)
            {
                UnityEngine.Object.Destroy(this);
            }
        }
    }

    /// <summary>
    /// Full Lineage 2 High Five-adapted stats, StatusEffect syncing, +12 Forge-of-Potential-exclusive
    /// upgrading (with hooks for dedicated future Earring Idols & PathOfTheFallen Sacred Idol caps),
    /// and tooltip formatting for Zaken's Earring and Immortal Zaken's Earring.
    /// </summary>
    public static class ZakenEarringStats
    {
        public const int MaxForgeQuality = 12;
        public const int MaxSacredIdolQuality = 11;

        // Dedicated Forge-of-Potential Idol prefab names (null until separate Earring Idols are registered)
        public static string DedicatedIdolPrefabZaken = null;
        public static string DedicatedIdolPrefabImmortal = null;

        public const string EffectNameZaken = "SE_PotF_ZakenEarring";
        public const string EffectNameImmortal = "SE_PotF_ImmortalZakenEarring";
        public const string RecipeNameZaken = "Recipe_PotF_Earring_Zaken";
        public const string RecipeNameImmortal = "Recipe_PotF_Earring_ImmortalZaken";
        public const string ZdoKeyQuality = "pir_ear_q";

        internal static bool s_inBleedDotTick;
        internal static bool s_inVampHeal;
        private static bool s_softPatched;

        private static readonly int s_hashZaken = EffectNameZaken.GetStableHashCode();
        private static readonly int s_hashImmortal = EffectNameImmortal.GetStableHashCode();

        private static readonly FieldInfo s_semanCharField =
            AccessTools.Field(typeof(SEMan), "m_character");
        private static readonly FieldInfo s_knownRecipesField =
            AccessTools.Field(typeof(Player), "m_knownRecipes");
        private static readonly FieldInfo s_availableRecipesField =
            AccessTools.Field(typeof(InventoryGui), "m_availableRecipes");
        private static readonly FieldInfo s_recipeListBaseSizeField =
            AccessTools.Field(typeof(InventoryGui), "m_recipeListBaseSize");
        private static readonly FieldInfo s_craftUpgradeItemField =
            AccessTools.Field(typeof(InventoryGui), "m_craftUpgradeItem");

        private static readonly Dictionary<int, float> s_vampAccum = new Dictionary<int, float>();

        public static void SetDedicatedUpgraderIdols(string zakenIdolPrefab, string immortalIdolPrefab)
        {
            DedicatedIdolPrefabZaken = zakenIdolPrefab;
            DedicatedIdolPrefabImmortal = immortalIdolPrefab;
            if (ObjectDB.instance != null)
            {
                EnsureRegisteredInObjectDB(ObjectDB.instance);
            }
        }

        public static string GetDedicatedIdolPrefab(int kind)
        {
            return (kind == 2) ? DedicatedIdolPrefabImmortal : DedicatedIdolPrefabZaken;
        }

        public static bool HasConfiguredDedicatedIdol(int kind)
        {
            string pref = GetDedicatedIdolPrefab(kind);
            if (string.IsNullOrEmpty(pref)) return false;
            if (ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(pref) == null) return false;
            return true;
        }

        // --------------------------------------------------------------------
        // STAT CURVES (Regular: +5 Armor / -5% Elem | Blessed: +10 Armor / -15% Elem)
        // --------------------------------------------------------------------
        public static float GetArmor(int kind, int quality)
        {
            int lv = Mathf.Clamp(quality, 1, MaxForgeQuality) - 1;
            return (kind == 2) ? (10f + 1.5f * lv) : (5f + 1.0f * lv);
        }

        public static float GetElemReduction(int kind, int quality)
        {
            int lv = Mathf.Clamp(quality, 1, MaxForgeQuality) - 1;
            return (kind == 2) ? (0.15f + 0.005f * lv) : (0.05f + 0.005f * lv);
        }

        public static int GetMaxEitrBonus(int kind, int quality)
        {
            int lv = Mathf.Clamp(quality, 1, MaxForgeQuality) - 1;
            return (kind == 2) ? (30 + (lv * 3) / 2) : (20 + lv);
        }

        public static int GetRegenBonusPct(int kind)
        {
            return (kind == 2) ? 15 : 10;
        }

        public static float GetVampiricFraction(int kind, int quality)
        {
            int q = Mathf.Clamp(quality, 1, MaxForgeQuality);
            if (kind == 2) return (q >= MaxForgeQuality) ? 0.08f : 0.06f;
            return (q >= MaxForgeQuality) ? 0.055f : 0.04f;
        }

        public static int GetHealBonusPct(int kind, int quality)
        {
            int q = Mathf.Clamp(quality, 1, MaxForgeQuality);
            if (kind == 2) return 15;
            return (q >= MaxForgeQuality) ? 15 : 10;
        }

        public static float GetBleedResistFraction(int kind)
        {
            return (kind == 2) ? 0.45f : 0.30f;
        }

        public static float GetBleedProcChance(int kind)
        {
            return (kind == 2) ? 0.25f : 0.15f;
        }

        public static float GetBleedDamageShare(int kind)
        {
            return (kind == 2) ? 0.35f : 0.25f;
        }

        public static int GetStaggerAndDebuffPct(int kind)
        {
            return (kind == 2) ? 30 : 20;
        }

        public static bool IsMeleeSkill(Skills.SkillType skill)
        {
            return skill == Skills.SkillType.Swords ||
                   skill == Skills.SkillType.Knives ||
                   skill == Skills.SkillType.Clubs ||
                   skill == Skills.SkillType.Polearms ||
                   skill == Skills.SkillType.Spears ||
                   skill == Skills.SkillType.Axes ||
                   skill == Skills.SkillType.Unarmed;
        }

        public static bool IsUndeadOrGhost(Character ch)
        {
            if (ch == null || ch.IsPlayer()) return false;
            if (ch.m_faction == Character.Faction.Undead) return true;
            string n = ch.name ?? "";
            string[] tokens = new string[]
            {
                "Naglfar", "Zaken", "Morgrim", "Corsair", "Wraith", "Ghost",
                "Skeleton", "Draugr", "Charred", "Bonemass", "Yagluth", "Blob", "Rancid"
            };
            for (int i = 0; i < tokens.Length; i++)
            {
                if (n.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        public static bool IsBleedEffect(StatusEffect se)
        {
            if (se == null || string.IsNullOrEmpty(se.name)) return false;
            return string.Equals(se.name, "SE_CEO_Injury_Bleeding", StringComparison.OrdinalIgnoreCase) ||
                   se.name.IndexOf("Bleed", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsNegativeDebuffOrInjury(StatusEffect se)
        {
            if (se == null) return false;
            if (string.Equals(se.m_category, "PotFCombatInjury", StringComparison.OrdinalIgnoreCase)) return true;
            string n = se.name ?? "";
            if (n.StartsWith("SE_CEO_Injury_", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("SE_Naglfar_", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "SE_AbyssSnare", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return string.Equals(n, "Poison", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Burning", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Frost", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Tared", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Lightning", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Smoked", StringComparison.OrdinalIgnoreCase);
        }

        // --------------------------------------------------------------------
        // ACTIVE EARRING RESOLUTION (L2 NON-STACKING RULE)
        // --------------------------------------------------------------------
        public static bool TryGetActiveEarring(Player p, out int kind, out int quality)
        {
            kind = 0;
            quality = 1;
            if (p == null) return false;

            if (p == Player.m_localPlayer)
            {
                ItemDrop.ItemData rightItem;
                ItemDrop.ItemData leftItem;
                ZakenEarringItems.ReadLocalEquippedItems(p, out rightItem, out leftItem);

                int rk = ZakenEarringItems.GetEarringKind(rightItem);
                int lk = ZakenEarringItems.GetEarringKind(leftItem);
                int rq = (rightItem != null) ? Mathf.Clamp(rightItem.m_quality, 1, MaxForgeQuality) : 1;
                int lq = (leftItem != null) ? Mathf.Clamp(leftItem.m_quality, 1, MaxForgeQuality) : 1;

                if (rk == 0 && lk == 0) return false;
                if (rk > lk)
                {
                    kind = rk;
                    quality = rq;
                }
                else if (lk > rk)
                {
                    kind = lk;
                    quality = lq;
                }
                else
                {
                    kind = rk;
                    quality = Mathf.Max(rq, lq);
                }
                return true;
            }

            ZNetView nv = p.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid())
            {
                ZDO zdo = nv.GetZDO();
                if (zdo != null)
                {
                    int r = zdo.GetInt("pir_ear_r", 0);
                    int l = zdo.GetInt("pir_ear_l", 0);
                    int k = Mathf.Max(r, l);
                    if (k > 0)
                    {
                        kind = Mathf.Clamp(k, 1, 2);
                        quality = Mathf.Clamp(zdo.GetInt(ZdoKeyQuality, 1), 1, MaxForgeQuality);
                        return true;
                    }
                }
            }
            return false;
        }

        internal static bool TryGetActiveEarringForSEMan(SEMan seman, out int kind, out int quality)
        {
            kind = 0;
            quality = 1;
            Player p = GetSEManCharacter(seman) as Player;
            if (p == null) return false;
            return TryGetActiveEarring(p, out kind, out quality);
        }

        public static void SyncPlayerStatusEffect(Player p)
        {
            if (p == null) return;
            SEMan seman = p.GetSEMan();
            if (seman == null) return;

            // Zaken earrings apply all bonuses silently via Harmony without adding any HUD StatusEffect
            if (seman.HaveStatusEffect(s_hashZaken))
            {
                seman.RemoveStatusEffect(s_hashZaken, true);
            }
            if (seman.HaveStatusEffect(s_hashImmortal))
            {
                seman.RemoveStatusEffect(s_hashImmortal, true);
            }
        }

        public static void EnsureUpgradeRecipesKnown(Player p)
        {
            if (p == null || s_knownRecipesField == null) return;
            Inventory inv = p.GetInventory();
            if (inv == null) return;

            bool hasZaken = false;
            bool hasImmortal = false;
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                int k = ZakenEarringItems.GetEarringKind(items[i]);
                if (k == 1) hasZaken = true;
                else if (k == 2) hasImmortal = true;
            }
            if (!hasZaken && !hasImmortal) return;

            HashSet<string> known = s_knownRecipesField.GetValue(p) as HashSet<string>;
            if (known == null) return;

            if (hasZaken) known.Add("$pir_item_zaken_earring");
            if (hasImmortal) known.Add("$pir_item_immortal_zaken_earring");
        }

        // --------------------------------------------------------------------
        // TOOLTIP & EFFECT TEXT BUILDER
        // --------------------------------------------------------------------
        public static string BuildEffectSummary(int kind, int quality, bool includeMasteryAndRule)
        {
            int q = Mathf.Clamp(quality, 1, MaxForgeQuality);
            StringBuilder sb = new StringBuilder();

            sb.AppendFormat(
                PiratesLocalization.Loc("pir_ear_stat_elem_res"),
                GetElemReduction(kind, q) * 100f);
            sb.Append('\n');
            sb.AppendFormat(
                PiratesLocalization.Loc("pir_ear_stat_eitr_regen"),
                GetMaxEitrBonus(kind, q),
                GetRegenBonusPct(kind));
            sb.Append('\n');
            sb.AppendFormat(
                PiratesLocalization.Loc("pir_ear_stat_vamp_heal"),
                GetVampiricFraction(kind, q) * 100f,
                GetHealBonusPct(kind, q));
            sb.Append('\n');
            sb.AppendFormat(
                PiratesLocalization.Loc("pir_ear_stat_bleed"),
                Mathf.RoundToInt(GetBleedResistFraction(kind) * 100f),
                Mathf.RoundToInt(GetBleedProcChance(kind) * 100f));
            sb.Append('\n');
            sb.AppendFormat(
                PiratesLocalization.Loc("pir_ear_stat_stagger_mental"),
                GetStaggerAndDebuffPct(kind));

            if (kind == 2)
            {
                sb.Append('\n');
                sb.Append(PiratesLocalization.Loc("pir_ear_stat_dark_undead"));
            }

            if (includeMasteryAndRule)
            {
                sb.Append('\n');
                if (q >= MaxForgeQuality)
                {
                    sb.Append(PiratesLocalization.Loc(kind == 2 ? "pir_ear_mastery12_immortal" : "pir_ear_mastery12_zaken"));
                }
                else
                {
                    sb.Append(PiratesLocalization.Loc("pir_ear_mastery12_locked"));
                }
                sb.Append('\n');
                sb.Append(PiratesLocalization.Loc("pir_ear_rule_nostack"));
            }

            return sb.ToString();
        }

        // --------------------------------------------------------------------
        // OBJECTDB REGISTRATION: CLEAN LINGERING SE + FORGE-OF-POTENTIAL RECIPES
        // --------------------------------------------------------------------
        public static void EnsureRegisteredInObjectDB(ObjectDB odb)
        {
            if (odb == null) return;

            if (odb.m_StatusEffects != null)
            {
                for (int i = odb.m_StatusEffects.Count - 1; i >= 0; i--)
                {
                    StatusEffect existing = odb.m_StatusEffects[i];
                    if (existing != null &&
                        (string.Equals(existing.name, EffectNameZaken, StringComparison.Ordinal) ||
                         string.Equals(existing.name, EffectNameImmortal, StringComparison.Ordinal)))
                    {
                        odb.m_StatusEffects.RemoveAt(i);
                    }
                }
            }

            if (odb.m_recipes == null) return;

            SyncForgeOfPotentialOnlyRecipe(
                odb,
                RecipeNameZaken,
                ZakenEarringItems.PrefabZakenEarring,
                DedicatedIdolPrefabZaken);

            SyncForgeOfPotentialOnlyRecipe(
                odb,
                RecipeNameImmortal,
                ZakenEarringItems.PrefabImmortalZakenEarring,
                DedicatedIdolPrefabImmortal);
        }

        private static void SyncForgeOfPotentialOnlyRecipe(
            ObjectDB odb,
            string recipeName,
            string itemPrefabName,
            string dedicatedIdolPrefabName)
        {
            bool keepExisting = false;
            for (int i = odb.m_recipes.Count - 1; i >= 0; i--)
            {
                Recipe existing = odb.m_recipes[i];
                if (existing == null || !string.Equals(existing.name, recipeName, StringComparison.Ordinal))
                {
                    continue;
                }

                bool matchesDedicated =
                    !string.IsNullOrEmpty(dedicatedIdolPrefabName) &&
                    existing.m_noCraftOnlyUpgrade &&
                    existing.m_craftingStation == null &&
                    existing.m_resources != null &&
                    existing.m_resources.Length == 1 &&
                    existing.m_resources[0] != null &&
                    existing.m_resources[0].m_upgraderResource &&
                    existing.m_resources[0].m_resItem != null &&
                    string.Equals(existing.m_resources[0].m_resItem.name, dedicatedIdolPrefabName, StringComparison.OrdinalIgnoreCase);

                if (matchesDedicated && !keepExisting)
                {
                    keepExisting = true;
                }
                else
                {
                    odb.m_recipes.RemoveAt(i);
                }
            }

            if (keepExisting || string.IsNullOrEmpty(dedicatedIdolPrefabName))
            {
                return;
            }

            GameObject itemGo = odb.GetItemPrefab(itemPrefabName);
            ItemDrop itemDrop = (itemGo != null) ? itemGo.GetComponent<ItemDrop>() : null;
            GameObject idolGo = odb.GetItemPrefab(dedicatedIdolPrefabName);
            ItemDrop idolDrop = (idolGo != null) ? idolGo.GetComponent<ItemDrop>() : null;
            if (itemDrop == null || idolDrop == null)
            {
                return;
            }

            Piece.Requirement req = new Piece.Requirement();
            req.m_resItem = idolDrop;
            req.m_amount = 1;
            req.m_amountPerLevel = 0;
            req.m_extraAmountOnlyOneIngredient = 0;
            req.m_upgraderResource = true;
            req.m_recover = false;

            Recipe rec = ScriptableObject.CreateInstance<Recipe>();
            rec.name = recipeName;
            rec.m_item = itemDrop;
            rec.m_amount = 1;
            rec.m_enabled = true;
            rec.m_noCraftOnlyUpgrade = true;
            rec.m_craftingStation = null;
            rec.m_repairStation = null;
            rec.m_minStationLevel = 1;
            rec.m_resources = new Piece.Requirement[] { req };
            odb.m_recipes.Add(rec);
        }

        // --------------------------------------------------------------------
        // SOFT-DEPENDENCY PATCH: PathOfTheFallen SacredIdolsSystem (+12 / +11)
        // --------------------------------------------------------------------
        public static void ApplySoftDependencyPatches(Harmony harmony)
        {
            if (s_softPatched || harmony == null) return;
            s_softPatched = true;

            try
            {
                Type sacredType = null;
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    Type candidate = asms[i].GetType("WeaponAttributesMod.SacredIdolsSystem", false);
                    if (candidate != null)
                    {
                        sacredType = candidate;
                        break;
                    }
                }
                if (sacredType == null) return;

                MethodInfo mMaxForge = AccessTools.Method(sacredType, "GetMaxForgeQuality", new Type[] { typeof(ItemDrop.ItemData) });
                if (mMaxForge != null)
                {
                    harmony.Patch(
                        mMaxForge,
                        null,
                        new HarmonyMethod(typeof(ZakenEarringStats), "Postfix_GetMaxForgeQuality"));
                }

                MethodInfo mMaxSacred = AccessTools.Method(sacredType, "GetMaxSacredIdolQuality", new Type[] { typeof(ItemDrop.ItemData) });
                if (mMaxSacred != null)
                {
                    harmony.Patch(
                        mMaxSacred,
                        null,
                        new HarmonyMethod(typeof(ZakenEarringStats), "Postfix_GetMaxSacredIdolQuality"));
                }

                PiratesModule.LogInfo("Patched SacredIdolsSystem for Zaken Earring +12 Forge / +11 Sacred Idol caps.");
            }
            catch (Exception ex)
            {
                PiratesModule.LogWarn("Soft-patch SacredIdolsSystem skipped: " + ex.Message);
            }
        }

        public static void Postfix_GetMaxForgeQuality(ItemDrop.ItemData item, ref int __result)
        {
            if (ZakenEarringItems.IsZakenEarring(item))
            {
                __result = MaxForgeQuality;
            }
        }

        public static void Postfix_GetMaxSacredIdolQuality(ItemDrop.ItemData item, ref int __result)
        {
            if (ZakenEarringItems.IsZakenEarring(item))
            {
                __result = MaxSacredIdolQuality;
            }
        }

        internal static void AccumulateVampHeal(Player player, float rawHeal)
        {
            if (player == null || player.IsDead() || rawHeal <= 0f) return;
            int id = player.GetInstanceID();
            float total;
            s_vampAccum.TryGetValue(id, out total);
            total += rawHeal;
            if (total < 1.0f)
            {
                s_vampAccum[id] = total;
                return;
            }

            float emit = Mathf.Floor(total);
            s_vampAccum[id] = total - emit;
            if (s_vampAccum.Count > 32)
            {
                s_vampAccum.Clear();
            }

            bool prev = s_inVampHeal;
            try
            {
                s_inVampHeal = true;
                player.Heal(emit, true);
            }
            finally
            {
                s_inVampHeal = prev;
            }
        }

        internal static Character GetSEManCharacter(SEMan seman)
        {
            if (seman == null || s_semanCharField == null) return null;
            return s_semanCharField.GetValue(seman) as Character;
        }

        internal static IList GetAvailableRecipes(InventoryGui gui)
        {
            if (gui == null || s_availableRecipesField == null) return null;
            return s_availableRecipesField.GetValue(gui) as IList;
        }

        internal static float GetRecipeListBaseSize(InventoryGui gui)
        {
            if (gui == null || s_recipeListBaseSizeField == null) return 0f;
            object v = s_recipeListBaseSizeField.GetValue(gui);
            return (v is float) ? (float)v : 0f;
        }

        internal static ItemDrop.ItemData GetCraftUpgradeItem(InventoryGui gui)
        {
            if (gui == null || s_craftUpgradeItemField == null) return null;
            return s_craftUpgradeItemField.GetValue(gui) as ItemDrop.ItemData;
        }
    }

    // ------------------------------------------------------------------------
    // HARMONY PATCHES: REGISTRATION, STATS, COMBAT, TOOLTIPS, +12 CAP
    // ------------------------------------------------------------------------
    [HarmonyPatch(typeof(ObjectDB), "Awake")]
    public static class Patch_ObjectDB_Awake_ZakenEarringStats
    {
        public static void Postfix(ObjectDB __instance)
        {
            ZakenEarringStats.EnsureRegisteredInObjectDB(__instance);
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB")]
    public static class Patch_ObjectDB_CopyOtherDB_ZakenEarringStats
    {
        public static void Postfix(ObjectDB __instance)
        {
            ZakenEarringStats.EnsureRegisteredInObjectDB(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateKnownRecipesList")]
    public static class Patch_Player_UpdateKnownRecipesList_ZakenEarrings
    {
        public static void Postfix(Player __instance)
        {
            ZakenEarringStats.EnsureUpgradeRecipesKnown(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "GetTotalFoodValue")]
    public static class Patch_Player_GetTotalFoodValue_ZakenEarrings
    {
        public static void Postfix(Player __instance, ref float eitr)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarring(__instance, out kind, out q))
            {
                eitr += ZakenEarringStats.GetMaxEitrBonus(kind, q);
            }
        }
    }

    [HarmonyPatch(typeof(Character), "RPC_Heal")]
    public static class Patch_Character_RPC_Heal_ZakenEarrings
    {
        public static void Prefix(Character __instance, ref float hp)
        {
            if (ZakenEarringStats.s_inVampHeal || hp <= 0f || __instance == null) return;
            Player p = __instance as Player;
            if (p == null) return;

            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarring(p, out kind, out q))
            {
                hp *= (1f + ZakenEarringStats.GetHealBonusPct(kind, q) * 0.01f);
            }
        }
    }

    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    public static class Patch_Character_RPC_Damage_ZakenEarrings
    {
        public static void Prefix(Character __instance, HitData hit, out float __state)
        {
            __state = 0f;
            if (__instance == null || hit == null || ZakenEarringStats.s_inBleedDotTick) return;

            __state = __instance.GetHealth();

            // Defender: Player wearing Zaken's Earring
            Player defPlayer = __instance as Player;
            if (defPlayer != null)
            {
                int defKind;
                int defQ;
                if (ZakenEarringStats.TryGetActiveEarring(defPlayer, out defKind, out defQ))
                {
                    float elemMult = 1f - ZakenEarringStats.GetElemReduction(defKind, defQ);
                    hit.m_damage.m_fire *= elemMult;
                    hit.m_damage.m_frost *= elemMult;
                    hit.m_damage.m_lightning *= elemMult;
                    hit.m_damage.m_poison *= elemMult;

                    if (defKind == 2 && ZakenEarringStats.IsUndeadOrGhost(hit.GetAttacker()))
                    {
                        hit.m_damage.m_damage *= 0.85f;
                        hit.m_damage.m_blunt *= 0.85f;
                        hit.m_damage.m_slash *= 0.85f;
                        hit.m_damage.m_pierce *= 0.85f;
                        hit.m_damage.m_chop *= 0.85f;
                        hit.m_damage.m_pickaxe *= 0.85f;
                        hit.m_damage.m_fire *= 0.85f;
                        hit.m_damage.m_frost *= 0.85f;
                        hit.m_damage.m_lightning *= 0.85f;
                        hit.m_damage.m_poison *= 0.85f;
                        hit.m_damage.m_spirit *= 0.85f;
                    }

                    hit.m_staggerMultiplier *= (1f - ZakenEarringStats.GetStaggerAndDebuffPct(defKind) * 0.01f);
                }
            }
        }

        public static void Postfix(Character __instance, HitData hit, float __state)
        {
            if (__instance == null || hit == null || ZakenEarringStats.s_inBleedDotTick) return;
            if (__state <= 0f) return;

            Character attacker = hit.GetAttacker();
            Player atkPlayer = attacker as Player;
            if (atkPlayer == null || __instance == atkPlayer || __instance.IsPlayer()) return;
            if (hit.m_ranged || hit.m_staggerMultiplier <= 0.01f) return;

            float rawPhys = hit.m_damage.m_blunt + hit.m_damage.m_slash + hit.m_damage.m_pierce;
            if (rawPhys <= 0.5f) return;

            float dealt = Mathf.Max(0f, __state - __instance.GetHealth());
            if (dealt <= 0.05f) return;

            int atkKind;
            int atkQ;
            if (!ZakenEarringStats.TryGetActiveEarring(atkPlayer, out atkKind, out atkQ)) return;

            float rawTotal = rawPhys + hit.m_damage.m_fire + hit.m_damage.m_frost + hit.m_damage.m_lightning + hit.m_damage.m_poison + hit.m_damage.m_spirit;
            float physShare = Mathf.Clamp01(rawPhys / Mathf.Max(0.1f, rawTotal));
            float physDealt = dealt * physShare;
            if (physDealt <= 0.05f) return;

            // Vampiric Rage
            float vamp = physDealt * ZakenEarringStats.GetVampiricFraction(atkKind, atkQ);
            if (vamp > 0f && !atkPlayer.IsDead())
            {
                ZakenEarringStats.AccumulateVampHeal(atkPlayer, vamp);
            }

            // Melee Bleed Proc
            if (!__instance.IsDead() && UnityEngine.Random.value < ZakenEarringStats.GetBleedProcChance(atkKind))
            {
                ZakenEnemyBleedTicker.Apply(
                    __instance,
                    physDealt * ZakenEarringStats.GetBleedDamageShare(atkKind),
                    4.0f,
                    atkPlayer);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "AddStatusEffect", new Type[] { typeof(StatusEffect), typeof(bool), typeof(int), typeof(float), typeof(short) })]
    public static class Patch_SEMan_AddStatusEffect_ZakenEarrings
    {
        public static bool Prefix(SEMan __instance, StatusEffect statusEffect, ref StatusEffect __result)
        {
            if (statusEffect == null || !ZakenEarringStats.IsBleedEffect(statusEffect)) return true;

            Player p = ZakenEarringStats.GetSEManCharacter(__instance) as Player;
            if (p == null) return true;

            int kind;
            int q;
            if (!ZakenEarringStats.TryGetActiveEarring(p, out kind, out q)) return true;

            if (UnityEngine.Random.value < ZakenEarringStats.GetBleedResistFraction(kind))
            {
                __result = null;
                return false;
            }
            return true;
        }

        public static void Postfix(SEMan __instance, StatusEffect statusEffect, StatusEffect __result)
        {
            if (__result == null || __result.m_ttl <= 0.1f) return;
            StatusEffect probe = (statusEffect != null) ? statusEffect : __result;

            Player p = ZakenEarringStats.GetSEManCharacter(__instance) as Player;
            if (p == null) return;

            int kind;
            int q;
            if (!ZakenEarringStats.TryGetActiveEarring(p, out kind, out q)) return;

            if (ZakenEarringStats.IsBleedEffect(probe))
            {
                __result.m_ttl *= (1f - ZakenEarringStats.GetBleedResistFraction(kind));
            }
            else if (ZakenEarringStats.IsNegativeDebuffOrInjury(probe))
            {
                __result.m_ttl *= (1f - ZakenEarringStats.GetStaggerAndDebuffPct(kind) * 0.01f);
            }
        }
    }

    [HarmonyPatch(typeof(ItemDrop.ItemData), "GetTooltip", new Type[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool) })]
    public static class Patch_ItemData_GetTooltip_ZakenEarrings
    {
        public static void Postfix(ItemDrop.ItemData item, int qualityLevel, ref string __result)
        {
            int kind = ZakenEarringItems.GetEarringKind(item);
            if (kind <= 0) return;

            int q = Mathf.Clamp(qualityLevel, 1, ZakenEarringStats.MaxForgeQuality);
            StringBuilder sb = new StringBuilder();
            if (__result == null) __result = "";

            if (__result.IndexOf("$item_armor", StringComparison.Ordinal) < 0)
            {
                sb.AppendFormat("\n$item_armor: <color=orange>{0:0.#}</color>", ZakenEarringStats.GetArmor(kind, q));
            }
            sb.Append('\n');
            sb.Append(ZakenEarringStats.BuildEffectSummary(kind, q, true));
            __result += sb.ToString();
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipeList")]
    public static class Patch_InventoryGui_UpdateRecipeList_ZakenEarringsCap
    {
        public static void Postfix(InventoryGui __instance)
        {
            if (__instance == null) return;
            IList avail = ZakenEarringStats.GetAvailableRecipes(__instance);
            if (avail == null || avail.Count == 0) return;

            bool inUpgradeTab = __instance.InUpradeTab();
            Player lp = Player.m_localPlayer;
            CraftingStation st = (lp != null) ? lp.GetCurrentCraftingStation() : null;
            bool isForgeOfPotential = (st != null && st.m_upgrader);

            PropertyInfo recProp = null;
            PropertyInfo itemProp = null;
            PropertyInfo elemProp = null;
            bool removed = false;

            for (int i = avail.Count - 1; i >= 0; i--)
            {
                object pair = avail[i];
                if (pair == null) continue;
                if (itemProp == null)
                {
                    Type pt = pair.GetType();
                    recProp = pt.GetProperty("Recipe");
                    itemProp = pt.GetProperty("ItemData");
                    elemProp = pt.GetProperty("InterfaceElement");
                }
                if (itemProp == null) break;

                Recipe rec = (recProp != null) ? (recProp.GetValue(pair, null) as Recipe) : null;
                ItemDrop.ItemData it = itemProp.GetValue(pair, null) as ItemDrop.ItemData;

                int kind = ZakenEarringItems.GetEarringKind(it);
                if (kind == 0 && rec != null && rec.m_item != null)
                {
                    kind = ZakenEarringItems.GetEarringKind(rec.m_item.m_itemData);
                }

                if (kind > 0)
                {
                    bool shouldRemove =
                        !inUpgradeTab ||
                        !isForgeOfPotential ||
                        it == null ||
                        it.m_quality >= ZakenEarringStats.MaxForgeQuality ||
                        !ZakenEarringStats.HasConfiguredDedicatedIdol(kind);

                    if (shouldRemove)
                    {
                        if (elemProp != null)
                        {
                            GameObject el = elemProp.GetValue(pair, null) as GameObject;
                            if (el != null) UnityEngine.Object.Destroy(el);
                        }
                        avail.RemoveAt(i);
                        removed = true;
                    }
                }
            }

            if (!removed) return;

            for (int i = 0; i < avail.Count; i++)
            {
                if (elemProp == null) break;
                GameObject el = elemProp.GetValue(avail[i], null) as GameObject;
                if (el != null)
                {
                    RectTransform rt = el.transform as RectTransform;
                    if (rt != null)
                    {
                        rt.anchoredPosition = new Vector2(0f, -(float)i * __instance.m_recipeListSpace);
                    }
                }
            }

            if (__instance.m_recipeListRoot != null)
            {
                float baseH = ZakenEarringStats.GetRecipeListBaseSize(__instance);
                float targetH = Mathf.Max(baseH, (float)avail.Count * __instance.m_recipeListSpace);
                __instance.m_recipeListRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetH);
            }
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
    public static class Patch_InventoryGui_DoCrafting_ZakenEarringsGuard
    {
        public static bool Prefix(InventoryGui __instance, Player player)
        {
            ItemDrop.ItemData upgradeItem = ZakenEarringStats.GetCraftUpgradeItem(__instance);
            int kind = ZakenEarringItems.GetEarringKind(upgradeItem);
            if (kind <= 0) return true;

            CraftingStation st = (player != null) ? player.GetCurrentCraftingStation() : null;
            if (st == null || !st.m_upgrader || !ZakenEarringStats.HasConfiguredDedicatedIdol(kind))
            {
                return false;
            }

            if (upgradeItem.m_quality >= ZakenEarringStats.MaxForgeQuality)
            {
                if (player != null && Localization.instance != null)
                {
                    player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$inventory_maxquality"));
                }
                return false;
            }

            return true;
        }

        public static void Postfix(Player player)
        {
            if (player == null || player.GetInventory() == null) return;
            List<ItemDrop.ItemData> items = player.GetInventory().GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it != null && ZakenEarringItems.IsZakenEarring(it) && it.m_quality > ZakenEarringStats.MaxForgeQuality)
                {
                    it.m_quality = ZakenEarringStats.MaxForgeQuality;
                }
            }
            ZakenEarringStats.SyncPlayerStatusEffect(player);
        }
    }

    // ------------------------------------------------------------------------
    // DIRECT SEMAN PASSIVE PATCHES (NO HUD STATUSEFFECT ICON/TEXT)
    // ------------------------------------------------------------------------
    [HarmonyPatch(typeof(SEMan), "ApplyArmorMods", new Type[] { typeof(float) }, new ArgumentType[] { ArgumentType.Ref })]
    public static class Patch_SEMan_ApplyArmorMods_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, ref float armor)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q))
            {
                armor += ZakenEarringStats.GetArmor(kind, q);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyStaminaRegen", new Type[] { typeof(float) }, new ArgumentType[] { ArgumentType.Ref })]
    public static class Patch_SEMan_ModifyStaminaRegen_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, ref float staminaMultiplier)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q))
            {
                staminaMultiplier *= (1f + ZakenEarringStats.GetRegenBonusPct(kind) * 0.01f);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyEitrRegen", new Type[] { typeof(float) }, new ArgumentType[] { ArgumentType.Ref })]
    public static class Patch_SEMan_ModifyEitrRegen_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, ref float eitrMultiplier)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q))
            {
                eitrMultiplier *= (1f + ZakenEarringStats.GetRegenBonusPct(kind) * 0.01f);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyHealthRegen", new Type[] { typeof(float) }, new ArgumentType[] { ArgumentType.Ref })]
    public static class Patch_SEMan_ModifyHealthRegen_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, ref float regenMultiplier)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q))
            {
                regenMultiplier *= (1f + ZakenEarringStats.GetHealBonusPct(kind, q) * 0.01f);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyAttack", new Type[] { typeof(Skills.SkillType), typeof(HitData) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Ref })]
    public static class Patch_SEMan_ModifyAttack_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, Skills.SkillType skill, ref HitData hitData)
        {
            if (hitData == null || !ZakenEarringStats.IsMeleeSkill(skill)) return;
            int kind;
            int q;
            if (!ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q)) return;

            hitData.m_staggerMultiplier *= (1f + ZakenEarringStats.GetStaggerAndDebuffPct(kind) * 0.01f);
            if (kind == 2)
            {
                hitData.m_damage.m_spirit += 10f;
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyAttackStaminaUsage", new Type[] { typeof(float), typeof(float), typeof(bool) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Ref, ArgumentType.Normal })]
    public static class Patch_SEMan_ModifyAttackStaminaUsage_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, float baseStaminaUse, ref float staminaUse, bool minZero)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q) &&
                kind == 2 && q >= ZakenEarringStats.MaxForgeQuality)
            {
                staminaUse -= baseStaminaUse * 0.10f;
                if (minZero && staminaUse < 0f) staminaUse = 0f;
            }
        }
    }

    [HarmonyPatch(typeof(SEMan), "ModifyBlockStaminaUsage", new Type[] { typeof(float), typeof(float), typeof(bool) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Ref, ArgumentType.Normal })]
    public static class Patch_SEMan_ModifyBlockStaminaUsage_ZakenEarrings
    {
        public static void Postfix(SEMan __instance, float baseStaminaUse, ref float staminaUse, bool minZero)
        {
            int kind;
            int q;
            if (ZakenEarringStats.TryGetActiveEarringForSEMan(__instance, out kind, out q) &&
                kind == 2 && q >= ZakenEarringStats.MaxForgeQuality)
            {
                staminaUse -= baseStaminaUse * 0.10f;
                if (minZero && staminaUse < 0f) staminaUse = 0f;
            }
        }
    }
}
