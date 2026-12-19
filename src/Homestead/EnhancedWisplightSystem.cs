using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Homestead
{
    /// <summary>
    /// Scales the mist-clearing force-field radius on player-equipped and player-built wisp sources
    /// (Wisplight follower wisp, Mistwalker sword, and Wisp Torches) with live runtime config updates,
    /// while leaving natural Dvergr Mistlands lanterns and the Casino Sanctuary Dome untouched.
    /// </summary>
    public static class EnhancedWisplightSystem
    {
        private static readonly Dictionary<int, float> s_baseEndRanges = new Dictionary<int, float>();

        public static void ApplyToDemister(Demister demister)
        {
            if (demister == null || demister.m_forceField == null) return;

            // Never alter our calibrated 23m Mistlands Casino Sanctuary Dome force field!
            if (demister.gameObject.name == "CasinoDemisterField" ||
                demister.GetComponentInParent<DvergrCasino.CasinoSanctuaryDome>() != null)
            {
                return;
            }

            if (!IsPlayerOrCraftedWispDemister(demister))
            {
                return;
            }

            ParticleSystemForceField ff = demister.m_forceField;
            int ffId = ff.GetInstanceID();

            if (s_baseEndRanges.Count > 1024)
            {
                PruneDeadForceFieldEntries();
            }

            float baseEndRange;
            if (!s_baseEndRanges.TryGetValue(ffId, out baseEndRange))
            {
                baseEndRange = ff.endRange;
                if (baseEndRange <= 0.01f) return;
                s_baseEndRanges[ffId] = baseEndRange;
            }

            float mult = 1.0f;
            if (HomesteadModule.IsWisplightActive && HomesteadConfig.WisplightRadiusMultiplier != null)
            {
                mult = Mathf.Clamp(HomesteadConfig.WisplightRadiusMultiplier.Value, 0.5f, 6.0f);
            }

            ff.endRange = baseEndRange * mult;
        }

        public static void RefreshAllActiveDemisters()
        {
            List<Demister> active = Demister.GetDemisters();
            if (active == null) return;

            for (int i = 0; i < active.Count; i++)
            {
                Demister d = active[i];
                if (d != null)
                {
                    ApplyToDemister(d);
                }
            }
        }

        public static void ResetAllToVanilla()
        {
            List<Demister> active = Demister.GetDemisters();
            if (active == null) return;

            for (int i = 0; i < active.Count; i++)
            {
                Demister d = active[i];
                if (d == null || d.m_forceField == null) continue;
                float orig;
                if (s_baseEndRanges.TryGetValue(d.m_forceField.GetInstanceID(), out orig))
                {
                    d.m_forceField.endRange = orig;
                }
            }
        }

        private static bool IsPlayerOrCraftedWispDemister(Demister demister)
        {
            Transform cur = demister.transform;
            Transform root = cur;
            bool attachedToPlayerOrItem = false;
            bool hasPiece = false;

            while (cur != null)
            {
                root = cur;
                if (cur.GetComponent<Player>() != null || cur.GetComponent<ItemDrop>() != null)
                {
                    attachedToPlayerOrItem = true;
                }
                if (cur.GetComponent<Piece>() != null)
                {
                    hasPiece = true;
                }
                cur = cur.parent;
            }

            // Equipped or dropped Mistwalker sword (or any future wisp weapon/gear)
            if (attachedToPlayerOrItem)
            {
                return true;
            }

            string rootName = (Utils.GetPrefabName(root.gameObject) ?? root.gameObject.name ?? string.Empty).ToLowerInvariant();
            string selfName = (demister.gameObject.name ?? string.Empty).ToLowerInvariant();

            // Exclude natural Dvergr Mistlands world lanterns/towers so Mistlands dungeons & camps keep normal FPS
            if (rootName.IndexOf("dvergr", StringComparison.Ordinal) >= 0)
            {
                return false;
            }

            // Wisplight follower ball (`demister_ball`), Mistwalker VFX, and player-built Wisp Torches (`piece_wisptorch`)
            if (rootName.IndexOf("demister", StringComparison.Ordinal) >= 0 ||
                selfName.IndexOf("demister", StringComparison.Ordinal) >= 0 ||
                rootName.IndexOf("wisplight", StringComparison.Ordinal) >= 0 ||
                rootName.IndexOf("wisptorch", StringComparison.Ordinal) >= 0 ||
                rootName.IndexOf("mistwalker", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            if (hasPiece)
            {
                return true;
            }

            return false;
        }

        private static void PruneDeadForceFieldEntries()
        {
            s_baseEndRanges.Clear();
            List<Demister> active = Demister.GetDemisters();
            if (active == null) return;
            float currentMult = (HomesteadModule.IsWisplightActive && HomesteadConfig.WisplightRadiusMultiplier != null)
                ? Mathf.Max(0.5f, HomesteadConfig.WisplightRadiusMultiplier.Value)
                : 1.0f;

            for (int i = 0; i < active.Count; i++)
            {
                Demister d = active[i];
                if (d != null && d.m_forceField != null && IsPlayerOrCraftedWispDemister(d))
                {
                    s_baseEndRanges[d.m_forceField.GetInstanceID()] = d.m_forceField.endRange / currentMult;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Demister), "OnEnable")]
    public static class Patch_Demister_OnEnable_EnhancedWisplight
    {
        public static void Postfix(Demister __instance)
        {
            if (!HomesteadModule.IsWisplightActive || __instance == null) return;
            EnhancedWisplightSystem.ApplyToDemister(__instance);
        }
    }
}
