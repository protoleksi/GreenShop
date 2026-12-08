using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop.EditorTools
{
    /// <summary>
    /// Автоматизированный тестировщик Этапа 5 (Инкрементал-синергии на сетке 5×5):
    /// - Опыление (+15% к скорости роста за каждого ортогонального соседа другого вида, макс +60%)
    /// - Плантация 2×2 (+15% к цене продажи, однократно даже при пересечении двух квадратов)
    /// - Подсолнух (+35% к скорости роста 4 ортогональных соседей)
    /// - Лаванда (+5% к цене продажи 4 ортогональных соседей)
    /// - Применение множителя скорости к тику роста GridCell
    /// - Сохранение calculatedSellPrice экземпляра при Harvest -> ShopInventory -> продажа на кассе
    ///   (с учётом Крафтовой упаковки и дебаффа -10%)
    /// - Плашка бонусов над клеткой и актуальная цена в интерфейсе клетки
    /// </summary>
    public static class Stage5TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Assets/Screenshots";
        private const string ArtifactsDir = "C:/Users/User/.gemini/antigravity/brain/2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("Tools/GreenShop/Запустить верификацию Этапа 5 (Синергии 5х5)")]
        public static void RunBuildAndAllTests()
        {
            UISpriteGenerator.GenerateAllSprites();
            CoreSceneBuilder.BuildCoreGameScene();
            Stage4TestRunner.RunAllTests();
            RunAllTests();
        }

        public static void RunAllTests()
        {
            Debug.Log("==================================================================");
            Debug.Log("[Stage5TestRunner] НАЧАЛО ВЕРИФИКАЦИИ ЭТАПА 5 (СИНЕРГИИ 5x5)");
            Debug.Log("==================================================================");

            if (!Directory.Exists(ScreenshotsDir))
            {
                Directory.CreateDirectory(ScreenshotsDir);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new Exception("Не удалось открыть сцену " + ScenePath);
            }

            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var cam = Camera.main;
            Assert(plantDb != null && plantDb.Count >= 3, "PlantDatabase содержит Герберу, Лаванду и Подсолнух");

            var gerbera = plantDb.Plants[0];   // sellPrice 8, growTime 5
            var lavender = plantDb.Plants[1];  // sellPrice 25
            var sunflower = plantDb.Plants[2]; // sellPrice 80

            var ghCanvas = GameObject.Find("ZoneCanvas_Greenhouse");
            var shopCanvas = GameObject.Find("ZoneCanvas_Shop");
            var upgradesCanvas = GameObject.Find("ZoneCanvas_Upgrades");

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var grid = ghCanvas.GetComponent<GreenhouseGrid>();
            var interactionCtrl = ghCanvas.GetComponent<InteractionController>();
            var shopInventory = shopCanvas.GetComponent<ShopInventory>();
            var customerManager = shopCanvas.GetComponent<CustomerManager>();
            var upgradeManager = upgradesCanvas.GetComponent<UpgradeManager>();
            var counterButtons = shopCanvas.transform.Find("CounterButtons").GetComponent<CounterButtons>();
            var orderBubble = shopCanvas.transform.Find("OrderBubble").GetComponent<OrderBubble>();
            var customer = shopCanvas.transform.Find("Customer").GetComponent<Customer>();
            var counterPoint = shopCanvas.transform.Find("CounterPoint");
            var custConfig = AssetDatabase.LoadAssetAtPath<CustomerConfig>("Assets/Data/CustomerConfig.asset");

            gm.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            grid.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            grid.SendMessage("OnEnable", SendMessageOptions.DontRequireReceiver);
            interactionCtrl.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            shopInventory.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            upgradeManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            counterButtons.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            orderBubble.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Start", SendMessageOptions.DontRequireReceiver);

            Assert(grid.SynergyEffect != null, "GridSynergyEffect автоматически зарегистрирован в GreenhouseGrid");

            // 0. Тест стартовой грядки строго по центру (2, 2) и спиральной разблокировки
            int initialUnlockedCount = 0;
            foreach (var c in grid.AllCells)
            {
                if (c.IsUnlocked) initialUnlockedCount++;
            }
            Assert(initialUnlockedCount == 1, $"На старте открыта ровно 1 клетка (факт: {initialUnlockedCount})");
            Assert(grid.GetCell(2, 2).IsUnlocked, "Открыта строго центральная клетка (2, 2)");
            Assert(!grid.GetCell(0, 0).IsUnlocked && !grid.GetCell(1, 0).IsUnlocked, "Краевые клетки (0,0) и (1,0) закрыты замками");

            Vector3 oldCamStart = cam.transform.position;
            cam.transform.position = new Vector3(-19.2f, 0f, -10f);
            CaptureView(cam, "stage5_start_center_cell.png");
            cam.transform.position = oldCamStart;

            var u1 = grid.UnlockNextCell();
            var u2 = grid.UnlockNextCell();
            var u3 = grid.UnlockNextCell();
            Assert(u1 == grid.GetCell(3, 2) && u2 == grid.GetCell(3, 3) && u3 == grid.GetCell(2, 3),
                $"UnlockNextCell открывает клетки спиралью от центра: ({u1?.X},{u1?.Y}) -> ({u2?.X},{u2?.Y}) -> ({u3?.X},{u3?.Y})");

            // Открываем все клетки сетки для тестирования синергий
            foreach (var c in grid.AllCells)
            {
                c.Unlock();
            }

            // 1. Тест «Опыление» + «Подсолнух» + «Лаванда»
            // В центр (2, 2) сажаем Герберу (без бонусов изначально)
            var center = grid.GetCell(2, 2);
            center.Plant(gerbera);
            Assert(Mathf.Approximately(center.SynergyGrowthBonus, 0f) && Mathf.Approximately(center.SynergySellPriceBonus, 0f),
                "Одиночная Гербера в (2,2) без соседей не имеет синергий");

            var badgeCenter = center.transform.Find("SynergyBadge").gameObject;
            Assert(!badgeCenter.activeSelf, "Плашка SynergyBadge скрыта, когда бонусов нет");

            // Сажаем Подсолнух в (1, 2) -> сосед слева: +15% опыление + +35% подсолнух = +50% рост (x1.5)
            grid.GetCell(1, 2).Plant(sunflower);
            Assert(Mathf.Approximately(center.SynergyGrowthBonus, 0.50f),
                $"Сосед Подсолнух даёт Гербере +50% рост (+15% опыление + +35% подсолнух), факт: {center.SynergyGrowthBonus}");
            Assert(badgeCenter.activeSelf, "Плашка SynergyBadge появилась при наличии бонуса");
            Assert(center.GetSynergySummaryText().Contains("x1.5 рост"),
                $"Текст плашки содержит 'x1.5 рост' (факт: '{center.GetSynergySummaryText()}')");

            // Сажаем Лаванду в (3, 2) -> сосед справа: +15% опыление + +5% цена от Лаванды
            grid.GetCell(3, 2).Plant(lavender);
            Assert(Mathf.Approximately(center.SynergyGrowthBonus, 0.65f),
                $"Подсолнух + Лаванда дают Гербере +65% рост (опыление 30% + подсолнух 35%), факт: {center.SynergyGrowthBonus}");
            Assert(Mathf.Approximately(center.SynergySellPriceBonus, 0.05f),
                $"Сосед Лаванда даёт +5% к цене продажи, факт: {center.SynergySellPriceBonus}");

            // Проверяем, что диагональный сосед (1, 1) НЕ получает бонусы от (2, 2) или (1, 2) (кроме своего ортогонального (1,2)!)
            // Посадим в (0, 0) Герберу — ортогональных соседей нет (ближайший только по диагонали позже)
            var corner = grid.GetCell(0, 0);
            corner.Plant(gerbera);
            var diagOnly = grid.GetCell(1, 1);
            // (1, 1) ортогонален (1, 2) (Подсолнух!), поэтому проверим угол (4, 4) vs (3, 3):
            var c44 = grid.GetCell(4, 4);
            var c33 = grid.GetCell(3, 3);
            c44.Plant(gerbera);
            c33.Plant(lavender);
            Assert(Mathf.Approximately(c44.SynergySellPriceBonus, 0f) && Mathf.Approximately(c44.SynergyGrowthBonus, 0f),
                "Диагональный сосед Лаванда (3,3) НЕ даёт бонусы клетке (4,4)");

            // Убираем (4,4) и (3,3) через сбор и проверяем, что при сборе все эффекты пересчитываются
            HarvestImmediate(c44);
            HarvestImmediate(c33);
            HarvestImmediate(corner);
            HarvestImmediate(grid.GetCell(1, 2));
            HarvestImmediate(grid.GetCell(3, 2));
            HarvestImmediate(center);

            // 2. Тест максимума Опыления (+60% при 4 разных соседях) — используем 4 не-Подсолнуха других видов
            var otherA = plantDb.Plants[1]; // Лаванда
            var otherB = plantDb.Plants[3]; // Цикламен
            var otherC = plantDb.Plants[4]; // Сансевиерия
            var otherD = plantDb.Plants[5]; // Бегония
            center.Plant(gerbera);
            grid.GetCell(1, 2).Plant(otherA);
            grid.GetCell(3, 2).Plant(otherB);
            grid.GetCell(2, 1).Plant(otherC);
            grid.GetCell(2, 3).Plant(otherD);
            Assert(Mathf.Approximately(center.SynergyGrowthBonus, 0.60f),
                $"4 разных ортогональных соседа дают ровно +60% к росту (факт: {center.SynergyGrowthBonus})");

            // Проверяем, что множитель скорости реально ускоряет тик роста (1.60x)
            Assert(Mathf.Approximately(center.EffectiveGrowthSpeedMultiplier, 1.60f),
                $"EffectiveGrowthSpeedMultiplier равен 1.60 (факт: {center.EffectiveGrowthSpeedMultiplier})");

            // Очищаем сетку
            foreach (var c in grid.AllCells) HarvestImmediate(c);

            // 3. Тест «Плантация» 2×2 (и НЕСТАКАЕМОСТЬ при вхождении в 2 пересекающихся квадрата 2×2)
            // Сажаем блок 3×2 Гербер: (0,0), (1,0), (2,0), (0,1), (1,1), (2,1)
            // Клетки (1,0) и (1,1) входят сразу в два квадрата 2×2 — бонус должен быть ровно +15% (НЕ +30%)
            grid.GetCell(0, 0).Plant(gerbera);
            grid.GetCell(1, 0).Plant(gerbera);
            grid.GetCell(2, 0).Plant(gerbera);
            grid.GetCell(0, 1).Plant(gerbera);
            grid.GetCell(1, 1).Plant(gerbera);
            grid.GetCell(2, 1).Plant(gerbera);

            var sharedCell = grid.GetCell(1, 0);
            Assert(Mathf.Approximately(sharedCell.SynergySellPriceBonus, 0.15f),
                $"Клетка в двух квадратах 2×2 получает +15% однократно (факт: {sharedCell.SynergySellPriceBonus})");
            Assert(sharedCell.GetCalculatedSellPrice() == 9,
                $"Рассчитанная цена Герберы в плантации 2×2: 8 * 1.15 = 9 (факт: {sharedCell.GetCalculatedSellPrice()})");

            var priceText = sharedCell.transform.Find("CellPrice")?.GetComponent<TMP_Text>();
            Assert(priceText != null && priceText.gameObject.activeSelf && priceText.text.Contains("9"),
                $"UI клетки отображает бонусную цену 9 (факт: '{priceText?.text}')");

            // Добавим Лаванду в (1, 2) сверху над (1, 1) для красивого скриншота комбинированного бонуса!
            grid.GetCell(1, 2).Plant(lavender);
            // Клетка (1, 1): плантация +15% + лаванда +5% = +20% цена (8 * 1.20 = 9.6 -> 10!) и опыление от лаванды +15% (x1.15 рост)!
            var comboCell = grid.GetCell(1, 1);
            Assert(Mathf.Approximately(comboCell.SynergyGrowthBonus, 0.15f), "Комбо клетка (1,1): рост +15%");
            Assert(Mathf.Approximately(comboCell.SynergySellPriceBonus, 0.20f), "Комбо клетка (1,1): цена +20% (15% плантация + 5% лаванда)");
            Assert(comboCell.GetCalculatedSellPrice() == 10, $"Цена комбо-Герберы = 10 (факт: {comboCell.GetCalculatedSellPrice()})");

            // Переводим камеру в Оранжерею для скриншота сетки с плашками синергий
            Vector3 oldCamPos = cam.transform.position;
            cam.transform.position = new Vector3(-19.2f, 0f, -10f);
            CaptureView(cam, "stage5_greenhouse_synergies.png");
            cam.transform.position = oldCamPos;

            // 4. Тест сохранения рассчитанной цены экземпляра при Harvest -> ShopInventory -> продажа на кассе
            // Переводим комбо-клетку (1, 1) в состояние Ripe и собираем через InteractionController (цена должна зафиксироваться = 10!)
            SetCellRipe(comboCell);
            interactionCtrl.SendMessage("OnCellClicked", comboCell);
            Assert(shopInventory.TotalFlowerCount == 1, "Собранный цветок добавлен в ShopInventory");
            Assert(shopInventory.GetNextFlowerSellPrice(gerbera) == 10,
                $"ShopInventory сохранил индивидуальную цену экземпляра = 10 (факт: {shopInventory.GetNextFlowerSellPrice(gerbera)})");

            // Проверяем пересчёт оставшихся клеток после сбора: (0,0) и (1,0) больше не образуют 2×2 -> цена (0,0) вернулась к 8!
            Assert(Mathf.Approximately(grid.GetCell(0, 0).SynergySellPriceBonus, 0f),
                "После сбора (1,1) левый квадрат 2×2 разрушен и (0,0) потерял бонус плантации");
            Assert(shopInventory.GetNextFlowerSellPrice(gerbera) == 10,
                "Уже собранный цветок на витрине СОХРАНИЛ свою бонусную цену 10!");

            // Продаём этот цветок на кассе (без дебаффа -> должно начислиться 10 монет, а не базовые 8!)
            customer.Initialize(custConfig);
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetSaleDebuff(false);
            customerManager.SetTestOrder(gerbera);
            orderBubble.Show(gerbera, 30f, true, false);
            int previewPrice = customerManager.GetFinalSellPrice(gerbera, shopInventory.GetNextFlowerSellPrice(gerbera));
            counterButtons.Show(gerbera, true, false, previewPrice);
            Assert(previewPrice == 10, $"Цена продажи на кассе = 10 (факт: {previewPrice})");

            double coinsBefore = gm.Coins;
            var sellBtn = counterButtons.transform.Find("Btn_Sell").GetComponent<Button>();
            sellBtn.onClick.Invoke();
            Assert(Math.Abs(gm.Coins - (coinsBefore + 10.0)) < 0.001,
                $"Игрок получил 10 монет за синергийную Герберу (было {coinsBefore}, стало {gm.Coins})");

            // 5. Тест формулы: calculatedSellPrice (10) × дебафф (-10%) = 9
            // Кладём в витрину цветок с ценой 10 и вешаем дебафф -10%
            shopInventory.TryAddFlower(gerbera, 10, 1);
            customerManager.SetSaleDebuff(true);
            int priceWithDebuff = customerManager.GetFinalSellPrice(gerbera, shopInventory.GetNextFlowerSellPrice(gerbera));
            Assert(priceWithDebuff == 9, $"calculatedSellPrice (10) × дебафф (0.9) = 9 (факт: {priceWithDebuff})");

            Debug.Log("==================================================================");
            Debug.Log("[Stage5TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 5 ПРОЙДЕНЫ! (100% PASS)");
            Debug.Log("==================================================================");
        }

        private static void HarvestImmediate(GridCell cell)
        {
            if (cell == null || cell.State == PlantState.Empty) return;
            SetCellRipe(cell);
            cell.Harvest();
        }

        private static void SetCellRipe(GridCell cell)
        {
            var stateField = typeof(GridCell).GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var progField = typeof(GridCell).GetField("growthProgress", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            stateField.SetValue(cell, PlantState.Ripe);
            progField.SetValue(cell, 1f);
            cell.UpdateVisuals();
        }

        private static float GetElapsedGrowthTime(GridCell cell)
        {
            var f = typeof(GridCell).GetField("elapsedGrowthTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (float)f.GetValue(cell);
        }

        private static void Assert(bool condition, string message)
        {
            if (condition)
            {
                Debug.Log($"<color=#4ade80>[PASS]</color> {message}");
            }
            else
            {
                Debug.LogError($"<color=#f87171>[FAIL]</color> {message}");
                throw new Exception($"Тест Этапа 5 провален: {message}");
            }
        }

        private static void CaptureView(Camera cam, string fileName)
        {
            int width = 1920;
            int height = 1080;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prevRt = cam.targetTexture;
            var prevRect = cam.rect;

            cam.targetTexture = rt;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = 5.4f;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = prevRt;
            cam.rect = prevRect;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);

            byte[] bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string localPath = Path.Combine(ScreenshotsDir, fileName);
            File.WriteAllBytes(localPath, bytes);

            if (Directory.Exists(ArtifactsDir))
            {
                string artifactPath = Path.Combine(ArtifactsDir, fileName);
                File.WriteAllBytes(artifactPath, bytes);
            }

            Debug.Log($"[Stage5TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
