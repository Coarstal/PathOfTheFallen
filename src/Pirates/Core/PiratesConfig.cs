using BepInEx.Configuration;
using Jotunn.Utils;
using UnityEngine;

namespace FinalMod.Pirates
{
    public struct NaglfarTierStats
    {
        public int Tier;
        public string RomanLabel;
        public float BossMaxHp;
        public float BossDamageScale;
        public int BoatswainCount;
        public float BoatswainHp;
        public int RaiderCount;
        public float RaiderHp;
        public int MarksmanCount;
        public float MarksmanHp;
        public float CrewDamageScale;
        public float CannonPlayerDamage;
        public float CannonBoatDamage;
        public float ChainAnchorHp;
    }

    public static class PiratesConfig
    {
        public const string SectionName = "13. Zaken Ship";

        public static ConfigEntry<bool> EnablePirates;
        public static ConfigEntry<float> RespawnCooldownSeconds;
        public static ConfigEntry<bool> RequireBonemassDefeated;
        public static ConfigEntry<float> MapAreaRadius;
        public static ConfigEntry<float> MapFogDriftRadius;
        public static ConfigEntry<float> PatrolSpeed;
        public static ConfigEntry<float> ChaseSpeed;
        public static ConfigEntry<float> AggroRange;
        public static ConfigEntry<float> BoardingChainRange;
        public static ConfigEntry<float> CannonIntervalSeconds;
        public static ConfigEntry<float> MinPlayerShipHullFractionFromCannons;
        public static ConfigEntry<float> BossHealthMultiplier;
        public static ConfigEntry<float> BossDamageMultiplier;
        public static ConfigEntry<float> CrewHealthMultiplier;
        public static ConfigEntry<float> CrewDamageMultiplier;
        public static ConfigEntry<float> SinkingGraceSeconds;
        public static ConfigEntry<bool> EnableLocalStormAura;
        public static ConfigEntry<bool> RequireSeaChartForMap;
        public static ConfigEntry<int> SeaChartTraderPrice;
        public static ConfigEntry<int> SeaChartCasinoChipPrice;

        public static void Bind(ConfigFile config)
        {
            ConfigurationManagerAttributes adminAttr = new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 90 };

            EnablePirates = config.Bind(
                SectionName,
                "EnablePirates",
                true,
                new ConfigDescription("Enable Zaken's Ship world-roaming Epic Boss.", null, adminAttr));

            RespawnCooldownSeconds = config.Bind(
                SectionName,
                "RespawnCooldownSeconds",
                7200f,
                new ConfigDescription("Persistent respawn timer (in seconds) after Immortal Zaken is slain. Default: 7200 (2 hours).", new AcceptableValueRange<float>(60f, 86400f), adminAttr));

            RequireBonemassDefeated = config.Bind(
                SectionName,
                "RequireBonemassDefeated",
                true,
                new ConfigDescription("If true, Zaken's Ship stays dormant until Bonemass (defeated_bonemass) is defeated in the world.", null, adminAttr));

            MapAreaRadius = config.Bind(
                SectionName,
                "MapAreaRadius",
                210f,
                new ConfigDescription("Radius of the ghostly moving search area circle on the world map (meters).", new AcceptableValueRange<float>(80f, 600f), adminAttr));

            MapFogDriftRadius = config.Bind(
                SectionName,
                "MapFogDriftRadius",
                55f,
                new ConfigDescription("Maximum slow sinusoidal offset of the map fog marker around Zaken's Ship true position.", new AcceptableValueRange<float>(0f, 180f), adminAttr));

            PatrolSpeed = config.Bind(
                SectionName,
                "PatrolSpeed",
                8.5f,
                new ConfigDescription("Cruising speed of Zaken's Ship along deep-ocean routes (m/s).", new AcceptableValueRange<float>(3f, 20f), adminAttr));

            ChaseSpeed = config.Bind(
                SectionName,
                "ChaseSpeed",
                11.5f,
                new ConfigDescription("Wind-independent pursuit speed when chasing a player ship (m/s).", new AcceptableValueRange<float>(5f, 25f), adminAttr));

            AggroRange = config.Bind(
                SectionName,
                "AggroRange",
                140f,
                new ConfigDescription("Detection range for pursuing player ships in open ocean (meters).", new AcceptableValueRange<float>(60f, 260f), adminAttr));

            BoardingChainRange = config.Bind(
                SectionName,
                "BoardingChainRange",
                30f,
                new ConfigDescription("Distance at which Zaken's Ship fires spectral grappling chains to lock onto a player ship (meters).", new AcceptableValueRange<float>(16f, 46f), adminAttr));

            CannonIntervalSeconds = config.Bind(
                SectionName,
                "CannonIntervalSeconds",
                5.5f,
                new ConfigDescription("Interval between telegraphed broadside cannon volleys during naval chase (seconds).", new AcceptableValueRange<float>(2.5f, 15f), adminAttr));

