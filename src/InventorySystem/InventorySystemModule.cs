using BepInEx.Configuration;
using BepInEx.Logging;

namespace FinalMod.InventorySystem
{
    public static class InventorySystemModule
    {
        private static ManualLogSource s_logger;
        private static bool s_initialized;

        public static bool IsAnySubSystemEnabled
        {
            get { return IsInventoryActive || IsWorkshopActive; }
        }

        public static bool IsInventoryActive
        {
            get
            {
                return s_initialized &&
                       FinalModulesConfig.EnableExtendedInventory != null &&
                       FinalModulesConfig.EnableExtendedInventory.Value;
            }
        }

        public static bool IsWorkshopActive
        {
            get
            {
                return s_initialized &&
                       FinalModulesConfig.EnableWorkshopChestCrafting != null &&
                       FinalModulesConfig.EnableWorkshopChestCrafting.Value;
            }
        }

        public static void BindConfigs(ConfigFile config)
        {
            InventorySystemConfig.Bind(config);
        }

        public static void Init(ManualLogSource logger)
        {
            if (s_initialized) return;
            s_logger = logger;
            s_initialized = true;

            InventoryLocalization.Register();
            LogInfo("Equipment & Jewelry Panel, Valkyrie Illusion & Workshop Chest Crafting initialized.");
        }

        public static void UpdateTick()
        {
            if (!s_initialized) return;
            InventorySidePanelAndHudUI.UpdateTick();
        }

        public static void Shutdown()
        {
            if (!s_initialized) return;

            InventorySidePanelAndHudUI.Shutdown();
            PlayerInventorySystem.Shutdown();
            WorkshopChestSystem.Shutdown();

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
