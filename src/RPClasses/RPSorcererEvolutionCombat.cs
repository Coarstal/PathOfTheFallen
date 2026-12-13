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
    // SORCERER EVOLUTION STATUS EFFECTS
    // ========================================================================
    public class SE_RPArcaneShield : StatusEffect
    {
        public override void ModifyAttack(Skills.SkillType skill, ref HitData hitData)
        {
            if (skill == Skills.SkillType.WoodCutting || skill == Skills.SkillType.Pickaxes) return;
            Player p = m_character as Player;
            if (p != null && RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeRelic2))
            {
                ItemDrop.ItemData wep = RPClassEvolutionManager.GetEquippedRightWeapon(p);
                if (RPSorcererEvolutionCombat.IsMagicOrStaffAttack(wep, skill))
                {
                    // Tier II ("Enlightenment"): +35% Magical Damage during Arcane Shield!
                    SE_RPClass.ScaleCombatDamageOnly(ref hitData.m_damage, 1.35f);
                }
            }
        }
    }

    public class SE_RPCovenWard : StatusEffect
    {
        public override void ModifyArmorMods(ref float armor)
        {
            // Branch B2 ("Blood Covenant Bonds"): +25 flat Armor for 10s from Purification Staff!
            armor += 25f;
        }
    }

    // ========================================================================
    // ELEMENTAL BREACH & NECROMANCY SKELETON COMPONENTS
    // ========================================================================
    public class SorcererElementalBreachComponent : MonoBehaviour
    {
        public float ExpireTime;

        public bool IsActive
        {
            get { return Time.time < ExpireTime; }
        }
    }

    public class SorcererSkeletonEmpowerComponent : MonoBehaviour
    {
        public bool MaxHpBoosted;
        public float CovenWardUntil;
        public bool HasSpeedBoost;

        public bool HasCovenWard
        {
            get { return Time.time < CovenWardUntil; }
        }
    }

    // ========================================================================
    // SORCERER CLASS EVOLUTION COMBAT & RELIC MANAGER
    // ========================================================================
    public static class RPSorcererEvolutionCombat
    {
        public const string ArcaneShieldEffectName = "SE_RPArcaneShield";
        public const string CovenWardEffectName = "SE_RPCovenWard";
        public const string RpcApplyCovenWard = "CRP_RPC_CovenWard";

        public static readonly int ArcaneShieldHash = ArcaneShieldEffectName.GetStableHashCode();
        public static readonly int CovenWardHash = CovenWardEffectName.GetStableHashCode();

        private static SE_RPArcaneShield s_arcaneShieldPrefab;
        private static SE_RPCovenWard s_covenWardPrefab;

        private static float s_relicCooldownRemaining;
        private static float s_skeletonScanTimer;
        private static float s_lastShieldSparkTime = -99f;

        private static readonly FieldInfo s_atkCharField = typeof(Attack).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_atkWeaponField = typeof(Attack).GetField("m_weapon", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_spawnOwnerField = typeof(SpawnAbility).GetField("m_owner", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.SorcererRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.SorcererRelicCooldown.Value)
                    : 600f;
            }
        }

        public static float RelicDuration
        {
            get
            {
                return RPClassConfig.SorcererRelicDuration != null
                    ? Mathf.Max(3f, RPClassConfig.SorcererRelicDuration.Value)
                    : 30f;
            }
        }

        public static void RegisterEvolutionStatusEffects()
        {
            s_arcaneShieldPrefab = CreateCustomSE<SE_RPArcaneShield>(
                ArcaneShieldEffectName,
                "$rp_se_arcane_shield",
                "$rp_se_arcane_shield_desc",
                RPIcons.GetEvolutionNodeIcon("sorcerer_relic1"),
                30f);

            s_covenWardPrefab = CreateCustomSE<SE_RPCovenWard>(
                CovenWardEffectName,
                "$rp_se_coven_ward",
                "$rp_se_coven_ward_desc",
                RPIcons.GetEvolutionNodeIcon("sorcerer_b2"),
                10f);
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

        public static void OnSorcererTreeReset(Player player)
        {
            if (player != null)
            {
                SEMan sem = player.GetSEMan();
                if (sem != null)
                {
                    if (sem.HaveStatusEffect(ArcaneShieldHash)) sem.RemoveStatusEffect(ArcaneShieldHash, true);
                    if (sem.HaveStatusEffect(CovenWardHash)) sem.RemoveStatusEffect(CovenWardHash, true);
                }
            }
        }

        public static bool HasArcaneShieldActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(ArcaneShieldHash);
        }

        public static float GetActiveArcaneShieldRemaining(Player player)
        {
            if (player == null) return 0f;
            SEMan sem = player.GetSEMan();
            if (sem == null) return 0f;
            StatusEffect se = sem.GetStatusEffect(ArcaneShieldHash);
            if (se == null) return 0f;
            return Mathf.Max(0f, se.GetRemaningTime());
        }

        public static bool IsMagicOrStaffAttack(ItemDrop.ItemData weapon, Skills.SkillType skill)
        {
            if (SE_RPClass.IsMagicSkill(skill)) return true;
            if (weapon != null)
            {
                if (weapon.m_shared != null && SE_RPClass.IsMagicSkill(weapon.m_shared.m_skillType)) return true;
                string pName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : "";
                if (!string.IsNullOrEmpty(pName) && pName.StartsWith("Staff", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsTargetElementalBreached(Character target)
        {
            if (target == null) return false;
            SorcererElementalBreachComponent breach = target.GetComponent<SorcererElementalBreachComponent>();
            return breach != null && breach.IsActive;
        }

        public static void ApplyElementalBreach(Character target)
        {
            if (target == null || target.IsPlayer()) return;
            SorcererElementalBreachComponent breach = target.GetComponent<SorcererElementalBreachComponent>();
            if (breach == null) breach = target.gameObject.AddComponent<SorcererElementalBreachComponent>();
            breach.ExpireTime = Time.time + 6.0f;
        }

        public static bool IsFriendlySummonedSkeleton(Character ch, Character refAlly)
        {
            if (ch == null || ch.IsPlayer() || ch.IsDead()) return false;
            string pName = Utils.GetPrefabName(ch.gameObject);
            if (string.IsNullOrEmpty(pName)) return false;
            string low = pName.ToLowerInvariant();
            if (!low.Contains("skeleton")) return false;
            if (low.StartsWith("skeleton_friendly", StringComparison.Ordinal)) return true;
            if (refAlly != null && !BaseAI.IsEnemy(refAlly, ch) && ch.IsTamed()) return true;
            return false;
        }

        public static void ApplyCovenWardLocal(Player target, float durationSeconds)
        {
            if (target == null || target.IsDead() || s_covenWardPrefab == null) return;
            SEMan sem = target.GetSEMan();
            if (sem == null) return;

            StatusEffect existing = sem.GetStatusEffect(CovenWardHash);
            if (existing != null)
            {
                existing.m_ttl = durationSeconds;
                existing.ResetTime();
                return;
            }

            StatusEffect added = sem.AddStatusEffect(s_covenWardPrefab, true, 0, 0f);
            if (added != null)
            {
                added.m_ttl = durationSeconds;
                added.ResetTime();
            }
        }

        public static void ApplyCovenWardFromPurification(Character caster, Character healedTarget)
        {
            Player sorc = caster as Player;
            if (sorc == null || healedTarget == null || healedTarget.IsDead()) return;
            if (!RPClassEvolutionManager.HasSorcererNode(sorc, RPClassEvolutionManager.NodeB2)) return;

            Player targetPlayer = healedTarget as Player;
            if (targetPlayer != null)
            {
                ZNetView nv = RPPlayerClassManager.GetNetView(targetPlayer);
                if (nv != null && nv.IsValid() && !nv.IsOwner())
                {
                    nv.InvokeRPC(RpcApplyCovenWard, 10.0f);
                }
                else
                {
                    ApplyCovenWardLocal(targetPlayer, 10.0f);
                }
            }
            else
            {
                SorcererSkeletonEmpowerComponent emp = healedTarget.GetComponent<SorcererSkeletonEmpowerComponent>();
                if (emp == null) emp = healedTarget.gameObject.AddComponent<SorcererSkeletonEmpowerComponent>();
                emp.CovenWardUntil = Time.time + 10.0f;
            }
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }

            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Sorcerer) return;

            // UltB ("Lord of Bones & Blood"): empower nearby summoned skeletons (+50% Max HP & +25% move speed)!
            if (RPClassEvolutionManager.HasSorcererNode(local, RPClassEvolutionManager.NodeUltB))
            {
                s_skeletonScanTimer -= dt;
                if (s_skeletonScanTimer <= 0f)
                {
                    s_skeletonScanTimer = 1.0f;
                    EmpowerNearbySummonedSkeletons(local);
                }
            }
        }

        private static void EmpowerNearbySummonedSkeletons(Player necromancer)
        {
            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character skel = chars[i];
                if (!IsFriendlySummonedSkeleton(skel, necromancer)) continue;
                if (Vector3.Distance(necromancer.transform.position, skel.transform.position) > 35f) continue;

                EmpowerSingleSkeleton(skel);
            }
        }

        public static void EmpowerSingleSkeleton(Character skel)
        {
            if (skel == null || skel.IsDead()) return;
            SorcererSkeletonEmpowerComponent emp = skel.GetComponent<SorcererSkeletonEmpowerComponent>();
            if (emp == null) emp = skel.gameObject.AddComponent<SorcererSkeletonEmpowerComponent>();
            emp.HasSpeedBoost = true;

            ZNetView nv = RPPlayerClassManager.GetNetView(skel);
            if (!emp.MaxHpBoosted && nv != null && nv.IsValid() && nv.IsOwner())
            {
                emp.MaxHpBoosted = true;
                float boostedMax = skel.GetMaxHealth() * 1.50f;
                skel.SetMaxHealth(boostedMax);
                skel.SetHealth(boostedMax);
            }
        }

        public static bool DoesSpawnAbilitySummonSkeletons(SpawnAbility sa)
        {
            if (sa == null || sa.m_spawnPrefab == null) return false;
            for (int i = 0; i < sa.m_spawnPrefab.Length; i++)
            {
                GameObject pf = sa.m_spawnPrefab[i];
                if (pf != null && !string.IsNullOrEmpty(pf.name) &&
                    pf.name.IndexOf("skeleton", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsSkeletonSummonCharacter(Character ch)
        {
            if (ch == null || ch.IsPlayer()) return false;
            string pName = Utils.GetPrefabName(ch.gameObject);
            if (!string.IsNullOrEmpty(pName) && pName.IndexOf("skeleton", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (!string.IsNullOrEmpty(ch.m_name) && ch.m_name.IndexOf("skeleton", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        public static void TryActivateSorcererRelic(Player local)
        {
            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Sorcerer) return;
            if (!RPClassEvolutionManager.HasSorcererNode(local, RPClassEvolutionManager.NodeRelic1)) return;

            if (s_relicCooldownRemaining > 0.05f)
            {
                return;
            }

            s_relicCooldownRemaining = RelicMaxCooldown;
            ExecuteArcaneShield(local);
        }

        private static void ExecuteArcaneShield(Player caster)
        {
            if (caster == null) return;

            // 1) Clear stagger & instantly restore +100 Eitr!
            RPWarriorEvolutionCombat.ClearCharacterStagger(caster);
            caster.AddEitr(100f);

            // 2) Apply Arcane Shield (30s)
            bool awakened = RPClassEvolutionManager.HasSorcererNode(caster, RPClassEvolutionManager.NodeRelic2);
            SEMan sem = caster.GetSEMan();
            if (sem != null && s_arcaneShieldPrefab != null)
            {
                s_arcaneShieldPrefab.m_icon = RPIcons.GetEvolutionNodeIcon(awakened ? "sorcerer_relic2" : "sorcerer_relic1");
                s_arcaneShieldPrefab.m_tooltip = awakened ? "$rp_se_arcane_shield_up_desc" : "$rp_se_arcane_shield_desc";
                float dur = RelicDuration;

                StatusEffect added = sem.AddStatusEffect(s_arcaneShieldPrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_icon = s_arcaneShieldPrefab.m_icon;
                    added.m_tooltip = s_arcaneShieldPrefab.m_tooltip;
                    added.m_ttl = dur;
                    added.ResetTime();
                }
            }

            SpawnArcaneBurstVfx(caster.GetCenterPoint(), awakened ? 11.5f : 8.5f, 56, false);
            PlayArcaneAudio(caster.transform.position);
        }

        public static void OnSorcererMagicDamageDealt(Player sorcerer, Character victim, HitData hit)
        {
            if (sorcerer == null || victim == null || victim.IsPlayer()) return;

            // Branch A3 ("Elemental Convergence"): +20% Elemental Vulnerability for 6s!
            if (RPClassEvolutionManager.HasSorcererNode(sorcerer, RPClassEvolutionManager.NodeA3))
            {
                ApplyElementalBreach(victim);
            }
        }

        public static void TriggerNecroticSkeletonDeathBlast(Character deadSkeleton, Player necromancer)
        {
            if (deadSkeleton == null || necromancer == null) return;
            Vector3 center = deadSkeleton.GetCenterPoint();
            SpawnArcaneBurstVfx(center, 9.5f, 44, true);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == necromancer || ch == deadSkeleton || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(necromancer, ch)) continue;

                if (Vector3.Distance(center, ch.transform.position) > 5.2f) continue;

                HitData blast = new HitData();
                blast.m_damage.m_poison = 35f;
                blast.m_damage.m_spirit = 35f;
                blast.m_damage.m_blunt = 20f;
                blast.m_point = ch.GetCenterPoint();
                blast.m_dir = (ch.transform.position - center).normalized;
                blast.m_pushForce = 10f;
                blast.m_skill = Skills.SkillType.None;
                blast.SetAttacker(necromancer);
                ch.Damage(blast);
            }
        }

        // ====================================================================
        // VFX & AUDIO HELPERS
        // ====================================================================
        private static void PlayArcaneAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] sfxNames = new string[] { "sfx_staff_shield_start", "sfx_dverger_mage_support_start", "sfx_equip_start" };
            for (int i = 0; i < sfxNames.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(sfxNames[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.1f, Quaternion.identity);
                    break;
                }
            }
        }

        public static void SpawnArcaneBurstVfx(Vector3 worldPos, float speed, short count, bool necroticGreen)
        {
            if (necroticGreen)
            {
                RPEvolutionVfx.SpawnMistCloudBurst(
                    worldPos,
                    new Color(0.22f, 0.90f, 0.48f, 0.88f),
                    new Color(0.55f, 1.00f, 0.68f, 0.95f),
                    speed * 0.75f,
                    (short)Mathf.Clamp(count / 2, 10, 28),
                    lifetime: 0.80f,
                    puffSize: 0.95f,
                    shapeRadius: 0.45f);
            }
            else
            {
                Color startCol = new Color(0.38f, 0.92f, 1.00f, 0.92f);
                Color endCol = new Color(0.16f, 0.48f, 0.98f, 0.85f);
                RPEvolutionVfx.SpawnGlowBurst(
                    worldPos,
                    startCol,
                    endCol,
                    speed * 0.78f,
                    count,
                    lifetime: 0.58f,
                    baseSize: 0.20f,
                    horizontalCircle: false,
                    shapeRadius: 0.42f,
                    gravity: -0.12f,
                    stretchStreaks: true);

                if (count >= 40)
                {
                    RPEvolutionVfx.SpawnExpandingGroundWave(
                        worldPos - Vector3.up * 0.85f,
                        new Color(0.32f, 0.88f, 1.00f, 0.78f),
                        maxRadius: 3.6f,
                        duration: 0.55f,
                        startWidth: 0.24f);
                }
            }
        }

        // ====================================================================
        // HARMONY PATCHES FOR SORCERER EVOLUTION
        // ====================================================================

        // 1. Register Coven Ward Co-op RPC on Player Awake
        [HarmonyPatch(typeof(Character), "Awake")]
        public static class Patch_Character_Awake_SorcererEvolutionRpcs
        {
            public static void Postfix(Character __instance)
            {
                Player p = __instance as Player;
                if (p == null) return;
                ZNetView nv = RPPlayerClassManager.GetNetView(p);
                if (nv == null || !nv.IsValid()) return;

                nv.Register<float>(RpcApplyCovenWard, delegate (long sender, float dur)
                {
                    ApplyCovenWardLocal(p, dur);
                });
            }
        }

        // 2. Arcane Shield Damage Absorption (-30% flat, remaining 70% absorbed by Eitr at 1 Eitr = 2.5 Dmg)
        //    & UltA Passive Arcane Ward (-15% incoming damage while Eitr >= 50%)!
        [HarmonyPatch(typeof(Character), "ApplyDamage")]
        public static class Patch_Character_ApplyDamage_SorcererArcaneShield
        {
            [HarmonyPriority(Priority.High)]
            public static bool Prefix(Character __instance, HitData hit)
            {
                if (__instance == null || hit == null || __instance != Player.m_localPlayer) return true;
                Player p = __instance as Player;
                if (p == null || p.IsDead()) return true;

                float rawTotal = hit.GetTotalDamage();
                if (rawTotal <= 0.05f || rawTotal >= 40000f) return true; // Never block /die suicide!
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Sorcerer) return true;

                // UltA ("Supreme Archon"): -15% incoming damage while current Eitr >= 50%!
                if (RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeUltA) &&
                    p.GetMaxEitr() > 1f && (p.GetEitr() / p.GetMaxEitr()) >= 0.50f)
                {
                    SE_RPClass.ScaleCombatDamageOnly(ref hit.m_damage, 0.85f);
                }

                if (!HasArcaneShieldActive(p)) return true;

                // Arcane Shield:
                // 1) Reduce all incoming damage by 30%
                SE_RPClass.ScaleCombatDamageOnly(ref hit.m_damage, 0.70f);
                float remainingDmg = hit.GetTotalDamage();
                if (remainingDmg <= 0.05f) return false;

                // 2) Absorb remaining damage with Eitr at 1 Eitr = 2.5 Damage!
                float curEitr = p.GetEitr();
                if (curEitr > 0.1f)
                {
                    float eitrNeeded = remainingDmg / 2.5f;
                    if (curEitr >= eitrNeeded)
                    {
                        p.UseEitr(eitrNeeded);
                        if (Time.time - s_lastShieldSparkTime >= 0.18f)
                        {
                            s_lastShieldSparkTime = Time.time;
                            SpawnArcaneBurstVfx(p.GetCenterPoint(), 4.5f, 18, false);
                        }
                        return false; // 100% of remaining damage absorbed by Eitr -> 0 HP lost!
                    }
                    else
                    {
                        float absorbedDmg = curEitr * 2.5f;
                        p.UseEitr(curEitr);
                        float passRatio = Mathf.Clamp01((remainingDmg - absorbedDmg) / remainingDmg);
                        SE_RPClass.ScaleCombatDamageOnly(ref hit.m_damage, passRatio);
                        if (Time.time - s_lastShieldSparkTime >= 0.18f)
                        {
                            s_lastShieldSparkTime = Time.time;
                            SpawnArcaneBurstVfx(p.GetCenterPoint(), 4.5f, 14, false);
                        }
                    }
                }

                return true;
            }
        }

        // 3. Eitr & Health Cost Reductions:
        //    - Arcane Shield Tier 2 ("Enlightenment"): -50% Eitr cost on all casts!
        //    - Branch B1 ("Bone Legion"): -20% Eitr & Health cost on Blood Magic staves!
        [HarmonyPatch(typeof(Attack), "GetAttackEitr", new Type[0])]
        public static class Patch_Attack_GetAttackEitr_SorcererEvolution
        {
            public static void Postfix(Attack __instance, ref float __result)
            {
                if (__result <= 0f || __instance == null || s_atkCharField == null) return;
                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Sorcerer) return;

                if (HasArcaneShieldActive(p) && RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeRelic2))
                {
                    __result *= 0.50f;
                }

                ItemDrop.ItemData wep = s_atkWeaponField != null ? s_atkWeaponField.GetValue(__instance) as ItemDrop.ItemData : null;
                if (wep != null && wep.m_shared != null && wep.m_shared.m_skillType == Skills.SkillType.BloodMagic &&
                    RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeB1))
                {
                    __result *= 0.80f;
                }
            }
        }

        [HarmonyPatch(typeof(Attack), "GetAttackHealth")]
        public static class Patch_Attack_GetAttackHealth_SorcererBoneLegion
        {
            public static void Postfix(Attack __instance, ref float __result)
            {
                if (__result <= 0f || __instance == null || s_atkCharField == null) return;
                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (!RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeB1)) return;

                __result *= 0.80f;
            }
        }

        // 4. Branch A1 ("Staff Resonance" +20% projectile speed & AoE) & Branch A2 ("Double Eitr Echo" +40% free cast surge)!
        [HarmonyPatch(typeof(Projectile), "Setup")]
        public static class Patch_Projectile_Setup_SorcererEvolution
        {
            public static void Prefix(Projectile __instance, Character owner, ref Vector3 velocity, HitData hitData, ItemDrop.ItemData item)
            {
                Player p = owner as Player;
                if (p == null || p != Player.m_localPlayer || __instance == null) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Sorcerer) return;

                Skills.SkillType sk = item != null && item.m_shared != null ? item.m_shared.m_skillType : __instance.m_skill;
                if (!IsMagicOrStaffAttack(item, sk)) return;

                if (RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeA1))
                {
                    velocity *= 1.20f;
                    if (__instance.m_aoe > 0f)
                    {
                        __instance.m_aoe *= 1.20f;
                    }
                }

                if (hitData != null &&
                    RPHarmonyPatches.SorcererFreeCastTracker.WasLastAttackFreeEcho &&
                    RPClassEvolutionManager.HasSorcererNode(p, RPClassEvolutionManager.NodeA2))
                {
                    SE_RPClass.ScaleCombatDamageOnly(ref hitData.m_damage, 1.40f);
                    SpawnArcaneBurstVfx(p.GetCenterPoint() + p.GetLookDir() * 0.8f, 6.5f, 24, false);
                }
            }
        }

        // 5. Branch B1 (+1 Max Skeletons) & UltB (+1 Max Skeletons = +2 total!) on Dead Raiser ("Воскрешатель"):
        //    In Valheim 1.0 (Ashlands+), StaffSkeleton enforces max skeletons in TWO places:
        //      a) SpawnAbility.m_maxSpawned (global prefab ceiling in loaded zones)
        //      b) SpawnAbility.m_setMaxInstancesFromWeaponLevel -> ZDOVars.s_maxInstances (= m_weapon.m_quality: 1..4)
        //         -> Tameable.Command -> Tameable.RPC_Command -> Tameable.UnsummonMaxInstances(int maxInstances).
        //    We BOTH write the boosted per-player cap (m_quality + bonusMax, e.g. 1 + 2 = 3) directly into the temporary
        //    SpawnAbility clone's cloned LevelUpSettings (so ZDOVars.s_maxInstances on the Skeleton's ZDO is natively 3
        //    even on dedicated servers!) AND enforce the floor in Tameable.UnsummonMaxInstances without double-adding!
        [HarmonyPatch(typeof(SpawnAbility), "Setup")]
        public static class Patch_SpawnAbility_Setup_BoneLegion
        {
            public static void Prefix(SpawnAbility __instance, Character owner, ItemDrop.ItemData item)
            {
                if (__instance == null) return;
                Player p = owner as Player;
                if (p == null) return;

                int bonusMax = RPClassEvolutionManager.GetSorcererBonusSkeletons(p);
                if (bonusMax <= 0) return;
                if (!DoesSpawnAbilitySummonSkeletons(__instance)) return;

                int weaponQuality = (item != null) ? Mathf.Max(1, item.m_quality) : 1;
                int targetMaxSpawns = weaponQuality + bonusMax;

                // 1) Raise global SpawnAbility ceiling on this temporary clone so it never blocks skeleton #2..#7
                if (__instance.m_maxSpawned > 0)
                {
                    if (__instance.m_setMaxInstancesFromWeaponLevel)
                    {
                        __instance.m_maxSpawned = Mathf.Max(__instance.m_maxSpawned + bonusMax, targetMaxSpawns * 4);
                    }
                    else
                    {
                        __instance.m_maxSpawned += bonusMax;
                    }
                }

                // 2) Bake targetMaxSpawns directly into a cloned m_levelUpSettings list on this temporary SpawnAbility clone
                //    so SpawnAbility.<Spawn>d__3.MoveNext writes ZDOVars.s_maxInstances = (weaponQuality + bonusMax) into ZDO!
                bool fromWeaponLevel = __instance.m_setMaxInstancesFromWeaponLevel;
                if (fromWeaponLevel || (__instance.m_levelUpSettings != null && __instance.m_levelUpSettings.Count > 0))
                {
                    List<SpawnAbility.LevelUpSettings> clonedList = new List<SpawnAbility.LevelUpSettings>();
                    if (__instance.m_levelUpSettings != null && __instance.m_levelUpSettings.Count > 0)
                    {
                        for (int i = 0; i < __instance.m_levelUpSettings.Count; i++)
                        {
                            SpawnAbility.LevelUpSettings src = __instance.m_levelUpSettings[i];
                            if (src == null) continue;
                            SpawnAbility.LevelUpSettings copy = new SpawnAbility.LevelUpSettings();
                            copy.m_skill = src.m_skill;
                            copy.m_skillLevel = src.m_skillLevel;
                            copy.m_setLevel = src.m_setLevel;
                            int baseSpawns = fromWeaponLevel ? weaponQuality : src.m_maxSpawns;
                            copy.m_maxSpawns = (baseSpawns > 0) ? (baseSpawns + bonusMax) : 0;
                            clonedList.Add(copy);
                        }
                    }
                    else if (fromWeaponLevel)
                    {
                        SpawnAbility.LevelUpSettings fallback = new SpawnAbility.LevelUpSettings();
                        fallback.m_skill = Skills.SkillType.BloodMagic;
                        fallback.m_skillLevel = 0;
                        fallback.m_setLevel = 1;
                        fallback.m_maxSpawns = targetMaxSpawns;
                        clonedList.Add(fallback);
                    }

                    __instance.m_levelUpSettings = clonedList;
                    __instance.m_setMaxInstancesFromWeaponLevel = false;
                }
            }
        }

        [HarmonyPatch(typeof(Tameable), "UnsummonMaxInstances")]
        public static class Patch_Tameable_UnsummonMaxInstances_BoneLegion
        {
            private static readonly FieldInfo s_tameCharField = typeof(Tameable).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly FieldInfo s_tameMonsterAiField = typeof(Tameable).GetField("m_monsterAI", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            public static void Prefix(Tameable __instance, ref int maxInstances)
            {
                if (__instance == null || maxInstances <= 0) return;

                Character ch = s_tameCharField != null
                    ? s_tameCharField.GetValue(__instance) as Character
                    : __instance.GetComponent<Character>();
                if (!IsSkeletonSummonCharacter(ch)) return;

                MonsterAI mai = s_tameMonsterAiField != null
                    ? s_tameMonsterAiField.GetValue(__instance) as MonsterAI
                    : __instance.GetComponent<MonsterAI>();
                if (mai == null) return;

                GameObject followObj = mai.GetFollowTarget();
                Player followPlayer = followObj != null ? followObj.GetComponent<Player>() : null;
                if (followPlayer == null) return;

                int bonusMax = RPClassEvolutionManager.GetSorcererBonusSkeletons(followPlayer);
                if (bonusMax > 0)
                {
                    // Newly spawned skeletons already have (weaponQuality + bonusMax) baked into ZDOVars.s_maxInstances by Setup;
                    // this floor upgrades any older skeletons summoned before unlocking B1/UltB without ever double-adding!
                    int minGuaranteed = 1 + bonusMax;
                    if (maxInstances < minGuaranteed)
                    {
                        maxInstances = minGuaranteed;
                    }
                }

                if (RPClassEvolutionManager.HasSorcererNode(followPlayer, RPClassEvolutionManager.NodeUltB))
                {
                    EmpowerSingleSkeleton(ch);
                }
            }
        }

        // 6. Branch B3 ("Blood Totem Reaper"): Corpse Explosion when a summoned Skeleton dies!
        [HarmonyPatch(typeof(Character), "OnDeath")]
        public static class Patch_Character_OnDeath_SorcererSkeletonExplosion
        {
            public static void Prefix(Character __instance)
            {
                if (__instance == null || __instance.IsPlayer()) return;
                Player local = Player.m_localPlayer;
                if (local == null || local.IsDead()) return;
                if (!RPClassEvolutionManager.HasSorcererNode(local, RPClassEvolutionManager.NodeB3)) return;

                if (IsFriendlySummonedSkeleton(__instance, local) &&
                    Vector3.Distance(local.transform.position, __instance.transform.position) <= 32f)
                {
                    TriggerNecroticSkeletonDeathBlast(__instance, local);
                }
            }
        }

        // 7. UltB ("Lord of Bones & Blood"): +25% Movement Speed on empowered Summoned Skeletons!
        [HarmonyPatch(typeof(Character), "GetRunSpeedFactor")]
        public static class Patch_Character_GetRunSpeedFactor_SorcererSkeletons
        {
            public static void Postfix(Character __instance, ref float __result)
            {
                if (__instance == null || __instance.IsPlayer()) return;
                SorcererSkeletonEmpowerComponent emp = __instance.GetComponent<SorcererSkeletonEmpowerComponent>();
                if (emp != null && emp.HasSpeedBoost)
                {
                    __result *= 1.25f;
                }
            }
        }

        [HarmonyPatch(typeof(Character), "GetJogSpeedFactor")]
        public static class Patch_Character_GetJogSpeedFactor_SorcererSkeletons
        {
            public static void Postfix(Character __instance, ref float __result)
            {
                if (__instance == null || __instance.IsPlayer()) return;
                SorcererSkeletonEmpowerComponent emp = __instance.GetComponent<SorcererSkeletonEmpowerComponent>();
                if (emp != null && emp.HasSpeedBoost)
                {
                    __result *= 1.25f;
                }
            }
        }
    }
}
