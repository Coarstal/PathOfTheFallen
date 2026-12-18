using BepInEx.Configuration;
using UnityEngine;

namespace DvergrCasino
{
    public static class CasinoConfig
    {
        private const string SectionGeneral = "07. Dvergr Casino - General";
        private const string SectionEconomy = "07. Dvergr Casino - Chips & Games";
        private const string SectionIdolVault = "07. Dvergr Casino - Idol Vault (3rd Floor)";
        private const string SectionAudio = "07. Dvergr Casino - Audio";

        public static ConfigEntry<float> BarrierRadius;
        public static ConfigEntry<float> MapDiscoveryRadius;
        public static ConfigEntry<int> WorldCandidateCount;

        public static ConfigEntry<int> CoinsPerChip;
        public static ConfigEntry<int> MinBetChips;
        public static ConfigEntry<int> PokerMinBetChips;
        public static ConfigEntry<int> MaxBetChips;
        public static ConfigEntry<int> BigWinAnnounceThresholdChips;

        public static ConfigEntry<int> BiomeTierStockLimit;
        public static readonly ConfigEntry<int>[] BlessedIdolPrices = new ConfigEntry<int>[8];
        public static readonly ConfigEntry<int>[] DestructionIdolPrices = new ConfigEntry<int>[8];

        public static readonly ConfigEntry<int>[] EnchantTrophyPrices = new ConfigEntry<int>[7];
        public static ConfigEntry<int> BossTrophyStockLimit;
        public static readonly ConfigEntry<int>[] BossTrophyPrices = new ConfigEntry<int>[7];
        public static ConfigEntry<int> FullShopRestockPrice;
        public static ConfigEntry<int> GemstoneStockLimit;
        public static ConfigEntry<int> AshlandsGemstonePrice;
        public static ConfigEntry<int> DeepNorthGemstonePrice;

        public static ConfigEntry<bool> EnableCasinoMusic;
        public static ConfigEntry<float> CasinoMusicVolume;
        public static ConfigEntry<bool> EnableCasinoSfx;

        private static readonly int[] DefaultBlessedChipPrices = new int[8]
        {
            150,   // T0 Meadows (Wooden)        = 1,500 Coins
            250,   // T1 Black Forest (Bronze)   = 2,500 Coins
            400,   // T2 Swamp (Iron)            = 4,000 Coins
            600,   // T3 Mountain (Silver)       = 6,000 Coins
            850,   // T4 Plains (Black Metal)    = 8,500 Coins
            1200,  // T5 Mistlands (BlackMarble) = 12,000 Coins
            2000,  // T6 Ashlands (Flametal)     = 20,000 Coins
            3000   // T7 Deep North (Bloodgold)  = 30,000 Coins
        };

        private static readonly int[] DefaultDestructionChipPrices = new int[8]
        {
            400,   // T0 Meadows (Wooden)        = 4,000 Coins
            650,   // T1 Black Forest (Bronze)   = 6,500 Coins
            1000,  // T2 Swamp (Iron)            = 10,000 Coins
            1500,  // T3 Mountain (Silver)       = 15,000 Coins
            2100,  // T4 Plains (Black Metal)    = 21,000 Coins
            3000,  // T5 Mistlands (BlackMarble) = 30,000 Coins
            5000,  // T6 Ashlands (Flametal)     = 50,000 Coins
            7500   // T7 Deep North (Bloodgold)  = 75,000 Coins
        };

        private static readonly string[] TierNames = new string[8]
        {
            "T0_Meadows_Wooden",
            "T1_BlackForest_Bronze",
            "T2_Swamp_Iron",
            "T3_Mountain_Silver",
            "T4_Plains_BlackMetal",
            "T5_Mistlands_BlackMarble",
            "T6_Ashlands_Flametal",
            "T7_DeepNorth_Bloodgold"
        };

        private static readonly int[] DefaultEnchantTrophyChipPrices = new int[7]
        {
            15,   // T0 TrophyDeer (Eikthyr)
            25,   // T1 TrophyForestTroll (The Elder)
            35,   // T2 TrophyBlob (Bonemass)
            50,   // T3 TrophyHatchling (Moder)
            70,   // T4 TrophyDeathsquito (Yagluth)
            95,   // T5 TrophySeeker (The Queen)
            130   // T6 TrophyAsksvin (Fader)
        };

        private static readonly string[] EnchantTrophyCfgNames = new string[7]
        {
            "T0_Deer_Eikthyr",
            "T1_ForestTroll_Elder",
            "T2_Blob_Bonemass",
            "T3_Drake_Moder",
            "T4_Deathsquito_Yagluth",
            "T5_Seeker_Queen",
            "T6_Asksvin_Fader"
        };

        private static readonly int[] DefaultBossTrophyChipPrices = new int[7]
        {
            3000,   // T0 TrophyEikthyr
            5000,   // T1 TrophyTheElder
            8000,   // T2 TrophyBonemass
            12000,  // T3 TrophyDragonQueen (Moder)
            18000,  // T4 TrophyGoblinKing (Yagluth)
            28000,  // T5 TrophySeekerQueen (The Queen)
            40000   // T6 TrophyFader (Fader)
        };

