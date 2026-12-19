using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;

namespace FinalMod.InventorySystem
{
    public static class InventoryLocalization
    {
        private static bool s_registered;

        public static void Register()
        {
            if (s_registered) return;
            CustomLocalization loc = LocalizationManager.Instance != null
                ? LocalizationManager.Instance.GetLocalization()
                : null;
            if (loc == null) return;

            Dictionary<string, string> en = new Dictionary<string, string>
            {
                // Tabs & Column Headers
                { "potf_inv_tab_armor", "Armor" },
                { "potf_inv_tab_vanity", "Appearance" },
                { "potf_inv_col_jewelry", "Jewelry" },

                // 12 Dedicated Slots (2x6): Left [Helmet, Armor, Legs, Cape, Belt, Wisplight], Right [Wishbone + 5 L2 Jewelry]
                { "potf_inv_slot_head", "Helmet" },
                { "potf_inv_slot_chest", "Armor" },
                { "potf_inv_slot_legs", "Legs" },
                { "potf_inv_slot_cape", "Cape" },
                { "potf_inv_slot_belt", "Belt" },
                { "potf_inv_slot_amulet", "Trinket" },
                { "potf_inv_slot_wisp", "Wisplight" },
                { "potf_inv_slot_wishbone", "Wishbone" },
                { "potf_inv_slot_neck", "Necklace" },
                { "potf_inv_slot_ear1", "Earring I" },
                { "potf_inv_slot_ear2", "Earring II" },
                { "potf_inv_slot_ring1", "Ring I" },
                { "potf_inv_slot_ring2", "Ring II" },

                // Sort Icon Tooltip & Messages
                { "potf_inv_sort_tooltip", "Sort backpack (Alt+LMB locks a slot)" },
                { "potf_inv_msg_sorted", "Backpack sorted" },
                { "potf_inv_msg_stacked", "Stored into nearby chests: {0}" },
                { "potf_inv_msg_stacked_none", "No matching chests nearby" },
                { "potf_inv_msg_jewelry_only", "Slot reserved for Jewelry" },
                { "potf_inv_msg_amulet_only", "Slot reserved for a Trinket / Ward" },

                // Wardrobe Collection Catalog ("Облик")
                { "potf_wardrobe_cat_head", "Appearance: Helmets ({0}/{1})" },
                { "potf_wardrobe_cat_chest", "Appearance: Chest Armor ({0}/{1})" },
                { "potf_wardrobe_cat_legs", "Appearance: Leg Armor ({0}/{1})" },
                { "potf_wardrobe_cat_cape", "Appearance: Capes ({0}/{1})" },
                { "potf_wardrobe_default", "Normal" },
                { "potf_wardrobe_hidden", "Hidden" },
                { "potf_wardrobe_btn_normal", "Equipped Look" },
                { "potf_wardrobe_btn_hide", "Hide Slot" },
                { "potf_wardrobe_locked_title", "???" },
                { "potf_wardrobe_locked_msg", "Appearance locked — hold this armor in your inventory once to unlock" },
                { "potf_wardrobe_unlocked_new", "Unlocked appearance: {0}" },
                { "potf_wardrobe_hint", "Click an unlocked armor to apply its look. Hold new armor in your bag once to unlock." },

                // Character Statistics Table
                { "potf_stats_title", "Character Statistics" },
                { "potf_stats_class", "Class" },
                { "potf_stats_noclass", "Wanderer" },
                { "potf_stats_hp", "Health" },
                { "potf_stats_stamina", "Stamina" },
                { "potf_stats_eitr", "Eitr" },
                { "potf_stats_armor", "Armor" },
                { "potf_stats_speed", "Move Speed" },
                { "potf_stats_weight", "Weight" },
                { "potf_stats_weapon_enchant", "Weapon Enchant" },
                { "potf_stats_no_enchant", "None" },
                { "potf_stats_injuries", "Condition" },
                { "potf_stats_no_injuries", "Healthy" },
                { "potf_stats_casino", "Chips (Bag / Bank)" },
                { "potf_stats_chests_near", "Chests in Range" },
                { "potf_stats_btn_more", "Details" },
                { "potf_stats_btn_close", "Close" },

                // Detailed Character Statistics Overlay
                { "potf_det_title", "Detailed Character Statistics" },
                { "potf_det_sec_class", "Class & Progression" },
                { "potf_det_sec_vitals", "Vitals, Regen & Nutrition" },
                { "potf_det_sec_offense", "Offense & Weapon Enchant" },
                { "potf_det_sec_defense", "Defense, Resistances & Mobility" },
                { "potf_det_sec_world", "World, Homestead & Economy" },
                { "potf_det_sec_chronicle", "Lifetime Chronicle" },
                { "potf_det_evo_lv", "Evolution Level" },
                { "potf_det_class_xp", "Class XP" },
                { "potf_det_xp_max", "MAX" },
                { "potf_det_breakthrough", "Breakthrough ready" },
                { "potf_det_talents", "Talents (Used / Free)" },
                { "potf_det_mastery", "Weapon Mastery XP" },
                { "potf_det_forsaken", "Forsaken Power [F]" },
                { "potf_det_ready", "Ready" },
                { "potf_det_none", "None" },
                { "potf_det_regen_hp", "HP Regen" },
                { "potf_det_regen_stam", "Stamina Regen" },
                { "potf_det_regen_eitr", "Eitr Regen" },
                { "potf_det_adrenaline", "Adrenaline" },
                { "potf_det_comfort", "Comfort" },
                { "potf_det_foods", "Active Foods" },
                { "potf_det_weapon", "Weapon" },
                { "potf_det_unarmed", "Unarmed" },
                { "potf_det_durability", "Durability" },
                { "potf_det_damage", "Damage" },
                { "potf_det_enchant", "Soul Enchant" },
                { "potf_det_block", "Block / Parry" },
                { "potf_det_knockback", "Knockback / Backstab" },
                { "potf_det_atk_blk_stam", "Attack / Block Stam." },
                { "potf_det_armor_slots", "Armor (H/C/L/Cp)" },
                { "potf_det_resist", "Resistances" },
                { "potf_det_resist_base", "Standard (100%)" },
                { "potf_det_stam_move", "Run / Jump / Dodge" },
                { "potf_det_stam_misc", "Swim / Sneak / Heat" },
                { "potf_det_effects", "Active Effects" },
                { "potf_det_day", "World Day" },
                { "potf_det_coins", "Gold Coins" },
                { "potf_det_wardrobe", "Unlocked Looks" },
                { "potf_det_kills", "Enemies / Bosses Slain" },
                { "potf_det_deaths_streak", "Deaths / Streak (Max)" },
                { "potf_det_distance", "Distance (Total / Sail)" },
                { "potf_det_craft_build", "Crafted / Built" },
                { "potf_det_gather", "Trees / Ore Mined" },
                { "potf_det_min_short", "m" },
                { "potf_det_km", "km" },
                { "potf_det_days_short", "d" },
                { "potf_det_dmg_blunt", "Blunt" },
                { "potf_det_dmg_slash", "Slash" },
                { "potf_det_dmg_pierce", "Pierce" },
                { "potf_det_dmg_fire", "Fire" },
                { "potf_det_dmg_frost", "Frost" },
                { "potf_det_dmg_lightning", "Lightning" },
                { "potf_det_dmg_poison", "Poison" },
                { "potf_det_dmg_spirit", "Spirit" },
                { "potf_det_atk_speed", "Attack Speed" },
                { "potf_det_mod_res", "Res." },
                { "potf_det_mod_vres", "V.Res." },
                { "potf_det_mod_sres", "S.Res." },
                { "potf_det_mod_weak", "Weak" },
                { "potf_det_mod_vweak", "V.Weak" },
                { "potf_det_mod_sweak", "S.Weak" },
                { "potf_det_mod_imm", "Immune" },
                { "potf_det_mod_ign", "Ignore" },
                { "potf_det_lv_fmt", "Lv. {0}" },
                { "potf_det_boss_eikthyr", "Eikthyr" },
                { "potf_det_boss_elder", "Elder" },
                { "potf_det_boss_bonemass", "Bonemass" },
                { "potf_det_boss_moder", "Moder" },
                { "potf_det_boss_yagluth", "Yagluth" },
                { "potf_det_boss_queen", "Queen" },
                { "potf_det_boss_fader", "Fader" },
                { "potf_det_mast_warrior", "Melee Weapons" },
                { "potf_det_mast_knight", "Block / Mace / Sword / Axe" },
                { "potf_det_mast_thief", "Knives / Fists / Sneak" },
                { "potf_det_mast_hunter_a", "Bows / Crossbows" },
                { "potf_det_mast_hunter_b", "Spears / Polearms" },
                { "potf_det_mast_hunter_ab", "Bows / Xbows / Spears" },
                { "potf_det_mast_sorcerer", "Elemental / Blood Magic" },
                { "potf_det_mast_beggar_bad", "Ineptitude" },
                { "potf_det_mast_beggar_ok", "Awakened (All)" },
                { "potf_det_mast_locked", "Requires branch A1/B1" },

                // Workshop Chest Crafting & Station Shift+E
                { "potf_ws_shift_fill", "[<color=yellow><b>Shift + E</b></color>] Fill to max ({0} available)" },
                { "potf_ws_chest_pull", "[<color=#88F0B8>Chests: {0}</color>]" },
                { "potf_ws_loaded_batch", "Loaded x{0}" }
            };

            Dictionary<string, string> ru = new Dictionary<string, string>
            {
                // Tabs & Column Headers
                { "potf_inv_tab_armor", "Броня" },
                { "potf_inv_tab_vanity", "Облик" },
                { "potf_inv_col_jewelry", "Бижутерия" },

                // 12 Dedicated Slots (2x6): Left [Шлем, Броня, Поножи, Плащ, Пояс, Светлячок], Right [Дужка + 5 Бижутерии L2]
                { "potf_inv_slot_head", "Шлем" },
                { "potf_inv_slot_chest", "Броня" },
                { "potf_inv_slot_legs", "Поножи" },
                { "potf_inv_slot_cape", "Плащ" },
                { "potf_inv_slot_belt", "Пояс" },
                { "potf_inv_slot_amulet", "Оберег" },
                { "potf_inv_slot_wisp", "Светлячок" },
                { "potf_inv_slot_wishbone", "Дужка" },
                { "potf_inv_slot_neck", "Ожерелье" },
                { "potf_inv_slot_ear1", "Серьга I" },
                { "potf_inv_slot_ear2", "Серьга II" },
                { "potf_inv_slot_ring1", "Кольцо I" },
                { "potf_inv_slot_ring2", "Кольцо II" },

                // Sort Icon Tooltip & Messages
                { "potf_inv_sort_tooltip", "Сортировать рюкзак (Alt+ЛКМ — замок слота)" },
                { "potf_inv_msg_sorted", "Рюкзак отсортирован" },
                { "potf_inv_msg_stacked", "Сложено в сундуки рядом: {0} шт." },
                { "potf_inv_msg_stacked_none", "Рядом нет сундуков с такими предметами" },
                { "potf_inv_msg_jewelry_only", "Ячейка предназначена для бижутерии" },
                { "potf_inv_msg_amulet_only", "Ячейка предназначена для оберега" },

                // Wardrobe Collection Catalog ("Облик")
                { "potf_wardrobe_cat_head", "Облик: Шлемы ({0}/{1})" },
                { "potf_wardrobe_cat_chest", "Облик: Нагрудники ({0}/{1})" },
                { "potf_wardrobe_cat_legs", "Облик: Поножи ({0}/{1})" },
                { "potf_wardrobe_cat_cape", "Облик: Плащи ({0}/{1})" },
                { "potf_wardrobe_default", "Обычный" },
                { "potf_wardrobe_hidden", "Скрыто" },
                { "potf_wardrobe_btn_normal", "Боевой вид" },
                { "potf_wardrobe_btn_hide", "Скрыть" },
                { "potf_wardrobe_locked_title", "???" },
                { "potf_wardrobe_locked_msg", "Облик закрыт — подержите эту броню в инвентаре, чтобы открыть" },
                { "potf_wardrobe_unlocked_new", "Открыт новый облик: {0}" },
                { "potf_wardrobe_hint", "Нажмите на открытый предмет, чтобы примерить облик. Подержите броню в рюкзаке, чтобы открыть." },

                // Character Statistics Table
                { "potf_stats_title", "Статистика персонажа" },
                { "potf_stats_class", "Класс" },
                { "potf_stats_noclass", "Странник" },
                { "potf_stats_hp", "Здоровье" },
                { "potf_stats_stamina", "Выносливость" },
                { "potf_stats_eitr", "Эйтр" },
                { "potf_stats_armor", "Броня" },
                { "potf_stats_speed", "Скорость бега" },
                { "potf_stats_weight", "Вес" },
                { "potf_stats_weapon_enchant", "Чары оружия" },
                { "potf_stats_no_enchant", "Нет" },
                { "potf_stats_injuries", "Состояние" },
                { "potf_stats_no_injuries", "Здоров" },
                { "potf_stats_casino", "Фишки (сумка/банк)" },
                { "potf_stats_chests_near", "Сундуков рядом" },
                { "potf_stats_btn_more", "Подробнее" },
                { "potf_stats_btn_close", "Скрыть" },

                // Detailed Character Statistics Overlay
                { "potf_det_title", "Подробная статистика персонажа" },
                { "potf_det_sec_class", "Класс и развитие" },
                { "potf_det_sec_vitals", "Жизненные силы и регенерация" },
                { "potf_det_sec_offense", "Атака и зачарование оружия" },
                { "potf_det_sec_defense", "Защита, сопротивления и подвижность" },
                { "potf_det_sec_world", "Мир, хозяйство и экономика" },
                { "potf_det_sec_chronicle", "Летопись подвигов" },
                { "potf_det_evo_lv", "Уровень эволюции" },
                { "potf_det_class_xp", "Опыт класса" },
                { "potf_det_xp_max", "МАКС." },
                { "potf_det_breakthrough", "Готов прорыв" },
                { "potf_det_talents", "Таланты (изуч. / своб.)" },
                { "potf_det_mastery", "Опыт владения оружием" },
                { "potf_det_forsaken", "Сила Падших [F]" },
                { "potf_det_ready", "Готово" },
                { "potf_det_none", "Нет" },
                { "potf_det_regen_hp", "Реген. здоровья" },
                { "potf_det_regen_stam", "Реген. выносл." },
                { "potf_det_regen_eitr", "Реген. эйтра" },
                { "potf_det_adrenaline", "Адреналин" },
                { "potf_det_comfort", "Уют" },
                { "potf_det_foods", "Еда" },
                { "potf_det_weapon", "Оружие" },
                { "potf_det_unarmed", "Без оружия" },
                { "potf_det_durability", "Прочность" },
                { "potf_det_damage", "Урон" },
                { "potf_det_enchant", "Чары души" },
                { "potf_det_block", "Блок / Парир." },
                { "potf_det_knockback", "Отбрас. / В спину" },
                { "potf_det_atk_blk_stam", "Выносл. атаки / блока" },
                { "potf_det_armor_slots", "Броня (Ш/Н/П/Пл)" },
                { "potf_det_resist", "Сопротивления" },
                { "potf_det_resist_base", "Базовые (100%)" },
                { "potf_det_stam_move", "Бег / Прыжок / Перекат" },
                { "potf_det_stam_misc", "Плавание / Скрытн. / Жар" },
                { "potf_det_effects", "Эффекты" },
                { "potf_det_day", "День мира" },
                { "potf_det_coins", "Золото" },
                { "potf_det_wardrobe", "Открыто обликов" },
                { "potf_det_kills", "Враги / Боссы убито" },
                { "potf_det_deaths_streak", "Смерти / Серия (макс.)" },
                { "potf_det_distance", "Путь (всего / море)" },
                { "potf_det_craft_build", "Создано / Построено" },
                { "potf_det_gather", "Деревья / Руда" },
                { "potf_det_min_short", "м" },
                { "potf_det_km", "км" },
                { "potf_det_days_short", "дн." },
                { "potf_det_dmg_blunt", "Дробящий" },
                { "potf_det_dmg_slash", "Рубящий" },
                { "potf_det_dmg_pierce", "Колющий" },
                { "potf_det_dmg_fire", "Огонь" },
                { "potf_det_dmg_frost", "Мороз" },
                { "potf_det_dmg_lightning", "Молния" },
                { "potf_det_dmg_poison", "Яд" },
                { "potf_det_dmg_spirit", "Дух" },
                { "potf_det_atk_speed", "Скорость атаки" },
                { "potf_det_mod_res", "Сопр." },
                { "potf_det_mod_vres", "С.Сопр." },
                { "potf_det_mod_sres", "Сл.Сопр." },
                { "potf_det_mod_weak", "Уязв." },
                { "potf_det_mod_vweak", "С.Уязв." },
                { "potf_det_mod_sweak", "Сл.Уязв." },
                { "potf_det_mod_imm", "Иммун." },
                { "potf_det_mod_ign", "Игнор" },
                { "potf_det_lv_fmt", "Ур. {0}" },
                { "potf_det_boss_eikthyr", "Эйктюр" },
                { "potf_det_boss_elder", "Древний" },
                { "potf_det_boss_bonemass", "Масса костей" },
                { "potf_det_boss_moder", "Модер" },
                { "potf_det_boss_yagluth", "Яглут" },
                { "potf_det_boss_queen", "Королева" },
                { "potf_det_boss_fader", "Фейдер" },
                { "potf_det_mast_warrior", "Ближний бой" },
                { "potf_det_mast_knight", "Блок / Булавы / Мечи / Топоры" },
                { "potf_det_mast_thief", "Ножи / Кулаки / Скрытн." },
                { "potf_det_mast_hunter_a", "Лук / Арбалет" },
                { "potf_det_mast_hunter_b", "Копьё / Алебарда" },
                { "potf_det_mast_hunter_ab", "Лук / Арбалет / Копьё" },
                { "potf_det_mast_sorcerer", "Стихии / Магия крови" },
                { "potf_det_mast_beggar_bad", "Бездарность" },
                { "potf_det_mast_beggar_ok", "Пробуждено (всё)" },
                { "potf_det_mast_locked", "Нужна ветка A1/B1" },

                // Workshop Chest Crafting & Station Shift+E
                { "potf_ws_shift_fill", "[<color=yellow><b>Shift + E</b></color>] Загрузить полностью (доступно: {0})" },
                { "potf_ws_chest_pull", "[<color=#88F0B8>В сундуках: {0}</color>]" },
                { "potf_ws_loaded_batch", "Загружено: x{0}" }
            };

            string langEn = "English";
            string langRu = "Russian";
            loc.AddTranslation(ref langEn, en);
            loc.AddTranslation(ref langRu, ru);
            s_registered = true;
        }

        public static string Loc(string token, string fallback = "")
        {
            if (Localization.instance != null && !string.IsNullOrEmpty(token))
            {
                string res = Localization.instance.Localize(token);
                if (!string.IsNullOrEmpty(res) && res != token) return res;
            }
            return string.IsNullOrEmpty(fallback) ? token : fallback;
        }
    }
}
