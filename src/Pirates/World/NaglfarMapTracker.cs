using System;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Client-side Minimap tracker rendering ONLY a real-time moving ghostly mist EventArea zone
    /// with Naglfar's localized title label (no Boss icon pin) and zero frame-to-frame color flicker.
    /// </summary>
    public static class NaglfarMapTracker
    {
        private static bool s_active;
        private static Vector3 s_targetPos;
        private static Vector3 s_displayPos;
        private static bool s_hasFirstPos;
        private static int s_tier = 1;
        private static int s_cachedLabelTier = -1;
        private static string s_cachedFormattedLabel = "";
        private static bool s_inCombat;
        private static string s_lastPinLabel = "";

        private static Minimap.PinData s_areaPin;

        public static bool IsNaglfarActiveOnMap
        {
            get { return s_active; }
        }

        public static Vector3 LastKnownPosition
        {
            get { return s_targetPos; }
        }

        public static int LastKnownTier
        {
            get { return s_tier; }
        }

        public static bool IsInCombat
        {
            get { return s_inCombat; }
        }

        public static void Init()
        {
            s_active = false;
            s_hasFirstPos = false;
            s_lastPinLabel = "";
            s_areaPin = null;
        }

        public static void Shutdown()
        {
            RemovePins();
            s_active = false;
            s_hasFirstPos = false;
            s_lastPinLabel = "";
        }

        public static void OnMapSyncReceived(bool active, float worldX, float worldZ, int tier, bool inCombat)
        {
            s_active = active;
            s_tier = Mathf.Clamp(tier, 1, 5);
            s_inCombat = inCombat;

            if (!active)
            {
                s_hasFirstPos = false;
                RemovePins();
                return;
            }

            s_targetPos = new Vector3(worldX, 30f, worldZ);
            if (!s_hasFirstPos)
            {
                s_displayPos = s_targetPos;
                s_hasFirstPos = true;
            }
        }

        public static void UpdateTick()
        {
            if (Minimap.instance == null || Player.m_localPlayer == null)
            {
                if (ZNet.instance == null && s_areaPin != null)
                {
                    s_areaPin = null;
                    s_lastPinLabel = "";
                    s_active = false;
                    s_hasFirstPos = false;
                }
                return;
            }

            if (!s_active || !ZakenSeaChartSystem.CanPlayerTrackZaken(Player.m_localPlayer))
            {
                if (s_areaPin != null)
                {
                    RemovePins();
                }
                return;
            }

            s_displayPos = Vector3.Lerp(s_displayPos, s_targetPos, Time.deltaTime * 1.4f);

            // Slow sinusoidal mist drift so the search area glides organically around Naglfar
            float driftRadius = PiratesConfig.MapFogDriftRadius != null ? PiratesConfig.MapFogDriftRadius.Value : 55f;
            float t = Time.time * 0.048f;
            Vector3 drift = new Vector3(
                Mathf.Sin(t * 1.13f) * driftRadius,
                0f,
                Mathf.Cos(t * 0.87f) * driftRadius);
            Vector3 pinPos = s_displayPos + drift;

            float areaRadius = PiratesConfig.MapAreaRadius != null ? PiratesConfig.MapAreaRadius.Value : 210f;
            if (s_cachedLabelTier != s_tier || string.IsNullOrEmpty(s_cachedFormattedLabel))
            {
                s_cachedLabelTier = s_tier;
                s_cachedFormattedLabel = PiratesLocalization.Loc("$pir_map_label");
            }

            EnsureAreaPinCreated(pinPos, s_cachedFormattedLabel, areaRadius);

            if (s_areaPin != null)
            {
                s_areaPin.m_pos = pinPos;
                s_areaPin.m_worldSize = areaRadius * 2f;
                s_areaPin.m_name = s_cachedFormattedLabel;
            }
        }

        /// <summary>
        /// Invoked exclusively from Minimap.UpdatePins Postfix so Minimap never overwrites
        /// the zone circle color mid-frame (eliminating 100% of icon/zone flickering).
        /// </summary>
        internal static void ApplyAreaPinTintAfterMinimapUpdate()
        {
            if (!s_active || s_areaPin == null) return;
            if (s_areaPin.m_iconElement != null)
            {
                s_areaPin.m_iconElement.color = s_inCombat
                    ? new Color(0.24f, 0.92f, 0.68f, 0.44f)
                    : new Color(0.20f, 0.82f, 0.72f, 0.34f);
            }
        }

        private static void EnsureAreaPinCreated(Vector3 pos, string label, float areaRadius)
        {
            Minimap mm = Minimap.instance;
            if (mm == null) return;

            if (s_areaPin != null && !string.Equals(s_lastPinLabel, label, StringComparison.Ordinal))
            {
                RemovePins();
            }

            if (s_areaPin == null)
            {
                s_areaPin = mm.AddPin(
                    pos,
                    Minimap.PinType.EventArea,
                    label,
                    false,
                    false,
                    0L,
                    default(Splatform.PlatformUserID));
                s_lastPinLabel = label;
                if (s_areaPin != null)
                {
                    s_areaPin.m_worldSize = areaRadius * 2f;
                    s_areaPin.m_animate = false;
                }
            }
        }

        private static void RemovePins()
        {
            if (Minimap.instance != null && s_areaPin != null)
            {
                try { Minimap.instance.RemovePin(s_areaPin); } catch { }
            }
            s_areaPin = null;
            s_lastPinLabel = "";
        }
    }

    [HarmonyPatch(typeof(Minimap), "UpdatePins")]
    internal static class NaglfarMapTracker_Minimap_UpdatePins_Patch
    {
        private static void Postfix()
        {
            NaglfarMapTracker.ApplyAreaPinTintAfterMinimapUpdate();
        }
    }
}
