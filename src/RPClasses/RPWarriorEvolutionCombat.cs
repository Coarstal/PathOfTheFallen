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
    // WARRIOR EVOLUTION STATUS EFFECTS
    // ========================================================================
    public class SE_RPBattleHorn : StatusEffect
    {
        public override void ModifyAttack(Skills.SkillType skill, ref HitData hitData)
        {
            if (skill == Skills.SkillType.WoodCutting || skill == Skills.SkillType.Pickaxes) return;
            if (SE_RPClass.IsCombatMeleeSkill(skill) && !SE_RPClass.IsProjectileAttack(m_character))
            {
                // Berserker Rage: x2 (+100%) Melee Physical Damage!
                hitData.m_damage.m_damage *= 2.0f;
                hitData.m_damage.m_blunt *= 2.0f;
                hitData.m_damage.m_slash *= 2.0f;
                hitData.m_damage.m_pierce *= 2.0f;
            }
        }

        public override void ModifyArmorMods(ref float armor)
        {
            // Berserker Rage (both Tier I & Tier II): -30% Total Armor!
            armor *= 0.70f;
        }
    }

    public class SE_RPImmortalRage : StatusEffect
    {
    }

    public class SE_RPImmortalCooldown : StatusEffect
    {
    }

    public class SE_RPTitanShell : StatusEffect
    {
    }

    // ========================================================================
    // BLEED & ARMOR-SUNDER COMPONENTS ON ENEMIES
    // ========================================================================
    public class WarriorBleedEffectComponent : MonoBehaviour
    {
        private Character m_victim;
        private Character m_attacker;
        private float m_damagePerTick;
        private int m_ticksRemaining;
        private float m_tickTimer;

        public bool IsBleeding
        {
            get { return m_ticksRemaining > 0 && m_victim != null && !m_victim.IsDead(); }
        }

        public void ApplyBleed(Character victim, Character attacker, float totalBleedDamage)
        {
            m_victim = victim;
            m_attacker = attacker;
            m_ticksRemaining = 4;
            m_damagePerTick = Mathf.Max(0.8f, totalBleedDamage / 4f);
            if (m_tickTimer <= 0.05f || m_tickTimer > 1.0f)
            {
                m_tickTimer = 1.0f;
            }
        }

        private void Update()
        {
            if (m_victim == null || m_victim.IsDead() || m_ticksRemaining <= 0)
            {
                m_ticksRemaining = 0;
                return;
            }

            m_tickTimer -= Time.deltaTime;
            if (m_tickTimer <= 0f)
            {
                m_tickTimer = 1.0f;
                m_ticksRemaining--;
                TickBleed();
            }
        }

        private void TickBleed()
        {
            if (m_victim == null || m_victim.IsDead()) return;

            HitData hit = new HitData();
            hit.m_damage.m_slash = m_damagePerTick;
            hit.m_point = m_victim.GetCenterPoint();
            hit.m_dir = Vector3.up;
            hit.m_skill = Skills.SkillType.None; // Prevent bleed ticks from recursively counting as melee swings
            hit.m_ranged = false;
            if (m_attacker != null)
            {
                hit.SetAttacker(m_attacker);
            }

            RPWarriorEvolutionCombat.SpawnBloodBurstVfx(hit.m_point);
            m_victim.Damage(hit);
        }
    }

    public class WarriorValhallaSunderComponent : MonoBehaviour
    {
        public float ExpireTime;

        public bool IsActive
        {
            get { return Time.time < ExpireTime; }
        }
    }

    // ========================================================================
    // WARRIOR CLASS EVOLUTION COMBAT & RELIC MANAGER
    // ========================================================================
    public static class RPWarriorEvolutionCombat
    {
        public const string BattleHornEffectName = "SE_RPBattleHorn";
        public const string ImmortalRageEffectName = "SE_RPImmortalRage";
        public const string ImmortalCooldownEffectName = "SE_RPImmortalCooldown";
        public const string TitanShellEffectName = "SE_RPTitanShell";

        public const string RpcApplyBattleHorn = "CRP_RPC_BattleHorn";
        public const string ZdoValhallaSunderUntil = "CRP_ValhallaSunder";

        public static readonly int BattleHornHash = BattleHornEffectName.GetStableHashCode();
        public static readonly int ImmortalRageHash = ImmortalRageEffectName.GetStableHashCode();
        public static readonly int ImmortalCooldownHash = ImmortalCooldownEffectName.GetStableHashCode();
        public static readonly int TitanShellHash = TitanShellEffectName.GetStableHashCode();

        private static SE_RPBattleHorn s_battleHornPrefab;
        private static SE_RPImmortalRage s_immortalRagePrefab;
        private static SE_RPImmortalCooldown s_immortalCooldownPrefab;
        private static SE_RPTitanShell s_titanShellPrefab;

        private static float s_relicCooldownRemaining;
        private static int s_arterySwingCounter;
        private static float s_lastArteryCountTime;
        private static float s_lastSledgeFissureTime = -99f;
        private static bool s_bypassImmortalForIntentionalSuicide;

        // Track recently hit enemies for Call of Valhalla (+2s duration per kill)
        private static readonly Dictionary<int, float> s_recentWarriorHitTime = new Dictionary<int, float>();

        private static readonly FieldInfo s_secondaryAttackFlagField = typeof(Humanoid).GetField("m_currentAttackIsSecondary", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_staggerTimerField = typeof(Character).GetField("m_staggerTimer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_staggerDamageField = typeof(Character).GetField("m_staggerDamage", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_atkCharField = typeof(Attack).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_atkWeaponField = typeof(Attack).GetField("m_weapon", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.WarriorRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.WarriorRelicCooldown.Value)
                    : 600f;
            }
        }

        public static float RelicDuration
        {
            get
            {
                return RPClassConfig.WarriorRelicDuration != null
                    ? Mathf.Max(3f, RPClassConfig.WarriorRelicDuration.Value)
                    : 30f;
            }
        }

        public static bool HasBerserkerRageActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(BattleHornHash);
        }

        public static float GetActiveBerserkerRageRemaining(Player player)
        {
            if (player == null) return 0f;
            SEMan sem = player.GetSEMan();
            if (sem == null) return 0f;
            StatusEffect se = sem.GetStatusEffect(BattleHornHash);
            if (se == null) return 0f;
            return Mathf.Max(0f, se.GetRemaningTime());
        }

        public static void RegisterEvolutionStatusEffects()
        {
            s_battleHornPrefab = CreateCustomSE<SE_RPBattleHorn>(BattleHornEffectName, "$rp_se_battle_horn", "$rp_se_battle_horn_desc", RPIcons.GetEvolutionNodeIcon("war_relic1"), 30f);
            s_immortalRagePrefab = CreateCustomSE<SE_RPImmortalRage>(ImmortalRageEffectName, "$rp_se_immortal_rage", "$rp_se_immortal_rage_desc", RPIcons.GetEvolutionNodeIcon("war_ulta"), 4f);
            s_immortalCooldownPrefab = CreateCustomSE<SE_RPImmortalCooldown>(ImmortalCooldownEffectName, "$rp_se_immortal_cd", "$rp_se_immortal_cd_desc", RPIcons.GetEvolutionNodeIcon("war_immortal_cd"), 180f);
            s_titanShellPrefab = CreateCustomSE<SE_RPTitanShell>(TitanShellEffectName, "$rp_se_titan_shell", "$rp_se_titan_shell_desc", RPIcons.GetEvolutionNodeIcon("war_ultb"), 3f);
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

        public static void OnWarriorTreeReset(Player player)
        {
            SE_RPBraveHeart.ClampStacksToCurrentMax(player);
            if (player != null)
            {
                SEMan sem = player.GetSEMan();
                if (sem != null)
                {
                    if (sem.HaveStatusEffect(BattleHornHash)) sem.RemoveStatusEffect(BattleHornHash, true);
                    if (sem.HaveStatusEffect(TitanShellHash)) sem.RemoveStatusEffect(TitanShellHash, true);
                }
            }
        }

        public static bool HasImmortalRageActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(ImmortalRageHash);
        }

        public static bool HasTitanShellActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(TitanShellHash);
        }

        public static bool IsTargetBleeding(Character target)
        {
            if (target == null) return false;
            WarriorBleedEffectComponent comp = target.GetComponent<WarriorBleedEffectComponent>();
            return comp != null && comp.IsBleeding;
        }

        public static bool IsTargetValhallaSundered(Character target)
        {
            if (target == null) return false;
            WarriorValhallaSunderComponent comp = target.GetComponent<WarriorValhallaSunderComponent>();
            if (comp != null && comp.IsActive) return true;

            ZNetView nv = RPPlayerClassManager.GetNetView(target);
            if (nv != null && nv.IsValid() && nv.GetZDO() != null && ZNet.instance != null)
            {
                double until = nv.GetZDO().GetFloat(ZdoValhallaSunderUntil, 0f);
                if (until > 0.01 && ZNet.instance.GetTimeSeconds() < until)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// True when a Warrior with NodeB2 ("Sundering Swing") is mid-animation of a Heavy 2H Secondary Attack
        /// (or a 2H Sledge primary slam). Grants Hyperarmor against Stagger!
        /// </summary>
        public static bool IsInHeavySunderingSwing(Player player)
        {
            if (player == null || !player.InAttack()) return false;
            if (!RPClassEvolutionManager.HasWarriorNode(player, RPClassEvolutionManager.NodeB2)) return false;

            ItemDrop.ItemData weapon = RPClassEvolutionManager.GetEquippedRightWeapon(player);
            if (!RPClassEvolutionManager.IsHeavyTwoHandedMelee(weapon)) return false;

            bool isSec = s_secondaryAttackFlagField != null && (bool)s_secondaryAttackFlagField.GetValue(player);
            if (isSec) return true;

            if (RPClassEvolutionManager.IsTwoHandedSledgeWithoutSecondary(weapon))
            {
                return true;
            }
            return false;
        }

        public static bool IsGameplayInputFreeForHotkey(Player local)
        {
            if (local == null || local.IsDead() || local.InCutscene() || local.IsTeleporting() || local.InIntro())
            {
                return false;
            }
            if (RPClassSelectionUI.IsOpen || RPClassTreeUI.IsOpen) return false;
            if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible()) return false;
            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            if (StoreGui.IsVisible() || Minimap.IsOpen()) return false;
            return true;
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }

            RPKnightEvolutionCombat.UpdateLocalPlayerTick(local, dt);
            RPThiefEvolutionCombat.UpdateLocalPlayerTick(local, dt);
            RPHunterEvolutionCombat.UpdateLocalPlayerTick(local, dt);
            RPSorcererEvolutionCombat.UpdateLocalPlayerTick(local, dt);
            RPBeggarEvolutionCombat.UpdateLocalPlayerTick(local, dt);

            if (local == null) return;

            // Open Class Skill Tree hotkey (default K)
            KeyCode treeKey = RPClassConfig.OpenClassTreeHotkey != null ? RPClassConfig.OpenClassTreeHotkey.Value : KeyCode.K;
            if (treeKey != KeyCode.None && Input.GetKeyDown(treeKey))
            {
                if (RPClassTreeUI.IsOpen)
                {
                    RPClassTreeUI.Close();
                    return;
                }
                if (IsGameplayInputFreeForHotkey(local) && !InventoryGui.IsVisible())
                {
                    RPClassTreeUI.Open();
                    return;
                }
            }

            // Activate Class Relic hotkey (default Z) — ignore Alt/Ctrl combinations (e.g. ExtraSlots Alt+Z)!
            KeyCode relicKey = RPClassConfig.ClassRelicHotkey != null ? RPClassConfig.ClassRelicHotkey.Value : KeyCode.Z;
            if (relicKey != KeyCode.None && Input.GetKeyDown(relicKey))
            {
                bool hasMod = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ||
                              Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (!hasMod && IsGameplayInputFreeForHotkey(local) && !InventoryGui.IsVisible())
                {
                    TryActivateClassRelic(local);
                }
            }
        }

        public static void TryActivateClassRelic(Player local)
        {
            if (local == null) return;
            RPClassType cls = RPPlayerClassManager.GetPlayerClass(local);
            if (cls == RPClassType.Knight)
            {
                RPKnightEvolutionCombat.TryActivateOrCancelKnightRelic(local);
                return;
            }
            if (cls == RPClassType.Thief)
            {
                RPThiefEvolutionCombat.TryActivateThiefRelic(local);
                return;
            }
            if (cls == RPClassType.Hunter)
            {
                RPHunterEvolutionCombat.TryActivateOrCancelHunterRelic(local);
                return;
            }
            if (cls == RPClassType.Sorcerer)
            {
                RPSorcererEvolutionCombat.TryActivateSorcererRelic(local);
                return;
            }
            if (cls == RPClassType.Beggar)
            {
                RPBeggarEvolutionCombat.TryActivateBeggarRelic(local);
                return;
            }
            if (cls != RPClassType.Warrior) return;

            if (!RPClassEvolutionManager.HasWarriorNode(local, RPClassEvolutionManager.NodeRelic1))
            {
                return;
            }

            // Second [Z] press while Berserker Rage is active -> cancel early!
            if (HasBerserkerRageActive(local))
            {
                SEMan sem = local.GetSEMan();
                if (sem != null)
                {
                    sem.RemoveStatusEffect(BattleHornHash, false);
                }
                return;
            }

            if (s_relicCooldownRemaining > 0.05f)
            {
                return;
            }

            s_relicCooldownRemaining = RelicMaxCooldown;
            ExecuteWarriorBerserkerRage(local);
        }

        private static void ExecuteWarriorBerserkerRage(Player caster)
        {
            if (caster == null) return;

            ClearCharacterStagger(caster);
            SE_RPBraveHeart.GrantFullOnslaughtStacks(caster);

            bool awakened = RPClassEvolutionManager.HasWarriorNode(caster, RPClassEvolutionManager.NodeRelic2);
            SpawnWarHornWaveVfx(caster.transform.position, awakened: awakened);
            if (GameCamera.instance != null)
            {
                GameCamera.instance.AddShake(caster.transform.position, 5.5f, 0.8f, false);
            }

            SEMan sem = caster.GetSEMan();
            if (sem != null && s_battleHornPrefab != null)
            {
                s_battleHornPrefab.m_icon = RPIcons.GetEvolutionNodeIcon(awakened ? "war_relic2" : "war_relic1");
                s_battleHornPrefab.m_tooltip = awakened ? "$rp_se_battle_horn_up_desc" : "$rp_se_battle_horn_desc";
                float dur = RelicDuration;

                StatusEffect added = sem.AddStatusEffect(s_battleHornPrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_icon = s_battleHornPrefab.m_icon;
                    added.m_tooltip = s_battleHornPrefab.m_tooltip;
                    added.m_ttl = dur;
                    added.ResetTime();
                }
            }
        }

        public static void ApplyBattleHornBuffLocal(Player target, float durationSeconds)
        {
            if (target == null || target.IsDead()) return;
            SEMan sem = target.GetSEMan();
            if (sem == null) return;

            StatusEffect existing = sem.GetStatusEffect(BattleHornHash);
            if (existing != null)
            {
                existing.m_ttl = durationSeconds;
                existing.ResetTime();
                return;
            }

            if (s_battleHornPrefab != null)
            {
                StatusEffect added = sem.AddStatusEffect(s_battleHornPrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_ttl = durationSeconds;
                    added.ResetTime();
                }
            }
        }

        public static void TriggerImmortalBerserkerProc(Player player)
        {
            if (player == null) return;
            SEMan sem = player.GetSEMan();
            if (sem == null) return;

            ClearCharacterStagger(player);
            SE_RPBraveHeart.GrantFullOnslaughtStacks(player);

            if (s_immortalRagePrefab != null)
            {
                StatusEffect rage = sem.AddStatusEffect(s_immortalRagePrefab, true, 0, 0f);
                if (rage != null)
                {
                    rage.m_ttl = 4.0f;
                    rage.ResetTime();
                }
            }

            float cdSec = RPClassConfig.WarriorImmortalCooldown != null
                ? Mathf.Max(15f, RPClassConfig.WarriorImmortalCooldown.Value)
                : 180f;

            if (s_immortalCooldownPrefab != null)
            {
                StatusEffect cd = sem.AddStatusEffect(s_immortalCooldownPrefab, true, 0, 0f);
                if (cd != null)
                {
                    cd.m_ttl = cdSec;
                    cd.ResetTime();
                }
            }

            SpawnWarHornWaveVfx(player.transform.position, awakened: true);
            if (GameCamera.instance != null)
            {
                GameCamera.instance.AddShake(player.transform.position, 8f, 1.4f, false);
            }

            if (Localization.instance != null)
            {
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$rp_msg_immortal_proc"), 0, RPIcons.GetEvolutionNodeIcon("war_ulta"));
            }
        }

        public static void ApplyTitanShellLocal(Player player)
        {
            if (player == null || player.IsDead()) return;
            SEMan sem = player.GetSEMan();
            if (sem == null || s_titanShellPrefab == null) return;

            StatusEffect existing = sem.GetStatusEffect(TitanShellHash);
            if (existing != null)
            {
                existing.m_ttl = 3.0f;
                existing.ResetTime();
                return;
            }

            StatusEffect added = sem.AddStatusEffect(s_titanShellPrefab, true, 0, 0f);
            if (added != null)
            {
                added.m_ttl = 3.0f;
                added.ResetTime();
            }
        }

        public static void RegisterMeleeHitForArteriesAndKills(Player attacker, Character victim, float postResPhysicalDealt)
        {
            if (attacker == null || victim == null || victim.IsPlayer()) return;

            // Record recent hit so if victim dies within 6s, Call of Valhalla extends Battle Horn by +2s!
            s_recentWarriorHitTime[victim.GetInstanceID()] = Time.time;

            if (!RPClassEvolutionManager.HasWarriorNode(attacker, RPClassEvolutionManager.NodeA3)) return;

            float now = Time.time;
            if (now - s_lastArteryCountTime >= 0.08f)
            {
                s_lastArteryCountTime = now;
                s_arterySwingCounter++;
            }

            if (s_arterySwingCounter >= 4)
            {
                s_arterySwingCounter = 0;
                float totalBleed = Mathf.Max(3.2f, postResPhysicalDealt * 0.30f);
                WarriorBleedEffectComponent bleed = victim.GetComponent<WarriorBleedEffectComponent>();
                if (bleed == null) bleed = victim.gameObject.AddComponent<WarriorBleedEffectComponent>();
                bleed.ApplyBleed(victim, attacker, totalBleed);
                SpawnBloodBurstVfx(victim.GetCenterPoint());
            }
        }

        public static void NotifyCharacterDied(Character deadChar)
        {
            if (deadChar == null) return;
            s_recentWarriorHitTime.Remove(deadChar.GetInstanceID());
        }

        public static bool HasAwakenedBerserkerRageHyperarmor(Player p)
        {
            return p != null && HasBerserkerRageActive(p) && RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeRelic2);
        }

        public static void ClearCharacterStagger(Character ch)
        {
            if (ch == null) return;
            if (s_staggerTimerField != null) s_staggerTimerField.SetValue(ch, 0f);
            if (s_staggerDamageField != null) s_staggerDamageField.SetValue(ch, 0f);
        }

        public static void ExecuteSunderingShockwave(Player attacker, ItemDrop.ItemData weapon, bool triggerTitanEarthquake)
        {
            if (attacker == null || weapon == null) return;

            Vector3 forward = attacker.GetLookDir();
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = attacker.transform.forward;
            forward.Normalize();

            Vector3 origin = attacker.transform.position + Vector3.up * 0.25f;
            SpawnGroundFissureVfx(origin, forward, triggerTitanEarthquake);

            if (triggerTitanEarthquake && GameCamera.instance != null)
            {
                GameCamera.instance.AddShake(attacker.transform.position, 6f, 0.9f, false);
            }

            if (!RPClassEvolutionManager.HasWarriorNode(attacker, RPClassEvolutionManager.NodeB2)) return;

            HitData.DamageTypes baseWeaponDmg = weapon.GetDamage();
            SE_RPClass.ScaleCombatDamageOnly(ref baseWeaponDmg, 0.50f); // 50% of weapon damage
            // Ensure tree/rock terrain damage is zeroed so shockwave only hurts enemies cleanly
            baseWeaponDmg.m_chop = 0f;
            baseWeaponDmg.m_pickaxe = 0f;

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == attacker || ch.IsDead()) continue;
                if (!BaseAI.IsEnemy(attacker, ch)) continue;

                Vector3 toEnemy = ch.transform.position - attacker.transform.position;
                float vertDiff = Mathf.Abs(toEnemy.y);
                toEnemy.y = 0f;
                float dist = toEnemy.magnitude;

                if (dist > 4.8f || vertDiff > 2.8f) continue;
                if (dist > 0.8f && Vector3.Dot(forward, toEnemy.normalized) < 0.25f) continue;

                HitData shockHit = new HitData();
                shockHit.m_damage = baseWeaponDmg.Clone();
                shockHit.m_point = ch.GetCenterPoint();
                shockHit.m_dir = forward;
                shockHit.m_pushForce = 12f;
                shockHit.m_staggerMultiplier = 1.25f;
                shockHit.m_skill = Skills.SkillType.None;
                shockHit.SetAttacker(attacker);

                ch.Damage(shockHit);
            }
        }

        // ====================================================================
        // VFX / SFX HELPERS (Using ZNetScene vanilla prefabs + clean fallback particles)
        // ====================================================================
        public static void SpawnWarHornWaveVfx(Vector3 pos, bool awakened)
        {
            if (ZNetScene.instance != null)
            {
                // Authentic Viking horn / battle roar audio + shockwave dust
                string[] sfxCandidates = new string[] { "sfx_gdking_scream", "sfx_bonemass_alert", "sfx_sledge_iron_hit" };
                for (int i = 0; i < sfxCandidates.Length; i++)
                {
                    GameObject sfx = ZNetScene.instance.GetPrefab(sfxCandidates[i]);
                    if (sfx != null)
                    {
                        UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.2f, Quaternion.identity);
                        break;
                    }
                }
            }

            // Procedural crimson-gold expanding ring particles
            GameObject go = new GameObject("Coarstal_WarHornWaveVFX");
            go.transform.position = pos + Vector3.up * 0.35f;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Particles/Standard Unlit");
                if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
                if (sh != null)
                {
                    Material mat = new Material(sh);
                    mat.color = awakened ? new Color(1.0f, 0.38f, 0.22f, 0.9f) : new Color(0.95f, 0.22f, 0.18f, 0.85f);
                    psr.material = mat;
                }
            }

            var main = ps.main;
            main.loop = false;
            main.startLifetime = 0.65f;
            main.startSpeed = awakened ? 14f : 11f;
            main.startSize = awakened ? 0.38f : 0.28f;
            main.startColor = awakened ? new Color(1.0f, 0.55f, 0.20f, 0.95f) : new Color(0.95f, 0.24f, 0.20f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)(awakened ? 72 : 48)) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            ps.Play();
            UnityEngine.Object.Destroy(go, 1.5f);
        }

        public static void SpawnGroundFissureVfx(Vector3 origin, Vector3 forward, bool earthquake)
        {
            if (ZNetScene.instance != null)
            {
                GameObject sledgeVfx = ZNetScene.instance.GetPrefab("vfx_sledge_iron_hit");
                if (sledgeVfx == null) sledgeVfx = ZNetScene.instance.GetPrefab("vfx_sledge_hit");
                if (sledgeVfx != null)
                {
                    UnityEngine.Object.Instantiate(sledgeVfx, origin + forward * 1.8f, Quaternion.LookRotation(forward));
                    if (earthquake)
                    {
                        UnityEngine.Object.Instantiate(sledgeVfx, origin + forward * 3.8f, Quaternion.LookRotation(forward));
                    }
                }

                GameObject sledgeSfx = ZNetScene.instance.GetPrefab("sfx_sledge_iron_hit");
                if (sledgeSfx != null)
                {
                    UnityEngine.Object.Instantiate(sledgeSfx, origin + forward * 1.8f, Quaternion.identity);
                }
            }
        }

        public static void SpawnBloodBurstVfx(Vector3 pos)
        {
            if (ZNetScene.instance != null)
            {
                GameObject blood = ZNetScene.instance.GetPrefab("vfx_BloodHit");
                if (blood != null)
                {
                    UnityEngine.Object.Instantiate(blood, pos, Quaternion.identity);
                    return;
                }
            }
        }

        // ====================================================================
        // HARMONY PATCHES FOR WARRIOR EVOLUTION
        // ====================================================================

        // 1. Register Battle Horn Co-op RPC on Player Awake
        [HarmonyPatch(typeof(Character), "Awake")]
        public static class Patch_Character_Awake_WarriorRelicRpc
        {
            public static void Postfix(Character __instance)
            {
                Player p = __instance as Player;
                if (p == null) return;
                ZNetView nv = RPPlayerClassManager.GetNetView(p);
                if (nv == null || !nv.IsValid()) return;

                nv.Register<float>(RpcApplyBattleHorn, delegate (long sender, float dur)
                {
                    ApplyBattleHornBuffLocal(p, dur);
                });
            }
        }

        // 2. Branch A1: -15% Melee Stamina Cost with Dual-Wield or 1H without Shield
        [HarmonyPatch(typeof(Attack), "GetAttackStamina", new Type[0])]
        public static class Patch_Attack_GetAttackStamina_WarriorWhirlwind
        {
            public static void Postfix(Attack __instance, ref float __result)
            {
                if (__result <= 0f || __instance == null || s_atkCharField == null) return;
                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || !RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeA1)) return;
                if (__instance.m_attackType == Attack.AttackType.Projectile) return;

                ItemDrop.ItemData weapon = s_atkWeaponField != null ? s_atkWeaponField.GetValue(__instance) as ItemDrop.ItemData : null;
                if (RPClassEvolutionManager.QualifiesForWhirlwindBlades(p, weapon))
                {
                    __result *= 0.85f;
                }
            }
        }

        // 3. Branch A2: Movement Slow Immunity while <= 65% HP
        [HarmonyPatch(typeof(SEMan), "ApplyStatusEffectSpeedMods")]
        public static class Patch_SEMan_ApplyStatusEffectSpeedMods_WarriorUnstoppable
        {
            public static void Prefix(float speed, out float __state)
            {
                __state = speed;
            }

            public static void Postfix(Character ___m_character, ref float speed, float __state)
            {
                Player p = ___m_character as Player;
                if (p == null || p.IsEncumbered() || __state <= 0f) return;
                if (!RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeA2)) return;

                float thresh = SE_RPBraveHeart.GetEffectiveThreshold(p);
                if (p.GetHealthPercentage() <= thresh)
                {
                    float bonus = Mathf.Max(0f, RPClassConfig.WarriorBraveHeartMoveSpeedBonus.Value);
                    float expectedMinSpeed = p.IsSwimming()
                        ? __state * (1f + bonus * 0.5f)
                        : __state * (1f + bonus);

                    if (speed < expectedMinSpeed)
                    {
                        speed = expectedMinSpeed;
                    }
                }
            }
        }

        // 4. Branch UltA: Immortal Berserker Cheat-Death (clamps HP to 1 on fatal hit & during 4s Immortal Rage)
        [HarmonyPatch(typeof(Character), "ApplyDamage")]
        public static class Patch_Character_ApplyDamage_SuicideDetect
        {
            public static void Prefix(Character __instance, HitData hit)
            {
                if (__instance == Player.m_localPlayer && hit != null && hit.GetTotalDamage() >= 40000f)
                {
                    s_bypassImmortalForIntentionalSuicide = true;
                }
            }

            public static void Finalizer(Character __instance)
            {
                if (__instance == Player.m_localPlayer)
                {
                    s_bypassImmortalForIntentionalSuicide = false;
                }
            }
        }

        [HarmonyPatch(typeof(Character), "SetHealth")]
        public static class Patch_Character_SetHealth_ImmortalBerserker
        {
            public static void Prefix(Character __instance, ref float health)
            {
                if (health > 0f || s_bypassImmortalForIntentionalSuicide) return;
                Player p = __instance as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Warrior) return;

                // Already inside 4s Immortal Rage -> never fall below 1 HP!
                if (HasImmortalRageActive(p))
                {
                    health = 1f;
                    return;
                }

                // Trigger Immortal Berserker if UltA is unlocked and not on 180s cooldown!
                if (RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeUltA))
                {
                    SEMan sem = p.GetSEMan();
                    if (sem != null && !sem.HaveStatusEffect(ImmortalCooldownHash))
                    {
                        health = 1f;
                        TriggerImmortalBerserkerProc(p);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Character), "CheckDeath")]
        public static class Patch_Character_CheckDeath_ImmortalBerserker
        {
            public static bool Prefix(Character __instance)
            {
                if (s_bypassImmortalForIntentionalSuicide) return true;
                Player p = __instance as Player;
                if (p != null && p == Player.m_localPlayer && HasImmortalRageActive(p))
                {
                    if (p.GetHealth() < 1f)
                    {
                        p.SetHealth(1f);
                    }
                    return false;
                }
                return true;
            }
        }

        // 5. Branch B2 (Hyperarmor during Heavy 2H Secondary / Sledge Slam) & UltA (Stagger immunity in Immortal Rage)
        [HarmonyPatch(typeof(Character), "Stagger")]
        public static class Patch_Character_Stagger_WarriorHyperarmor
        {
            public static bool Prefix(Character __instance)
            {
                Player p = __instance as Player;
                if (p == null) return true;
                if (HasImmortalRageActive(p) || IsInHeavySunderingSwing(p) || HasAwakenedBerserkerRageHyperarmor(p))
                {
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Character), "AddStaggerDamage")]
        public static class Patch_Character_AddStaggerDamage_WarriorHyperarmor
        {
            public static bool Prefix(Character __instance)
            {
                Player p = __instance as Player;
                if (p == null) return true;
                if (HasImmortalRageActive(p) || IsInHeavySunderingSwing(p) || HasAwakenedBerserkerRageHyperarmor(p))
                {
                    return false;
                }
                return true;
            }
        }

        // 6. Branch B2 (Ground Fissure Shockwave) & UltB (Titan Shell -25% dmg for 3s) on Attack Trigger
        [HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
        public static class Patch_Attack_OnAttackTrigger_WarriorTitan
        {
            public static void Postfix(Attack __instance)
            {
                if (__instance == null || s_atkCharField == null) return;
                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Warrior) return;

                bool hasB2 = RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeB2);
                bool hasUltB = RPClassEvolutionManager.HasWarriorNode(p, RPClassEvolutionManager.NodeUltB);
                if (!hasB2 && !hasUltB) return;

                ItemDrop.ItemData weapon = s_atkWeaponField != null ? s_atkWeaponField.GetValue(__instance) as ItemDrop.ItemData : null;
                if (!RPClassEvolutionManager.IsHeavyTwoHandedMelee(weapon)) return;

                bool isSec = s_secondaryAttackFlagField != null && (bool)s_secondaryAttackFlagField.GetValue(p);
                bool isSledgePrimary = !isSec && RPClassEvolutionManager.IsTwoHandedSledgeWithoutSecondary(weapon);

                if (!isSec && !isSledgePrimary) return;

                if (isSledgePrimary)
                {
                    if (Time.time - s_lastSledgeFissureTime < 1.8f) return;
                    s_lastSledgeFissureTime = Time.time;
                }

                if (hasUltB)
                {
                    ApplyTitanShellLocal(p);
                }

                ExecuteSunderingShockwave(p, weapon, hasUltB);
            }
        }

        // 7. Branch UltB: Remove Heavy Two-Handed Weapon Movement Speed Penalty!
        [HarmonyPatch(typeof(Player), "GetEquipmentMovementModifier")]
        public static class Patch_Player_GetEquipmentMovementModifier_Titan
        {
            public static void Postfix(Player __instance, ref float __result)
            {
                if (__instance == null) return;
                if (!RPClassEvolutionManager.HasWarriorNode(__instance, RPClassEvolutionManager.NodeUltB)) return;

                ItemDrop.ItemData right = RPClassEvolutionManager.GetEquippedRightWeapon(__instance);
                if (RPClassEvolutionManager.IsHeavyTwoHandedMelee(right) && right.m_shared != null && right.m_shared.m_movementModifier < 0f)
                {
                    __result -= right.m_shared.m_movementModifier;
                }
            }
        }

        // 8. Call of Valhalla (+2s Battle Horn duration on enemy death)
        [HarmonyPatch(typeof(Character), "OnDeath")]
        public static class Patch_Character_OnDeath_WarriorValhalla
        {
            public static void Prefix(Character __instance)
            {
                NotifyCharacterDied(__instance);
            }
        }
    }
}
