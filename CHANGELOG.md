# Changelog — Valheim: Path of the Fallen

All notable changes to **Path of the Fallen** from `v1.0.0` onward are documented in this file (in both **English** and **Russian**).

---

## [1.2.4] — 2026-12-28

### English
- **Zaken's Ship Module Integrated (`[00. Modules] -> EnableZakenShip`, `[13. Zaken Ship]`):**
  - Merged the persistent world-roaming ghost ship Epic Boss **Zaken's Ship** (commanded by **Immortal Zaken** with 4 Lineage 2 undead companions, Candle Barrel puzzle, naval cannon chase, grappling boarding chains, lootable supply barrels, 60s sinking window, and original L2 audio).
  - Added **Zaken's Earring** (`20%` drop from Zaken's Chest) and **Immortal Zaken's Earring** (`5%` drop from Zaken's Chest) with articulated 3D ear-worn pendulum visuals, passive stats applied silently via Harmony `SEMan` patches (no HUD StatusEffect icon/text), and Forge-of-Potential-exclusive upgrading up to **`+12`** (ready for dedicated future Earring Idols).
  - Overhauled all 20 ship supply barrels into 6 themed cargo archetypes (Foundry, Munitions, Galley & Spices, Rigging & Sea, Contraband, Mistlands Alchemy — richer in the Great Cabin) and upgraded Zaken's Chest into a high-value Mistlands hoard (Coins, Casino Chips, jewels, guaranteed Sacred Idol & regional Forge Idols, Mistlands arcane materials, naval feasts, enchantment trophies, elite meads, Soul Crystal, Rebirth Scroll, post-Fader Ashlands gemstone), with automatic floating-chest rescue of any unlooted items when the ship sinks.
  - Added the 3D **Cursed Compass of Zaken** (`PotF_ZakenSeaChart`, sculpted brass-and-iron Blender model with runic cyan dial, live magnetic needle pointing toward Zaken's Ship when dropped, and studio-rendered `256×256` icon) sold after Bonemass is defeated by **Haldor** and **Hildir** (`1500` Coins) and **Vegasir** in the Dvergr Casino (`150` Casino Chips, Beggar discount applies). Zaken's Ship roaming map area stays hidden until the player carries the compass or attunes it permanently via Right-Click.
  - Fixed the Great Cabin / Poop Deck floor collider gap beside Zaken's Chest, switched the floating chest to 5-point live ocean wave buoyancy (`Floating.GetLiquidLevel`, `-0.44m` draft), and added wood-splinter crumble VFX (`sfx_wood_destroyed`, `vfx_SawDust`, debris burst) as soon as either chest is emptied.
  - Cleaned legacy plugin/ship/boss log strings and switched plugin GUID to `com.valheim.pathofthefallen` (with automatic config migration from the previous file).

### Русский
- **Интегрирован модуль «Корабль Закена» (`[00. Modules] -> EnableZakenShip`, `[13. Zaken Ship]`):**
  - В основной мод вшит мировой морской босс **«Корабль Закена»** (капитан **Бессмертный Закен**, 4 вида нежити-компаньонов из Lineage 2, загадка 12 бочек со свечами, морской бой с пушками и абордажными цепями, лутаемые корабельные бочки, 60-сек. таймер затопления и оригинальный звук L2).
  - Добавлены **«Серьга Закена»** (шанс выпадения из Сундука Закена **`20%`**) и **«Серьга Бессмертного Закена»** (**`5%`**) с физикой подвеса на ушах, пассивными статами напрямую через `SEMan` (без иконки/текста эффекта в HUD) и улучшением исключительно в Кузнице возможностей до **`+12`** под отдельные будущие идолы.
  - Переработан лут всех 20 корабельных бочек по 6 тематическим категориям груза (кузница/руда, боеприпасы, камбуз/пряности, такелаж/море, контрабанда, оккультный груз Туманных земель; бочки в каюте Закена богаче и не бывают пустыми), а Сундук Закена наполнен ценным кладом (монеты, фишки казино, драгоценности, гарантированный Священный идол и обычные идолы закалки, редкие ресурсы Туманных земель, морские пиры, трофеи для чар, элитный мёд, Кристалл души, Свиток Перерождения и камень Пепельных земель после Фейдера) с авто-спасением незабранного лута во всплывающий сундук при затоплении корабля.
  - Добавлен 3D-предмет **«Проклятый компас Закена»** (`PotF_ZakenSeaChart`, модель из Blender с латунным корпусом, тёмным железом, руническим циферблатом, живой магнитной стрелкой, поворачивающейся к Кораблю Закена на земле, и рендер-иконкой `256×256`), продающийся после победы над Массой Костей у **Хальдора** и **Хильдир** (`1500` монет) и у **Вегасира** в Казино Двергов (`150` фишек, работает скидка Нищего). Блуждающий круг поиска Корабля Закена на карте мира скрыт, пока игрок не держит компас в инвентаре или не настроится на него навсегда через ПКМ.
  - Закрыта дыра в коллайдере пола каюты Закена и верхней кормовой палубы, плавающий сундук переведён на 5-точечный замер реальных океанских волн (`Floating.GetLiquidLevel`, осадка `-0.44 м`), а при опустошении (в том числе по «Взять всё») оба сундука рассыпаются на доски, железные полосы и искры с эффектами `sfx_wood_destroyed` и `vfx_SawDust`.
  - Убраны упоминания ника автора и старые названия корабля/босса из логов, конфига, команд и метаданных; GUID обновлён на `com.valheim.pathofthefallen` с автоматической миграцией конфига.

---

## [1.2.3] — 2026-12-19

### English
- **Forge of Potential Caps, Mastery Bonuses & 30% Destruction Idol:**
  - Raised Forge of Potential upgrade caps to **`+16` for Weapons** (Blessed & Destruction Idols stop at **`+15`**; final `15 → 16` requires a regular Idol) and **`+12` for Armor & Shields** (`Helmet`, `Chest`, `Legs`, `Shoulder`, `Shield`; Blessed & Destruction Idols stop at **`+11`**; final `11 → 12` requires a regular Idol).
  - Lowered **Idol of Destruction** upgrade success chance to **`30%`** (Blessed & regular Idols keep their original higher chances).
  - **`+12` Armor Mastery:** Each equipped `+12` armor piece (`Helmet`/`Chest`/`Legs`/`Shoulder`) grants **`+2.5%` movement speed** (up to `+10%`).
  - **`+12` Shield Mastery:** An equipped `+12` shield grants **`+10 HP` health regen per 10s tick** (scales with health regen multipliers, works even without food, reflected in Detailed Stats).
  - **`+16` Weapon Mastery:** Grants **`+10%` attack speed** across all weapon types (melee swings, magic staff casts, bow draw speed, and crossbow reload speed), stacking additively with Warrior buffs and shown in weapon tooltips & Detailed Stats.
- **Thief `Envenomed Blades` Direct Weapon Poison:**
  - Reworked Branch B1 (`Envenomed Blades` / «Смазанные Лезвия») to apply **`+30%` of weapon physical damage as native Poison (`m_damage.m_poison`)** directly on attacks and display `Яд: +X (min-max) (Умение вора)` / `Poison: +X (min-max) (Thief Skill)` on all eligible weapon tooltips and in Detailed Stats (removed the duplicate custom DoT tick while keeping the 5s `-15%` enemy outgoing damage debuff and `Plague Reaper` detonation reading native `SE_Poison.m_damageLeft`).
- **Hunter `[Z] Dead Eye` Pierce & Weak-Spot Upgrade:**
  - During `Dead Eye`, Hunter attacks ignore enemy Pierce resistances/immunities (white damage numbers), and empowered `x2` shots strike as Weak-Spot hits (`x1.5` yellow damage).
- **Haldor Bag Expansion, `ZNetScene` Fix, Repair Button & Weightless Coins:**
  - Implemented dynamic Valheim 1.0 Haldor bag row expansion (`4..9` rows) with proper `Player.Load` lifecycle ordering and live right-edge wood-tab realignment.
  - Fixed vanilla Valheim 1.0.32 `vfx_Place_bed` double-`ZNetView` bug causing `NullReferenceException` spam in `ZNetScene.RemoveObjects` when leaving Haldor.
  - Shifted the Inventory repair hammer panel left of the equipment wing and tucked it behind `Bkg` so it never overlaps Armor or Appearance (`Облик`) slots.
  - Made gold `Coins` completely weightless (`0` weight).
- **Dvergr Casino Monopoly Overhaul & Payout Balance:**
  - Added dynamic buy-in scaled prices across both 3D and 2D Monopoly boards.
  - Redesigned the Monopoly trade modal into a clear two-column multi-street offer/request view with live summaries.
  - Balanced AI victory payouts to **`x1.5` of earned profit** vs 2 AI (`Dealer + Bot`) and **`x1.25`** vs 1 AI (including 100% of street/house/hotel asset value).

### Русский
- **Кузница возможностей: потолки `+16`/`+12`, мастерство закалки и шанс Идола Разрушения `30%`:**
  - Максимальная заточка в Кузнице возможностей установлена на **`+16` для оружия** (Благословенные и Идолы Разрушения — до **`+15`**, шаг `15 → 16` только обычным идолом) и **`+12` для брони и щитов** (`Шлем`, `Нагрудник`, `Поножи`, `Плащ`, `Щит`; Благословенные и Идолы Разрушения — до **`+11`**, шаг `11 → 12` только обычным идолом).
  - Шанс успеха **Идола Разрушения** снижен до **`30%`** (Благословенные и обычные идолы сохранили прежний шанс).
  - **Мастерство брони (`+12`):** каждая надетая часть брони (`Шлем`/`Нагрудник`/`Поножи`/`Плащ`) даёт **`+2.5%` к скорости бега** (до `+10%`).
  - **Мастерство щита (`+12`):** надетый щит даёт **`+10 ХП` регенерации за 10-секундный тик** (масштабируется множителями регенерации, работает даже без еды и отображается в подробной статистике).
  - **Мастерство оружия (`+16`):** даёт **`+10%` к скорости атаки** на всех типах оружия (ближний бой, каст посохов, натяжение лука и перезарядка арбалета), складывается аддитивно с баффами Воина и отображается в тултипе и подробной статистике.
- **Вор (`Смазанные Лезвия`) — яд напрямую на оружии:**
  - Ветка B1 переработана: **`+30%` физического урона** накладывается напрямую как нативный урон ядом (`m_damage.m_poison`) и отображается строкой `Яд: +X (min-max) (Умение вора)` на тултипе любого подходящего боевого оружия и в подробной статистике (дублирующий тик убран, ослабление врагов `-15%` на 5 сек. и взрыв «Чумного Жнеца» через `SE_Poison.m_damageLeft` сохранены).
- **Охотник (`[Z] Смертоносный прицел`):**
  - Во время действия игнорирует сопротивление и иммунитет к колющему урону (белый урон), а усиленные выстрелы `x2` бьют как по уязвимому месту (жёлтый урон `x1.5`).
- **Сумки Хальдора, фикс `ZNetScene`, кнопка починки и вес золота:**
  - Добавлено динамическое расширение рядов инвентаря от сумок Хальдора в Valheim 1.0 (`4..9` рядов) с корректным порядком `Player.Load` и выравниванием правых деревянных вкладок.
  - Исправлен баг ванильного `vfx_Place_bed` с двойным `ZNetView`, вызывавший спам `NullReferenceException` в `ZNetScene.RemoveObjects` при уходе от Хальдора.
  - Панель молотка починки сдвинута левее крыла экипировки и убрана под фон `Bkg`, чтобы не перекрывать «Броню» и «Облик».
  - Золотые монеты (`Coins`) теперь имеют вес `0`.
- **Монополия (Казино Двергов):**
  - Динамическое масштабирование цен на 3D- и 2D-доске в зависимости от бай-ина.
  - Переработано меню обмена улицами: наглядные две колонки с выбором нескольких улиц и итоговой сводкой.
  - Награда за победу перебалансирована на **`x1.5` от прибыли** против 2 ИИ (`Дилер + Бот`) и **`x1.25`** против 1 ИИ (с учётом полной стоимости улиц, домов и отелей).

---

## [1.2.2] — 2026-12-19

### English
- **Belt & Wisplight Relog Persistence Fix:**
  - Fixed a `Player.Load` → `EquipInventoryItems` lifecycle bug where pre-populated multi-utility state caused `IsItemEquiped` to return `true` prematurely, making Valheim unequip the Belt and Wisplight/Wishbone on every relog.
  - Added `Inventory → Player` owner tracking, proper `UnequipAllItems` handling without ejecting dedicated-slot gear, and automatic self-healing that re-equips unequipped gear sitting in dedicated slots `0..6` on load.
- **Dedicated Trinket / Ward Slot («Оберег») & Wolf's-Eye Brooch Icon:**
  - Renamed Slot 5 to **Trinket (`Оберег`)** with full native Valheim 1.0 `ItemType.Trinket` (`Humanoid.m_trinketItem`) support (brooches, Wolf Sight, etc.) isolated from `m_utilityItem`.
  - Redesigned the empty slot emblem as a 3D sculpted Norse **Wolf's-Eye Cloak Brooch** relief.
- **Forged Norse Frames & Plaques in Class Evolution Tree UI:**
  - Replaced flat rectangular borders in the Class Skill Tree window with 9-sliced 3D beveled Norse frames, corner & side rivets, recessed dark wells with runestone inner shadow, a cylindrical header XP gauge with tick marks, a tapered divider, and chamfered talent nameplates that auto-expand vertically for 2-line titles.
- **Clean Armor Value Rounding:**
  - Rounded the backpack right-edge Armor wood-tab value to `0.#` (e.g. `90.1` instead of `90.10001`), matching the Character Statistics panel.

### Русский
- **Исправление снятия Пояса и Светлячка после перезахода:**
  - Устранена ошибка жизненного цикла `Player.Load` → `EquipInventoryItems`: преждевременное заполнение кэша утилит заставляло `IsItemEquiped` возвращать `true`, из-за чего Valheim сам снимал Пояс и Светлячок/Дужку при каждом релоге.
  - Добавлено отслеживание владельца инвентаря (`Inventory → Player`), безопасная обработка `UnequipAllItems` и автоматическое восстановление экипировки в слотах `0..6` при входе в мир.
- **Слот «Оберег» (`Trinket`) и иконка «Брошка — Волчье око»:**
  - Слот 5 переименован в **«Оберег»** с поддержкой нативного типа Valheim 1.0 `ItemType.Trinket` (`Humanoid.m_trinketItem` — брошки, «Волчье око» и другие обереги) без конфликта с `m_utilityItem`.
  - Перерисована 3D-эмблема пустой ячейки в виде скандинавской **броши-фибулы «Волчье око»**.
- **Кованые скандинавские рамки и таблички в Древе Класса:**
  - Плоские прямоугольные рамки окна Древа заменены на 9-слайсовые 3D-рамки со скошенными углами, заклёпками, внутренней тенью у рунического камня, объёмной полосой опыта класса с делениями, сужающимся разделителем и скошенными табличками талантов с авторасширением под 2 строки.
- **Округление брони на вкладке справа от рюкзака:**
  - Значение брони на правой деревянной вкладке округлено до формата `0.#` (`90.1` вместо `90.10001`), как и в статистике персонажа.

---

## [1.2.1] — 2026-12-19

### English
- **Unified 12-Slot Equipment, Jewelry, Wardrobe & Detailed Stats HUD (`[00. Modules] EnableExtendedInventory`):**
  - Seamless `InventoryGui` left-wing extension housing **12 dedicated gear slots** (`Helmet, Chest, Legs, Cape, Belt, Wisplight/Circlet, Amulet` + **5 Lineage 2 Jewelry slots**: *Necklace, Earring I/II, Ring I/II*) with simultaneous active utility passives, auto-equip armor on pickup, and `Alt + LMB` slot locking.
  - **Unlockable Wardrobe Collection Catalog (`Облик`):** Click any armor slot in the Wardrobe tab to browse a scrollable catalog of all vanilla and modded armors — locked items appear as dark silhouettes until held in inventory once.
  - **Character Statistics & 6-Section Detailed Overlay (`Подробнее`):** Clean 2-column summary panel with a bright toggle button opening a scrollable 6-section character breakdown (*Class & Evolution, Vitals & Regen, Attack & Soul Enchants, Defense & Resistances, Equipment & Utility, Economy & World*).
  - **4 Right-Edge Backpack Wood-Tabs:** Native Valheim wood-tabs ordered top-to-bottom as **Armor → Sort → Yggdrasil Skill Tree → Weight**, featuring a hand-painted stone-iron **Yggdrasil World Tree** emblem (`RPIcon_skill_tree_tab.png`) with unspent talent point / breakthrough badge.
- **Workshop Chest Crafting & Bulk Fueling (`[00. Modules] EnableWorkshopChestCrafting`):**
  - Pulls crafting, upgrade, building, and Boss Soul enchanting materials directly from nearby chests, plus one-press **`Shift + E`** bulk fueling/loading for Smelters, Kilns, Eitr Refineries, Fireplaces, Cooking Stations, and Ballistas.
- **Homestead Agriculture, Free Building & Enhanced Wisplight (`EnableHomesteadFarming`, `EnableFreeBuilding`, `EnableEnhancedWisplight`):**
  - Dedicated Cultivator **«Культуры»** and **«Декор»** tabs supporting berry bushes, mushroom mycelia, herbs, flowers, tree saplings, and decorative flora with unified `30 min` growth in any biome and permanent pickable rock/branch spawner clearing.
  - Unrestricted building inside standard/cleared dungeons and protected zones (while preserving active Cursed Dungeons and Dvergr Casino architecture).
  - Expanded mist-clearing radius for Wisplight, Mistwalker, and Wisp Torches.
- **Fast Startup & Async Mesh Pre-Warm (`[00. Modules] EnableFastStartup`):**
  - Skips vanilla startup intro logos, removes the artificial `8s` spawn wait, and pre-warms 3D meshes asynchronously for noticeably faster game boot and world entry.
- **Dvergr Casino Visual & UX Polish:**
  - Replaced chip visuals with **16 hand-painted Viking medallion chip textures** (`Chip_1`..`Chip_1000000` + blank medallions + `CasinoChip_Icon.png`).
  - Updated Casino NPC orientations, stripped residual baked mage staves/particles/lights, updated single-floor hall dialogue/config/UI texts, raised seated table camera clearance (`nearClipPlane = 0.04`) to prevent rim clipping, and converted the Earnings Notice Board to flicker-free SDF TMP text offset cleanly from the slate face.

### Русский
- **Единая панель снаряжения (12 слотов), Облик и подробная статистика (`[00. Modules] EnableExtendedInventory`):**
  - Встроенное левое крыло окна инвентаря с **12 выделенными слотами** (`Шлем, Броня, Поножи, Плащ, Пояс, Светлячок/Дужка, Амулет` + **5 слотов бижутерии**: *Ожерелье, Серьга I/II, Кольцо I/II*), одновременной работой утилит, автонадеванием брони при подборе и блокировкой ячеек по `Alt + ЛКМ`.
  - **Коллекционный каталог Облика («Облик»):** Клик по слоту брони открывает прокручиваемый каталог всей ванильной и модовой брони — неполученные предметы показаны тёмными силуэтами и открываются навсегда после первого попадания в инвентарь.
  - **Статистика персонажа и расширенная сводка («Подробнее»):** Компактная таблица и кнопка раскрытия 6-секционной подробной статистики (*Класс и развитие, Жизненные силы и регенерация, Атака и чары души, Защита и сопротивления, Снаряжение и утилиты, Экономика и мир*).
  - **4 деревянные вкладки справа от рюкзака:** Порядок сверху вниз **Броня → Сортировка → Древо умения → Вес**, с новой отрисованной иконкой **Иггдрасиля** в стиле Valheim (`RPIcon_skill_tree_tab.png`) и бейджем свободных очков / прорыва.
- **Склад Мастерской и загрузка из сундуков (`[00. Modules] EnableWorkshopChestCrafting`):**
  - Автоматический расход ресурсов из ближайших сундуков при крафте, улучшении, строительстве и зачаровании душ, а также быстрая полная загрузка печей, углежогов, эйтр-очистителей, костров, кухни и баллист по **`Shift + E`**.
- **Расширенное земледелие, свободная стройка и Светлячок (`EnableHomesteadFarming`, `EnableFreeBuilding`, `EnableEnhancedWisplight`):**
  - Вкладки культиватора **«Культуры»** и **«Декор»** с посадкой ягодных кустов, грибниц, трав, цветов, саженцев деревьев и декора, ростом `30 мин.` в любом биоме и постоянным удалением спавнеров веток/камней.
  - Свободное строительство в обычных/очищенных подземельях и защищённых зонах (с защитой активных Проклятых подземелий и здания Казино двергов).
  - Увеличенный радиус рассеивания тумана у Светлячка, меча Туманника и Факелов светлячка.
- **Ускоренный запуск игры (`[00. Modules] EnableFastStartup`):**
  - Пропуск ванильной вступительной заставки и логотипов, снятие искусственной 8-секундной задержки спавна и многопоточная предзагрузка 3D-мешей.
- **Полировка Казино двергов:**
  - **16 новых отрисованных викингских фишек-медальонов** (`Chip_1`..`Chip_1000000`, чистые основы и иконка `CasinoChip_Icon.png`).
  - Исправлен поворот НПС, полностью скрыты встроенные посохи/свечение у магов-двергов, обновлены тексты под одноэтажный зал, устранено проваливание камеры в край стола (`nearClipPlane = 0.04`) и убрано мерцание текста на доске доходов казино (SDF TMP).

---

## [1.2.0] — 2026-12-18

### English
- **New Expansion Module — Mistlands Dvergr Casino (`[07. Dvergr Casino]`):**
  - **Unique Mistlands Sanctuary & Global Map Discovery:** Generates a protected Dvergr Casino hall inside a Haldor-style magic forcefield barrier (repelling monsters, clearing mist, and broadcasting its map pin to all players upon discovery).
  - **Vegasir — Cashier & Personal Chip Bank (`1:1` Exchange & `999,999` Stacks):** Buy and cash out **Dvergr Casino Chips** (`CasinoChip`, `1 Chip = 10 Coins`, `0%` fee), store unlimited chips safely in **Vegasir's Personal Bank Vault**, and stack both Coins and Casino Chips up to **`999,999`** per slot (with lossless 32-bit `ItemData` serialization across relogs) across **16 chip denominations** (`1` up to `1,000,000`).
  - **5 Interactive 3D Multiplayer Casino Games (`Croupir`):**
    - **Texas Hold'em Poker (Standard `10 – 10,000` & VIP High-Stakes `1,000+` Unlimited):** Switchable table modes (+ dedicated `CasinoTable_PokerVIP` Hammer piece), 100% zero-knowledge GTO/pot-odds AI Dealer, live 4-seat status & translucent folded-bet indicators, concentric UV-matched 3D betting rings, repeat-bet support, and full 5-card Flush kickers.
    - **Blackjack «21»:** Direct 3D tabletop circle betting with independent **Perfect Pairs** (`5:1 / 10:1 / 25:1`) and **21+3** (`5:1` to `100:1`) side-bet circles, **Split**, **Double Down**, **Insurance**, **Late Surrender**, sequential card dealing, and built-in rules guide.
    - **Classic 40-Square 3D Tabletop Monopoly:** Hopping 3D pawns, straight-landing twin 3D dice, toggleable Top-Down camera (`[V]`), interactive 3D square inspection (`Esc` closes card), illustrated *Chance* & *Community Chest* cards, independent **Dealer** & **Bot** AI toggles (`x5` / `x3` profit multiplier counting **100% of owned streets, houses & hotels**), revisit-only `+1` house/hotel building, `+50%` seller-proceeds auctions, 15s end-turn timer, player/AI trading, and confirmation modals.
    - **European Roulette (`0–36`) & Eitr Mechanical Slots (`~98.7%` RTP):** Centered 3D spinning roulette wheel & orbiting ivory ball; subdued non-blinding cyan Eitr crystal tubes and boosted slot reel odds (`3x 777` `x150` at exact `1 in 1,000`, frequent `x15 / x30 / x60` triples, and `x2` on any `2x Mead / Crown`).
  - **Hazardor's 4-Tab Relic Sanctum & Casino Earnings Board:**
    - **4 Tabs:** *Sacred Idols* (`32` Blessed & Destruction Idols, `5/5` stock per biome), *Enchant Trophies* (`7` mob trophies, `x1 / x5`), *Boss Trophies* (`7` Forsaken Boss trophies `3,000 – 40,000` Chips, `1/1` stock unlocked strictly after defeating each Boss), and *Gemstones* (Ashlands post-Fader & Deep North post-Frozen King, `5/5` stock), plus a **`10,000`-Chip Refresh Entire Assortment** header button and `-15%` discount for Beggar's *Fortune's Favorite* (`b2`).
    - **Casino Earnings Notice Board:** Live 3D wall board tracking total house profit and per-player ledger across all games.
- **Forge of Potential — Custom & Enchanted Weapon Break Salvage Fix:**
  - Fixed a bug where custom/modded weapons (such as Primal Dual Axes) breaking during a failed upgrade at the Forge of Potential returned `0` crafting materials or Boss Soul enchantment trophies.

### Русский
- **Новый крупный модуль — Казино двергов в Туманных землях (`[07. Dvergr Casino]`):**
  - **Защищённый купол и общая метка на карте:** Уникальный игорный зал двергов под магическим барьером (отталкивает монстров, рассеивает туман и синхронизирует метку на карте у всех игроков на сервере).
  - **Вегасир — Касса `1:1` и Личный Банк фишек (стаки до `999 999`):** Обмен золота на **Фишки казино двергов** (`CasinoChip`, `1 фишка = 10 монет` без комиссии), хранение фишек на личном счету в **Банке Вегасира**, **16 номиналов фишек** (от `1` до `1 000 000`) и стаки фишек/золота по **`999 999`** в ячейке с полной 32-битной сохранностью при перезаходе.
  - **5 интерактивных 3D-игр с видом от первого лица за столом (`Крупьир`):**
    - **Техасский Холдем Покер («Обычный: 10 – 10 000» и «★ VIP: от 1 000, без лимита»):** Переключатель лимитов в шапке стола (+ отдельный VIP-стол `CasinoTable_PokerVIP`), честный GTO ИИ-дилер без подглядывания карт, плашки ставок всех 4 мест с полупрозрачной подсветкой паса, идеально отцентрированные 3D-кольца ставок, кнопка повтора ставки и показ всех 5 карт при флеше.
    - **Блэкджек «21»:** Раздельные ставки кликом прямо по 3D-кругам на сукне, боковые ставки **«Пара»** (`5:1 / 10:1 / 25:1`) и **«21+3»** (`5:1 .. 100:1`), **Сплит**, **Удвоение**, **Страховка**, **Сдача карт** и встроенная памятка правил.
    - **Настольная 3D-Монополия (40 полей):** Прыгающие по клеткам пешки, ровно падающие 3D-кубики, режим **«📷 Вид сверху [V]»**, клик по любому полю с карточкой собственника (`Esc` закрывает только карточку), иллюстрированные колоды *«Шанс ?»* и *«Казна»*, раздельное включение **Дилера** и **Бота** (`x5` / `x3` от прибыли со **100% учётом всех купленных улиц, домов и отелей**), постройка `+1` дома/отеля строго при повторном шаге на улицу, аукционы `+50%` в пользу продавца, таймер хода `15с`, сделки и окна двойного подтверждения.
    - **Европейская Рулетка (`0–36`) и Механический Эйтр-Слот (`~98.7%` отдачи):** Выровненное 3D-колесо рулетки и шарик; мягкое неслепящее свечение эйтр-трубок слота и повышенные шансы выплат (джекпот `3x 777` `x150` — ровно `1 на 1 000`, частые комбинации `x15 / x30 / x60` и `x2` за любые `2x Мёда / Короны`).
  - **Лавка реликвий Азартора (4 вкладки) и Доска доходов казино:**
    - **4 вкладки:** *Священные Идолы* (`32` Благословенных и Разрушения, запас `5/5`), *Трофеи для чар* (`7` трофеев мобов `x1 / x5`), *Трофеи боссов* (`7` голов боссов за `3 000 – 40 000` фишек, лимит `1/1`, открываются строго после убийства босса) и *Самоцветы* (Пепельные земли и Дальний Север, `5/5`), кнопка **«⟳ Обновить ассортимент (10 000)»** в шапке и скидка `-15%` для таланта Нищего *«Любимец Фортуны»* (`b2`).
    - **Доска объявлений казино:** Настенная 3D-доска рядом с Азартором со статистикой заработка казино на игроках.
- **Кузница возможностей — исправление возврата ресурсов при поломке:**
  - Исправлена ошибка, из-за которой при поломке модового и зачарованного оружия в Кузнице возможностей не возвращались ресурсы крафта и трофеи зачарования Души Босса.

---

## [1.1.2] — 2026-12-14

### English
- **Accelerated Branch Weapon Skill Mastery (`+100%` Weapon Skill XP Across All 6 Classes):**
  - Unlocking a class's Branch Specialization node (`a1` or `b1`) now grants **`+100%` faster weapon skill experience (`x2` leveling speed)** for that branch's signature weapons (`BranchWeaponMasteryXPBonus`, default `1.00`):
    - **Warrior:** Branch A (`a1`) — Dual-Wield & Light Melee; Branch B (`b1`) — Heavy Two-Handed Melee.
    - **Knight:** Branch A (`a1`) — Blocking & Clubs; Branch B (`b1`) — Blocking, Swords & Axes.
    - **Thief:** Branch A (`a1`) — Knives, Unarmed/Claws & Sneak; Branch B (`b1`) — Knives & Unarmed/Claws.
    - **Hunter:** Branch A (`a1`) — Bows & Crossbows; Branch B (`b1`) — Spears & Polearms.
    - **Sorcerer:** Branch A (`a1`) — Elemental Magic; Branch B (`b1`) — Blood Magic.
    - **Beggar:** Increased passive **Ineptitude** skill XP penalty from `-50%` to **`-75%`** (`IneptitudeSkillXPPenaltyV4`), while unlocking **Awakening of Talent** (`a3` in Branch A) removes the penalty completely and grants **`+100%` faster leveling** for all combat weapon skills.
- **The Queen Soul Enchantment Resource Adjustment:**
  - Changed the mob trophy required for **The Queen's Soul Enchantment** from *Seeker Soldier Trophy* (`TrophySeekerBrute`) to regular **Seeker Trophy** (`TrophySeeker`).
- **Expanded Upgrade Idol Drop Loop (Starred Monsters & Sealed Cursed Dungeons):**
  - Hostile **`1★`** (`3%` default) and **`2★+`** (`8%` default) monsters can now drop regional vanilla Upgrade Idols (`Upgrader{tier}Weapon` / `Upgrader{tier}Armor`).
  - Cleansing a **Sealed Cursed Dungeon** for the first time now guarantees **`1x` regional Blessed Upgrade Idol** (`CursedDungeonGuaranteedBlessedIdol = true`).

### Русский
- **Ускоренная прокачка профильного оружия по веткам (`+100%` опыта навыка у всех 6 классов):**
  - Первый узел специализации выбранной ветки (`a1` или `b1`) теперь даёт **`+100%` к опыту профильного оружия (`x2` скорость прокачки навыка)** (`BranchWeaponMasteryXPBonus = 1.00`):
    - **Воин:** Ветка А (`a1`) — парное и лёгкое ближнее оружие; Ветка Б (`b1`) — тяжёлое двуручное оружие.
    - **Рыцарь:** Ветка А (`a1`) — блокирование и булавы; Ветка Б (`b1`) — блокирование, мечи и топоры.
    - **Вор:** Ветка А (`a1`) — ножи, кулаки/когти и скрытность; Ветка Б (`b1`) — ножи и кулаки/когти.
    - **Охотник:** Ветка А (`a1`) — луки и арбалеты; Ветка Б (`b1`) — копья и древковое оружие.
    - **Колдун:** Ветка А (`a1`) — стихийная магия; Ветка Б (`b1`) — магия крови.
    - **Нищий:** штраф пассивного эффекта **«Бездарность»** увеличен с `-50%` до **`-75%`** (`IneptitudeSkillXPPenaltyV4`), а изучение таланта **«Пробуждение Таланта»** (`a3` в Ветке А) полностью снимает штраф и даёт **`+100%` к скорости прокачки** любого боевого оружия.
- **Ресурс зачарования Души Королевы:**
  - Для зачарования оружия Душой Королевы вместо редкого трофея Солдата-искателя теперь требуется обычный **Трофей Искателя** (`TrophySeeker`).
- **Расширенное получение Идолов улучшения (Звёздные монстры и Проклятые подземелья):**
  - Со звёздных враждебных существ **`1★`** (`3%`) и **`2★+`** (`8%`) теперь могут выпадать региональные ванильные Идолы улучшения (`Upgrader{tier}Weapon` / `Upgrader{tier}Armor`).
  - Первое очищение **Запечатанного Проклятого подземелья** теперь гарантированно даёт **`1x` региональный Благословенный Идол** (`CursedDungeonGuaranteedBlessedIdol = true`).

---

## [1.1.1] — 2026-12-13

### English
- **18 New Hand-Painted Norse Cutout Icons (`160x160` PNG):**
  - Replaced all remaining procedural/legacy icons with high-contrast dark-fantasy Norse painted silhouettes featuring clean cutouts and `100%` opaque interiors (zero sky bleed-through in HUD): all **6 Combat Injuries** (*Bleeding Wound*, *Hamstrung*, *Armor Sunder*, *Winded*, *Eitr Burn*, *Swamp Rot*), **Scroll of Rebirth**, Beggar's **Ineptitude** passive, dedicated **Warrior Class Emblem**, **Blood Harvest Totem Field** HUD buff icon, and all **8 HUD Armor Shield & Class Stack Indicators** (Warrior Sword, Hunter normal & `x2` Arrows, Sorcerer normal & `0`-Eitr Staves, Thief Daylight Sun & Night Shroud Moon).
- **Smooth Non-Pixelated Skill & Relic VFX (`RPEvolutionVfx`):**
  - Replaced untextured square particle bursts across all **6 Class Evolution Trees** and **Class Level-Up Breakthroughs** with smooth `128x128` radial Gaussian glow sparks, organic Perlin-warped mist clouds, and soft-feathered expanding ground light waves (`Additive` & `Alpha Blend` with smooth `ColorOverLifetime` fade and `SizeOverLifetime` tapering).
- **Sorcerer Necromancer — Dead Raiser (`StaffSkeleton`) Max Skeletons Fix:**
  - Fixed *Bone Legion* (`+1`) and *Lord of Bones & Blood* (`+2` total) so **Dead Raiser** reliably summons **`2 / 3` Skeletons at Staff Level 1** (up to **`5 / 6` Skeletons at Staff Level 4**) in both solo play and dedicated-server multiplayer by writing the boosted cap directly into cloned `SpawnAbility.m_levelUpSettings` (`ZDOVars.s_maxInstances`) and enforcing the floor in `Tameable.UnsummonMaxInstances`, plus applying `+50%` Max HP & `+25%` move speed immediately on summon.

### Русский
- **18 новых живописных скандинавских иконок (`160x160` PNG без рамки и просвечивания):**
  - Все оставшиеся программные и старые значки заменены на детализированные вырезанные иконки со `100%` плотной серединой (небо и трава не просвечивают в HUD): все **6 Боевых Травм** (*Рваная рана*, *Простреленное сухожилие*, *Раскол брони*, *Выбитое дыхание*, *Ожог Эйтра*, *Заражение*), **Свиток Перерождения**, пассивка Нищего **«Бездарность»**, отдельная **эмблема класса Воина**, иконка баффа **«Поле Кровавого Тотема»** и все **8 HUD-значков щита брони и классовых стаков** (меч Воина, обычная и `x2` стрелы Охотника, обычный и `0`-Эйтр посохи Колдуна, Солнце и Луна Вора).
- **Плавные визуальные эффекты умений без квадратных пикселей (`RPEvolutionVfx`):**
  - Убраны квадратные нетекстурированные частицы со всех анимаций умений, реликвий `[Z]`, ультимейтов и повышения уровня во всех **6 классах**: добавлены мягкие `128x128` текстуры радиального свечения, клубящейся Perlin-дымки и плавных световых колец с мягким затуханием.
- **Исправление лимита скелетов «Воскрешателя» (`StaffSkeleton`) у Некроманта:**
  - Исправлена работа талантов *«Костяной Легион»* (`+1`) и *«Владыка Костей и Крови»* (`+2` суммарно): теперь «Воскрешатель» 1-го уровня стабильно призывает и держит **`2 / 3` скелетов** (и до **`5 / 6` скелетов** на 4-м уровне посоха) как в одиночной игре, так и на выделенных серверах — лимит записывается напрямую в `ZDOVars.s_maxInstances` через клонированный `SpawnAbility.m_levelUpSettings` и подстрахован в `Tameable.UnsummonMaxInstances`, а бонус `+50%` здоровья применяется мгновенно при призыве.

---

## [1.1.0] — 2026-11-30

### English
- **Class Evolution Constellation & 7-Level Progression System (`7` Levels, `11` Nodes per Tree):**
  - Added **7-Level Class XP & Elite Trophy Breakthrough Progression** (`250 -> 400 -> 1,250 -> 6,000 -> 25,000 -> 100,000 -> 400,000` XP across Black Forest -> Ashlands, gated at `100%` XP by sacrificing `1x` regional Elite Trophy: *Greydwarf Brute*, *Forest Troll*, *Draugr Elite*, *Stone Golem*, *Fuling Berserker*, *Gjall*, *Morgen*, with `40m` party XP sharing, a sleek **Hotbar `1–8` Class XP Bar** that auto-hides at Max Level 7, and unlocked levels preserved across Respecs & Rebirth Scrolls).
  - Added the **Class Evolution Constellation UI** (`Tab` inventory button + configurable hotkey `K`, plus a **`[Skill Tree]` preview button** inside Class Selection), Coin-based **Talent Respec** (`250` Coins default), and `rpclass [tree | resettree | level <0-7> | xp <n> | points <n>]` admin commands.
  - Standardized all **`66` Class Talent Nodes**, **`18` Class Status Effects**, **`6` Combat Injuries**, and **Blood Totem Aura** to a unified structured RPG tooltip standard, and updated **Yagluth Soul Enchantment** mob trophy requirement from *Fuling Shaman* to **Deathsquito Trophy** (`TrophyDeathsquito`).
  - Added **HUD Active Class Relic `[Z]`** indicator tucked directly beside the Forsaken Power `[F]` slot (ignoring `Alt+Z` / `Ctrl+Z` combinations for *ExtraSlots* compatibility).
- **Full 11-Node Warrior Skill Tree (`Berserker Rage` `[Z]`):**
  - Active Relic **`Berserker Rage` on `[Z]`** (`30s` duration, `10 min` cooldown, early cancel on second `[Z]`): grants **`x2` (`+100%`) melee physical damage** and **`+25%` melee attack speed** at `-30%` Total Armor; Tier II (*Awakening: Vampiric Rage*) keeps `-30%` Armor while adding **`+15%` melee lifesteal** and **complete Stagger immunity**.
  - Implemented **Branch A — Fury Berserker** (*Whirlwind of Twin Blades*, *Wounded Beast's Thirst*, *Torn Arteries*, *Immortal Berserker*) and **Branch B — Titan Crusher** (*Weight of Steel*, *Sundering Swing*, *Executioner of Champions*, *Titan of Ragnarok*), with synced `[Berserker]` / `[Titan]` overhead subclass titles.
- **Full 11-Node Knight Skill Tree:**
  - Implemented **Active Relic `Ultimate Defense` on `[Z]`** (`30s` duration, `10 min` cooldown: instant `+100 HP` & `+100 Stamina`, `12m` enemy & Champion Taunt, `+200%` of current Armor (`x3`), knockback immunity, early cancel on second `[Z]`; immobile with no jump/dodge at Tier I, and **`-50%` movement speed** with *Awakening: Walking Bastion* at Tier II).
  - Implemented **Branch A — Iron Bastion** (*Living Fortress* `-25%` block stamina & `50%` projectile ricochet, *Shoulder to Shoulder* `8m` `+15%` ally armor aura & `-15%` elemental damage taken, *Crushing Retaliation* `60%`-armor shield shockwave every 3 blocks, and *Unbreakable Colossus* granting **Tower Shields `1.5x` Perfect Parry** + shield-up knockback & Combat Injury immunity) and **Branch B — Templar of Light** (*Blessed Riposte* `+12 HP`/`+15` Stamina on parry & `+45%` staggered damage, *Purifying Steel* `+20%` armor melee damage + `+15%` Spirit vs Undead, *Tempered in Wounds* debuff cleanse & `-50%` injury duration on parry, and *Paladin of Ash and Light* `8m` Golden Nova healing allies `8%` Max HP & blasting foes for `50%` of armor), with synced `[Colossus]` / `[Paladin]` overhead subclass titles.
- **Full 11-Node Thief Skill Tree:**
  - Implemented **Active Relic `Ultimate Evasion` on `[Z]`** (`30s` duration, `10 min` cooldown: reduces enemy, Champion, and Boss hit chance to **`60%`** — `40%` full Evasion negating damage, stagger, knockback, and Combat Injuries — upgraded with **`+25%` movement speed** via *Awakening: Shadow Stride*).
  - Implemented **Branch A — Nightblade** (*Lethal Leap* `+35%` Knife/Claw secondary lunge distance & always counting as backstab, *Phantom Dodge* `+15` Stamina & `+50%` next melee hit after dodging near threats, *Mark of the Dark Brotherhood* `30%` physical resistance pierce & `15%` lifesteal on backstabs, and *Lord of the Eclipse* activating *Night Shroud* at `100%` in Dungeons/Storms & `50%` in Daylight + `+12%` passive Evasion) and **Branch B — Venom Alchemist** (*Envenomed Blades* `5s` Neurotoxin & `-15%` enemy outgoing damage, *Shadow Marauder* pickpocketing Coins on backstab vs `1★+`/Champions + `+35%` Coins & `+20%` Trophy drop chance, *Surgical Incision* `4s` Bleed + `60%` Undead Poison Immunity pierce + `+20%` damage vs afflicted targets, and *Plague Reaper* `6m` Plague Detonation on secondary attack), with synced `[Assassin]` / `[Plagueblade]` overhead subclass titles.
- **Full 11-Node Hunter Skill Tree (`Dead Eye` `[Z]`):**
  - Implemented **Active Relic `Dead Eye` on `[Z]`** (`30s` duration, `10 min` cooldown, early cancel on `[Z]`): `+45%` ranged & thrown spear damage, `+50%` bow draw & crossbow reload speed, and `100%` free ammo at `-20%` move speed; Tier II (*Awakening: Piercing Sight*) removes the `-20%` move speed penalty and causes arrows/bolts to **pierce the first enemy hit**.
  - Implemented **Branch A — Sniper** (*Taut Bowstring* `+30%` velocity & up to `+25%` distance damage, *Piercing Shot* full-line combo pierce & `35%` passive free ammo, *Rapid Bolt-Action* `+25%` crossbow reload & `-1` stack on miss, and *Celestial Marksman* `x2` shot every 3rd hit + `4.5m` Celestial Arrow Volley & `25%` slow) and **Branch B — Huntmaster** (*Returning Harpoon* `+30%` thrown spear damage & instant return to hand, *Hunting Snares* `3s` bear-trap root on dodge, *Master of the Wild Trail* polearm mastery + `2x` faster Wet recovery + `+30%` damage vs slowed/snared foes, and *Fury of the Wild Hunt* `6m` spear lightning, `+20%` speed after spear hits, and `5s` bleeding traps), with `[Sniper]` / `[Huntmaster]` overhead titles.
- **Full 11-Node Sorcerer Skill Tree (`Arcane Shield` `[Z]`):**
  - Implemented **Active Relic `Arcane Shield` on `[Z]`** (`30s` duration, `10 min` cooldown): instantly restores `+100` Eitr, reduces incoming damage by `30%`, and redirects the remaining `70%` into Eitr (`1` Eitr = `2.5` damage); Tier II (*Awakening: Enlightenment*) adds **`+35%` Magical Damage** and **`-50%` spell Eitr cost**.
  - Implemented **Branch A — Elemental Archon** (*Staff Resonance* `+15%` staff damage & `+20%` projectile speed/AoE, *Double Eitr Echo* `+40%` free-cast spell damage, *Elemental Convergence* `+20%` elemental damage taken for `6s`, and *Supreme Archon* every 4th cast free + `+35%` Eitr regen + `-15%` damage taken above `50%` Eitr) and **Branch B — Blood Necromancer** (*Bone Legion* `+1` max Skeleton & `-20%` Blood Magic Eitr/HP costs, *Blood Covenant Bonds* `+30%` Skeleton damage & `+25` Armor ward from Staff of Purification #2, *Blood Totem Reaper* `15%` Skeleton lifesteal to Sorcerer & `5m` Poison/Spirit corpse explosion, and *Lord of Bones & Blood* another `+1` max Skeleton (`+2` total!), `+50%` Skeleton HP & `+25%` speed, and `+35%` Blood Harvest Totem #5 duration & radius), with `[Archon]` / `[Necromancer]` overhead titles.
- **Full 11-Node Beggar Skill Tree (`Short Rest` `[Z]`):**
  - Implemented **Active Relic `Short Rest` on `[Z]`** (`10 min` cooldown, BG3-inspired AoE hearth rest): grants all players within **`12m`** the **Rested** buff for **`8 min`** and restores **`50%`** of Max Health, Eitr & Stamina; Tier II (*Awakening: Long Rest*) upgrades the radius burst to **`20 min` Rested** and **`100%` Health, Eitr & Stamina** restore!
  - Implemented **Branch A — Wandering Sage** (*Campfire Stew*: active foods keep `100%` stats without decaying + `-25%` Mead potion cooldowns; *Feast of Three Essences*: `+30%` Iron Stomach food stats & `+15%` all damage when nourished by all 3 food pools; *Talent Awakening*: completely lifts the *Ineptitude* `-50%` Skill XP curse & cuts death skill loss by `50%`; and *Nameless Chosen*: `+12%` damage dealt, `-12%` damage taken, `+45%` Iron Stomach food stats) and **Branch B — Relic Seeker** (*Treasure Instinct*: `+75` carry weight & `-35%` item durability drain; *Fortune's Favorite*: Champions drop `+35%` more Coins & `+35%` higher Blessed Idol chance, Soul Cauldron returns `75%` Mob Trophies & `50%` Boss Trophy chance; *Gold Rush*: `+2%` damage & `+2` Armor per `100` Coins up to `+20%` / `+20`; and *Relic King*: `+25%` Boss Soul Weapon Enchantment damage & `35%` chance not to consume Idols during Forge upgrades), with `[Chosen]` / `[Relic King]` overhead titles.

### Русский
- **Система Эволюции и 7-уровневой Прокачки Классов (`7` уровней, созвездия из `11` узлов):**
  - Введена **7-уровневая прокачка Опыта Класса и Прорыва Трофеями** (`250 -> 400 -> 1 250 -> 6 000 -> 25 000 -> 100 000 -> 400 000` XP от Чёрного леса до Пепельных земель с общим опытом группы в `40 м`, шкалой **Опыта Класса прямо над слотами `1–8` хотбара**, автоскрытием на `7` уровне и сдачей элитных трофеев в окне Древа `[K]`: *Грейдворф-дикарь*, *Лесной тролль*, *Элитный драугр*, *Каменный голем*, *Фулинг-берсерк*, *Гьялл*, *Морген*; уровни сохраняются при сбросе ветки и смене класса).
  - Добавлено интерактивное окно **«Древо Класса»** для всех `6` классов (кнопка в инвентаре `Tab`, клавиша `K`, предпросмотр **«Древо умений»**), сброс за монеты (`250`) и команды `rpclass [tree | resettree | level <0-7> | xp <число> | points <число>]`.
  - Все **`66` узлов древ**, **`18` классовых эффектов**, **`6` Боевых Травм** и **Поле Кровавого Тотема** переписаны в едином структурированном RPG-стандарте на русском языке; для чар **Души Яглута** трофей шамана заменён на **Трофей комара смерти** (`TrophyDeathsquito`).
  - На HUD вплотную к слоту Силы Павших `[F]` добавлена иконка **Классовой Реликвии `[Z]`** (игнорирует `Alt+Z` / `Ctrl+Z` для совместимости с *ExtraSlots*).
- **Полное Древо Умений Воина (`Berserker Rage` `[Z]`):**
  - **Активная Реликвия `Berserker Rage` на `[Z]`** (`30 сек.`, КД `10 мин.`, отмена повторным `[Z]`): даёт **`x2` физ. урона в ближнем бою** и **`+25%` скорости атаки** при `-30%` общей брони; Тир II (*Пробуждение: Ярость Берсерка*) сохраняет `-30%` брони, добавляя **`+15%` вампиризма** и иммунитет к ошеломлению.
  - **Ветка А — «Берсерк Ярости»** (*Вихрь Парных Клинков*, *Жажда Раненого Зверя*, *Рваные Артерии*, *Бессмертный Берсерк*) и **Ветка Б — «Крушитель Титанов»** (*Тяжесть Стали*, *Раскалывающий Замах*, *Палач Чемпионов*, *Титан Рагнарёка*), включая теги `[Берсерк]` / `[Титан]`.
- **Полное Древо Умений Рыцаря (`Ultimate Defense` `[Z]`):**
  - **Активная Реликвия `Ultimate Defense` на `[Z]`** (`30 сек.`, КД `10 мин.`): мгновенно восстанавливает `+100 HP` и `+100` выносливости, провоцирует врагов и Чемпионов в радиусе `12 м`, даёт **`+200%` от нынешней брони (`x3`)** и иммунитет к отбрасыванию (на Тире I нельзя двигаться, прыгать и кувыркаться, а с *«Пробуждение: Шагающий Бастион»* можно двигаться со скоростью **`-50%`**).
  - **Ветка А — «Железный Бастион»** и **Ветка Б — «Храмовник Света»**, включая теги `[Колосс]` / `[Паладин]`.
- **Полное Древо Умений Вора (`Ultimate Evasion` `[Z]`):**
  - **Активная Реликвия `Ultimate Evasion` на `[Z]`** (`30 сек.`, КД `10 мин.`): снижает шанс попадания врагов, Чемпионов и боссов до **`60%`** (`40%` полное уклонение), а с *«Пробуждение: Поступь Тени»* даёт ещё **`+25%` к скорости бега**.
  - **Ветка А — «Ночной Клинок»** и **Ветка Б — «Алхимик Ядов»**, включая теги `[Ассасин]` / `[Чумной Клинок]`.
- **Полное Древо Умений Охотника (`Dead Eye` `[Z]`):**
  - **Активная Реликвия `Dead Eye` на `[Z]`** (`30 сек.`, КД `10 мин.`): `+45%` урона луков/арбалетов/метательных копий, `+50%` скорости натяжения/перезарядки и `100%` экономия стрел при `-20%` скорости бега; Тир II снимает замедление и даёт пробитие 1-й цели насквозь.
  - **Ветка А — «Снайпер»** и **Ветка Б — «Повелитель Дикой Охоты»**, включая теги `[Снайпер]` / `[Егерь]`.
- **Полное Древо Умений Колдуна (`Arcane Shield` `[Z]`):**
  - **Активная Реликвия `Arcane Shield` на `[Z]`** (`30 сек.`, КД `10 мин.`): мгновенно даёт `+100` Эйтра, гасит `30%` урона и поглощает остальные `70%` за счёт Эйтра (`1` Эйтр = `2.5` урона); Тир II добавляет **`+35%` магического урона** и **`-50%` траты Эйтра**.
  - **Ветка А — «Архонт Стихий»** и **Ветка Б — «Кровавый Некромант»**, включая теги `[Архонт]` / `[Некромант]`.
- **Полное Древо Умений Нищего (`Короткий отдых` `[Z]`):**
  - **Активная Реликвия `Короткий отдых` на `[Z]`** (КД `10 мин.`): все игроки в радиусе **`12 м`** получают **«Бодрость» на `8 мин.`** и восстанавливают **`50%` макс. HP, Эйтра и выносливости**; Тир II (*Пробуждение: Долгий привал*) даёт **«Бодрость» на `20 мин.`** и восстанавливает **`100%` всех ресурсов**!
  - **Ветка А — «Путник и Самоучка»** (*Походный Котелок*: еда не слабеет со временем + `-25%` КД зелий; *Пир Трёх Стихий*: `+30%` бонус еды и `+15%` урона при всех 3 баффах от еды; *Пробуждение Таланта*: снимает `-50%` опыта «Бездарности» и режет потерю навыков при смерти вдвое; *Безымянный Избранный*: `+12%` урона, `-12%` входящего урона, `+45%` бонус еды) и **Ветка Б — «Искатель Реликвий»** (*Нюх на Сокровища*: `+75` веса и `-35%` износа снаряжения; *Любимец Фортуны*: `+35%` монет и шанс Идола с Чемпионов + `75%` / `50%` возврата трофеев из Котла Душ; *Золотая Лихорадка*: `+2%` урона и `+2` брони за каждые `100` монет до `+20%` / `+20`; *Король Реликвий*: `+25%` урона чар Душ Боссов и `35%` шанс не потратить Идол при улучшении), включая теги `[Избранный]` / `[Король Дорог]`.

---

## [1.0.9] — 2026-11-27

### English
- **Staff 3 — Censer of Restless Spirit (`StaffSwamp`) Rework:**
  - Base damage set to **`5` Poison + `5` Spirit** (`0` per upgrade level); upgrading the staff now scales enemy movement slow inside the cloud: **`10% / 15% / 20% / 25%`**, capped strictly at **`25%` max**.
  - Restored genuine **ticking Poison & Spirit DoT effects** (`SE_Poison` & `SE_Burning` spirit ticks + VFX) while keeping full **damage resistance & immunity stripping** on all enemies and bosses inside the cloud.
  - Fixed Boss Soul elemental attributes (such as **Frost** from *Moder*) on `StaffSwamp` so each cloud pulse deals typed elemental damage and applies reliable **Frost chill & slow (`SE_Frost`)**.
- **Staff 2 (`StaffBlackForest`) & Staff 5 (`StaffPlains`) Necromancy Synergy (`StaffSkeleton` — Dead Raiser):**
  - **Staff of Purification (`StaffBlackForest`)** now cleanses negative status effects and restores **`+30 / +40 / +50 / +60 HP`** to friendly **summoned skeletons** from *Dead Raiser* within `10m` (`x1.5` stronger — **`+45 / +60 / +75 / +90 HP`** — inside or lingered by the Blood Totem field).
  - **Staff of Blood Harvest (`StaffPlains`)** Blood Totem field now grants all its buffs to friendly **summoned skeletons** as well (`+10%` movement speed, active HP regeneration every `2s` while injured, `-30%` resource costs, and `x1.5` Purification healing; timerless inside and `5s` linger on exit).
- **Dead Raiser (`StaffSkeleton`) Boss Soul Enchant Buff:**
  - Raised Boss Soul attribute bonus on *Dead Raiser* from `+3` to **`+5` per enchant level** (`+5 / +10 / +15 / +20 / +25` per skeleton strike; `+3.5 / +6.5 / +10 / +13 / +16` per element on dual-boss souls).

### Русский
- **Переработка 3-го посоха — «Кадило Беспокойного Духа» (`StaffSwamp`):**
  - Базовый урон зафиксирован на **`5` ядом и `5` духом** без роста урона от заточки; прокачка посоха теперь увеличивает замедление врагов в облаке: **`10% / 15% / 20% / 25%`** (жёсткий максимум по прокачке — **`25%`**).
  - Возвращён полноценный **тикающий урон ядом и духом** с визуальными эффектами горении духа и отравления, при полном сохранении **среза всех сопротивлений и иммунитетов** у врагов и боссов.
  - Исправлена работа чар душ боссов (включая **Холод** от *Матери*) на 3-м посохе: каждый импульс облака наносит стихийный урон чар и полноценно накладывает эффект **обморожения и замедления холодом (`SE_Frost`)**.
- **Синергия 2-го (`StaffBlackForest`) и 5-го (`StaffPlains`) посохов со скелетами «Воскрешателя» (`StaffSkeleton`):**
  - **Посох Очищения (`StaffBlackForest`)** теперь очищает негативные эффекты и лечит **призванных скелетов от «Воскрешателя»** в радиусе `10 м` на **`+30 / +40 / +50 / +60 HP`** (и в `1,5` раза сильнее — **`+45 / +60 / +75 / +90 HP`** — в поле Кровавого Тотема).
  - **Поле Кровавого Тотема (`StaffPlains`)** теперь даёт все свои баффы и **скелетам от «Воскрешателя»** (`+10%` к скорости бега, активную регенерацию HP каждые `2 сек.`, усиление отхила 2-го посоха `x1,5` и `5 сек.` действия после выхода из круга).
- **Усиление чар на «Воскрешателе» (`StaffSkeleton`):**
  - Бонус урона душ боссов для призванных скелетов увеличен с `+3` до **`+5` за уровень чар** (`+5 / +10 / +15 / +20 / +25` за удар скелета; на `1+1` даёт ровно `5`).

---

## [1.0.8] — 2026-11-27

### English
- **16 Blessed Idols (`BlessedUpgrader0Weapon..7Weapon` & `BlessedUpgrader0Armor..7Armor`):**
  - Drop with a **`10%` chance** (`ChampionBlessedIdolDropChance = 10%`) from slain **Hunt Champions**, matching the Champion's biome tier (`0` Wooden / Meadows up to `7` Bloodgold / Deep North; `50/50` Battle or Protection).
  - Preserves 100% of the original vanilla Idol sprite and 3D mesh while adding a **golden-yellow sacred outline** and soft golden ground glow.
  - **Forge of Potential Protection:** Appears as a dedicated `<Item> [Blessed]` row in the Forge of Potential's *Upgrade* tab when carried. Uses exact vanilla upgrade RNG, and on failure **never destroys your weapon or armor** — instead resetting its upgrade quality to **Level `1`** while preserving all Boss Soul enchantments.
- **16 Idols of Destruction (`DestructionUpgrader0Weapon..7Weapon` & `DestructionUpgrader0Armor..7Armor`):**
  - Drop with a **`25%` chance** (`BossDestructionIdolDropChance = 25%`) from slain **Main Biome Bosses** (*Eikthyr*, *The Elder*, *Bonemass*, *Moder*, *Yagluth*, *The Queen*, *Fader*, and the *Deep North Boss*; `50/50` Battle or Protection).
  - Preserves 100% of the original vanilla Idol sprite and 3D mesh while adding a **jagged crimson-red outline & destructive embers** around the silhouette.
  - **Risk-Free Upgrade Attempt:** Appears as `<Item> [Destruction]` in the Forge of Potential's *Upgrade* tab when carried. On failure, **neither breaks the item nor lowers its current upgrade level** — only the Idol of Destruction is consumed.

### Русский
- **16 Благословенных идолов (`BlessedUpgrader0Weapon..7Weapon` и `BlessedUpgrader0Armor..7Armor`):**
  - Выпадают с **`10%` шансом** (`ChampionBlessedIdolDropChance = 10%`) с убитых **Чемпионов Охоты** строго по региону Чемпиона (`0` Деревянный / Луга .. `7` Кроваво-золотой / Дальний Север; `50/50` боевой или защитный).
  - Полностью сохраняют оригинальный визуал ванильного идола, добавляя снаружи **желтоватую благословенную обводку** и золотистое свечение на земле.
  - **Защита от поломки в Кузнице возможностей:** при наличии идола в инвентаре во вкладке *«Улучшить»* появляется отдельная строка `<Предмет> [Благословенный]`. При любой неудаче предмет **НЕ уничтожается**, а лишь сбрасывает уровень улучшения до **`1`** (все чары душ боссов полностью сохраняются).
- **16 Идолов Разрушения (`DestructionUpgrader0Weapon..7Weapon` и `DestructionUpgrader0Armor..7Armor`):**
  - Выпадают с **`25%` шансом** (`BossDestructionIdolDropChance = 25%`) с **главных боссов биомов** (*Эйктюр, Древний, Масса Костей, Матерь, Яглут, Королева, Прородитель и босс Дальнего Севера*; `50/50` боевой или защитный).
  - Сохраняют оригинальный спрайт ванильного идола, окружённый снаружи **красной рваной обводкой и разрушительными искрами**.
  - **Безопасная попытка заточки:** во вкладке *«Улучшить»* Кузницы возможностей отображается строка `<Предмет> [Разрушение]`. При неудаче **не ломается ни пушка/броня, ни её текущий уровень** — просто сгорает попытка.

---

## [1.0.7] — 2026-11-26

### English
- **Soul Extraction Crystal (`SoulCrystalEmpty` — *Empty Soul Crystal*):**
  - Sold exclusively by **Hildir** for **`999` Coins** (`SoulCrystalTraderPrice = 999`), giving late-game and Champion-farmed Coins a permanent progression sink.
  - Custom 3D world-drop mesh and `128x128` inventory icon.
  - **Right-Click Soul Extraction Window (`SoulExtractionUI`):** Right-clicking an *Empty Soul Crystal* in your inventory opens a dedicated Valheim Woodpanel UI listing all enchanted weapons currently in your inventory with their quality/enchant badge, enchantment stats, and output preview (`-> Soul of Eikthyr I..V`).
  - **Weapon Durability Breakage & `3s` Elemental Backlash:** Extracting a soul strips the Boss Soul enchantment from the weapon, **breaks the weapon down to `0` durability** (repairable for free at a Forge/Workbench), inflicts a **`3s` debuff matching the Boss Soul's damage type** (*Lightning*, *Bleeding*, *Poison*, *Frost*, *Burning*, *Poison + Lightning*, or *Burning + Spirit*), consumes `1x` *Empty Soul Crystal*, and seals the soul inside a *Filled Soul Crystal*.
- **Filled Soul Crystals (`SoulCrystalFilled` — *Soul of <Boss> I..V*):**
  - Custom glowing 3D crystal mesh, `128x128` icon, and colored Roman numeral badge (`I..V`) in the inventory slot corner.
  - Dynamically titled and colored per Boss Soul and Tier (`I–V`), with exact trophy yield preview in its tooltip.
- **New Crafting Station — Soul Extraction Cauldron (`piece_soul_cauldron`):**
  - Built with the Hammer (*Crafting* tab, near Workbench): **`Tin x10`**, **`Copper x5`**, **`SurtlingCore x3`**, **`BoneFragments x10`**.
  - Custom 3D runic iron cauldron over a stone hearth with horned Norse skulls, swirling purple-cyan soul brew, balanced HDR glow, and a **self-stirring enchanted ladle** that continuously orbits & tilts in the brew.
  - **Progression-Gated Gray Soul Preview & Shattering:** Owned Soul Crystals appear at the top in full boss color, while unowned Soul Crystals (`I..V`) for defeated/unlocked bosses appear below in **muted grayscale** so you can inspect yields at any time:
    - **Guaranteed `50%` return of total invested mob trophies** (`SoulCauldronMobReturnPercent = 50%`: **`1 / 3 / 8 / 16 / 26`** mob trophies returned across Tiers `I..V`).
    - **`25%` chance to recover `1x` Boss Trophy** (`SoulCauldronBossReturnChance = 25%`).
- **Fixes & Polish:**
  - Fixed *Staff of Whispering Wind* (`StaffMeadows`) workbench upgrade filter intercepting Enchanting Table rows and mislabeling adjacent weapons.
  - Aligned *Moder's Crystal Altar* (`piece_enchant_ext_moder`) and *Yagluth's Eternal Flame* (`piece_enchant_ext_yagluth`) 3D meshes to exact `90°` axes and disabled `m_randomInitBuildRotation` on custom pieces.
  - Fixed all 5 custom Magic Staves rendering a duplicate overlapping mesh (`attach`) when dropped on the ground.
  - Exempted **Hildir's quest map table** from `NoVegvisir` so interacting with Hildir's map pins her 3 quest dungeons normally.

### Русский
- **Пустой кристалл душ (`SoulCrystalEmpty`):**
  - Продаётся эксклюзивно у **Хильдир** за **`999` монет** (`SoulCrystalTraderPrice = 999`), превращая монеты с Чемпионов в ценную валюту на всю игру.
  - Собственная 3D-модель предмета в мире и иконка `128x128`.
  - **Меню извлечения души по ПКМ (`SoulExtractionUI`):** нажатие ПКМ по *Пустому кристаллу душ* открывает окно со списком всех зачарованных пушек в инвентаре, их бонусами и предпросмотром результата (`-> Душа Эйктюра I..V`).
  - **Поломка оружия в `0` прочности и `3-секундный` дебафф стихии:** при извлечении чары снимаются с оружия, **само оружие ломается в `0` прочности** (остаётся в инвентаре и бесплатно чинится на кузнице/верстаке), на игрока на **`3 секунды` накладывается дебафф соответствующего типа урона** (*Молния*, *Рваная рана*, *Яд*, *Мороз*, *Горение*, *Яд + Молния* или *Горение + Дух*), тратится `1` пустой кристалл и выдаётся кристалл с душой.
- **Запечатанные кристаллы душ (`SoulCrystalFilled` — *Душа <Босса> I..V*):**
  - Собственная светящаяся 3D-модель, иконка `128x128`, цветная римская цифра уровня (`I..V`) в слоте инвентаря и динамическое название в цвет босса (*Душа Эйктюра I..V* .. *Душа Прородителя I..V*).
- **Новая станция — «Котёл для извлечения Душ» (`piece_soul_cauldron`):**
  - Строится молотком (вкладка *«Ремесло»*, рядом с верстаком): **`Олово x10`**, **`Медь x5`**, **`Ядро суртлинга x3`**, **`Обломки костей x10`**.
  - Кастомная 3D-модель рунического котла со смягчённым свечением и **зачарованной поварёшкой, которая сама помешивает варево по кругу**.
  - **Предпросмотр душ серым цветом и разбивание кристаллов:** имеющиеся в кармане кристаллы отображаются сверху в цвете босса, а отсутствующие души (`I..V`) открытых в мире боссов подсвечиваются **серым цветом**, как на Столе зачарования:
    - **Гарантированный возврат `50%` вложенных трофеев мобов** (`1 / 3 / 8 / 16 / 26` шт. за уровни `I..V`).
    - **`25%` шанс вернуть `1x` трофей самого босса**.
- **Исправления:**
  - Исправлен баг на Столе зачарования, из-за которого фильтр верстака для *Посоха Шепчущего Ветра* (`StaffMeadows`) сдвигал подписи соседнего оружия (например, Бронзовой алебарды).
  - Выровнены строго под **`90°`** 3D-модели *Кристального алтаря Моудер* (`piece_enchant_ext_moder`) и *Вечного пламени Яглута* (`piece_enchant_ext_yagluth`), а также отключён случайный стартовый поворот при постройке молотком.
  - Исправлено раздвоение 3D-модели у всех 5 новых посохов при выбрасывании на землю.
  - Исправлена неработающая **карта квестов на столе у Хильдир** (добавлено исключение в модуль `NoVegvisir`).

---

## [1.0.6] — 2026-11-25

### English
- **5th Staff — Staff of Blood Harvest (`StaffPlains`):**
  - Restored upgradable Totem lifetime by quality level: **`15 / 30 / 45 / 60s`** (`+15s` per upgrade level, Levels 1–4).
  - **Timerless Field Aura -> `5s` Exit Countdown:** While standing inside the Blood Totem's crimson rain circle, the *Blood Totem Aura* HUD icon displays **no countdown timer** at all; the moment you step outside the circle (or the totem expires), a **`5s` countdown timer** appears on the buff.
- **Class Block Power Balance:**
  - **Warrior:** Block Power penalty increased from `-10%` to **`-35%`**.
  - **Sorcerer:** Added **`-55%` Block Power** penalty.
- **Champion Crushing Blows (Knight-Exclusive Guard):**
  - **Only the Knight class** can block or parry attacks from Champions (and Curse Wardens). Any other class attempting to block or parry a Champion has **100% of their stamina drained**, suffers guard-break stagger, and takes the unblocked hit (`ChampionOnlyKnightCanBlock = true`).
- **Full Boss Soul Weapon Attributes Overhaul (`Weapon Attributes`):**
  - Replaced the flat `+10..+50` (`+20..+100` on dual-boss souls) bonus with a **progression- & archetype-scaled system** (`BaseDamagePercentPerLevelV2 = 7%` per level × weapon archetype factor) across **all vanilla and modded weapons**:
    - **3rd Staff (`StaffSwamp`):** `+1..+3.5` (Q1), `+1.5..+7` (Q2), `+2..+10.5` (Q3), `+3..+14` (Q4) per `2s` cloud tick (e.g., Q2 hits `~30` with Lv.3 Frost instead of `~80`).
    - **4th Staff (`StaffMountain` Railgun):** `+16..+81` (Q1), `+22..+110` (Q2), `+33..+165` (Q3), **`+44..+220`** (Q4) to match its `3.0–4.5s` immobile charge.
    - **1st Staff (`StaffMeadows`):** `+2..+9` (Q1) up to `+5..+25` (Q4).
    - **Summoning Staves Now Imbue Summons (Networked via ZDO):** *Dead Raiser* (`StaffSkeleton`, `+3..+15` per skeleton hit), *Staff of the Wild* (`StaffGreenRoots`, `+4..+20` on seed & root strikes), and *Trollstav* (`StaffRedTroll`, `+9..+45` on meteor & summoned troll hits vs non-players) are no longer useless with Boss Soul enchantments!
    - **Multi-Pellet / Rapid Vanilla Staves Fixed:** *Dundr* (`StaffLightning`, `0.80x` per pellet -> `+1.5..+7.5` × 12 pellets = `+18..+90` total instead of `+600`), *Staff of Frost* (`StaffIceShards`, `0.80x` -> `+1.5..+13.5` per shard), *Staff of Fracturing* (`StaffClusterbomb`, `0.75x` -> `+1.5..+9.5` per bomblet), *Staff of Embers* (`StaffFireball`, `0.85x` -> `+7..+41`).
    - **Melee & Ranged Archetypes:** Fast Knives & Claws (`0.75x`), Dual Axes (`0.80x`), Polearms/Atgeirs (`0.95x`), Standard 1H Swords/Maces/Axes/Spears (`1.00x`), 2H Sledges (`1.20x`), 2H Greatswords & Battleaxes (`1.25x`), Bows & Slow-Reload Crossbows (`1.35x`, Crossbows up to `+20..+99`).
    - **Dual-Attribute Late-Game Boss Souls (*The Queen*, *Fader*):** Grant **`65%` per element (`130%` combined total)** instead of `200%`.
    - **Non-Combat Exclusion:** Blocked Pickaxes, Butcher Knife, Torches, Scythe, stackable Bombs, and pure support staves (`StaffShield`, `StaffBlackForest`, `StaffPlains`) from wasting Boss Trophies.
  - **Enchanting Table UI & Station Icon Polish:**
    - Unenchanted weapons in your inventory are now visible in the Enchanting Table's *Craft* tab even without carrying a Boss Trophy — gated cleanly by **world boss progression** (`ZoneSystem` defeated boss key **or** having picked up that Boss Trophy at least once). Craftable recipes appear at the top in full color, while recipes missing trophies or station level are rendered in muted **grayscale**; fixed `4+X` badge alignment in the *Upgrade* tab so it never overlaps weapon names.
    - Fixed `CraftingStation.m_icon` and placement ghost cleanup on `piece_enchanting_table` so the custom Enchanting Table icon replaces the vanilla Artisan Table icon both in the Hammer required-station slot and inside the Enchanting Table UI header.

### Русский
- **5-й посох — Посох Кровавой Жатвы (`StaffPlains`):**
  - Возвращена прокачка времени жизни Кровавого Тотема по уровням посоха: **`15 / 30 / 45 / 60 сек.`** (`+15 сек.` за уровень, ур. 1–4).
  - **Бафф без таймера в круге -> таймер `5 сек.` при выходе:** пока вы находитесь внутри круга кровавого дождя, иконка ауры висит **вообще без цифр таймера**; как только вы выходите из круга (или тотем исчезает), на иконке запускается обратный отсчёт **`5 секунд`**.
- **Баланс силы блока классов:**
  - **Воин:** штраф к силе блока увеличен с `-10%` до **`-35%`**.
  - **Колдун:** добавлен штраф **`-55%` к силе блока**.
- **Сокрушительные удары Чемпионов (блок только для Рыцаря):**
  - **Заблокировать или запарировать Чемпиона теперь может только класс Рыцарь.** Если любой другой класс пытается принять удар Чемпиона в блок/парирование, ему **гарантированно выбивает всю выносливость в 0**, пробивает стойку со стаггером и наносит урон сквозь блок (`ChampionOnlyKnightCanBlock = true`).
- **Глобальный ребаланс Зачарования оружия душами боссов (`Weapon Attributes`) для ВСЕХ пушек и посохов:**
  - Плоская прибавка `+10..+50` (`+20..+100` у двойных душ) заменена на **умную формулу от боевого урона оружия, его тира и архетипа скорости/механики** (`BaseDamagePercentPerLevelV2 = 7%` за уровень чар × множитель архетипа):
    - **3-й посох (`StaffSwamp`):** `+1..+3,5` (ур.1), `+1,5..+7` (ур.2), `+2..+10,5` (ур.3), `+3..+14` (ур.4) за тик каждые `2 сек.` (на ур.2 с Морозом +3 бьёт `~30` за тик вместо `~80`).
    - **4-й посох (`StaffMountain` — рейлган):** `+16..+81` (ур.1), `+22..+110` (ур.2), `+33..+165` (ур.3), **`+44..+220`** (ур.4) под долгую зарядку `3,0–4,5 сек.`.
    - **1-й посох (`StaffMeadows`):** `+2..+9` (ур.1) -> `+5..+25` (ур.4).
    - **Посохи призыва теперь передают чары существам (с синхронизацией по ZDO на сервере):** *Пробуждающий мертвецов* (`StaffSkeleton`, `+3..+15` к каждому удару/выстрелу скелета), *Посох дикой природы* (`StaffGreenRoots`, `+4..+20` снаряду и каждому удару корня), *Посох тролля* (`StaffRedTroll`, `+9..+45` метеориту и ударам тролля по мобам).
    - **Ванильные боевые посохи:** убрано 12-кратное умножение плоского урона у *Дундра* (`StaffLightning`, `0.80x` на картечину -> `+1,5..+7,5` × 12 = `+18..+90` за залп вместо `+600`), сбалансированы *Посох мороза* (`StaffIceShards`, `+1,5..+13,5` за осколок), *Посох раскола* (`StaffClusterbomb`, `+1,5..+9,5` за бомбочку) и *Посох угольков* (`StaffFireball`, `+7..+41`).
    - **Ближний и дальний бой:** быстрые ножи и когти (`0.75x`), парные топоры (`0.80x`), алебарды (`0.95x`), 1H мечи/булавы/топоры/копья (`1.00x`), двуручные молоты (`1.20x`), двуручные мечи и секиры (`1.25x`), луки и арбалеты (`1.35x`, арбалеты до `+20..+99`).
    - **Двойные души эндгейм-боссов (*Королева*, *Фадер*):** дают по **`65%` на каждую стихию (`130%` суммарно)** вместо двойных `200%`.
    - **Защита от пустой траты трофеев:** исключены кирки, мясницкий нож, факелы, коса, бомбы и чисто защитные/хилящие посохи (`StaffShield`, `StaffBlackForest`, `StaffPlains`).
  - **Улучшение интерфейса и иконки Стола зачарования:**
    - Все незачарованные пушки в инвентаре отображаются во вкладке *«Создать»* даже без трофеев боссов в кармане — при этом показываются только те боссы, которые **уже убиты в мире** или **чью голову игрок хотя бы раз держал в руках**. При нехватке трофеев или уровня стола строка полностью подсвечивается **серым цветом**; обновлены русские подписи боссов (*Матерь*, *Прородитель*), а плашка заточки `4+1` во вкладке *«Улучшить»* выровнена вправо внутри иконки без наезда на название оружия.
    - Исправлена иконка `CraftingStation.m_icon` и очистка мешей донора у `piece_enchanting_table`: теперь и при постройке молотком, и внутри самого интерфейса Стола зачарования отображается собственная иконка Стола зачарования вместо стола ремесленника.

---

## [1.0.5] — 2026-11-22

### English
- **Warrior («Brave Heart» — Bloody Onslaught) Buff:** Added **`+2.5%` melee lifesteal per stack** (up to **`12.5%` lifesteal** and `+20%` attack speed at 5 stacks).
- **Sorcerer («Archmage») Forsaken Power Fix & Party Sharing:**
  - Fixed a vanilla Valheim 1.0 quirk where `Player.ActivateGuardianPower()` always returned `false` in IL, preventing the **`15 min` (`-25%`) cooldown** from applying! Cooldown now reliably sets to **`15 min`** in both singleplayer and Dedicated Server multiplayer.
  - Activating Eikthyr or any other Forsaken Power as a **Sorcerer** now grants the full **`7.5 min` (`+50%`) duration to ALL nearby allies** in range (synced via `ZNetView` RPC), not just to the Sorcerer.
- **3rd Staff — Censer of Restless Spirit (`StaffSwamp`):**
  - Rebalanced damage per tick to **`5` Poison / `5` Spirit** at Level 1 with **`+5` Poison / `+5` Spirit per upgrade level** (`5/5 -> 10/10 -> 15/15 -> 20/20`), ticking cleanly once every **`2.0 seconds`**.
  - Enemies inside the Spirit Miasma cloud now suffer **`-20%` movement speed**.
- **2nd Staff — Staff of Purification (`StaffBlackForest`):**
  - Increased healing per quality level from `25 / 35 / 45 / 55 HP` to **`30 / 40 / 50 / 60 HP`**.
- **5th Staff — Staff of Blood Harvest (`StaffPlains`) Rework & Synergy:**
  - **Infinite Totem Field:** The deployed Blood Ritual Totem now lasts **indefinitely** in its zone until you redeploy it elsewhere (max `1` active totem per caster).
  - **`5s` Linger Buff:** Leaving the crimson rain field keeps the *Blood Totem Aura* active on players for an additional **`5 seconds`**.
  - **Synergy with 2nd Staff (`x1.5` Healing):** Casting *Staff of Purification* while empowered by the Blood Totem field increases its healing by **`1.5x`** (`45 / 60 / 75 / 90 HP`).
  - **Fixed Cast Cost:** Changed resource cost from `% HP` to a stable **`75` Eitr** and **`50` flat HP** (regardless of Blood Magic skill level).

### Русский
- **Воин («Храброе сердце» — Кровавый натиск):** К каждому стаку *«Кровавого натиска»* добавлено **`+2,5%` вампиризма** от урона ближнего боя (до **`12,5%` вампиризма** и `+20%` скорости атаки на 5 стаках).
- **Колдун («Архимаг») — исправление отката `15 мин.` и бафф `7,5 мин.` на всю группу:**
  - Исправлен баг движка Valheim 1.0 (метод `Player.ActivateGuardianPower()` в коде игры всегда возвращает `false`), из-за которого у Колдуна оставался откат `20 мин.` вместо **`15 мин.`** — теперь откат стабильно становится **`15 минут`** и на сервере, и в одиночной игре.
  - Когда **Колдун** прожимает Эйктюра или любую другую Силу Павших, продлённый бафф на **`7,5 минут`** теперь накладывается **на всех союзников в радиусе раздачи**, а не только на самого Колдуна (с прямой синхронизацией по RPC на сервере).
- **3-й посох — Кадило Беспокойного Духа (`StaffSwamp`):**
  - Урон сбалансирован до **`5` ядом / `5` духом** на 1-м уровне и **`+5 / +5` за каждый уровень** (`5/5 -> 10/10 -> 15/15 -> 20/20`), а интервал срабатывания выставлен на **каждые `2 секунды`** единым чистым тиком.
  - Враги внутри облака духовной миазмы теперь получают **`-20%` к скорости бега**.
- **2-й посох — Посох Очищения (`StaffBlackForest`):**
  - Базовое исцеление усилено с `25 / 35 / 45 / 55 HP` до **`30 / 40 / 50 / 60 HP`** по уровню посоха.
- **5-й посох — Посох Кровавой Жатвы (`StaffPlains`) и синергия со 2-м посохом:**
  - **Бесконечное поле тотема:** установленный Кровавый Тотем теперь стоит **бесконечно** в области действия, пока вы не переставите его в новое место (лимит: `1` активный тотем).
  - **Сохранение баффа на `5 сек.`:** при выходе из поля кровавого дождя аура тотема продолжает действовать на игрока ещё **`5 секунд`**.
  - **Синергия со 2-м посохом (`x1,5` хила):** в поле действия Кровавого Тотема мощность исцеления *Посоха Очищения* увеличивается в **`1,5 раза`** (`45 / 60 / 75 / 90 HP`).
  - **Стабильный расход:** стоимость установки тотема зафиксирована на **`75` Эйтра** и **`50` ед. здоровья** (вместо процентной траты HP).

---

## [1.0.4] — 2026-11-21

### English
- **Dedicated Server Hunt Champion Fix:** Fixed an issue where Hunt Champions failed to spawn on headless Dedicated Servers (which do not load terrain colliders around remote players). Terrain height checks and Champion instantiation are now delegated to the killer's client peer via `ZRoutedRpc`, and the kill counter no longer resets if the player is over water or inside a `PlayerBase` area.
- **Sorcerer («Archmage») Class Rework:** Removed direct magic weapon (`+15%`) and status effect (`+10%`) damage buffs and replaced them with **Forsaken Power Mastery**:
  - **Forsaken Power Duration:** `+50%` (`7.5 min` instead of `5 min`).
  - **Forsaken Power Cooldown:** `-25%` (`15 min` instead of `20 min`).
  - *Arcane Resonance* (every 5th cast costs `0` Eitr) remains unchanged.
- **New Minimap HUD Indicators:**
  - **Bottom-Right:** Live server-synced counter showing remaining kills until the next Hunt Champion (`Champion: X`, highlighted when `≤ 3`; toggleable via `ShowMinimapChampionCounter`).
  - **Top-Left:** Smoothed real-time round-trip server ping indicator (`ping: X`, measured directly via `ZRpc` ping/pong without vanilla ZDO queue spikes; toggleable via `ShowMinimapPing`).
- **HUD Alignment Fix:** Lifted the Forsaken Power (`Eikthyr` / Boss Power) HUD icon (`+32 px`) so its *"Ready"* / cooldown label never overlaps the Armor Shield (`AC`) indicator.

### Русский
- **Исправление спавна Чемпионов на выделенном сервере (Dedicated Server):** Исправлена проблема, из-за которой Чемпионы Охоты не появлялись на headless-серверах (поскольку сервер без графики не подгружает физический рельеф вокруг удалённых игроков). Проверка поверхности и спавн Чемпиона теперь выполняются через клиент игрока, убившего последнего моба, а если игрок находится в воде или на базе — счётчик не сбрасывается впустую и ждёт выхода на открытую местность.
- **Переработка класса Колдун («Архимаг»):** Убраны все прямые бонусы урона (`+15%` магическим оружием и `+10%` статусом). Вместо них пассивный навык **«Архимаг»** усиливает духовную связь с камнями боссов:
  - **Длительность Силы Павших:** `+50%` (`7,5 мин.` вместо `5 мин.`).
  - **Перезарядка Силы Павших:** `-25%` (`15 мин.` вместо `20 мин.`).
  - *Поток магии* (каждый 5-й каст бесплатный по Эйтру) сохранён.
- **Новые индикаторы на мини-карте:**
  - **Снизу справа:** синхронизируемый с сервером счётчик оставшихся мобов до появления Чемпиона (`До чемпиона: X`, подсвечивается при `≤ 3`; переключатель `ShowMinimapChampionCounter`).
  - **Сверху слева:** сглаженный индикатор реального сетевого отклика до сервера (`ping: X`, замеряется напрямую по пакетам `ZRpc` без фальшивых скачков очереди Valheim; переключатель `ShowMinimapPing`).
- **Исправление интерфейса (HUD):** Иконка Силы Павших (Эйктюр и др.) приподнята выше (`+32 px`), чтобы надпись *«Готово»* и таймер отката не перекрывали щит брони.

---

## [1.0.3] — 2026-11-21

### English
- **Cursed Dungeon Exclusions:** Excluded Troll Caves and Bear Caves (`TrollCave`, `BearCave`, `Bjorn`, `Unbjorn`) from Cursed Dungeons and Warden selection, with automatic cleanup of previously generated curse ZDOs.
- **Eitr Food Recipe Balance:** Changed the recipe of *Story of the Sad Aufer* (`FoodSadAufer`) from `DragonTear` to `FreezeGland` (`2 CookedWolfMeat + 2 FreezeGland`).
- **Combat Injury Damage Threshold:** Added a minimum unblocked health loss threshold of `7.5 HP` (`MinHealthDamageForInjury = 7.5`) required before any Combat Injury debuff can trigger.
- **Global Hunt Champion Counter (`25–35`):** Reworked the Hunt Champion counter to track all hostile creature kills globally (`25–35` kills), always spawning the exact creature type slain last.
- **Staff of Whispering Wind (`StaffMeadows`) Progression:** Restricted upgrades of the 1st staff (`StaffMeadows`) exclusively to the **Forge of Potential** (Workbench crafting & repair remain available, Workbench upgrades disabled) and rebalanced damage to `25` Slash (`+15` per upgrade level).

### Русский
- **Исключения Проклятых подземелий:** Пещеры троллей и медведей (`TrollCave`, `BearCave`, `Bjorn`, `Unbjorn`) полностью исключены из системы Проклятых данжей и пула Стражей проклятия (с автоматическим снятием печати со старых пещер).
- **Рецепт еды на Эйтр:** В блюде *«История грустного ауфера»* (`FoodSadAufer`) драконья слеза заменена на морозную железу (`2 жареного мяса волка + 2 морозные железы`).
- **Минимальный порог урона для травм:** Добавлен минимальный порог пропущенного урона по здоровью `7,5 ед.` (`MinHealthDamageForInjury = 7.5`), ниже которого боевые ранения не накладываются.
- **Общий счётчик Чемпионов (`25–35`):** Счётчик Охоты сделан единым на всех враждебных мобов (`25–35` убийств), а Чемпионом всегда приходит именно тот вид существа, который был убит последним.
- **Прогрессия Посоха Шепчущего Ветра (`StaffMeadows`):** Улучшение первого посоха запрещено на обычном Верстаке и перенесено эксклюзивно в **Кузницу возможностей** (крафт 1-го уровня и починка на Верстаке сохранены); урон сбалансирован до `25` рубящего (`+15` за каждый уровень).

---

## [1.0.2] — 2026-11-20

### English
- **Staff of Purification (`StaffBlackForest`) Fix:** Fixed cast animation trigger (`staff_shield`) so cleansing/healing casts play smoothly every time, and suppressed `0` heal popups at full health.
- **Champion Stat Normalization (`2★` + Elemental):** Normalized vanilla `Attack.GetLevelDamageFactor()` on Champions so both melee/ranged attacks and AoE abilities scale cleanly to exact `2-star` stats (`3.0x` HP, `2.0x` base damage) plus guaranteed `+15%` biome elemental damage.
- **Frost Cave Warden Fix:** Fixed Mountain Frost Caves (`MountainCave02`) spawning Forest Trolls instead of `Fenring_Cultist` Wardens.
- **Exact `10%` Cursed Dungeon Quota & Performance:** Changed Cursed Dungeons to deterministically curse exactly `10%` of dungeons per dungeon type across the world, and eliminated dungeon microfreezes via `O(1)` spatial, `DungeonAnchor`, `EnemyHud`, and `NoVegvisir` caches.

### Русский
- **Исправление Посоха Очищения (`StaffBlackForest`):** Починен запуск анимации каста (`staff_shield`) при каждом применении и убраны всплывающие нули лечения при полном здоровье.
- **Нормализация характеристик Чемпионов (`2★` + стихия):** Устранён скрытый ванильный множитель `2.5x` от звёздности на обычных атаках — теперь все Чемпионы имеют ровные характеристики `2★` существа (`3.0x` здоровья, `2.0x` базового урона) и гарантированные `+15%` стихийного урона своего биома.
- **Исправление Морозных пещер:** В горных пещерах (`MountainCave02`) Стражем проклятия вместо тролля корректно спавнится Культист Фенринга (`Fenring_Cultist`).
- **Квота `10%` Проклятых данжей и оптимизация:** Проклятыми теперь становятся ровно `10%` подземелий каждого отдельного типа в мире; полностью устранены микрофризы в данжах благодаря `O(1)`-кэшированию якорей данжей, `EnemyHud` и `NoVegvisir`.

---

## [1.0.1] — 2026-11-20

### English
- **Staff of Purification (`StaffBlackForest`):** Added a new Black Forest support staff that cleanses all Combat Injuries and negative status effects from allies in a `15m` radius while restoring health (`15 / 20 / 25 / 30 HP`).
- **Documentation & Showcases:** Added full bilingual (`EN / RU`) documentation, class & equipment tables, visual showcases, and admin console command references.

### Русский
- **Посох Очищения (`StaffBlackForest`):** Добавлен новый посох поддержки Чёрного леса, снимающий все боевые ранения и негативные эффекты с союзников в радиусе `15 м` и исцеляющий их (`15 / 20 / 25 / 30 HP`).
- **Документация и витрина мода:** Добавлено полное двуязычное описание (`EN / RU`), таблицы классов, оружия, брони, еды и список админ-команд.

---

## [1.0.0] — 2026-11-20

### English
- **Initial Unified Release of *Valheim — Path of the Fallen*:** Merged 6 standalone RPG mods into a single modular, server-synced BepInEx plugin (`com.coarstal.pathofthefallen`) with independent module toggles:
  1. **RP Classes (`01`):** 6 permanent roleplay classes (*Warrior, Knight, Thief, Hunter, Sorcerer, Beggar*) with passive skills, HUD indicators, and Hildir's *Contract of Rebirth*.
  2. **Boss Soul Weapon Enchanting (`02`):** Custom *Boss Soul Enchanting Table* with 4 boss upgrades and 7 socketable Boss Soul weapon attributes.
  3. **Arsenal, Early Magic & Eitr Cuisine (`03`):** Early magic progression from the Meadows (*Staff of Whispering Wind*, *Censer of the Restless Spirit*, *Thor's Thunder Tuning Fork*, *Blood Harvest Staff*), 2 Dual Berserker Axes (*Swamp* & *Plains*), and 6 early/mid-game Eitr foods with placeable table feast pieces.
  4. **Eitr Mage Armor Sets (`04`):** Custom 3D *Forest Shaman* (Black Forest) and *Mountain Embla* (Mountain, frost-resistant) mage armor sets.
  5. **Enemy Overhaul (`05`):** Named Hunt Champions, 6 tactical Combat Injuries, and Sealed Cursed Dungeons.
  6. **Hardcore Exploration — No Vegvisirs (`06`):** Removes boss location runestones (*Vegvisirs*) for true landmark-driven exploration.

### Русский
- **Первый единый релиз *Valheim — Path of the Fallen*:** Объединение 6 отдельных RPG-модов в единый модульный плагин с серверной синхронизацией (`com.coarstal.pathofthefallen`) и возможностью включать/отключать каждый модуль в конфиге:
  1. **Ролевые классы (`01`):** 6 постоянных классов (*Воин, Рыцарь, Вор, Охотник, Колдун, Нищий*) с уникальными пассивными навыками, HUD-индикаторами и *Свитком Перерождения* у Хильдир.
  2. **Зачарование оружия душами боссов (`02`):** *Стол зачарования* с 4 улучшениями боссов и 7 боевыми атрибутами для любого оружия.
  3. **Арсенал, ранняя магия и кухня Эйтра (`03`):** Магическая прогрессия с самых Лугов (*Посох Шепчущего Ветра*, *Кадило Беспокойного Духа*, *Громовой Камертон Тора*, *Посох Кровавой Жатвы*), 2 пары топоров берсерка (*Болота* и *Равнины*) и 6 блюд на Эйтр с сервировкой на стол.
  4. **Магическая броня Эйтра (`04`):** Два 3D-комплекта лёгкой брони мага — *Лесной Шаман* (Чёрный лес) и *Горная Эмбла* (Горы, с защитой от мороза).
  5. **Переработка врагов (`05`):** Именные Чемпионы Охоты, 6 тактических боевых ранений и Запечатанные Проклятые подземелья.
  6. **Хардкорная разведка — Без Вегвизиров (`06`):** Отключение камней-указателей боссов для честного исследования мира.
