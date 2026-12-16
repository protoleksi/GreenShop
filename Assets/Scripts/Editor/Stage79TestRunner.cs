using System;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreenShop.EditorTools
{
    /// <summary>
    /// Автоматизированный тест-раннер Этапа 7.9 (интерактивный кот с мурчанием и кулдауном 10 сек) + полная регрессия.
    /// </summary>
    public static class Stage79TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7.9 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7.9 + регрессия 7.8..4) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage78TestRunner.RunAllTests();
            Stage77TestRunner.RunAllTests();
            Stage76TestRunner.RunAllTests();
            Stage75TestRunner.RunAllTests();
            Stage7TestRunner.RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7.9 И РЕГРЕССИИ ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7.9 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage79TestRunner] Начинаем тестирование Этапа 7.9 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var audioMgr = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            var cat = UnityEngine.Object.FindAnyObjectByType<ShopCatInteractable>();
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            var audioConfig = AssetDatabase.LoadAssetAtPath<AudioConfig>("Assets/Data/AudioConfig.asset");
            var cam = Camera.main;

            // 1. Проверка AudioConfig
            Assert(audioConfig != null && audioConfig.SfxCatPurr != null && audioConfig.SfxCatPurr.name == "sfx_cat_purr",
                $"AudioConfig.SfxCatPurr привязан к sfx_cat_purr (факт: '{audioConfig?.SfxCatPurr?.name}').");
            Assert(Mathf.Approximately(audioConfig.CatPurrCooldown, 10f),
                $"Кулдаун мурчания = 10с (факт: {audioConfig.CatPurrCooldown}с).");

            Assert(audioMgr != null && cat != null, "AudioManager и ShopCatInteractable найдены в сцене.");
            InvokeMethod(audioMgr, "Awake");
            InvokeMethod(audioMgr, "OnEnable");
            InvokeMethod(audioMgr, "Start");
            InvokeMethod(cat, "Awake");

            var catImg = cat.GetComponent<Image>();
            Assert(catImg != null && catImg.raycastTarget, "У SleepingCat включён raycastTarget.");

            // Проверка отсутствия перекрытия с CounterButtons и Btn_ToUpgrades
            var catRt = cat.GetComponent<RectTransform>();
            var counterRt = GameObject.Find("ZoneCanvas_Shop")?.transform.Find("CounterButtons")?.GetComponent<RectTransform>();
            var toUpgradesBtn = GameObject.Find("Canvas")?.transform.Find("NavigationPanel/Btn_ToUpgrades")?.gameObject;
            Assert(counterRt != null && toUpgradesBtn != null, "CounterButtons и Btn_ToUpgrades найдены.");
            Assert(toUpgradesBtn.GetComponentInParent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay,
                "Btn_ToUpgrades находится на экранном ScreenSpaceOverlay Canvas (приоритет клика выше WorldSpace кота).");
            float catRightEdge = catRt.anchoredPosition.x + catRt.sizeDelta.x;
            float counterLeftEdge = counterRt.anchoredPosition.x - counterRt.sizeDelta.x * 0.5f + 960f;
            Assert(catRightEdge <= counterLeftEdge, $"Зона клика кота (right={catRightEdge:F0}) не заходит на CounterButtons (left={counterLeftEdge:F0}).");

            // 2. Первый клик по коту
            int purrCount = 0;
            audioMgr.ClipPlayed += clipName =>
            {
                if (clipName == "sfx_cat_purr") purrCount++;
            };

            Assert(cat.CanPurr, "До первого клика CanPurr == true.");
            var clickEvent = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            cat.OnPointerClick(clickEvent);

            Assert(purrCount == 1, $"Первый клик вызвал PlayCatPurr() (purrCount={purrCount}).");
            Assert(!cat.CanPurr && cat.RemainingCooldown > 9f, $"Запущен кулдаун 10с (Remaining={cat.RemainingCooldown:F1}с).");

            var purrTxt = cat.transform.Find("PurrFeedback")?.gameObject;
            Assert(purrTxt != null && purrTxt.activeSelf, "Визуальный отклик 'мур~' отобразился над котом.");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneShop);
            cam.transform.position = new Vector3(0f, 0f, -10f);
            CaptureView(cam, "stage79_shop_cat_purr.png");

            // 3. Повторные спам-клики в течение 10 сек игнорируются
            cat.OnPointerClick(clickEvent);
            cat.OnPointerClick(clickEvent);
            Assert(purrCount == 1, $"Повторные клики во время кулдауна проигнорированы (purrCount={purrCount}).");

            // 4. После истечения 10 секунд кот снова мурчит
            cat.AdvanceCooldownForTest(10.1f);
            Assert(cat.CanPurr, "После 10 секунд CanPurr снова true.");
            cat.OnPointerClick(clickEvent);
            Assert(purrCount == 2, $"После кулдауна следующий клик снова сработал (purrCount={purrCount}).");

            Debug.Log("=== [Stage79TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7.9 ПРОЙДЕНЫ УСПЕШНО! ===");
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
                throw new Exception($"Тест Этапа 7.9 провален: {message}");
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
            Debug.Log($"[Stage79TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
