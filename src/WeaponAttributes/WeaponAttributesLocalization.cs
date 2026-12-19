using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;

namespace WeaponAttributesMod
{
    public static class WeaponAttributesLocalization
    {
        private static bool s_registered;

        public static string Loc(string token)
        {
            if (Localization.instance != null)
            {
                return Localization.instance.Localize(token);
            }
            return token;
        }

        public static void RegisterAll()
        {
            if (s_registered) return;

            CustomLocalization loc = LocalizationManager.Instance.GetLocalization();

            string eng = "English";
            loc.AddTranslation(ref eng, new Dictionary<string, string>
            {
                { "wa_piece_table", "Enchanting Table" },
                { "wa_piece_table_desc", "An ancient boss soul forge with a runic anvil and crystal brazier for enchanting weapons." },

                { "wa_ext_elder", "Elder's Root Totem" },
                { "wa_ext_elder_desc", "An ancient magical root bound in bronze runic rings, infused with the energy of the Black Forest. Increases Enchanting Table level (+1)." },

                { "wa_ext_bonemass", "Bonemass Poison Urn" },
                { "wa_ext_bonemass_desc", "A dark forged iron cauldron adorned with skulls and boiling toxic swamp ooze. Increases Enchanting Table level (+1)." },

                { "wa_ext_moder", "Moder's Crystal Altar" },
                { "wa_ext_moder_desc", "A silver pedestal with dragon wings and a cluster of glowing frost crystals. Increases Enchanting Table level (+1)." },

                { "wa_ext_yagluth", "Yagluth's Eternal Flame" },
                { "wa_ext_yagluth_desc", "A ritual platform of black metal and gold burning with the undying arcane flame of the Goblin King. Increases Enchanting Table level (+1)." },

                { "wa_tooltip_header", "◆ Enchantment (Lv.{0}/5):" },
                { "wa_summon_suffix", " (summons)" },
                { "wa_roots_suffix", " (hit & roots)" },
                { "wa_boss_short_eikthyr", "Eikthyr" },
                { "wa_boss_short_elder", "Elder" },
                { "wa_boss_short_bonemass", "Bonemass" },
                { "wa_boss_short_moder", "Moder" },
                { "wa_boss_short_yagluth", "Yagluth" },
                { "wa_boss_short_queen", "Queen" },
                { "wa_boss_short_fader", "Fader" },
                { "wa_recipe_enchant", "Enchant: {0} ({1})" },
                { "wa_recipe_upgrade", "Upgrade Enchant: {0} (+{1})" },
                { "wa_craft_type_base", "Enchantment" },
                { "wa_craft_type_lvl", "Enchantment Lv.{0}" },
                { "wa_preview_header", "Enchant stats (Level {0}/5):" },

                { "wa_msg_already_enchanted", "Weapon is already enchanted!" },
                { "wa_msg_not_ready_level", "Weapon is not ready for this upgrade level!" },
                { "wa_msg_missing_enchant_trophies", "Missing required trophies to enchant weapon!" },
                { "wa_msg_missing_upgrade_trophies", "Missing required trophies to upgrade enchant!" },
                { "wa_msg_enchanted_ok", "Weapon {0} enchanted!" },
                { "wa_msg_upgraded_ok", "Weapon {0} enchant upgraded to Lv.{1}!" },

                { "wa_item_soul_crystal_empty", "Empty Soul Crystal" },
                { "wa_item_soul_crystal_empty_desc", "A smoky runic quartz cage sold exclusively by Hildir.\n<color=#FFD700>Right-click in inventory</color> to extract the Boss Soul enchantment from an enchanted weapon into this crystal (breaks the weapon to 0 repairable durability and inflicts a 3s elemental soul backlash)." },
                { "wa_item_soul_crystal_filled", "Sealed Soul Crystal" },
                { "wa_item_soul_crystal_filled_desc", "A runic crystal blazing with a captured Forsaken Boss Soul. Shatter it inside a <color=#DDA0DD>Soul Extraction Cauldron</color> to recover trophies." },

                { "wa_soul_title_eikthyr", "Soul of Eikthyr {0}" },
                { "wa_soul_title_elder", "Soul of The Elder {0}" },
                { "wa_soul_title_bonemass", "Soul of Bonemass {0}" },
                { "wa_soul_title_moder", "Soul of Moder {0}" },
                { "wa_soul_title_yagluth", "Soul of Yagluth {0}" },
                { "wa_soul_title_queen", "Soul of The Queen {0}" },
                { "wa_soul_title_fader", "Soul of Fader {0}" },

                { "wa_crystal_tooltip_sealed", "Sealed soul: {0}" },
                { "wa_crystal_tooltip_mob_return", "Guaranteed return ({2}%): <color=#00FFFF>{0}x {1}</color>" },
                { "wa_crystal_tooltip_boss_chance", "Boss soul return chance ({1}%): <color=#FFD700>1x {0}</color>" },

                { "wa_piece_soul_cauldron", "Soul Extraction Cauldron" },
                { "wa_piece_soul_cauldron_desc", "An enchanted runic cauldron with a self-stirring ladle. Dissolves Sealed Soul Crystals to recover 50% of invested mob trophies and a 25% chance at the Boss Trophy." },

                { "wa_extract_ui_title", "SOUL EXTRACTION" },
                { "wa_extract_ui_subtitle", "Choose an enchanted weapon in your inventory to transfer its soul into the crystal:" },
                { "wa_extract_ui_warning", "⚠ The weapon will break to 0 durability (you can repair it normally at a Forge or Workbench)." },
                { "wa_extract_ui_confirm", "Extract Soul" },
                { "wa_extract_ui_cancel", "Cancel" },

                { "wa_cauldron_recipe_title", "Shatter: {0}" },
                { "wa_cauldron_craft_type", "Soul Extraction" },
                { "wa_cauldron_desc_intro", "Dissolve this crystal in the boiling soul brew to reclaim bound trophies:" },
                { "wa_cauldron_yield_header", "Extraction Yield:" },
                { "wa_cauldron_btn_extract", "Extract" },

                { "wa_msg_no_enchanted_weapons", "You have no enchanted weapons in your inventory!" },
                { "wa_msg_missing_empty_crystal", "Empty Soul Crystal not found in inventory!" },
                { "wa_msg_soul_extracted_ok", "Extracted {0}!\n«{1}» broke (repair at Forge/Workbench)." },
                { "wa_msg_cauldron_won_boss", "Boss Soul recovered! Received: 1x {0} and {1}x {2}!" },
                { "wa_msg_cauldron_mob_only", "Crystal dissolved! Received: {0}x {1} (Boss Soul dissipated)." },

                // Blessed Idols (16) & Idols of Destruction (16)
                { "wa_idol_blessed_t0_weapon", "Blessed Wooden Battle Idol" },
                { "wa_idol_blessed_t1_weapon", "Blessed Bronze Battle Idol" },
                { "wa_idol_blessed_t2_weapon", "Blessed Iron Battle Idol" },
                { "wa_idol_blessed_t3_weapon", "Blessed Silver Battle Idol" },
                { "wa_idol_blessed_t4_weapon", "Blessed Black Metal Battle Idol" },
                { "wa_idol_blessed_t5_weapon", "Blessed Black Marble Battle Idol" },
                { "wa_idol_blessed_t6_weapon", "Blessed Flametal Battle Idol" },
                { "wa_idol_blessed_t7_weapon", "Blessed Bloodgold Battle Idol" },

                { "wa_idol_blessed_t0_armor", "Blessed Wooden Protection Idol" },
                { "wa_idol_blessed_t1_armor", "Blessed Bronze Protection Idol" },
                { "wa_idol_blessed_t2_armor", "Blessed Iron Protection Idol" },
                { "wa_idol_blessed_t3_armor", "Blessed Silver Protection Idol" },
                { "wa_idol_blessed_t4_armor", "Blessed Black Metal Protection Idol" },
                { "wa_idol_blessed_t5_armor", "Blessed Black Marble Protection Idol" },
                { "wa_idol_blessed_t6_armor", "Blessed Flametal Protection Idol" },
                { "wa_idol_blessed_t7_armor", "Blessed Bloodgold Protection Idol" },

                { "wa_idol_destr_t0_weapon", "Wooden Battle Idol of Destruction" },
                { "wa_idol_destr_t1_weapon", "Bronze Battle Idol of Destruction" },
                { "wa_idol_destr_t2_weapon", "Iron Battle Idol of Destruction" },
                { "wa_idol_destr_t3_weapon", "Silver Battle Idol of Destruction" },
                { "wa_idol_destr_t4_weapon", "Black Metal Battle Idol of Destruction" },
                { "wa_idol_destr_t5_weapon", "Black Marble Battle Idol of Destruction" },
                { "wa_idol_destr_t6_weapon", "Flametal Battle Idol of Destruction" },
                { "wa_idol_destr_t7_weapon", "Bloodgold Battle Idol of Destruction" },

                { "wa_idol_destr_t0_armor", "Wooden Protection Idol of Destruction" },
                { "wa_idol_destr_t1_armor", "Bronze Protection Idol of Destruction" },
                { "wa_idol_destr_t2_armor", "Iron Protection Idol of Destruction" },
                { "wa_idol_destr_t3_armor", "Silver Protection Idol of Destruction" },
                { "wa_idol_destr_t4_armor", "Black Metal Protection Idol of Destruction" },
                { "wa_idol_destr_t5_armor", "Black Marble Protection Idol of Destruction" },
                { "wa_idol_destr_t6_armor", "Flametal Protection Idol of Destruction" },
                { "wa_idol_destr_t7_armor", "Bloodgold Protection Idol of Destruction" },

                { "wa_idol_blessed_desc", "A sacred idol haloed in golden light (drops from regional Hunt Champions and guaranteed upon cleansing a Sealed Cursed Dungeon).\nAt the <color=#FFD700>Forge of Potential</color>, a failed upgrade <color=#FFE066>never destroys your item</color> — instead resetting its upgrade level to 1." },
                { "wa_idol_destr_desc", "A volatile crimson idol dropped by Forsaken Bosses.\nAt the <color=#FFD700>Forge of Potential</color> (<color=#FF6666>30%</color> success chance), a failed upgrade <color=#FF6666>breaks nothing and loses no levels</color> — the idol absorbs the entire failure." },
                { "wa_upgrader_tag_blessed", "Blessed" },
                { "wa_upgrader_tag_destr", "Destruction" },
                { "wa_upgrader_note_blessed", "• Blessed Idol: on failure, item is NOT destroyed (quality resets to Lv. 1). Works up to Lv. 15." },
                { "wa_upgrader_note_destr", "• Idol of Destruction (30% chance): safe attempt — on failure, item and current level are preserved. Works up to Lv. 15." },
                { "wa_upgrader_note_blessed_fmt", "• Blessed Idol: on failure, item is NOT destroyed (quality resets to Lv. 1). Works up to Lv. {0}." },
                { "wa_upgrader_note_destr_fmt", "• Idol of Destruction (30% chance): safe attempt — on failure, item and current level are preserved (up to Lv. {0})." },
                { "wa_msg_sacred_max_15", "Blessed & Destruction Idols only upgrade up to Lv. 15! Use a regular Idol for Lv. 16." },
                { "wa_msg_sacred_max_fmt", "Blessed & Destruction Idols only upgrade up to Lv. {0}! Use a regular Idol for Lv. {1}." },
                { "wa_note_final_16_regular", "• Final Upgrade 15 → 16: Regular Idol only (max level 16)." },
                { "wa_note_final_regular_fmt", "• Final Upgrade {0} → {1}: Regular Idol only (max level {1})." },
                { "wa_mastery_armor12", "◆ Forge Mastery (+12): <color=#68FFA4>+2.5%</color> Movement Speed" },
                { "wa_mastery_shield12", "◆ Forge Mastery (+12): <color=#68FFA4>+10 HP</color> Health Regen / tick" },
                { "wa_mastery_weapon16", "◆ Forge Mastery (+16): <color=#68FFA4>+10%</color> Attack Speed" },
                { "wa_thief_poison_tag", "Thief Skill" },
                { "wa_msg_blessed_idol_reset", "Upgrade failed! Blessed Idol saved «{0}» from breaking (reset to Lv. 1)." },
                { "wa_msg_destr_idol_saved", "Attempt failed! Idol of Destruction absorbed the backlash — «{0}» (Lv. {1}) is unharmed." },
                { "wa_msg_forge_broke_salvage_materials", "Salvaged from shattered gear: {0}" },
                { "wa_msg_forge_broke_salvage_enchant_boss", "Soul Enchantment salvaged: {0} + {1}x {2}!" },
                { "wa_msg_forge_broke_salvage_enchant_mob", "Soul Enchantment salvaged: {0}x {1} (boss soul dissipated)." }
            });

            string rus = "Russian";
            loc.AddTranslation(ref rus, new Dictionary<string, string>
            {
                { "wa_piece_table", "Стол зачарования" },
                { "wa_piece_table_desc", "Древняя кузня душ боссов с рунической наковальней и кристальной жаровней для зачарования оружия." },

                { "wa_ext_elder", "Корневой тотем Древнего" },
                { "wa_ext_elder_desc", "Древний магический корень в бронзовых рунических кольцах, напитанный силой Чёрного леса. Повышает уровень Стола зачарования (+1)." },

                { "wa_ext_bonemass", "Ядовитая урна Массы Костей" },
                { "wa_ext_bonemass_desc", "Тёмный кованый котёл с черепами и бурлящей ядовитой болотной жижей. Повышает уровень Стола зачарования (+1)." },

                { "wa_ext_moder", "Кристальный алтарь Моудер" },
                { "wa_ext_moder_desc", "Серебряный пьедестал с крыльями дракона и гроздью сияющих морозных кристаллов. Повышает уровень Стола зачарования (+1)." },

                { "wa_ext_yagluth", "Вечное пламя Яглута" },
                { "wa_ext_yagluth_desc", "Ритуальная жаровня из чёрного металла и золота, пылающая негасимым пламенем короля гоблинов. Повышает уровень Стола зачарования (+1)." },

                { "wa_tooltip_header", "◆ Зачарование (Ур.{0}/5):" },
                { "wa_summon_suffix", " (призыв)" },
                { "wa_roots_suffix", " (удар и корни)" },
                { "wa_boss_short_eikthyr", "Эйктюр" },
                { "wa_boss_short_elder", "Древний" },
                { "wa_boss_short_bonemass", "Масса Костей" },
                { "wa_boss_short_moder", "Матерь" },
                { "wa_boss_short_yagluth", "Яглут" },
                { "wa_boss_short_queen", "Королева" },
                { "wa_boss_short_fader", "Прородитель" },
                { "wa_recipe_enchant", "Зачаровать: {0} ({1})" },
                { "wa_recipe_upgrade", "Усилить чары: {0} (+{1})" },
                { "wa_craft_type_base", "Зачарование" },
                { "wa_craft_type_lvl", "Зачарование Ур.{0}" },
                { "wa_preview_header", "Свойства чар (Уровень {0}/5):" },

                { "wa_msg_already_enchanted", "Оружие уже зачаровано!" },
                { "wa_msg_not_ready_level", "Оружие ещё не готово к этому уровню чар!" },
                { "wa_msg_missing_enchant_trophies", "Не хватает трофеев для зачарования оружия!" },
                { "wa_msg_missing_upgrade_trophies", "Не хватает трофеев для усиления чар!" },
                { "wa_msg_enchanted_ok", "Оружие «{0}» зачаровано!" },
                { "wa_msg_upgraded_ok", "Чары оружия «{0}» усилены до Ур.{1}!" },

                { "wa_item_soul_crystal_empty", "Пустой кристалл душ" },
                { "wa_item_soul_crystal_empty_desc", "Дымчатый рунический кристалл в бронзовой оправе (продаётся у Хильдир).\n<color=#FFD700>Нажмите ПКМ в инвентаре</color>, чтобы перенести чары с выбранного оружия в кристалл (оружие сломается до 0 прочности с возможностью починки на кузнице, а душа обожжёт вас своей стихией на 3 сек.)." },
                { "wa_item_soul_crystal_filled", "Кристалл с душой" },
                { "wa_item_soul_crystal_filled_desc", "Рунический кристалл, в котором заточена душа Павшего босса. Разбейте его в <color=#DDA0DD>Котле для извлечения Душ</color>, чтобы вернуть часть вложенных трофеев." },

                { "wa_soul_title_eikthyr", "Душа Эйктюра {0}" },
                { "wa_soul_title_elder", "Душа Древнего {0}" },
                { "wa_soul_title_bonemass", "Душа Массы Костей {0}" },
                { "wa_soul_title_moder", "Душа Матери {0}" },
                { "wa_soul_title_yagluth", "Душа Яглута {0}" },
                { "wa_soul_title_queen", "Душа Королевы {0}" },
                { "wa_soul_title_fader", "Душа Прородителя {0}" },

                { "wa_crystal_tooltip_sealed", "Запечатана: {0}" },
                { "wa_crystal_tooltip_mob_return", "Гарантированный возврат ({2}%): <color=#00FFFF>{0} шт. — {1}</color>" },
                { "wa_crystal_tooltip_boss_chance", "Шанс возврата души босса ({1}%): <color=#FFD700>1 шт. — {0}</color>" },

                { "wa_piece_soul_cauldron", "Котёл для извлечения Душ" },
                { "wa_piece_soul_cauldron_desc", "Зачарованный рунический котёл с самокрутящейся поварёшкой. Расщепляет кристаллы с душами, возвращая 50% вложенных трофеев мобов и с шансом 25% — голову самого босса." },

                { "wa_extract_ui_title", "ИЗВЛЕЧЕНИЕ ДУШИ" },
                { "wa_extract_ui_subtitle", "Выберите зачарованное оружие в инвентаре, чтобы перенести его душу в кристалл:" },
                { "wa_extract_ui_warning", "⚠ Оружие сломается до 0 прочности, но его можно бесплатно починить на кузнице или верстаке." },
                { "wa_extract_ui_confirm", "Извлечь душу" },
                { "wa_extract_ui_cancel", "Отмена" },

                { "wa_cauldron_recipe_title", "Разбить: {0}" },
                { "wa_cauldron_craft_type", "Извлечение душ" },
                { "wa_cauldron_desc_intro", "Расщепите запечатанный кристалл в кипящем вареве душ, чтобы высвободить трофеи:" },
                { "wa_cauldron_yield_header", "Результат извлечения:" },
                { "wa_cauldron_btn_extract", "Извлечь" },

                { "wa_msg_no_enchanted_weapons", "В инвентаре нет зачарованного оружия!" },
                { "wa_msg_missing_empty_crystal", "Пустой кристалл душ не найден в инвентаре!" },
                { "wa_msg_soul_extracted_ok", "Получена {0}!\nОружие «{1}» сломано (почините на кузнице)." },
                { "wa_msg_cauldron_won_boss", "Душа босса вернулась! Получено: {0} и {1}x {2}!" },
                { "wa_msg_cauldron_mob_only", "Кристалл разбит! Получено: {0}x {1} (душа босса рассеялась)." },

                // Благословенные идолы (16) и Идолы Разрушения (16)
                { "wa_idol_blessed_t0_weapon", "Благословенный деревянный боевой идол" },
                { "wa_idol_blessed_t1_weapon", "Благословенный бронзовый боевой идол" },
                { "wa_idol_blessed_t2_weapon", "Благословенный железный боевой идол" },
                { "wa_idol_blessed_t3_weapon", "Благословенный серебряный боевой идол" },
                { "wa_idol_blessed_t4_weapon", "Благословенный чернометаллический боевой идол" },
                { "wa_idol_blessed_t5_weapon", "Благословенный черномраморный боевой идол" },
                { "wa_idol_blessed_t6_weapon", "Благословенный огнеметаллический боевой идол" },
                { "wa_idol_blessed_t7_weapon", "Благословенный кроваво-золотой боевой идол" },

                { "wa_idol_blessed_t0_armor", "Благословенный деревянный защитный идол" },
                { "wa_idol_blessed_t1_armor", "Благословенный бронзовый защитный идол" },
                { "wa_idol_blessed_t2_armor", "Благословенный железный защитный идол" },
                { "wa_idol_blessed_t3_armor", "Благословенный серебряный защитный идол" },
                { "wa_idol_blessed_t4_armor", "Благословенный чернометаллический защитный идол" },
                { "wa_idol_blessed_t5_armor", "Благословенный черномраморный защитный идол" },
                { "wa_idol_blessed_t6_armor", "Благословенный огнеметаллический защитный идол" },
                { "wa_idol_blessed_t7_armor", "Благословенный кроваво-золотой защитный идол" },

                { "wa_idol_destr_t0_weapon", "Деревянный боевой идол Разрушения" },
                { "wa_idol_destr_t1_weapon", "Бронзовый боевой идол Разрушения" },
                { "wa_idol_destr_t2_weapon", "Железный боевой идол Разрушения" },
                { "wa_idol_destr_t3_weapon", "Серебряный боевой идол Разрушения" },
                { "wa_idol_destr_t4_weapon", "Чернометаллический боевой идол Разрушения" },
                { "wa_idol_destr_t5_weapon", "Черномраморный боевой идол Разрушения" },
                { "wa_idol_destr_t6_weapon", "Огнеметаллический боевой идол Разрушения" },
                { "wa_idol_destr_t7_weapon", "Кроваво-золотой боевой идол Разрушения" },

                { "wa_idol_destr_t0_armor", "Деревянный защитный идол Разрушения" },
                { "wa_idol_destr_t1_armor", "Бронзовый защитный идол Разрушения" },
                { "wa_idol_destr_t2_armor", "Железный защитный идол Разрушения" },
                { "wa_idol_destr_t3_armor", "Серебряный защитный идол Разрушения" },
                { "wa_idol_destr_t4_armor", "Чернометаллический защитный идол Разрушения" },
                { "wa_idol_destr_t5_armor", "Черномраморный защитный идол Разрушения" },
                { "wa_idol_destr_t6_armor", "Огнеметаллический защитный идол Разрушения" },
                { "wa_idol_destr_t7_armor", "Кроваво-золотой защитный идол Разрушения" },

                { "wa_idol_blessed_desc", "Священный идол в золотистом сиянии (с шансом 10% выпадает с Чемпионов региона и гарантированно при очищении Проклятого подземелья).\nВ <color=#FFD700>Кузнице возможностей</color> при неудаче <color=#FFE066>НЕ уничтожает предмет</color>, а лишь сбрасывает уровень его улучшения до 1." },
                { "wa_idol_destr_desc", "Обугленный багровой мощью идол (выпадает с боссов биомов).\nВ <color=#FFD700>Кузнице возможностей</color> (шанс успеха <color=#FF6666>30%</color>) при неудаче <color=#FF6666>не ломает предмет и не снижает его уровень</color> — попытка просто сгорает без потерь." },
                { "wa_upgrader_tag_blessed", "Благословенный" },
                { "wa_upgrader_tag_destr", "Разрушение" },
                { "wa_upgrader_note_blessed", "• Благословенный идол: при неудаче предмет НЕ ломается, а сбрасывается до Ур. 1 (до 15 ур.)." },
                { "wa_upgrader_note_destr", "• Идол Разрушения (шанс 30%): безопасная попытка — при неудаче предмет и его уровень сохраняются (до 15 ур.)." },
                { "wa_upgrader_note_blessed_fmt", "• Благословенный идол: при неудаче предмет НЕ ломается, а сбрасывается до Ур. 1 (до {0} ур.)." },
                { "wa_upgrader_note_destr_fmt", "• Идол Разрушения (шанс 30%): безопасная попытка — при неудаче предмет и его уровень сохраняются (до {0} ур.)." },
                { "wa_msg_sacred_max_15", "Благословенные и Идолы Разрушения улучшают только до 15 ур.! На 16 ур. — только обычным идолом." },
                { "wa_msg_sacred_max_fmt", "Благословенные и Идолы Разрушения улучшают только до {0} ур.! На {1} ур. — только обычным идолом." },
                { "wa_note_final_16_regular", "• Финальная точка 15 → 16: только обычным идолом (максимальный уровень — 16)." },
                { "wa_note_final_regular_fmt", "• Финальная точка {0} → {1}: только обычным идолом (максимальный уровень — {1})." },
                { "wa_mastery_armor12", "◆ Мастерство закалки (+12): скорость передвижения <color=#68FFA4>+2.5%</color>" },
                { "wa_mastery_shield12", "◆ Мастерство закалки (+12): регенерация здоровья <color=#68FFA4>+10 ХП / тик</color>" },
                { "wa_mastery_weapon16", "◆ Мастерство закалки (+16): скорость атаки <color=#68FFA4>+10%</color>" },
                { "wa_thief_poison_tag", "Умение вора" },
                { "wa_msg_blessed_idol_reset", "Неудача! Благословенный идол спас «{0}» от поломки (уровень сброшен до 1)." },
                { "wa_msg_destr_idol_saved", "Попытка не удалась! Идол Разрушения поглотил отдачу — «{0}» (Ур. {1}) не пострадал." },
                { "wa_msg_forge_broke_salvage_materials", "Возврат ресурсов при поломке: {0}" },
                { "wa_msg_forge_broke_salvage_enchant_boss", "Возврат чар Души Босса: {0} и {1}x {2}!" },
                { "wa_msg_forge_broke_salvage_enchant_mob", "Возврат чар Души Босса: {0}x {1} (душа босса рассеялась)." }
            });

            s_registered = true;
        }
    }
}
