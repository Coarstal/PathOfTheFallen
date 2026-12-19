using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;

namespace CoarstalsRPClasses
{
    public static class RPLocalization
    {
        public static void RegisterAll()
        {
            CustomLocalization loc = LocalizationManager.Instance.GetLocalization();

            string langEn = "English";
            loc.AddTranslation(ref langEn, new Dictionary<string, string>
            {
                // Class Names
                { "rp_class_none", "Classless" },
                { "rp_class_warrior", "Warrior" },
                { "rp_class_knight", "Knight" },
                { "rp_class_thief", "Thief" },
                { "rp_class_hunter", "Hunter" },
                { "rp_class_sorcerer", "Sorcerer" },
                { "rp_class_beggar", "Beggar" },

                // Class Subtitles / Roles
                { "rp_role_warrior", "Fierce Melee Vanguard" },
                { "rp_role_knight", "Armored Bulwark Tank" },
                { "rp_role_thief", "Shadow Backstabber" },
                { "rp_role_hunter", "Swift Marksman" },
                { "rp_role_sorcerer", "Arcane Eitr Weaver" },
                { "rp_role_beggar", "Pack-Mule Outcast" },

                // Class Lore
                { "rp_lore_warrior", "Tempered by relentless close-quarters bloodshed. Strikes fiercely with any melee weapon, shunning bows and arcane craft." },
                { "rp_lore_knight", "Sworn to stand unyielding behind steel plate. Gains immense armor when fully clad, though heavy plates slow every step and roll." },
                { "rp_lore_thief", "Strikes unseen from the dark. Excels with daggers and deadly blows to the enemy's back, trading away armor and shield mastery." },
                { "rp_lore_hunter", "Master of bowstring, crossbow bolt, and thrown spear. Deadly from afar, yet vulnerable when forced into heavy melee." },
                { "rp_lore_sorcerer", "Born with an innate wellspring of Eitr in a fragile vessel. Channels the ancient blessing of the Forsaken stones and commands arcane staves at the cost of physical strength." },
                { "rp_lore_beggar", "Possesses nothing save a broad back and scraps of every trade. Carries vast burdens with minor universal talents, yet learns slowly." },

                // Passive Skills (All 6 Classes)
                { "rp_se_braveheart", "Brave Heart" },
                { "rp_se_braveheart_lore", "Near death, battle fury ignites — every strike lands with desperate might." },
                { "rp_se_unwavering", "Unwavering" },
                { "rp_se_unwavering_lore", "An ironclad stance forged to hold the front line with shield and full plate." },
                { "rp_se_shadow_ascension", "Shadow Ascension" },
                { "rp_se_shadow_ascension_lore", "Melds into darkness, striking unsuspecting prey with lethal precision." },
                { "rp_se_falcon_eye", "Falcon's Swiftness" },
                { "rp_se_falcon_eye_lore", "Trained hands draw bowstrings and crank crossbows in the blink of an eye." },
                { "rp_se_archmage", "Archmage" },
                { "rp_se_archmage_lore", "Deep attunement to the Forsaken stones prolongs their blessing and hastens the awakening of ancient power." },
                { "rp_se_ineptitude", "Ineptitude" },
                { "rp_se_ineptitude_lore", "Lack of formal training slows mastery of every discipline." },

                // Rebirth Scroll Item
                { "item_rp_rebirth_scroll", "Contract of Rebirth" },
                { "item_rp_rebirth_scroll_desc", "An enchanted parchment bearing Hildir's golden seal. Read it from your inventory to forsake your old path and choose a new RP class." },
                { "msg_rp_class_chosen", "Destiny sealed: {0}" },
                { "msg_rp_rebirth_used", "Hildir's seal burns away — your fate is rewritten!" },

                // UI Section Headers & Buttons
                { "rp_ui_title_initial", "CHOOSE YOUR DESTINY" },
                { "rp_ui_subtitle_initial", "Select your permanent Roleplay Class. Later it can only be changed via Hildir's Contract for 1000 Gold." },
                { "rp_ui_title_respec", "CONTRACT OF REBIRTH" },
                { "rp_ui_subtitle_respec", "Choose a new Roleplay Class. Your Contract of Rebirth will be consumed only upon confirmation." },
                { "rp_ui_bonuses", "Advantages" },
                { "rp_ui_passive", "Passive Skill" },
                { "rp_ui_debuffs", "Weaknesses" },
                { "rp_ui_confirm", "Confirm Path" },
                { "rp_ui_cancel", "Cancel" },
                { "rp_ui_current", "Current" },
                { "rp_hud_passive_section", "Class Overview" },

                // Unified Standardized Stat Terminology (100% consistent across all 6 classes!)
                { "rp_stat_base_hp", "Base Health" },
                { "rp_stat_base_stamina", "Base Stamina" },
                { "rp_stat_base_eitr", "Base Eitr" },
                { "rp_stat_eitr_regen", "Eitr Regeneration" },
                { "rp_stat_heavy_armor_eitr", "Eitr Regen (in Heavy Armor)" },
                { "rp_stat_carry_weight", "Carry Weight" },
                { "rp_stat_move_speed", "Movement Speed" },
                { "rp_stat_shield_move_speed", "Movement Speed (with Shield)" },
                { "rp_stat_dodge_stam", "Dodge Stamina Cost" },
                { "rp_stat_sneak_stam", "Sneak Stamina Cost" },
                { "rp_stat_sneak", "Sneak Skill" },
                { "rp_stat_base_armor", "Base Armor" },
                { "rp_stat_total_armor", "Total Armor" },
                { "rp_stat_full_set_armor", "Total Armor (with Raised Shield)" },
                { "rp_stat_block_power", "Block Power" },
                { "rp_stat_shield_block", "Block Power (with Shield)" },
                { "rp_stat_parried_dmg", "Damage to Parried Enemies" },
                { "rp_stat_melee_dmg", "Melee Weapon Damage" },
                { "rp_stat_full_hp_enemy_dmg", "Damage to Full-Health Enemies" },
                { "rp_stat_heavy_melee_dmg", "Melee Damage (except Knives & Spears)" },
                { "rp_stat_knife_dmg", "Knife Damage" },
                { "rp_stat_back_dmg", "Back Attack Damage" },
                { "rp_stat_stealth_mult", "Sneak Attack Multiplier" },
                { "rp_stat_night_dmg", "All Damage (at Night)" },
                { "rp_stat_ranged_dmg", "Bow & Crossbow Damage" },
                { "rp_stat_ranged_spear_dmg", "Bow, Crossbow & Spear Throw Damage" },
                { "rp_stat_ranged_speed", "Bow Draw & Crossbow Reload Speed" },
                { "rp_stat_bow_draw_stam", "Bow Draw Stamina Cost" },
                { "rp_stat_hunter_combo", "{0} Consecutive Hits on Target" },
                { "rp_stat_hunter_combo_val", "next shot x{0} damage" },
                { "rp_stat_magic_dmg", "Magic Weapon Damage" },
                { "rp_stat_status_dmg", "Status Effect Damage" },
                { "rp_stat_gp_duration", "Forsaken Power Duration (for Party)" },
                { "rp_stat_gp_duration_val", "+{0}% ({1} min)" },
                { "rp_stat_gp_cooldown", "Forsaken Power Cooldown" },
                { "rp_stat_gp_cooldown_val", "-{0}% ({1} min)" },
                { "rp_stat_phys_dmg", "Physical Weapon Damage" },
                { "rp_stat_low_hp_dmg", "All Damage (below {0}% Player Health)" },
                { "rp_stat_warrior_onslaught", "Bloody Onslaught" },
                { "rp_stat_warrior_onslaught_val", "+{0}% attack speed & +{1}% lifesteal per hit for {2}s (up to +{3}% / {4}%)" },
                { "rp_stat_knight_bulwark", "Steel Wall" },
                { "rp_stat_knight_bulwark_val", "+{0}% total armor while raising shield" },
                { "rp_stat_thief_night_veil", "Night Stalker" },
                { "rp_stat_thief_night_veil_val", "+{0}% all damage, -{1}% stamina cost & +{2}% move speed at night" },
                { "rp_stat_sorcerer_echo", "Arcane Resonance" },
                { "rp_stat_sorcerer_echo_val", "every {0}th cast costs 0 Eitr" },
                { "rp_stat_beggar_stomach", "Iron Stomach" },
                { "rp_stat_beggar_stomach_val", "+{0}% Health, Stamina & Eitr from food, +{1}% duration" },
                { "rp_stat_all_dmg", "All Damage Dealt" },
                { "rp_stat_skill_xp", "All Skill Experience Gain" },
                { "rp_stat_weapon_skill_xp", "Combat Weapon Skill Experience Gain" },

                // Class Evolution & Skill Tree UI
                { "rp_ui_skill_tree_btn", "Skill Tree" },
                { "rp_tree_hover_tooltip", "Skill Tree" },
                { "rp_tree_btn_label", "CLASS TREE" },
                { "rp_tree_title", "CLASS EVOLUTION — {0}" },
                { "rp_tree_points_fmt", "Evolution Points: {0} / {1}" },
                { "rp_tree_preview_mode", "Preview Mode" },
                { "rp_tree_respec_btn", "Reset Tree ({0} Coins)" },
                { "rp_tree_respec_free_btn", "Reset Tree (Free)" },
                { "rp_tree_close_btn", "Close [Esc]" },
                { "rp_tree_back_btn", "Back to Classes [Esc]" },
                { "rp_tree_learn_btn", "Unlock Talent (1 Point)" },
                { "rp_tree_learned_badge", "UNLOCKED" },
                { "rp_tree_root_badge", "PASSIVE SKILL" },
                { "rp_tree_locked_req", "Requires connected talent above" },
                { "rp_tree_locked_excl", "Locked: Other Ultimate Evolution already chosen" },
                { "rp_tree_locked_nopts", "Not enough Evolution Points" },
                { "rp_tree_wip_notice", "All 6 Class Evolution Trees (Warrior, Knight, Thief, Hunter, Sorcerer, Beggar) are playable!" },
                { "rp_knight_root_desc", "+15 flat Armor, +10% movement speed with shield equipped, and Steel Wall (+25% total armor while raising shield)." },
                { "rp_thief_root_desc", "+20 Sneak skill, +50% sneak attack multiplier, and Night Stalker (+25% all damage, -25% stamina cost & +10% move speed at night)." },
                { "rp_hunter_root_desc", "+15% bow draw & crossbow reload speed, +5% move speed, +50% sneak attack bonus, and every 4th consecutive hit deals x2 damage." },
                { "rp_sorcerer_root_desc", "+50% Forsaken Power duration for party, -25% Forsaken Power cooldown, and Arcane Resonance (every 5th cast costs 0 Eitr)." },
                { "rp_beggar_root_desc", "+15% Health, Stamina & Eitr gained from all food, and +30% food duration." },
                { "rp_tree_msg_respec_ok", "Class talents reset! Points refunded." },
                { "rp_tree_msg_no_coins", "Need {0} Coins to reset talents!" },
                { "rp_tree_msg_unlocked", "Talent unlocked: {0}" },
                { "rp_tree_tier0", "Tier 0 • Origins" },
                { "rp_tree_tier1", "Tier I • Awakening" },
                { "rp_tree_tier2", "Tier II • Class Relic" },
                { "rp_tree_tier3", "Tier III • Mastery" },
                { "rp_tree_tier4", "Tier IV • Apotheosis" },
                { "rp_tree_kind_root", "Class Core" },
                { "rp_tree_kind_passive", "Branch Passive" },
                { "rp_tree_kind_relic", "Active Relic [{0}]" },
                { "rp_tree_kind_relic_up", "Relic Awakening" },
                { "rp_tree_kind_ult", "Ultimate Evolution" },
                { "rp_hud_relic_ready", "Ready" },

                // Class Progression & Trophy Breakthrough UI
                { "rp_prog_hotbar_fmt", "Lv. {0} • {1} / {2}" },
                { "rp_prog_hotbar_ready", "BREAKTHROUGH READY [{0}]" },
                { "rp_prog_tree_filling", "Lv. {0}/{1} • {2}/{3} XP • {4} ({5})" },
                { "rp_prog_tree_btn_ready", "<color=#FFE680>★ ASCEND TO LV. {0}: Sacrifice {1} ({2}/1) ★</color>" },
                { "rp_prog_tree_need_trophy", "<color=#FFD078>100% XP — Lv. {0} requires: {1} (0/1)</color>" },
                { "rp_prog_tree_max", "<color=#FFE078>Class Level: {0} / {0} (MAXIMUM)</color>" },
                { "rp_prog_msg_ready_breakthrough", "Class XP Full! Sacrifice {1} in Class Tree [{2}] for Level {0}" },
                { "rp_prog_msg_missing_trophy", "Breakthrough requires: {0} (x1)" },
                { "rp_prog_msg_level_up", "Class Ascended to Level {0} (+1 Evolution Point)" },

                // ============================================================
                // 1. WARRIOR — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_warrior_berserker", "Berserker" },
                { "rp_sub_warrior_titan", "Titan" },
                { "rp_war_branch_a", "Branch A: Fury Berserker" },
                { "rp_war_branch_relic", "Class Relic Spine" },
                { "rp_war_branch_b", "Branch B: Titan Crusher" },

                { "rp_war_root_title", "Brave Heart" },
                { "rp_war_root_sub", "Innate Warrior Core" },
                { "rp_war_root_desc", "<color=#D8C8A8><i>Awakens desperate battle fury when wounded and fuels relentless melee momentum.</i></color>\n\n• All Damage (below 50% Health): <color=#80E878>+20%</color>\n• Movement Speed: <color=#80E878>+5%</color>\n• <color=#FFD278>Bloody Onslaught</color>: <color=#80E878>+4%</color> attack speed & <color=#80E878>+2.5%</color> lifesteal per melee hit (up to 5 stacks)\n\n<color=#B8A888>Stack Duration: <color=#FFD278>5s</color></color>" },

                { "rp_war_a1_title", "Whirlwind of Twin Blades" },
                { "rp_war_a1_sub", "Dual-Wield & Unshielded Mastery" },
                { "rp_war_a1_desc", "<color=#D8C8A8><i>Rewards aggressive offense with dual weapons or an empty off-hand.</i></color>\n\n• Max Bloody Onslaught Stacks: <color=#80E878>7</color> (up to <color=#80E878>+28%</color> attack speed & <color=#80E878>+17.5%</color> lifesteal)\n• Attack Stamina Cost (dual-wield or one-handed without shield): <color=#80E878>-15%</color>\n• Weapon Skill XP (dual-wield or one-handed without shield): <color=#80E878>+100%</color>" },

                { "rp_war_a2_title", "Wounded Beast's Thirst" },
                { "rp_war_a2_sub", "Low-Health Empowerment & Slow Immunity" },
                { "rp_war_a2_desc", "<color=#D8C8A8><i>Turns severe wounds into unstoppable forward drive.</i></color>\n\n• Brave Heart Health Threshold: <color=#80E878>65%</color> (up from 50%)\n• <color=#FFD278>Unstoppable Stride</color>: Immune to movement slows from Frost, Cold, Tar & Swamp miasma while at or below 65% Health" },

                { "rp_war_a3_title", "Torn Arteries" },
                { "rp_war_a3_sub", "Hemorrhage & Blood Feast" },
                { "rp_war_a3_desc", "<color=#D8C8A8><i>Repeated melee strikes rend the target and amplify life-draining blows.</i></color>\n\n• <color=#FFD278>Every 4th Melee Hit</color>: Inflicts Bleed dealing <color=#80E878>30%</color> physical hit damage\n• Bloody Onslaught Lifesteal (against bleeding foes): <color=#80E878>+50%</color>\n\n<color=#B8A888>Bleed Duration: <color=#FFD278>4s</color></color>" },

                { "rp_war_ulta_title", "IMMORTAL BERSERKER" },
                { "rp_war_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_war_ulta_desc", "<color=#D8C8A8><i>Defies a lethal blow and erupts into undying battle frenzy.</i></color>\n\n• <color=#FFD278>Immortal Rage</color>: Lethal damage leaves you at <color=#80E878>1 Health</color> and prevents death\n• Attack Speed (during Immortal Rage): <color=#80E878>+35%</color>\n• Lifesteal Multiplier (during Immortal Rage): <color=#80E878>x2</color>\n• <color=#FFD278>Unyielding</color>: Complete Stagger & Knockback immunity\n• Overhead Title: <color=#FFD278>[Berserker]</color>\n\n<color=#B8A888>Duration: <color=#FFD278>4s</color>  •  Cooldown: <color=#FFD278>180s</color></color>" },

                { "rp_war_relic1_title", "Berserker Rage" },
                { "rp_war_relic1_hud", "Berserker Rage" },
                { "rp_war_relic1_sub", "Active Class Relic • 30s / 10 min Cooldown" },
                { "rp_war_relic1_desc", "<color=#D8C8A8><i>Sacrifices defense for overwhelming close-quarters savagery.</i></color>\n\n• Melee Physical Damage: <color=#80E878>+100%</color> (x2)\n• Melee Attack Speed: <color=#80E878>+25%</color>\n• <color=#FFD278>Instant Momentum</color>: Grants maximum Bloody Onslaught stacks\n• Total Armor: <color=#FF6E6E>-30%</color>\n• <color=#FFD278>Control</color>: Press [Z] again to end stance early\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_war_relic2_title", "Awakening: Bloodthirst" },
                { "rp_war_relic2_sub", "Relic Awakening • Berserker Rage" },
                { "rp_war_relic2_desc", "<color=#D8C8A8><i>Infuses Berserker Rage with vampiric sustain and unbreakable poise.</i></color>\n\n• Melee Lifesteal (during Berserker Rage): <color=#80E878>+15%</color>\n• <color=#FFD278>Iron Poise</color>: Complete Stagger immunity while active\n• Total Armor: <color=#FF6E6E>-30%</color> (unchanged)\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_war_b1_title", "Weight of Steel" },
                { "rp_war_b1_sub", "Heavy Two-Handed Mastery" },
                { "rp_war_b1_desc", "<color=#D8C8A8><i>Empowers greatswords, battleaxes, polearms & sledges (excluding dual-wield).</i></color>\n\n• Stagger Damage Dealt: <color=#80E878>+25%</color>\n• Enemy Physical Resistance Ignored: <color=#80E878>15%</color>\n• Heavy Two-Handed Weapon Skill XP: <color=#80E878>+100%</color>" },

                { "rp_war_b2_title", "Sundering Swing" },
                { "rp_war_b2_sub", "Hyperarmor & Ground Fissure" },
                { "rp_war_b2_desc", "<color=#D8C8A8><i>Triggers on heavy two-handed Special Attacks and sledge slams.</i></color>\n\n• <color=#FFD278>Hyperarmor</color>: Attacks cannot be interrupted by Stagger\n• Earth Shockwave Damage: <color=#80E878>50%</color> of weapon damage\n\n<color=#B8A888>Range: <color=#FFD278>4.5 m</color></color>" },

                { "rp_war_b3_title", "Executioner of Champions" },
                { "rp_war_b3_sub", "Execute & Stagger Punish" },
                { "rp_war_b3_desc", "<color=#D8C8A8><i>Delivers crushing finishing blows to weakened and staggered adversaries.</i></color>\n\n• Damage to Enemies below 30% Health: <color=#80E878>+25%</color>\n• Damage to Staggered Enemies & Champions: <color=#80E878>+35%</color>" },

                { "rp_war_ultb_title", "TITAN OF RAGNAROK" },
                { "rp_war_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_war_ultb_desc", "<color=#D8C8A8><i>Wields colossal two-handed steel effortlessly and hardens skin on impact.</i></color>\n\n• Heavy Two-Handed Weapon Speed Penalty: <color=#80E878>Removed (0%)</color>\n• <color=#FFD278>Titan Shell</color> (on Special Attack / Sledge Slam): <color=#80E878>-25%</color> all damage taken\n• Overhead Title: <color=#FFD278>[Titan]</color>\n\n<color=#B8A888>Titan Shell Duration: <color=#FFD278>3s</color></color>" },

                // Warrior Status Effects
                { "rp_se_battle_horn", "Berserker Rage" },
                { "rp_se_battle_horn_desc", "<color=#D8C8A8><i>Unbridled close-quarters battle fury.</i></color>\n\n• Melee Physical Damage: <color=#80E878>+100%</color>\n• Attack Speed: <color=#80E878>+25%</color>\n• Total Armor: <color=#FF6E6E>-30%</color>\n• <color=#FFD278>Control</color>: Press [Z] to end early" },
                { "rp_se_battle_horn_up_desc", "<color=#D8C8A8><i>Awakened vampiric battle fury.</i></color>\n\n• Melee Physical Damage: <color=#80E878>+100%</color>\n• Attack Speed: <color=#80E878>+25%</color>\n• Melee Lifesteal: <color=#80E878>+15%</color>\n• <color=#FFD278>Poise</color>: Immune to Stagger\n• Total Armor: <color=#FF6E6E>-30%</color>" },
                { "rp_se_immortal_rage", "Immortal Rage" },
                { "rp_se_immortal_rage_desc", "<color=#D8C8A8><i>Undying berserker defiance.</i></color>\n\n• <color=#FFD278>Undying</color>: Health cannot drop below 1\n• Attack Speed: <color=#80E878>+35%</color>\n• Lifesteal Multiplier: <color=#80E878>x2</color>\n• <color=#FFD278>Poise</color>: Immune to Stagger & Knockback" },
                { "rp_se_immortal_cd", "Undying Exhaustion" },
                { "rp_se_immortal_cd_desc", "<color=#D8C8A8><i>Recovering from defying death.</i></color>\n\n• <color=#FF6E6E>Immortal Berserker is recharging</color>" },
                { "rp_se_titan_shell", "Titan Shell" },
                { "rp_se_titan_shell_desc", "<color=#D8C8A8><i>Stone-hard resilience after a heavy slam.</i></color>\n\n• Incoming Damage Taken: <color=#80E878>-25%</color>" },
                { "rp_msg_immortal_proc", "Immortal Berserker Activated" },
                { "rp_msg_battle_horn", "Berserker Rage" },

                // ============================================================
                // 2. KNIGHT — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_knight_colossus", "Colossus" },
                { "rp_sub_knight_paladin", "Paladin" },

                { "rp_knt_root_title", "Unwavering" },
                { "rp_knt_root_sub", "Innate Knight Core" },
                { "rp_knt_root_desc", "<color=#D8C8A8><i>An ironclad frontline bulwark forged around shield and plate.</i></color>\n\n• Base Armor: <color=#80E878>+15</color>\n• Movement Speed (with Shield): <color=#80E878>+10%</color>\n• <color=#FFD278>Steel Wall</color>: <color=#80E878>+25%</color> Total Armor while raising shield\n• <color=#FFD278>Champion Bulwark</color>: Can block and parry Hunt Champions" },

                { "rp_knt_a1_title", "Living Fortress" },
                { "rp_knt_a1_sub", "Block Economy & Projectile Ricochet" },
                { "rp_knt_a1_desc", "<color=#D8C8A8><i>Turns your raised shield into an unyielding mirror of steel.</i></color>\n\n• Shield Block Stamina Cost: <color=#80E878>-25%</color>\n• Blocked Projectile Damage Reflected: <color=#80E878>50%</color>\n• Blocking & Club/Mace Skill XP: <color=#80E878>+100%</color>" },

                { "rp_knt_a2_title", "Shoulder to Shoulder" },
                { "rp_knt_a2_sub", "Party Shield Aura & Elemental Ward" },
                { "rp_knt_a2_desc", "<color=#D8C8A8><i>Active while holding your shield raised in combat.</i></color>\n\n• Nearby Ally Total Armor: <color=#80E878>+15%</color>\n• Elemental Damage Taken by Knight: <color=#80E878>-15%</color>\n\n<color=#B8A888>Aura Radius: <color=#FFD278>8 m</color></color>" },

                { "rp_knt_a3_title", "Crushing Retaliation" },
                { "rp_knt_a3_sub", "Charged Shield Shockwave" },
                { "rp_knt_a3_desc", "<color=#D8C8A8><i>Stores kinetic force across every 3 blocked attacks.</i></color>\n\n• <color=#FFD278>Every 3rd Block</color>: Next melee strike unleashes a Blunt shockwave & Stagger\n• Shockwave Damage: <color=#80E878>60%</color> of Total Armor\n\n<color=#B8A888>Range: <color=#FFD278>4.5 m</color></color>" },

                { "rp_knt_ulta_title", "UNBREAKABLE COLOSSUS" },
                { "rp_knt_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_knt_ulta_desc", "<color=#D8C8A8><i>Transforms heavy tower shields into instruments of absolute defense.</i></color>\n\n• <color=#FFD278>Tower Shield Parry</color>: Tower Shields can Perfect Parry (<color=#80E878>1.5x</color> block bonus)\n• <color=#FFD278>Fortress Guard</color>: Immune to Knockback & Combat Injuries while raising shield\n• Overhead Title: <color=#FFD278>[Colossus]</color>" },

                { "rp_knt_relic1_title", "Ultimate Defense" },
                { "rp_knt_relic1_hud", "Ult. Defense" },
                { "rp_knt_relic1_sub", "Active Class Relic • 30s / 10 min Cooldown" },
                { "rp_knt_relic1_desc", "<color=#D8C8A8><i>Anchors you in place as an impenetrable citadel of iron.</i></color>\n\n• Instant Restore: <color=#80E878>+100</color> Health & <color=#80E878>+100</color> Stamina\n• Total Armor: <color=#80E878>+200%</color> (x3)\n• <color=#FFD278>Provocation</color>: Taunts enemies & Champions; immune to Knockback\n• <color=#FF6E6E>Immobilized</color>: Cannot move, jump, or dodge (press [Z] to end early)\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color>  •  Radius: <color=#FFD278>12 m</color></color>" },

                { "rp_knt_relic2_title", "Awakening: Walking Bastion" },
                { "rp_knt_relic2_sub", "Relic Awakening • Ultimate Defense" },
                { "rp_knt_relic2_desc", "<color=#D8C8A8><i>Allows steady advance while maintaining Ultimate Defense.</i></color>\n\n• <color=#FFD278>Mobile Citadel</color>: Unlocks walking & running during Ultimate Defense\n• Movement Speed (while active): <color=#FF6E6E>-50%</color>\n• <color=#FF6E6E>Restriction</color>: Jumping & dodge-rolling remain disabled\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_knt_b1_title", "Blessed Riposte" },
                { "rp_knt_b1_sub", "Parry Sustain & Counter-Strike" },
                { "rp_knt_b1_desc", "<color=#D8C8A8><i>Rewards well-timed parries with vitality and devastating counters.</i></color>\n\n• Restore on Perfect Parry: <color=#80E878>+12</color> Health & <color=#80E878>+15</color> Stamina\n• Damage to Parried & Staggered Enemies: <color=#80E878>+45%</color> (up from +30%)\n• Sword, Axe & Blocking Skill XP: <color=#80E878>+100%</color>" },

                { "rp_knt_b2_title", "Purifying Steel" },
                { "rp_knt_b2_sub", "Armor-Scaling Sacred Strikes" },
                { "rp_knt_b2_desc", "<color=#D8C8A8><i>Channels the weight of your armor into every shield-backed blow.</i></color>\n\n• Bonus Melee Damage (with Shield): <color=#80E878>+20%</color> of Equipment Armor\n• Bonus Spirit Damage against Undead: <color=#80E878>+15%</color> of Equipment Armor" },

                { "rp_knt_b3_title", "Tempered in Wounds" },
                { "rp_knt_b3_sub", "Parry Cleanse & Injury Resilience" },
                { "rp_knt_b3_desc", "<color=#D8C8A8><i>Purges afflictions through disciplined defensive timing.</i></color>\n\n• <color=#FFD278>On Perfect Parry</color>: Cleanses <color=#80E878>1</color> elemental debuff (Fire, Poison, Frost, Tar)\n• Active Combat Injury Duration (on Parry): <color=#80E878>-50%</color>" },

                { "rp_knt_ultb_title", "PALADIN OF ASH & LIGHT" },
                { "rp_knt_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_knt_ultb_desc", "<color=#D8C8A8><i>Perfect Parries release a radiant shockwave that mends allies and smites foes.</i></color>\n\n• Party Healing on Parry: <color=#80E878>8%</color> of Max Health\n• Radiant Blast Damage: <color=#80E878>50%</color> of Equipment Armor (+Spirit burn vs Undead)\n• Overhead Title: <color=#FFD278>[Paladin]</color>\n\n<color=#B8A888>Cooldown: <color=#FFD278>2s</color>  •  Radius: <color=#FFD278>8 m</color></color>" },

                // Knight Status Effects
                { "rp_se_ult_defense", "Ultimate Defense" },
                { "rp_se_ult_defense_desc", "<color=#D8C8A8><i>Impenetrable fortress stance.</i></color>\n\n• Total Armor: <color=#80E878>+200%</color>\n• <color=#FFD278>Poise</color>: Immune to Knockback\n• <color=#FFD278>Control</color>: Press [Z] to end early" },
                { "rp_se_knight_aura", "Shield Wall Aura" },
                { "rp_se_knight_aura_desc", "<color=#D8C8A8><i>Protected by a nearby Knight's raised shield.</i></color>\n\n• Total Armor: <color=#80E878>+15%</color>" },

                // ============================================================
                // 3. THIEF — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_thief_assassin", "Assassin" },
                { "rp_sub_thief_plague", "Plagueblade" },

                { "rp_thf_root_title", "Shadow Ascension" },
                { "rp_thf_root_sub", "Innate Thief Core" },
                { "rp_thf_root_desc", "<color=#D8C8A8><i>Commands stealth, lethal ambushes, and the veil of night.</i></color>\n\n• Sneak Skill: <color=#80E878>+20</color>\n• Sneak Attack Multiplier: <color=#80E878>+50%</color>\n• <color=#FFD278>Night Shroud</color> (at Night): <color=#80E878>+25%</color> all damage, <color=#80E878>-25%</color> stamina cost & <color=#80E878>+10%</color> movement speed" },

                { "rp_thf_a1_title", "Lethal Leap" },
                { "rp_thf_a1_sub", "Knife & Claw Ambush Lunge" },
                { "rp_thf_a1_desc", "<color=#D8C8A8><i>Enhances Special Attack lunges with knives, dual daggers, and claws.</i></color>\n\n• Special Attack Lunge Distance: <color=#80E878>+35%</color>\n• <color=#FFD278>Ambush Strike</color>: Leap always counts as a Back Attack (<color=#80E878>+35%</color> damage)\n• Knife, Claw & Sneak Skill XP: <color=#80E878>+100%</color>" },

                { "rp_thf_a2_title", "Phantom Dodge" },
                { "rp_thf_a2_sub", "Evasive Counter-Strike" },
                { "rp_thf_a2_desc", "<color=#D8C8A8><i>Triggers when dodge-rolling near an alerted enemy in combat.</i></color>\n\n• Instant Stamina Restore: <color=#80E878>+15</color>\n• Next Melee Attack Damage: <color=#80E878>+50%</color>\n\n<color=#B8A888>Buff Duration: <color=#FFD278>3.5s</color></color>" },

                { "rp_thf_a3_title", "Mark of the Dark Brotherhood" },
                { "rp_thf_a3_sub", "Armor Pierce & Crimson Sustain" },
                { "rp_thf_a3_desc", "<color=#D8C8A8><i>Empowers positional Back Attacks and Lethal Leap strikes.</i></color>\n\n• Enemy Physical Resistance Ignored: <color=#80E878>30%</color>\n• Lifesteal from Damage Dealt: <color=#80E878>+15%</color>" },

                { "rp_thf_ulta_title", "LORD OF THE ECLIPSE" },
                { "rp_thf_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_thf_ulta_desc", "<color=#D8C8A8><i>Carries eternal twilight into dungeons, storms, and open daylight.</i></color>\n\n• Night Shroud (Dungeons, Fog & Storms): <color=#80E878>100%</color> effectiveness\n• Night Shroud (Clear Daylight): <color=#80E878>50%</color> effectiveness\n• Passive Evasion Chance: <color=#80E878>+12%</color>\n• Overhead Title: <color=#FFD278>[Assassin]</color>" },

                { "rp_thf_relic1_title", "Ultimate Evasion" },
                { "rp_thf_relic1_hud", "Ult. Evasion" },
                { "rp_thf_relic1_sub", "Active Class Relic • 30s / 10 min Cooldown" },
                { "rp_thf_relic1_desc", "<color=#D8C8A8><i>Wraps your silhouette in phantom mist, causing enemy blows to miss.</i></color>\n\n• Full Evasion Chance: <color=#80E878>40%</color> (enemies, Champions & Bosses have 60% hit chance)\n• <color=#FFD278>Phantom Dodge</color>: Evaded hits deal 0 damage, Stagger, Knockback, or Injuries\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_thf_relic2_title", "Awakening: Shadow Stride" },
                { "rp_thf_relic2_sub", "Relic Awakening • Ultimate Evasion" },
                { "rp_thf_relic2_desc", "<color=#D8C8A8><i>Accelerates your footwork throughout Ultimate Evasion.</i></color>\n\n• Movement Speed (during Ultimate Evasion): <color=#80E878>+25%</color>\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_thf_b1_title", "Envenomed Blades" },
                { "rp_thf_b1_sub", "Weapon Poison & Enemy Weakening" },
                { "rp_thf_b1_desc", "<color=#D8C8A8><i>Applies poison directly to the weapon currently held in your hand.</i></color>\n\n• Held Weapon Poison Damage: <color=#80E878>+30%</color> of physical damage (displayed on the weapon)\n• Poisoned Enemy Damage Dealt: <color=#80E878>-15%</color>\n• Knife & Claw Skill XP: <color=#80E878>+100%</color>\n\n<color=#B8A888>Weakening Duration: <color=#FFD278>5s</color></color>" },

                { "rp_thf_b2_title", "Shadow Marauder" },
                { "rp_thf_b2_sub", "Pickpocket & Trophy Hunter" },
                { "rp_thf_b2_desc", "<color=#D8C8A8><i>Extracts extra wealth and trophies from dangerous quarry.</i></color>\n\n• <color=#FFD278>Pickpocket</color>: First Back Attack vs 1★+ Elite or Champion steals Coins\n• Monster Coin Drops: <color=#80E878>+35%</color>\n• Monster Trophy Drop Chance: <color=#80E878>+20%</color>" },

                { "rp_thf_b3_title", "Surgical Incision" },
                { "rp_thf_b3_sub", "Undead Venom Pierce & Open Wounds" },
                { "rp_thf_b3_desc", "<color=#D8C8A8><i>Rends vital vessels and forces venom through undead tissue.</i></color>\n\n• Bleed Damage (Knives & Claws): <color=#80E878>20%</color> of physical hit over 4s\n• Poison & Neurotoxin vs Undead: <color=#80E878>60%</color> effectiveness (pierces immunity)\n• Damage vs Poisoned or Bleeding Foes: <color=#80E878>+20%</color>" },

                { "rp_thf_ultb_title", "PLAGUE REAPER" },
                { "rp_thf_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_thf_ultb_desc", "<color=#D8C8A8><i>Special Attacks with knives or claws detonate afflicted targets in a toxic cloud.</i></color>\n\n• Plague Blast Damage: <color=#80E878>65%</color> weapon damage + remaining toxin\n• <color=#FFD278>Contagion</color>: Spreads Neurotoxin to all enemies in blast\n• Overhead Title: <color=#FFD278>[Plagueblade]</color>\n\n<color=#B8A888>Cooldown: <color=#FFD278>3s</color>  •  Radius: <color=#FFD278>6 m</color></color>" },

                // Thief Status Effects
                { "rp_se_ult_evasion", "Ultimate Evasion" },
                { "rp_se_ult_evasion_desc", "<color=#D8C8A8><i>Shrouded in elusive phantom mist.</i></color>\n\n• Evasion Chance: <color=#80E878>40%</color> (60% enemy hit chance)" },
                { "rp_se_ult_evasion_up_desc", "<color=#D8C8A8><i>Awakened phantom mist and swiftness.</i></color>\n\n• Evasion Chance: <color=#80E878>40%</color> (60% enemy hit chance)\n• Movement Speed: <color=#80E878>+25%</color>" },
                { "rp_se_shadow_step", "Phantom Strike" },
                { "rp_se_shadow_step_desc", "<color=#D8C8A8><i>Poised to strike out of a combat roll.</i></color>\n\n• Next Melee Attack Damage: <color=#80E878>+50%</color>" },
                { "rp_msg_evaded", "EVADED" },
                { "rp_msg_pickpocket", "Coins Stolen: +{0}" },

                // ============================================================
                // 4. HUNTER — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_hunter_sniper", "Sniper" },
                { "rp_sub_hunter_wildhunt", "Huntmaster" },

                { "rp_hnt_root_title", "Falcon's Swiftness" },
                { "rp_hnt_root_sub", "Innate Hunter Core" },
                { "rp_hnt_root_desc", "<color=#D8C8A8><i>Combines rapid marksmanship with deadly consecutive precision.</i></color>\n\n• Bow Draw & Crossbow Reload Speed: <color=#80E878>+15%</color>\n• Movement Speed: <color=#80E878>+5%</color>\n• Sneak Attack Multiplier: <color=#80E878>+50%</color>\n• <color=#FFD278>Precision Streak</color>: Every 4th consecutive hit deals <color=#80E878>x2</color> damage" },

                { "rp_hnt_a1_title", "Taut Bowstring" },
                { "rp_hnt_a1_sub", "Projectile Velocity & Long-Range Bonus" },
                { "rp_hnt_a1_desc", "<color=#D8C8A8><i>Rewards clean long-distance marksmanship.</i></color>\n\n• Arrow & Bolt Flight Velocity: <color=#80E878>+30%</color>\n• Ranged Damage by Distance: Up to <color=#80E878>+25%</color> (at 20m+)\n• Bow & Crossbow Skill XP: <color=#80E878>+100%</color>" },

                { "rp_hnt_a2_title", "Piercing Shot" },
                { "rp_hnt_a2_sub", "Line Penetration & Ammo Economy" },
                { "rp_hnt_a2_desc", "<color=#D8C8A8><i>Drives empowered shots straight through enemy ranks.</i></color>\n\n• <color=#FFD278>Empowered x2 Shot</color>: Pierces all enemies along its line\n• Chance Not to Consume Arrows & Bolts: <color=#80E878>35%</color>" },

                { "rp_hnt_a3_title", "Rapid Bolt-Action" },
                { "rp_hnt_a3_sub", "Crossbow Mastery & Streak Retention" },
                { "rp_hnt_a3_desc", "<color=#D8C8A8><i>Speeds up heavy crossbows and forgives stray shots.</i></color>\n\n• Crossbow Reload Speed: <color=#80E878>+25%</color>\n• <color=#FFD278>Steady Aim</color>: Missing a shot removes only 1 streak stack instead of all" },

                { "rp_hnt_ulta_title", "CELESTIAL MARKSMAN" },
                { "rp_hnt_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_hnt_ulta_desc", "<color=#D8C8A8><i>Rains down volley fire on every empowered marksman strike.</i></color>\n\n• Empowered x2 Shot Frequency: Every <color=#80E878>3rd</color> hit (down from 4th)\n• Celestial Volley Damage: <color=#80E878>50%</color> weapon damage in area\n• Target & Champion Movement Slow: <color=#80E878>25%</color> for 4s\n• Overhead Title: <color=#FFD278>[Sniper]</color>\n\n<color=#B8A888>Volley Radius: <color=#FFD278>4.5 m</color></color>" },

                { "rp_hnt_relic1_title", "Dead Eye" },
                { "rp_hnt_relic1_hud", "Dead Eye" },
                { "rp_hnt_relic1_sub", "Active Class Relic • 30s / 10 min Cooldown" },
                { "rp_hnt_relic1_desc", "<color=#D8C8A8><i>Enters a state of lethal ranged focus at the cost of mobility.</i></color>\n\n• Bow, Crossbow & Thrown Spear Damage: <color=#80E878>+45%</color>\n• Bow Draw & Crossbow Reload Speed: <color=#80E878>+50%</color>\n• Ammunition Consumption: <color=#80E878>-100%</color> (free shots)\n• <color=#FFD278>Armor-Piercing</color>: Ignores all Pierce resistance/immunity (100% white damage)\n• <color=#FFD278>Weak-Spot Shot</color>: Empowered combo (x2) hits act as a Weak Spot (<color=#FFD84D>x1.5 yellow crit</color>)\n• Movement Speed: <color=#FF6E6E>-20%</color>\n• <color=#FFD278>Control</color>: Press [Z] again to end stance early\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_hnt_relic2_title", "Awakening: Piercing Sight" },
                { "rp_hnt_relic2_sub", "Relic Awakening • Dead Eye" },
                { "rp_hnt_relic2_desc", "<color=#D8C8A8><i>Frees your movement during Dead Eye and sharpens every projectile.</i></color>\n\n• Dead Eye Movement Penalty: <color=#80E878>Removed (0%)</color>\n• <color=#FFD278>Penetrating Volley</color>: All arrows & bolts pierce through the 1st enemy hit\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_hnt_b1_title", "Returning Harpoon" },
                { "rp_hnt_b1_sub", "Auto-Returning Thrown Spears" },
                { "rp_hnt_b1_desc", "<color=#D8C8A8><i>Binds your spear to return instantly after every Special Attack throw.</i></color>\n\n• Thrown Spear Damage: <color=#80E878>+30%</color>\n• <color=#FFD278>Recall</color>: Thrown spears automatically return to your hand on hit\n• Spear & Polearm Skill XP: <color=#80E878>+100%</color>" },

                { "rp_hnt_b2_title", "Hunting Snares" },
                { "rp_hnt_b2_sub", "Dodge-Roll Snare Trap" },
                { "rp_hnt_b2_desc", "<color=#D8C8A8><i>Deploys a steel snare trap on the ground when dodge-rolling.</i></color>\n\n• Normal Enemy Root Duration: <color=#80E878>3s</color> (+Pierce damage)\n• Champion & Boss Movement Slow: <color=#80E878>35%</color>\n\n<color=#B8A888>Trap Cooldown: <color=#FFD278>10s</color></color>" },

                { "rp_hnt_b3_title", "Master of the Wild Trail" },
                { "rp_hnt_b3_sub", "Polearm Access & Predator Punish" },
                { "rp_hnt_b3_desc", "<color=#D8C8A8><i>Adapts to harsh weather and punishes immobilized prey.</i></color>\n\n• Hunter Melee Penalty on Polearms: <color=#80E878>Removed (0%)</color>\n• Wet Debuff Recovery Speed: <color=#80E878>x2</color>\n• Damage vs Slowed or Snared Enemies: <color=#80E878>+30%</color>" },

                { "rp_hnt_ultb_title", "FURY OF THE WILD HUNT" },
                { "rp_hnt_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_hnt_ultb_desc", "<color=#D8C8A8><i>Calls storm lightning along thrown spears and quickens every pursuit.</i></color>\n\n• <color=#FFD278>Storm Javelin</color>: Thrown spears strike a <color=#80E878>6 m</color> lightning line & Stagger\n• On Spear Hit (for 4s): <color=#80E878>+20%</color> movement speed & <color=#80E878>-25%</color> dodge stamina cost\n• Hunting Snare Upgrade: <color=#80E878>5s</color> cooldown & inflicts Bleed\n• Overhead Title: <color=#FFD278>[Huntmaster]</color>" },

                // Hunter Status Effects
                { "rp_se_dead_eye", "Dead Eye" },
                { "rp_se_dead_eye_desc", "<color=#D8C8A8><i>Focused marksman stance.</i></color>\n\n• Ranged & Spear Throw Damage: <color=#80E878>+45%</color>\n• Draw & Reload Speed: <color=#80E878>+50%</color>\n• Ammo Cost: <color=#80E878>0%</color>\n• Ignores Pierce resistance (white dmg); x2 shot hits Weak Spot (yellow x1.5)\n• Movement Speed: <color=#FF6E6E>-20%</color>\n• <color=#FFD278>Control</color>: Press [Z] to end early" },
                { "rp_se_dead_eye_up_desc", "<color=#D8C8A8><i>Awakened marksman focus.</i></color>\n\n• Ranged & Spear Throw Damage: <color=#80E878>+45%</color>\n• Draw & Reload Speed: <color=#80E878>+50%</color>\n• Ammo Cost: <color=#80E878>0%</color>\n• Ignores Pierce resistance (white dmg); x2 shot hits Weak Spot (yellow x1.5)\n• <color=#FFD278>Penetration</color>: Pierces 1st enemy hit" },
                { "rp_se_wild_hunt", "Wild Hunt Stride" },
                { "rp_se_wild_hunt_desc", "<color=#D8C8A8><i>Swiftness triggered by a spear strike.</i></color>\n\n• Movement Speed: <color=#80E878>+20%</color>\n• Dodge Stamina Cost: <color=#80E878>-25%</color>" },

                // ============================================================
                // 5. SORCERER — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_sorcerer_archon", "Archon" },
                { "rp_sub_sorcerer_necromancer", "Necromancer" },

                { "rp_src_root_title", "Archmage" },
                { "rp_src_root_sub", "Innate Sorcerer Core" },
                { "rp_src_root_desc", "<color=#D8C8A8><i>Deepens your bond with the Forsaken stones and weaves rhythmic free spells.</i></color>\n\n• Forsaken Power Duration (Party): <color=#80E878>+50%</color>\n• Forsaken Power Cooldown: <color=#80E878>-25%</color>\n• <color=#FFD278>Arcane Flow</color>: Every 5th spell cast costs <color=#80E878>0 Eitr</color>" },

                { "rp_src_a1_title", "Staff Resonance" },
                { "rp_src_a1_sub", "Amplified Magical Staves" },
                { "rp_src_a1_desc", "<color=#D8C8A8><i>Focuses raw Eitr through all elemental and arcane staves.</i></color>\n\n• Magical Staff Damage: <color=#80E878>+15%</color>\n• Projectile Velocity & Blast Radius: <color=#80E878>+20%</color>\n• Elemental Magic Skill XP: <color=#80E878>+100%</color>" },

                { "rp_src_a2_title", "Double Eitr Echo" },
                { "rp_src_a2_sub", "Overcharged Free Cast" },
                { "rp_src_a2_desc", "<color=#D8C8A8><i>Empowers the free spell triggered by Arcane Flow.</i></color>\n\n• Free-Cast Magical Damage: <color=#80E878>+40%</color>" },

                { "rp_src_a3_title", "Elemental Convergence" },
                { "rp_src_a3_sub", "Elemental Resistance Breach" },
                { "rp_src_a3_desc", "<color=#D8C8A8><i>Staff hits destabilize the target's resistance to all elements.</i></color>\n\n• Enemy Elemental Damage Taken: <color=#80E878>+20%</color> (Fire, Frost, Lightning, Poison, Spirit)\n\n<color=#B8A888>Debuff Duration: <color=#FFD278>6s</color></color>" },

                { "rp_src_ulta_title", "SUPREME ARCHON OF EITR" },
                { "rp_src_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_src_ulta_desc", "<color=#D8C8A8><i>Ascends as a conduit of boundless Eitr and arcane protection.</i></color>\n\n• Arcane Flow Frequency: Every <color=#80E878>4th</color> cast (down from 5th)\n• Eitr Regeneration: <color=#80E878>+35%</color>\n• Damage Taken (while above 50% Eitr): <color=#80E878>-15%</color>\n• Overhead Title: <color=#FFD278>[Archon]</color>" },

                { "rp_src_relic1_title", "Arcane Shield" },
                { "rp_src_relic1_hud", "Arcane Shield" },
                { "rp_src_relic1_sub", "Active Class Relic • 30s / 10 min Cooldown" },
                { "rp_src_relic1_desc", "<color=#D8C8A8><i>Replenishes Eitr and surrounds you with an absorptive mana barrier.</i></color>\n\n• Instant Eitr Restore: <color=#80E878>+100</color>\n• Incoming Damage Reduction: <color=#80E878>-30%</color>\n• <color=#FFD278>Mana Absorption</color>: Remaining 70% damage drains Eitr (<color=#80E878>1 Eitr = 2.5 damage</color>)\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_src_relic2_title", "Awakening: Enlightenment" },
                { "rp_src_relic2_sub", "Relic Awakening • Arcane Shield" },
                { "rp_src_relic2_desc", "<color=#D8C8A8><i>Turns Arcane Shield into a window of overwhelming spellcasting power.</i></color>\n\n• Magical Damage (during Arcane Shield): <color=#80E878>+35%</color>\n• Spell Eitr Cost (during Arcane Shield): <color=#80E878>-50%</color>\n\n<color=#B8A888>Duration: <color=#FFD278>30s</color>  •  Cooldown: <color=#FFD278>10 min</color></color>" },

                { "rp_src_b1_title", "Bone Legion" },
                { "rp_src_b1_sub", "+1 Skeleton Limit & Blood Economy" },
                { "rp_src_b1_desc", "<color=#D8C8A8><i>Expands your undead retinue and eases Blood Magic sacrifice.</i></color>\n\n• Max Summoned Skeletons: <color=#80E878>+1</color>\n• Blood Magic Staff Eitr & Health Costs: <color=#80E878>-20%</color>\n• Blood Magic Skill XP: <color=#80E878>+100%</color>" },

                { "rp_src_b2_title", "Blood Covenant Bonds" },
                { "rp_src_b2_sub", "Minion Might & Purification Ward" },
                { "rp_src_b2_desc", "<color=#D8C8A8><i>Reinforces summoned Skeletons and empowers the Staff of Purification.</i></color>\n\n• Summoned Skeleton Damage: <color=#80E878>+30%</color>\n• <color=#FFD278>Staff of Purification</color>: Grants <color=#80E878>+25</color> Armor to allies (<color=#80E878>-25%</color> damage taken on Skeletons)\n\n<color=#B8A888>Ward Duration: <color=#FFD278>10s</color></color>" },

                { "rp_src_b3_title", "Blood Totem Reaper" },
                { "rp_src_b3_sub", "Minion Lifesteal & Corpse Detonation" },
                { "rp_src_b3_desc", "<color=#D8C8A8><i>Siphons vitality through your undead servants even in their destruction.</i></color>\n\n• Sorcerer Healing from Skeleton Damage: <color=#80E878>15%</color>\n• <color=#FFD278>Corpse Blast</color>: Slain Skeletons explode with Poison & Spirit damage\n\n<color=#B8A888>Blast Radius: <color=#FFD278>5 m</color></color>" },

                { "rp_src_ultb_title", "LORD OF BONES & BLOOD" },
                { "rp_src_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_src_ultb_desc", "<color=#D8C8A8><i>Commands a relentless undead legion beneath an expanded Blood Totem.</i></color>\n\n• Max Summoned Skeletons: <color=#80E878>+1</color> (<color=#80E878>+2</color> total)\n• Summoned Skeleton Stats: <color=#80E878>+50%</color> Max Health & <color=#80E878>+25%</color> movement speed\n• Blood Harvest Totem Duration & Radius: <color=#80E878>+35%</color>\n• Overhead Title: <color=#FFD278>[Necromancer]</color>" },

                // Sorcerer Status Effects
                { "rp_se_arcane_shield", "Arcane Shield" },
                { "rp_se_arcane_shield_desc", "<color=#D8C8A8><i>Protective Eitr mana barrier.</i></color>\n\n• Incoming Damage Taken: <color=#80E878>-30%</color>\n• <color=#FFD278>Mana Shield</color>: 70% damage absorbed by Eitr (1 Eitr = 2.5 dmg)" },
                { "rp_se_arcane_shield_up_desc", "<color=#D8C8A8><i>Awakened barrier of arcane enlightenment.</i></color>\n\n• Incoming Damage Taken: <color=#80E878>-30%</color> (70% absorbed by Eitr)\n• Magical Damage: <color=#80E878>+35%</color>\n• Spell Eitr Cost: <color=#80E878>-50%</color>" },
                { "rp_se_coven_ward", "Coven Blood Ward" },
                { "rp_se_coven_ward_desc", "<color=#D8C8A8><i>Protective blessing from the Staff of Purification.</i></color>\n\n• Total Armor: <color=#80E878>+25</color>" },

                // ============================================================
                // 6. BEGGAR — UNIFIED RPG EVOLUTION & BUFF STANDARD (EN)
                // ============================================================
                { "rp_sub_beggar_chosen", "Chosen" },
                { "rp_sub_beggar_relicking", "Relic King" },
                { "rp_beg_branch_a", "Branch A: Wandering Sage" },
                { "rp_beg_branch_relic", "Class Relic Spine" },
                { "rp_beg_branch_b", "Branch B: Relic Seeker" },

                { "rp_beg_root_title", "Iron Stomach" },
                { "rp_beg_root_sub", "Nomad Survival Core" },
                { "rp_beg_root_desc", "<color=#D8C8A8><i>Extracts maximum nourishment from humble rations on the open road.</i></color>\n\n• Health, Stamina & Eitr from Food: <color=#80E878>+15%</color>\n• Food Duration: <color=#80E878>+30%</color>\n• <color=#FF6E6E>Ineptitude</color>: -75% Skill XP penalty remains until Talent Awakening" },

                { "rp_beg_a1_title", "Campfire Stew" },
                { "rp_beg_a1_sub", "Non-Decaying Food & Swift Meads" },
                { "rp_beg_a1_desc", "<color=#D8C8A8><i>Keeps meals hearty to the last bite and speeds up potion recovery.</i></color>\n\n• <color=#FFD278>Full Nourishment</color>: Active foods keep <color=#80E878>100%</color> stats without decaying over time\n• Mead & Potion Cooldowns: <color=#80E878>-25%</color>" },

                { "rp_beg_a2_title", "Feast of Three Essences" },
                { "rp_beg_a2_sub", "+30% Food Stats & Tri-Essence Power" },
                { "rp_beg_a2_desc", "<color=#D8C8A8><i>Harmonizes body, breath, and Eitr when all three pools are fed.</i></color>\n\n• Iron Stomach Food Stat Bonus: <color=#80E878>+30%</color> (up from +15%)\n• All Damage Dealt (while fed with Health, Stamina & Eitr > 0): <color=#80E878>+15%</color>" },

                { "rp_beg_a3_title", "Talent Awakening" },
                { "rp_beg_a3_sub", "Shatter the Ineptitude Curse" },
                { "rp_beg_a3_desc", "<color=#D8C8A8><i>Hardship unlocks dormant mastery and preserves hard-won experience.</i></color>\n\n• Ineptitude Skill XP Penalty (-75%): <color=#80E878>Completely Removed</color>\n• All Combat Weapon Skill XP: <color=#80E878>+100%</color>\n• Skill Level Loss on Death: <color=#80E878>-50%</color>" },

                { "rp_beg_ulta_title", "NAMELESS CHOSEN" },
                { "rp_beg_ulta_sub", "Ultimate Evolution • Branch A" },
                { "rp_beg_ulta_desc", "<color=#D8C8A8><i>Rises from humble outcast to an unbreakable legend of the Tenth World.</i></color>\n\n• All Damage Dealt: <color=#80E878>+12%</color>\n• Incoming Damage Taken: <color=#80E878>-12%</color>\n• Iron Stomach Food Stat Bonus: <color=#80E878>+45%</color> (up from +30%)\n• Overhead Title: <color=#FFD278>[Chosen]</color>" },

                { "rp_beg_relic1_title", "Short Rest" },
                { "rp_beg_relic1_hud", "Short Rest" },
                { "rp_beg_relic1_sub", "Active Class Relic • 10 min Cooldown" },
                { "rp_beg_relic1_desc", "<color=#D8C8A8><i>Kindles a restorative camp respite for yourself and nearby allies.</i></color>\n\n• Instant Restore (Allies): <color=#80E878>+50%</color> Max Health, Stamina & Eitr\n• <color=#FFD278>Rested Buff</color>: Grants <color=#80E878>8 min</color> of Rested (never shortens longer duration)\n\n<color=#B8A888>Cooldown: <color=#FFD278>10 min</color>  •  Radius: <color=#FFD278>12 m</color></color>" },

                { "rp_beg_relic2_title", "Awakening: Long Rest" },
                { "rp_beg_relic2_sub", "Relic Awakening • Short Rest" },
                { "rp_beg_relic2_desc", "<color=#D8C8A8><i>Transforms your camp respite into a full sanctuary restoration.</i></color>\n\n• Instant Restore (Allies): <color=#80E878>+100%</color> Max Health, Stamina & Eitr\n• <color=#FFD278>Rested Buff</color>: Grants <color=#80E878>20 min</color> of Rested (never shortens longer duration)\n\n<color=#B8A888>Cooldown: <color=#FFD278>10 min</color>  •  Radius: <color=#FFD278>12 m</color></color>" },

                { "rp_beg_b1_title", "Treasure Instinct" },
                { "rp_beg_b1_sub", "+75 Carry Weight & Gear Longevity" },
                { "rp_beg_b1_desc", "<color=#D8C8A8><i>Hauled burdens feel lighter and well-kept gear endures longer battles.</i></color>\n\n• Carry Weight: <color=#80E878>+75</color> (+175 total)\n• Weapon, Tool, Shield & Armor Durability Loss: <color=#80E878>-35%</color>" },

                { "rp_beg_b2_title", "Fortune's Favorite" },
                { "rp_beg_b2_sub", "Champion Spoils & Soul Cauldron Yield" },
                { "rp_beg_b2_desc", "<color=#D8C8A8><i>Fortune smiles upon every Champion hunt and Soul Cauldron extraction.</i></color>\n\n• Champion Coin Drops & Blessed Idol Chance: <color=#80E878>+35%</color>\n• Soul Cauldron Mob Trophy Return: <color=#80E878>75%</color> (up from 50%)\n• Soul Cauldron Boss Trophy Return Chance: <color=#80E878>50%</color> (up from 25%)\n• Hazardor's Shop Prices (Dvergr Casino): <color=#80E878>-15%</color>" },

                { "rp_beg_b3_title", "Gold Rush" },
                { "rp_beg_b3_sub", "Combat Might from Carried Gold" },
                { "rp_beg_b3_desc", "<color=#D8C8A8><i>Turns every pouch of carried Coins into tangible battle strength.</i></color>\n\n• Per 100 Coins in Inventory: <color=#80E878>+2%</color> all damage & <color=#80E878>+2</color> Armor\n• Maximum Bonus (at 1,000 Coins): <color=#80E878>+20%</color> all damage & <color=#80E878>+20</color> Armor" },

                { "rp_beg_ultb_title", "RELIC KING" },
                { "rp_beg_ultb_sub", "Ultimate Evolution • Branch B" },
                { "rp_beg_ultb_desc", "<color=#D8C8A8><i>Unlocks the true resonance of Boss Soul enchantments and sacred Idols.</i></color>\n\n• Boss Soul Weapon Enchantment Damage: <color=#80E878>+25%</color>\n• Chance Not to Consume Idols on Upgrade: <color=#80E878>35%</color> (Blessed, Destruction & Workbench Idols)\n• Overhead Title: <color=#FFD278>[Relic King]</color>" },

                { "rp_se_short_rest", "Short Rest" },
                { "rp_se_long_rest", "Long Rest" },
                { "rp_msg_short_rest_cast", "Short Rest: 8 min Rested & +50% Vitals (12 m)" },
                { "rp_msg_long_rest_cast", "Long Rest: 20 min Rested & +100% Vitals (12 m)" },
                { "rp_msg_rest_received", "{0} granted Rest: +{1} min Rested & Vitals restored" },
                { "rp_msg_idol_saved", "Relic King: Idol preserved" },
                { "rp_se_ineptitude_awakened", "Talent Awakened" }
            });

            string langRu = "Russian";
            loc.AddTranslation(ref langRu, new Dictionary<string, string>
            {
                // Названия классов
                { "rp_class_none", "Без класса" },
                { "rp_class_warrior", "Воин" },
                { "rp_class_knight", "Рыцарь" },
                { "rp_class_thief", "Вор" },
                { "rp_class_hunter", "Охотник" },
                { "rp_class_sorcerer", "Колдун" },
                { "rp_class_beggar", "Нищий" },

                // Подзаголовки ролей
                { "rp_role_warrior", "Яростный боец ближнего боя" },
                { "rp_role_knight", "Несокрушимый латный танк" },
                { "rp_role_thief", "Мастер теней и ударов в спину" },
                { "rp_role_hunter", "Стремительный стрелок" },
                { "rp_role_sorcerer", "Адепт тайного Эйтра" },
                { "rp_role_beggar", "Выносливый бродяга-универсал" },

                // Лор классов
                { "rp_lore_warrior", "Закалён в бесчисленных схватках лицом к лицу. Сокрушает врагов любым оружием ближнего боя, презирая луки и колдовство." },
                { "rp_lore_knight", "Непоколебимый защитник, закованный в броню с головы до пят. Полный доспех делает его стеной стали ценой скорости и ловкости." },
                { "rp_lore_thief", "Разит беззвучно из тени и заходит за спину врага. Смертоносен с клинками, но плохо держит прямой удар и блок щитом." },
                { "rp_lore_hunter", "Виртуоз тетивы, арбалетного болта и метательного копья. Смертельно опасен на дистанции, но уязвим в тяжёлой рубке." },
                { "rp_lore_sorcerer", "От рождения наделён источником Эйтра в хрупком теле. Черпает древнюю мощь жертвенных камней Павших и повелевает посохами в обмен на физическую силу." },
                { "rp_lore_beggar", "За душой ни гроша, зато широкая спина и крупицы чужих ремёсел. Уносит огромные грузы, но медленнее постигает науки." },

                // Пассивные навыки всех 6 классов
                { "rp_se_braveheart", "Храброе сердце" },
                { "rp_se_braveheart_lore", "На грани гибели кровь закипает яростью — каждый удар становится сокрушительнее." },
                { "rp_se_unwavering", "Непоколебимость" },
                { "rp_se_unwavering_lore", "Несокрушимая стойка латника: броня крепчает, а щит становится продолжением руки." },
                { "rp_se_shadow_ascension", "Восхождение в тени" },
                { "rp_se_shadow_ascension_lore", "Растворяясь во мраке, наносит смертоносный удар ничего не подозревающей жертве." },
                { "rp_se_falcon_eye", "Соколиная сноровка" },
                { "rp_se_falcon_eye_lore", "Отточенные движения рук молниеносно натягивают тетиву и взводят арбалет." },
                { "rp_se_archmage", "Архимаг" },
                { "rp_se_archmage_lore", "Духовная связь с камнями Павших продлевает их благословение и ускоряет пробуждение древней силы." },
                { "rp_se_ineptitude", "Бездарность" },
                { "rp_se_ineptitude_lore", "Отсутствие школы и дисциплины замедляет освоение любых навыков." },

                // Свиток Хильдир
                { "item_rp_rebirth_scroll", "Свиток Перерождения" },
                { "item_rp_rebirth_scroll_desc", "Древний пергамент с золотой печатью Хильдир. Используйте из инвентаря (ПКМ), чтобы отречься от прежнего пути и выбрать новый класс." },
                { "msg_rp_class_chosen", "Путь избран: {0}" },
                { "msg_rp_rebirth_used", "Печать Хильдир сгорает в пламени — ваша судьба переписана!" },

                // Заголовки разделов и кнопки UI
                { "rp_ui_title_initial", "ВЫБЕРИТЕ СВОЮ СУДЬБУ" },
                { "rp_ui_subtitle_initial", "Выберите постоянный ролевой класс персонажа. В будущем сменить его можно только у Хильдир за 1000 золота." },
                { "rp_ui_title_respec", "СВИТОК ПЕРЕРОЖДЕНИЯ" },
                { "rp_ui_subtitle_respec", "Выберите новый ролевой класс. Свиток Перерождения исчезнет только после подтверждения выбора." },
                { "rp_ui_bonuses", "Преимущества" },
                { "rp_ui_passive", "Пассивный навык" },
                { "rp_ui_debuffs", "Недостатки" },
                { "rp_ui_confirm", "Принять путь" },
                { "rp_ui_cancel", "Отмена" },
                { "rp_ui_current", "Текущий" },
                { "rp_hud_passive_section", "Характеристики класса" },

                // Единый строгий стандарт терминов (одинаково во всех карточках и подсказках!)
                { "rp_stat_base_hp", "Базовое здоровье" },
                { "rp_stat_base_stamina", "Базовая выносливость" },
                { "rp_stat_base_eitr", "Базовый Эйтр" },
                { "rp_stat_eitr_regen", "Восстановление Эйтра" },
                { "rp_stat_heavy_armor_eitr", "Восстановление Эйтра (в тяжёлой броне)" },
                { "rp_stat_carry_weight", "Переносимый вес" },
                { "rp_stat_move_speed", "Скорость передвижения" },
                { "rp_stat_shield_move_speed", "Скорость передвижения (со щитом)" },
                { "rp_stat_dodge_stam", "Расход выносливости на перекат" },
                { "rp_stat_sneak_stam", "Расход выносливости в скрытности" },
                { "rp_stat_sneak", "Навык скрытности" },
                { "rp_stat_base_armor", "Базовая броня" },
                { "rp_stat_total_armor", "Общая броня" },
                { "rp_stat_full_set_armor", "Общая броня (при поднятом щите)" },
                { "rp_stat_block_power", "Сила блока" },
                { "rp_stat_shield_block", "Сила блока (со щитом)" },
                { "rp_stat_parried_dmg", "Урон по запарированным целям" },
                { "rp_stat_melee_dmg", "Урон оружием ближнего боя" },
                { "rp_stat_full_hp_enemy_dmg", "Урон по врагам с полным здоровьем" },
                { "rp_stat_heavy_melee_dmg", "Урон ближнего боя (кроме ножей и копий)" },
                { "rp_stat_knife_dmg", "Урон ножами" },
                { "rp_stat_back_dmg", "Урон в спину в бою" },
                { "rp_stat_stealth_mult", "Множитель внезапной атаки" },
                { "rp_stat_night_dmg", "Весь урон (ночью)" },
                { "rp_stat_ranged_dmg", "Урон луками и арбалетами" },
                { "rp_stat_ranged_spear_dmg", "Урон луками, арбалетами и копьями" },
                { "rp_stat_ranged_speed", "Скорость лука и арбалета" },
                { "rp_stat_bow_draw_stam", "Расход выносливости на натяжение тетивы" },
                { "rp_stat_hunter_combo", "Серия из {0} попаданий подряд" },
                { "rp_stat_hunter_combo_val", "след. выстрел x{0} урона" },
                { "rp_stat_magic_dmg", "Урон магическим оружием" },
                { "rp_stat_status_dmg", "Урон статусом" },
                { "rp_stat_gp_duration", "Длительность Силы Павших (на всех)" },
                { "rp_stat_gp_duration_val", "+{0}% ({1} мин.)" },
                { "rp_stat_gp_cooldown", "Перезарядка Силы Павших" },
                { "rp_stat_gp_cooldown_val", "-{0}% ({1} мин.)" },
                { "rp_stat_phys_dmg", "Урон физическим оружием" },
                { "rp_stat_low_hp_dmg", "Весь урон (при здоровье игрока ниже {0}%)" },
                { "rp_stat_warrior_onslaught", "Кровавый натиск" },
                { "rp_stat_warrior_onslaught_val", "+{0}% скорости атаки и +{1}% вампиризма за удар на {2} сек. (до +{3}% / {4}%)" },
                { "rp_stat_knight_bulwark", "Стальной заслон" },
                { "rp_stat_knight_bulwark_val", "+{0}% к общей броне при поднятом щите" },
                { "rp_stat_thief_night_veil", "Покров ночи" },
                { "rp_stat_thief_night_veil_val", "+{0}% весь урон, -{1}% расход выносливости и +{2}% скорость бега ночью" },
                { "rp_stat_sorcerer_echo", "Поток магии" },
                { "rp_stat_sorcerer_echo_val", "каждый {0}-й каст бесплатный по Эйтру" },
                { "rp_stat_beggar_stomach", "Лужёный желудок" },
                { "rp_stat_beggar_stomach_val", "+{0}% здоровья, выносливости и Эйтра от еды, +{1}% длительности" },
                { "rp_stat_all_dmg", "Весь наносимый урон" },
                { "rp_stat_skill_xp", "Получаемый опыт навыков" },
                { "rp_stat_weapon_skill_xp", "Опыт навыков боевого оружия" },

                // Эволюция Классов и UI Древа
                { "rp_ui_skill_tree_btn", "Древо умений" },
                { "rp_tree_hover_tooltip", "Древо умения" },
                { "rp_tree_btn_label", "ДРЕВО КЛАССА" },
                { "rp_tree_title", "ЭВОЛЮЦИЯ КЛАССА — {0}" },
                { "rp_tree_points_fmt", "Очки эволюции: {0} / {1}" },
                { "rp_tree_preview_mode", "Режим предпросмотра" },
                { "rp_tree_respec_btn", "Сбросить ветку ({0} монет)" },
                { "rp_tree_respec_free_btn", "Сбросить ветку (Бесплатно)" },
                { "rp_tree_close_btn", "Закрыть [Esc]" },
                { "rp_tree_back_btn", "Назад к выбору [Esc]" },
                { "rp_tree_learn_btn", "Изучить узел (1 очко)" },
                { "rp_tree_learned_badge", "ИЗУЧЕНО" },
                { "rp_tree_root_badge", "ПАССИВНЫЙ НАВЫК" },
                { "rp_tree_locked_req", "Сначала откройте предыдущий узел по ветке" },
                { "rp_tree_locked_excl", "Заблокировано: уже выбран другой Ультимейт" },
                { "rp_tree_locked_nopts", "Недостаточно очков эволюции" },
                { "rp_tree_wip_notice", "Все 6 древ эволюции (Воин, Рыцарь, Вор, Охотник, Колдун, Нищий) полностью доступны!" },
                { "rp_knight_root_desc", "+15 к базовой броне, +10% к скорости передвижения со щитом и стойка «Стальной заслон» (+25% к общей броне при поднятом щите)." },
                { "rp_thief_root_desc", "+20 к скрытности, +50% к множителю внезапной атаки и «Покров ночи» (+25% весь урон, -25% расход выносливости и +10% скорость бега ночью)." },
                { "rp_hunter_root_desc", "+15% скорости натяжения лука и перезарядки арбалета, +5% скорости бега, +50% из скрытности, а каждый 4-й выстрел подряд наносит x2 урона." },
                { "rp_sorcerer_root_desc", "+50% длительности Силы Павших для группы, -25% перезарядки Силы Павших и «Поток магии» (каждый 5-й каст стоит 0 Эйтра)." },
                { "rp_beggar_root_desc", "+15% здоровья, выносливости и Эйтра от любой съеденной еды и +30% к её длительности." },
                { "rp_tree_msg_respec_ok", "Таланты древа сброшены! Очки возвращены." },
                { "rp_tree_msg_no_coins", "Нужно {0} монет для сброса ветки!" },
                { "rp_tree_msg_unlocked", "Изучен талант: {0}" },
                { "rp_tree_tier0", "Тир 0 • Истоки" },
                { "rp_tree_tier1", "Тир I • Развилка" },
                { "rp_tree_tier2", "Тир II • Реликвия" },
                { "rp_tree_tier3", "Тир III • Мастерство" },
                { "rp_tree_tier4", "Тир IV • Апофеоз" },
                { "rp_tree_kind_root", "Ядро класса" },
                { "rp_tree_kind_passive", "Пассивка ветки" },
                { "rp_tree_kind_relic", "Реликвия [{0}]" },
                { "rp_tree_kind_relic_up", "Пробуждение Реликвии" },
                { "rp_tree_kind_ult", "Высшая Эволюция" },
                { "rp_hud_relic_ready", "Готово" },

                // Прогрессия уровня класса и сдача трофеев
                { "rp_prog_hotbar_fmt", "Ур. {0} • {1} / {2}" },
                { "rp_prog_hotbar_ready", "ПРОРЫВ ГОТОВ [{0}]" },
                { "rp_prog_tree_filling", "Ур. {0}/{1} • {2}/{3} XP • {4} ({5})" },
                { "rp_prog_tree_btn_ready", "<color=#FFE680>★ ПРОРЫВ ДО УР. {0}: сдать «{1}» ({2}/1) ★</color>" },
                { "rp_prog_tree_need_trophy", "<color=#FFD078>100% XP — для Ур. {0} нужен: {1} (0/1)</color>" },
                { "rp_prog_tree_max", "<color=#FFE078>Уровень класса: {0} / {0} (МАКСИМУМ)</color>" },
                { "rp_prog_msg_ready_breakthrough", "Накоплено 100% опыта! Сдайте «{1}» в Древе [{2}] для Ур. {0}" },
                { "rp_prog_msg_missing_trophy", "Для прорыва уровня требуется: {0} (1 шт.)" },
                { "rp_prog_msg_level_up", "Возвышение класса: Уровень {0} (+1 очко эволюции)" },

                // ============================================================
                // 1. ВОИН — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_warrior_berserker", "Берсерк" },
                { "rp_sub_warrior_titan", "Титан" },
                { "rp_war_branch_a", "Ветка А: Берсерк Ярости" },
                { "rp_war_branch_relic", "Ось Реликвии Класса" },
                { "rp_war_branch_b", "Ветка Б: Крушитель Титанов" },

                { "rp_war_root_title", "Храброе сердце" },
                { "rp_war_root_sub", "Врождённое ядро Воина" },
                { "rp_war_root_desc", "<color=#D8C8A8><i>Пробуждает ярость в тяжёлом бою и разгоняет натиск с каждым ударом.</i></color>\n\n• Весь урон (при здоровье ниже 50%): <color=#80E878>+20%</color>\n• Скорость передвижения: <color=#80E878>+5%</color>\n• <color=#FFD278>Кровавый натиск</color>: <color=#80E878>+4%</color> скорости атаки и <color=#80E878>+2.5%</color> вампиризма за удар (до 5 зарядов)\n\n<color=#B8A888>Длительность зарядов: <color=#FFD278>5 сек.</color></color>" },

                { "rp_war_a1_title", "Вихрь Парных Клинков" },
                { "rp_war_a1_sub", "Парное оружие и бой без щита" },
                { "rp_war_a1_desc", "<color=#D8C8A8><i>Усиливает агрессивный напор парным оружием или со свободной левой рукой.</i></color>\n\n• Максимум зарядов «Кровавого натиска»: <color=#80E878>7</color> (до <color=#80E878>+28%</color> скорости атаки и <color=#80E878>+17.5%</color> вампиризма)\n• Расход выносливости на атаку (парное или одноручное без щита): <color=#80E878>-15%</color>\n• Прокачка навыков оружия (парное или одноручное без щита): <color=#80E878>+100%</color>" },

                { "rp_war_a2_title", "Жажда Раненого Зверя" },
                { "rp_war_a2_sub", "Раннее пробуждение и защита от замедления" },
                { "rp_war_a2_desc", "<color=#D8C8A8><i>Позволяет раньше входить в боевое исступление и игнорировать сковывающие эффекты.</i></color>\n\n• Порог здоровья для «Храброго сердца»: <color=#80E878>65%</color> (вместо 50%)\n• <color=#FFD278>Неудержимый шаг</color>: иммунитет к замедлению от холода, мороза, смолы и миазмов при здоровье не выше 65%" },

                { "rp_war_a3_title", "Рваные Артерии" },
                { "rp_war_a3_sub", "Кровотечение и усиление вампиризма" },
                { "rp_war_a3_desc", "<color=#D8C8A8><i>Серии ударов ближнего боя вскрывают раны и усиливают поглощение жизни.</i></color>\n\n• <color=#FFD278>Каждый 4-й удар</color>: накладывает кровотечение на <color=#80E878>30%</color> от физического урона удара\n• Вампиризм «Кровавого натиска» (по кровоточащим целям): <color=#80E878>+50%</color>\n\n<color=#B8A888>Длительность кровотечения: <color=#FFD278>4 сек.</color></color>" },

                { "rp_war_ulta_title", "БЕССМЕРТНЫЙ БЕРСЕРК" },
                { "rp_war_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_war_ulta_desc", "<color=#D8C8A8><i>Отрицает смертельный удар и вводит воина в неистовое бессмертие.</i></color>\n\n• <color=#FFD278>Бессмертная ярость</color>: смертельный урон оставляет <color=#80E878>1 ед. здоровья</color> и не даёт погибнуть\n• Скорость атаки (во время эффекта): <color=#80E878>+35%</color>\n• Множитель вампиризма (во время эффекта): <color=#80E878>x2</color>\n• <color=#FFD278>Стойкость</color>: полный иммунитет к пошатыванию и отбрасыванию\n• Титул персонажа: <color=#FFD278>[Берсерк]</color>\n\n<color=#B8A888>Длительность: <color=#FFD278>4 сек.</color>  •  Перезарядка: <color=#FFD278>180 сек.</color></color>" },

                { "rp_war_relic1_title", "Ярость Берсерка" },
                { "rp_war_relic1_hud", "Ярость Берсерка" },
                { "rp_war_relic1_sub", "Классовая Реликвия • 30 сек. / Перезарядка 10 мин." },
                { "rp_war_relic1_desc", "<color=#D8C8A8><i>Жертвует защитой ради сокрушительной мощи в ближнем бою.</i></color>\n\n• Физический урон в ближнем бою: <color=#80E878>+100%</color> (x2)\n• Скорость атаки в ближнем бою: <color=#80E878>+25%</color>\n• <color=#FFD278>Мгновенный напор</color>: сразу даёт максимум зарядов «Кровавого натиска»\n• Общая броня: <color=#FF6E6E>-30%</color>\n• <color=#FFD278>Управление</color>: повторное нажатие [Z] завершает стойку досрочно\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_war_relic2_title", "Пробуждение: Жажда Крови" },
                { "rp_war_relic2_sub", "Пробуждение Реликвии • Ярость Берсерка" },
                { "rp_war_relic2_desc", "<color=#D8C8A8><i>Наделяет «Ярость Берсерка» вампиризмом и несокрушимым равновесием.</i></color>\n\n• Вампиризм в ближнем бою (во время эффекта): <color=#80E878>+15%</color>\n• <color=#FFD278>Железная стойкость</color>: полный иммунитет к пошатыванию на всё время действия\n• Общая броня: <color=#FF6E6E>-30%</color> (штраф сохраняется)\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_war_b1_title", "Тяжесть Стали" },
                { "rp_war_b1_sub", "Мастерство тяжёлых двуручников" },
                { "rp_war_b1_desc", "<color=#D8C8A8><i>Усиливает двуручные мечи, секиры, алебарды и кувалды (кроме парного оружия).</i></color>\n\n• Урон по шкале пошатывания: <color=#80E878>+25%</color>\n• Игнорирование физического сопротивления врага: <color=#80E878>15%</color>\n• Прокачка навыков тяжёлого двуручного оружия: <color=#80E878>+100%</color>" },

                { "rp_war_b2_title", "Раскалывающий Замах" },
                { "rp_war_b2_sub", "Непрерываемый замах и раскол земли" },
                { "rp_war_b2_desc", "<color=#D8C8A8><i>Срабатывает при особой атаке тяжёлым двуручником или ударе кувалдой.</i></color>\n\n• <color=#FFD278>Непрерываемость</color>: вражеские удары не сбивают анимацию замаха\n• Урон волны раскола земли: <color=#80E878>50%</color> от урона оружия\n\n<color=#B8A888>Дальность волны: <color=#FFD278>4.5 м</color></color>" },

                { "rp_war_b3_title", "Палач Чемпионов" },
                { "rp_war_b3_sub", "Добивание раненых и казнь ошеломлённых" },
                { "rp_war_b3_desc", "<color=#D8C8A8><i>Позволяет сокрушать ослабленных противников и врагов в пошатывании.</i></color>\n\n• Урон по врагам со здоровьем ниже 30%: <color=#80E878>+25%</color>\n• Урон по ошеломлённым врагам и Чемпионам: <color=#80E878>+35%</color>" },

                { "rp_war_ultb_title", "ТИТАН РАГНАРЁКА" },
                { "rp_war_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_war_ultb_desc", "<color=#D8C8A8><i>Освобождает поступь с тяжёлым оружием и закаляет плоть после каждого обрушения.</i></color>\n\n• Штраф скорости передвижения от двуручного оружия: <color=#80E878>Снят (0%)</color>\n• <color=#FFD278>Панцирь Титана</color> (при особой атаке или ударе кувалдой): <color=#80E878>-25%</color> получаемого урона\n• Титул персонажа: <color=#FFD278>[Титан]</color>\n\n<color=#B8A888>Длительность «Панциря Титана»: <color=#FFD278>3 сек.</color></color>" },

                // Статус-эффекты Воина
                { "rp_se_battle_horn", "Ярость Берсерка" },
                { "rp_se_battle_horn_desc", "<color=#D8C8A8><i>Неистовая боевая стойка ближнего боя.</i></color>\n\n• Физический урон в ближнем бою: <color=#80E878>+100%</color>\n• Скорость атаки: <color=#80E878>+25%</color>\n• Общая броня: <color=#FF6E6E>-30%</color>\n• <color=#FFD278>Управление</color>: повторное [Z] завершает стойку" },
                { "rp_se_battle_horn_up_desc", "<color=#D8C8A8><i>Пробуждённая кровожадная ярость.</i></color>\n\n• Физический урон в ближнем бою: <color=#80E878>+100%</color>\n• Скорость атаки: <color=#80E878>+25%</color>\n• Вампиризм в ближнем бою: <color=#80E878>+15%</color>\n• <color=#FFD278>Стойкость</color>: иммунитет к пошатыванию\n• Общая броня: <color=#FF6E6E>-30%</color>" },
                { "rp_se_immortal_rage", "Бессмертная Ярость" },
                { "rp_se_immortal_rage_desc", "<color=#D8C8A8><i>Отрицание гибели на грани смерти.</i></color>\n\n• <color=#FFD278>Бессмертие</color>: здоровье не опускается ниже 1 ед.\n• Скорость атаки: <color=#80E878>+35%</color>\n• Множитель вампиризма: <color=#80E878>x2</color>\n• <color=#FFD278>Стойкость</color>: иммунитет к пошатыванию и отбрасыванию" },
                { "rp_se_immortal_cd", "Утомление Бессмертия" },
                { "rp_se_immortal_cd_desc", "<color=#D8C8A8><i>Организм восстанавливается после спасения от гибели.</i></color>\n\n• <color=#FF6E6E>Способность «Бессмертный Берсерк» перезаряжается</color>" },
                { "rp_se_titan_shell", "Панцирь Титана" },
                { "rp_se_titan_shell_desc", "<color=#D8C8A8><i>Каменная закалка после тяжёлого удара.</i></color>\n\n• Весь получаемый урон: <color=#80E878>-25%</color>" },
                { "rp_msg_immortal_proc", "Бессмертный Берсерк активирован" },
                { "rp_msg_battle_horn", "Ярость Берсерка" },

                // ============================================================
                // 2. РЫЦАРЬ — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_knight_colossus", "Колосс" },
                { "rp_sub_knight_paladin", "Паладин" },

                { "rp_knt_root_title", "Непоколебимость" },
                { "rp_knt_root_sub", "Врождённое ядро Рыцаря" },
                { "rp_knt_root_desc", "<color=#D8C8A8><i>Несокрушимая стойка защитника со щитом и тяжёлым доспехом.</i></color>\n\n• Базовая броня: <color=#80E878>+15</color>\n• Скорость передвижения (со щитом): <color=#80E878>+10%</color>\n• <color=#FFD278>Стальной заслон</color>: <color=#80E878>+25%</color> к общей броне при поднятом щите\n• <color=#FFD278>Бастион</color>: право блокировать и парировать удары Чемпионов" },

                { "rp_knt_a1_title", "Живая Крепость" },
                { "rp_knt_a1_sub", "Экономия блока и рикошет снарядов" },
                { "rp_knt_a1_desc", "<color=#D8C8A8><i>Укрепляет глухую оборону и обращает обстрел против стрелков.</i></color>\n\n• Расход выносливости на блок щитом: <color=#80E878>-25%</color>\n• Отражение урона заблокированных стрел и снарядов: <color=#80E878>50%</color>\n• Прокачка навыков «Блокирование» и «Дубины»: <color=#80E878>+100%</color>" },

                { "rp_knt_a2_title", "Плечом к Плечу" },
                { "rp_knt_a2_sub", "Защитная аура отряда и щит от стихий" },
                { "rp_knt_a2_desc", "<color=#D8C8A8><i>Действует непрерывно, пока Рыцарь держит щит поднятым.</i></color>\n\n• Общая броня союзников рядом: <color=#80E878>+15%</color>\n• Получаемый Рыцарем стихийный урон: <color=#80E878>-15%</color>\n\n<color=#B8A888>Радиус ауры: <color=#FFD278>8 м</color></color>" },

                { "rp_knt_a3_title", "Сокрушительный Отпор" },
                { "rp_knt_a3_sub", "Заряжаемая ударная волна щитом" },
                { "rp_knt_a3_desc", "<color=#D8C8A8><i>Накапливает кинетическую мощь за каждые 3 заблокированных удара.</i></color>\n\n• <color=#FFD278>Каждый 3-й блок</color>: следующий удар выпускает дробящую волну и вызывает пошатывание\n• Урон ударной волны: <color=#80E878>60%</color> от общей брони\n\n<color=#B8A888>Дальность волны: <color=#FFD278>4.5 м</color></color>" },

                { "rp_knt_ulta_title", "НЕСОКРУШИМЫЙ КОЛОСС" },
                { "rp_knt_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_knt_ulta_desc", "<color=#D8C8A8><i>Превращает ростовые щиты в абсолютную преграду от любого натиска.</i></color>\n\n• <color=#FFD278>Парирование башенным щитом</color>: доступно идеальное парирование (множитель <color=#80E878>1.5x</color>)\n• <color=#FFD278>Стена стали</color>: при поднятом щите полный иммунитет к отбрасыванию и Боевым Травмам\n• Титул персонажа: <color=#FFD278>[Колосс]</color>" },

                { "rp_knt_relic1_title", "Абсолютная Защита" },
                { "rp_knt_relic1_hud", "Абс. Защита" },
                { "rp_knt_relic1_sub", "Классовая Реликвия • 30 сек. / Перезарядка 10 мин." },
                { "rp_knt_relic1_desc", "<color=#D8C8A8><i>Обращает Рыцаря в неподвижный бастион, притягивающий гнев врагов.</i></color>\n\n• Мгновенное восстановление: <color=#80E878>+100</color> здоровья и <color=#80E878>+100</color> выносливости\n• Общая броня: <color=#80E878>+200%</color> (x3)\n• <color=#FFD278>Вызов</color>: провокация врагов и Чемпионов; иммунитет к отбрасыванию\n• <color=#FF6E6E>Ограничение</color>: нельзя двигаться, прыгать и совершать перекат (повторное [Z] завершает стойку)\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color>  •  Радиус: <color=#FFD278>12 м</color></color>" },

                { "rp_knt_relic2_title", "Пробуждение: Шагающий Бастион" },
                { "rp_knt_relic2_sub", "Пробуждение Реликвии • Абсолютная Защита" },
                { "rp_knt_relic2_desc", "<color=#D8C8A8><i>Позволяет вести наступление под защитой несокрушимой стойки.</i></color>\n\n• <color=#FFD278>Поступь бастиона</color>: разрешает передвижение во время «Абсолютной Защиты»\n• Скорость передвижения (во время эффекта): <color=#FF6E6E>-50%</color>\n• <color=#FF6E6E>Ограничение</color>: прыжок и перекат остаются недоступны\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_knt_b1_title", "Благословенная Рипоста" },
                { "rp_knt_b1_sub", "Восстановление от парирования и контрудар" },
                { "rp_knt_b1_desc", "<color=#D8C8A8><i>Вознаграждает точное парирование приливом сил и сокрушительным ответом.</i></color>\n\n• Восстановление за идеальное парирование: <color=#80E878>+12</color> здоровья и <color=#80E878>+15</color> выносливости\n• Урон по запарированным и ошеломлённым целям: <color=#80E878>+45%</color> (вместо +30%)\n• Прокачка навыков «Мечи», «Топоры» и «Блокирование»: <color=#80E878>+100%</color>" },

                { "rp_knt_b2_title", "Очищающая Сталь" },
                { "rp_knt_b2_sub", "Урон оружия от показателя брони" },
                { "rp_knt_b2_desc", "<color=#D8C8A8><i>Вкладывает тяжесть доспехов в каждый удар оружием при экипированном щите.</i></color>\n\n• Дополнительный физический урон (со щитом): <color=#80E878>+20%</color> от брони экипировки\n• Дополнительный урон Духом по нежити: <color=#80E878>+15%</color> от брони экипировки" },

                { "rp_knt_b3_title", "Закалённый в Ранах" },
                { "rp_knt_b3_sub", "Очищение недугов и травм парированием" },
                { "rp_knt_b3_desc", "<color=#D8C8A8><i>Сбрасывает вредоносные чары и ранения при выверенной защите.</i></color>\n\n• <color=#FFD278>При идеальном парировании</color>: снимает <color=#80E878>1</color> стихийный недуг (огонь, яд, холод, смолу)\n• Оставшаяся длительность Боевых Травм (при парировании): <color=#80E878>-50%</color>" },

                { "rp_knt_ultb_title", "ПАЛАДИН ПЕПЛА И СВЕТА" },
                { "rp_knt_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_knt_ultb_desc", "<color=#D8C8A8><i>Идеальное парирование высвобождает вспышку света, исцеляющую отряд и карающую врагов.</i></color>\n\n• Исцеление союзников при парировании: <color=#80E878>8%</color> от макс. здоровья\n• Урон вспышки света по врагам: <color=#80E878>50%</color> от брони экипировки (+ожог Духом по нежити)\n• Титул персонажа: <color=#FFD278>[Паладин]</color>\n\n<color=#B8A888>Перезарядка: <color=#FFD278>2 сек.</color>  •  Радиус: <color=#FFD278>8 м</color></color>" },

                // Статус-эффекты Рыцаря
                { "rp_se_ult_defense", "Абсолютная Защита" },
                { "rp_se_ult_defense_desc", "<color=#D8C8A8><i>Несокрушимая защитная стойка.</i></color>\n\n• Общая броня: <color=#80E878>+200%</color>\n• <color=#FFD278>Стойкость</color>: иммунитет к отбрасыванию\n• <color=#FFD278>Управление</color>: повторное [Z] завершает стойку" },
                { "rp_se_knight_aura", "Аура Стены Щитов" },
                { "rp_se_knight_aura_desc", "<color=#D8C8A8><i>Защита от поднятого щита Рыцаря поблизости.</i></color>\n\n• Общая броня: <color=#80E878>+15%</color>" },

                // ============================================================
                // 3. ВОР — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_thief_assassin", "Ассасин" },
                { "rp_sub_thief_plague", "Чумной Клинок" },

                { "rp_thf_root_title", "Восхождение в тени" },
                { "rp_thf_root_sub", "Врождённое ядро Вора" },
                { "rp_thf_root_desc", "<color=#D8C8A8><i>Дарует превосходство во мраке и смертоносность внезапных атак.</i></color>\n\n• Навык скрытности: <color=#80E878>+20</color>\n• Множитель внезапной атаки: <color=#80E878>+50%</color>\n• <color=#FFD278>Покров ночи</color> (ночью): <color=#80E878>+25%</color> ко всему урону, <color=#80E878>-25%</color> расход выносливости и <color=#80E878>+10%</color> скорость передвижения" },

                { "rp_thf_a1_title", "Смертельный Прыжок" },
                { "rp_thf_a1_sub", "Атакующий рывок кинжалами и когтями" },
                { "rp_thf_a1_desc", "<color=#D8C8A8><i>Усиливает особую атаку в прыжке кинжалами, парными клинками и когтями.</i></color>\n\n• Дальность прыжка особой атаки: <color=#80E878>+35%</color>\n• <color=#FFD278>Точный выпад</color>: прыжок всегда засчитывается как позиционный удар в спину (<color=#80E878>+35%</color> урона)\n• Прокачка навыков «Ножи», «Без оружия (когти)» и «Скрытность»: <color=#80E878>+100%</color>" },

                { "rp_thf_a2_title", "Призрачный Перекат" },
                { "rp_thf_a2_sub", "Контратака после уклонения" },
                { "rp_thf_a2_desc", "<color=#D8C8A8><i>Срабатывает при совершении переката рядом с потревоженным врагом.</i></color>\n\n• Мгновенное восстановление выносливости: <color=#80E878>+15</color>\n• Урон следующей атаки ближнего боя: <color=#80E878>+50%</color>\n\n<color=#B8A888>Длительность усиления: <color=#FFD278>3.5 сек.</color></color>" },

                { "rp_thf_a3_title", "Метка Тёмного Братства" },
                { "rp_thf_a3_sub", "Пробивание брони и вампиризм со спины" },
                { "rp_thf_a3_desc", "<color=#D8C8A8><i>Усиливает все позиционные удары в спину и выпады «Смертельного Прыжка».</i></color>\n\n• Игнорирование физического сопротивления врага: <color=#80E878>30%</color>\n• Вампиризм от нанесённого урона: <color=#80E878>+15%</color>" },

                { "rp_thf_ulta_title", "ВЛАДЫКА ЗАТМЕНИЯ" },
                { "rp_thf_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_thf_ulta_desc", "<color=#D8C8A8><i>Пробуждает силу ночной мглы под сводами склепов, в непогоду и даже днём.</i></color>\n\n• Эффективность «Покрова ночи» (в подземельях, тумане и грозу): <color=#80E878>100%</color>\n• Эффективность «Покрова ночи» (ясным днём): <color=#80E878>50%</color>\n• Пассивный шанс уклонения: <color=#80E878>+12%</color>\n• Титул персонажа: <color=#FFD278>[Ассасин]</color>" },

                { "rp_thf_relic1_title", "Абсолютное Уклонение" },
                { "rp_thf_relic1_hud", "Абс. Уклонение" },
                { "rp_thf_relic1_sub", "Классовая Реликвия • 30 сек. / Перезарядка 10 мин." },
                { "rp_thf_relic1_desc", "<color=#D8C8A8><i>Окутывает силуэт призрачной дымкой, заставляя удары проходить сквозь тень.</i></color>\n\n• Полное уклонение от атак: <color=#80E878>40%</color> (шанс попадания врагов, Чемпионов и Боссов снижен до 60%)\n• <color=#FFD278>Неуловимость</color>: при уклонении полностью игнорируются урон, пошатывание, отбрасывание и Травмы\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_thf_relic2_title", "Пробуждение: Поступь Тени" },
                { "rp_thf_relic2_sub", "Пробуждение Реликвии • Абсолютное Уклонение" },
                { "rp_thf_relic2_desc", "<color=#D8C8A8><i>Придаёт стремительность каждому шагу под покровом дымки.</i></color>\n\n• Скорость передвижения (во время эффекта): <color=#80E878>+25%</color>\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_thf_b1_title", "Смазанные Лезвия" },
                { "rp_thf_b1_sub", "Яд на оружие и ослабление врагов" },
                { "rp_thf_b1_desc", "<color=#D8C8A8><i>Добавляет урон ядом напрямую на оружие, которое вы держите в руке.</i></color>\n\n• Яд на оружии в руке: <color=#80E878>+30%</color> от физического урона (отображается на самом оружии)\n• Наносимый отравленным врагом урон: <color=#80E878>-15%</color>\n• Прокачка навыков «Ножи» и «Без оружия (когти)»: <color=#80E878>+100%</color>\n\n<color=#B8A888>Длительность ослабления: <color=#FFD278>5 сек.</color></color>" },

                { "rp_thf_b2_title", "Мародёр Теней" },
                { "rp_thf_b2_sub", "Карманная кража и добыча трофеев" },
                { "rp_thf_b2_desc", "<color=#D8C8A8><i>Приносит дополнительное золото и редкие трофеи с опасной добычи.</i></color>\n\n• <color=#FFD278>Карманная кража</color>: первый удар в спину по элитному врагу (1★+) или Чемпиону похищает монеты\n• Количество выпадающих с монстров монет: <color=#80E878>+35%</color>\n• Шанс выпадения трофея с монстров: <color=#80E878>+20%</color>" },

                { "rp_thf_b3_title", "Хирургический Разрез" },
                { "rp_thf_b3_sub", "Пробивание иммунитета нежити и кровотечение" },
                { "rp_thf_b3_desc", "<color=#D8C8A8><i>Вскрывает сосуды и заставляет яды разъедать даже мёртвую плоть.</i></color>\n\n• Урон кровотечением (кинжалы и когти): <color=#80E878>20%</color> от физического удара за 4 сек.\n• Эффективность яда и нейротоксина против нежити: <color=#80E878>60%</color> (пробивает иммунитет)\n• Урон по отравленным и кровоточащим целям: <color=#80E878>+20%</color>" },

                { "rp_thf_ultb_title", "ЧУМНОЙ ЖНЕЦ" },
                { "rp_thf_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_thf_ultb_desc", "<color=#D8C8A8><i>Особая атака кинжалами или когтями по заражённой цели вызывает взрыв миазмов.</i></color>\n\n• Урон чумного взрыва: <color=#80E878>65%</color> урона оружия + остаток токсина\n• <color=#FFD278>Эпидемия</color>: переносит нейротоксин на всех задетых взрывом врагов\n• Титул персонажа: <color=#FFD278>[Чумной Клинок]</color>\n\n<color=#B8A888>Перезарядка: <color=#FFD278>3 сек.</color>  •  Радиус: <color=#FFD278>6 м</color></color>" },

                // Статус-эффекты Вора
                { "rp_se_ult_evasion", "Абсолютное Уклонение" },
                { "rp_se_ult_evasion_desc", "<color=#D8C8A8><i>Силуэт скрыт в призрачной дымке.</i></color>\n\n• Шанс полного уклонения: <color=#80E878>40%</color> (шанс попадания врагов 60%)" },
                { "rp_se_ult_evasion_up_desc", "<color=#D8C8A8><i>Пробуждённая призрачная дымка.</i></color>\n\n• Шанс полного уклонения: <color=#80E878>40%</color> (шанс попадания врагов 60%)\n• Скорость передвижения: <color=#80E878>+25%</color>" },
                { "rp_se_shadow_step", "Призрачный Выпад" },
                { "rp_se_shadow_step_desc", "<color=#D8C8A8><i>Готовность к стремительному ответному удару.</i></color>\n\n• Урон следующей атаки ближнего боя: <color=#80E878>+50%</color>" },
                { "rp_msg_evaded", "УКЛОНЕНИЕ" },
                { "rp_msg_pickpocket", "Похищено монет: +{0}" },

                // ============================================================
                // 4. ОХОТНИК — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_hunter_sniper", "Снайпер" },
                { "rp_sub_hunter_wildhunt", "Вожак Охоты" },

                { "rp_hnt_root_title", "Соколиная сноровка" },
                { "rp_hnt_root_sub", "Врождённое ядро Охотника" },
                { "rp_hnt_root_desc", "<color=#D8C8A8><i>Сочетает скорострельность с сокрушительной серией прицельных попаданий.</i></color>\n\n• Скорость натяжения лука и перезарядки арбалета: <color=#80E878>+15%</color>\n• Скорость передвижения: <color=#80E878>+5%</color>\n• Множитель внезапной атаки: <color=#80E878>+50%</color>\n• <color=#FFD278>Меткая серия</color>: каждое 4-е попадание подряд наносит <color=#80E878>x2</color> урона" },

                { "rp_hnt_a1_title", "Тугая Тетива" },
                { "rp_hnt_a1_sub", "Настильность полёта и дальний бой" },
                { "rp_hnt_a1_desc", "<color=#D8C8A8><i>Вознаграждает точную стрельбу с большой дистанции.</i></color>\n\n• Скорость полёта стрел и болтов: <color=#80E878>+30%</color>\n• Прирост урона от дистанции: до <color=#80E878>+25%</color> (на расстоянии от 20 м)\n• Прокачка навыков «Луки» и «Арбалеты»: <color=#80E878>+100%</color>" },

                { "rp_hnt_a2_title", "Сквозной Выстрел" },
                { "rp_hnt_a2_sub", "Пробивание строя и сохранение стрел" },
                { "rp_hnt_a2_desc", "<color=#D8C8A8><i>Позволяет прошивать шеренги врагов и беречь боезапас.</i></color>\n\n• <color=#FFD278>Усиленный выстрел серии (x2)</color>: пробивает всех врагов на линии огня\n• Пассивный шанс не потратить стрелу или болт: <color=#80E878>35%</color>" },

                { "rp_hnt_a3_title", "Быстрый Затвор" },
                { "rp_hnt_a3_sub", "Мастерство арбалета и сохранение серии" },
                { "rp_hnt_a3_desc", "<color=#D8C8A8><i>Ускоряет взведение тяжёлых арбалетов и смягчает цену промаха.</i></color>\n\n• Скорость перезарядки арбалетов: <color=#80E878>+25%</color>\n• <color=#FFD278>Твёрдая рука</color>: промах снимает только 1 заряд серии вместо полного сброса" },

                { "rp_hnt_ulta_title", "НЕБЕСНЫЙ СТРЕЛОК" },
                { "rp_hnt_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_hnt_ulta_desc", "<color=#D8C8A8><i>Обрушивает ливень стрел вокруг цели при каждом завершении серии.</i></color>\n\n• Частота усиленного выстрела (x2): каждое <color=#80E878>3-е</color> попадание (вместо 4-го)\n• Урон небесного залпа по области: <color=#80E878>50%</color> от урона оружия\n• Замедление задетых врагов и Чемпионов: <color=#80E878>25%</color> на 4 сек.\n• Титул персонажа: <color=#FFD278>[Снайпер]</color>\n\n<color=#B8A888>Радиус залпа: <color=#FFD278>4.5 м</color></color>" },

                { "rp_hnt_relic1_title", "Смертельный Прицел" },
                { "rp_hnt_relic1_hud", "Смерт. Прицел" },
                { "rp_hnt_relic1_sub", "Классовая Реликвия • 30 сек. / Перезарядка 10 мин." },
                { "rp_hnt_relic1_desc", "<color=#D8C8A8><i>Вводит стрелка в предельную боевую концентрацию ценой подвижности.</i></color>\n\n• Урон луков, арбалетов и метательных копий: <color=#80E878>+45%</color>\n• Скорость натяжения лука и перезарядки арбалета: <color=#80E878>+50%</color>\n• Расход стрел и болтов: <color=#80E878>-100%</color> (боеприпасы не тратятся)\n• <color=#FFD278>Бронебойность</color>: игнорирует любой колющий резист/иммунитет (белый урон 100%)\n• <color=#FFD278>Уязвимое место</color>: усиленный (x2) выстрел бьёт как по уязвимому месту (<color=#FFD84D>x1.5, жёлтые цифры</color>)\n• Скорость передвижения: <color=#FF6E6E>-20%</color>\n• <color=#FFD278>Управление</color>: повторное нажатие [Z] завершает стойку досрочно\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_hnt_relic2_title", "Пробуждение: Сквозной Взгляд" },
                { "rp_hnt_relic2_sub", "Пробуждение Реликвии • Смертельный Прицел" },
                { "rp_hnt_relic2_desc", "<color=#D8C8A8><i>Возвращает полную мобильность в стойке и придаёт выстрелам пробивную мощь.</i></color>\n\n• Штраф скорости в «Смертельном Прицеле»: <color=#80E878>Снят (0%)</color>\n• <color=#FFD278>Прошивающий выстрел</color>: все стрелы и болты во время стойки пробивают первую цель насквозь\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_hnt_b1_title", "Возвращающийся Гарпун" },
                { "rp_hnt_b1_sub", "Автоматический возврат метнутого копья" },
                { "rp_hnt_b1_desc", "<color=#D8C8A8><i>Связывает копьё с рукой владельца при каждом броске особой атакой.</i></color>\n\n• Урон брошенного копья: <color=#80E878>+30%</color>\n• <color=#FFD278>Возврат</color>: при попадании копьё мгновенно возвращается в руки Охотника\n• Прокачка навыков «Копья» и «Древковое оружие»: <color=#80E878>+100%</color>" },

                { "rp_hnt_b2_title", "Ловчие Западни" },
                { "rp_hnt_b2_sub", "Установка капкана при перекате" },
                { "rp_hnt_b2_desc", "<color=#D8C8A8><i>Оставляет на земле стальной капкан при совершении боевого переката.</i></color>\n\n• Обездвиживание обычных врагов: <color=#80E878>3 сек.</color> (+колющий урон)\n• Замедление Чемпионов и Боссов: <color=#80E878>35%</color>\n\n<color=#B8A888>Перезарядка капкана: <color=#FFD278>10 сек.</color></color>" },

                { "rp_hnt_b3_title", "Хозяин Дикой Тропы" },
                { "rp_hnt_b3_sub", "Владение алебардами и добивание жертвы" },
                { "rp_hnt_b3_desc", "<color=#D8C8A8><i>Закаляет следопыта в непогоду и усиливает натиск по скованной добыче.</i></color>\n\n• Классовый штраф ближнего боя для алебард: <color=#80E878>Снят (0%)</color>\n• Скорость высыхания от эффекта «Мокрота»: <color=#80E878>x2</color>\n• Урон по замедленным или пойманным в капкан целям: <color=#80E878>+30%</color>" },

                { "rp_hnt_ultb_title", "ЯРОСТЬ ДИКОЙ ОХОТЫ" },
                { "rp_hnt_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_hnt_ultb_desc", "<color=#D8C8A8><i>Направляет грозовую молнию вслед за броском копья и ускоряет преследование.</i></color>\n\n• <color=#FFD278>Громовое копьё</color>: бросок бьёт молнией по линии (<color=#80E878>6 м</color>) и вызывает пошатывание\n• При попадании копьём (на 4 сек.): <color=#80E878>+20%</color> скорости передвижения и <color=#80E878>-25%</color> расхода выносливости на перекат\n• Усиление капканов: перезарядка снижена до <color=#80E878>5 сек.</color>, накладывают кровотечение\n• Титул персонажа: <color=#FFD278>[Вожак Охоты]</color>" },

                // Статус-эффекты Охотника
                { "rp_se_dead_eye", "Смертельный Прицел" },
                { "rp_se_dead_eye_desc", "<color=#D8C8A8><i>Предельная стрелковая концентрация.</i></color>\n\n• Урон дальнего боя и броска копья: <color=#80E878>+45%</color>\n• Скорость стрельбы и перезарядки: <color=#80E878>+50%</color>\n• Расход боеприпасов: <color=#80E878>0%</color>\n• Игнор колющего резиста (белый урон); x2 выстрел — уязвимое место (жёлтые x1.5)\n• Скорость передвижения: <color=#FF6E6E>-20%</color>\n• <color=#FFD278>Управление</color>: повторное [Z] завершает стойку" },
                { "rp_se_dead_eye_up_desc", "<color=#D8C8A8><i>Пробуждённая концентрация стрелка.</i></color>\n\n• Урон дальнего боя и броска копья: <color=#80E878>+45%</color>\n• Скорость стрельбы и перезарядки: <color=#80E878>+50%</color>\n• Расход боеприпасов: <color=#80E878>0%</color>\n• Игнор колющего резиста (белый урон); x2 выстрел — уязвимое место (жёлтые x1.5)\n• <color=#FFD278>Пробитие</color>: снаряды прошивают первую цель насквозь" },
                { "rp_se_wild_hunt", "Шаг Дикой Охоты" },
                { "rp_se_wild_hunt_desc", "<color=#D8C8A8><i>Охотничий порыв после попадания копьём.</i></color>\n\n• Скорость передвижения: <color=#80E878>+20%</color>\n• Расход выносливости на перекат: <color=#80E878>-25%</color>" },

                // ============================================================
                // 5. КОЛДУН — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_sorcerer_archon", "Архонт" },
                { "rp_sub_sorcerer_necromancer", "Некромант" },

                { "rp_src_root_title", "Архимаг" },
                { "rp_src_root_sub", "Врождённое ядро Колдуна" },
                { "rp_src_root_desc", "<color=#D8C8A8><i>Укрепляет связь с камнями Павших и освобождает регулярные заклинания от затрат.</i></color>\n\n• Длительность Силы Павших (для группы): <color=#80E878>+50%</color>\n• Перезарядка Силы Павших: <color=#80E878>-25%</color>\n• <color=#FFD278>Поток магии</color>: каждое 5-е заклинание расходует <color=#80E878>0 Эйтра</color>" },

                { "rp_src_a1_title", "Резонанс Посохов" },
                { "rp_src_a1_sub", "Усиление всех магических посохов" },
                { "rp_src_a1_desc", "<color=#D8C8A8><i>Концентрирует чистый Эйтр в навершиях боевых и стихийных посохов.</i></color>\n\n• Урон всех магических посохов: <color=#80E878>+15%</color>\n• Скорость полёта снарядов и радиус их взрыва: <color=#80E878>+20%</color>\n• Прокачка навыка «Магия стихий»: <color=#80E878>+100%</color>" },

                { "rp_src_a2_title", "Двойное Эхо Эйтра" },
                { "rp_src_a2_sub", "Сверхзаряд бесплатного заклинания" },
                { "rp_src_a2_desc", "<color=#D8C8A8><i>Наполняет избыточной мощью каждое бесплатное заклинание «Потока магии».</i></color>\n\n• Магический урон бесплатного заклинания: <color=#80E878>+40%</color>" },

                { "rp_src_a3_title", "Слияние Стихий" },
                { "rp_src_a3_sub", "Ослабление стихийной защиты врагов" },
                { "rp_src_a3_desc", "<color=#D8C8A8><i>Попадание магическим посохом разрушает устойчивость цели к стихиям.</i></color>\n\n• Получаемый врагом стихийный урон: <color=#80E878>+20%</color> (Огонь, Холод, Молния, Яд, Дух)\n\n<color=#B8A888>Длительность эффекта: <color=#FFD278>6 сек.</color></color>" },

                { "rp_src_ulta_title", "ВЕРХОВНЫЙ АРХОНТ ЭЙТРА" },
                { "rp_src_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_src_ulta_desc", "<color=#D8C8A8><i>Возвышает мага до живого проводника неиссякаемого Эйтра.</i></color>\n\n• Частота «Потока магии»: каждое <color=#80E878>4-е</color> заклинание (вместо 5-го)\n• Восстановление Эйтра: <color=#80E878>+35%</color>\n• Получаемый урон (пока запас Эйтра выше 50%): <color=#80E878>-15%</color>\n• Титул персонажа: <color=#FFD278>[Архонт]</color>" },

                { "rp_src_relic1_title", "Тайный Щит" },
                { "rp_src_relic1_hud", "Тайный Щит" },
                { "rp_src_relic1_sub", "Классовая Реликвия • 30 сек. / Перезарядка 10 мин." },
                { "rp_src_relic1_desc", "<color=#D8C8A8><i>Мгновенно питает резерв мага и возводит защитный барьер из чистого Эйтра.</i></color>\n\n• Мгновенное восстановление Эйтра: <color=#80E878>+100</color>\n• Прямое снижение входящего урона: <color=#80E878>-30%</color>\n• <color=#FFD278>Поглощение Эйтром</color>: оставшиеся 70% урона расходуют Эйтр вместо здоровья (<color=#80E878>1 ед. Эйтра = 2.5 урона</color>)\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_src_relic2_title", "Пробуждение: Просветление" },
                { "rp_src_relic2_sub", "Пробуждение Реликвии • Тайный Щит" },
                { "rp_src_relic2_desc", "<color=#D8C8A8><i>Превращает «Тайный Щит» в пик разрушительного чародейства.</i></color>\n\n• Магический урон (во время эффекта): <color=#80E878>+35%</color>\n• Расход Эйтра на все заклинания (во время эффекта): <color=#80E878>-50%</color>\n\n<color=#B8A888>Длительность: <color=#FFD278>30 сек.</color>  •  Перезарядка: <color=#FFD278>10 мин.</color></color>" },

                { "rp_src_b1_title", "Костяной Легион" },
                { "rp_src_b1_sub", "+1 к лимиту скелетов и экономия Магии Крови" },
                { "rp_src_b1_desc", "<color=#D8C8A8><i>Расширяет свиту нежити и смягчает кровавую плату за ритуальные посохи.</i></color>\n\n• Максимальное число призванных скелетов: <color=#80E878>+1</color>\n• Расход Эйтра и здоровья посохами Магии Крови: <color=#80E878>-20%</color>\n• Прокачка навыка «Магия крови»: <color=#80E878>+100%</color>" },

                { "rp_src_b2_title", "Кровавые Узы Ковена" },
                { "rp_src_b2_sub", "Мощь скелетов и оберег Посоха Очищения" },
                { "rp_src_b2_desc", "<color=#D8C8A8><i>Укрепляет призванных слуг и наделяет защитой волну Посоха Очищения.</i></color>\n\n• Наносимый призванными скелетами урон: <color=#80E878>+30%</color>\n• <color=#FFD278>Посох Очищения</color>: даёт союзникам <color=#80E878>+25</color> к броне (скелетам <color=#80E878>-25%</color> входящего урона)\n\n<color=#B8A888>Длительность оберега: <color=#FFD278>10 сек.</color></color>" },

                { "rp_src_b3_title", "Жнец Кровавого Тотема" },
                { "rp_src_b3_sub", "Исцеление от слуг и посмертный взрыв" },
                { "rp_src_b3_desc", "<color=#D8C8A8><i>Питает жизненную силу хозяина через удары и гибель костяных слуг.</i></color>\n\n• Исцеление Колдуна от урона скелетов: <color=#80E878>15%</color>\n• <color=#FFD278>Посмертный взрыв</color>: погибший скелет взрывается облаком Яда и Духа\n\n<color=#B8A888>Радиус взрыва: <color=#FFD278>5 м</color></color>" },

                { "rp_src_ultb_title", "ВЛАДЫКА КОСТЕЙ И КРОВИ" },
                { "rp_src_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_src_ultb_desc", "<color=#D8C8A8><i>Ведёт в бой усиленный легион нежити под покровом Кровавого Тотема.</i></color>\n\n• Максимальное число призванных скелетов: <color=#80E878>+1</color> (суммарно <color=#80E878>+2</color>)\n• Характеристики скелетов: <color=#80E878>+50%</color> макс. здоровья и <color=#80E878>+25%</color> скорости передвижения\n• Длительность и радиус Тотема Кровавой Жатвы: <color=#80E878>+35%</color>\n• Титул персонажа: <color=#FFD278>[Некромант]</color>" },

                // Статус-эффекты Колдуна
                { "rp_se_arcane_shield", "Тайный Щит" },
                { "rp_se_arcane_shield_desc", "<color=#D8C8A8><i>Защитный энергетический барьер Эйтра.</i></color>\n\n• Входящий урон: <color=#80E878>-30%</color>\n• <color=#FFD278>Щит Эйтра</color>: 70% урона гасится Эйтром (1 Эйтр = 2.5 урона)" },
                { "rp_se_arcane_shield_up_desc", "<color=#D8C8A8><i>Пробуждённый барьер тайного просветления.</i></color>\n\n• Входящий урон: <color=#80E878>-30%</color> (70% гасится Эйтром)\n• Магический урон: <color=#80E878>+35%</color>\n• Расход Эйтра на заклинания: <color=#80E878>-50%</color>" },
                { "rp_se_coven_ward", "Кровавый Оберег Ковена" },
                { "rp_se_coven_ward_desc", "<color=#D8C8A8><i>Защитное благословение волны Посоха Очищения.</i></color>\n\n• Общая броня: <color=#80E878>+25</color>" },

                // ============================================================
                // 6. НИЩИЙ — ЕДИНЫЙ RPG-СТАНДАРТ УМЕНИЙ И БАФФОВ (RU)
                // ============================================================
                { "rp_sub_beggar_chosen", "Избранный" },
                { "rp_sub_beggar_relicking", "Король Дорог" },
                { "rp_beg_branch_a", "Ветка А: Путник и Самоучка" },
                { "rp_beg_branch_relic", "Ось Реликвии Класса" },
                { "rp_beg_branch_b", "Ветка Б: Искатель Реликвий" },

                { "rp_beg_root_title", "Лужёный желудок" },
                { "rp_beg_root_sub", "Ядро выживания бродяги" },
                { "rp_beg_root_desc", "<color=#D8C8A8><i>Позволяет извлекать максимум жизненных сил из любой походной пищи.</i></color>\n\n• Здоровье, выносливость и Эйтр от еды: <color=#80E878>+15%</color>\n• Длительность действия еды: <color=#80E878>+30%</color>\n• <color=#FF6E6E>Бездарность</color>: штраф -75% к опыту навыков сохраняется до изучения «Пробуждения Таланта»" },

                { "rp_beg_a1_title", "Походный Котелок" },
                { "rp_beg_a1_sub", "Неугасающая сытость и быстрые медовухи" },
                { "rp_beg_a1_desc", "<color=#D8C8A8><i>Сохраняет полную силу трапезы до последней секунды и ускоряет приём зелий.</i></color>\n\n• <color=#FFD278>Полная сытость</color>: съеденная еда сохраняет <color=#80E878>100%</color> характеристик без ослабления по таймеру\n• Перезарядка медовух и зелий: <color=#80E878>-25%</color>" },

                { "rp_beg_a2_title", "Пир Трёх Стихий" },
                { "rp_beg_a2_sub", "+30% характеристик еды и гармония трёх сил" },
                { "rp_beg_a2_desc", "<color=#D8C8A8><i>Пробуждает боевую мощь при одновременном насыщении тела, дыхания и духа.</i></color>\n\n• Бонус «Лужёного желудка» к характеристикам еды: <color=#80E878>+30%</color> (вместо +15%)\n• Весь наносимый урон (при активной еде на Здоровье, Выносливость и Эйтр > 0): <color=#80E878>+15%</color>" },

                { "rp_beg_a3_title", "Пробуждение Таланта" },
                { "rp_beg_a3_sub", "Снятие проклятия Бездарности" },
                { "rp_beg_a3_desc", "<color=#D8C8A8><i>Суровые испытания раскрывают скрытый дар и сберегают накопленное мастерство.</i></color>\n\n• Штраф «Бездарности» (-75% к опыту навыков): <color=#80E878>Полностью снят</color>\n• Прокачка навыков любого боевого оружия: <color=#80E878>+100%</color>\n• Потеря уровней навыков при смерти: <color=#80E878>-50%</color>" },

                { "rp_beg_ulta_title", "БЕЗЫМЯННЫЙ ИЗБРАННЫЙ" },
                { "rp_beg_ulta_sub", "Высшая Эволюция • Ветка А" },
                { "rp_beg_ulta_desc", "<color=#D8C8A8><i>Возвышает простого странника до несокрушимого героя Десятого мира.</i></color>\n\n• Весь наносимый урон: <color=#80E878>+12%</color>\n• Весь получаемый урон: <color=#80E878>-12%</color>\n• Бонус «Лужёного желудка» к характеристикам еды: <color=#80E878>+45%</color> (вместо +30%)\n• Титул персонажа: <color=#FFD278>[Избранный]</color>" },

                { "rp_beg_relic1_title", "Короткий Отдых" },
                { "rp_beg_relic1_hud", "Короткий Отдых" },
                { "rp_beg_relic1_sub", "Классовая Реликвия • Перезарядка 10 мин." },
                { "rp_beg_relic1_desc", "<color=#D8C8A8><i>Устраивает походный привал, восполняя силы и бодрость всем союзникам рядом.</i></color>\n\n• Мгновенное восстановление (союзникам): <color=#80E878>+50%</color> макс. здоровья, выносливости и Эйтра\n• <color=#FFD278>Бодрость</color>: даёт эффект «Бодрость» на <color=#80E878>8 мин.</color> (не сокращает более долгий таймер)\n\n<color=#B8A888>Перезарядка: <color=#FFD278>10 мин.</color>  •  Радиус: <color=#FFD278>12 м</color></color>" },

                { "rp_beg_relic2_title", "Пробуждение: Долгий Привал" },
                { "rp_beg_relic2_sub", "Пробуждение Реликвии • Короткий Отдых" },
                { "rp_beg_relic2_desc", "<color=#D8C8A8><i>Превращает походную передышку в полноценное лагерное восстановление.</i></color>\n\n• Мгновенное восстановление (союзникам): <color=#80E878>+100%</color> макс. здоровья, выносливости и Эйтра\n• <color=#FFD278>Бодрость</color>: даёт эффект «Бодрость» на <color=#80E878>20 мин.</color> (не сокращает более долгий таймер)\n\n<color=#B8A888>Перезарядка: <color=#FFD278>10 мин.</color>  •  Радиус: <color=#FFD278>12 м</color></color>" },

                { "rp_beg_b1_title", "Нюх на Сокровища" },
                { "rp_beg_b1_sub", "+75 к весу и сохранность снаряжения" },
                { "rp_beg_b1_desc", "<color=#D8C8A8><i>Позволяет уносить тяжёлую добычу и бережёт экипировку в долгих походах.</i></color>\n\n• Переносимый вес: <color=#80E878>+75</color> (суммарно +175)\n• Потеря прочности оружия, инструментов, щитов и брони: <color=#80E878>-35%</color>" },

                { "rp_beg_b2_title", "Любимец Фортуны" },
                { "rp_beg_b2_sub", "Трофеи Чемпионов и щедрость Котла Душ" },
                { "rp_beg_b2_desc", "<color=#D8C8A8><i>Удача сопутствует искателю в охоте на Чемпионов и при извлечении душ.</i></color>\n\n• Монеты и шанс Благословенного Идола с Чемпионов: <color=#80E878>+35%</color>\n• Возврат трофеев существ в Котле Душ: <color=#80E878>75%</color> (вместо 50%)\n• Шанс возврата трофея Босса в Котле Душ: <color=#80E878>50%</color> (вместо 25%)\n• Цены в лавке Азартора (Казино двергов): <color=#80E878>-15%</color>" },

                { "rp_beg_b3_title", "Золотая Лихорадка" },
                { "rp_beg_b3_sub", "Боевая мощь от носимого золота" },
                { "rp_beg_b3_desc", "<color=#D8C8A8><i>Обращает каждую сотню монет в кошеле в физическую и защитную силу.</i></color>\n\n• За каждые 100 монет в инвентаре: <color=#80E878>+2%</color> ко всему урону и <color=#80E878>+2</color> к броне\n• Максимальный бонус (при 1000 монет): <color=#80E878>+20%</color> ко всему урону и <color=#80E878>+20</color> к броне" },

                { "rp_beg_ultb_title", "КОРОЛЬ РЕЛИКВИЙ" },
                { "rp_beg_ultb_sub", "Высшая Эволюция • Ветка Б" },
                { "rp_beg_ultb_desc", "<color=#D8C8A8><i>Раскрывает истинную силу чар Душ Боссов и сберегает священные Идолы.</i></color>\n\n• Урон всех оружейных чар Душ Боссов: <color=#80E878>+25%</color>\n• Шанс не потратить Идол при улучшении: <color=#80E878>35%</color> (Благословенный, Разрушения и Идолы верстака)\n• Титул персонажа: <color=#FFD278>[Король Дорог]</color>" },

                { "rp_se_short_rest", "Короткий Отдых" },
                { "rp_se_long_rest", "Долгий Привал" },
                { "rp_msg_short_rest_cast", "Короткий Отдых: Бодрость на 8 мин. и +50% ресурсов (12 м)" },
                { "rp_msg_long_rest_cast", "Долгий Привал: Бодрость на 20 мин. и +100% ресурсов (12 м)" },
                { "rp_msg_rest_received", "{0} устроил привал: +{1} мин. Бодрости и восстановление сил" },
                { "rp_msg_idol_saved", "Король Реликвий: Идол сохранён" },
                { "rp_se_ineptitude_awakened", "Талант пробуждён" }
            });
        }
    }
}
