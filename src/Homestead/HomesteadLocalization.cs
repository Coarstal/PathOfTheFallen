using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;

namespace FinalMod.Homestead
{
    public static class HomesteadLocalization
    {
        private static bool s_registered;

        public static void Register()
        {
            if (s_registered) return;

            CustomLocalization loc = LocalizationManager.Instance.GetLocalization();
            if (loc == null) return;

            Dictionary<string, string> en = new Dictionary<string, string>
            {
                // Cultivator Category Tab
                { "jotunn_cat_potftreesdecor", "Trees & Decor" },

                // Berry Bushes
                { "potf_flora_raspberry_bush", "Raspberry Bush" },
                { "potf_flora_raspberry_bush_desc", "Plant a perennial raspberry bush that ripens fresh berries over time." },
                { "potf_flora_blueberry_bush", "Blueberry Bush" },
                { "potf_flora_blueberry_bush_desc", "Plant a perennial forest blueberry bush that ripens berries over time." },
                { "potf_flora_cloudberry_bush", "Cloudberry Bush" },
                { "potf_flora_cloudberry_bush_desc", "Plant a hardy cloudberry bush that ripens golden berries over time." },

                // Mushrooms & Wild Herbs
                { "potf_flora_mushroom_red", "Red Mushroom Patch" },
                { "potf_flora_mushroom_red_desc", "Cultivate forest red mushrooms that regrow after each harvest." },
                { "potf_flora_mushroom_yellow", "Yellow Mushroom Patch" },
                { "potf_flora_mushroom_yellow_desc", "Cultivate luminous yellow cave mushrooms that regrow after each harvest." },
                { "potf_flora_mushroom_blue", "Blue Mushroom Patch" },
                { "potf_flora_mushroom_blue_desc", "Cultivate rare blue mushrooms that regrow after each harvest." },
                { "potf_flora_smokepuff", "Smoke Puff Patch" },
                { "potf_flora_smokepuff_desc", "Cultivate Ashlands smoke puffs that regrow after each harvest." },
                { "potf_flora_fiddlehead", "Fiddlehead Fern" },
                { "potf_flora_fiddlehead_desc", "Plant edible Ashlands fiddlehead ferns that regrow after each harvest." },
                { "potf_flora_thistle", "Thistle Clump" },
                { "potf_flora_thistle_desc", "Plant glowing swamp thistle that regrows after each harvest." },
                { "potf_flora_dandelion", "Dandelion Patch" },
                { "potf_flora_dandelion_desc", "Plant meadow dandelions that regrow after each harvest." },

                // Rare Tree Saplings
                { "potf_sapling_ancient", "Ancient Tree Sapling" },
                { "potf_sapling_ancient_desc", "Grow a gnarled Ancient Swamp tree." },
                { "potf_sapling_yggdrasil", "Yggdrasil Shoot Sapling" },
                { "potf_sapling_yggdrasil_desc", "Grow a mystical Mistlands Yggdrasil shoot." },
                { "potf_sapling_autumn_birch", "Autumn Birch Sapling" },
                { "potf_sapling_autumn_birch_desc", "Grow a golden-leaved Plains autumn birch." },
                { "potf_sapling_ashwood", "Ashwood Sapling" },
                { "potf_sapling_ashwood_desc", "Grow a charred Ashlands ashwood tree." },

                // Decorative Flora
                { "potf_deco_beech_small", "Young Beech" },
                { "potf_deco_beech_small_desc", "Ornamental young meadow beech tree." },
                { "potf_deco_fir_small", "Young Fir" },
                { "potf_deco_fir_small_desc", "Ornamental small evergreen fir tree." },
                { "potf_deco_fir_dead_small", "Withered Small Fir" },
                { "potf_deco_fir_dead_small_desc", "Ornamental dry mountain fir tree." },
                { "potf_deco_bush_meadow", "Lush Green Bush" },
                { "potf_deco_bush_meadow_desc", "Ornamental leafy green garden shrub." },
                { "potf_deco_bush_heath", "Heath Bush" },
                { "potf_deco_bush_heath_desc", "Ornamental warm-toned heath shrub." },
                { "potf_deco_bush_plains", "Dense Plains Bush" },
                { "potf_deco_bush_plains_desc", "Ornamental dense thicket bush." },
                { "potf_deco_shrub_forest", "Forest Undergrowth" },
                { "potf_deco_shrub_forest_desc", "Ornamental low woodland shrub." },
                { "potf_deco_shrub_heath", "Golden Undergrowth" },
                { "potf_deco_shrub_heath_desc", "Ornamental low autumn shrub." },
                { "potf_deco_ygga_small", "Young Yggdrasil Bough" },
                { "potf_deco_ygga_small_desc", "Ornamental small Yggdrasil sapling shrub." },
                { "potf_deco_fern_ash", "Ashlands Fern" },
                { "potf_deco_fern_ash_desc", "Ornamental dark crimson Ashlands fern." },
                { "potf_deco_wall_vines", "Climbing Wall Ivy" },
                { "potf_deco_wall_vines_desc", "Ornamental green climbing vines that attach to walls and stonework." },

                // Hover & Uproot UI
                { "potf_hover_growth", "Growth: {0}% ({1})" },
                { "potf_hover_ripening", "Ripening: {0}% ({1})" },
                { "potf_hover_ready", "Ready to harvest (100%)" },
                { "potf_time_min_sec", "{0}m {1}s" },
                { "potf_time_sec", "{0}s" },
                { "potf_hover_uproot_hint", "[<color=yellow><b>MMB</b></color>] Uproot permanently" },
                { "potf_msg_uprooted", "Removed permanently" }
            };

            Dictionary<string, string> ru = new Dictionary<string, string>
            {
                // Cultivator Category Tab
                { "jotunn_cat_potftreesdecor", "Саженцы и декор" },

                // Berry Bushes
                { "potf_flora_raspberry_bush", "Малиновый куст" },
                { "potf_flora_raspberry_bush_desc", "Посадить многолетний куст малины, регулярно приносящий ягоды." },
                { "potf_flora_blueberry_bush", "Черничный куст" },
                { "potf_flora_blueberry_bush_desc", "Посадить лесной куст черники, регулярно приносящий ягоды." },
                { "potf_flora_cloudberry_bush", "Морошковый куст" },
                { "potf_flora_cloudberry_bush_desc", "Посадить выносливый куст морошки, регулярно приносящий золотистые ягоды." },

                // Mushrooms & Wild Herbs
                { "potf_flora_mushroom_red", "Грибница красных грибов" },
                { "potf_flora_mushroom_red_desc", "Вырастить лесные грибы, заново созревающие после каждого сбора." },
                { "potf_flora_mushroom_yellow", "Грибница жёлтых грибов" },
                { "potf_flora_mushroom_yellow_desc", "Вырастить светящиеся пещерные жёлтые грибы, созревающие вновь после сбора." },
                { "potf_flora_mushroom_blue", "Грибница синих грибов" },
                { "potf_flora_mushroom_blue_desc", "Вырастить редкие синие грибы, созревающие вновь после сбора." },
                { "potf_flora_smokepuff", "Грибница дымовиков" },
                { "potf_flora_smokepuff_desc", "Вырастить пепельные дымовики, созревающие вновь после каждого сбора." },
                { "potf_flora_fiddlehead", "Побеги орляка" },
                { "potf_flora_fiddlehead_desc", "Посадить съедобный папоротник-орляк, отрастающий заново после сбора." },
                { "potf_flora_thistle", "Куст чертополоха" },
                { "potf_flora_thistle_desc", "Посадить светящийся чертополох, отрастающий заново после каждого сбора." },
                { "potf_flora_dandelion", "Полянка одуванчиков" },
                { "potf_flora_dandelion_desc", "Посадить луговые одуванчики, отрастающие заново после каждого сбора." },

                // Rare Tree Saplings
                { "potf_sapling_ancient", "Саженец древнего дерева" },
                { "potf_sapling_ancient_desc", "Вырастить узловатое древнее дерево болот." },
                { "potf_sapling_yggdrasil", "Саженец побега Иггдрасиля" },
                { "potf_sapling_yggdrasil_desc", "Вырастить мистическое древо побега Иггдрасиля." },
                { "potf_sapling_autumn_birch", "Саженец осенней берёзы" },
                { "potf_sapling_autumn_birch_desc", "Вырастить золотистую осеннюю берёзу равнин." },
                { "potf_sapling_ashwood", "Саженец пепельного древа" },
                { "potf_sapling_ashwood_desc", "Вырастить обожжённое пепельное дерево Пеплоземель." },

                // Decorative Flora
                { "potf_deco_beech_small", "Молодой бук" },
                { "potf_deco_beech_small_desc", "Декоративное молодое деревце бука для двора и сада." },
                { "potf_deco_fir_small", "Молодая пихта" },
                { "potf_deco_fir_small_desc", "Декоративная невысокая вечнозелёная пихта." },
                { "potf_deco_fir_dead_small", "Сухая малая пихта" },
                { "potf_deco_fir_dead_small_desc", "Декоративное засохшее горное деревце." },
                { "potf_deco_bush_meadow", "Пышный зелёный куст" },
                { "potf_deco_bush_meadow_desc", "Декоративный густой садовый кустарник." },
                { "potf_deco_bush_heath", "Вересковый куст" },
                { "potf_deco_bush_heath_desc", "Декоративный кустарник тёплого осеннего оттенка." },
                { "potf_deco_bush_plains", "Густой степной куст" },
                { "potf_deco_bush_plains_desc", "Декоративный раскидистый кустарник." },
                { "potf_deco_shrub_forest", "Лесной подлесок" },
                { "potf_deco_shrub_forest_desc", "Декоративный низкий лесной кустик." },
                { "potf_deco_shrub_heath", "Золотистый подлесок" },
                { "potf_deco_shrub_heath_desc", "Декоративный низкий осенний кустик." },
                { "potf_deco_ygga_small", "Малый росток Иггдрасиля" },
                { "potf_deco_ygga_small_desc", "Декоративный молодой куст Иггдрасиля." },
                { "potf_deco_fern_ash", "Пепельный папоротник" },
                { "potf_deco_fern_ash_desc", "Декоративный багровый папоротник Пеплоземель." },
                { "potf_deco_wall_vines", "Настенный плющ" },
                { "potf_deco_wall_vines_desc", "Декоративная вьющаяся зелень, крепящаяся на стены домов и каменную кладку." },

                // Hover & Uproot UI
                { "potf_hover_growth", "Рост: {0}% ({1})" },
                { "potf_hover_ripening", "Созревание: {0}% ({1})" },
                { "potf_hover_ready", "Готово к сбору (100%)" },
                { "potf_time_min_sec", "{0} мин. {1} сек." },
                { "potf_time_sec", "{0} сек." },
                { "potf_hover_uproot_hint", "[<color=yellow><b>СКМ</b></color>] Выкорчевать навсегда" },
                { "potf_msg_uprooted", "Удалено навсегда" }
            };

            string langEn = "English";
            string langRu = "Russian";
            loc.AddTranslation(ref langEn, en);
            loc.AddTranslation(ref langRu, ru);
            s_registered = true;
        }
    }
}
