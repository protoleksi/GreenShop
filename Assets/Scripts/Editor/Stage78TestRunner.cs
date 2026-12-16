using System;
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
    /// Автоматизированный тест-раннер Этапа 7.8 (финальный макет Дерева улучшений Figma Frame 4 + button_click) + полная регрессия.
    /// </summary>
    public static class Stage78TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7.8 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7.8 + регрессия 7.7..4) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage77TestRunner.RunAllTests();
            Stage76TestRunner.RunAllTests();
            Stage75TestRunner.RunAllTests();
            Stage7TestRunner.RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7.8 И РЕГРЕССИИ ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7.8 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage78TestRunner] Начинаем тестирование Этапа 7.8 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            SaveSystem.DeleteSave();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var upgrades = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
            var mapView = UnityEngine.Object.FindAnyObjectByType<UpgradeMapView>();
            var tooltip = UnityEngine.Object.FindAnyObjectByType<UpgradeTooltip>(FindObjectsInactive.Include);
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            var style = AssetDatabase.LoadAssetAtPath<TreeStyle>("Assets/Data/TreeStyle.asset");
            var audioConfig = AssetDatabase.LoadAssetAtPath<AudioConfig>("Assets/Data/AudioConfig.asset");
            var cam = Camera.main;

            // 1. Проверка button_click в AudioConfig и отсутствия старого sfx_button
            Assert(audioConfig != null && audioConfig.SfxButton != null && audioConfig.SfxButton.name == "button_click",
                $"AudioConfig.SfxButton привязан к button_click (факт: '{audioConfig?.SfxButton?.name}').");
            Assert(!File.Exists("Assets/Audio/sfx_button.ogg"), "Старый файл sfx_button.ogg удалён из проекта.");

            // 2. Проверка всех спрайтов TreeStyle из Figma Frame 4
            Assert(style != null, "TreeStyle.asset найден.");
            Assert(style.rootNodeSprite != null && style.growthPurchasedSprite != null && style.growthLockedSprite != null &&
                   style.tradePurchasedSprite != null && style.tradeLockedSprite != null,
                "Все спрайты узлов и корня привязаны в TreeStyle.");
            Assert(style.growthBgSprite != null && style.growthPatternSprite != null &&
                   style.cozyBgSprite != null && style.cozyPatternSprite != null &&
                   style.tradeBgSprite != null && style.tradePatternSprite != null &&
                   style.innerDividersSprite != null && style.outerFrameSprite != null && style.topBarBgSprite != null,
                "Все фоновые спрайты, паттерны, перегородки и рамка привязаны в TreeStyle.");
            Assert(Mathf.Approximately(style.normalNodeDiameter, 94f) && Mathf.Approximately(style.rootNodeDiameter, 94f),
                $"Размер узлов 94 px (факт: {style.normalNodeDiameter} / {style.rootNodeDiameter}).");

            // 3. Проверка слоёв фона, деревянной рамки, верхней плашки и заглушки УЮТ
            var upCanvas = GameObject.Find("ZoneCanvas_Upgrades")?.transform;
            Assert(upCanvas != null, "ZoneCanvas_Upgrades найден.");

            string[] bgNames = { "Bg_Cozy", "Bg_CozyPattern", "Bg_Growth", "Bg_GrowthPattern", "Bg_Trade", "Bg_TradePattern", "Bg_InnerDividers" };
            var bgLayers = upCanvas.Find("MapViewport/MapContent/BackgroundLayers");
            Assert(bgLayers != null, "BackgroundLayers найден.");
            foreach (var bgName in bgNames)
            {
                var img = bgLayers.Find(bgName)?.GetComponent<Image>();
                Assert(img != null && img.sprite != null, $"Слой '{bgName}' имеет привязанный спрайт.");
            }

            var topBar = upCanvas.Find("TopWoodBar")?.GetComponent<Image>();
            var outerFrame = upCanvas.Find("OuterWoodFrame")?.GetComponent<Image>();
            var inDev = upCanvas.Find("MapViewport/MapContent/Label_ComfortInDev")?.GetComponent<TMP_Text>();
            Assert(topBar != null && topBar.sprite != null, "Верхняя деревянная плашка TopWoodBar привязана.");
            Assert(outerFrame != null && outerFrame.sprite != null, "Внешняя деревянная рамка OuterWoodFrame привязана.");
            Assert(inDev != null && inDev.text == "В разработке", "Заглушка 'В разработке' в УЮТ сохранена.");

            // 4. Инициализация и проверка состояний Locked / Available / Purchased + тултип
            InvokeMethod(gm, "Awake");
            InvokeMethod(upgrades, "Awake");
            InvokeMethod(tooltip, "Awake");

            gm.AddCoins(120);
            upgrades.TryBuyUpgrade("seed_lavender");
            mapView.RefreshAllNodes();

            var rootNode = upCanvas.Find("MapViewport/MapContent/NodesContainer/Node_root")?.GetComponent<UpgradeNodeView>();
            var purchasedNode = upCanvas.Find("MapViewport/MapContent/NodesContainer/Node_seed_lavender")?.GetComponent<UpgradeNodeView>();
            var availableNode = upCanvas.Find("MapViewport/MapContent/NodesContainer/Node_seed_sunflower")?.GetComponent<UpgradeNodeView>();
            var lockedNode = upCanvas.Find("MapViewport/MapContent/NodesContainer/Node_craft_packaging")?.GetComponent<UpgradeNodeView>();

            Assert(rootNode != null && rootNode.GetComponent<Image>().sprite == style.rootNodeSprite, "Корневой узел использует спрайт 'начало'.");
            Assert(purchasedNode != null && purchasedNode.IsPurchased && purchasedNode.GetComponent<Image>().sprite == style.growthPurchasedSprite,
                "Купленный узел РОСТ использует активный спрайт ростка.");
            Assert(availableNode != null && availableNode.IsAvailable && availableNode.transform.Find("RingAvailable").gameObject.activeSelf,
                "Доступный узел показывает контурное свечение RingAvailable.");
            Assert(lockedNode != null && !lockedNode.IsAvailable && !lockedNode.IsPurchased && lockedNode.GetComponent<Image>().sprite == style.tradeLockedSprite,
                "Заблокированный узел ТОРГОВЛЯ использует серый спрайт мешочка.");

            tooltip.Show(availableNode);
            var tooltipRt = tooltip.GetComponent<RectTransform>();
            float halfW = (tooltipRt.rect.width > 0 ? tooltipRt.rect.width : 263f) * 0.5f;
            Assert(tooltipRt.anchoredPosition.x - halfW >= 15f && tooltipRt.anchoredPosition.x + halfW <= 1905f,
                "UpgradeTooltip полностью помещается в экран 1920x1080.");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneUpgrades);
            cam.transform.position = new Vector3(0f, -10.8f, -10f);
            CaptureView(cam, "stage78_upgrades_figma.png");

            SaveSystem.DeleteSave();
            Debug.Log("=== [Stage78TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7.8 ПРОЙДЕНЫ УСПЕШНО! ===");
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
                throw new Exception($"Тест Этапа 7.8 провален: {message}");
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
            Debug.Log($"[Stage78TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
