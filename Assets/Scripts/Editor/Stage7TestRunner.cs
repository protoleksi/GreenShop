using System;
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
    /// Автоматические проверки Этапа 7 (SaveSystem на PlayerPrefs, восстановление состояния и финал сезона) + полная регрессия.
    /// </summary>
    public static class Stage7TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7 + регрессия 6.5, 4, 5, 6) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7 И РЕГРЕССИИ ЗАВЕРШЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage7TestRunner] Начинаем тестирование Этапа 7 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            SaveSystem.DeleteSave();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var saveMgr = UnityEngine.Object.FindAnyObjectByType<SaveManager>();
            var grid = UnityEngine.Object.FindAnyObjectByType<GreenhouseGrid>();
            var upgrades = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
            var shop = UnityEngine.Object.FindAnyObjectByType<ShopInventory>();
            var customers = UnityEngine.Object.FindAnyObjectByType<CustomerManager>();
            var seasonUi = UnityEngine.Object.FindAnyObjectByType<SeasonEndUI>();
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");
            var cam = Camera.main;

            Assert(gm != null, "GameManager найден в сцене.");
            Assert(saveMgr != null, "SaveManager найден в сцене.");
            Assert(grid != null, "GreenhouseGrid найден в сцене.");
            Assert(upgrades != null, "UpgradeManager найден в сцене.");
            Assert(shop != null, "ShopInventory найден в сцене.");
            Assert(customers != null, "CustomerManager найден в сцене.");
            Assert(seasonUi != null, "SeasonEndUI найден в сцене.");
            Assert(gameConfig != null, "GameConfig.asset найден.");
            Assert(plantDb != null, "PlantDatabase.asset найден.");

            // Инициализируем синглтоны (как при Awake/Start)
            InvokeMethod(gm, "Awake");
            InvokeMethod(saveMgr, "Awake");
            InvokeMethod(upgrades, "Awake");
            InvokeMethod(grid, "Awake");
            InvokeMethod(grid, "Start");
            InvokeMethod(shop, "Awake");
            InvokeMethod(customers, "Awake");
            InvokeMethod(seasonUi, "Awake");
            InvokeMethod(seasonUi, "Start");

            // 1. Проверяем стартовое состояние (15 монет, 1 клетка, кнопка финала неактивна)
            Assert(Math.Abs(gm.Coins - 15.0) < 0.01, $"Стартовый баланс = 15 (факт: {gm.Coins}).");
            Assert(CountUnlockedCells(grid) == 1, $"Стартово открыта 1 грядка (факт: {CountUnlockedCells(grid)}).");
            var finishBtn = GetField<Button>(seasonUi, "finishSeasonButton");
            var modalGo = GetField<GameObject>(seasonUi, "modalRoot");
            Assert(finishBtn != null && !finishBtn.interactable, "Кнопка 'Завершить сезон' неактивна при 15 монетах.");
            Assert(modalGo != null && !modalGo.activeSelf, "Модалка финала сезона скрыта на старте.");

            // 2. Игровая прогрессия и сохранение в PlayerPrefs
            gm.AddCoins(250);
            Assert(upgrades.TryBuyUpgrade("new_bed"), "Покупка new_bed (ур. 1) успешна.");
            Assert(upgrades.TryBuyUpgrade("seed_lavender"), "Покупка seed_lavender успешна.");
            Assert(CountUnlockedCells(grid) == 2, $"После покупки new_bed открыто 2 грядки (факт: {CountUnlockedCells(grid)}).");

            var gerbera = plantDb.GetById("gerbera") ?? plantDb.Plants[0];
            var lavender = plantDb.GetById("lavender") ?? plantDb.Plants[1];
            var centerCell = grid.GetCell(2, 2);
            var secondCell = FindSecondUnlockedCell(grid, centerCell);

            Assert(centerCell != null && centerCell.Plant(gerbera), "Гербера посажена в (2, 2).");
            Assert(secondCell != null && secondCell.Plant(lavender), "Лаванда посажена во вторую клетку.");

            // Доращиваем Герберу и собираем на витрину, Лаванду оставляем растущей
            AdvanceCellGrowth(centerCell, gerbera.GrowTime + 1f);
            Assert(centerCell.State == PlantState.Ripe, "Гербера созрела.");
            var harvested = centerCell.Harvest();
            Assert(harvested == gerbera, "Гербера собрана.");
            int harvestedPrice = centerCell.LastHarvestedSellPrice;
            Assert(shop.TryAddFlower(gerbera, harvestedPrice, 1), "Гербера добавлена на витрину.");

            AdvanceCellGrowth(secondCell, 2.0f);
            float expectedProgress = secondCell.GrowthProgress;

            // Симулируем дебафф -10% и счётчик проданных цветов
            customers.SetSaleDebuff(true);
            gm.RecordFlowerSold();
            gm.RecordFlowerSold();

            double expectedCoins = gm.Coins;
            int expectedSold = gm.TotalSoldFlowers;
            int expectedInventoryCount = shop.TotalFlowerCount;

            saveMgr.SaveNow();
            Assert(SaveSystem.HasSave, "Сохранение записано в PlayerPrefs.");
            string rawJson = PlayerPrefs.GetString(SaveSystem.PlayerPrefsKey, string.Empty);
            Assert(!string.IsNullOrEmpty(rawJson), "PlayerPrefs содержит JSON сохранения.");

            // 3. Устойчивость к битому JSON
            PlayerPrefs.SetString(SaveSystem.PlayerPrefsKey, "{corrupted_json_123");
            var corruptedLoad = SaveSystem.Load();
            Assert(corruptedLoad != null && Math.Abs(corruptedLoad.coins - 15.0) < 0.01, "Битый JSON безопасно откатывается к стартовым 15 монетам.");
            PlayerPrefs.SetString(SaveSystem.PlayerPrefsKey, rawJson);

            // 4. Полное восстановление из SaveData
            gm.ApplySaveData(new SaveData { coins = 999.0, totalSoldFlowers = 0 });
            customers.SetSaleDebuff(false);
            shop.ApplySaveData(new List<ShopFlowerItem>());
            upgrades.ApplySaveData(new List<UpgradeSaveData>());

            var loaded = SaveSystem.Load();
            gm.ApplySaveData(loaded);
            upgrades.ApplySaveData(loaded.upgrades);
            grid.ApplySaveData(loaded.cells, plantDb);
            shop.ApplySaveData(loaded.shopInventory);
            customers.ApplySaveData(loaded);

            Assert(Math.Abs(gm.Coins - expectedCoins) < 0.01, $"Восстановлены монеты ({gm.Coins} == {expectedCoins}).");
            Assert(gm.TotalSoldFlowers == expectedSold, $"Восстановлен счётчик продаж ({gm.TotalSoldFlowers} == {expectedSold}).");
            Assert(customers.HasSaleDebuff, "Восстановлен флаг дебаффа -10%.");
            Assert(upgrades.GetUpgradeLevel("new_bed") == 1 && upgrades.IsPurchased("seed_lavender"), "Восстановлены уровни улучшений.");
            Assert(CountUnlockedCells(grid) == 2, "Восстановлено количество открытых клеток.");
            Assert(secondCell.State == PlantState.Growing && Math.Abs(secondCell.GrowthProgress - expectedProgress) < 0.02f,
                $"Восстановлен прогресс роста Лаванды ({secondCell.GrowthProgress:F2} == {expectedProgress:F2}).");
            Assert(shop.TotalFlowerCount == expectedInventoryCount, "Восстановлено содержимое витрины.");

            // 5. Проверка порога победы 3000 монет и модального окна SeasonEndUI
            gm.AddCoins(3000.0);
            seasonUi.RefreshFinishButton();
            Assert(finishBtn.interactable, "Кнопка 'Завершить сезон' активируется при >= 3000 монетах.");

            cam.transform.position = new Vector3(0f, 0f, -10f);
            CaptureView(cam, "stage7_hud_ready.png");

            finishBtn.onClick.Invoke();
            Assert(modalGo.activeSelf, "Модальное окно 'Сезон завершён!' открывается по клику.");

            var statsCoins = GetField<TMP_Text>(seasonUi, "statsCoinsText");
            var statsSold = GetField<TMP_Text>(seasonUi, "statsSoldText");
            Assert(statsCoins != null && statsCoins.text.Contains("3"), $"Текст монет в модалке обновлён: '{statsCoins?.text}'.");
            Assert(statsSold != null && statsSold.text.Contains(expectedSold.ToString()), $"Текст продаж в модалке обновлён: '{statsSold?.text}'.");

            CaptureView(cam, "stage7_victory_modal.png");

            // Кнопка "Играть дальше"
            var contBtn = GetField<Button>(seasonUi, "continueButton");
            contBtn.onClick.Invoke();
            Assert(!modalGo.activeSelf, "Кнопка 'Играть дальше' закрывает модальное окно.");

            // Кнопка "Начать заново"
            finishBtn.onClick.Invoke();
            var restBtn = GetField<Button>(seasonUi, "restartButton");
            restBtn.onClick.Invoke();

            Assert(!SaveSystem.HasSave, "Кнопка 'Начать заново' удаляет сохранение в PlayerPrefs.");
            Assert(!modalGo.activeSelf, "После рестарта модальное окно закрыто.");
            Assert(Math.Abs(gm.Coins - 15.0) < 0.01, $"После рестарта баланс = 15 (факт: {gm.Coins}).");
            Assert(gm.TotalSoldFlowers == 0, "После рестарта счётчик продаж = 0.");
            Assert(!customers.HasSaleDebuff, "После рестарта дебафф сброшен.");
            Assert(upgrades.GetUpgradeLevel("new_bed") == 0, "После рестарта улучшения сброшены.");
            Assert(CountUnlockedCells(grid) == 1, $"После рестарта открыта 1 центральная клетка (факт: {CountUnlockedCells(grid)}).");
            Assert(shop.TotalFlowerCount == 0, "После рестарта витрина пуста.");

            SaveSystem.DeleteSave();
            Debug.Log("=== [Stage7TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7 ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        private static int CountUnlockedCells(GreenhouseGrid grid)
        {
            int count = 0;
            foreach (var c in grid.AllCells)
            {
                if (c != null && c.IsUnlocked) count++;
            }
            return count;
        }

        private static GridCell FindSecondUnlockedCell(GreenhouseGrid grid, GridCell exclude)
        {
            foreach (var c in grid.AllCells)
            {
                if (c != null && c.IsUnlocked && c != exclude) return c;
            }
            return null;
        }

        private static void AdvanceCellGrowth(GridCell cell, float seconds)
        {
            var t = typeof(GridCell);
            var fElapsed = t.GetField("elapsedGrowthTime", BindingFlags.Instance | BindingFlags.NonPublic);
            var fProgress = t.GetField("growthProgress", BindingFlags.Instance | BindingFlags.NonPublic);
            var fState = t.GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
            float baseGrow = cell.CurrentPlant != null ? Mathf.Max(0.1f, cell.CurrentPlant.GrowTime) : 1f;
            float elapsed = (float)fElapsed.GetValue(cell) + seconds * cell.EffectiveGrowthSpeedMultiplier;
            float progress = Mathf.Clamp01(elapsed / baseGrow);
            fElapsed.SetValue(cell, elapsed);
            fProgress.SetValue(cell, progress);
            if (progress >= 1f)
            {
                fState.SetValue(cell, PlantState.Ripe);
            }
            InvokeMethod(cell, "UpdateVisuals");
        }

        private static void InvokeMethod(object target, string methodName)
        {
            var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, null);
        }

        private static T GetField<T>(object target, string fieldName) where T : class
        {
            var f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f?.GetValue(target) as T;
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
                throw new Exception($"Тест Этапа 7 провален: {message}");
            }
        }

        private static void CaptureView(Camera cam, string fileName)
        {
            int width = 1920;
            int height = 1080;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prevRt = cam.targetTexture;
            var prevRect = cam.rect;

            var screenCanvasGo = GameObject.Find("Canvas");
            var screenCanvas = screenCanvasGo != null ? screenCanvasGo.GetComponent<Canvas>() : null;
            RenderMode prevMode = screenCanvas != null ? screenCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera prevWorldCam = screenCanvas != null ? screenCanvas.worldCamera : null;
            float prevPlaneDist = screenCanvas != null ? screenCanvas.planeDistance : 100f;
            if (screenCanvas != null)
            {
                screenCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                screenCanvas.worldCamera = cam;
                screenCanvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
            }

            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = 5.4f;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            if (screenCanvas != null)
            {
                screenCanvas.renderMode = prevMode;
                screenCanvas.worldCamera = prevWorldCam;
                screenCanvas.planeDistance = prevPlaneDist;
            }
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
            Debug.Log($"[Stage7TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
