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
    // HUNTER EVOLUTION STATUS EFFECTS
    // ========================================================================
    public class SE_RPDeadEye : StatusEffect
    {
        public override void ModifyAttack(Skills.SkillType skill, ref HitData hitData)
        {
            if (skill == Skills.SkillType.WoodCutting || skill == Skills.SkillType.Pickaxes) return;
            bool isThrownSpear = (skill == Skills.SkillType.Spears && SE_RPClass.IsProjectileAttack(m_character));
            if (SE_RPClass.IsRangedSkill(skill) || isThrownSpear)
            {
                // Dead Eye: +45% Ranged & Thrown Spear damage!
                SE_RPClass.ScaleCombatDamageOnly(ref hitData.m_damage, 1.45f);
            }
        }

        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            Player p = character as Player;
            // Tier I has -20% move speed; Tier II ("Piercing Sight") removes the speed penalty completely!
            if (p != null && !RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeRelic2))
            {
                if (character.IsSwimming())
                {
                    speed = Mathf.Max(0f, speed - baseSpeed * 0.10f);
                }
                else
                {
                    speed = Mathf.Max(0f, speed - baseSpeed * 0.20f);
                }
            }
        }
    }

    public class SE_RPWildHuntFury : StatusEffect
    {
        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            if (character != null && character.IsSwimming())
            {
                speed += baseSpeed * 0.10f;
            }
            else
            {
                speed += baseSpeed * 0.20f;
            }
        }

        public override void ModifyDodgeStaminaUsage(float baseStaminaUse, ref float staminaUse)
        {
            staminaUse = Mathf.Max(0f, staminaUse - baseStaminaUse * 0.25f);
        }
    }

    // ========================================================================
    // HUNTER PROJECTILE PIERCE / SPEAR RETURN / CELESTIAL VOLLEY TRACKER
    // ========================================================================
    public class HunterProjectileComponent : MonoBehaviour
    {
        public Player Owner;
        public Vector3 LaunchPos;
        public int RemainingPierces;
        public bool IsEmpoweredComboShot;
        public bool FiredDuringDeadEye;
        public bool TriggerCelestialVolley;
        public bool AutoReturnSpear;
        public bool TriggerWildHuntLightning;
        public float BaseWeaponDamage;
        public readonly HashSet<int> AlreadyHitIds = new HashSet<int>();
    }

    // ========================================================================
    // ENEMY SNARE / CELESTIAL SLOW COMPONENT
    // ========================================================================
    public class HunterEnemySlowComponent : MonoBehaviour
    {
        public float ExpireTime;
        public float SpeedMultiplier = 1f; // 0f = rooted, 0.65f = -35% slow, 0.75f = -25% slow

        public bool IsActive
        {
            get { return Time.time < ExpireTime && SpeedMultiplier < 0.99f; }
        }

        public void ApplySlow(float speedMult, float duration)
        {
            float clamped = Mathf.Clamp(speedMult, 0f, 1f);
            if (!IsActive || clamped <= SpeedMultiplier)
            {
                SpeedMultiplier = clamped;
            }
            float targetExp = Time.time + duration;
            if (targetExp > ExpireTime)
            {
                ExpireTime = targetExp;
            }
        }
    }

    // ========================================================================
    // DEPLOYED HUNTING SNARE TRAP (BRANCH B2)
    // ========================================================================
    public class HunterSnareTrapZone : MonoBehaviour
    {
        public Player Owner;
        public float TrapDamage = 20f;
        public bool InflictBleed;
        private float m_expireTime;
        private float m_armTime;
        private bool m_triggered;

        public void Init(Player owner, float damage, bool inflictBleed)
        {
            Owner = owner;
            TrapDamage = Mathf.Max(6f, damage);
            InflictBleed = inflictBleed;
            m_armTime = Time.time + 0.15f;
            m_expireTime = Time.time + 10.0f;
        }

        private void Update()
        {
            if (m_triggered || Time.time >= m_expireTime)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time < m_armTime || Owner == null) return;

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == Owner || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(Owner, ch)) continue;

                float dist = Vector3.Distance(transform.position, ch.transform.position);
                if (dist <= 2.6f)
                {
                    TriggerSnare(ch);
                    return;
                }
            }
        }

        private void TriggerSnare(Character primaryTarget)
        {
            m_triggered = true;
            Vector3 center = transform.position;
            RPHunterEvolutionCombat.SpawnEmeraldBurstVfx(center + Vector3.up * 0.35f, 7.5f, 36);
            RPHunterEvolutionCombat.PlayTrapSnapAudio(center);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == Owner || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(Owner, ch)) continue;

                if (Vector3.Distance(center, ch.transform.position) > 3.2f) continue;

                bool isChampOrBoss = ch.IsBoss() || CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(ch);
                HunterEnemySlowComponent slow = ch.GetComponent<HunterEnemySlowComponent>();
                if (slow == null) slow = ch.gameObject.AddComponent<HunterEnemySlowComponent>();

                // Root normal foes (0% speed) for 3s; slow Champions/Bosses by 35% (0.65x speed) for 3s!
                slow.ApplySlow(isChampOrBoss ? 0.65f : 0.0f, 3.0f);

                HitData hit = new HitData();
                hit.m_damage.m_pierce = TrapDamage;
                hit.m_point = ch.GetCenterPoint();
                hit.m_dir = Vector3.up;
                hit.m_staggerMultiplier = 1.25f;
                hit.m_skill = Skills.SkillType.None;
                if (Owner != null) hit.SetAttacker(Owner);
                ch.Damage(hit);

                if (InflictBleed && !ch.IsDead() && Owner != null)
                {
                    WarriorBleedEffectComponent bleed = ch.GetComponent<WarriorBleedEffectComponent>();
                    if (bleed == null) bleed = ch.gameObject.AddComponent<WarriorBleedEffectComponent>();
                    bleed.ApplyBleed(ch, Owner, TrapDamage * 0.50f);
                }
            }

            Destroy(gameObject);
        }
    }

    // ========================================================================
    // HUNTER CLASS EVOLUTION COMBAT & RELIC MANAGER
    // ========================================================================
    public static class RPHunterEvolutionCombat
    {
        public const string DeadEyeEffectName = "SE_RPDeadEye";
        public const string WildHuntFuryEffectName = "SE_RPWildHuntFury";
        public const short VariantDeadEyePierceIgnore = 71;
        public const short VariantDeadEyeEmpoweredWeakSpot = 72;

        internal static HunterProjectileComponent s_activeHittingProjectile;

        public static readonly int DeadEyeHash = DeadEyeEffectName.GetStableHashCode();
        public static readonly int WildHuntFuryHash = WildHuntFuryEffectName.GetStableHashCode();
        private static readonly int WetEffectHash = "Wet".GetStableHashCode();
        private static readonly int FrostEffectHash = "Frost".GetStableHashCode();
        private static readonly int ColdEffectHash = "Cold".GetStableHashCode();
        private static readonly int TaredEffectHash = "Tared".GetStableHashCode();

        private static SE_RPDeadEye s_deadEyePrefab;
        private static SE_RPWildHuntFury s_wildHuntPrefab;

        private static float s_relicCooldownRemaining;
        private static float s_lastTrapDropTime = -99f;

        private static readonly FieldInfo s_atkCharField = typeof(Attack).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_projOwnerField = typeof(Projectile).GetField("m_owner", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_projSpawnItemField = typeof(Projectile).GetField("m_spawnItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_projVelField = typeof(Projectile).GetField("m_vel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_seTimeField = typeof(StatusEffect).GetField("m_time", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.HunterRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.HunterRelicCooldown.Value)
                    : 600f;
            }
        }

        public static float RelicDuration
        {
            get
            {
                return RPClassConfig.HunterRelicDuration != null
                    ? Mathf.Max(3f, RPClassConfig.HunterRelicDuration.Value)
                    : 30f;
            }
        }

        public static void RegisterEvolutionStatusEffects()
        {
            s_deadEyePrefab = CreateCustomSE<SE_RPDeadEye>(
                DeadEyeEffectName,
                "$rp_se_dead_eye",
                "$rp_se_dead_eye_desc",
                RPIcons.GetEvolutionNodeIcon("hunter_relic1"),
                30f);

            s_wildHuntPrefab = CreateCustomSE<SE_RPWildHuntFury>(
                WildHuntFuryEffectName,
                "$rp_se_wild_hunt",
                "$rp_se_wild_hunt_desc",
                RPIcons.GetEvolutionNodeIcon("hunter_ultb"),
                4.0f);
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

        public static void OnHunterTreeReset(Player player)
        {
            if (player != null)
            {
                SEMan sem = player.GetSEMan();
                if (sem != null)
                {
                    if (sem.HaveStatusEffect(DeadEyeHash)) sem.RemoveStatusEffect(DeadEyeHash, true);
                    if (sem.HaveStatusEffect(WildHuntFuryHash)) sem.RemoveStatusEffect(WildHuntFuryHash, true);
                }
            }
        }

        public static bool HasDeadEyeActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(DeadEyeHash);
        }

        public static float GetActiveDeadEyeRemaining(Player player)
        {
            if (player == null) return 0f;
            SEMan sem = player.GetSEMan();
            if (sem == null) return 0f;
            StatusEffect se = sem.GetStatusEffect(DeadEyeHash);
            if (se == null) return 0f;
            return Mathf.Max(0f, se.GetRemaningTime());
        }

        public static bool IsTargetSlowedOrSnared(Character target)
        {
            if (target == null) return false;
            HunterEnemySlowComponent slow = target.GetComponent<HunterEnemySlowComponent>();
            if (slow != null && slow.IsActive) return true;

            SEMan sem = target.GetSEMan();
            if (sem != null)
            {
                if (sem.HaveStatusEffect(FrostEffectHash) ||
                    sem.HaveStatusEffect(ColdEffectHash) ||
                    sem.HaveStatusEffect(TaredEffectHash))
                {
                    return true;
                }
            }
            return false;
        }

        public static void ApplyWildHuntFuryBuff(Player hunter)
        {
            if (hunter == null || hunter.IsDead() || s_wildHuntPrefab == null) return;
            SEMan sem = hunter.GetSEMan();
            if (sem == null) return;

            StatusEffect existing = sem.GetStatusEffect(WildHuntFuryHash);
            if (existing != null)
            {
                existing.m_ttl = 4.0f;
                existing.ResetTime();
                return;
            }

            StatusEffect added = sem.AddStatusEffect(s_wildHuntPrefab, true, 0, 0f);
            if (added != null)
            {
                added.m_ttl = 4.0f;
                added.ResetTime();
            }
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }

            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Hunter) return;

            // Branch B3 ("Master of the Wild Trail"): Wet debuff decays 2x faster!
            if (RPClassEvolutionManager.HasHunterNode(local, RPClassEvolutionManager.NodeB3) && s_seTimeField != null)
            {
                SEMan sem = local.GetSEMan();
                if (sem != null)
                {
                    StatusEffect wet = sem.GetStatusEffect(WetEffectHash);
                    if (wet != null && wet.m_ttl > 0f)
                    {
                        float curT = (float)s_seTimeField.GetValue(wet);
                        s_seTimeField.SetValue(wet, curT + dt);
                    }
                }
            }
        }

        public static void TryActivateOrCancelHunterRelic(Player local)
        {
            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Hunter) return;
            if (!RPClassEvolutionManager.HasHunterNode(local, RPClassEvolutionManager.NodeRelic1)) return;

            // Second [Z] press cancels Dead Eye early!
            if (HasDeadEyeActive(local))
            {
                SEMan sem = local.GetSEMan();
                if (sem != null)
                {
                    sem.RemoveStatusEffect(DeadEyeHash, false);
                }
                return;
            }

            if (s_relicCooldownRemaining > 0.05f)
            {
                return;
            }

            s_relicCooldownRemaining = RelicMaxCooldown;
            ExecuteDeadEye(local);
        }

        private static void ExecuteDeadEye(Player caster)
        {
            if (caster == null) return;

            RPWarriorEvolutionCombat.ClearCharacterStagger(caster);

            bool awakened = RPClassEvolutionManager.HasHunterNode(caster, RPClassEvolutionManager.NodeRelic2);
            SEMan sem = caster.GetSEMan();
            if (sem != null && s_deadEyePrefab != null)
            {
                s_deadEyePrefab.m_icon = RPIcons.GetEvolutionNodeIcon(awakened ? "hunter_relic2" : "hunter_relic1");
                s_deadEyePrefab.m_tooltip = awakened ? "$rp_se_dead_eye_up_desc" : "$rp_se_dead_eye_desc";
                float dur = RelicDuration;

                StatusEffect added = sem.AddStatusEffect(s_deadEyePrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_icon = s_deadEyePrefab.m_icon;
                    added.m_tooltip = s_deadEyePrefab.m_tooltip;
                    added.m_ttl = dur;
                    added.ResetTime();
                }
            }

            SpawnEmeraldBurstVfx(caster.GetCenterPoint(), awakened ? 10.5f : 8.0f, 44);
            PlayHawkFocusAudio(caster.transform.position);
        }

        public static void TriggerCelestialVolleyAt(Player hunter, Vector3 hitPoint, float baseWepDmg)
        {
            if (hunter == null) return;
            SpawnEmeraldBurstVfx(hitPoint + Vector3.up * 1.4f, 9.5f, 48);

            float volleyDmg = Mathf.Max(8f, baseWepDmg * 0.50f);
            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == hunter || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(hunter, ch)) continue;

                if (Vector3.Distance(hitPoint, ch.transform.position) > 4.5f) continue;

                HunterEnemySlowComponent slow = ch.GetComponent<HunterEnemySlowComponent>();
                if (slow == null) slow = ch.gameObject.AddComponent<HunterEnemySlowComponent>();
                slow.ApplySlow(0.75f, 4.0f); // -25% slow for 4s (works on Champions too!)

                HitData volleyHit = new HitData();
                volleyHit.m_damage.m_pierce = volleyDmg;
                volleyHit.m_point = ch.GetCenterPoint();
                volleyHit.m_dir = Vector3.down;
                volleyHit.m_skill = Skills.SkillType.None;
                volleyHit.m_ranged = true;
                if (HasDeadEyeActive(hunter))
                {
                    volleyHit.m_variant = VariantDeadEyePierceIgnore;
                }
                volleyHit.SetAttacker(hunter);
                ch.Damage(volleyHit);
            }
        }

        public static void TriggerWildHuntSpearLightningLine(Player hunter, Vector3 start, Vector3 end, float baseWepDmg)
        {
            if (hunter == null) return;
            Vector3 seg = end - start;
            float segLen = seg.magnitude;
            if (segLen < 0.2f)
            {
                seg = hunter.GetLookDir() * 5.0f;
                segLen = 5.0f;
            }
            Vector3 dir = seg / segLen;

            SpawnEmeraldBurstVfx(end, 8.5f, 36);
            float lightningDmg = Mathf.Max(8f, baseWepDmg * 0.45f);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == hunter || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(hunter, ch)) continue;

                Vector3 p = ch.GetCenterPoint();
                float t = Mathf.Clamp(Vector3.Dot(p - start, dir), 0f, Mathf.Max(6.0f, segLen));
                Vector3 closest = start + dir * t;
                if (Vector3.Distance(p, closest) > 2.2f) continue;

                HitData bolt = new HitData();
                bolt.m_damage.m_lightning = lightningDmg;
                bolt.m_point = p;
                bolt.m_dir = dir;
                bolt.m_staggerMultiplier = 1.6f;
                bolt.m_skill = Skills.SkillType.None;
                bolt.SetAttacker(hunter);
                ch.Damage(bolt);

                if (!ch.IsDead() && !ch.IsBoss() && !CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(ch))
                {
                    ch.Stagger(dir);
                }
            }
        }

        public static void ReturnThrownSpearToHand(Player hunter, ItemDrop.ItemData spearItem)
        {
            if (hunter == null || spearItem == null) return;

            Inventory inv = hunter.GetInventory();
            if (inv != null && inv.AddItem(spearItem))
            {
                if (!hunter.IsDead())
                {
                    ItemDrop.ItemData curRight = RPClassEvolutionManager.GetEquippedRightWeapon(hunter);
                    if (curRight == null)
                    {
                        hunter.EquipItem(spearItem, false);
                    }
                }
                return;
            }

            // Fallback if inventory somehow completely full: drop directly at player's feet
            if (spearItem.m_dropPrefab != null)
            {
                ItemDrop.DropItem(spearItem, 1, hunter.transform.position + Vector3.up * 0.8f, Quaternion.identity);
            }
        }

        // ====================================================================
        // VFX & AUDIO HELPERS
        // ====================================================================
        private static void PlayHawkFocusAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] sfxNames = new string[] { "sfx_bow_fire", "sfx_equip_start" };
            for (int i = 0; i < sfxNames.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(sfxNames[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.2f, Quaternion.identity);
                    break;
                }
            }
        }

        public static void PlayTrapSnapAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] sfxNames = new string[] { "sfx_metal_shield_blocked", "sfx_axe_hit" };
            for (int i = 0; i < sfxNames.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(sfxNames[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 0.4f, Quaternion.identity);
                    break;
                }
            }
        }

        public static void SpawnEmeraldBurstVfx(Vector3 worldPos, float speed, short count)
        {
            RPEvolutionVfx.SpawnGlowBurst(
                worldPos,
                new Color(0.38f, 1.00f, 0.62f, 0.94f),
                new Color(0.12f, 0.72f, 0.42f, 0.85f),
                speed * 0.80f,
                count,
                lifetime: 0.54f,
                baseSize: 0.19f,
                horizontalCircle: false,
                shapeRadius: 0.35f,
                gravity: -0.06f,
                stretchStreaks: true);

            if (count >= 40)
            {
                RPEvolutionVfx.SpawnExpandingGroundWave(
                    worldPos - Vector3.up * 0.85f,
                    new Color(0.32f, 0.98f, 0.56f, 0.76f),
                    maxRadius: 3.5f,
                    duration: 0.52f,
                    startWidth: 0.22f);
            }
        }

        // ====================================================================
        // HARMONY PATCHES FOR HUNTER EVOLUTION
        // ====================================================================

        // 1. Ammo Refund: 100% free arrows/bolts during Dead Eye, or 35% passive free ammo with NodeA2!
        [HarmonyPatch(typeof(Attack), "UseAmmo")]
        public static class Patch_Attack_UseAmmo_HunterAmmoMastery
        {
            public static void Postfix(Attack __instance, bool __result, ItemDrop.ItemData ammoItem)
            {
                if (!__result || __instance == null || ammoItem == null || s_atkCharField == null) return;
                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Hunter) return;

                bool freeDeadEye = HasDeadEyeActive(p);
                bool freePassive = !freeDeadEye &&
                                   RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeA2) &&
                                   (UnityEngine.Random.value < 0.35f);

                if (!freeDeadEye && !freePassive) return;

                Inventory inv = p.GetInventory();
                if (inv == null) return;

                if (ammoItem.m_stack > 0 && inv.ContainsItem(ammoItem))
                {
                    ammoItem.m_stack++;
                }
                else
                {
                    ItemDrop.ItemData restored = ammoItem.Clone();
                    restored.m_stack = 1;
                    inv.AddItem(restored);
                }
            }
        }

        // 2. Projectile Setup:
        //    - NodeA1: +30% arrow/bolt velocity
        //    - NodeB1: +30% thrown spear damage & mark for auto-return to hand
        //    - Dead Eye Tier 2 (NodeRelic2): +1 enemy pierce
        //    - NodeA2: empowered combo shot pierces all enemies in line!
        //    - NodeUltA: empowered shot calls Celestial Arrow Volley!
        [HarmonyPatch(typeof(Projectile), "Setup")]
        public static class Patch_Projectile_Setup_HunterEvolution
        {
            public static void Prefix(Character owner, ref Vector3 velocity, HitData hitData, ItemDrop.ItemData item)
            {
                Player p = owner as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Hunter) return;

                Skills.SkillType sk = item != null && item.m_shared != null ? item.m_shared.m_skillType : Skills.SkillType.None;

                // NodeA1 ("Taut Bowstring"): +30% velocity for Bows & Crossbows
                if ((sk == Skills.SkillType.Bows || sk == Skills.SkillType.Crossbows) &&
                    RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeA1))
                {
                    velocity *= 1.30f;
                }

                // NodeB1 ("Returning Harpoon"): +30% damage on thrown spears
                if (sk == Skills.SkillType.Spears && hitData != null &&
                    RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeB1))
                {
                    SE_RPClass.ScaleCombatDamageOnly(ref hitData.m_damage, 1.30f);
                }
            }

            public static void Postfix(Projectile __instance, Character owner, ItemDrop.ItemData item)
            {
                if (__instance == null) return;
                Player p = owner as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Hunter) return;

                Skills.SkillType sk = __instance.m_skill;
                if (sk != Skills.SkillType.Bows && sk != Skills.SkillType.Crossbows && sk != Skills.SkillType.Spears) return;

                HunterProjectileComponent hpc = __instance.gameObject.GetComponent<HunterProjectileComponent>();
                if (hpc == null) hpc = __instance.gameObject.AddComponent<HunterProjectileComponent>();

                hpc.Owner = p;
                hpc.LaunchPos = __instance.transform.position;
                hpc.BaseWeaponDamage = Mathf.Max(8f, __instance.m_damage.GetTotalDamage());

                bool wasEmpowered = RPHarmonyPatches.HunterConsecutiveShotTracker.WasProjectileEmpowered(__instance.GetInstanceID());
                hpc.IsEmpoweredComboShot = wasEmpowered;
                hpc.FiredDuringDeadEye = HasDeadEyeActive(p);

                int pierces = 0;
                if (sk == Skills.SkillType.Bows || sk == Skills.SkillType.Crossbows)
                {
                    if (HasDeadEyeActive(p) && RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeRelic2))
                    {
                        pierces = Mathf.Max(pierces, 1);
                    }
                    if (wasEmpowered && RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeA2))
                    {
                        pierces = Mathf.Max(pierces, 12);
                    }
                }
                hpc.RemainingPierces = pierces;
                hpc.TriggerCelestialVolley = wasEmpowered && RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeUltA);
                hpc.AutoReturnSpear = (sk == Skills.SkillType.Spears) && RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeB1);
                hpc.TriggerWildHuntLightning = (sk == Skills.SkillType.Spears) && RPClassEvolutionManager.HasHunterNode(p, RPClassEvolutionManager.NodeUltB);
            }
        }

        // 3. Projectile Hit: Piercing Shots, Celestial Volley, Wild Hunt Spear Lightning & Auto-Return Spear!
        [HarmonyPatch(typeof(Projectile), "OnHit")]
        public static class Patch_Projectile_OnHit_HunterEvolution
        {
            [HarmonyPriority(Priority.High)]
            public static bool Prefix(Projectile __instance, Collider collider, Vector3 hitPoint, bool water)
            {
                if (__instance == null) return true;
                HunterProjectileComponent hpc = __instance.GetComponent<HunterProjectileComponent>();
                if (hpc == null || hpc.Owner == null) return true;
                s_activeHittingProjectile = hpc;

                if (!water && collider != null)
                {
                    GameObject hitObj = Projectile.FindHitObject(collider);
                    Character hitChar = hitObj != null ? hitObj.GetComponent<Character>() : null;

                    if (hitChar != null && hitChar != hpc.Owner)
                    {
                        // Ignore secondary bone colliders of an enemy we already pierced through!
                        if (hpc.AlreadyHitIds.Contains(hitChar.GetInstanceID()))
                        {
                            s_activeHittingProjectile = null;
                            return false;
                        }

                        if (hpc.TriggerCelestialVolley)
                        {
                            hpc.TriggerCelestialVolley = false;
                            TriggerCelestialVolleyAt(hpc.Owner, hitPoint, hpc.BaseWeaponDamage);
                        }

                        if (hpc.RemainingPierces > 0)
                        {
                            hpc.AlreadyHitIds.Add(hitChar.GetInstanceID());
                            hpc.RemainingPierces--;

                            RPHarmonyPatches.HunterConsecutiveShotTracker.OnProjectileHitCollider(__instance, collider, water);

                            Vector3 vel = s_projVelField != null ? (Vector3)s_projVelField.GetValue(__instance) : __instance.transform.forward * 20f;
                            HitData pierceHit = new HitData();
                            pierceHit.m_damage = __instance.m_damage.Clone();
                            pierceHit.m_point = hitPoint;
                            pierceHit.m_dir = vel.normalized;
                            pierceHit.m_pushForce = __instance.m_attackForce;
                            pierceHit.m_backstabBonus = __instance.m_backstabBonus;
                            pierceHit.m_staggerMultiplier = 1f;
                            pierceHit.m_ranged = true;
                            pierceHit.m_skill = __instance.m_skill;
                            if (hpc.FiredDuringDeadEye || HasDeadEyeActive(hpc.Owner))
                            {
                                pierceHit.m_variant = hpc.IsEmpoweredComboShot
                                    ? VariantDeadEyeEmpoweredWeakSpot
                                    : VariantDeadEyePierceIgnore;
                            }
                            pierceHit.SetAttacker(hpc.Owner);

                            hitChar.Damage(pierceHit);
                            SpawnEmeraldBurstVfx(hitPoint, 5.0f, 16);

                            Collider[] myCols = __instance.GetComponentsInChildren<Collider>();
                            if (myCols != null)
                            {
                                for (int i = 0; i < myCols.Length; i++)
                                {
                                    if (myCols[i] != null) Physics.IgnoreCollision(myCols[i], collider, true);
                                }
                            }
                            s_activeHittingProjectile = null;
                            return false; // Keep flying through to hit enemies behind!
                        }
                    }
                }

                // Final impact: trigger Wild Hunt Spear Lightning & Auto-Return Spear to hand!
                if (hpc.TriggerWildHuntLightning)
                {
                    hpc.TriggerWildHuntLightning = false;
                    TriggerWildHuntSpearLightningLine(hpc.Owner, hpc.LaunchPos, hitPoint, hpc.BaseWeaponDamage);
                    ApplyWildHuntFuryBuff(hpc.Owner);
                }

                if (hpc.AutoReturnSpear && s_projSpawnItemField != null)
                {
                    ItemDrop.ItemData spearItem = s_projSpawnItemField.GetValue(__instance) as ItemDrop.ItemData;
                    if (spearItem != null)
                    {
                        s_projSpawnItemField.SetValue(__instance, null);
                        __instance.m_respawnItemOnHit = false;
                        ReturnThrownSpearToHand(hpc.Owner, spearItem);
                    }
                }

                return true;
            }

            public static Exception Finalizer(Exception __exception)
            {
                s_activeHittingProjectile = null;
                return __exception;
            }
        }

        // 3b. Tag Dead Eye ranged hits (serialized over RPC_Damage via HitData.m_variant)
        [HarmonyPatch(typeof(Character), "Damage", new Type[] { typeof(HitData) })]
        public static class Patch_Character_Damage_DeadEyeTag
        {
            public static void Prefix(Character __instance, HitData hit)
            {
                if (__instance == null || hit == null || __instance.IsPlayer()) return;

                HunterProjectileComponent hpc = s_activeHittingProjectile;
                bool deadEyeShot = false;
                bool empoweredX2 = false;

                if (hpc != null && hpc.Owner != null)
                {
                    if (hpc.FiredDuringDeadEye || HasDeadEyeActive(hpc.Owner))
                    {
                        deadEyeShot = true;
                        empoweredX2 = hpc.IsEmpoweredComboShot;
                    }
                }
                else
                {
                    Player local = Player.m_localPlayer;
                    if (local != null &&
                        RPPlayerClassManager.GetPlayerClass(local) == RPClassType.Hunter &&
                        HasDeadEyeActive(local) &&
                        hit.m_attacker == local.GetZDOID() &&
                        (hit.m_ranged || hit.m_skill == Skills.SkillType.Bows || hit.m_skill == Skills.SkillType.Crossbows))
                    {
                        deadEyeShot = true;
                    }
                }

                if (!deadEyeShot) return;

                if (empoweredX2)
                {
                    hit.m_variant = VariantDeadEyeEmpoweredWeakSpot;
                }
                else if (hit.m_variant == 0)
                {
                    hit.m_variant = VariantDeadEyePierceIgnore;
                }
            }
        }

        // 3c. Dead Eye Pierce Resistance Ignore (white 100% dmg) & Empowered x2 Weak-Spot (yellow 1.5x dmg)
        [HarmonyPatch]
        public static class Patch_HitData_ApplyResistance_DeadEye
        {
            static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HitData), "ApplyResistance",
                    new Type[] { typeof(HitData.DamageModifiers), typeof(HitData.DamageModifier).MakeByRefType() });
            }
            private static bool IsResistOrImmune(HitData.DamageModifier dm)
            {
                return dm == HitData.DamageModifier.Resistant ||
                       dm == HitData.DamageModifier.VeryResistant ||
                       dm == HitData.DamageModifier.SlightlyResistant ||
                       dm == HitData.DamageModifier.Immune ||
                       dm == HitData.DamageModifier.Ignore;
            }

            public static void Prefix(HitData __instance, ref HitData.DamageModifiers modifiers)
            {
                if (__instance == null) return;
                short v = __instance.m_variant;
                if (v != VariantDeadEyePierceIgnore && v != VariantDeadEyeEmpoweredWeakSpot) return;

                if (v == VariantDeadEyeEmpoweredWeakSpot)
                {
                    // Upgrade Pierce (and secondary physical components) to Weak (1.5x) unless already VeryWeak (2.0x)
                    if (modifiers.m_pierce != HitData.DamageModifier.VeryWeak)
                    {
                        modifiers.m_pierce = HitData.DamageModifier.Weak;
                    }
                    if (__instance.m_damage.m_blunt > 0f && modifiers.m_blunt != HitData.DamageModifier.VeryWeak && IsResistOrImmune(modifiers.m_blunt))
                    {
                        modifiers.m_blunt = HitData.DamageModifier.Weak;
                    }
                    if (__instance.m_damage.m_slash > 0f && modifiers.m_slash != HitData.DamageModifier.VeryWeak && IsResistOrImmune(modifiers.m_slash))
                    {
                        modifiers.m_slash = HitData.DamageModifier.Weak;
                    }
                }
                else
                {
                    // Regular Dead Eye shot: ignore any Pierce resistance/immunity -> Normal (100% white damage), preserving natural Weak/VeryWeak
                    if (IsResistOrImmune(modifiers.m_pierce))
                    {
                        modifiers.m_pierce = HitData.DamageModifier.Normal;
                    }
                }
            }

            public static void Postfix(HitData __instance, ref HitData.DamageModifier significantModifier)
            {
                if (__instance == null) return;
                short v = __instance.m_variant;
                if (v == VariantDeadEyeEmpoweredWeakSpot)
                {
                    // Always display crisp yellow Weak-Spot numbers for empowered x2 Dead Eye hits
                    if (significantModifier != HitData.DamageModifier.VeryWeak)
                    {
                        significantModifier = HitData.DamageModifier.Weak;
                    }
                }
                else if (v == VariantDeadEyePierceIgnore)
                {
                    // Always display crisp white Normal numbers instead of gray Resistant when Pierce resistance was ignored
                    if (IsResistOrImmune(significantModifier))
                    {
                        significantModifier = HitData.DamageModifier.Normal;
                    }
                }
            }
        }

        // 4. Branch B2 ("Hunting Snares"): Drop Snare Trap on Dodge Roll in combat (10s CD, or 5s CD with UltB)!
        [HarmonyPatch(typeof(Player), "Dodge")]
        public static class Patch_Player_Dodge_HunterSnareTrap
        {
            public static void Postfix(Player __instance)
            {
                if (__instance == null || __instance != Player.m_localPlayer || __instance.IsDead()) return;
                if (!__instance.InDodge()) return;
                if (!RPClassEvolutionManager.HasHunterNode(__instance, RPClassEvolutionManager.NodeB2)) return;

                bool hasUltB = RPClassEvolutionManager.HasHunterNode(__instance, RPClassEvolutionManager.NodeUltB);
                float cd = hasUltB ? 5.0f : 10.0f;
                if (Time.time - s_lastTrapDropTime < cd) return;

                s_lastTrapDropTime = Time.time;

                float wepDmg = 22f;
                ItemDrop.ItemData rightWep = RPClassEvolutionManager.GetEquippedRightWeapon(__instance);
                if (rightWep != null)
                {
                    wepDmg = Mathf.Max(14f, rightWep.GetDamage().GetTotalDamage() * 0.45f);
                }

                GameObject trapObj = new GameObject("Coarstal_HunterSnareTrap");
                trapObj.transform.position = __instance.transform.position + Vector3.up * 0.12f;
                HunterSnareTrapZone zone = trapObj.AddComponent<HunterSnareTrapZone>();
                zone.Init(__instance, wepDmg, hasUltB);

                SpawnEmeraldBurstVfx(trapObj.transform.position + Vector3.up * 0.2f, 3.5f, 18);
            }
        }

        // 5. Enforce Hunter Enemy Snare / Celestial Slow on Monsters & Champions!
        [HarmonyPatch(typeof(Character), "GetJogSpeedFactor")]
        public static class Patch_Character_GetJogSpeedFactor_HunterSnare
        {
            public static void Postfix(Character __instance, ref float __result)
            {
                if (__instance == null || __instance.IsPlayer()) return;
                HunterEnemySlowComponent slow = __instance.GetComponent<HunterEnemySlowComponent>();
                if (slow != null && slow.IsActive)
                {
                    __result *= slow.SpeedMultiplier;
                }
            }
        }

        [HarmonyPatch(typeof(Character), "GetRunSpeedFactor")]
        public static class Patch_Character_GetRunSpeedFactor_HunterSnare
        {
            public static void Postfix(Character __instance, ref float __result)
            {
                if (__instance == null || __instance.IsPlayer()) return;
                HunterEnemySlowComponent slow = __instance.GetComponent<HunterEnemySlowComponent>();
                if (slow != null && slow.IsActive)
                {
                    __result *= slow.SpeedMultiplier;
                }
            }
        }
    }
}
