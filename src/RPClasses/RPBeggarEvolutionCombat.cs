using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CoarstalsRPClasses
{
    // ========================================================================
    // BEGGAR CLASS EVOLUTION COMBAT, SHORT/LONG REST & FORTUNE SYSTEM
    // ========================================================================
    public static class RPBeggarEvolutionCombat
    {
        public const string RpcApplyBeggarRest = "CRP_RPC_BeggarRest";
        public static readonly int RestedStatusHash = "Rested".GetStableHashCode();

        private static float s_relicCooldownRemaining;
        private static readonly FieldInfo s_chestField = typeof(Humanoid).GetField("m_chestItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_legField = typeof(Humanoid).GetField("m_legItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_helmetField = typeof(Humanoid).GetField("m_helmetItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_shoulderField = typeof(Humanoid).GetField("m_shoulderItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_utilityField = typeof(Humanoid).GetField("m_utilityItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo s_getTotalFoodMethod = typeof(Player).GetMethod("GetTotalFoodValue", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        private static readonly MethodInfo s_setMaxHealthMethod = typeof(Player).GetMethod("SetMaxHealth", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new Type[] { typeof(float), typeof(bool) }, null);
        private static readonly MethodInfo s_setMaxStaminaMethod = typeof(Player).GetMethod("SetMaxStamina", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new Type[] { typeof(float), typeof(bool) }, null);
        private static readonly MethodInfo s_setMaxEitrMethod = typeof(Player).GetMethod("SetMaxEitr", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new Type[] { typeof(float), typeof(bool) }, null);

        public static float RelicCooldownRemaining
        {
            get { return Mathf.Max(0f, s_relicCooldownRemaining); }
        }

        public static float RelicMaxCooldown
        {
            get
            {
                return RPClassConfig.BeggarRelicCooldown != null
                    ? Mathf.Max(10f, RPClassConfig.BeggarRelicCooldown.Value)
                    : 600f;
            }
        }

        public static void OnBeggarTreeReset(Player player)
        {
            s_relicCooldownRemaining = 0f;
            if (player != null)
            {
                RPPlayerClassManager.EnsureStatusEffects(player, RPPlayerClassManager.GetPlayerClass(player));
                RPPlayerClassManager.RefreshMaxVitals(player, refill: false);
            }
        }

        public static void UpdateLocalPlayerTick(Player local, float dt)
        {
            if (s_relicCooldownRemaining > 0f)
            {
                s_relicCooldownRemaining = Mathf.Max(0f, s_relicCooldownRemaining - dt);
            }

            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Beggar) return;
        }

        // ====================================================================
        // ACTIVE RELIC [Z]: SHORT REST (Tier I) / LONG REST (Tier II)
        // ====================================================================
        public static void TryActivateBeggarRelic(Player local)
        {
            if (local == null || local.IsDead()) return;
            if (RPPlayerClassManager.GetPlayerClass(local) != RPClassType.Beggar) return;
            if (!RPClassEvolutionManager.HasBeggarNode(local, RPClassEvolutionManager.NodeRelic1)) return;
            if (s_relicCooldownRemaining > 0.05f) return;

            bool isLongRest = RPClassEvolutionManager.HasBeggarNode(local, RPClassEvolutionManager.NodeRelic2);
            float restSeconds = isLongRest ? 1200f : 480f; // 20 min vs 8 min
            float restoreFrac = isLongRest ? 1.0f : 0.50f; // 100% vs 50%
            const float radius = 12f;

            s_relicCooldownRemaining = RelicMaxCooldown;

            SpawnCampfireRestVfx(local.transform.position, isLongRest, radius);
            PlayRestAudio(local.transform.position);

            string casterName = local.GetPlayerName();
            if (string.IsNullOrEmpty(casterName)) casterName = "Nomad";

            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player p = allPlayers[i];
                    if (p == null || p.IsDead()) continue;
                    if (Vector3.Distance(local.transform.position, p.transform.position) > radius) continue;

                    if (p == local)
                    {
                        ApplyRestLocally(p, casterName, restSeconds, restoreFrac, isCaster: true);
                    }
                    else
                    {
                        ZNetView nv = RPPlayerClassManager.GetNetView(p);
                        if (nv != null && nv.IsValid())
                        {
                            nv.InvokeRPC(RpcApplyBeggarRest, casterName, restSeconds, restoreFrac);
                        }
                    }
                }
            }
        }

        public static void ApplyRestLocally(Player target, string casterName, float restSeconds, float restoreFrac, bool isCaster)
        {
            if (target == null || target.IsDead()) return;

            SEMan sem = target.GetSEMan();
            if (sem != null)
            {
                StatusEffect rested = sem.GetStatusEffect(RestedStatusHash);
                if (rested == null)
                {
                    rested = sem.AddStatusEffect(RestedStatusHash, true, 0, 0f);
                }
                if (rested != null)
                {
                    float remaining = rested.GetRemaningTime();
                    if (remaining < restSeconds)
                    {
                        rested.ResetTime();
                        rested.m_ttl = restSeconds;
                    }
                }
            }

            float frac = Mathf.Clamp01(restoreFrac);
            float maxHp = target.GetMaxHealth();
            float maxStam = target.GetMaxStamina();
            float maxEitr = target.GetMaxEitr();

            if (maxHp > 0f && frac > 0f)
            {
                target.Heal(maxHp * frac, true);
            }
            if (maxStam > 0f && frac > 0f)
            {
                target.AddStamina(maxStam * frac);
            }
            if (maxEitr > 0f && frac > 0f)
            {
                target.AddEitr(maxEitr * frac);
            }

            bool isLong = restSeconds >= 1000f;
            if (Localization.instance != null)
            {
                string msg;
                if (isCaster)
                {
                    msg = Localization.instance.Localize(isLong ? "$rp_msg_long_rest_cast" : "$rp_msg_short_rest_cast");
                }
                else
                {
                    int mins = Mathf.Max(1, Mathf.RoundToInt(restSeconds / 60f));
                    string fmt = Localization.instance.Localize("$rp_msg_rest_received");
                    msg = string.Format(fmt, string.IsNullOrEmpty(casterName) ? "Nomad" : casterName, mins);
                }
                Sprite icon = RPIcons.GetEvolutionNodeIcon(isLong ? "beggar_relic2" : "beggar_relic1");
                target.Message(MessageHud.MessageType.Center, msg, 0, icon);
            }
        }

        // ====================================================================
        // BRANCH A & BRANCH B QUERY HELPERS
        // ====================================================================
        public static float GetBeggarFoodBonusMultiplier(Player player)
        {
            if (player == null) return 0f;
            if (!RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeRoot)) return 0f;

            if (RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeUltA))
            {
                return 0.45f; // Nameless Chosen (+45%)
            }
            if (RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeA2))
            {
                return 0.30f; // Feast of Three Essences (+30%)
            }
            return RPClassConfig.BeggarFoodStatsBonus != null ? RPClassConfig.BeggarFoodStatsBonus.Value : 0.15f;
        }

        public static bool HasAllThreeFoodPools(Player player)
        {
            if (player == null) return false;
            List<Player.Food> foods = player.GetFoods();
            if (foods == null || foods.Count == 0) return false;

            bool hasHp = false;
            bool hasStam = false;
            bool hasEitr = false;
            for (int i = 0; i < foods.Count; i++)
            {
                Player.Food f = foods[i];
                if (f == null || f.m_time <= 0f || f.m_item == null || f.m_item.m_shared == null) continue;
                if (f.m_item.m_shared.m_food > 0.05f || f.m_health > 0.05f) hasHp = true;
                if (f.m_item.m_shared.m_foodStamina > 0.05f || f.m_stamina > 0.05f) hasStam = true;
                if (f.m_item.m_shared.m_foodEitr > 0.05f || f.m_eitr > 0.05f) hasEitr = true;
            }
            return hasHp && hasStam && hasEitr;
        }

        public static float GetTriFeastDamageBonus(Player player)
        {
            if (player == null) return 0f;
            if (!RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeA2)) return 0f;
            return HasAllThreeFoodPools(player) ? 0.15f : 0f;
        }

        public static float GetNamelessChosenDamageBonus(Player player)
        {
            if (player == null) return 0f;
            return RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeUltA) ? 0.12f : 0f;
        }

        public static float GetNamelessChosenIncomingMultiplier(Player player)
        {
            if (player == null) return 1.0f;
            return RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeUltA) ? 0.88f : 1.0f;
        }

        public static float GetCarryWeightBonus(Player player)
        {
            if (player == null) return 0f;
            return RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeB1) ? 75f : 0f;
        }

        public static int GetBeggarCoinCount(Player player)
        {
            if (player == null) return 0;
            Inventory inv = player.GetInventory();
            if (inv == null) return 0;

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items == null) return 0;

            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item == null || item.m_shared == null) continue;
                string sharedName = item.m_shared.m_name;
                string prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : "";
                if (sharedName == "$item_coins" || prefabName == "Coins")
                {
                    total += Mathf.Max(0, item.m_stack);
                }
            }
            return total;
        }

        public static int GetGoldRushStacks(Player player)
        {
            if (player == null) return 0;
            if (!RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeB3)) return 0;
            int coins = GetBeggarCoinCount(player);
            return Mathf.Clamp(coins / 100, 0, 10);
        }

        public static float GetGoldRushDamageBonus(Player player)
        {
            return 0.02f * GetGoldRushStacks(player);
        }

        public static float GetGoldRushArmorBonus(Player player)
        {
            return 2.0f * GetGoldRushStacks(player);
        }

        public static bool HasNearbyBeggarWithNode(Vector3 worldPos, float range, string nodeId)
        {
            List<Player> all = Player.GetAllPlayers();
            if (all == null) return false;
            float maxSq = range * range;
            for (int i = 0; i < all.Count; i++)
            {
                Player p = all[i];
                if (p == null || p.IsDead()) continue;
                if ((p.transform.position - worldPos).sqrMagnitude > maxSq) continue;
                if (RPClassEvolutionManager.HasBeggarNode(p, nodeId))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool RollIdolPreservation(Player player)
        {
            if (player == null) return false;
            if (!RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeUltB)) return false;

            if (UnityEngine.Random.value < 0.35f)
            {
                if (Localization.instance != null)
                {
                    player.Message(
                        MessageHud.MessageType.Center,
                        Localization.instance.Localize("$rp_msg_idol_saved"),
                        0,
                        RPIcons.GetEvolutionNodeIcon("beggar_ultb"));
                }
                if (ZNetScene.instance != null)
                {
                    GameObject chime = ZNetScene.instance.GetPrefab("sfx_coins_placed");
                    if (chime != null)
                    {
                        UnityEngine.Object.Instantiate(chime, player.transform.position + Vector3.up, Quaternion.identity);
                    }
                }
                return true;
            }
            return false;
        }

        // ====================================================================
        // VFX & AUDIO HELPERS
        // ====================================================================
        private static void PlayRestAudio(Vector3 pos)
        {
            if (ZNetScene.instance == null) return;
            string[] candidates = new string[] { "sfx_dverger_heal_finish", "sfx_potion_health", "sfx_gui_craftitem_cauldron_end" };
            for (int i = 0; i < candidates.Length; i++)
            {
                GameObject sfx = ZNetScene.instance.GetPrefab(candidates[i]);
                if (sfx != null)
                {
                    UnityEngine.Object.Instantiate(sfx, pos + Vector3.up * 1.1f, Quaternion.identity);
                    break;
                }
            }
        }

        private static void SpawnCampfireRestVfx(Vector3 center, bool isLongRest, float radius)
        {
            // Expanding golden hearth ring up to 12m
            GameObject ringGo = new GameObject("Coarstal_BeggarRestRing");
            ringGo.transform.position = center + Vector3.up * 0.16f;
            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int segs = 48;
            lr.positionCount = segs;
            lr.startWidth = isLongRest ? 0.32f : 0.22f;
            lr.endWidth = lr.startWidth;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh != null) lr.material = new Material(sh);

            Color c = isLongRest
                ? new Color(1.00f, 0.84f, 0.30f, 0.88f)
                : new Color(0.95f, 0.68f, 0.25f, 0.78f);
            lr.startColor = c;
            lr.endColor = c;

            BeggarRestRingAnimator anim = ringGo.AddComponent<BeggarRestRingAnimator>();
            anim.Line = lr;
            anim.Segments = segs;
            anim.MaxRadius = radius;
            anim.Duration = 0.90f;
            anim.BaseColor = c;

            // Warm upward campfire / hearthfire sparks
            GameObject pGo = new GameObject("Coarstal_BeggarRestSparks");
            pGo.transform.position = center + Vector3.up * 0.5f;
            ParticleSystem ps = pGo.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = pGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader pSh = Shader.Find("Particles/Standard Unlit");
                if (pSh == null) pSh = Shader.Find("Legacy Shaders/Particles/Additive");
                if (pSh != null) psr.material = new Material(pSh);
            }

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.startColor = isLongRest
                ? new Color(1.00f, 0.90f, 0.38f, 0.95f)
                : new Color(0.50f, 0.96f, 0.55f, 0.92f);
            main.gravityModifier = -0.35f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.5f;

            ps.Emit(isLongRest ? 52 : 34);
            UnityEngine.Object.Destroy(pGo, 2.2f);
        }

        private class BeggarRestRingAnimator : MonoBehaviour
        {
            public LineRenderer Line;
            public int Segments = 48;
            public float MaxRadius = 12f;
            public float Duration = 0.90f;
            public Color BaseColor;
            private float _t;

            private void Update()
            {
                if (Line == null) { Destroy(gameObject); return; }
                _t += Time.deltaTime;
                float u = Mathf.Clamp01(_t / Duration);
                float r = Mathf.Lerp(0.8f, MaxRadius, 1f - (1f - u) * (1f - u));
                float alpha = BaseColor.a * (1f - u);
                Color col = new Color(BaseColor.r, BaseColor.g, BaseColor.b, alpha);
                Line.startColor = col;
                Line.endColor = col;
                for (int i = 0; i < Segments; i++)
                {
                    float ang = (float)i / Segments * Mathf.PI * 2f;
                    Line.SetPosition(i, new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r));
                }
                if (_t >= Duration) Destroy(gameObject);
            }
        }

        // ====================================================================
        // HARMONY PATCHES FOR BEGGAR EVOLUTION
        // ====================================================================
        [HarmonyPatch(typeof(Player), "Awake")]
        public static class Patch_Player_Awake_BeggarRpc
        {
            public static void Postfix(Player __instance)
            {
                if (__instance == null) return;
                ZNetView nv = RPPlayerClassManager.GetNetView(__instance);
                if (nv == null || !nv.IsValid()) return;

                nv.Register<string, float, float>(RpcApplyBeggarRest, delegate (long sender, string casterName, float restSeconds, float restoreFrac)
                {
                    if (__instance == Player.m_localPlayer)
                    {
                        ApplyRestLocally(__instance, casterName, restSeconds, restoreFrac, isCaster: false);
                    }
                });
            }
        }

        // Branch A1 ("Campfire Stew"): Active foods do not decay over their timer!
        [HarmonyPatch(typeof(Player), "UpdateFood")]
        public static class Patch_Player_UpdateFood_Postfix
        {
            public static void Postfix(Player __instance)
            {
                if (__instance == null || __instance != Player.m_localPlayer) return;
                if (!RPClassEvolutionManager.HasBeggarNode(__instance, RPClassEvolutionManager.NodeA1)) return;

                List<Player.Food> foods = __instance.GetFoods();
                if (foods == null || foods.Count == 0) return;

                bool changed = false;
                for (int i = 0; i < foods.Count; i++)
                {
                    Player.Food f = foods[i];
                    if (f == null || f.m_time <= 0f || f.m_item == null || f.m_item.m_shared == null) continue;
                    float fullHp = f.m_item.m_shared.m_food;
                    float fullStam = f.m_item.m_shared.m_foodStamina;
                    float fullEitr = f.m_item.m_shared.m_foodEitr;

                    if (f.m_health < fullHp - 0.01f) { f.m_health = fullHp; changed = true; }
                    if (f.m_stamina < fullStam - 0.01f) { f.m_stamina = fullStam; changed = true; }
                    if (f.m_eitr < fullEitr - 0.01f) { f.m_eitr = fullEitr; changed = true; }
                }

                if (changed && s_getTotalFoodMethod != null)
                {
                    object[] args = new object[] { 0f, 0f, 0f };
                    s_getTotalFoodMethod.Invoke(__instance, args);
                    float hp = (float)args[0];
                    float stam = (float)args[1];
                    float eitr = (float)args[2];
                    if (s_setMaxHealthMethod != null) s_setMaxHealthMethod.Invoke(__instance, new object[] { hp, true });
                    if (s_setMaxStaminaMethod != null) s_setMaxStaminaMethod.Invoke(__instance, new object[] { stam, true });
                    if (s_setMaxEitrMethod != null) s_setMaxEitrMethod.Invoke(__instance, new object[] { eitr, true });
                }
            }
        }

        // Branch A1 ("Campfire Stew"): -25% Mead / Potion cooldown duration
        [HarmonyPatch(typeof(Player), "ConsumeItem")]
        public static class Patch_Player_ConsumeItem_Postfix
        {
            public static void Postfix(Player __instance, ItemDrop.ItemData item, bool __result)
            {
                if (!__result || __instance == null || item == null || item.m_shared == null) return;
                if (item.m_shared.m_consumeStatusEffect == null) return;
                if (!RPClassEvolutionManager.HasBeggarNode(__instance, RPClassEvolutionManager.NodeA1)) return;

                SEMan sem = __instance.GetSEMan();
                if (sem == null) return;

                StatusEffect applied = sem.GetStatusEffect(item.m_shared.m_consumeStatusEffect.NameHash());
                if (applied != null && applied.m_cooldownIcon && applied.m_ttl > 0.1f)
                {
                    float elapsed = applied.m_ttl - applied.GetRemaningTime();
                    if (elapsed < 0.5f)
                    {
                        applied.m_ttl *= 0.75f;
                    }
                }
            }
        }

        // Branch A3 ("Talent Awakening"): -50% Skill loss on death
        [HarmonyPatch(typeof(Skills), "LowerAllSkills")]
        public static class Patch_Skills_LowerAllSkills_Prefix
        {
            public static void Prefix(Skills __instance, ref float factor)
            {
                Player local = Player.m_localPlayer;
                if (local == null || __instance != local.GetSkills()) return;
                if (RPClassEvolutionManager.HasBeggarNode(local, RPClassEvolutionManager.NodeA3))
                {
                    factor *= 0.50f;
                }
            }
        }

        // Branch B1 ("Treasure Instinct"): -35% Durability drain on weapons, shields, tools & placement
        [HarmonyPatch(typeof(Humanoid), "DrainEquipedItemDurability")]
        public static class Patch_Humanoid_DrainEquipedItemDurability_Prefix
        {
            public static void Prefix(Humanoid __instance, ref float dt)
            {
                Player p = __instance as Player;
                if (p == null || dt <= 0f) return;
                if (RPClassEvolutionManager.HasBeggarNode(p, RPClassEvolutionManager.NodeB1))
                {
                    dt *= 0.65f;
                }
            }
        }

        [HarmonyPatch(typeof(Player), "GetPlaceDurability")]
        public static class Patch_Player_GetPlaceDurability_Postfix
        {
            public static void Postfix(Player __instance, ref float __result)
            {
                if (__instance == null || __result <= 0f) return;
                if (RPClassEvolutionManager.HasBeggarNode(__instance, RPClassEvolutionManager.NodeB1))
                {
                    __result *= 0.65f;
                }
            }
        }

        [HarmonyPatch(typeof(Player), "DamageArmorDurability")]
        public static class Patch_Player_DamageArmorDurability
        {
            private static ItemDrop.ItemData[] CollectArmorSlots(Player p)
            {
                return new ItemDrop.ItemData[]
                {
                    s_chestField != null ? s_chestField.GetValue(p) as ItemDrop.ItemData : null,
                    s_legField != null ? s_legField.GetValue(p) as ItemDrop.ItemData : null,
                    s_helmetField != null ? s_helmetField.GetValue(p) as ItemDrop.ItemData : null,
                    s_shoulderField != null ? s_shoulderField.GetValue(p) as ItemDrop.ItemData : null,
                    s_utilityField != null ? s_utilityField.GetValue(p) as ItemDrop.ItemData : null
                };
            }

            public static void Prefix(Player __instance, out float[] __state)
            {
                __state = null;
                if (__instance == null) return;
                if (!RPClassEvolutionManager.HasBeggarNode(__instance, RPClassEvolutionManager.NodeB1)) return;

                ItemDrop.ItemData[] slots = CollectArmorSlots(__instance);
                __state = new float[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    __state[i] = slots[i] != null ? slots[i].m_durability : -1f;
                }
            }

            public static void Postfix(Player __instance, float[] __state)
            {
                if (__state == null || __instance == null) return;
                ItemDrop.ItemData[] slots = CollectArmorSlots(__instance);
                for (int i = 0; i < slots.Length; i++)
                {
                    ItemDrop.ItemData armor = slots[i];
                    float before = __state[i];
                    if (armor == null || before <= 0f) continue;
                    float lost = before - armor.m_durability;
                    if (lost > 0f && armor.m_durability > 0f)
                    {
                        armor.m_durability = Mathf.Min(armor.GetMaxDurability(), armor.m_durability + lost * 0.35f);
                    }
                }
            }
        }

        // Branch UltA ("Nameless Chosen"): -12% all incoming damage taken
        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        public static class Patch_Character_RPC_Damage_BeggarDefense
        {
            public static void Prefix(Character __instance, HitData hit)
            {
                if (__instance == null || hit == null) return;
                Player victim = __instance as Player;
                if (victim == null) return;
                float mult = GetNamelessChosenIncomingMultiplier(victim);
                if (mult < 0.999f)
                {
                    hit.ApplyModifier(mult);
                }
            }
        }
    }
}
