# Инструкции и контекст для агентов (AGENTS.md)

Добро пожаловать в проект **GreenShop (Зелёная лавка)**! Этот документ предназначен для координации автономных агентов и разработчиков, работающих в команде над проектом.

---

## 1. Общие сведения о проекте
* **Название игры**: Зелёная лавка (Green Shop)
* **Жанр**: Cozy 2D Incremental / Idle Tycoon (референс: *Potion Craft: Alchemist Simulator*)
* **Платформа**: PC / WebGL (1920×1080, 16:9)
* **Движок**: Unity 6 (`6000.6.3f1`), Universal Render Pipeline (2D URP), New Input System
* **Геймдизайн-документ**: Актуальная логика выровнена по `Диздок3` и комментариям Figma.

---

## 2. Архитектура экранов и зон (Схема «Крест»)

Камера перемещается между тремя локациями в рамках одной сцены (`MainGame.unity`):
```
                 [ ↑ Возврат в Shop ]
           +-------------------------------+
           |       (1) Greenhouse          |   <-- слева (-19.2, 0)
           |         Оранжерея             |
           +-------------------------------+
                           ^
                           | (0 <-> 1)
                           v
+------------------+---------------+------------------+
|                  |   (0) Shop    |                  |
| [В Оранжерею] <--|  Торговый зал |--> [В Улучшения] | (0, 0)
|                  | (Центр / Хаб) |                  |
+------------------+---------------+------------------+
                           ^
                           | (0 <-> 2)
                           v
           +-------------------------------+
           |        (2) Upgrades           |   <-- снизу (0, -10.8)
           |      Дерево улучшений         |
           +-------------------------------+
                 [ ↑ Возврат в Shop ]
```

### Правила навигации:
1. **Индекс 0**: `Shop` (Торговый зал — центральный хаб).
2. **Индекс 1**: `Greenhouse` (Оранжерея — слева).
3. **Индекс 2**: `Upgrades` (Дерево улучшений — снизу).
4. **Ограничение переходов**: Переходы возможны **только через Торговый зал (0)**. Прямой переход `1 <-> 2` заблокирован в `ZoneCameraController.CanTransition(...)`.
5. **Камера 16:9**: `CameraAspectFitter.cs` на `Main Camera` автоматически подгоняет Viewport Rect под 16:9.

---

## 3. Архитектура систем

### 3.1. Общая конфигурация и баланс (`GameConfig`, `GameManager`)
* **`GameConfig.asset`** (`Assets/Data/GameConfig.asset`): хранит `startingCoins = 15`, `autoSaveThrottleSeconds = 1.0f`, `winCoinsThreshold = 3000`.
* **`GameManager.cs`**: управляет текущим балансом `Coins`, долгом за аванс `SeedDebt` (`RepaySeedDebtOnSale`), счётчиком проданных цветов `TotalSoldFlowers`, хранит `PendingSaveData` до инициализации сцен и предоставляет `CaptureSaveData()` / `ApplySaveData()`.
* **`SoftlockAdvanceUI.cs`**: отслеживает реальный софтлок (`Coins < minUnlockedSeedCost`, пустые грядки и пустая витрина), показывает `Btn_SeedAdvance` («Аванс (+X)») и бейдж `SeedDebtBadge` (`Долг: -N`) в HUD.

### 3.2. Оранжерея (`GreenhouseGrid`, `GridCell`, `GreenhouseConfig`, `GridSynergyEffect`, `TimeBar`)
* **Сетка 5×5**: на старте открыта ровно 1 центральная клетка `(2, 2)`, остальные 24 закрыты. `UnlockNextCell()` открывает следующие клетки по спирали от центра.
* **Состояния клетки (`PlantState`)**: `Empty`, `Growing`, `NeedsWater`, `Ripe`.
* **Цены на грядке (`GridCell`)**: `CellPrice` отображает цену продажи цветка числом без букв рядом с иконкой монеты; `FertilizerPrice` показывает стоимость удобрения сорта (`PlantData.FertilizerCost`, красным при нехватке монет) только когда в руке инструмент `Fertilizer` (`InteractionController.HandItemChanged`).
* **Синергии (`GridSynergyEffect` : `ICellEffect`)**: пересчитываются по 4 ортогональным соседям при посадке/сборе:
  * Опыление (`+15%` к скорости роста за каждого соседа другого вида, макс. `+60%`);
  * Плантация `2×2` (`+15%` к цене продажи, не стакается);
  * Подсолнух (`+35%` к скорости роста ортогональных соседей);
  * Лаванда (`+5%` к цене продажи ортогональных соседей).
