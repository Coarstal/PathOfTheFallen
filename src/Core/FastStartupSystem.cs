using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.FastStartup
{
    public static class FastStartupSystem
    {
        public static bool IsActive
        {
            get
            {
                return FinalModulesConfig.EnableFastStartup != null &&
                       FinalModulesConfig.EnableFastStartup.Value;
            }
        }

        internal static void TrySetField(FieldInfo field, object target, object value)
        {
            if (field == null || field.IsLiteral || field.IsInitOnly) return;
            if (!field.IsStatic && target == null) return;
            try
            {
                field.SetValue(field.IsStatic ? null : target, value);
            }
            catch
            {
                // Ignore immutable/unexpected runtime fields
            }
        }
    }

    [HarmonyPatch(typeof(SceneLoader), "Awake", new Type[0])]
    public static class Patch_SceneLoader_Awake_FastBoot
    {
        private static readonly FieldInfo s_showLogosField = AccessTools.Field(typeof(SceneLoader), "_showLogos");
        private static readonly FieldInfo s_showHealthWarningField = AccessTools.Field(typeof(SceneLoader), "_showHealthWarning");
        private static readonly FieldInfo s_showSaveNoteField = AccessTools.Field(typeof(SceneLoader), "_showSaveNotification");
        private static readonly FieldInfo s_skippedField = AccessTools.Field(typeof(SceneLoader), "_skipped");

        public static void Postfix(SceneLoader __instance)
        {
            if (!FastStartupSystem.IsActive || __instance == null) return;

            FastStartupSystem.TrySetField(s_showLogosField, __instance, false);
            FastStartupSystem.TrySetField(s_showHealthWarningField, __instance, false);
            FastStartupSystem.TrySetField(s_showSaveNoteField, __instance, false);
            FastStartupSystem.TrySetField(s_skippedField, __instance, true);

            Application.backgroundLoadingPriority = ThreadPriority.High;
        }
    }

    [HarmonyPatch(typeof(CinematicsManager), "Awake", new Type[0])]
    public static class Patch_CinematicsManager_Awake_SkipAutoIntro
    {
        private static readonly FieldInfo s_introStartupField = AccessTools.Field(typeof(CinematicsManager), "m_introOnStartup");
        private static readonly FieldInfo s_introNewWorldField = AccessTools.Field(typeof(CinematicsManager), "m_introOnNewWorld");

        public static void Postfix(CinematicsManager __instance)
        {
            if (!FastStartupSystem.IsActive || __instance == null) return;

            FastStartupSystem.TrySetField(s_introStartupField, __instance, false);
            FastStartupSystem.TrySetField(s_introNewWorldField, __instance, false);
        }
    }

    [HarmonyPatch(typeof(Game), "Awake", new Type[0])]
    public static class Patch_Game_Awake_FastWorldEntry
    {
        private static readonly FieldInfo s_respawnDurationField = AccessTools.Field(typeof(Game), "m_respawnLoadDuration");

        public static void Postfix(Game __instance)
        {
            if (!FastStartupSystem.IsActive || __instance == null) return;

            FastStartupSystem.TrySetField(s_respawnDurationField, __instance, 0.6f);
        }
    }
}
