using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop.EditorTools
{
    /// <summary>
    /// Автоматизированный тест-раннер Этапа 7.5 (волны покупателей, логика '?',
    /// удаление Капельного полива, цены и динамическая цена удобрений, синхронизация горшков) + регрессия.
    /// </summary>
    public static class Stage75TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7.5 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7.5 + регрессия 7, 6.5, 4, 5, 6) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage7TestRunner.RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7.5 И РЕГРЕССИИ ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7.5 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage75TestRunner] Начинаем тестирование Этапа 7.5 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            SaveSystem.DeleteSave();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var grid = UnityEngine.Object.FindAnyObjectByType<GreenhouseGrid>();
            var interactionCtrl = UnityEngine.Object.FindAnyObjectByType<InteractionController>();
            var upgrades = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
            var mapView = UnityEngine.Object.FindAnyObjectByType<UpgradeMapView>();
            var shop = UnityEngine.Object.FindAnyObjectByType<ShopInventory>();
            var shelfSlots = UnityEngine.Object.FindAnyObjectByType<ShelfSlots>(FindObjectsInactive.Include);
            var customers = UnityEngine.Object.FindAnyObjectByType<CustomerManager>(FindObjectsInactive.Include);
            var orderBubble = UnityEngine.Object.FindAnyObjectByType<OrderBubble>(FindObjectsInactive.Include);
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            var custConfig = AssetDatabase.LoadAssetAtPath<CustomerConfig>("Assets/Data/CustomerConfig.asset");
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var cam = Camera.main;

            Assert(gm != null && grid != null && interactionCtrl != null && upgrades != null && shop != null && customers != null, "Все ключевые менеджеры найдены в сцене.");
            Assert(custConfig != null && plantDb != null, "CustomerConfig и PlantDatabase загружены.");

            // Инициализируем компоненты
            InvokeMethod(gm, "Awake");
            InvokeMethod(upgrades, "Awake");
            InvokeMethod(grid, "Awake");
            InvokeMethod(grid, "Start");
            InvokeMethod(interactionCtrl, "Awake");
            InvokeMethod(shop, "Awake");
            InvokeMethod(shelfSlots, "Awake");
            InvokeMethod(shelfSlots, "Start");
            InvokeMethod(orderBubble, "Awake");
            InvokeMethod(customers, "Awake");
            InvokeMethod(customers, "Start");

            // 1. Проверка волн покупателей (CustomerConfig + CustomerLifecycleRoutine)
            custConfig.SetSpawnIntervalMultiplier(1f);
            Assert(custConfig.WaveSize == 3, $"Размер волны = 3 (факт: {custConfig.WaveSize}).");
            Assert(Mathf.Approximately(custConfig.IntraWaveDelay, 0f), $"Пауза внутри волны = 0 (факт: {custConfig.IntraWaveDelay}).");
            Assert(custConfig.BaseWaveCooldown < 15f && custConfig.BaseWaveCooldown >= 12f,
                $"Перерыв между волнами сокращён примерно на 1/3 от 20с (факт: {custConfig.BaseWaveCooldown}с).");

            float baseCooldown = custConfig.WaveCooldown;
            customers.ApplyFastCustomersUpgrade(0.5f);
            Assert(Mathf.Approximately(custConfig.WaveCooldown, baseCooldown * 0.5f),
                $"Улучшение fast_customers вдвое сокращает перерыв между волнами ({baseCooldown} -> {custConfig.WaveCooldown}).");
            custConfig.SetSpawnIntervalMultiplier(1f);

            // Прогоняем корутину волны через Reflection, проверяя что 3 клиента спавнятся без паузы, а потом идёт перерыв
            var routineMethod = typeof(CustomerManager).GetMethod("CustomerLifecycleRoutine", BindingFlags.Instance | BindingFlags.NonPublic);
            var routine = (IEnumerator)routineMethod.Invoke(customers, null);
            Assert(routine.MoveNext(), "Корутина перешла к начальной задержке.");
            Assert(routine.Current is WaitForSeconds, "Первый yield — начальная задержка перед волной.");

            var fIsActive = typeof(CustomerManager).GetField("isCustomerActive", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 3; i++)
            {
                // На каждом из 3 клиентов корутина спавнит клиента и ждёт (yield return null) пока isCustomerActive == true
                fIsActive.SetValue(customers, false);
                Assert(routine.MoveNext(), $"Клиент {i + 1}/3 в волне заспавнился.");
                Assert(customers.IsCustomerActive, $"Клиент {i + 1}/3 активен сразу (без паузы между 1-2-3).");
                Assert(routine.Current == null, $"Внутри волны после клиента {i + 1} нет WaitForSeconds.");
            }
            // После завершения 3-го клиента корутина обязана уйти на перерыв WaitForSeconds
            fIsActive.SetValue(customers, false);
            Assert(routine.MoveNext(), "После 3-го клиента волна завершена.");
            Assert(routine.Current is WaitForSeconds, "После 3-го клиента начался перерыв между волнами (WaitForSeconds).");

            // 2. Проверка логики свободного заказа '?' (при разном количестве, при равенстве и при разных синергийных ценах)
            var gerbera = plantDb.Plants[0];   // 8
            var lavender = plantDb.Plants[1];  // 25
            var sunflower = plantDb.Plants[2]; // 80
            shop.SetMaxCapacity(12);
            shop.ApplySaveData(new List<ShopFlowerItem>());

            // Сценарий А: разное количество (2 Герберы по 8, 1 Подсолнух за 80) -> выбирается Гербера (её больше: 2 > 1)
            shop.TryAddFlower(sunflower, 80, 1);
            shop.TryAddFlower(gerbera, 8, 1);
            shop.TryAddFlower(gerbera, 9, 1);
            var bestA = shop.GetBestAnyFlowerItem(plantDb);
            Assert(bestA != null && bestA.plantId == gerbera.Id && bestA.calculatedSellPrice == 9,
                $"При 2 Герберах и 1 Подсолнухе '?' выбирает Герберу, и самый дорогой её экземпляр (9) (факт: {bestA?.plantId}, {bestA?.calculatedSellPrice}).");

            // Потребляем через CustomerManager свободный заказ '?'
            customers.SetTestAnyFlowerOrder();
            Assert(customers.CheckOrderInStock(out PlantData previewPlantA, out int previewPriceA) && previewPlantA == gerbera && previewPriceA == 9,
                "CustomerManager.CheckOrderInStock показывает приоритетный цветок '?' (Гербера 9).");
            Assert(shop.TryConsumeFirstAvailableFlower(plantDb, out PlantData soldA, out int soldPriceA) && soldA == gerbera && soldPriceA == 9,
                "Списание по '?' продаёт именно Герберу за 9.");

            // Сценарий Б: равное максимальное количество (1 Подсолнух=80, 1 Гербера=8, 1 Лаванда=25) -> выбирается Подсолнух (самый дорогой)
            shop.ApplySaveData(new List<ShopFlowerItem>());
            shop.TryAddFlower(gerbera, 8, 1);
            shop.TryAddFlower(lavender, 25, 1);
            shop.TryAddFlower(sunflower, 80, 1);
            var bestB = shop.GetBestAnyFlowerItem(plantDb);
            Assert(bestB != null && bestB.plantId == sunflower.Id && bestB.calculatedSellPrice == 80,
                $"При равном количестве (1:1:1) '?' выбирает самый дорогой сорт — Подсолнух (факт: {bestB?.plantId}).");

            // Сценарий В: равное max количество (2 Лаванды: 25 и 30, 2 Герберы: 8 и 10, 1 Подсолнух: 80) -> выбирается Лаванда за 30
            shop.ApplySaveData(new List<ShopFlowerItem>());
            shop.TryAddFlower(sunflower, 80, 1);
            shop.TryAddFlower(gerbera, 8, 1);
            shop.TryAddFlower(gerbera, 10, 1);
            shop.TryAddFlower(lavender, 25, 1);
            shop.TryAddFlower(lavender, 30, 1);
            var bestC = shop.GetBestAnyFlowerItem(plantDb);
            Assert(bestC != null && bestC.plantId == lavender.Id && bestC.calculatedSellPrice == 30,
                $"При 2 Герберах, 2 Лавандах и 1 Подсолнухе '?' выбирает Лаванду за 30 (факт: {bestC?.plantId}, {bestC?.calculatedSellPrice}).");

            // 3. Проверка удаления «Капельного полива» (drip_irrigation) и совместимости старого сохранения
            Assert(upgrades.GetUpgrade("drip_irrigation") == null, "Улучшение drip_irrigation полностью удалено из UpgradeManager.");
            var upgradesCanvas = GameObject.Find("ZoneCanvas_Upgrades");
            var nodesContainer = upgradesCanvas?.transform.Find("MapViewport/MapContent/NodesContainer");
            Assert(nodesContainer != null && nodesContainer.Find("Node_drip_irrigation") == null, "Узел Node_drip_irrigation отсутствует в дереве улучшений.");

            // Загружаем legacy SaveData с drip_irrigation — ошибок не возникает
            upgrades.ApplySaveData(new List<UpgradeSaveData>
            {
                new UpgradeSaveData { id = "drip_irrigation", currentLevel = 1, isPurchased = true },
                new UpgradeSaveData { id = "seed_lavender", currentLevel = 1, isPurchased = true }
            });
            Assert(upgrades.IsPurchased("seed_lavender") && !upgrades.IsPurchased("drip_irrigation"),
                "Старое сохранение с drip_irrigation загружается без ошибок и игнорирует удалённый узел.");

            // Скриншот дерева улучшений без drip_irrigation
            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneUpgrades);
            cam.transform.position = new Vector3(0f, -10.8f, -10f);
            CaptureView(cam, "stage75_upgrades_no_drip.png");

            // 4. Проверка цены цветка (без буквы 'м'), бочки удобрений (без цены 5) и динамической цены удобрений на грядках
            var ghCanvas = GameObject.Find("ZoneCanvas_Greenhouse");
            var shelfFert = ghCanvas?.transform.Find("Shelf_Fertilizer");
            Assert(shelfFert != null, "Shelf_Fertilizer найден в Оранжерее.");
            var fertSource = shelfFert.GetComponent<ShelfItemSource>();
            fertSource.UpdateVisuals();
            Assert(shelfFert.Find("LabelBg/PriceBadge") == null, "У мешка/бочки удобрений справа убрана фиксированная цена.");

            // Открываем 2 грядки, сажаем Герберу (fertCost = 1) и Подсолнух (fertCost = 10), ставим монеты = 5
            gm.ApplySaveData(new SaveData { coins = 5.0 });
            var cellCenter = grid.GetCell(2, 2);
            var cellRight = grid.GetCell(3, 2);
            cellRight.Initialize(3, 2, true);
            InvokeMethod(cellCenter, "OnEnable");
            InvokeMethod(cellRight, "OnEnable");

            Assert(cellCenter.Plant(gerbera), "Гербера посажена в (2, 2).");
            Assert(cellRight.Plant(sunflower), "Подсолнух посажен в (3, 2).");

            // Проверяем CellPrice без 'м'
            var cellPriceTmp = cellCenter.transform.Find("CellPrice")?.GetComponent<TMP_Text>();
            Assert(cellPriceTmp != null && cellPriceTmp.gameObject.activeSelf && !cellPriceTmp.text.Contains("м"),
                $"Цена цветка на грядке отображается без буквы 'м': '{cellPriceTmp?.text}'.");

            var fertBadgeCenter = cellCenter.transform.Find("FertilizerPrice")?.gameObject;
            var fertTextCenter = cellCenter.transform.Find("FertilizerPrice/Text")?.GetComponent<TMP_Text>();
            var fertBadgeRight = cellRight.transform.Find("FertilizerPrice")?.gameObject;
            var fertTextRight = cellRight.transform.Find("FertilizerPrice/Text")?.GetComponent<TMP_Text>();
            Assert(fertBadgeCenter != null && !fertBadgeCenter.activeSelf, "Когда мешок удобрений не в руке, цена удобрения скрыта.");

            // Берём мешок удобрений кликом -> Гербера (1) жёлтая, Подсолнух (10 > 5 монет) красный!
            interactionCtrl.PickItem(ItemInHand.CreateFertilizer());
            Assert(fertBadgeCenter.activeSelf && fertTextCenter.text == "1", $"При взятии удобрения Гербера показывает '1' (факт: '{fertTextCenter.text}').");
            Assert(fertTextCenter.color.r > 0.8f && fertTextCenter.color.g > 0.7f, "При достатке монет (5 >= 1) цена удобрения светло-золотая.");
            Assert(fertBadgeRight.activeSelf && fertTextRight.text == "10", $"Подсолнух показывает '10' (факт: '{fertTextRight.text}').");
            Assert(fertTextRight.color.r > 0.8f && fertTextRight.color.g < 0.5f, "При нехватке монет (5 < 10) цена удобрения красная.");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneGreenhouse);
            cam.transform.position = new Vector3(-19.2f, 0f, -10f);
            CaptureView(cam, "stage75_greenhouse_fertilizer.png");

            // Отпускаем мешок удобрений -> цены удобрения скрываются
            interactionCtrl.ClearItem();
            Assert(!fertBadgeCenter.activeSelf && !fertBadgeRight.activeSelf, "После отмены инструмента цены удобрения снова скрыты.");

            // 5. Проверка синхронизации горшков на витрине (ShelfSlots) и в пузыре заказа (OrderBubble)
            shop.ApplySaveData(new List<ShopFlowerItem>());
            shop.TryAddFlower(gerbera, 8, 1);
            shelfSlots.RefreshSlots();
            orderBubble.Show(gerbera, 25f, true, false, false);

            var shelfFirstImg = GameObject.Find("ZoneCanvas_Shop/ShelfSlots/Slot_0_0/FlowerVisual")?.GetComponent<Image>();
            var bubbleIconImg = orderBubble.transform.Find("PlantIcon")?.GetComponent<Image>();
            Assert(shelfFirstImg != null && bubbleIconImg != null, "Спрайты полки и пузыря заказа найдены.");
            Assert(shelfFirstImg.sprite == bubbleIconImg.sprite,
                $"Спрайты на витрине и в OrderBubble совпадают ({shelfFirstImg.sprite?.name} == {bubbleIconImg.sprite?.name}).");
            Assert(shelfFirstImg.color == Color.white && bubbleIconImg.color == Color.white,
                $"Цвета горшков на витрине ({shelfFirstImg.color}) и в OrderBubble ({bubbleIconImg.color}) идентичны (без жёлтого тинта).");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneShop);
            cam.transform.position = new Vector3(0f, 0f, -10f);
            CaptureView(cam, "stage75_shop_pots_sync.png");

            SaveSystem.DeleteSave();
            Debug.Log("=== [Stage75TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7.5 ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        private static void InvokeMethod(object target, string methodName)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, null);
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
                throw new Exception($"Тест Этапа 7.5 провален: {message}");
            }
        }

        private static void CaptureView(Camera cam, string fileName)
        {
            int width = 1920;
            int height = 1080;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prevRt = cam.targetTexture;
            var prevRect = cam.rect;

            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = 5.4f;
            cam.targetTexture = rt;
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
                File.WriteAllBytes(Path.Combine(ArtifactsDir, fileName), bytes);
            }
            Debug.Log($"[Stage75TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
