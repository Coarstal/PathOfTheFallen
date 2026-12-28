using System.Collections.Generic;
using Jotunn.Managers;

namespace FinalMod.Pirates
{
    public static class PiratesLocalization
    {
        private static bool s_registered;

        public static void RegisterAll()
        {
            if (s_registered) return;

            var loc = LocalizationManager.Instance.GetLocalization();

            string langEn = "English";
            loc.AddTranslation(ref langEn, new Dictionary<string, string>
            {
                { "pir_ship_name", "Zaken's Ship" },
                { "pir_map_label", "Zaken" },
                { "pir_boss_morgrim", "Immortal Zaken" },
                { "pir_crew_boatswain", "Pirate Zombie Captain" },
                { "pir_crew_raider", "Doll Blader" },
                { "pir_crew_deckhand", "Pirate Zombie" },
                { "pir_crew_marksman", "Vale Master" },
                { "pir_crew_marksman_magma", "Necromancer of Destruction" },
                { "pir_crew_cannoneer", "Pirate Zombie" },
                { "pir_boarding_ladder", "Boarding Ladder" },
                { "pir_chain_anchor", "Cursed Grappling Chain" },
                { "pir_chain_anchor_hover", "Cursed Grappling Chain ({0}/{1} HP)\nCut both chains to break free!" },
                { "pir_captain_chest", "Zaken's Chest" },
                { "pir_supply_barrel", "Ship Barrel" },
                { "pir_item_zaken_earring", "Zaken's Earring" },
                { "pir_item_zaken_earring_desc", "Captain Zaken's silver pirate earring: a beaded shackle hoop with hinged pin and an eight-claw skeletal talon cage holding a fiery amber stone." },
                { "pir_item_immortal_zaken_earring", "<color=#FFD966>Immortal Zaken's Earring</color>" },
                { "pir_item_immortal_zaken_earring_desc", "A gold-trimmed silver heirloom of Immortal Zaken, its beaded hoop and clawed talon cage cradling a molten crimson-amber stone." },
                { "pir_ear_stat_elem_res", "Elemental Damage Taken: <color=#68D8FF>-{0:0.#}%</color>" },
                { "pir_ear_stat_eitr_regen", "Max Eitr: <color=#B388FF>+{0}</color>  |  Stamina & Eitr Regen: <color=#68FFA4>+{1}%</color>" },
                { "pir_ear_stat_vamp_heal", "Vampiric Rage (Melee): <color=#FF6B6B>{0:0.#}%</color>  |  Healing Received: <color=#68FFA4>+{1}%</color>" },
                { "pir_ear_stat_bleed", "Bleed Resist: <color=#FFA726>+{0}%</color>  |  Melee Bleed Chance: <color=#FF6B6B>{1}%</color>" },
                { "pir_ear_stat_stagger_mental", "Stagger Taken/Dealt: <color=#FFA726>-{0}%</color> / <color=#68FFA4>+{0}%</color>  |  Debuff Duration: <color=#68D8FF>-{0}%</color>" },
                { "pir_ear_stat_dark_undead", "Dark Attribute: <color=#C58BFF>-15%</color> Undead/Ghost Dmg  |  <color=#FFE082>+10</color> Spirit (Melee)" },
                { "pir_ear_mastery12_zaken", "◆ Forge Mastery (+12): <color=#68FFA4>+1.5%</color> Vampiric Rage, <color=#68FFA4>+5%</color> Healing" },
                { "pir_ear_mastery12_immortal", "◆ Forge Mastery (+12): <color=#68FFA4>+2%</color> Vampiric Rage, <color=#68FFA4>-10%</color> Attack/Block Stamina" },
                { "pir_ear_mastery12_locked", "◆ Forge Mastery (+12): <color=#8A8A8A>Upgraded only at the Forge of Potential (up to +12)</color>" },
                { "pir_ear_rule_nostack", "<color=#9E9688>Effects of two Zaken earrings do not stack (strongest applies).</color>" },
                { "pir_se_abyss_snare", "Chains of the Abyss" },
                { "pir_se_abyss_snare_tip", "Dragged down by spectral shackles. Movement slowed." },
                { "pir_se_hook_slow", "Main-Gauche Sweep" },
                { "pir_se_hook_slow_tip", "Slashed across the tendon by a duelist's parrying dagger. Movement speed reduced by 30%." },

                // Standalone fallback tokens matching PathOfTheFallen's 6 Combat Injury debuffs
                { "pir_potf_bleed", "Laceration (Bleeding)" },
                { "pir_potf_bleed_tip", "Periodic blood loss; worsened while sprinting or rolling." },
                { "pir_potf_hamstrung", "Pierced Tendon" },
                { "pir_potf_hamstrung_tip", "Movement speed reduced by 25%; jump and dodge stamina cost increased." },
                { "pir_potf_sunder", "Sundered Armor" },
                { "pir_potf_sunder_tip", "Total armor reduced by 30%." },
                { "pir_potf_winded", "Winded" },
                { "pir_potf_winded_tip", "Stamina regeneration reduced by 50%." },
                { "pir_potf_eitrburn", "Eitr Burn" },
                { "pir_potf_eitrburn_tip", "Eitr regeneration reduced by 40%." },
                { "pir_potf_rot", "Putrid Rot" },
                { "pir_potf_rot_tip", "Health regeneration and healing reduced by 50%." },

                { "pir_msg_awakened", "The waters darken... Zaken's ship has risen from the abyss! Traders now sell the Cursed Compass of Zaken." },
                { "pir_item_sea_chart", "Cursed Compass of Zaken" },
                { "pir_item_sea_chart_desc", "An aged brass naval compass bound with spectral ink from Devil's Isle. When dropped, its glowing needle swings toward Zaken's Ship. While carried, it reveals Zaken's roaming search area on the world map.\n\n<color=#FFE082>[Right-Click]</color> Attune permanently to memorize Zaken's route (persists after death)." },
                { "pir_chart_status_learned", "◆ Navigation: <color=#68FFA4>Zaken's route attuned permanently</color>" },
                { "pir_chart_status_unlearned", "◆ Navigation: <color=#FFD966>Active while carried — Right-Click to attune permanently</color>" },
                { "pir_chart_sea_alive", "◆ Sea Status: <color=#60F8DE>Zaken's Ship is currently prowling the ocean</color>" },
                { "pir_chart_sea_dormant", "◆ Sea Status: <color=#9E9688>Submerged in the abyss (awaiting respawn)</color>" },
                { "pir_msg_chart_learned", "Cursed Compass attuned! Zaken's ghostly search zone is now permanently marked on your map." },
                { "pir_msg_chart_already", "You are already attuned to Zaken's Ship — pass this compass to an ally!" },
                { "pir_vegasir_chart_buy", "Cursed Compass\n<size=13><color=#FFE670>({0} Chips)</color></size>" },
                { "pir_vegasir_chart_owned", "Cursed Compass (Attuned)\n<size=13><color=#B8EAD0>Buy extra ({0} Chips)</color></size>" },
                { "pir_vegasir_chart_bought", "Purchased Cursed Compass of Zaken for {0} Chips!" },
                { "pir_vegasir_chart_inv_full", "Not enough space in inventory for Cursed Compass of Zaken!" },
                { "pir_msg_respawn", "A ghostly horn echoes across the sea... Zaken's ship sails once more!" },
                { "pir_msg_tier_up", "Darkness swells across the ocean — Zaken's ship has grown stronger!" },
                { "pir_msg_zaken_awaken_crew", "The ship's guard has fallen! Immortal Zaken enters the fray!" },
                { "pir_msg_zaken_awaken_hit", "You have provoked Immortal Zaken!" },
                { "pir_msg_wraith_phase", "Immortal Zaken shrouds the deck in blood-mist and awakens his five cursed blades!" },
                { "pir_msg_shield_summon", "Immortal Zaken summons 2 Pirate Zombie Captains to his aid!" },
                { "pir_msg_shield_boatswains", "Immortal Zaken's Soul-Shield is invulnerable while his 2 Pirate Zombie Captains still stand!" },
                { "pir_msg_shield_broken", "Both Pirate Zombie Captains have fallen! Immortal Zaken's Soul-Shield shatters!" },
                { "pir_msg_victory", "Immortal Zaken has fallen! The cursed chains shatter and Zaken's Chest in the cabin is unlocked!" },
                { "pir_msg_cabin_locked", "The chest is bound by a blood-curse while Immortal Zaken still lives!" },
                { "pir_msg_chained", "Harpoons lock your ship to Zaken's ship! Climb the boarding ladder and slay Immortal Zaken to break free!" },
                { "pir_msg_chains_broken", "The cursed chains shatter! Your ship's helm is free once more!" },
                { "pir_rudder_locked_hover", "Rudder Locked\nBound by Zaken's ship until Immortal Zaken falls!" },
                { "pir_msg_rudder_locked", "Your ship is harpooned to Zaken's ship — slay Immortal Zaken to unlock the helm!" },
                { "pir_barrel_name", "Candle Barrel" },
                { "pir_barrel_prompt_light", "[<color=yellow><b>$KEY_Use</b></color>] Ignite" },
                { "pir_msg_shroud_block", "The Cursed Shroud deflects distant blows! Close in and board Zaken's ship!" },
                { "pir_msg_sinking_countdown", "Zaken's ship sinks into the abyss in {0} seconds! Return to your ship!" },
                { "pir_msg_sinking_now", "Zaken's ship descends into the depths!" },

                { "pir_bark_engage", "Kneel before Zaken! Your blood belongs to the deep!" },
                { "pir_bark_chains", "Drop the chains! None escape Devil's Isle or my galleon!" },
                { "pir_bark_wraith_phase", "Awaken, blades of blood and starlight — tear them apart!" },
                { "pir_bark_shield_summon", "Executioners of the Deep, rise from the hold! Guard your master!" },
                { "pir_bark_enrage", "Crimson tide, devour their souls!" },
                { "pir_bark_death", "Even eternity... bleeds dry..." }
            });

            string langRu = "Russian";
            loc.AddTranslation(ref langRu, new Dictionary<string, string>
            {
                { "pir_ship_name", "Корабль Закена" },
                { "pir_map_label", "Закен" },
                { "pir_boss_morgrim", "Бессмертный Закен" },
                { "pir_crew_boatswain", "Капитан Пиратов Зомби" },
                { "pir_crew_raider", "Кукла" },
                { "pir_crew_deckhand", "Пират Зомби" },
                { "pir_crew_marksman", "Хозяин Долин" },
                { "pir_crew_marksman_magma", "Некромант Разрушения" },
                { "pir_crew_cannoneer", "Пират Зомби" },
                { "pir_boarding_ladder", "Штормтрап" },
                { "pir_chain_anchor", "Проклятая абордажная цепь" },
                { "pir_chain_anchor_hover", "Проклятая цепь ({0}/{1} ОЗ)\nПерерубите обе цепи, чтобы вырваться!" },
                { "pir_captain_chest", "Сундук Закена" },
                { "pir_supply_barrel", "Корабельная бочка" },
                { "pir_item_zaken_earring", "Серьга Закена" },
                { "pir_item_zaken_earring_desc", "Серебряная серьга капитана Закена: сегментированная дужка с зернью и застёжкой на шарнире, удерживающая восемь когтей вокруг огненно-янтарного камня." },
                { "pir_item_immortal_zaken_earring", "<color=#FFD966>Серьга Бессмертного Закена</color>" },
                { "pir_item_immortal_zaken_earring_desc", "Серьга Бессмертного Закена из серебра с позолоченной филигранью, венцом и шарнирным подвесом, удерживающая раскалённый багрово-янтарный кристалл." },
                { "pir_ear_stat_elem_res", "Стихийный урон: <color=#68D8FF>-{0:0.#}%</color>" },
                { "pir_ear_stat_eitr_regen", "Макс. Эйтр: <color=#B388FF>+{0}</color>  |  Реген выносл. и Эйтра: <color=#68FFA4>+{1}%</color>" },
                { "pir_ear_stat_vamp_heal", "Гнев Вампира (ближ. бой): <color=#FF6B6B>{0:0.#}%</color>  |  Получаемое лечение: <color=#68FFA4>+{1}%</color>" },
                { "pir_ear_stat_bleed", "Защита от кровотеч.: <color=#FFA726>+{0}%</color>  |  Шанс кровотеч.: <color=#FF6B6B>{1}%</color>" },
                { "pir_ear_stat_stagger_mental", "Ошеломление вх./исх.: <color=#FFA726>-{0}%</color> / <color=#68FFA4>+{0}%</color>  |  Длит. дебаффов: <color=#68D8FF>-{0}%</color>" },
                { "pir_ear_stat_dark_undead", "Атрибут Тьмы: <color=#C58BFF>-15%</color> урона от нежити  |  <color=#FFE082>+10</color> урона Духом" },
                { "pir_ear_mastery12_zaken", "◆ Мастерство закалки (+12): Гнев Вампира <color=#68FFA4>+1.5%</color>, лечение <color=#68FFA4>+5%</color>" },
                { "pir_ear_mastery12_immortal", "◆ Мастерство закалки (+12): Гнев Вампира <color=#68FFA4>+2%</color>, выносл. атаки/блока <color=#68FFA4>-10%</color>" },
                { "pir_ear_mastery12_locked", "◆ Мастерство закалки (+12): <color=#8A8A8A>улучшается только в Кузнице возможностей (до +12)</color>" },
                { "pir_ear_rule_nostack", "<color=#9E9688>Эффекты двух серёг Закена не суммируются (действует сильнейшая).</color>" },
                { "pir_se_abyss_snare", "Оковы Пучины" },
                { "pir_se_abyss_snare_tip", "Призрачные цепи тянут на дно. Скорость снижена." },
                { "pir_se_hook_slow", "Подсечка дагой" },
                { "pir_se_hook_slow_tip", "Подрезанное сухожилие от удара абордажной даги. Скорость передвижения снижена на 30%." },

                // Standalone fallback tokens matching PathOfTheFallen's 6 Combat Injury debuffs
                { "pir_potf_bleed", "Рваная рана (Кровотечение)" },
                { "pir_potf_bleed_tip", "Периодическая потеря крови; усиливается при беге и перекатах." },
                { "pir_potf_hamstrung", "Простреленное сухожилие" },
                { "pir_potf_hamstrung_tip", "Скорость снижена на 25%; прыжки и перекаты тратят больше выносливости." },
                { "pir_potf_sunder", "Раскол брони" },
                { "pir_potf_sunder_tip", "Общая броня снижена на 30%." },
                { "pir_potf_winded", "Выбитое дыхание" },
                { "pir_potf_winded_tip", "Восстановление выносливости снижено на 50%." },
                { "pir_potf_eitrburn", "Ожог Эйтра" },
                { "pir_potf_eitrburn_tip", "Восстановление Эйтра снижено на 40%." },
                { "pir_potf_rot", "Трупное гниение" },
                { "pir_potf_rot_tip", "Регенерация здоровья и лечение снижены на 50%." },

                { "pir_msg_awakened", "Воды темнеют... Корабль Закена поднялся из бездны! У торговцев появился Проклятый компас Закена." },
                { "pir_item_sea_chart", "Проклятый компас Закена" },
                { "pir_item_sea_chart_desc", "Старинный латунный морской компас с руническим циферблатом Острова Дьявола. На земле его светящаяся стрелка указывает прямо на Корабль Закена. Пока компас в инвентаре, на карте мира виден блуждающий район поиска.\n\n<color=#FFE082>[ПКМ]</color> Настроиться навсегда, чтобы запомнить маршрут Закена (сохраняется после смерти)." },
                { "pir_chart_status_learned", "◆ Навигация: <color=#68FFA4>Маршрут Закена настроен навсегда</color>" },
                { "pir_chart_status_unlearned", "◆ Навигация: <color=#FFD966>Работает в инвентаре — нажмите ПКМ, чтобы настроиться навсегда</color>" },
                { "pir_chart_sea_alive", "◆ Океан: <color=#60F8DE>Корабль Закена сейчас бороздит моря</color>" },
                { "pir_chart_sea_dormant", "◆ Океан: <color=#9E9688>Скрыт в бездне (ожидает возрождения)</color>" },
                { "pir_msg_chart_learned", "Компас Закена настроен! Призрачный район поиска Корабля Закена навсегда отмечен на вашей карте." },
                { "pir_msg_chart_already", "Вы уже настроены на маршрут Закена — передайте этот компас союзнику!" },
                { "pir_vegasir_chart_buy", "Компас Закена\n<size=13><color=#FFE670>({0} фишек)</color></size>" },
                { "pir_vegasir_chart_owned", "Компас Закена (✓ Изучен)\n<size=13><color=#B8EAD0>Купить ещё ({0} фишек)</color></size>" },
                { "pir_vegasir_chart_bought", "Куплен Проклятый компас Закена за {0} фишек!" },
                { "pir_vegasir_chart_inv_full", "Недостаточно места в инвентаре для Проклятого компаса Закена!" },
                { "pir_msg_respawn", "Призрачный горн гремит над морями... Корабль Закена снова в пути!" },
                { "pir_msg_tier_up", "Тьма сгущается над океаном — корабль Закена усилился!" },
                { "pir_msg_zaken_awaken_crew", "Стража корабля Закена пала! Бессмертный Закен вступает в бой!" },
                { "pir_msg_zaken_awaken_hit", "Вы бросили вызов Бессмертному Закену!" },
                { "pir_msg_wraith_phase", "Бессмертный Закен окутывает палубу кровавым туманом и пробуждает пять проклятых рапир!" },
                { "pir_msg_shield_summon", "Бессмертный Закен призывает на помощь 2 Капитанов Пиратов Зомби!" },
                { "pir_msg_shield_boatswains", "Щит Бессмертного Закена неуязвим, пока живы призванные Капитаны Пиратов Зомби!" },
                { "pir_msg_shield_broken", "Оба Капитана Пиратов Зомби пали! Щит бессмертия Бессмертного Закена расколот!" },
                { "pir_msg_victory", "Бессмертный Закен повержен! Проклятые цепи рухнули, а печать на Сундуке Закена в каюте пала!" },
                { "pir_msg_cabin_locked", "Сундук скован кровавой печатью, пока жив Бессмертный Закен!" },
                { "pir_msg_chained", "Гарпуны сковали судно с кораблём Закена! Поднимайтесь по штормтрапу и сразите Бессмертного Закена, чтобы освободиться!" },
                { "pir_msg_chains_broken", "Проклятые цепи рассыпались! Руль вашего корабля снова свободен!" },
                { "pir_rudder_locked_hover", "Руль заблокирован\nСудно сковано гарпунами корабля Закена, пока жив Бессмертный Закен!" },
                { "pir_msg_rudder_locked", "Корабль намертво прикован к кораблю Закена — победите Бессмертного Закена, чтобы освободить руль!" },
                { "pir_barrel_name", "Бочка со свечами" },
                { "pir_barrel_prompt_light", "[<color=yellow><b>$KEY_Use</b></color>] Зажечь" },
                { "pir_msg_shroud_block", "Проклятая Пелена отражает дальние удары! Подойдите вплотную и идите на абордаж!" },
                { "pir_msg_sinking_countdown", "Корабль Закена уйдёт на дно через {0} сек.! Возвращайтесь на своё судно!" },
                { "pir_msg_sinking_now", "Корабль Закена погружается в пучину!" },

                { "pir_bark_engage", "На колени перед Закеном! Ваша кровь принадлежит бездне!" },
                { "pir_bark_chains", "Бросайте цепи! Никто не уйдёт живым с моего галеона!" },
                { "pir_bark_wraith_phase", "Пробудитесь, клинки ночи — разорвите их в клочья!" },
                { "pir_bark_shield_summon", "Палачи мои, восстаньте из трюма! Защитите своего господина!" },
                { "pir_bark_enrage", "Багровый вихрь пожрёт ваши души!" },
                { "pir_bark_death", "Даже бессмертие... истекает кровью..." }
            });

            s_registered = true;
        }

        public static string Loc(string token)
        {
            if (string.IsNullOrEmpty(token)) return "";
            if (Localization.instance != null)
            {
                string key = token.StartsWith("$") ? token : "$" + token;
                return Localization.instance.Localize(key);
            }
            return token;
        }

        public static string LocFmt(string token, params object[] args)
        {
            string fmt = Loc(token);
            try
            {
                return string.Format(fmt, args);
            }
            catch
            {
                return fmt;
            }
        }
    }
}
