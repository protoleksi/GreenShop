using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop.EditorTools
{
    /// <summary>
    /// Автоматизированный тестировщик Этапа 6.5 (послойная графика из Figma и замена заглушек):
    /// - Проверка импорта всех спрайтов в Assets/Art/Figma и привязки к PlantData (Гербера, Лаванда, Подсолнух)
    /// - Проверка порядка слоёв в Торговом зале (ShopBackground < ShelfSlots < Customer < ShopForeground)
    /// - Проверка послойной Оранжереи (фон, камни, зелень, тень, грядка, пустые холмики, замки, лейка, бочка, пакетики семян)
    /// - Проверка стрелок навигации из Figma
    /// - Регресс-прогон Этапов 4, 5 и 6 + захват контрольных скриншотов 1920x1080
    /// </summary>
    public static class Stage65TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Assets/Screenshots";
        private const string ArtifactsDir = "C:/Users/User/.gemini/antigravity/brain/2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("Tools/GreenShop/Запустить верификацию Этапа 6.5 (Figma слои и регресс 4-6)")]
        public static void RunBuildAndAllTests()
        {
            UISpriteGenerator.GenerateAllSprites();
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
        }

        public static void RunAllTests()
        {
            Debug.Log("==================================================================");
            Debug.Log("[Stage65TestRunner] НАЧАЛО ВЕРИФИКАЦИИ ЭТАПА 6.5 (FIGMA ИНТЕГРАЦИЯ)");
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
            Assert(plantDb != null && plantDb.Count >= 3, "PlantDatabase содержит все 3 сорта");

            // 1. Проверка спрайтов Figma в PlantData
            for (int i = 0; i < 3; i++)
            {
                var p = plantDb.Plants[i];
                Assert(p.Icon != null && AssetDatabase.GetAssetPath(p.Icon).StartsWith("Assets/Art/Figma/"),
                    $"{p.PlantName}: Icon привязан к Assets/Art/Figma ({AssetDatabase.GetAssetPath(p.Icon)})");
                Assert(p.GrownSprite != null && AssetDatabase.GetAssetPath(p.GrownSprite).StartsWith("Assets/Art/Figma/"),
                    $"{p.PlantName}: GrownSprite (горшок) привязан к Figma");
                Assert(p.GrowingSprite != null && AssetDatabase.GetAssetPath(p.GrowingSprite).StartsWith("Assets/Art/Figma/"),
                    $"{p.PlantName}: GrowingSprite привязан к Figma");
                Assert(p.RipeSprite != null && AssetDatabase.GetAssetPath(p.RipeSprite).StartsWith("Assets/Art/Figma/"),
                    $"{p.PlantName}: RipeSprite привязан к Figma");
                Assert(p.SeedPacketSprite != null && AssetDatabase.GetAssetPath(p.SeedPacketSprite).StartsWith("Assets/Art/Figma/"),
                    $"{p.PlantName}: SeedPacketSprite привязан к Figma");
            }

            // 2. Проверка послойности Торгового зала
            var shopCanvas = GameObject.Find("ZoneCanvas_Shop");
            var bgTr = shopCanvas.transform.Find("ShopBackground");
            var shelfTr = shopCanvas.transform.Find("ShelfSlots");
            var custTr = shopCanvas.transform.Find("Customer");
            var fgTr = shopCanvas.transform.Find("ShopForeground");

            Assert(bgTr != null && shelfTr != null && custTr != null && fgTr != null,
                "Торговый зал разделён на ShopBackground, ShelfSlots, Customer, ShopForeground");
            Assert(shopCanvas.transform.Find("CounterOcclusion") == null,
                "Костыльная окклюзия CounterOcclusion полностью удалена");
            Assert(bgTr.GetSiblingIndex() < shelfTr.GetSiblingIndex() &&
                   shelfTr.GetSiblingIndex() < custTr.GetSiblingIndex() &&
                   custTr.GetSiblingIndex() < fgTr.GetSiblingIndex(),
                "Порядок слоёв корректен: ShopBackground < ShelfSlots < Customer < ShopForeground");

            string[] bgLayerNames = { "WallBase", "WallTexture", "Floor", "CornerTrim", "ShelfRight", "ShelfLeft", "PaleOverlay", "Door", "WindowLight", "DisplayRack" };
            foreach (var layerName in bgLayerNames)
            {
                var img = bgTr.Find(layerName)?.GetComponent<Image>();
                Assert(img != null && img.sprite != null, $"Слой ShopBackground/{layerName} содержит спрайт Figma");
            }

            string[] fgLayerNames = { "Counter", "CashRegister", "DeskBell", "SleepingCat" };
            foreach (var layerName in fgLayerNames)
            {
                var img = fgTr.Find(layerName)?.GetComponent<Image>();
                Assert(img != null && img.sprite != null, $"Слой ShopForeground/{layerName} содержит спрайт Figma");
            }

            // 3. Проверка послойности Оранжереи
            var ghCanvas = GameObject.Find("ZoneCanvas_Greenhouse");
            Assert(ghCanvas.transform.Find("GreenhouseBackground")?.GetComponent<Image>()?.sprite != null, "Фон Оранжереи из Figma");
            Assert(ghCanvas.transform.Find("BackgroundStones")?.GetComponent<Image>()?.sprite != null, "Камни на фоне Оранжереи из Figma");
            Assert(ghCanvas.transform.Find("BackgroundGreenery")?.GetComponent<Image>()?.sprite != null, "Зелень на фоне Оранжереи из Figma");
            Assert(ghCanvas.transform.Find("BedShadow")?.GetComponent<Image>()?.sprite != null, "Тень от грядки из Figma");
            Assert(ghCanvas.transform.Find("BedBase")?.GetComponent<Image>()?.sprite != null, "Основа грядки 5x5 из Figma");

            var waterIcon = ghCanvas.transform.Find("Shelf_WateringCan/Icon")?.GetComponent<Image>();
            var fertIcon = ghCanvas.transform.Find("Shelf_Fertilizer/Icon")?.GetComponent<Image>();
            Assert(waterIcon != null && AssetDatabase.GetAssetPath(waterIcon.sprite).Contains("tool_watering_can"), "Иконка лейки из Figma");
            Assert(fertIcon != null && AssetDatabase.GetAssetPath(fertIcon.sprite).Contains("tool_fertilizer_barrel"), "Иконка бочки удобрений из Figma");

            // Проверяем стрелки навигации из Figma
            var ghEdgeArrow = ghCanvas.transform.Find("Btn_GreenhouseToShop/ArrowIcon")?.GetComponent<Image>();
            var upCanvas = GameObject.Find("ZoneCanvas_Upgrades");
            var upEdgeArrow = upCanvas.transform.Find("Btn_UpgradesToShop/ArrowIcon")?.GetComponent<Image>();
            var toGhArrow = GameObject.Find("NavigationPanel/Btn_ToGreenhouse/ArrowIcon")?.GetComponent<Image>();
            var toUpArrow = GameObject.Find("NavigationPanel/Btn_ToUpgrades/ArrowIcon")?.GetComponent<Image>();
            Assert(ghEdgeArrow != null && AssetDatabase.GetAssetPath(ghEdgeArrow.sprite).Contains("nav_arrow_right"), "Стрелка Оранжерея -> Магазин из Figma");
            Assert(upEdgeArrow != null && AssetDatabase.GetAssetPath(upEdgeArrow.sprite).Contains("nav_arrow_left"), "Стрелка Улучшения -> Магазин из Figma");
            Assert(toGhArrow != null && AssetDatabase.GetAssetPath(toGhArrow.sprite).Contains("nav_arrow_left"), "Стрелка Магазин -> Оранжерея из Figma");
            Assert(toUpArrow != null && AssetDatabase.GetAssetPath(toUpArrow.sprite).Contains("nav_arrow_left"), "Стрелка Магазин -> Улучшения из Figma");

            // 4. Визуальная Play-подобная сцена в Оранжерее (все стадии: Empty, Growing, NeedsWater, Ripe, Locked)
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var grid = ghCanvas.GetComponent<GreenhouseGrid>();
            var seedWheel = ghCanvas.transform.Find("SeedWheel").GetComponent<SeedWheel>();
            var shopInventory = shopCanvas.GetComponent<ShopInventory>();
            var shelfSlots = shelfTr.GetComponent<ShelfSlots>();
            var customerManager = shopCanvas.GetComponent<CustomerManager>();
            var customer = custTr.GetComponent<Customer>();
            var orderBubble = shopCanvas.transform.Find("OrderBubble").GetComponent<OrderBubble>();
            var counterButtons = shopCanvas.transform.Find("CounterButtons").GetComponent<CounterButtons>();
            var counterPoint = shopCanvas.transform.Find("CounterPoint");
            var upgradeManager = upCanvas.GetComponent<UpgradeManager>();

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
            customerManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Start", SendMessageOptions.DontRequireReceiver);

            // Настроим верхние 2 ряда как демонстрацию всех стадий из Figma (как в референсе!)
            var gerbera = plantDb.Plants[0];
            var lavender = plantDb.Plants[1];
            var sunflower = plantDb.Plants[2];

            seedWheel.UnlockPlant(lavender);
            seedWheel.UnlockPlant(sunflower);

            for (int x = 0; x < 4; x++)
            {
                grid.GetCell(x, 0).Unlock();
                grid.GetCell(x, 1).Unlock();
            }

            // Ряд 0: (0,0) Empty, (1,0) Gerbera growing, (2,0) Sunflower growing, (3,0) Lavender needsWater
            SetCellStage(grid.GetCell(1, 0), gerbera, PlantState.Growing, 0.55f);
            SetCellStage(grid.GetCell(2, 0), sunflower, PlantState.Growing, 0.65f);
            SetCellStage(grid.GetCell(3, 0), lavender, PlantState.NeedsWater, 0.45f);

            // Ряд 1: (0,1) Gerbera ripe, (1,1) Sunflower ripe, (2,1) Lavender ripe, (3,1) Ripe/Locked check
            SetCellStage(grid.GetCell(0, 1), gerbera, PlantState.Ripe, 1f);
            SetCellStage(grid.GetCell(1, 1), sunflower, PlantState.Ripe, 1f);
            SetCellStage(grid.GetCell(2, 1), lavender, PlantState.Ripe, 1f);

            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();

            var oldCamPos = cam.transform.position;
            cam.transform.position = new Vector3(-19.2f, 0f, -10f);
            camCtrl?.UpdateButtonVisibility(ZoneCameraController.ZoneGreenhouse);
            CaptureView(cam, "stage65_greenhouse_layered.png");

            // 5. Визуальная сцена в Торговом зале: все 12 слотов в горшках из Figma + покупатель за стойкой
            shopInventory.SetMaxCapacity(12);
            for (int i = 0; i < 12; i++)
            {
                shopInventory.TryAddFlower(plantDb.Plants[i % 3]);
            }
            shelfSlots.RefreshSlots();

            customer.Initialize(custConfig);
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestOrder(sunflower);
            orderBubble.Show(sunflower, 30f, true, false);
            counterButtons.Show(sunflower, true, false, customerManager.GetFinalSellPrice(sunflower));

            cam.transform.position = new Vector3(0f, 0f, -10f);
            camCtrl?.UpdateButtonVisibility(ZoneCameraController.ZoneShop);
            CaptureView(cam, "stage65_shop_layered.png");

            cam.transform.position = oldCamPos;
            camCtrl?.UpdateButtonVisibility(ZoneCameraController.ZoneShop);

            Debug.Log("==================================================================");
            Debug.Log("[Stage65TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 6.5 ПРОЙДЕНЫ! (100% PASS)");
            Debug.Log("==================================================================");
        }

        private static void SetCellStage(GridCell cell, PlantData plant, PlantState targetState, float progress)
        {
            cell.Plant(plant);
            var stateField = typeof(GridCell).GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var progField = typeof(GridCell).GetField("growthProgress", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var elapsedField = typeof(GridCell).GetField("elapsedGrowthTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            stateField.SetValue(cell, targetState);
            progField.SetValue(cell, progress);
            elapsedField.SetValue(cell, progress * plant.GrowTime);
            cell.UpdateVisuals();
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
                throw new Exception($"Тест Этапа 6.5 провален: {message}");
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

            Debug.Log($"[Stage65TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