        private static readonly string[] BossTrophyCfgNames = new string[7]
        {
            "T0_Eikthyr",
            "T1_TheElder",
            "T2_Bonemass",
            "T3_Moder",
            "T4_Yagluth",
            "T5_TheQueen",
            "T6_Fader"
        };

        public static void Bind(ConfigFile config)
        {
            ConfigurationManagerAttributes adminAttr = new ConfigurationManagerAttributes { IsAdminOnly = true };

            BarrierRadius = config.Bind(
                SectionGeneral,
                "CasinoDomeRadius",
                23f,
                new ConfigDescription("Radius (in meters) of the Haldor/Hildir magic barrier protecting the Dvergr Casino pyramid, repelling monsters/projectiles and clearing mist.", new AcceptableValueRange<float>(18f, 40f), adminAttr));

            MapDiscoveryRadius = config.Bind(
                SectionGeneral,
                "MapDiscoveryRadius",
                300f,
                new ConfigDescription("Distance (in meters) at which the unique Dvergr Casino map icon is revealed to nearby players (like Haldor/Hildir).", new AcceptableValueRange<float>(50f, 600f), adminAttr));

            WorldCandidateCount = config.Bind(
                SectionGeneral,
                "WorldCandidateCount",
                8,
                new ConfigDescription("Number of candidate Mistlands locations generated per world; the first one discovered locks as the single unique Casino in the world.", new AcceptableValueRange<int>(1, 20), adminAttr));

            CoinsPerChip = config.Bind(
                SectionEconomy,
                "CoinsPerChip",
                10,
                new ConfigDescription("1:1 exchange rate in Coins for 1 Casino Chip at Vegasir's cashier desk (buy for X Coins, sell back for X Coins with 0% fee).", new AcceptableValueRange<int>(1, 1000), adminAttr));

            MinBetChips = config.Bind(
                SectionEconomy,
                "MinBetChips",
                1,
                new ConfigDescription("Minimum bet in Casino Chips across 2nd-floor games (except Poker, which uses PokerMinBetChips).", new AcceptableValueRange<int>(1, 100), adminAttr));

            PokerMinBetChips = config.Bind(
                SectionEconomy,
                "PokerMinBetChips",
                10,
                new ConfigDescription("Minimum initial bet (ante) in Casino Chips required to deal a hand at the Poker table.", new AcceptableValueRange<int>(1, 1000), adminAttr));

            MaxBetChips = config.Bind(
                SectionEconomy,
                "MaxTableBetChipsHighRoller",
                10000000,
                new ConfigDescription("Maximum bet (in Casino Chips) across 2nd-floor games and Monopoly buy-in (supports chips up to 1,000,000).", new AcceptableValueRange<int>(10, 100000000), adminAttr));

            BigWinAnnounceThresholdChips = config.Bind(
                SectionEconomy,
                "BigWinAnnounceThresholdChips",
                100,
                new ConfigDescription("Net profit threshold (in Chips) that triggers celebratory sparks, Croupir applause, and an announcement inside the Casino.", new AcceptableValueRange<int>(20, 10000), adminAttr));

            BiomeTierStockLimit = config.Bind(
                SectionIdolVault,
                "BiomeTierStockLimit",
                5,
                new ConfigDescription("Shared world purchase limit per biome tier at Hazardor's 3rd-floor Idol Vault (default 5/5). Slaying that biome's Main Boss refills its tier stock back to full.", new AcceptableValueRange<int>(1, 50), adminAttr));

            for (int t = 0; t < 8; t++)
            {
                BlessedIdolPrices[t] = config.Bind(
                    SectionIdolVault,
                    "BlessedIdolPrice_" + TierNames[t],
                    DefaultBlessedChipPrices[t],
                    new ConfigDescription("Price in Casino Chips for Blessed Battle/Protection Idols of " + TierNames[t] + ".", new AcceptableValueRange<int>(1, 100000), adminAttr));

                DestructionIdolPrices[t] = config.Bind(
                    SectionIdolVault,
                    "DestructionIdolPrice_" + TierNames[t],
                    DefaultDestructionChipPrices[t],
                    new ConfigDescription("Price in Casino Chips for Idols of Destruction (Battle/Protection) of " + TierNames[t] + ".", new AcceptableValueRange<int>(1, 250000), adminAttr));
            }

            for (int m = 0; m < 7; m++)
            {
                EnchantTrophyPrices[m] = config.Bind(
                    SectionIdolVault,
                    "EnchantTrophyPrice_" + EnchantTrophyCfgNames[m],
                    DefaultEnchantTrophyChipPrices[m],
                    new ConfigDescription("Price in Casino Chips for 1x mob trophy (" + EnchantTrophyCfgNames[m] + ") used to upgrade Boss Soul Enchantments at Hazardor's 3rd-floor shop (unlimited stock).", new AcceptableValueRange<int>(1, 50000), adminAttr));

                BossTrophyPrices[m] = config.Bind(
                    SectionIdolVault,
                    "BossTrophyPrice_" + BossTrophyCfgNames[m],
                    DefaultBossTrophyChipPrices[m],
                    new ConfigDescription("Price in Casino Chips for 1x Boss Trophy (" + BossTrophyCfgNames[m] + ") at Hazardor's shop (unlocked strictly after defeating that Boss).", new AcceptableValueRange<int>(100, 1000000), adminAttr));
            }

            BossTrophyStockLimit = config.Bind(
                SectionIdolVault,
                "BossTrophyStockLimit",
                1,
                new ConfigDescription("Shared world purchase limit per Boss Trophy at Hazardor's shop (default 1/1). Replenished by slaying that Boss again or clicking Refresh All Assortment.", new AcceptableValueRange<int>(1, 20), adminAttr));

            FullShopRestockPrice = config.Bind(
                SectionIdolVault,
                "FullShopRestockChipPrice",
                10000,
                new ConfigDescription("Price in Casino Chips to immediately replenish Hazardor's entire unlocked assortment (all Idols, Gemstones, and Boss Trophies) back to full stock.", new AcceptableValueRange<int>(100, 1000000), adminAttr));

            GemstoneStockLimit = config.Bind(
                SectionIdolVault,
                "GemstoneStockLimit",
                5,
                new ConfigDescription("Shared world purchase limit per Gemstone realm (5/5 for Ashlands Gemstones refilled by slaying Fader; 5/5 for Deep North Ancient Gemstones refilled by slaying The Frozen King).", new AcceptableValueRange<int>(1, 50), adminAttr));

            AshlandsGemstonePrice = config.Bind(
                SectionIdolVault,
                "AshlandsGemstonePrice",
                500,
                new ConfigDescription("Price in Casino Chips for 1x Ashlands Gemstone (Jade, Iolite, Bloodstone) at Hazardor after defeating Fader.", new AcceptableValueRange<int>(1, 100000), adminAttr));

            DeepNorthGemstonePrice = config.Bind(
                SectionIdolVault,
                "DeepNorthGemstonePrice",
                750,
                new ConfigDescription("Price in Casino Chips for 1x Deep North Ancient Gemstone at Hazardor after defeating The Frozen King.", new AcceptableValueRange<int>(1, 250000), adminAttr));

            // Client-side comfortable audio settings
            EnableCasinoMusic = config.Bind(
                SectionAudio,
                "EnableCasinoMusic",
                true,
                new ConfigDescription("Play 'The Witcher 3 - A Story You Won't Believe (Gwent / Tavern)' soundtrack while inside the Dvergr Casino barrier."));

            CasinoMusicVolume = config.Bind(
                SectionAudio,
                "CasinoMusicVolume",
                0.35f,
                new ConfigDescription("Relative volume (0.0 - 1.0) of the Dvergr Casino background music (also scales with Valheim's Music Volume slider).", new AcceptableValueRange<float>(0f, 1f)));

            EnableCasinoSfx = config.Bind(
                SectionAudio,
                "EnableCasinoSfx",
                true,
                new ConfigDescription("Enable 3D casino sound effects (chips, cards, roulette wheel, dice, slot reels, jackpot chimes)."));
        }

