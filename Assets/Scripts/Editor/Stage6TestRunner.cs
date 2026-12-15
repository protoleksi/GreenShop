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
    /// Автоматизированный тестировщик Этапа 6:
    /// - Визуальное соответствие экрана Улучшений референсу Figma (3 зоны: РОСТ зелёный, УЮТ серый с «В разработке», ТОРГОВЛЯ жёлтый, узлы, сегменты)
    /// - Ветка РОСТ: Новая грядка (7 уровней: 20/65/180/420/950/2100/4500), Лаванда (40), Подсолнух (180, 45с, полив 15с и 30с, удобр. 10, продажа 80), Концентрат (150 -> 25% срез)
    /// - Ветка ТОРГОВЛЯ: Приток покупателей (60), Крафтовая упаковка (80 -> +10%), Доп. полки (60->9, 280->12), Найм Продавца (450 -> авто-продажа за 10с + индикатор)
    /// </summary>
    public static class Stage6TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Assets/Screenshots";
        private const string ArtifactsDir = "C:/Users/User/.gemini/antigravity/brain/2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("Tools/GreenShop/Запустить верификацию Этапа 6 (Улучшения и Figma)")]
        public static void RunBuildAndAllTests()
        {
            UISpriteGenerator.GenerateAllSprites();
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
        }

        public static void RunAllTests()
        {
            Debug.Log("==================================================================");
            Debug.Log("[Stage6TestRunner] НАЧАЛО ВЕРИФИКАЦИИ ЭТАПА 6 (УЛУЧШЕНИЯ)");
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

            var cam = Camera.main;
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var custConfig = AssetDatabase.LoadAssetAtPath<CustomerConfig>("Assets/Data/CustomerConfig.asset");

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var ghCanvas = GameObject.Find("ZoneCanvas_Greenhouse");
            var shopCanvas = GameObject.Find("ZoneCanvas_Shop");
            var upgradesCanvas = GameObject.Find("ZoneCanvas_Upgrades");

            var grid = ghCanvas.GetComponent<GreenhouseGrid>();
            var seedWheel = ghCanvas.transform.Find("SeedWheel").GetComponent<SeedWheel>();
            var shopInventory = shopCanvas.GetComponent<ShopInventory>();
            var shelfSlots = shopCanvas.transform.Find("ShelfSlots").GetComponent<ShelfSlots>();
            var customerManager = shopCanvas.GetComponent<CustomerManager>();
            var customer = shopCanvas.transform.Find("Customer").GetComponent<Customer>();
            var orderBubble = shopCanvas.transform.Find("OrderBubble").GetComponent<OrderBubble>();
            var counterButtons = shopCanvas.transform.Find("CounterButtons").GetComponent<CounterButtons>();
            var counterPoint = shopCanvas.transform.Find("CounterPoint");
            var autoSellerBadge = shopCanvas.transform.Find("AutoSellerBadge").gameObject;

            var upgradeManager = upgradesCanvas.GetComponent<UpgradeManager>();
            var mapViewport = upgradesCanvas.transform.Find("MapViewport");
            var mapView = mapViewport.GetComponent<UpgradeMapView>();
            var inDevLabel = mapViewport.Find("MapContent/Label_ComfortInDev")?.GetComponent<TMP_Text>();

            SaveSystem.DeleteSave();
            gm.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            grid.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            grid.SendMessage("OnEnable", SendMessageOptions.DontRequireReceiver);
            seedWheel.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            shopInventory.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            shelfSlots.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            counterButtons.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            orderBubble.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            upgradeManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            mapView.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            mapView.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Start", SendMessageOptions.DontRequireReceiver);

            // 1. Проверка визуала Улучшений (Figma 156:1143)
            Assert(inDevLabel != null && inDevLabel.text == "В разработке", "Заглушка «В разработке» в зоне УЮТ на месте");
            Assert(inDevLabel.GetComponent<Button>() == null, "Заглушка «В разработке» неинтерактивна");

            string[] expectedIds = { "new_bed", "seed_lavender", "seed_sunflower", "drip_irrigation", "fertilizer_boost", "fast_customers", "craft_packaging", "extra_shelves", "auto_seller" };
            foreach (var id in expectedIds)
            {
                var nodeGo = mapViewport.Find($"MapContent/NodesContainer/Node_{id}");
                Assert(nodeGo != null, $"Узел Node_{id} присутствует на карте улучшений");
            }
            Assert(mapViewport.Find("MapContent/NodesContainer/Node_u1") == null, "В ветке УЮТ нет лишних узлов-заглушек");

            // Скриншот 1: начальный экран улучшений (камера в Зоне 2: (0, -10.8, -10))
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            Vector3 oldCamPos = cam.transform.position;
            cam.transform.position = new Vector3(0f, -10.8f, -10f);
            camCtrl?.UpdateButtonVisibility(ZoneCameraController.ZoneUpgrades);
            CaptureView(cam, "stage6_upgrades_initial.png");

            // Выдаём монеты для тестирования всех покупок
            gm.AddCoins(20000);
            mapView.UpdateCoinsLabel();

            // 2. Проверка «Новой грядки» (7 уровней: 20 / 65 / 180 / 420 / 950 / 2100 / 4500)
            int[] expectedBedCosts = { 20, 65, 180, 420, 950, 2100, 4500 };
            var newBedItem = upgradeManager.GetUpgrade("new_bed");
            Assert(newBedItem != null && newBedItem.MaxLevel == 7, "Новая грядка имеет 7 уровней");
            for (int lvl = 0; lvl < expectedBedCosts.Length; lvl++)
            {
                Assert(newBedItem.GetCurrentCost() == expectedBedCosts[lvl], $"Цена Новой грядки ур.{lvl + 1} = {expectedBedCosts[lvl]}");
                double before = gm.Coins;
                bool ok = upgradeManager.TryBuyUpgrade("new_bed");
                Assert(ok && Math.Abs(gm.Coins - (before - expectedBedCosts[lvl])) < 0.001, $"Уровень {lvl + 1} Новой грядки куплен за {expectedBedCosts[lvl]}");
            }
            Assert(newBedItem.IsMaxed, "Новая грядка достигла максимума (7/7)");
            Assert(grid.GetCell(3, 2).IsUnlocked && grid.GetCell(3, 3).IsUnlocked && grid.GetCell(2, 3).IsUnlocked,
                "Новая грядка открыла следующие клетки спиралью от центра");

            // 3. Проверка Селекции I (Лаванда = 40) и Селекции II (Подсолнух = 180)
            Assert(upgradeManager.GetUpgrade("seed_lavender").cost == 40, "Цена Селекции I (Лаванда) = 40");
            Assert(upgradeManager.TryBuyUpgrade("seed_lavender"), "Лаванда куплена");
            var lavender = plantDb.Plants[1];
            Assert(seedWheel.IsPlantUnlocked(lavender), "Сектор Лаванды открыт в колесе семян");

            Assert(upgradeManager.GetUpgrade("seed_sunflower").cost == 180, "Цена Селекции II (Подсолнух) = 180");
            Assert(upgradeManager.TryBuyUpgrade("seed_sunflower"), "Подсолнух куплен");
            var sunflower = plantDb.Plants[2];
            Assert(seedWheel.IsPlantUnlocked(sunflower), "Сектор Подсолнуха открыт в колесе семян");

            // Проверяем параметры Подсолнуха и повторяемый полив на 15с и 30с
            Assert(Mathf.Approximately(sunflower.GrowTime, 45f), "Время роста Подсолнуха = 45с");
            Assert(sunflower.SeedPrice == 45, "Цена семени Подсолнуха = 45");
            Assert(sunflower.SellPrice == 80, "Цена продажи Подсолнуха = 80");
            Assert(sunflower.FertilizerCost == 10, "Стоимость удобрения Подсолнуха = 10");
            Assert(Mathf.Approximately(sunflower.NeedsWaterTime, 15f) && sunflower.RepeatWatering, "Полив Подсолнуха каждые 15с (RepeatWatering=true)");

            var testCell = grid.GetCell(2, 2);
            testCell.Plant(sunflower);
            var elapsedField = typeof(GridCell).GetField("elapsedGrowthTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            elapsedField.SetValue(testCell, 15.1f);
            testCell.SendMessage("Update");
            Assert(testCell.State == PlantState.NeedsWater, "Подсолнух запросил 1-й полив на 15-й сек");
            testCell.Water();
            Assert(testCell.State == PlantState.Growing, "После 1-го полива Подсолнух снова растёт");
            elapsedField.SetValue(testCell, 30.1f);
            testCell.SendMessage("Update");
            Assert(testCell.State == PlantState.NeedsWater, "Подсолнух запросил 2-й полив на 30-й сек");
            testCell.Water();
            Assert(testCell.State == PlantState.Growing, "После 2-го полива Подсолнух продолжает рост до 45с");

            // 4. Проверка 2-уровневого улучшения удобрений (150 -> 25%, 600 -> 35%) + Капельный полив (300)
            var fertItem = upgradeManager.GetUpgrade("fertilizer_boost");
            Assert(fertItem != null && fertItem.MaxLevel == 2, "Улучшение удобрений имеет 2 уровня");
            Assert(fertItem.GetCurrentCost() == 150, "Цена ур.1 удобрений (Минеральный концентрат) = 150");
            Assert(Mathf.Approximately(upgradeManager.GetFertilizerCutBonus(), 0f), "До покупки бонус среза удобрения = 0%");
            Assert(upgradeManager.TryBuyUpgrade("fertilizer_boost"), "Улучшение удобрений ур.1 куплено");
            Assert(Mathf.Approximately(upgradeManager.GetFertilizerCutBonus(), 0.10f), "После ур.1 бонус среза = +10% (итого 25%)");

            // Протестируем реальный срез 25% через Apply(Fertilizer)
            var gerbera = plantDb.Plants[0]; // growTime 5s
            var fertCell = grid.GetCell(3, 2);
            fertCell.Plant(gerbera);
            fertCell.Apply(ItemInHand.CreateFertilizer());
            float afterCutElapsed = (float)elapsedField.GetValue(fertCell);
            Assert(Mathf.Approximately(afterCutElapsed, 5f * 0.25f), $"Удобрение ур.1 срезало 25% времени (ожидалось 1.25с, факт: {afterCutElapsed})");

            // Уровень 2: Стимулятор корней (600 -> срез 35%)
            Assert(fertItem.GetCurrentCost() == 600, "Цена ур.2 удобрений (Стимулятор корней) = 600");
            Assert(upgradeManager.TryBuyUpgrade("fertilizer_boost"), "Улучшение удобрений ур.2 куплено");
            Assert(Mathf.Approximately(upgradeManager.GetFertilizerCutBonus(), 0.20f), "После ур.2 бонус среза = +20% (итого 35%)");
            var fertCell2 = grid.GetCell(3, 3);
            fertCell2.Plant(gerbera);
            fertCell2.Apply(ItemInHand.CreateFertilizer());
            float afterCutElapsed2 = (float)elapsedField.GetValue(fertCell2);
            Assert(Mathf.Approximately(afterCutElapsed2, 5f * 0.35f), $"Удобрение ур.2 срезало 35% времени (ожидалось 1.75с, факт: {afterCutElapsed2})");

            // Капельный полив (300 -> при запросе воды не встаёт на паузу, полив автоматически)
            Assert(upgradeManager.GetUpgrade("drip_irrigation").cost == 300, "Цена Капельного полива = 300");
            Assert(upgradeManager.TryBuyUpgrade("drip_irrigation"), "Капельный полив куплен");
            var autoWaterCell = grid.GetCell(2, 3);
            autoWaterCell.Plant(sunflower);
            elapsedField.SetValue(autoWaterCell, 15.1f);
            autoWaterCell.SendMessage("Update");
            Assert(autoWaterCell.State == PlantState.Growing, "При Капельном поливе Подсолнух НЕ встаёт на паузу (остаётся Growing)");

            // 5. Проверка ветки ТОРГОВЛЯ
            // 5.1 Приток покупателей (60)
            custConfig.SetSpawnIntervalMultiplier(1f);
            Assert(upgradeManager.GetUpgrade("fast_customers").cost == 60, "Цена Притока покупателей = 60");
            Assert(upgradeManager.TryBuyUpgrade("fast_customers"), "Приток покупателей куплен");
            Assert(Mathf.Approximately(custConfig.SpawnIntervalMultiplier, 0.5f), "Интервал спавна сокращён в 2 раза");

            // 5.2 Крафтовая упаковка (80 -> +10%)
            Assert(upgradeManager.GetUpgrade("craft_packaging").cost == 80, "Цена Крафтовой упаковки = 80");
            Assert(upgradeManager.TryBuyUpgrade("craft_packaging"), "Крафтовая упаковка куплена");
            Assert(Mathf.Approximately(upgradeManager.GetSellPriceMultiplier(), 1.10f), "Множитель цены продажи = 1.10 (+10%)");
            Assert(customerManager.GetFinalSellPrice(gerbera, 8) == 9, $"Гербера с Крафтовой упаковкой продаётся за 9 (8*1.10=8.8->9, факт: {customerManager.GetFinalSellPrice(gerbera, 8)})");

            // 5.3 Дополнительные полки (60 -> 9, 280 -> 12) + правило блокировки до полной покупки (6.7)
            var shelvesItem = upgradeManager.GetUpgrade("extra_shelves");
            var sellerNode = mapViewport.Find("MapContent/NodesContainer/Node_auto_seller").GetComponent<UpgradeNodeView>();
            Assert(shelvesItem != null && shelvesItem.MaxLevel == 2, "Дополнительные полки имеют 2 уровня");
            Assert(shelvesItem.GetCurrentCost() == 60, "Цена ур.1 Доп. полок = 60");
            Assert(shopInventory.MaxCapacity == 6, "Начальная вместимость витрины = 6");
            Assert(upgradeManager.TryBuyUpgrade("extra_shelves"), "Доп. полки ур.1 куплены");
            Assert(shopInventory.MaxCapacity == 9, $"Вместимость витрины расширена до 9 (факт: {shopInventory.MaxCapacity})");
            mapView.RefreshAllNodes();
            Assert(sellerNode.State == UpgradeNodeState.Locked, "Найм Продавца остаётся заблокирован после 1/2 уровня Доп. полок");
            Assert(shelvesItem.GetCurrentCost() == 280, "Цена ур.2 Доп. полок = 280");
            Assert(upgradeManager.TryBuyUpgrade("extra_shelves"), "Доп. полки ур.2 куплены");
            Assert(shopInventory.MaxCapacity == 12, $"Вместимость витрины расширена до 12 (факт: {shopInventory.MaxCapacity})");
            mapView.RefreshAllNodes();
            Assert(sellerNode.State == UpgradeNodeState.Available, "Найм Продавца открылся после полной покупки 2/2 уровней Доп. полок");

            // Скриншот 2: Дерево улучшений в прогрессе (купленные узлы + тултип на Найм Продавца)
            mapView.RefreshAllNodes();
            mapView.ShowTooltip(sellerNode);
            CaptureView(cam, "stage6_upgrades_progressed.png");
            mapView.HideTooltip();

            // 5.4 Найм Продавца (450 -> авто-продажа каждые 10 секунд + визуальный индикатор)
            Assert(!autoSellerBadge.activeSelf, "Индикатор авто-продавца скрыт до покупки");
            Assert(upgradeManager.GetUpgrade("auto_seller").cost == 450, "Цена Найма Продавца = 450");
            Assert(upgradeManager.TryBuyUpgrade("auto_seller"), "Найм Продавца куплен");
            Assert(customerManager.HasAutoSeller && autoSellerBadge.activeSelf, "Авто-продавец активирован и индикатор отображается у кассы");

            // Заполняем все 12 слотов на стеллаже и проверяем авто-продажу
            for (int i = 0; i < 12; i++)
            {
                bool added = shopInventory.TryAddFlower(i % 2 == 0 ? gerbera : lavender);
                Assert(added, $"Цветок #{i + 1} помещён на расширенную 12-слотовую витрину");
            }
            shelfSlots.RefreshSlots();

            customer.Initialize(custConfig);
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestOrder(gerbera);
            orderBubble.Show(gerbera, 30f, true, false);
            counterButtons.Show(gerbera, true, false, customerManager.GetFinalSellPrice(gerbera));

            // Прогоняем тик авто-продавца до 7.2с для скриншота таймера
            var tickMethod = typeof(CustomerManager).GetMethod("TickAutoSeller", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var autoTimerField = typeof(CustomerManager).GetField("autoSellTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            autoTimerField.SetValue(customerManager, 6.8f);
            tickMethod.Invoke(customerManager, new object[] { true });

            cam.transform.position = oldCamPos;
            camCtrl?.UpdateButtonVisibility(ZoneCameraController.ZoneShop);
            CaptureView(cam, "stage6_shop_autoseller_and_12shelves.png");

            // Доводим таймер авто-продавца до 10с -> должна сработать автоматическая продажа!
            double coinsBeforeAutoSell = gm.Coins;
            int expectedAutoEarned = customerManager.GetFinalSellPrice(gerbera, shopInventory.GetNextFlowerSellPrice(gerbera));
            autoTimerField.SetValue(customerManager, 10.05f);
            tickMethod.Invoke(customerManager, new object[] { true });

            Assert(shopInventory.TotalFlowerCount == 11, "Авто-продавец автоматически списал цветок с витрины (12 -> 11)");
            Assert(Math.Abs(gm.Coins - (coinsBeforeAutoSell + expectedAutoEarned)) < 0.001,
                $"Авто-продавец начислил {expectedAutoEarned} монет (было {coinsBeforeAutoSell}, стало {gm.Coins})");
            Assert(customer.State == CustomerState.Leaving, "Покупатель доволен и уходит после авто-продажи");

            Debug.Log("==================================================================");
            Debug.Log("[Stage6TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 6 ПРОЙДЕНЫ! (100% PASS)");
            Debug.Log("==================================================================");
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
                throw new Exception($"Тест Этапа 6 провален: {message}");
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

            Debug.Log($"[Stage6TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