* **Шина событий (`PlantEvents`)**: `Planted`, `Watered`, `Fertilized`, `Harvested`, `Sold`.
* **Data-Driven растения**: `Assets/Data/Plants/Plant_01_Daisy.asset`, `Plant_02_Lavender.asset`, `Plant_03_Sunflower.asset` (`PlantDatabase.asset`).

### 3.3. Инструменты и Колесо семян (`InteractionController`, `SeedWheel`, `SeedWheelSector`)
* Состояния руки: `None`, `Seed(PlantData)`, `WateringCan`, `Fertilizer`.
* Поддержка клика и Drag-and-Drop; отмена по ПКМ, Esc или клику в пустоту.
* `SeedWheelSector` использует `ICanvasRaycastFilter` для точного попадания в границы сектора.

### 3.4. Торговый зал и витрина (`ShopInventory`, `ShelfSlots`, `Customer`, `CustomerConfig`, `OrderBubble`, `CounterButtons`, `CustomerManager`)
* **Послойная сцена**: `ShopBackground` -> `ShelfSlots` (до 12 горшков на 4 полках) -> `Customer` -> `ShopForeground` (прилавок, касса, звонок, интерактивный кот `ShopCatInteractable` с мурчанием `sfx_cat_purr` и кулдауном 10 сек).
* **Витрина (`ShopInventory`)**: хранит каждый цветок с его индивидуальной `calculatedSellPrice` (с учётом синергий при сборе). Базовая вместимость `6`, расширяется через `extra_shelves` до `9` и `12`.
* **Покупатели (`CustomerManager`, `CustomerConfig.asset`)**:
  * Волны покупателей: приходят группами по `waveSize = 3` подряд без паузы (`intraWaveDelay = 0`), затем перерыв `waveCooldown = 13.3` сек (`fast_customers` умножает перерыв на `0.5x`).
  * Вероятность свободного заказа `?` (`IsAnyFlowerOrder`) — 30%, конкретного сорта из открытых семян — 70%. При свободном заказе `?` (`FindBestAnyFlowerIndex`) выбирается сорт с наибольшим количеством на витрине -> при равенстве более дорогой сорт -> самый дорогой экземпляр.
  * `OrderBubble` и `ShelfSlots` используют единый спрайт (`GrownSprite ?? Icon`) с цветом `Color.white` без расхождения оттенка горшка.
  * В `CustomerConfig.asset` флаг `patienceEnabled = false` (таймер терпения в MVP отключён, `OrderBubble` скрывает полоску терпения).
  * Внешности покупателей: исходники в `Assets/Art/Figma/Customers/` сохранены; рабочие копии `Assets/Art/Customers/customer_01.png`–`customer_04.png` импортированы как Sprite с Alpha Is Transparency, pivot Bottom Center и выключенными mipmaps. Они назначены в `CustomerConfig.looks`; выбор не повторяет два последних образа, когда доступны другие варианты. `targetHeight` и `headGap` задают рост в пикселях при 1920×1080 и зазор до пузыря заказа.
  * Движение покупателей: шаговая анимация зависит от пройденного расстояния, с плавным разгоном/торможением, наклоном до `1°`, дыханием в ожидании и fade у двери. При уходе визуал плавно зеркалится по X (не более `0.15 s`), новый покупатель появляется без зеркалирования; радостный уходит после одного прыжка и разворота, после отказа — после разворота. Пузырь заказа скрывается перед уходом. Параметры находятся в `CustomerConfig.asset`.
  * При нажатии «Отказать» активируется нестакаемый дебафф `-10%` к следующей продаже (`SaleDebuffBadge`), который сбрасывается после продажи.
  * `auto_seller` автоматически продаёт подходящий цветок каждые 10 сек (`AutoSellerBadge`).

