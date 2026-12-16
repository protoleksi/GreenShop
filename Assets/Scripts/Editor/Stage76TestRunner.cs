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
    /// Автоматизированный тест-раннер Этапа 7.6 (аудиосистема BGM+SFX, кнопка Mute, сдвиг ветки РОСТ и тултип) + регрессия.
    /// </summary>
    public static class Stage76TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7.6 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7.6 + регрессия 7.5, 7, 6.5, 4, 5, 6) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage75TestRunner.RunAllTests();
            Stage7TestRunner.RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7.6 И РЕГРЕССИИ ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7.6 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage76TestRunner] Начинаем тестирование Этапа 7.6 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            PlayerPrefs.DeleteKey(AudioManager.MutePrefsKey);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var audioMgr = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            var interactionCtrl = UnityEngine.Object.FindAnyObjectByType<InteractionController>();
            var upgrades = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
            var tooltip = UnityEngine.Object.FindAnyObjectByType<UpgradeTooltip>(FindObjectsInactive.Include);
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            var audioConfig = AssetDatabase.LoadAssetAtPath<AudioConfig>("Assets/Data/AudioConfig.asset");
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var cam = Camera.main;

            Assert(gm != null && audioMgr != null && interactionCtrl != null && upgrades != null && tooltip != null, "Все менеджеры (включая AudioManager) найдены в сцене.");
            Assert(audioConfig != null, "AudioConfig.asset создан и загружен.");
            Assert(audioConfig.BgmMain != null && audioConfig.SfxPlant != null && audioConfig.SfxWater != null &&
                   audioConfig.SfxFertilize != null && audioConfig.SfxHarvest != null &&
                   audioConfig.SfxPickWateringCan != null && audioConfig.SfxPickPack != null &&
                   audioConfig.SfxCoinsSmall != null && audioConfig.SfxCoinsBig != null &&
                   audioConfig.SfxUpgrade != null && audioConfig.SfxButton != null,
                "Все 11 AudioClip (BGM + 10 SFX) привязаны в AudioConfig.asset.");

            // Инициализация
            InvokeMethod(gm, "Awake");
            InvokeMethod(audioMgr, "Awake");
            InvokeMethod(audioMgr, "OnEnable");
            InvokeMethod(audioMgr, "Start");
            InvokeMethod(interactionCtrl, "Awake");
            InvokeMethod(upgrades, "Awake");
            InvokeMethod(tooltip, "Awake");

            // 1. Проверка срабатывания SFX по всем игровым событиям
            var playedClips = new List<string>();
            audioMgr.ClipPlayed += name => playedClips.Add(name);

            var gerbera = plantDb.Plants[0];
            PlantEvents.TriggerPlanted(null, gerbera);
            PlantEvents.TriggerWatered(null, gerbera);
            PlantEvents.TriggerFertilized(null, gerbera);
            PlantEvents.TriggerHarvested(null, gerbera);
            interactionCtrl.PickItem(ItemInHand.CreateWateringCan());
            interactionCtrl.PickItem(ItemInHand.CreateSeed(gerbera));
            interactionCtrl.PickItem(ItemInHand.CreateFertilizer());
            interactionCtrl.ClearItem();
            PlantEvents.TriggerSold(gerbera, 15, 1);
            PlantEvents.TriggerSold(gerbera, 35, 2);
            gm.AddCoins(50);
            upgrades.TryBuyUpgrade("new_bed");
            audioMgr.PlayButtonClick();

            string[] expectedClips =
            {
                "sfx_plant", "sfx_water", "sfx_fertilize", "sfx_harvest",
                "sfx_pick_watering_can", "sfx_pick_pack", "sfx_pick_pack",
                "sfx_coins_small", "sfx_coins_big", "sfx_upgrade", "button_click"
            };
            Assert(playedClips.Count == expectedClips.Length, $"Ожидалось {expectedClips.Length} SFX-вызовов, сработало {playedClips.Count}.");
            for (int i = 0; i < expectedClips.Length; i++)
            {
                Assert(playedClips[i] == expectedClips[i], $"SFX #{i + 1}: ожидался '{expectedClips[i]}', получен '{playedClips[i]}'.");
            }

            // 2. Проверка кнопки Mute и сохранения в PlayerPrefs
            var muteBtn = GameObject.Find("Canvas/Btn_MuteAudio")?.GetComponent<Button>();
            var muteLbl = GameObject.Find("Canvas/Btn_MuteAudio/Label")?.GetComponent<TMP_Text>();
            Assert(muteBtn != null && muteLbl != null, "Кнопка Btn_MuteAudio найдена в HUD.");
            Assert(!audioMgr.IsMuted && muteLbl.text == "Звук: Вкл", "На старте звук включён.");

            muteBtn.onClick.Invoke();
            Assert(audioMgr.IsMuted && PlayerPrefs.GetInt(AudioManager.MutePrefsKey, 0) == 1, "После клика Mute звук выключен и сохранён в PlayerPrefs.");
            Assert(muteLbl.text == "Звук: Выкл", $"Текст кнопки обновился: '{muteLbl.text}'.");

            muteBtn.onClick.Invoke();
            Assert(!audioMgr.IsMuted && PlayerPrefs.GetInt(AudioManager.MutePrefsKey, 1) == 0, "Повторный клик снова включил звук.");
            Assert(muteLbl.text == "Звук: Вкл", $"Текст кнопки вернулся: '{muteLbl.text}'.");

            // 3. Проверка сдвига ветки РОСТ влево и тултипа у левого края
            var nodesContainer = GameObject.Find("ZoneCanvas_Upgrades/MapViewport/MapContent/NodesContainer")?.transform;
            Assert(nodesContainer != null, "NodesContainer найден.");

            string[] growthNodeIds = { "new_bed", "seed_lavender", "seed_sunflower", "fertilizer_boost" };
            UpgradeNodeView leftmostNode = null;
            float minX = float.MaxValue;

            foreach (string id in growthNodeIds)
            {
                var nodeView = nodesContainer.Find($"Node_{id}")?.GetComponent<UpgradeNodeView>();
                Assert(nodeView != null && nodeView.Data != null, $"Узел Node_{id} найден.");
                float nodeX = nodeView.Data.mapPosition.x * 1920f;
                float diagBoundaryX = Mathf.Lerp(0.323f, 0.442f, nodeView.Data.mapPosition.y) * 1920f;
                float clearance = diagBoundaryX - nodeX;
                Assert(clearance >= 160f, $"Отступ узла {id} от границы УЮТ >= 160px (факт: {clearance:F0}px).");

                if (nodeX < minX)
                {
                    minX = nodeX;
                    leftmostNode = nodeView;
                }
            }

            Assert(leftmostNode != null, "Самый левый узел ветки РОСТ определён.");
            tooltip.Show(leftmostNode);
            var tooltipRt = tooltip.GetComponent<RectTransform>();
            float tooltipHalfW = (tooltipRt.rect.width > 0 ? tooltipRt.rect.width : 263f) * 0.5f;
            float leftEdge = tooltipRt.anchoredPosition.x - tooltipHalfW;
            Assert(leftEdge >= 15f, $"Тултип самого левого узла не обрезается у левого края (leftEdge={leftEdge:F1}px >= 15px).");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneUpgrades);
            cam.transform.position = new Vector3(0f, -10.8f, -10f);
            CaptureView(cam, "stage76_upgrades_growth_aligned.png");

            PlayerPrefs.DeleteKey(AudioManager.MutePrefsKey);
            Debug.Log("=== [Stage76TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7.6 ПРОЙДЕНЫ УСПЕШНО! ===");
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
                throw new Exception($"Тест Этапа 7.6 провален: {message}");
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
            Debug.Log($"[Stage76TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