            MinPlayerShipHullFractionFromCannons = config.Bind(
                SectionName,
                "MinPlayerShipHullFractionFromCannons",
                0.15f,
                new ConfigDescription("Naval cannonballs will never reduce a player ship's hull below this fraction of max HP (0.15 = 15% survival floor before boarding).", new AcceptableValueRange<float>(0.00f, 0.90f), adminAttr));

            BossHealthMultiplier = config.Bind(
                SectionName,
                "BossHealthMultiplier",
                1.0f,
                new ConfigDescription("Multiplier applied to Immortal Zaken's maximum HP.", new AcceptableValueRange<float>(0.25f, 5.0f), adminAttr));

            BossDamageMultiplier = config.Bind(
                SectionName,
                "BossDamageMultiplier",
                1.0f,
                new ConfigDescription("Multiplier applied to Immortal Zaken's ability & cannon damage.", new AcceptableValueRange<float>(0.25f, 5.0f), adminAttr));

            CrewHealthMultiplier = config.Bind(
                SectionName,
                "CrewHealthMultiplier",
                1.0f,
                new ConfigDescription("Multiplier applied to Zaken's Ship undead crew HP.", new AcceptableValueRange<float>(0.25f, 5.0f), adminAttr));

            CrewDamageMultiplier = config.Bind(
                SectionName,
                "CrewDamageMultiplier",
                1.0f,
                new ConfigDescription("Multiplier applied to Zaken's Ship undead crew damage.", new AcceptableValueRange<float>(0.25f, 5.0f), adminAttr));

            SinkingGraceSeconds = config.Bind(
                SectionName,
                "SinkingGraceSeconds",
                60f,
                new ConfigDescription("Calm floating window after Immortal Zaken falls before Zaken's Ship sinks.", new AcceptableValueRange<float>(15f, 180f), adminAttr));

            EnableLocalStormAura = config.Bind(
                SectionName,
                "EnableLocalStormAura",
                true,
                new ConfigDescription("Enable the eerie ghostly cyan storm atmosphere when near Zaken's Ship.", null, adminAttr));

            RequireSeaChartForMap = config.Bind(
                SectionName,
                "RequireSeaChartForMap",
                true,
                new ConfigDescription("If true, Zaken's Ship roaming search area on the world map is hidden until the player carries or studies the Cursed Sea Chart sold by Haldor, Hildir, or Vegasir.", null, adminAttr));

            SeaChartTraderPrice = config.Bind(
                SectionName,
                "SeaChartTraderPrice",
                1500,
                new ConfigDescription("Price in Coins for the Cursed Sea Chart sold by Haldor and Hildir once Zaken's Ship awakens.", new AcceptableValueRange<int>(100, 50000), adminAttr));

            SeaChartCasinoChipPrice = config.Bind(
                SectionName,
                "SeaChartCasinoChipPrice",
                150,
                new ConfigDescription("Price in Casino Chips for the Cursed Sea Chart at Vegasir's desk in the Dvergr Casino.", new AcceptableValueRange<int>(10, 5000), adminAttr));
        }

        public static NaglfarTierStats GetTierStats(int tier)
        {
            // Single unified Mistlands (Carapace Armor) balance for Immortal Zaken
            NaglfarTierStats s = new NaglfarTierStats();
            s.Tier = 3;
            s.RomanLabel = "";
            s.BossMaxHp = 12000f;
            s.BossDamageScale = 1.95f;
            s.BoatswainCount = 1;
            s.BoatswainHp = 2400f;
            s.RaiderCount = 2;
            s.RaiderHp = 780f;
            s.MarksmanCount = 2;
            s.MarksmanHp = 580f;
            s.CrewDamageScale = 1.55f;
            s.CannonPlayerDamage = 72f;
            s.CannonBoatDamage = 70f;
            s.ChainAnchorHp = 820f;

            float bossHpMult = BossHealthMultiplier != null ? BossHealthMultiplier.Value : 1.0f;
            float bossDmgMult = BossDamageMultiplier != null ? BossDamageMultiplier.Value : 1.0f;
            float crewHpMult = CrewHealthMultiplier != null ? CrewHealthMultiplier.Value : 1.0f;
            float crewDmgMult = CrewDamageMultiplier != null ? CrewDamageMultiplier.Value : 1.0f;

            s.BossMaxHp *= bossHpMult;
            s.BossDamageScale *= bossDmgMult;
            s.CannonPlayerDamage *= bossDmgMult;
            s.BoatswainHp *= crewHpMult;
            s.RaiderHp *= crewHpMult;
            s.MarksmanHp *= crewHpMult;
            s.CrewDamageScale *= crewDmgMult;

            return s;
        }
    }
}
