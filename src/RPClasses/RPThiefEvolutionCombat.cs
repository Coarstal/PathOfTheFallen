using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Jotunn.Entities;
using Jotunn.Managers;

namespace CoarstalsRPClasses
{
    // ========================================================================
    // THIEF EVOLUTION STATUS EFFECTS
    // ========================================================================
    public class SE_RPUltimateEvasion : StatusEffect
    {
        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            Player p = character as Player;
            if (p != null && RPClassEvolutionManager.HasThiefNode(p, RPClassEvolutionManager.NodeRelic2))
            {
                // Tier II ("Awakening: Shadow Stride"): +25% movement & run speed during Ultimate Evasion!
                if (character.IsSwimming())
                {
                    speed += baseSpeed * 0.125f;
                }
                else
                {
                    speed += baseSpeed * 0.25f;
                }
            }
        }
    }

    public class SE_RPShadowStep : StatusEffect
    {
        public override void ModifyAttack(Skills.SkillType skill, ref HitData hitData)
        {
            if (skill == Skills.SkillType.WoodCutting || skill == Skills.SkillType.Pickaxes) return;
            if (SE_RPClass.IsCombatMeleeSkill(skill) && !SE_RPClass.IsProjectileAttack(m_character))
            {
                // Branch A2 ("Phantom Dodge"): +50% damage on next melee attack!
                SE_RPClass.ScaleCombatDamageOnly(ref hitData.m_damage, 1.50f);
            }
        }
    }

    // ========================================================================
    // NEUROTOXIN & SURGICAL BLEED COMPONENT ON ENEMIES (BRANCH B)
    // ========================================================================
    public class ThiefToxinBleedComponent : MonoBehaviour
    {
        private Character m_victim;
        private Player m_attacker;

        private float m_toxinDmgPerTick;
        private int m_toxinTicksLeft;
        private float m_toxinTimer;
        private bool m_pierceUndeadImmunity;

        private static readonly int s_vanillaPoisonHash = "Poison".GetStableHashCode();
        private static readonly FieldInfo s_sePoisonDmgLeftField = typeof(SE_Poison).GetField("m_damageLeft", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private float m_bleedDmgPerTick;
        private int m_bleedTicksLeft;
        private float m_bleedTimer;

        public bool Pickpocketed;

        public bool IsNeurotoxinActive
        {
            get { return m_toxinTicksLeft > 0 && m_victim != null && !m_victim.IsDead(); }
        }

        public bool IsSurgicalBleeding
        {
            get { return m_bleedTicksLeft > 0 && m_victim != null && !m_victim.IsDead(); }
        }

        public float GetRemainingStoredDamage()
        {
            float rem = 0f;
            if (m_bleedTicksLeft > 0) rem += m_bleedTicksLeft * m_bleedDmgPerTick;
            if (m_victim != null && !m_victim.IsDead())
            {
                SEMan sem = m_victim.GetSEMan();
                if (sem != null)
                {
                    StatusEffect poisonSe = sem.GetStatusEffect(s_vanillaPoisonHash);
                    if (poisonSe != null && s_sePoisonDmgLeftField != null && poisonSe is SE_Poison)
                    {
                        float dmgLeft = (float)s_sePoisonDmgLeftField.GetValue(poisonSe);
                        if (dmgLeft > 0f) rem += dmgLeft;
                    }
                }
            }
            return rem;
        }

        public void ApplyNeurotoxin(Character victim, Player attacker, float totalPoisonDmg, bool pierceUndead)
        {
            // Weapon poison damage is now applied directly via HitData.m_damage.m_poison (SE_RPClass.ModifyAttack).
            // Keep this 5-second marker solely for the -15% enemy outgoing damage debuff and affliction checks.
            m_victim = victim;
            m_attacker = attacker;
            m_pierceUndeadImmunity = pierceUndead;
            m_toxinTicksLeft = 5;
            m_toxinDmgPerTick = 0f;
            if (m_toxinTimer <= 0.05f || m_toxinTimer > 1.0f)
            {
                m_toxinTimer = 1.0f;
            }
        }

        public void ApplySurgicalBleed(Character victim, Player attacker, float totalBleedDmg)
        {
            m_victim = victim;
            m_attacker = attacker;
            m_bleedTicksLeft = 4;
            m_bleedDmgPerTick = Mathf.Max(0.6f, totalBleedDmg / 4f);
            if (m_bleedTimer <= 0.05f || m_bleedTimer > 1.0f)
            {
                m_bleedTimer = 1.0f;
            }
        }

        private void Update()
        {
            if (m_victim == null || m_victim.IsDead())
            {
                m_toxinTicksLeft = 0;
                m_bleedTicksLeft = 0;
                return;
            }

            float dt = Time.deltaTime;

            if (m_toxinTicksLeft > 0)
            {
                m_toxinTimer -= dt;
                if (m_toxinTimer <= 0f)
                {
                    m_toxinTimer = 1.0f;
                    m_toxinTicksLeft--;
                }
            }

            if (m_bleedTicksLeft > 0)
            {
                m_bleedTimer -= dt;
                if (m_bleedTimer <= 0f)
                {
                    m_bleedTimer = 1.0f;
                    m_bleedTicksLeft--;
                    TickSurgicalBleed();
                }
            }
        }

        private void TickNeurotoxin()
        {
            if (m_victim == null || m_victim.IsDead()) return;

            HitData hit = new HitData();
            HitData.DamageModifiers mods = m_victim.GetDamageModifiers(null);
            if (m_pierceUndeadImmunity &&
                (mods.m_poison == HitData.DamageModifier.Immune || mods.m_poison == HitData.DamageModifier.Ignore))
            {
                hit.m_damage.m_damage = m_toxinDmgPerTick * 0.60f;
            }
            else if (m_pierceUndeadImmunity && mods.m_poison == HitData.DamageModifier.VeryResistant)
            {
                hit.m_damage.m_damage = m_toxinDmgPerTick * 0.60f;
            }
            else
            {
                hit.m_damage.m_poison = m_toxinDmgPerTick;
            }

            hit.m_point = m_victim.GetCenterPoint();
            hit.m_dir = Vector3.up;
            hit.m_skill = Skills.SkillType.None;
            hit.m_ranged = false;
            if (m_attacker != null)
            {
                hit.SetAttacker(m_attacker);
            }

            RPThiefEvolutionCombat.SpawnVenomSparkVfx(hit.m_point);
            m_victim.Damage(hit);
        }

        private void TickSurgicalBleed()
        {
            if (m_victim == null || m_victim.IsDead()) return;

            HitData hit = new HitData();
            hit.m_damage.m_slash = m_bleedDmgPerTick;
            hit.m_point = m_victim.GetCenterPoint();
            hit.m_dir = Vector3.up;
            hit.m_skill = Skills.SkillType.None;
            hit.m_ranged = false;
            if (m_attacker != null)
            {
                hit.SetAttacker(m_attacker);
            }

            RPWarriorEvolutionCombat.SpawnBloodBurstVfx(hit.m_point);
            m_victim.Damage(hit);
        }
    }

    // ========================================================================
    // THIEF CLASS EVOLUTION COMBAT & RELIC MANAGER
    // ========================================================================
    public static class RPThiefEvolutionCombat
    {
        public const string UltimateEvasionEffectName = "SE_RPUltimateEvasion";
        public const string ShadowStepEffectName = "SE_RPShadowStep";
        public const string ZdoPickpocketedKey = "CRP_ThiefPickpocket";

        public static readonly int UltimateEvasionHash = UltimateEvasionEffectName.GetStableHashCode();
        public static readonly int ShadowStepHash = ShadowStepEffectName.GetStableHashCode();
        private static readonly int VanillaPoisonHash = "Poison".GetStableHashCode();

        private static SE_RPUltimateEvasion s_ultEvasionPrefab;
        private static SE_RPShadowStep s_shadowStepPrefab;

        private static float s_relicCooldownRemaining;
        private static float s_lastPhantomDodgeTime = -99f;
        private static float s_lastPlagueBlastTime = -99f;
        private static float s_lastEvadeVfxTime = -99f;

        private static readonly Dictionary<int, float> s_recentThiefHitTime = new Dictionary<int, float>();

        private static readonly FieldInfo s_secondaryAttackFlagField = typeof(Humanoid).GetField("m_currentAttackIsSecondary", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_dropCharField = typeof(CharacterDrop).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.ThiefRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.ThiefRelicCooldown.Value)
                    : 600f;
            }
        }

        public static float RelicDuration
        {
            get
            {
                return RPClassConfig.ThiefRelicDuration != null
                    ? Mathf.Max(3f, RPClassConfig.ThiefRelicDuration.Value)
                    : 30f;
            }
        }

        public static void RegisterEvolutionStatusEffects()
        {
            s_ultEvasionPrefab = CreateCustomSE<SE_RPUltimateEvasion>(
                UltimateEvasionEffectName,
                "$rp_se_ult_evasion",
                "$rp_se_ult_evasion_desc",
                RPIcons.GetEvolutionNodeIcon("thief_relic1"),
                30f);

            s_shadowStepPrefab = CreateCustomSE<SE_RPShadowStep>(
                ShadowStepEffectName,
                "$rp_se_shadow_step",
                "$rp_se_shadow_step_desc",
                RPIcons.GetEvolutionNodeIcon("thief_a2"),
                3.5f);
        }

        private static T CreateCustomSE<T>(string objName, string nameToken, string tooltipToken, Sprite icon, float ttl) where T : StatusEffect
        {
            T se = ScriptableObject.CreateInstance<T>();
            se.name = objName;
            se.m_name = nameToken;
            se.m_tooltip = tooltipToken;
            se.m_icon = icon;
            se.m_hidden = false;
            se.m_ttl = ttl;
            se.m_category = "RPEvolution";
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(se, fixReference: false));
            return se;
        }

        public static void OnThiefTreeReset(Player player)
        {
            if (player != null)
            {
                SEMan sem = player.GetSEMan();
                if (sem != null)
                {
                    if (sem.HaveStatusEffect(UltimateEvasionHash)) sem.RemoveStatusEffect(UltimateEvasionHash, true);
                    if (sem.HaveStatusEffect(ShadowStepHash)) sem.RemoveStatusEffect(ShadowStepHash, true);
                }
            }
        }

        public static bool HasUltimateEvasionActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(UltimateEvasionHash);
        }

        public static float GetActiveUltimateEvasionRemaining(Player player)
        {
            if (player == null) return 0f;
            SEMan sem = player.GetSEMan();
            if (sem == null) return 0f;
            StatusEffect se = sem.GetStatusEffect(UltimateEvasionHash);
            if (se == null) return 0f;
            return Mathf.Max(0f, se.GetRemaningTime());
        }

        /// <summary>
        /// Returns 1.0f when Night Shroud is at full strength (Night, or with UltA inside Dungeons/Fog/Storms),
        /// 0.50f in bright daylight with UltA ("Lord of the Eclipse"), or 0.0f during daytime without UltA.
        /// </summary>
        public static float GetNightShroudFactor(Character ch)
        {
            if (EnvMan.IsNight())
            {
                return 1.0f;
            }

            Player p = ch as Player;
            if (p == null || !RPClassEvolutionManager.HasThiefNode(p, RPClassEvolutionManager.NodeUltA))
            {
                return 0f;
            }

            // Dungeons, Crypts, Troll Caves, Infested Mines, Putrid Holes
            if (p.InInterior() || p.transform.position.y > 2500f)
            {
                return 1.0f;
            }

            // Rain, Thunderstorms, Swamp Rain, Mist, Fog
            if (EnvMan.IsWet())
            {
                return 1.0f;
            }

            if (EnvMan.instance != null)
            {
                EnvSetup env = EnvMan.instance.GetCurrentEnvironment();
                if (env != null && !string.IsNullOrEmpty(env.m_name))
                {
                    string low = env.m_name.ToLowerInvariant();
                    if (low.Contains("mist") || low.Contains("fog") || low.Contains("storm") ||
                        low.Contains("thunder") || low.Contains("rain") || low.Contains("crypt") ||
                        low.Contains("cave") || low.Contains("dark") || low.Contains("twilight"))
                    {
                        return 1.0f;
                    }
                }
            }

            // Daylight half-power Night Shroud ("Lord of the Eclipse")
            return 0.50f;
        }

        public static bool IsInKnifeOrClawSecondaryAttack(Player player)
        {
            if (player == null || !player.InAttack()) return false;
            bool isSec = s_secondaryAttackFlagField != null && (bool)s_secondaryAttackFlagField.GetValue(player);
            if (!isSec) return false;

            ItemDrop.ItemData weapon = RPClassEvolutionManager.GetEquippedRightWeapon(player);
            return RPClassEvolutionManager.IsThiefKnifeOrClaw(weapon);
        }

        public static bool IsTargetPoisonedOrBleeding(Character target)
        {
            if (target == null) return false;
            ThiefToxinBleedComponent comp = target.GetComponent<ThiefToxinBleedComponent>();
            if (comp != null && (comp.IsNeurotoxinActive || comp.IsSurgicalBleeding))
            {
                return true;
            }
            SEMan sem = target.GetSEMan();
            if (sem != null && sem.HaveStatusEffect(VanillaPoisonHash))
            {
                return true;
            }
            if (RPWarriorEvolutionCombat.IsTargetBleeding(target))
            {
                return true;
            }
            return false;
        }

        public static bool IsEnemyPoisonedByThief(Character attacker)
        {
            if (attacker == null) return false;
            ThiefToxinBleedComponent comp = attacker.GetComponent<ThiefToxinBleedComponent>();
            return comp != null && comp.IsNeurotoxinActive;
        }

        public static void ApplyEnvenomedWeakenOnHit(Player thief, Character victim)
        {
            if (thief == null || victim == null || victim.IsPlayer() || victim.IsDead()) return;
            if (!RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeB1)) return;
            ThiefToxinBleedComponent comp = victim.GetComponent<ThiefToxinBleedComponent>();
            if (comp == null) comp = victim.gameObject.AddComponent<ThiefToxinBleedComponent>();
            bool hasB3 = RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeB3);
            comp.ApplyNeurotoxin(victim, thief, 0f, hasB3);
        }

        public static float GetHeldWeaponThiefPoisonBonus(Player player, ItemDrop.ItemData item, int qualityOverride)
        {
            if (player == null || item == null || item.m_shared == null) return 0f;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Thief) return 0f;
            if (!RPClassEvolutionManager.HasThiefNode(player, RPClassEvolutionManager.NodeB1)) return 0f;
            if (!WeaponAttributesMod.WeaponAttributesPlugin.IsWeapon(item)) return 0f;

            Skills.SkillType sk = item.m_shared.m_skillType;
            if (sk == Skills.SkillType.Pickaxes || sk == Skills.SkillType.WoodCutting) return 0f;

            int effQual = qualityOverride > 0 ? qualityOverride : Mathf.Max(1, item.m_quality);
            HitData.DamageTypes baseDmg = item.GetDamage(effQual, (float)Game.m_worldLevel);
            float phys = baseDmg.m_blunt + baseDmg.m_slash + baseDmg.m_pierce;
            if (phys <= 0.05f) return 0f;

            if (sk == Skills.SkillType.Knives || RPClassEvolutionManager.IsThiefKnifeOrClaw(item))
            {
                phys *= (1f + RPClassConfig.ThiefKnifeDamageBonus.Value);
            }
            else if (SE_RPClass.IsRangedSkill(sk))
            {
                phys *= Mathf.Max(0.05f, 1f - RPClassConfig.ThiefRangedDamagePenalty.Value);
            }

            return phys * 0.30f;
        }

        public static string BuildHeldWeaponPoisonTooltipLine(Player player, ItemDrop.ItemData item, int qualityOverride)
        {
            float poisonBonus = GetHeldWeaponThiefPoisonBonus(player, item, qualityOverride);
            if (poisonBonus <= 0.05f) return null;

            float minF = 0.25f;
            float maxF = 0.55f;
            Skills skills = player.GetSkills();
            if (skills != null)
            {
                skills.GetRandomSkillRange(out minF, out maxF, item.m_shared.m_skillType);
            }

            int dispBase = Mathf.Max(1, Mathf.RoundToInt(poisonBonus));
            int dispMin = Mathf.FloorToInt(poisonBonus * minF);
            int dispMax = Mathf.Max(Mathf.Max(1, dispMin), Mathf.RoundToInt(poisonBonus * maxF));
            string tag = WeaponAttributesMod.WeaponAttributesLocalization.Loc("$wa_thief_poison_tag");

            return string.Format(
                "\n$inventory_poison: <color=#80E878>+{0}</color> <color=yellow>({1}-{2})</color> <color=#A8E6A0>({3})</color>",
                dispBase, dispMin, dispMax, tag);
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }
        }

        public static void TryActivateThiefRelic(Player local)
        {
            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Thief) return;
            if (!RPClassEvolutionManager.HasThiefNode(local, RPClassEvolutionManager.NodeRelic1)) return;

            if (s_relicCooldownRemaining > 0.05f)
            {
                return;
            }

            s_relicCooldownRemaining = RelicMaxCooldown;
            ExecuteUltimateEvasion(local);
        }

        private static void ExecuteUltimateEvasion(Player caster)
        {
            if (caster == null) return;

            RPWarriorEvolutionCombat.ClearCharacterStagger(caster);

            bool awakened = RPClassEvolutionManager.HasThiefNode(caster, RPClassEvolutionManager.NodeRelic2);
            SEMan sem = caster.GetSEMan();
            if (sem != null && s_ultEvasionPrefab != null)
            {
                s_ultEvasionPrefab.m_icon = RPIcons.GetEvolutionNodeIcon(awakened ? "thief_relic2" : "thief_relic1");
                s_ultEvasionPrefab.m_tooltip = awakened ? "$rp_se_ult_evasion_up_desc" : "$rp_se_ult_evasion_desc";
                float dur = RelicDuration;

                StatusEffect added = sem.AddStatusEffect(s_ultEvasionPrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_icon = s_ultEvasionPrefab.m_icon;
                    added.m_tooltip = s_ultEvasionPrefab.m_tooltip;
                    added.m_ttl = dur;
                    added.ResetTime();
                }
            }

            SpawnShadowSmokeVfx(caster.GetCenterPoint(), awakened ? 11f : 8.5f, 48);
            PlayShadowAudio(caster.transform.position);
        }

        public static void ConsumeShadowStepIfActive(Player attacker)
        {
            if (attacker == null) return;
            SEMan sem = attacker.GetSEMan();
            if (sem != null && sem.HaveStatusEffect(ShadowStepHash))
            {
                sem.RemoveStatusEffect(ShadowStepHash, true);
            }
        }

        public static void ApplyDarkBrotherhoodResistancePierce(Character target, ref HitData.DamageTypes dmg)
        {
            if (target == null) return;
            HitData.DamageModifiers mods = target.GetDamageModifiers(null);
            dmg.m_blunt *= GetPierce30Multiplier(mods.m_blunt);
            dmg.m_slash *= GetPierce30Multiplier(mods.m_slash);
            dmg.m_pierce *= GetPierce30Multiplier(mods.m_pierce);
        }

        private static float GetPierce30Multiplier(HitData.DamageModifier mod)
        {
            // Ignore 30% physical resistance:
            // Resistant (0.50 -> 0.65 = 1.30x, or +30% flat -> 0.80 = 1.60x), VeryResistant (0.25 -> 0.55 = 2.20x), Normal -> 1.12x
            if (mod == HitData.DamageModifier.Resistant) return 1.50f;
            if (mod == HitData.DamageModifier.VeryResistant) return 2.00f;
            return 1.12f;
        }

        public static void OnThiefMeleeDamageDealt(
            Player thief,
            Character victim,
            HitData hit,
            float dealtTotal,
            float dealtPhys,
            bool wasBackstabOrLeap)
        {
            if (thief == null || victim == null || victim.IsPlayer() || thief.IsDead()) return;

            s_recentThiefHitTime[victim.GetInstanceID()] = Time.time;

            // Consume Phantom Strike (+50% next melee hit) after landing melee blow
            ConsumeShadowStepIfActive(thief);

            // 1) Branch A3 ("Mark of the Dark Brotherhood"): 15% lifesteal on backstab or Lethal Leap!
            if (wasBackstabOrLeap && RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeA3))
            {
                float heal = dealtTotal * 0.15f;
                if (heal >= 0.2f)
                {
                    thief.Heal(heal, true);
                }
            }

            // 2) Branch B2 ("Shadow Marauder"): first backstab on 1★+ Elite or Champion pickpockets Gold Coins!
            if (wasBackstabOrLeap && RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeB2))
            {
                TryPickpocketEliteOrChampion(thief, victim);
            }

            ItemDrop.ItemData weapon = RPClassEvolutionManager.GetEquippedRightWeapon(thief);
            if (!RPClassEvolutionManager.IsThiefKnifeOrClaw(weapon)) return;

            bool hasB1 = RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeB1);
            bool hasB3 = RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeB3);
            bool hasUltB = RPClassEvolutionManager.HasThiefNode(thief, RPClassEvolutionManager.NodeUltB);

            if (!hasB1 && !hasB3 && !hasUltB) return;

            bool wasAlreadyAfflicted = IsTargetPoisonedOrBleeding(victim);
            ThiefToxinBleedComponent comp = victim.GetComponent<ThiefToxinBleedComponent>();
            if (comp == null) comp = victim.gameObject.AddComponent<ThiefToxinBleedComponent>();

            float basePhys = dealtPhys > 0.5f ? dealtPhys : Mathf.Max(2f, dealtTotal);

            // 3) Branch UltB ("Plague Reaper"): Secondary attack (MMB) on poisoned/bleeding foe detonates 6m Plague Blast!
            bool isSecondary = s_secondaryAttackFlagField != null && (bool)s_secondaryAttackFlagField.GetValue(thief);
            if (hasUltB && isSecondary && wasAlreadyAfflicted && (Time.time - s_lastPlagueBlastTime >= 3.0f))
            {
                s_lastPlagueBlastTime = Time.time;
                float storedToxin = comp.GetRemainingStoredDamage();
                ExecutePlagueReaperDetonation(thief, victim, weapon, storedToxin, hasB3);
            }

            // 4) Branch B1 ("Envenomed Blades"): 5s Neurotoxin (30% physical hit damage + -15% enemy outgoing damage)
            if (hasB1)
            {
                comp.ApplyNeurotoxin(victim, thief, basePhys * 0.30f, hasB3);
            }

            // 5) Branch B3 ("Surgical Incision"): 4s Bleed (20% physical hit damage)
            if (hasB3)
            {
                comp.ApplySurgicalBleed(victim, thief, basePhys * 0.20f);
            }
        }

        private static void TryPickpocketEliteOrChampion(Player thief, Character victim)
        {
            bool isChampion = CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(victim);
            int stars = Mathf.Max(0, victim.GetLevel() - 1);
            if (!isChampion && stars < 1) return;

            ThiefToxinBleedComponent comp = victim.GetComponent<ThiefToxinBleedComponent>();
            if (comp == null) comp = victim.gameObject.AddComponent<ThiefToxinBleedComponent>();
            if (comp.Pickpocketed) return;

            ZNetView nv = RPPlayerClassManager.GetNetView(victim);
            if (nv != null && nv.IsValid() && nv.GetZDO() != null)
            {
                if (nv.GetZDO().GetBool(ZdoPickpocketedKey, false))
                {
                    comp.Pickpocketed = true;
                    return;
                }
                if (nv.IsOwner())
                {
                    nv.GetZDO().Set(ZdoPickpocketedKey, true);
                }
            }
            comp.Pickpocketed = true;

            int baseCoins = 12;
            if (WorldGenerator.instance != null && victim.transform.position.y < 2500f)
            {
                Heightmap.Biome b = WorldGenerator.instance.GetBiome(victim.transform.position);
                switch (b)
                {
                    case Heightmap.Biome.Meadows: baseCoins = 10; break;
                    case Heightmap.Biome.BlackForest: baseCoins = 14; break;
                    case Heightmap.Biome.Swamp: baseCoins = 18; break;
                    case Heightmap.Biome.Mountain: baseCoins = 22; break;
                    case Heightmap.Biome.Plains: baseCoins = 26; break;
                    case Heightmap.Biome.Mistlands: baseCoins = 30; break;
                    case Heightmap.Biome.AshLands:
                    case Heightmap.Biome.DeepNorth: baseCoins = 35; break;
                }
            }

            if (isChampion)
            {
                baseCoins = Mathf.RoundToInt(baseCoins * 1.6f);
            }
            else if (stars >= 2)
            {
                baseCoins = Mathf.RoundToInt(baseCoins * 1.25f);
            }

            GrantOrDropCoins(thief, baseCoins);

            if (Localization.instance != null)
            {
                string msg = string.Format(Localization.instance.Localize("$rp_msg_pickpocket"), baseCoins);
                thief.Message(MessageHud.MessageType.TopLeft, msg, 0, RPIcons.GetEvolutionNodeIcon("thief_b2"));
            }
        }

        private static void GrantOrDropCoins(Player thief, int count)
        {
            if (thief == null || count <= 0 || ZNetScene.instance == null) return;
            GameObject coinPrefab = ZNetScene.instance.GetPrefab("Coins");
            if (coinPrefab == null) return;

            Inventory inv = thief.GetInventory();
            if (inv != null && inv.CanAddItem(coinPrefab, count))
            {
                inv.AddItem(coinPrefab, count);
                return;
            }

            Vector3 dropPos = thief.transform.position + Vector3.up * 1.1f + thief.transform.forward * 0.5f;
            GameObject dropped = UnityEngine.Object.Instantiate(coinPrefab, dropPos, Quaternion.identity);
            ItemDrop drop = dropped != null ? dropped.GetComponent<ItemDrop>() : null;
            if (drop != null && drop.m_itemData != null)
            {
                drop.m_itemData.m_stack = count;
            }
        }

        private static void ExecutePlagueReaperDetonation(
            Player thief,
            Character centerVictim,
            ItemDrop.ItemData weapon,
            float storedToxin,
            bool pierceUndead)
        {
            Vector3 center = centerVictim.GetCenterPoint();
            SpawnPlagueExplosionVfx(center);
            if (GameCamera.instance != null)
            {
                GameCamera.instance.AddShake(center, 5f, 0.7f, false);
            }

            float wepTotal = 25f;
            if (weapon != null)
            {
                HitData.DamageTypes wd = weapon.GetDamage();
                wepTotal = Mathf.Max(12f, wd.m_slash + wd.m_pierce + wd.m_blunt + wd.m_damage);
            }

            float blastBase = wepTotal * 0.65f + storedToxin;
            float spreadToxinTotal = Mathf.Max(6f, wepTotal * 0.30f);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == thief || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(thief, ch)) continue;

                float dist = Vector3.Distance(center, ch.transform.position);
                if (dist > 6.0f) continue;

                HitData blast = new HitData();
                HitData.DamageModifiers mods = ch.GetDamageModifiers(null);
                if (pierceUndead && (mods.m_poison == HitData.DamageModifier.Immune || mods.m_poison == HitData.DamageModifier.Ignore || mods.m_poison == HitData.DamageModifier.VeryResistant))
                {
                    blast.m_damage.m_slash = blastBase * 0.50f;
                    blast.m_damage.m_damage = blastBase * 0.35f;
                }
                else
                {
                    blast.m_damage.m_slash = blastBase * 0.40f;
                    blast.m_damage.m_poison = blastBase * 0.60f;
                }

                Vector3 dir = ch.transform.position - center;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = thief.transform.forward;
                blast.m_point = ch.GetCenterPoint();
                blast.m_dir = dir.normalized;
                blast.m_pushForce = 10f;
                blast.m_staggerMultiplier = 1.25f;
                blast.m_skill = Skills.SkillType.None;
                blast.SetAttacker(thief);

                ch.Damage(blast);

                // Spread Neurotoxin to every enemy in the 6m blast!
                if (!ch.IsDead())
                {
                    ThiefToxinBleedComponent spreadComp = ch.GetComponent<ThiefToxinBleedComponent>();
                    if (spreadComp == null) spreadComp = ch.gameObject.AddComponent<ThiefToxinBleedComponent>();
                    spreadComp.ApplyNeurotoxin(ch, thief, spreadToxinTotal, pierceUndead);
                }
            }
        }

        // ====================================================================
        // VFX & SFX HELPERS
        // ====================================================================
        private static void PlayShadowAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] sfxNames = new string[] { "sfx_wraith_hit", "sfx_dodge", "sfx_equip_start" };
            for (int i = 0; i < sfxNames.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(sfxNames[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.0f, Quaternion.identity);
                    break;
                }
            }
        }

        public static void SpawnShadowSmokeVfx(Vector3 worldPos, float speed, short count)
        {
            RPEvolutionVfx.SpawnMistCloudBurst(
                worldPos,
                new Color(0.50f, 0.28f, 0.86f, 0.85f),
                new Color(0.82f, 0.58f, 1.00f, 0.92f),
                speed * 0.72f,
                (short)Mathf.Clamp(count / 2, 8, 26),
                lifetime: 0.72f,
                puffSize: 0.82f,
                shapeRadius: 0.42f);
        }

        public static void SpawnVenomSparkVfx(Vector3 worldPos)
        {
            RPEvolutionVfx.SpawnGlowBurst(
                worldPos,
                new Color(0.32f, 0.98f, 0.42f, 0.90f),
                new Color(0.12f, 0.62f, 0.24f, 0.80f),
                speed: 3.4f,
                count: 14,
                lifetime: 0.44f,
                baseSize: 0.16f,
                horizontalCircle: false,
                shapeRadius: 0.30f,
                gravity: 0.35f,
                stretchStreaks: true);
        }

        public static void SpawnPlagueExplosionVfx(Vector3 worldPos)
        {
            if (ZNetScene.instance != null)
            {
                string[] vfxCandidates = new string[] { "vfx_blob_attack", "vfx_oozer_attack", "vfx_Poison" };
                for (int i = 0; i < vfxCandidates.Length; i++)
                {
                    GameObject vfx = ZNetScene.instance.GetPrefab(vfxCandidates[i]);
                    if (vfx != null)
                    {
                        UnityEngine.Object.Instantiate(vfx, worldPos, Quaternion.identity);
                        break;
                    }
                }

                string[] sfxCandidates = new string[] { "sfx_blob_attack", "sfx_oozebomb_explode", "sfx_gdking_rock_destroyed" };
                for (int i = 0; i < sfxCandidates.Length; i++)
                {
                    GameObject sfx = ZNetScene.instance.GetPrefab(sfxCandidates[i]);
                    if (sfx != null)
                    {
                        UnityEngine.Object.Instantiate(sfx, worldPos, Quaternion.identity);
                        break;
                    }
                }
            }

            RPEvolutionVfx.SpawnMistCloudBurst(
                worldPos,
                new Color(0.24f, 0.94f, 0.36f, 0.90f),
                new Color(0.62f, 1.00f, 0.56f, 0.95f),
                speed: 8.5f,
                puffCount: 26,
                lifetime: 0.85f,
                puffSize: 1.05f,
                shapeRadius: 0.48f);
        }

        // ====================================================================
        // HARMONY PATCHES FOR THIEF EVOLUTION
        // ====================================================================

        // 1. Ultimate Evasion (40% evade = 60% enemy hit chance) & UltA (+12% passive evade)
        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        public static class Patch_Character_RPC_Damage_ThiefEvasion
        {
            [HarmonyPriority(Priority.High)]
            public static bool Prefix(Character __instance, HitData hit)
            {
                if (__instance == null || hit == null || !__instance.IsPlayer()) return true;

                Player targetPlayer = __instance as Player;
                if (targetPlayer == null || targetPlayer.IsDead()) return true;

                // Never evade intentional /die suicide or environmental non-enemy damage (fall, drowning, campfire)
                float totalDmg = hit.GetTotalDamage();
                if (totalDmg <= 0.05f || totalDmg >= 40000f) return true;

                Character attacker = hit.GetAttacker();
                bool isEnemyAttack = (attacker != null && attacker != targetPlayer && !attacker.IsPlayer()) ||
                                     (hit.m_hitType == HitData.HitType.EnemyHit);
                if (!isEnemyAttack) return true;

                if (RPPlayerClassManager.GetPlayerClass(targetPlayer) != RPClassType.Thief) return true;

                bool ultEvade = HasUltimateEvasionActive(targetPlayer);
                bool hasUltAPassive = RPClassEvolutionManager.HasThiefNode(targetPlayer, RPClassEvolutionManager.NodeUltA);
                if (!ultEvade && !hasUltAPassive) return true;

                // Enemy hit chance:
                // - Ultimate Evasion alone: 60% hit chance (40% evade)
                // - UltA passive alone: 88% hit chance (12% evade)
                // - Both active together: 60% * 88% = 52.8% hit chance (47.2% evade)
                float enemyHitChance = 1.0f;
                if (ultEvade) enemyHitChance *= 0.60f;
                if (hasUltAPassive) enemyHitChance *= 0.88f;

                if (UnityEngine.Random.value > enemyHitChance)
                {
                    // EVADED! Completely negate damage, stagger, knockback, and Combat Injuries!
                    if (Time.time - s_lastEvadeVfxTime >= 0.18f)
                    {
                        s_lastEvadeVfxTime = Time.time;
                        SpawnShadowSmokeVfx(targetPlayer.GetCenterPoint(), 4.5f, 18);
                        if (DamageText.instance != null && Localization.instance != null)
                        {
                            DamageText.instance.ShowText(
                                DamageText.TextType.Bonus,
                                targetPlayer.GetTopPoint(),
                                Localization.instance.Localize("$rp_msg_evaded"),
                                true);
                        }
                    }
                    return false;
                }

                return true;
            }
        }

        // 2. Branch A1 ("Lethal Leap"): +35% forward lunge distance on Knife & Claw secondary leap!
        [HarmonyPatch(typeof(Character), "AddRootMotion")]
        public static class Patch_Character_AddRootMotion_ThiefLeap
        {
            public static void Prefix(Character __instance, ref Vector3 vel)
            {
                Player p = __instance as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (!RPClassEvolutionManager.HasThiefNode(p, RPClassEvolutionManager.NodeA1)) return;

                if (IsInKnifeOrClawSecondaryAttack(p))
                {
                    vel.x *= 1.35f;
                    vel.z *= 1.35f;
                }
            }
        }

        // 3. Branch A2 ("Phantom Dodge"): Dodge-rolling near an alerted/attacking enemy restores +15 Stamina
        //    and grants +50% next melee attack damage for 3.5s!
        [HarmonyPatch(typeof(Player), "Dodge")]
        public static class Patch_Player_Dodge_ThiefPhantomDodge
        {
            public static void Postfix(Player __instance)
            {
                if (__instance == null || __instance != Player.m_localPlayer || __instance.IsDead()) return;
                if (!__instance.InDodge()) return;
                if (!RPClassEvolutionManager.HasThiefNode(__instance, RPClassEvolutionManager.NodeA2)) return;
                if (Time.time - s_lastPhantomDodgeTime < 1.2f) return;

                // Check if any hostile alerted/attacking enemy is within 6.5m
                bool nearThreat = false;
                List<Character> chars = Character.GetAllCharacters();
                for (int i = 0; i < chars.Count; i++)
                {
                    Character ch = chars[i];
                    if (ch == null || ch == __instance || ch.IsDead() || ch.IsPlayer()) continue;
                    if (!BaseAI.IsEnemy(__instance, ch)) continue;

                    float dist = Vector3.Distance(__instance.transform.position, ch.transform.position);
                    if (dist <= 6.5f)
                    {
                        BaseAI ai = ch.GetBaseAI();
                        if (ai == null || ai.IsAlerted() || ch.InAttack())
                        {
                            nearThreat = true;
                            break;
                        }
                    }
                }

                if (!nearThreat) return;

                s_lastPhantomDodgeTime = Time.time;
                __instance.AddStamina(15f);

                SEMan sem = __instance.GetSEMan();
                if (sem != null && s_shadowStepPrefab != null)
                {
                    StatusEffect existing = sem.GetStatusEffect(ShadowStepHash);
                    if (existing != null)
                    {
                        existing.m_ttl = 3.5f;
                        existing.ResetTime();
                    }
                    else
                    {
                        StatusEffect added = sem.AddStatusEffect(s_shadowStepPrefab, true, 0, 0f);
                        if (added != null)
                        {
                            added.m_ttl = 3.5f;
                            added.ResetTime();
                        }
                    }
                }

                SpawnShadowSmokeVfx(__instance.GetCenterPoint(), 5.0f, 20);
            }
        }

        // 4. Branch B2 ("Shadow Marauder"): +35% bonus Coins & +20% bonus Trophy drop chance on slain monsters!
        [HarmonyPatch(typeof(CharacterDrop), "GenerateDropList")]
        public static class Patch_CharacterDrop_GenerateDropList_ShadowMarauder
        {
            public static void Postfix(CharacterDrop __instance, ref List<KeyValuePair<GameObject, int>> __result)
            {
                if (__instance == null || __result == null || s_dropCharField == null) return;

                Player local = Player.m_localPlayer;
                if (local == null || local.IsDead()) return;
                if (!RPClassEvolutionManager.HasThiefNode(local, RPClassEvolutionManager.NodeB2)) return;

                Character victim = s_dropCharField.GetValue(__instance) as Character;
                if (victim == null || victim.IsPlayer()) return;

                int id = victim.GetInstanceID();
                float hitTime;
                bool recentlyHit = s_recentThiefHitTime.TryGetValue(id, out hitTime) && (Time.time - hitTime <= 8.0f);
                s_recentThiefHitTime.Remove(id);

                if (!recentlyHit && Vector3.Distance(local.transform.position, victim.transform.position) > 16.0f)
                {
                    return;
                }

                // A) +35% bonus Coins from monster drops
                for (int i = 0; i < __result.Count; i++)
                {
                    KeyValuePair<GameObject, int> kv = __result[i];
                    if (kv.Key != null && kv.Value > 0 &&
                        string.Equals(kv.Key.name, "Coins", StringComparison.OrdinalIgnoreCase))
                    {
                        int extra = Mathf.Max(1, Mathf.RoundToInt(kv.Value * 0.35f));
                        __result[i] = new KeyValuePair<GameObject, int>(kv.Key, kv.Value + extra);
                    }
                }

                // B) +20% bonus chance to drop the creature's Trophy (excluding Bosses)
                if (!victim.IsBoss() && __instance.m_drops != null && UnityEngine.Random.value < 0.20f)
                {
                    for (int i = 0; i < __instance.m_drops.Count; i++)
                    {
                        CharacterDrop.Drop d = __instance.m_drops[i];
                        if (d != null && d.m_prefab != null &&
                            d.m_prefab.name.StartsWith("Trophy", StringComparison.OrdinalIgnoreCase))
                        {
                            __result.Add(new KeyValuePair<GameObject, int>(d.m_prefab, 1));
                            break;
                        }
                    }
                }
            }
        }
    }
}
