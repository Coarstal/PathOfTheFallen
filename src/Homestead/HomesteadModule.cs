using BepInEx.Configuration;
using BepInEx.Logging;

namespace FinalMod.Homestead
{
    public static class HomesteadModule
    {
        private static ManualLogSource s_logger;
        private static bool s_initialized;

        public static bool IsAnySubSystemEnabled
        {
            get
            {
                return IsFarmingActive || IsBuildingActive || IsWisplightActive;
            }
        }

        public static bool IsFarmingActive
        {
            get
            {
                return s_initialized &&
                       FinalModulesConfig.EnableHomesteadFarming != null &&
                       FinalModulesConfig.EnableHomesteadFarming.Value;
            }
        }

        public static bool IsBuildingActive
        {
            get
            {
                return s_initialized &&
                       FinalModulesConfig.EnableFreeBuilding != null &&
                       FinalModulesConfig.EnableFreeBuilding.Value;
            }
        }

        public static bool IsWisplightActive
        {
            get
            {
                return s_initialized &&
                       FinalModulesConfig.EnableEnhancedWisplight != null &&
                       FinalModulesConfig.EnableEnhancedWisplight.Value;
            }
        }

        public static void BindConfigs(ConfigFile config)
        {
            HomesteadConfig.Bind(config);
        }

        public static void Init(ManualLogSource logger)
        {
            if (s_initialized) return;
            s_logger = logger;
            s_initialized = true;

            if (IsFarmingActive)
            {
                HomesteadFarmingSystem.Init();
            }
            if (IsBuildingActive)
            {
                BuildingFreedomSystem.Init();
            }
            if (IsWisplightActive)
            {
                EnhancedWisplightSystem.RefreshAllActiveDemisters();
            }

            LogInfo("Homestead, Building Freedom & Enhanced Wisplight systems initialized.");
        }

        public static void UpdateTick()
        {
            if (!s_initialized) return;
            if (IsFarmingActive)
            {
                HomesteadFarmingSystem.UpdateTick();
            }
        }

        public static void Shutdown()
        {
            if (!s_initialized) return;

            HomesteadFarmingSystem.Shutdown();
            BuildingFreedomSystem.Shutdown();
            EnhancedWisplightSystem.ResetAllToVanilla();

            s_initialized = false;
        }

        internal static void LogInfo(string msg)
        {
            if (s_logger != null)
            {
                s_logger.LogInfo("[PathOfTheFallen] " + msg);
            }
        }

        internal static void LogWarn(string msg)
        {
            if (s_logger != null)
            {
                s_logger.LogWarning("[PathOfTheFallen] " + msg);
            }
        }
    }
}
