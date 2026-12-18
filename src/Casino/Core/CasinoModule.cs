using System;
using BepInEx.Configuration;
using BepInEx.Logging;
using FinalMod;
using UnityEngine;

namespace DvergrCasino
{
    /// <summary>
    /// Mistlands 3-Story Dvergr Casino module integrated into Path of the Fallen (07. Dvergr Casino):
    /// 1st Floor — Vegasir (1:1 Coin/Chip Cashier),
    /// 2nd Floor — Croupir (Multiplayer Roulette, Blackjack, Poker, Dice & Eitr Slots),
    /// 3rd Floor — Hazardor (Sacred Idol Vault selling Blessed & Destruction Idols).
    /// </summary>
    public static class CasinoModule
    {
        private static bool s_initialized;
        internal static ManualLogSource ModLogger;

        public static bool IsActive
        {
            get { return FinalModulesConfig.EnableDvergrCasino == null || FinalModulesConfig.EnableDvergrCasino.Value; }
        }

        public static void BindConfigs(ConfigFile config)
        {
            CasinoConfig.Bind(config);
        }

        public static void Init(ManualLogSource logger)
        {
            if (s_initialized) return;
            ModLogger = logger;

            CasinoLocalization.RegisterAll();
            CasinoChipSystem.Init();
            CasinoMusicAndSfx.Init();
            HazardorIdolShopSystem.Init();
            CasinoBuildingGenerator.Init();
            CasinoConsoleCommands.Register();

            s_initialized = true;
            LogInfo("Dvergr Casino module initialized (Vegasir 1F, Croupir 2F, Hazardor 3F).");
        }

        public static void UpdateTick()
        {
            if (!s_initialized || !IsActive) return;

            VegasirCashierUI.UpdateTick();
            HazardorIdolShopUI.UpdateTick();
            CasinoNoticeBoardUI.UpdateTick();
            CasinoGamesUI.UpdateTick();
            CasinoMusicAndSfx.UpdateTick();
            CasinoBuildingGenerator.UpdateDiscoveryTick();
        }

        public static void Shutdown()
        {
            if (!s_initialized) return;

            CasinoSeatedCamera.Exit();
            VegasirCashierUI.DestroyUI();
            HazardorIdolShopUI.DestroyUI();
            CasinoNoticeBoardUI.DestroyUI();
            CasinoGamesUI.DestroyUI();
            CasinoLedgerSystem.Shutdown();
            CasinoAssetAtlas.Shutdown();
            CasinoChipSystem.Shutdown();
            CasinoMusicAndSfx.Shutdown();
            HazardorIdolShopSystem.Shutdown();
            CasinoBuildingGenerator.Shutdown();

            s_initialized = false;
        }

        internal static void LogInfo(string msg)
        {
            if (ModLogger != null) ModLogger.LogInfo("[PathOfTheFallen/DvergrCasino] " + msg);
        }

        internal static void LogWarn(string msg)
        {
            if (ModLogger != null) ModLogger.LogWarning("[PathOfTheFallen/DvergrCasino] " + msg);
        }

        internal static void LogError(string msg)
        {
            if (ModLogger != null) ModLogger.LogError("[PathOfTheFallen/DvergrCasino] " + msg);
        }
    }
}