### 3.5. Дерево улучшений (`UpgradeMapView`, `UpgradeNodeView`, `UpgradeTooltip`, `TreeStyle`, `UpgradeManager`)
* **Ветки и графика Figma (`Assets/Art/Figma/Upgrades/`)**: послойные пастельные фоны с паттернами `РОСТ`, `УЮТ` (розовый сектор с заглушкой «В разработке»), `ТОРГОВЛЯ`, деревянные перегородки, внешняя рамка, верхняя деревянная плашка и медальон `начало`.
* **Узлы (`94×94 px`)**: рисованные спрайты из `TreeStyle.asset` с различием `Locked` (серый) / `Available` (подсветка `RingAvailable`) / `Purchased` (полный цвет) и сегментированными кольцами для многоуровневых узлов.
* **Правило разблокировки**: дочерний узел открывается только после **100% покупки** родителя (`IsPurchased(parentId)`).
* **Узлы ветки РОСТ**: `new_bed` (7 уровней), `fertilizer_boost` (2 уровня: `150` → 25%, `600` → 35%), `seed_lavender` (`40`), `seed_sunflower` (`180`).
* **Узлы ветки ТОРГОВЛЯ**: `fast_customers` (`60`), `craft_packaging` (`80`), `extra_shelves` (2 уровня: `60`, `280`), `auto_seller` (`450`).

### 3.6. Сохранения, аудио и финал сезона (`SaveSystem`, `SaveManager`, `AudioManager`, `SeasonEndUI`)
* **`SaveSystem.cs`**: WebGL-безопасное сохранение через **`PlayerPrefs`** (ключ `greenshop_save`, `SaveData` v2). Использование `System.IO` / `Application.persistentDataPath` запрещено ради совместимости с WebGL.
* **`SaveManager.cs`**: автосохранение с троттлингом (`GameConfig.AutoSaveThrottleSeconds`), немедленное сохранение при `OnApplicationPause` / `OnApplicationFocus(false)` / `OnApplicationQuit`, а также `RestartNewGame()` для чистого сброса прогресса.
* **`AudioManager.cs` / `AudioConfig.asset`**: зацикленный `bgmSource` (с автозапуском при первом пользовательском клике/нажатии для WebGL) и `sfxSource` (`PlayOneShot`, рандомизация `pitch` `0.96–1.04`). Кнопка `Btn_MuteAudio` и ползунок `VolumeSlider` в HUD двусторонне синхронизированы и сохраняют `greenshop_muted` / `greenshop_volume` в `PlayerPrefs`. Все клипы лежат в `Assets/Audio/` под латинскими именами.
* **`SeasonEndUI.cs`**: кнопка `Btn_FinishSeason` в правом верхнем углу HUD становится активной при `Coins >= GameConfig.WinCoinsThreshold` (3000), открывает модальное окно `SeasonEndModal` («Играть дальше» / «Начать заново»).

---

## 4. Регламент работы для агентов
1. **Ветка**: Активная ветка разработки — `feature/mvp-completion`.
2. **Запрет несогласованного пуша**: Строго запрещено выполнять `git push` без явного подтверждения пользователя.
3. **Идентификаторы и конфиги**: Использовать краткие имена (1–3 слова), все числа баланса и пороги хранить в ScriptableObject-конфигах, избегать эмодзи (включая `🪙`) в UI-текстах.
4. **Автотесты**: Сборка сцены `GreenShop.EditorTools.CoreSceneBuilder.BuildCoreGameScene`, полный прогон `GreenShop.EditorTools.Stage79TestRunner.RunBuildAndAllTests` (Этап 7.9 + регрессия 7.8, 7.7, 7.6, 7.5, 7, 6.5, 4, 5, 6).
5. **Актуализация**: Фиксировать прогресс этапов в [PLAN.md](file:///C:/Users/User/UnityProjects/GreenShop/PLAN.md).
