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
    // KNIGHT EVOLUTION STATUS EFFECTS
    // ========================================================================
    public class SE_RPUltimateDefense : StatusEffect
    {
        public override void ModifyArmorMods(ref float armor)
        {
            // +200% of current armor (x3 total armor)!
            armor *= 3.0f;
        }
    }

    public class SE_RPKnightBulwarkAura : StatusEffect
    {
        public override void ModifyArmorMods(ref float armor)
        {
            // +15% total armor to nearby allies while Knight raises shield!
            armor *= 1.15f;
        }
    }

    // ========================================================================
    // TAUNT COMPONENT ON ENEMIES & CHAMPIONS
    // ========================================================================
    public class KnightTauntComponent : MonoBehaviour
    {
        public Player Taunter;
        public float ExpireTime;

        public bool IsActive
        {
            get
            {
                return Taunter != null && !Taunter.IsDead() && Time.time < ExpireTime;
            }
        }
    }

    // ========================================================================
    // KNIGHT CLASS EVOLUTION COMBAT & RELIC MANAGER
    // ========================================================================
    public static class RPKnightEvolutionCombat
    {
        public const string UltimateDefenseEffectName = "SE_RPUltimateDefense";
        public const string KnightBulwarkAuraEffectName = "SE_RPKnightBulwarkAura";

        public const string RpcApplyBulwarkAura = "CRP_RPC_KnightAura";
        public const string RpcApplyPaladinHeal = "CRP_RPC_PaladinHeal";

        public static readonly int UltimateDefenseHash = UltimateDefenseEffectName.GetStableHashCode();
        public static readonly int KnightBulwarkAuraHash = KnightBulwarkAuraEffectName.GetStableHashCode();

        // Vanilla elemental debuff hashes for Branch B3 ("Tempered in Wounds") cleanse on parry
        private static readonly int[] s_elementalDebuffHashes = new int[]
        {
            "Burning".GetStableHashCode(),
            "Poison".GetStableHashCode(),
            "Frost".GetStableHashCode(),
            "Tared".GetStableHashCode(),
            "Cold".GetStableHashCode(),
            "Smoked".GetStableHashCode()
        };

        private static SE_RPUltimateDefense s_ultDefensePrefab;
        private static SE_RPKnightBulwarkAura s_bulwarkAuraPrefab;

        private static float s_relicCooldownRemaining;
        private static float s_auraPulseTimer;
        private static int s_counterBashStacks;
        private static float s_lastBlockCountTime = -99f;
        private static float s_lastRiposteHealTime = -99f;
        private static float s_lastPaladinNovaTime = -99f;

        private static readonly MethodInfo s_getCurrentBlockerMethod = typeof(Humanoid).GetMethod("GetCurrentBlocker", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_atkCharField = typeof(Attack).GetField("m_character", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo s_aiSetAlertedMethod = typeof(MonsterAI).GetMethod("SetAlerted", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new Type[] { typeof(bool) }, null);
        private static readonly MethodInfo s_aiSetTargetMethod = typeof(MonsterAI).GetMethod("SetTarget", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new Type[] { typeof(Character) }, null);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.KnightRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.KnightRelicCooldown.Value)
                    : 600f;
            }
        }

        public static float RelicDuration
        {
            get
            {
                return RPClassConfig.KnightRelicDuration != null
                    ? Mathf.Max(3f, RPClassConfig.KnightRelicDuration.Value)
                    : 30f;
            }
        }

        public static int CounterBashStacks
        {
            get { return s_counterBashStacks; }
        }

        public static void RegisterEvolutionStatusEffects()
        {
            s_ultDefensePrefab = CreateCustomSE<SE_RPUltimateDefense>(
                UltimateDefenseEffectName,
                "$rp_se_ult_defense",
                "$rp_se_ult_defense_desc",
                RPIcons.GetEvolutionNodeIcon("knight_relic1"),
                30f);

            s_bulwarkAuraPrefab = CreateCustomSE<SE_RPKnightBulwarkAura>(
                KnightBulwarkAuraEffectName,
                "$rp_se_knight_aura",
                "$rp_se_knight_aura_desc",
                RPIcons.GetEvolutionNodeIcon("knight_a2"),
                2.2f);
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

        public static void OnKnightTreeReset(Player player)
        {
            s_counterBashStacks = 0;
            if (player != null)
            {
                SEMan sem = player.GetSEMan();
                if (sem != null)
                {
                    if (sem.HaveStatusEffect(UltimateDefenseHash)) sem.RemoveStatusEffect(UltimateDefenseHash, true);
                    if (sem.HaveStatusEffect(KnightBulwarkAuraHash)) sem.RemoveStatusEffect(KnightBulwarkAuraHash, true);
                }
            }
        }

        public static bool HasUltimateDefenseActive(Character ch)
        {
            if (ch == null) return false;
            SEMan sem = ch.GetSEMan();
            return sem != null && sem.HaveStatusEffect(UltimateDefenseHash);
        }

        public static float GetActiveUltimateDefenseRemaining(Player player)
        {
            if (player == null) return 0f;
            SEMan sem = player.GetSEMan();
            if (sem == null) return 0f;
            StatusEffect se = sem.GetStatusEffect(UltimateDefenseHash);
            if (se == null) return 0f;
            return Mathf.Max(0f, se.GetRemaningTime());
        }

        /// <summary>
        /// Returns the Knight's un-tripled equipment + passive armor so offensive armor-scaling skills
        /// (NodeA3 60% Shockwave, NodeB2 20%+15% Purifying Steel, NodeUltB 50% Paladin Nova)
        /// scale authentically with real armor without tripling into one-shots during Ultimate Defense!
        /// </summary>
        public static float GetKnightEquipmentArmorForScaling(Player player)
        {
            if (player == null) return 0f;
            float total = Mathf.Max(0f, player.GetBodyArmor());
            if (HasUltimateDefenseActive(player))
            {
                total /= 3.0f;
            }
            return total;
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }

            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Knight) return;

            // Branch A2 ("Shoulder to Shoulder"): pulse +15% Armor aura to allies within 8m while raising shield!
            if (RPClassEvolutionManager.HasKnightNode(local, RPClassEvolutionManager.NodeA2) && SE_RPClass.IsRaisingShield(local))
            {
                s_auraPulseTimer -= dt;
                if (s_auraPulseTimer <= 0f)
                {
                    s_auraPulseTimer = 0.60f;
                    PulseBulwarkAuraToAllies(local);
                }
            }
            else
            {
                s_auraPulseTimer = 0f;
            }
        }

        private static void PulseBulwarkAuraToAllies(Player knight)
        {
            List<Player> nearby = new List<Player>();
            Player.GetPlayersInRange(knight.transform.position, 8.0f, nearby);
            for (int i = 0; i < nearby.Count; i++)
            {
                Player ally = nearby[i];
                if (ally == null || ally == knight || ally.IsDead()) continue;

                ZNetView nv = RPPlayerClassManager.GetNetView(ally);
                if (nv != null && nv.IsValid() && !nv.IsOwner())
                {
                    nv.InvokeRPC(RpcApplyBulwarkAura, 2.2f);
                }
                else
                {
                    ApplyBulwarkAuraLocal(ally, 2.2f);
                }
            }
        }

        public static void ApplyBulwarkAuraLocal(Player target, float durationSeconds)
        {
            if (target == null || target.IsDead()) return;
            SEMan sem = target.GetSEMan();
            if (sem == null) return;

            StatusEffect existing = sem.GetStatusEffect(KnightBulwarkAuraHash);
            if (existing != null)
            {
                existing.m_ttl = durationSeconds;
                existing.ResetTime();
                return;
            }

            if (s_bulwarkAuraPrefab != null)
            {
                StatusEffect added = sem.AddStatusEffect(s_bulwarkAuraPrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_ttl = durationSeconds;
                    added.ResetTime();
                }
            }
        }

        public static void ApplyPaladinHealLocal(Player target, float healFraction)
        {
            if (target == null || target.IsDead()) return;
            float healAmount = Mathf.Max(2f, target.GetMaxHealth() * Mathf.Clamp01(healFraction));
            target.Heal(healAmount, true);
        }

        public static void TryActivateOrCancelKnightRelic(Player local)
        {
            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Knight) return;
            if (!RPClassEvolutionManager.HasKnightNode(local, RPClassEvolutionManager.NodeRelic1)) return;

            // Second [Z] press while Ultimate Defense is active -> cancel stance early!
            if (HasUltimateDefenseActive(local))
            {
                SEMan sem = local.GetSEMan();
                if (sem != null)
                {
                    sem.RemoveStatusEffect(UltimateDefenseHash, false);
                }
                PlayShieldBlockAudio(local.transform.position);
                return;
            }

            if (s_relicCooldownRemaining > 0.05f)
            {
                return;
            }

            s_relicCooldownRemaining = RelicMaxCooldown;
            ExecuteUltimateDefense(local);
        }

        private static void ExecuteUltimateDefense(Player caster)
        {
            if (caster == null) return;

            // 1) Clear active stagger & instantly restore +100 HP and +100 Stamina!
            RPWarriorEvolutionCombat.ClearCharacterStagger(caster);
            caster.Heal(100f, true);
            caster.AddStamina(100f);

            // 2) Apply Ultimate Defense (+200% Armor = x3, Knockback Immunity, 30s duration)
            bool awakened = RPClassEvolutionManager.HasKnightNode(caster, RPClassEvolutionManager.NodeRelic2);
            SEMan sem = caster.GetSEMan();
            if (sem != null && s_ultDefensePrefab != null)
            {
                s_ultDefensePrefab.m_icon = RPIcons.GetEvolutionNodeIcon(awakened ? "knight_relic2" : "knight_relic1");
                float dur = RelicDuration;
                StatusEffect added = sem.AddStatusEffect(s_ultDefensePrefab, true, 0, 0f);
                if (added != null)
                {
                    added.m_icon = s_ultDefensePrefab.m_icon;
                    added.m_ttl = dur;
                    added.ResetTime();
                }
            }

            // 3) Taunt all enemies & Hunt Champions within 12m onto the Knight!
            List<Character> allChars = Character.GetAllCharacters();
            for (int i = 0; i < allChars.Count; i++)
            {
                Character ch = allChars[i];
                if (ch == null || ch == caster || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(caster, ch)) continue;

                float dist = Vector3.Distance(caster.transform.position, ch.transform.position);
                if (dist > 12.0f) continue;

                KnightTauntComponent taunt = ch.GetComponent<KnightTauntComponent>();
                if (taunt == null) taunt = ch.gameObject.AddComponent<KnightTauntComponent>();
                taunt.Taunter = caster;
                taunt.ExpireTime = Time.time + 12.0f;

                MonsterAI ai = ch.GetComponent<MonsterAI>();
                if (ai != null)
                {
                    if (s_aiSetAlertedMethod != null) s_aiSetAlertedMethod.Invoke(ai, new object[] { true });
                    if (s_aiSetTargetMethod != null) s_aiSetTargetMethod.Invoke(ai, new object[] { caster });
                }

                SpawnShieldSparkVfx(ch.GetCenterPoint(), gold: true);
            }

            // 4) Fortress Bastion Ring VFX + Heavy Iron Slam SFX + subtle camera impact
            SpawnBastionActivationVfx(caster.transform.position, awakened);
            if (GameCamera.instance != null)
            {
                GameCamera.instance.AddShake(caster.transform.position, 5f, 0.75f, false);
            }
        }

        public static void OnSuccessfulKnightShieldBlock(Player knight, HitData hit, Character attacker, bool wasPerfectParry, bool forcedTowerParry)
        {
            if (knight == null || knight.IsDead()) return;

            Character realAttacker = attacker != null ? attacker : (hit != null ? hit.GetAttacker() : null);

            // 1) Branch A1 ("Living Fortress"): 50% Ranged Projectile Ricochet back at the shooter!
            if (hit != null && hit.m_ranged && RPClassEvolutionManager.HasKnightNode(knight, RPClassEvolutionManager.NodeA1))
            {
                if (realAttacker != null && realAttacker != knight && !realAttacker.IsDead())
                {
                    float reflected = hit.GetTotalDamage() * 0.50f;
                    if (reflected >= 0.5f)
                    {
                        Vector3 dirToShooter = realAttacker.transform.position - knight.transform.position;
                        if (dirToShooter.sqrMagnitude < 0.001f) dirToShooter = knight.transform.forward;
                        dirToShooter.Normalize();

                        HitData ricochet = new HitData();
                        ricochet.m_damage.m_pierce = reflected;
                        ricochet.m_point = realAttacker.GetCenterPoint();
                        ricochet.m_dir = dirToShooter;
                        ricochet.m_skill = Skills.SkillType.None;
                        ricochet.m_ranged = true;
                        ricochet.SetAttacker(knight);

                        realAttacker.Damage(ricochet);
                        SpawnShieldSparkVfx(realAttacker.GetCenterPoint(), gold: false);
                    }
                }
            }

            // 2) Branch A3 ("Crushing Retaliation"): charge +1 Counter-Bash stack per blocked hit (up to 3)!
            if (RPClassEvolutionManager.HasKnightNode(knight, RPClassEvolutionManager.NodeA3))
            {
                if (Time.time - s_lastBlockCountTime >= 0.06f)
                {
                    s_lastBlockCountTime = Time.time;
                    if (s_counterBashStacks < 3)
                    {
                        s_counterBashStacks++;
                    }
                }
            }

            if (!wasPerfectParry) return;

            // Extra metallic parry feedback when parrying with a Tower Shield (Colossus UltA)!
            if (forcedTowerParry)
            {
                PlayShieldBlockAudio(knight.GetCenterPoint());
                SpawnShieldSparkVfx(knight.GetCenterPoint() + knight.transform.forward * 0.65f, gold: true);
            }

            // 3) Branch B1 ("Blessed Riposte"): +12 HP and +15 Stamina on Perfect Parry!
            if (RPClassEvolutionManager.HasKnightNode(knight, RPClassEvolutionManager.NodeB1))
            {
                if (Time.time - s_lastRiposteHealTime >= 0.85f)
                {
                    s_lastRiposteHealTime = Time.time;
                    knight.Heal(12f, true);
                    knight.AddStamina(15f);
                }
            }

            // 4) Branch B3 ("Tempered in Wounds"): cleanse 1 elemental debuff & halve Combat Injury durations!
            if (RPClassEvolutionManager.HasKnightNode(knight, RPClassEvolutionManager.NodeB3))
            {
                CleanseOneElementalDebuff(knight);
                CoarstalsEnemyOverhaul.EnemyInjuryManager.HalveActiveInjuryDurations(knight);
            }

            // 5) Branch UltB ("Paladin of Ash and Light"): 8m Golden Nova (8% Max HP party heal + 50% Armor blast)!
            if (RPClassEvolutionManager.HasKnightNode(knight, RPClassEvolutionManager.NodeUltB))
            {
                if (Time.time - s_lastPaladinNovaTime >= 2.0f)
                {
                    s_lastPaladinNovaTime = Time.time;
                    ExecutePaladinGoldenNova(knight);
                }
            }
        }

        private static void CleanseOneElementalDebuff(Player knight)
        {
            SEMan sem = knight != null ? knight.GetSEMan() : null;
            if (sem == null) return;

            for (int i = 0; i < s_elementalDebuffHashes.Length; i++)
            {
                int hash = s_elementalDebuffHashes[i];
                if (sem.HaveStatusEffect(hash))
                {
                    sem.RemoveStatusEffect(hash, false);
                    break;
                }
            }
        }

        private static void ExecutePaladinGoldenNova(Player knight)
        {
            if (knight == null) return;

            Vector3 center = knight.transform.position;
            SpawnGoldenPaladinNovaVfx(center);

            // 1) Heal Knight + all allied Players within 8m for 8% of Max HP
            List<Player> allies = new List<Player>();
            Player.GetPlayersInRange(center, 8.0f, allies);
            for (int i = 0; i < allies.Count; i++)
            {
                Player ally = allies[i];
                if (ally == null || ally.IsDead()) continue;

                ZNetView nv = RPPlayerClassManager.GetNetView(ally);
                if (nv != null && nv.IsValid() && !nv.IsOwner())
                {
                    nv.InvokeRPC(RpcApplyPaladinHeal, 0.08f);
                }
                else
                {
                    ApplyPaladinHealLocal(ally, 0.08f);
                }
            }

            // 2) Blast enemies within 8m for 50% of equipment Armor (Blunt) + 25% Spirit burn vs Undead!
            float equipArmor = GetKnightEquipmentArmorForScaling(knight);
            float bluntDmg = Mathf.Max(6f, equipArmor * 0.50f);
            float spiritDmg = Mathf.Max(3f, equipArmor * 0.25f);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == knight || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(knight, ch)) continue;

                Vector3 diff = ch.transform.position - center;
                if (diff.magnitude > 8.0f) continue;

                Vector3 pushDir = new Vector3(diff.x, 0f, diff.z);
                if (pushDir.sqrMagnitude < 0.001f) pushDir = knight.transform.forward;
                pushDir.Normalize();

                HitData novaHit = new HitData();
                novaHit.m_damage.m_blunt = bluntDmg;
                novaHit.m_damage.m_spirit = spiritDmg;
                novaHit.m_point = ch.GetCenterPoint();
                novaHit.m_dir = pushDir;
                novaHit.m_pushForce = 14f;
                novaHit.m_staggerMultiplier = 1.35f;
                novaHit.m_skill = Skills.SkillType.None;
                novaHit.SetAttacker(knight);

                ch.Damage(novaHit);
            }
        }

        public static void ExecuteCrushingShieldShockwave(Player knight)
        {
            if (knight == null) return;

            Vector3 forward = knight.GetLookDir();
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = knight.transform.forward;
            forward.Normalize();

            Vector3 origin = knight.transform.position + Vector3.up * 0.35f;
            RPWarriorEvolutionCombat.SpawnGroundFissureVfx(origin, forward, false);
            SpawnShieldSparkVfx(origin + forward * 1.4f, gold: false);

            float equipArmor = GetKnightEquipmentArmorForScaling(knight);
            float shockBlunt = Mathf.Max(8f, equipArmor * 0.60f);

            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch == knight || ch.IsDead() || ch.IsPlayer()) continue;
                if (!BaseAI.IsEnemy(knight, ch)) continue;

                Vector3 toEnemy = ch.transform.position - knight.transform.position;
                float vertDiff = Mathf.Abs(toEnemy.y);
                toEnemy.y = 0f;
                float dist = toEnemy.magnitude;

                if (dist > 4.8f || vertDiff > 2.8f) continue;
                if (dist > 1.1f && Vector3.Dot(forward, toEnemy.normalized) < 0.18f) continue;

                HitData shockHit = new HitData();
                shockHit.m_damage.m_blunt = shockBlunt;
                shockHit.m_point = ch.GetCenterPoint();
                shockHit.m_dir = forward;
                shockHit.m_pushForce = 18f;
                shockHit.m_staggerMultiplier = 2.0f;
                shockHit.m_skill = Skills.SkillType.None;
                shockHit.SetAttacker(knight);

                ch.Damage(shockHit);

                // Guarantee immediate stagger on normal enemies!
                bool isChamp = CoarstalsEnemyOverhaul.ChampionSystem.IsChampion(ch);
                if (!ch.IsDead() && !ch.IsBoss() && !isChamp)
                {
                    ch.Stagger(forward);
                }
            }
        }

        // ====================================================================
        // VFX / SFX HELPERS
        // ====================================================================
        private static void PlayShieldBlockAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] candidates = new string[] { "sfx_metal_shield_blocked", "sfx_sledge_iron_hit", "sfx_sword_hit" };
            for (int i = 0; i < candidates.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(candidates[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.0f, Quaternion.identity);
                    break;
                }
            }
        }

        public static void SpawnBastionActivationVfx(Vector3 pos, bool awakened)
        {
            if (ZNetScene.instance != null)
            {
                string[] sfxCandidates = new string[] { "sfx_sledge_iron_hit", "sfx_metal_shield_blocked" };
                for (int i = 0; i < sfxCandidates.Length; i++)
                {
                    GameObject sfx = ZNetScene.instance.GetPrefab(sfxCandidates[i]);
                    if (sfx != null)
                    {
                        UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.0f, Quaternion.identity);
                        break;
                    }
                }

                GameObject sledgeVfx = ZNetScene.instance.GetPrefab("vfx_sledge_iron_hit");
                if (sledgeVfx != null)
                {
                    UnityEngine.Object.Instantiate(sledgeVfx, pos + Vector3.up * 0.15f, Quaternion.identity);
                }
            }

            SpawnExpandingRingParticles(
                pos + Vector3.up * 0.35f,
                awakened ? new Color(1.0f, 0.84f, 0.36f, 0.95f) : new Color(0.72f, 0.88f, 1.0f, 0.95f),
                12f,
                64);
        }

        public static void SpawnGoldenPaladinNovaVfx(Vector3 pos)
        {
            PlayShieldBlockAudio(pos);
            SpawnExpandingRingParticles(pos + Vector3.up * 0.85f, new Color(1.0f, 0.88f, 0.38f, 0.96f), 13.5f, 72);
        }

        public static void SpawnShieldSparkVfx(Vector3 pos, bool gold)
        {
            if (ZNetScene.instance != null)
            {
                GameObject blockedVfx = ZNetScene.instance.GetPrefab("vfx_blocked");
                if (blockedVfx != null)
                {
                    UnityEngine.Object.Instantiate(blockedVfx, pos, Quaternion.identity);
                }
            }

            SpawnExpandingRingParticles(
                pos,
                gold ? new Color(1.0f, 0.86f, 0.36f, 0.92f) : new Color(0.76f, 0.90f, 1.0f, 0.90f),
                5.5f,
                20);
        }

        private static void SpawnExpandingRingParticles(Vector3 worldPos, Color col, float speed, short count)
        {
            GameObject go = new GameObject("Coarstal_KnightRingVFX");
            go.transform.position = worldPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Particles/Standard Unlit");
                if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
                if (sh != null)
                {
                    Material mat = new Material(sh);
                    mat.color = col;
                    psr.material = mat;
                }
            }

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = speed;
            main.startSize = 0.30f;
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.45f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            ps.Play();
            UnityEngine.Object.Destroy(go, 1.4f);
        }

        // ====================================================================
        // HARMONY PATCHES FOR KNIGHT EVOLUTION
        // ====================================================================

        // 1. Register Co-op RPCs (Bulwark Aura + Paladin Golden Nova Heal)
        [HarmonyPatch(typeof(Character), "Awake")]
        public static class Patch_Character_Awake_KnightEvolutionRpcs
        {
            public static void Postfix(Character __instance)
            {
                Player p = __instance as Player;
                if (p == null) return;
                ZNetView nv = RPPlayerClassManager.GetNetView(p);
                if (nv == null || !nv.IsValid()) return;

                nv.Register<float>(RpcApplyBulwarkAura, delegate (long sender, float dur)
                {
                    ApplyBulwarkAuraLocal(p, dur);
                });

                nv.Register<float>(RpcApplyPaladinHeal, delegate (long sender, float frac)
                {
                    ApplyPaladinHealLocal(p, frac);
                });
            }
        }

        // 2. Ultimate Defense [Z] Controls Lock:
        //    - Tier I: cannot walk/run (movedir = 0, run = false), cannot jump, cannot dodge (can turn, block, parry & attack!)
        //    - Tier II ("Walking Bastion"): can move at -50% speed, cannot jump, cannot dodge!
        [HarmonyPatch(typeof(Player), "SetControls")]
        public static class Patch_Player_SetControls_UltimateDefense
        {
            public static void Prefix(
                Player __instance,
                ref Vector3 movedir,
                ref bool jump,
                ref bool run,
                ref bool autoRun,
                ref bool dodge)
            {
                if (__instance == null || !HasUltimateDefenseActive(__instance)) return;

                jump = false;
                dodge = false;

                if (!RPClassEvolutionManager.HasKnightNode(__instance, RPClassEvolutionManager.NodeRelic2))
                {
                    movedir = Vector3.zero;
                    run = false;
                    autoRun = false;
                }
            }
        }

        [HarmonyPatch(typeof(SEMan), "ApplyStatusEffectSpeedMods")]
        public static class Patch_SEMan_ApplyStatusEffectSpeedMods_UltimateDefense
        {
            public static void Postfix(Character ___m_character, ref float speed)
            {
                Player p = ___m_character as Player;
                if (p == null || !HasUltimateDefenseActive(p)) return;

                if (RPClassEvolutionManager.HasKnightNode(p, RPClassEvolutionManager.NodeRelic2))
                {
                    // Tier II ("Walking Bastion"): -50% movement speed
                    speed *= 0.50f;
                }
                else
                {
                    // Tier I: completely rooted in place
                    speed = 0f;
                }
            }
        }

        [HarmonyPatch(typeof(Player), "Dodge")]
        public static class Patch_Player_Dodge_UltimateDefense
        {
            public static bool Prefix(Player __instance)
            {
                if (__instance != null && HasUltimateDefenseActive(__instance))
                {
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Character), "Jump")]
        public static class Patch_Character_Jump_UltimateDefense
        {
            public static bool Prefix(Character __instance)
            {
                if (__instance is Player && HasUltimateDefenseActive(__instance))
                {
                    return false;
                }
                return true;
            }
        }

        // 3. Enforce 12m Taunt Aggro Lock on Enemies & Hunt Champions
        [HarmonyPatch(typeof(MonsterAI), "UpdateTarget")]
        public static class Patch_MonsterAI_UpdateTarget_KnightTaunt
        {
            public static void Postfix(
                MonsterAI __instance,
                ref Character ___m_targetCreature,
                ref bool canHearTarget,
                ref bool canSeeTarget)
            {
                if (__instance == null) return;
                KnightTauntComponent taunt = __instance.GetComponent<KnightTauntComponent>();
                if (taunt == null || !taunt.IsActive) return;

                float distSq = (taunt.Taunter.transform.position - __instance.transform.position).sqrMagnitude;
                if (distSq <= 484f) // 22m max leash
                {
                    ___m_targetCreature = taunt.Taunter;
                    canHearTarget = true;
                    canSeeTarget = true;
                }
            }
        }

        // 4. Shield Block & Perfect Parry Pipeline:
        //    - UltA ("Unbreakable Colossus"): Tower Shields gain 1.5x Perfect Parry!
        //    - A1: 50% projectile ricochet
        //    - A3: +1 Counter-Bash stack per blocked hit
        //    - B1 / B3 / UltB: Perfect Parry heal, cleanse & Golden Nova!
        public struct KnightBlockParryState
        {
            public ItemDrop.ItemData RestoredShield;
            public float OrigTimedBlockBonus;
            public bool WasParryWindow;
            public bool ForcedTowerParry;
        }

        [HarmonyPatch(typeof(Humanoid), "BlockAttack")]
        public static class Patch_Humanoid_BlockAttack_KnightEvolution
        {
            public static void Prefix(Humanoid __instance, float ___m_blockTimer, out KnightBlockParryState __state)
            {
                __state = default(KnightBlockParryState);
                Player p = __instance as Player;
                if (p == null || p.IsDead()) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Knight) return;
                if (!SE_RPClass.HasShieldEquipped(p) || s_getCurrentBlockerMethod == null) return;

                ItemDrop.ItemData blocker = s_getCurrentBlockerMethod.Invoke(p, null) as ItemDrop.ItemData;
                if (blocker == null || blocker.m_shared == null) return;
                if (blocker.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield) return;

                // UltA ("Unbreakable Colossus"): Tower Shields (normally timedBlockBonus <= 1.0) gain 1.5x Perfect Parry!
                if (blocker.m_shared.m_timedBlockBonus <= 1.01f &&
                    RPClassEvolutionManager.HasKnightNode(p, RPClassEvolutionManager.NodeUltA))
                {
                    __state.RestoredShield = blocker;
                    __state.OrigTimedBlockBonus = blocker.m_shared.m_timedBlockBonus;
                    __state.ForcedTowerParry = true;
                    blocker.m_shared.m_timedBlockBonus = 1.5f;
                }

                if (___m_blockTimer != -1f && ___m_blockTimer >= 0f && ___m_blockTimer < 0.25f &&
                    blocker.m_shared.m_timedBlockBonus > 1.0f)
                {
                    __state.WasParryWindow = true;
                }
            }

            public static void Postfix(
                Humanoid __instance,
                HitData hit,
                Character attacker,
                bool __result,
                KnightBlockParryState __state)
            {
                if (!__result || __instance == null) return;
                Player p = __instance as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Knight) return;
                if (!SE_RPClass.HasShieldEquipped(p)) return;

                OnSuccessfulKnightShieldBlock(p, hit, attacker, __state.WasParryWindow, __state.ForcedTowerParry);
            }

            public static void Finalizer(KnightBlockParryState __state)
            {
                if (__state.RestoredShield != null && __state.RestoredShield.m_shared != null)
                {
                    __state.RestoredShield.m_shared.m_timedBlockBonus = __state.OrigTimedBlockBonus;
                }
            }
        }

        // 5. Branch A3 ("Crushing Retaliation"): Unleash 4.5m Shield Shockwave on next melee swing at 3 stacks!
        [HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
        public static class Patch_Attack_OnAttackTrigger_KnightShockwave
        {
            public static void Postfix(Attack __instance)
            {
                if (__instance == null || s_atkCharField == null) return;
                if (__instance.m_attackType == Attack.AttackType.Projectile) return;

                Player p = s_atkCharField.GetValue(__instance) as Player;
                if (p == null || p != Player.m_localPlayer) return;
                if (RPPlayerClassManager.GetPlayerClass(p) != RPClassType.Knight) return;
                if (!RPClassEvolutionManager.HasKnightNode(p, RPClassEvolutionManager.NodeA3)) return;

                if (s_counterBashStacks >= 3)
                {
                    s_counterBashStacks = 0;
                    ExecuteCrushingShieldShockwave(p);
                }
            }
        }
    }
}
