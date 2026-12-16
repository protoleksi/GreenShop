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
    /// Автоматизированный тест-раннер Этапа 7.7 (Защита от софтлока «Аванс на семена» + ползунок громкости) + регрессия.
    /// </summary>
    public static class Stage77TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Screenshots";
        private const string ArtifactsDir = @"C:\Users\User\.gemini\antigravity\brain\2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("GreenShop/Tests/Build & Run ALL (Stage 7.7 + Regression)")]
        public static void RunBuildAndAllTests()
        {
            Debug.Log("=== Сборка сцены и полный прогон тестов (Этап 7.7 + регрессия 7.6, 7.5, 7, 6.5, 4, 5, 6) ===");
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
            Stage76TestRunner.RunAllTests();
            Stage75TestRunner.RunAllTests();
            Stage7TestRunner.RunAllTests();
            Stage65TestRunner.RunAllTests();
            Stage4TestRunner.RunAllTests();
            Stage5TestRunner.RunAllTests();
            Stage6TestRunner.RunAllTests();
            Debug.Log("=== ВСЕ ПРОВЕРКИ ЭТАПА 7.7 И РЕГРЕССИИ ПРОЙДЕНЫ УСПЕШНО! ===");
        }

        [MenuItem("GreenShop/Tests/Run Stage 7.7 Tests")]
        public static void RunAllTests()
        {
            Debug.Log("=== [Stage77TestRunner] Начинаем тестирование Этапа 7.7 ===");
            Directory.CreateDirectory(ScreenshotsDir);

            SaveSystem.DeleteSave();
            PlayerPrefs.DeleteKey(AudioManager.MutePrefsKey);
            PlayerPrefs.DeleteKey(AudioManager.VolumePrefsKey);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var saveMgr = UnityEngine.Object.FindAnyObjectByType<SaveManager>();
            var audioMgr = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            var grid = UnityEngine.Object.FindAnyObjectByType<GreenhouseGrid>();
            var shop = UnityEngine.Object.FindAnyObjectByType<ShopInventory>();
            var customers = UnityEngine.Object.FindAnyObjectByType<CustomerManager>();
            var upgrades = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
            var softlockUi = UnityEngine.Object.FindAnyObjectByType<SoftlockAdvanceUI>();
            var camCtrl = UnityEngine.Object.FindAnyObjectByType<ZoneCameraController>();
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");
            var cam = Camera.main;

            Assert(gm != null && saveMgr != null && audioMgr != null && grid != null && shop != null && customers != null && softlockUi != null,
                "Все менеджеры (включая SoftlockAdvanceUI и AudioManager) найдены в сцене.");

            InvokeMethod(gm, "Awake");
            InvokeMethod(saveMgr, "Awake");
            InvokeMethod(audioMgr, "Awake");
            InvokeMethod(audioMgr, "OnEnable");
            InvokeMethod(audioMgr, "Start");
            InvokeMethod(upgrades, "Awake");
            InvokeMethod(grid, "Awake");
            InvokeMethod(grid, "Start");
            InvokeMethod(shop, "Awake");
            InvokeMethod(customers, "Awake");
            InvokeMethod(softlockUi, "Awake");
            InvokeMethod(softlockUi, "OnEnable");
            InvokeMethod(softlockUi, "Start");

            var screenCanvasTr = GameObject.Find("Canvas")?.transform;
            var advBtn = screenCanvasTr?.Find("Btn_SeedAdvance")?.GetComponent<Button>();
            var advLbl = screenCanvasTr?.Find("Btn_SeedAdvance/Label")?.GetComponent<TMP_Text>();
            var debtBadge = screenCanvasTr?.Find("SeedDebtBadge")?.gameObject;
            var debtLbl = screenCanvasTr?.Find("SeedDebtBadge/Label")?.GetComponent<TMP_Text>();
            Assert(advBtn != null && advLbl != null && debtBadge != null && debtLbl != null, "Элементы HUD аванса и долга найдены.");

            // 1. Софтлок НЕ срабатывает при 15 монетах
            Assert(!softlockUi.IsSoftlocked() && !advBtn.gameObject.activeSelf && !debtBadge.activeSelf,
                "При стартовых 15 монетах софтлока и долга нет.");

            // 2. Софтлок НЕ срабатывает при 3 монетах, если есть цветок на грядке или на витрине
            var gerbera = plantDb.Plants[0]; // seed=5, sell=8
            gm.ApplySaveData(new SaveData { coins = 3.0 });
            var centerCell = grid.GetCell(2, 2);
            Assert(centerCell.Plant(gerbera), "Посажена Гербера.");
            softlockUi.Refresh();
            Assert(!softlockUi.IsSoftlocked() && !advBtn.gameObject.activeSelf, "При наличии цветка на грядке софтлока нет.");

            centerCell.Initialize(2, 2, true);
            shop.TryAddFlower(gerbera, 8, 1);
            softlockUi.Refresh();
            Assert(!softlockUi.IsSoftlocked() && !advBtn.gameObject.activeSelf, "При наличии цветка на витрине софтлока нет.");

            // 3. Реальный софтлок при 3 монетах, пустых грядках и пустой витрине
            shop.ApplySaveData(new List<ShopFlowerItem>());
            softlockUi.Refresh();
            Assert(softlockUi.IsSoftlocked() && advBtn.gameObject.activeSelf, "Реальный софтлок при 3 монетах определён, кнопка Аванса видна.");
            Assert(advLbl.text == "Аванс (+2)", $"Текст кнопки Аванса: '{advLbl.text}'.");

            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneGreenhouse);
            cam.transform.position = new Vector3(-19.2f, 0f, -10f);
            CaptureView(cam, "stage77_greenhouse_softlock_and_slider.png");

            // Берём аванс +2 -> баланс 5, долг 2, кнопка аванса скрылась, бейдж долга показался
            advBtn.onClick.Invoke();
            Assert(Math.Abs(gm.Coins - 5.0) < 0.01 && gm.SeedDebt == 2, $"После аванса: Coins={gm.Coins} (5), SeedDebt={gm.SeedDebt} (2).");
            Assert(!advBtn.gameObject.activeSelf && debtBadge.activeSelf && debtLbl.text == "Долг: -2",
                $"Кнопка аванса скрылась, бейдж долга показан: '{debtLbl.text}'.");

            // Проверяем сохранение seedDebt в PlayerPrefs
            saveMgr.SaveNow();
            var loaded = SaveSystem.Load();
            Assert(loaded != null && loaded.seedDebt == 2, $"seedDebt=2 сохранён в PlayerPrefs (факт: {loaded?.seedDebt}).");

            // Скриншот в Дереве улучшений с бейджем Долг: -2 и ползунком громкости
            if (camCtrl != null) camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneUpgrades);
            cam.transform.position = new Vector3(0f, -10.8f, -10f);
            CaptureView(cam, "stage77_upgrades_hud_slider.png");

            // Симулируем посадку за 5 (Coins=0) и продажу Герберы за 8 -> возврат 2 долга, итог 6 монет!
            Assert(gm.TrySpendCoins(5.0), "Потрачено 5 монет на семя.");
            int repay1 = gm.RepaySeedDebtOnSale(8, 5);
            Assert(repay1 == 2 && Math.Abs(gm.Coins - 6.0) < 0.01 && gm.SeedDebt == 0,
                $"Сценарий 3->5->8: удержано 2 долга, итог Coins={gm.Coins} (6), SeedDebt={gm.SeedDebt} (0).");
            Assert(!debtBadge.activeSelf, "После погашения долга бейдж скрылся.");

            // 4. Сценарий 0 монет: аванс +5 -> продажа за 8 (возврат 3, Coins=5, Debt=2) -> продажа за 8 (возврат 2, Coins=6, Debt=0)
            gm.ApplySaveData(new SaveData { coins = 0.0, seedDebt = 0 });
            softlockUi.Refresh();
            Assert(softlockUi.IsSoftlocked() && advLbl.text == "Аванс (+5)", $"При 0 монет кнопка показывает 'Аванс (+5)' (факт: '{advLbl.text}').");
            advBtn.onClick.Invoke();
            Assert(Math.Abs(gm.Coins - 5.0) < 0.01 && gm.SeedDebt == 5, "Взят аванс 5 -> Coins=5, SeedDebt=5.");

            Assert(gm.TrySpendCoins(5.0), "Потрачено 5 монет -> Coins=0.");
            int rA = gm.RepaySeedDebtOnSale(8, 5);
            Assert(rA == 3 && Math.Abs(gm.Coins - 5.0) < 0.01 && gm.SeedDebt == 2,
                $"1-я продажа за 8 при долге 5: возврат {rA} (3), Coins={gm.Coins} (5), Debt={gm.SeedDebt} (2).");

            Assert(gm.TrySpendCoins(5.0), "Потрачено 5 монет -> Coins=0.");
            int rB = gm.RepaySeedDebtOnSale(8, 5);
            Assert(rB == 2 && Math.Abs(gm.Coins - 6.0) < 0.01 && gm.SeedDebt == 0,
                $"2-я продажа за 8 при долге 2: возврат {rB} (2), Coins={gm.Coins} (6), Debt={gm.SeedDebt} (0).");

            // 5. Ползунок громкости (VolumeSlider) и двусторонняя синхронизация с Btn_MuteAudio
            var slider = GameObject.Find("Canvas/VolumeSlider")?.GetComponent<Slider>();
            var muteBtn = GameObject.Find("Canvas/Btn_MuteAudio")?.GetComponent<Button>();
            var muteLbl = GameObject.Find("Canvas/Btn_MuteAudio/Label")?.GetComponent<TMP_Text>();
            Assert(slider != null && muteBtn != null && muteLbl != null, "VolumeSlider и Btn_MuteAudio найдены в HUD.");

            slider.value = 0.4f;
            Assert(Mathf.Approximately(audioMgr.MasterVolume, 0.4f) && !audioMgr.IsMuted,
                $"Slider=0.4 -> MasterVolume={audioMgr.MasterVolume}, IsMuted={audioMgr.IsMuted}.");
            Assert(Mathf.Approximately(PlayerPrefs.GetFloat(AudioManager.VolumePrefsKey, -1f), 0.4f),
                "Громкость 0.4 сохранена в PlayerPrefs (greenshop_volume).");

            // Двигаем ползунок в 0 -> авто-Mute
            slider.value = 0f;
            Assert(audioMgr.IsMuted && muteLbl.text == "Звук: Выкл", "Slider=0 автоматически включает Mute.");

            // Клик по Mute при 0 -> восстанавливает последнюю ненулевую громкость (0.4)
            muteBtn.onClick.Invoke();
            Assert(!audioMgr.IsMuted && Mathf.Approximately(audioMgr.MasterVolume, 0.4f) && Mathf.Approximately(slider.value, 0.4f),
                $"Клик Mute при 0 восстановил громкость 0.4 (MasterVolume={audioMgr.MasterVolume}, Slider={slider.value}).");

            // Сдвиг ползунка в 0, затем обратно в 0.7 -> снимает Mute
            slider.value = 0f;
            Assert(audioMgr.IsMuted, "Mute включился при 0.");
            slider.value = 0.7f;
            Assert(!audioMgr.IsMuted && Mathf.Approximately(audioMgr.MasterVolume, 0.7f),
                $"Сдвиг ползунка > 0 (0.7) автоматически снял Mute.");

            SaveSystem.DeleteSave();
            PlayerPrefs.DeleteKey(AudioManager.MutePrefsKey);
            PlayerPrefs.DeleteKey(AudioManager.VolumePrefsKey);
            Debug.Log("=== [Stage77TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 7.7 ПРОЙДЕНЫ УСПЕШНО! ===");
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
                throw new Exception($"Тест Этапа 7.7 провален: {message}");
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
            Debug.Log($"[Stage77TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