        public static int GetBlessedChipPrice(int tier)
        {
            int c = Mathf.Clamp(tier, 0, 7);
            return BlessedIdolPrices[c] != null ? Mathf.Max(1, BlessedIdolPrices[c].Value) : DefaultBlessedChipPrices[c];
        }

        public static int GetDestructionChipPrice(int tier)
        {
            int c = Mathf.Clamp(tier, 0, 7);
            return DestructionIdolPrices[c] != null ? Mathf.Max(1, DestructionIdolPrices[c].Value) : DefaultDestructionChipPrices[c];
        }

        public static int GetEnchantTrophyChipPrice(int index)
        {
            int c = Mathf.Clamp(index, 0, 6);
            return EnchantTrophyPrices[c] != null ? Mathf.Max(1, EnchantTrophyPrices[c].Value) : DefaultEnchantTrophyChipPrices[c];
        }

        public static int GetBossTrophyChipPrice(int index)
        {
            int c = Mathf.Clamp(index, 0, 6);
            return BossTrophyPrices[c] != null ? Mathf.Max(1, BossTrophyPrices[c].Value) : DefaultBossTrophyChipPrices[c];
        }

        public static int GetFullShopRestockChipPrice()
        {
            return FullShopRestockPrice != null ? Mathf.Max(1, FullShopRestockPrice.Value) : 10000;
        }

        public static int GetGemstoneChipPrice(int gemPool)
        {
            if (gemPool == 1)
            {
                return DeepNorthGemstonePrice != null ? Mathf.Max(1, DeepNorthGemstonePrice.Value) : 750;
            }
            return AshlandsGemstonePrice != null ? Mathf.Max(1, AshlandsGemstonePrice.Value) : 500;
        }

        public static int GetMinBetForGame(CasinoGameKind kind)
        {
            if (kind == CasinoGameKind.Poker)
            {
                return PokerMinBetChips != null ? Mathf.Max(1, PokerMinBetChips.Value) : 10;
            }
            return MinBetChips != null ? Mathf.Max(1, MinBetChips.Value) : 1;
        }
    }
}
