using System;
using BepInEx.Configuration;
using BepInEx.Logging;
using FinalMod;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Self-contained module entry point integrated into Path of the Fallen.
    /// </summary>
    public static class PiratesModule
    {
        private static bool s_initialized;
        internal static ManualLogSource ModLogger;

        public static bool IsActive
        {
            get
            {
                return (FinalModulesConfig.EnableZakenShip == null || FinalModulesConfig.EnableZakenShip.Value) &&
                       (PiratesConfig.EnablePirates == null || PiratesConfig.EnablePirates.Value);
            }
        }

        public static void BindConfigs(ConfigFile config)
        {
            PiratesConfig.Bind(config);
        }

        public static void Init(ManualLogSource logger)
        {
            if (s_initialized) return;
            ModLogger = logger;

            PiratesLocalization.RegisterAll();
            NaglfarAtmosphereAndAudio.Init();
            ZakenOriginalL2Audio.Init();
            NaglfarShipController.Init();
            NaglfarCrewSystem.Init();
            AdmiralMorgrimBossController.Init();
            PirateLootRegistry.Init();
            ZakenEarringItems.Init();
            ZakenSeaChartSystem.Init();
            NaglfarBoardingChains.Init();
            GhostCannonSystem.Init();
            NaglfarMapTracker.Init();
            NaglfarWorldDirector.Init();
            PiratesConsoleCommands.Register();

            s_initialized = true;
            LogInfo("Zaken's Ship module initialized.");
        }

        public static void UpdateTick()
        {
            if (!s_initialized || !IsActive) return;

            NaglfarWorldDirector.UpdateTick();
            NaglfarMapTracker.UpdateTick();
            NaglfarAtmosphereAndAudio.UpdateTick();
            ZakenOriginalL2Audio.UpdateTick();
            GhostCannonSystem.UpdateClientVisuals();
            SalazarWaterAndBoardingSystem.UpdateClientVisuals();
            CorsairProjectileAndVfxPool.UpdateTick(UnityEngine.Time.deltaTime);
        }

        public static void Shutdown()
        {
            if (!s_initialized) return;

            NaglfarWorldDirector.Shutdown();
            NaglfarMapTracker.Shutdown();
            ZakenOriginalL2Audio.Shutdown();
            NaglfarAtmosphereAndAudio.Shutdown();
            GhostCannonSystem.Shutdown();
            CorsairProjectileAndVfxPool.Shutdown();
            CorsairWeaponAndCostumeBuilder.Shutdown();
            SalazarWaterAndBoardingSystem.Shutdown();
            NaglfarBoardingChains.Shutdown();
            ZakenSeaChartSystem.Shutdown();
            ZakenEarringItems.Shutdown();
            PirateLootRegistry.Shutdown();
            AdmiralMorgrimBossController.Shutdown();
            NaglfarCrewSystem.Shutdown();
            NaglfarShipController.Shutdown();

            s_initialized = false;
        }

        internal static void LogInfo(string msg)
        {
            if (ModLogger != null) ModLogger.LogInfo("[PathOfTheFallen/ZakenShip] " + msg);
        }

        internal static void LogWarn(string msg)
        {
            if (ModLogger != null) ModLogger.LogWarning("[PathOfTheFallen/ZakenShip] " + msg);
        }

        internal static void LogError(string msg)
        {
            if (ModLogger != null) ModLogger.LogError("[PathOfTheFallen/ZakenShip] " + msg);
        }
    }
}
