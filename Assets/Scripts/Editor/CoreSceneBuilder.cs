using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop.EditorTools
{
    public static class CoreSceneBuilder
    {
        private const string ConfigPath = "Assets/Data/GreenhouseConfig.asset";

        [MenuItem("Tools/GreenShop/Собрать Core Loop в сцене (Этап 1-2)")]
        public static void BuildCoreGameScene()
        {
            const string ScenePath = "Assets/Scenes/MainGame.unity";
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // Синхронизируем и импортируем все Figma-спрайты из Assets/Art/Figma как Sprite (2D and UI) до бинда в PlantData и UI
            AssetDatabase.Refresh();
            EnsureFigmaSpritesImported();
            PlantAssetGenerator.GeneratePlants();
            var plantDb = AssetDatabase.LoadAssetAtPath<PlantDatabase>("Assets/Data/PlantDatabase.asset");

            if (plantDb == null)
            {
                Debug.LogError("[CoreSceneBuilder] PlantDatabase.asset не найдена! Сначала сгенерируйте базу растений.");
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[CoreSceneBuilder] Main Camera не найдена!");
                return;
            }

            // 1. Проверяем / настраиваем CameraAspectFitter
            var aspectFitter = cam.GetComponent<CameraAspectFitter>() ?? cam.gameObject.AddComponent<CameraAspectFitter>();
            aspectFitter.ApplyAspect();

            // 2. Настраиваем стартовые монеты в GameManager, GameConfig и SaveManager
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");
            if (gameConfig == null)
            {
                gameConfig = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(gameConfig, "Assets/Data/GameConfig.asset");
            }
            var soConfig = new SerializedObject(gameConfig);
            soConfig.FindProperty("startingCoins").intValue = 15;
            soConfig.FindProperty("autoSaveThrottleSeconds").floatValue = 1.0f;
            soConfig.FindProperty("winCoinsThreshold").intValue = 3000;
            soConfig.ApplyModifiedProperties();
            EditorUtility.SetDirty(gameConfig);

            var gm = Object.FindAnyObjectByType<GameManager>();
            if (gm != null)
            {
                var soGm = new SerializedObject(gm);
                soGm.FindProperty("startingCoins").doubleValue = gameConfig.StartingCoins;
                soGm.FindProperty("startingIncomePerSecond").doubleValue = 0.0;
                soGm.ApplyModifiedProperties();
                EditorUtility.SetDirty(gm);
            }

            var saveMgr = Object.FindAnyObjectByType<SaveManager>();
            if (saveMgr == null)
            {
                var host = gm != null ? gm.gameObject : new GameObject("SaveManager");
                saveMgr = host.AddComponent<SaveManager>();
            }
            saveMgr.SetupReferences(plantDb, gameConfig);
            EditorUtility.SetDirty(saveMgr);

            var audioConfig = CreateOrUpdateAudioConfig();
            var audioMgr = Object.FindAnyObjectByType<AudioManager>();
            if (audioMgr == null)
            {
                var host = gm != null ? gm.gameObject : new GameObject("AudioManager");
                audioMgr = host.AddComponent<AudioManager>();
            }
            EditorUtility.SetDirty(audioMgr);

            // Загружаем или обновляем GreenhouseConfig под сетку 5x5 из Figma (2054:9334)
            var config = AssetDatabase.LoadAssetAtPath<GreenhouseConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GreenhouseConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            config.gridWidth = 5;
            config.gridHeight = 5;
            config.startingUnlockedCount = 1;
            config.startingCellCoords = new Vector2Int(2, 2);
            config.cellSize = new Vector2(279f, 164f);
            config.cellStep = new Vector2(281.5f, 166.6f);
            config.firstCellTopLeft = new Vector2(88.4f, 148.7f);
            config.gridFrameRect = new Rect(54f, 108f, 1475f, 915f);
            config.timeBarSize = new Vector2(210f, 20f);
            config.timeBarGap = 4f;
            config.defaultFertilizerCutPercent = 0.15f;
            config.maxFertilizerPerPlant = 1;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            // Удаляем старые Canvas зон, если они были созданы
            DestroyIfExists("ZoneCanvas_Shop");
            DestroyIfExists("ZoneCanvas_Greenhouse");
            DestroyIfExists("ZoneCanvas_Upgrades");

            // 3. Создаем Canvas для Зоны 1: Оранжерея (-19.2, 0, 0)
            var greenhouseCanvas = CreateWorldCanvas("ZoneCanvas_Greenhouse", new Vector3(-19.20f, 0f, 0f), cam);
            var greenhouseGrid = greenhouseCanvas.AddComponent<GreenhouseGrid>();
            var interactionCtrl = greenhouseCanvas.AddComponent<InteractionController>();

            BuildGreenhouseUI(greenhouseCanvas.transform, greenhouseGrid, interactionCtrl, config, plantDb);

            // 4. Создаем Canvas для Зоны 0: Торговый зал (0, 0, 0)
            var shopCanvas = CreateWorldCanvas("ZoneCanvas_Shop", new Vector3(0f, 0f, 0f), cam);
            var shopInventory = shopCanvas.AddComponent<ShopInventory>();
            var customerManager = shopCanvas.AddComponent<CustomerManager>();

            BuildShopUI(shopCanvas.transform, shopInventory, customerManager, plantDb);

            // 5. Создаем Canvas для Зоны 2: Дерево улучшений (0, -10.8, 0)
            var upgradesCanvas = CreateWorldCanvas("ZoneCanvas_Upgrades", new Vector3(0f, -10.80f, 0f), cam);
            var upgradeManager = upgradesCanvas.AddComponent<UpgradeManager>();

            BuildUpgradesUI(upgradesCanvas.transform, upgradeManager, plantDb);

            // 6. Актуализируем экранный Canvas (ScreenSpaceOverlay) и навигационные кнопки
            var overlayCanvas = Object.FindAnyObjectByType<Canvas>();
            var camCtrl = Object.FindAnyObjectByType<ZoneCameraController>();
            if (camCtrl != null)
            {
                // Находим созданный EdgeButton в Оранжерее и привязываем к ZoneCameraController
                var ghEdgeBtn = greenhouseCanvas.transform.Find("Btn_GreenhouseToShop");
                if (ghEdgeBtn != null)
                {
                    var btnComp = ghEdgeBtn.GetComponent<Button>();
                    var soCam = new SerializedObject(camCtrl);
                    soCam.FindProperty("buttonGreenhouseToShop").objectReferenceValue = btnComp;
                    soCam.ApplyModifiedProperties();
                    EditorUtility.SetDirty(camCtrl);
                }

                // Находим созданный EdgeButton в Дереве улучшений и привязываем к ZoneCameraController
                var upEdgeBtn = upgradesCanvas.transform.Find("Btn_UpgradesToShop");
                if (upEdgeBtn != null)
                {
                    var btnComp = upEdgeBtn.GetComponent<Button>();
                    var soCam = new SerializedObject(camCtrl);
                    soCam.FindProperty("buttonUpgradesToShop").objectReferenceValue = btnComp;
                    soCam.ApplyModifiedProperties();
                    EditorUtility.SetDirty(camCtrl);
                }

                // Удаляем старые плавающие кнопки из NavigationPanel на экранном канвасе
                var navPanel = GameObject.Find("NavigationPanel");
                if (navPanel != null)
                {
                    var oldGhBtn = navPanel.transform.Find("Btn_GreenhouseToShop");
                    if (oldGhBtn != null)
                    {
                        Object.DestroyImmediate(oldGhBtn.gameObject);
                    }
                    var oldUpBtn = navPanel.transform.Find("Btn_UpgradesToShop");
                    if (oldUpBtn != null)
                    {
                        Object.DestroyImmediate(oldUpBtn.gameObject);
                    }

                    // Сдвигаем кнопку перехода в Улучшения влево под стеллаж (-520 px) и оформляем обе кнопки стрелками из Figma
                    var arrowLeftFigma = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Nav/nav_arrow_left.png");
                    var toGreenhouseBtn = navPanel.transform.Find("Btn_ToGreenhouse");
                    if (toGreenhouseBtn != null)
                    {
                        StyleOverlayNavButton(toGreenhouseBtn, arrowLeftFigma, 0f, new Vector2(12f, 0f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 118f), "Оранжерея");
                    }

                    var toUpgradesBtn = navPanel.transform.Find("Btn_ToUpgrades");
                    if (toUpgradesBtn != null)
                    {
                        StyleOverlayNavButton(toUpgradesBtn, arrowLeftFigma, 90f, new Vector2(50.1f, 6f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(140f, 82f), "Улучшения");
                    }
                }

                // Оформляем экранный HUD монет Торгового зала (Canvas/CoinsHUD) с красивой тёмной деревянной плашкой
                var screenCanvas = GameObject.Find("Canvas");
                var oldOverlayCoins = GameObject.Find("Canvas/CoinsHUD/CoinsLabel") ?? GameObject.Find("Canvas/CoinsLabel");
                if (screenCanvas != null && oldOverlayCoins != null)
                {
                    var oldShopHud = screenCanvas.transform.Find("CoinsHUD");
                    if (oldShopHud != null)
                    {
                        oldOverlayCoins.transform.SetParent(screenCanvas.transform, false);
                        Object.DestroyImmediate(oldShopHud.gameObject);
                    }

                    var panelSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/UI/tooltip_panel.png")
                        ?? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/tooltip_panel.png");
                    var coinSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_coin.png");

                    var shopHudGo = CreateTopLeftUI("CoinsHUD", screenCanvas.transform, new Vector2(164f, 46f), new Vector2(24f, 22f), new Color(0.28f, 0.18f, 0.11f, 0.90f), panelSpr, Image.Type.Sliced);
                    shopHudGo.GetComponent<Image>().raycastTarget = false;
                    var hudOutline = shopHudGo.AddComponent<Outline>();
                    hudOutline.effectColor = new Color(0.15f, 0.09f, 0.05f, 0.95f);
                    hudOutline.effectDistance = new Vector2(2f, -2f);
                    var hudShadow = shopHudGo.AddComponent<Shadow>();
                    hudShadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
                    hudShadow.effectDistance = new Vector2(0f, -3f);

                    var shopCoinGo = CreateTopLeftUI("CoinIcon", shopHudGo.transform, new Vector2(30f, 30f), new Vector2(12f, 8f), Color.white, coinSpr);
                    shopCoinGo.GetComponent<Image>().raycastTarget = false;

                    oldOverlayCoins.transform.SetParent(shopHudGo.transform, false);
                    var olRt = oldOverlayCoins.GetComponent<RectTransform>();
                    olRt.anchorMin = new Vector2(0f, 1f);
                    olRt.anchorMax = new Vector2(0f, 1f);
                    olRt.pivot = new Vector2(0f, 1f);
                    olRt.anchoredPosition = new Vector2(50f, 0f);
                    olRt.sizeDelta = new Vector2(106f, 46f);

                    var oldInnerCoin = oldOverlayCoins.transform.Find("CoinIcon");
                    if (oldInnerCoin != null) Object.DestroyImmediate(oldInnerCoin.gameObject);
                    var oldOlOutline = oldOverlayCoins.GetComponent<Outline>();
                    if (oldOlOutline != null) Object.DestroyImmediate(oldOlOutline);

                    var tmpOverlay = oldOverlayCoins.GetComponent<TextMeshProUGUI>();
                    if (tmpOverlay != null)
                    {
                        tmpOverlay.text = "15";
                        tmpOverlay.fontSize = 28f;
                        tmpOverlay.fontStyle = FontStyles.Bold;
                        tmpOverlay.alignment = TextAlignmentOptions.MidlineLeft;
                        tmpOverlay.color = new Color(0.99f, 0.84f, 0.30f, 1f);
                        EditorUtility.SetDirty(tmpOverlay);
                    }

                    var soCam = new SerializedObject(camCtrl);
                    soCam.FindProperty("screenSpaceCoins").objectReferenceValue = shopHudGo;
                    soCam.ApplyModifiedProperties();
                    EditorUtility.SetDirty(camCtrl);
                }

                camCtrl.UpdateButtonVisibility(ZoneCameraController.ZoneShop);
            }

            var screenCanvasGo = GameObject.Find("Canvas");
            if (screenCanvasGo != null)
            {
                BuildSeasonEndHUD(screenCanvasGo.transform, gameConfig);
                BuildMuteAudioHUD(screenCanvasGo.transform, audioMgr, audioConfig);
                BuildSoftlockAdvanceHUD(screenCanvasGo.transform, plantDb);
            }

            // Сбрасываем viewport на полный 16:9 (чтобы batchmode 4:3 не сохранял letterbox в сцену)
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = 5.4f;
            EditorUtility.SetDirty(cam);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[CoreSceneBuilder] Core-геймплей (Этап 1-2: Сетка 5х5 + Предмет в руке) успешно собран в сцене и сохранён!");
        }

        private static GameObject CreateWorldCanvas(string name, Vector3 worldPos, Camera cam)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.position = worldPos;

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1920f, 1080f);
            rt.localScale = new Vector3(0.01f, 0.01f, 1f); // 1920x1080 -> 19.2 x 10.8 units

            return go;
        }

        private static void BuildGreenhouseUI(Transform parent, GreenhouseGrid grid, InteractionController interactionCtrl, GreenhouseConfig config, PlantDatabase plantDb)
        {
            // Загружаем сгенерированные UI спрайты + финальные спрайты из Figma
            var frameRectSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/frame_rect.png");
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/circle.png");
            var circleOutlineSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/circle_outline.png");
            var coinIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_coin.png");
            var dropIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_drop.png");
            var lockIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_lock.png");
            var tooltipPanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/tooltip_panel.png");

            // Послойная графика Оранжереи из Figma
            var ghBgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_bg.png");
            var ghStonesSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_stones.png");
            var ghGreenerySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_greenery.png");
            var ghBedShadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_bed_shadow.png");
            var ghBedBaseSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_bed_base.png");
            var ghCellEmptySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_cell_empty.png");
            var ghCellLockedSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/gh_cell_locked.png");
            var fertilizerBarrelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/tool_fertilizer_barrel.png");
            var wateringCanSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/tool_watering_can.png");
            var seedFallbackSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Greenhouse/seed_gerbera.png");
            var arrowRightFigma = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Nav/nav_arrow_right.png");

            // 1. Послойный фон Оранжереи
            var ghBgGo = CreateTopLeftUI("GreenhouseBackground", parent, new Vector2(1920, 1080), Vector2.zero, Color.white, ghBgSprite);
            ghBgGo.GetComponent<Image>().raycastTarget = false;

            var ghStonesGo = CreateTopLeftUI("BackgroundStones", parent, new Vector2(1630, 1047), new Vector2(252, 26), Color.white, ghStonesSprite);
            ghStonesGo.GetComponent<Image>().raycastTarget = false;

            var ghGreeneryGo = CreateTopLeftUI("BackgroundGreenery", parent, new Vector2(1920, 1080), Vector2.zero, Color.white, ghGreenerySprite);
            ghGreeneryGo.GetComponent<Image>().raycastTarget = false;

            var ghBedShadowGo = CreateTopLeftUI("BedShadow", parent, new Vector2(1473, 60), new Vector2(55, 989), Color.white, ghBedShadowSprite);
            ghBedShadowGo.GetComponent<Image>().raycastTarget = false;

            var ghBedBaseGo = CreateTopLeftUI("BedBase", parent, new Vector2(1475, 915), new Vector2(54, 108), Color.white, ghBedBaseSprite);
            ghBedBaseGo.GetComponent<Image>().raycastTarget = false;

            // A2. Счётчик монет в Оранжерее на красивой тёмной деревянной плашке (идентично Торговому залу)
            var coinsHudGo = CreateTopLeftUI("CoinsHUD", parent, new Vector2(164, 46), new Vector2(24, 22), new Color(0.28f, 0.18f, 0.11f, 0.90f), tooltipPanelSprite, Image.Type.Sliced);
            coinsHudGo.GetComponent<Image>().raycastTarget = false;
            var ghHudOutline = coinsHudGo.AddComponent<Outline>();
            ghHudOutline.effectColor = new Color(0.15f, 0.09f, 0.05f, 0.95f);
            ghHudOutline.effectDistance = new Vector2(2f, -2f);
            var ghHudShadow = coinsHudGo.AddComponent<Shadow>();
            ghHudShadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
            ghHudShadow.effectDistance = new Vector2(0f, -3f);
            var coinIconGo = CreateTopLeftUI("CoinIcon", coinsHudGo.transform, new Vector2(30, 30), new Vector2(12, 8), Color.white, coinIconSprite);
            coinIconGo.GetComponent<Image>().raycastTarget = false;
            var coinsLabel = CreateTopLeftText("GreenhouseCoins", coinsHudGo.transform, new Vector2(106, 46), new Vector2(50, 0), "15", 28, FontStyles.Bold, new Color(0.99f, 0.84f, 0.30f), TextAlignmentOptions.MidlineLeft);
            coinsLabel.raycastTarget = false;

            // Контейнер клеток 5х5
            var cellsContainer = CreateTopLeftUI("CellsContainer", parent, new Vector2(1920, 1080), Vector2.zero, Color.clear);
            cellsContainer.GetComponent<Image>().raycastTarget = false;
            var cellsContainerRt = cellsContainer.GetComponent<RectTransform>();

            int w = config.gridWidth;
            int h = config.gridHeight;
            var createdCells = new List<GridCell>();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Позиция клетки выровнена по 25 квадратам деревянной грядки (88.4, 148.7), шаг (281.5, 166.6)
                    Vector2 cellPos = new Vector2(config.firstCellTopLeft.x + x * config.cellStep.x, config.firstCellTopLeft.y + y * config.cellStep.y);

                    var cellGo = CreateTopLeftUI($"Cell_{x}_{y}", cellsContainer.transform, config.cellSize, cellPos, Color.clear);
                    var cellImg = cellGo.GetComponent<Image>();
                    var cell = cellGo.AddComponent<GridCell>();

                    // Рамка подсветки (валидно / невалидно)
                    var highlightGo = CreateCenteredUI("HighlightBorder", cellGo.transform, config.cellSize - new Vector2(4f, 4f), Vector2.zero, Color.clear, frameRectSprite, Image.Type.Sliced);
                    var highlightImg = highlightGo.GetComponent<Image>();
                    highlightImg.raycastTarget = false;
                    highlightGo.SetActive(false);

                    // Пустая грядка (холмик земли из Figma)
                    var emptyMoundGo = CreateCenteredUI("EmptyMound", cellGo.transform, new Vector2(216f, 54f), new Vector2(0f, -16f), Color.white, ghCellEmptySprite);
                    var emptyMoundImg = emptyMoundGo.GetComponent<Image>();
                    emptyMoundImg.preserveAspect = true;
                    emptyMoundImg.raycastTarget = false;

                    // Визуал цветка (рост / полив / созревший) — основание совмещено с холмиком земли
                    var flowerVisualGo = CreateCenteredUI("FlowerVisual", cellGo.transform, new Vector2(240f, 138f), new Vector2(0f, 12f), Color.white);
                    var flowerVisual = flowerVisualGo.GetComponent<Image>();
                    flowerVisual.preserveAspect = true;
                    flowerVisual.raycastTarget = false;
                    flowerVisualGo.SetActive(false);

                    // Итоговая цена цветка в правом верхнем углу карточки клетки (только число + монетка)
                    var cellPriceText = CreateCenteredText("CellPrice", cellGo.transform, new Vector2(54, 22), new Vector2(88, 60), "8", 13, FontStyles.Bold, new Color(1f, 0.90f, 0.42f, 1f), TextAlignmentOptions.MidlineRight);
                    var cellPriceCoin = CreateCenteredUI("CoinIcon", cellPriceText.transform, new Vector2(14, 14), new Vector2(36, 0), Color.white, coinIconSprite);
                    cellPriceCoin.GetComponent<Image>().raycastTarget = false;
                    cellPriceText.gameObject.SetActive(false);

                    // Плашка динамической цены удобрения (видна только когда в руке мешок удобрений)
                    var fertPriceGo = new GameObject("FertilizerPrice", typeof(RectTransform), typeof(Image));
                    fertPriceGo.transform.SetParent(cellGo.transform, false);
                    var fpRt = fertPriceGo.GetComponent<RectTransform>();
                    fpRt.anchorMin = new Vector2(0.5f, 0.5f);
                    fpRt.anchorMax = new Vector2(0.5f, 0.5f);
                    fpRt.pivot = new Vector2(0.5f, 0.5f);
                    fpRt.sizeDelta = new Vector2(54f, 22f);
                    fpRt.anchoredPosition = new Vector2(96f, -38f);
                    var fpImg = fertPriceGo.GetComponent<Image>();
                    fpImg.color = new Color(0.24f, 0.15f, 0.09f, 0.92f);
                    if (tooltipPanelSprite != null)
                    {
                        fpImg.sprite = tooltipPanelSprite;
                        fpImg.type = Image.Type.Sliced;
                    }
                    fpImg.raycastTarget = false;
                    var fertPriceText = CreateCenteredText("Text", fertPriceGo.transform, new Vector2(32f, 20f), new Vector2(-8f, 0f), "1", 13, FontStyles.Bold, new Color(1f, 0.90f, 0.42f, 1f), TextAlignmentOptions.MidlineRight);
                    var fertPriceCoin = CreateCenteredUI("CoinIcon", fertPriceGo.transform, new Vector2(13f, 13f), new Vector2(15f, 0f), Color.white, coinIconSprite);
                    fertPriceCoin.GetComponent<Image>().raycastTarget = false;
                    fertPriceGo.SetActive(false);

                    // Компактная плашка синергий сверху клетки (скрыта, если бонусов нет)
                    var synergyBadgeGo = new GameObject("SynergyBadge", typeof(RectTransform), typeof(Image));
                    synergyBadgeGo.transform.SetParent(cellGo.transform, false);
                    var sbRt = synergyBadgeGo.GetComponent<RectTransform>();
                    sbRt.anchorMin = new Vector2(0.5f, 1f);
                    sbRt.anchorMax = new Vector2(0.5f, 1f);
                    sbRt.pivot = new Vector2(0.5f, 1f);
                    sbRt.sizeDelta = new Vector2(166f, 22f);
                    sbRt.anchoredPosition = new Vector2(-46f, -4f);
                    var sbImg = synergyBadgeGo.GetComponent<Image>();
                    sbImg.color = new Color(0.14f, 0.34f, 0.17f, 0.94f);
                    if (tooltipPanelSprite != null)
                    {
                        sbImg.sprite = tooltipPanelSprite;
                        sbImg.type = Image.Type.Sliced;
                    }
                    sbImg.raycastTarget = false;
                    var synergyBadgeText = CreateCenteredText("Text", synergyBadgeGo.transform, new Vector2(172f, 20f), Vector2.zero, "x1.35 рост", 11, FontStyles.Bold, new Color(0.84f, 0.98f, 0.86f, 1f));
                    synergyBadgeGo.SetActive(false);

                    // Оверлей блокировки: зелёная полянка с цветочками и замком из Figma
                    var lockOverlay = CreateCenteredUI("LockOverlay", cellGo.transform, new Vector2(259f, 152f), Vector2.zero, Color.white, ghCellLockedSprite);
                    var lockImg = lockOverlay.GetComponent<Image>();
                    lockImg.preserveAspect = true;
                    lockImg.raycastTarget = false;
                    bool unlocked = config.IsInitiallyUnlocked(x, y);
                    lockOverlay.SetActive(!unlocked);
                    emptyMoundGo.SetActive(unlocked);

                    // Полоска времени TimeBar у нижнего края клетки (210x20 px)
                    Vector2 timeBarPos = new Vector2(
                        cellPos.x + (config.cellSize.x - config.timeBarSize.x) * 0.5f,
                        cellPos.y + config.cellSize.y - config.timeBarSize.y - config.timeBarGap);
                    var timeBarGo = CreateTopLeftUI($"TimeBar_{x}_{y}", cellsContainer.transform, config.timeBarSize, timeBarPos, new Color(0.24f, 0.15f, 0.09f, 0.92f), tooltipPanelSprite, Image.Type.Sliced);
                    timeBarGo.GetComponent<Image>().raycastTarget = false;

                    // Заполнение прогресса
                    var fillGo = CreateCenteredUI("Fill", timeBarGo.transform, config.timeBarSize - new Vector2(4f, 4f), Vector2.zero, new Color(0.31f, 0.76f, 0.97f, 1f));
                    var fillImg = fillGo.GetComponent<Image>();
                    fillImg.type = Image.Type.Filled;
                    fillImg.fillMethod = Image.FillMethod.Horizontal;
                    fillImg.fillAmount = 0f;
                    fillImg.raycastTarget = false;

                    // Оставшееся время (м:сс)
                    var timeLabel = CreateCenteredText("TimeLabel", timeBarGo.transform, config.timeBarSize, Vector2.zero, "0:00", 13, FontStyles.Bold, Color.white);

                    // Иконка капли (пульсирует при NeedsWater)
                    var waterDropGo = CreateCenteredUI("WaterDrop", timeBarGo.transform, new Vector2(18, 18), Vector2.zero, Color.white, dropIconSprite);
                    var waterDropImg = waterDropGo.GetComponent<Image>();
                    waterDropImg.raycastTarget = false;
                    waterDropGo.SetActive(false);

                    // Надпись «Готово!»
                    var statusLabel = CreateCenteredText("StatusLabel", timeBarGo.transform, config.timeBarSize, Vector2.zero, "Готово!", 13, FontStyles.Bold, new Color(0.75f, 1f, 0.65f, 1f));
                    statusLabel.gameObject.SetActive(false);

                    var timeBar = timeBarGo.AddComponent<TimeBar>();
                    var soTb = new SerializedObject(timeBar);
                    soTb.FindProperty("background").objectReferenceValue = timeBarGo.GetComponent<Image>();
                    soTb.FindProperty("fillImage").objectReferenceValue = fillImg;
                    soTb.FindProperty("timeLabel").objectReferenceValue = timeLabel;
                    soTb.FindProperty("waterDropIcon").objectReferenceValue = waterDropImg;
                    soTb.FindProperty("statusLabel").objectReferenceValue = statusLabel;
                    soTb.ApplyModifiedProperties();
                    timeBar.SetHidden();

                    // Сериализуем поля GridCell
                    var soCell = new SerializedObject(cell);
                    soCell.FindProperty("gridX").intValue = x;
                    soCell.FindProperty("gridY").intValue = y;
                    soCell.FindProperty("isUnlocked").boolValue = unlocked;
                    soCell.FindProperty("cellBackground").objectReferenceValue = cellImg;
                    soCell.FindProperty("highlightBorder").objectReferenceValue = highlightImg;
                    soCell.FindProperty("emptyMoundVisual").objectReferenceValue = emptyMoundImg;
                    soCell.FindProperty("plantVisual").objectReferenceValue = flowerVisual;
                    soCell.FindProperty("timeBar").objectReferenceValue = timeBar;
                    soCell.FindProperty("lockOverlay").objectReferenceValue = lockOverlay;
                    soCell.FindProperty("synergyBadgeRoot").objectReferenceValue = synergyBadgeGo;
                    soCell.FindProperty("synergyBadgeText").objectReferenceValue = synergyBadgeText;
                    soCell.FindProperty("cellPriceText").objectReferenceValue = cellPriceText;
                    soCell.FindProperty("fertilizerPriceRoot").objectReferenceValue = fertPriceGo;
                    soCell.FindProperty("fertilizerPriceText").objectReferenceValue = fertPriceText;
                    soCell.ApplyModifiedProperties();

                    createdCells.Add(cell);
                }
            }

            // Сериализуем GreenhouseGrid
            var soGrid = new SerializedObject(grid);
            soGrid.FindProperty("config").objectReferenceValue = config;
            soGrid.FindProperty("cellsContainer").objectReferenceValue = cellsContainerRt;
            soGrid.ApplyModifiedProperties();
            grid.InitializeGrid(config);

            // A4. Правая колонка инструментов из Figma (центр X ≈ 1702, между грядкой 1529 и стрелкой 1860)
            float colCenterX = 1702f;

            // 1. Лейка (сверху, крупная, из Figma)
            Vector2 waterPos = new Vector2(colCenterX - 125f, 80f);
            var waterCard = CreateTopLeftUI("Shelf_WateringCan", parent, new Vector2(250, 240), waterPos, Color.clear);
            var waterIcon = CreateCenteredUI("Icon", waterCard.transform, new Vector2(240, 210), new Vector2(0, 12), Color.white, wateringCanSprite);
            waterIcon.GetComponent<Image>().preserveAspect = true;
            waterIcon.GetComponent<Image>().raycastTarget = false;
            var waterPill = CreateCenteredUI("LabelBg", waterCard.transform, new Vector2(110, 26), new Vector2(0, -104), new Color(0.32f, 0.21f, 0.13f, 0.85f), tooltipPanelSprite, Image.Type.Sliced);
            waterPill.GetComponent<Image>().raycastTarget = false;
            var waterLabel = CreateCenteredText("Label", waterPill.transform, new Vector2(104, 24), Vector2.zero, "Лейка", 14, FontStyles.Bold, new Color(0.98f, 0.94f, 0.86f));

            var waterSource = waterCard.AddComponent<ShelfItemSource>();
            var soWater = new SerializedObject(waterSource);
            soWater.FindProperty("itemType").intValue = (int)HandItemType.WateringCan;
            soWater.FindProperty("isUnlocked").boolValue = true;
            soWater.FindProperty("iconImage").objectReferenceValue = waterIcon.GetComponent<Image>();
            soWater.FindProperty("labelText").objectReferenceValue = waterLabel;
            soWater.ApplyModifiedProperties();
            waterSource.Setup(HandItemType.WateringCan, null, true);

            // 2. Бочка с удобрениями (по центру справа, из Figma — без фиксированной цены, она динамическая на грядках)
            Vector2 fertPos = new Vector2(colCenterX - 98f, 355f);
            var fertCard = CreateTopLeftUI("Shelf_Fertilizer", parent, new Vector2(196, 250), fertPos, Color.clear);
            var fertIcon = CreateCenteredUI("Icon", fertCard.transform, new Vector2(175, 215), new Vector2(0, 14), Color.white, fertilizerBarrelSprite);
            fertIcon.GetComponent<Image>().preserveAspect = true;
            fertIcon.GetComponent<Image>().raycastTarget = false;
            var fertPill = CreateCenteredUI("LabelBg", fertCard.transform, new Vector2(138, 28), new Vector2(0, -108), new Color(0.32f, 0.21f, 0.13f, 0.90f), tooltipPanelSprite, Image.Type.Sliced);
            fertPill.GetComponent<Image>().raycastTarget = false;
            var fertLabel = CreateCenteredText("Label", fertPill.transform, new Vector2(130, 26), Vector2.zero, "Удобрение", 14, FontStyles.Bold, new Color(0.98f, 0.94f, 0.86f));

            var fertSource = fertCard.AddComponent<ShelfItemSource>();
            var soFert = new SerializedObject(fertSource);
            soFert.FindProperty("itemType").intValue = (int)HandItemType.Fertilizer;
            soFert.FindProperty("isUnlocked").boolValue = true;
            soFert.FindProperty("iconImage").objectReferenceValue = fertIcon.GetComponent<Image>();
            soFert.FindProperty("labelText").objectReferenceValue = fertLabel;
            soFert.FindProperty("priceBadgeText").objectReferenceValue = null;
            soFert.ApplyModifiedProperties();
            fertSource.Setup(HandItemType.Fertilizer, null, true);

            // A5. Колесо семян SeedWheel (диаметр 318, центр (1702, 845)) с настоящими пакетиками семян из Figma
            var wheelGo = new GameObject("SeedWheel", typeof(RectTransform));
            wheelGo.transform.SetParent(parent, false);
            var wheelRt = wheelGo.GetComponent<RectTransform>();
            wheelRt.anchorMin = new Vector2(0f, 1f);
            wheelRt.anchorMax = new Vector2(0f, 1f);
            wheelRt.pivot = new Vector2(0.5f, 0.5f);
            wheelRt.sizeDelta = new Vector2(318f, 318f);
            wheelRt.anchoredPosition = new Vector2(colCenterX, -845f);

            // Тёплый песочно-деревянный круглый фон и рамка
            var wheelBgGo = CreateCenteredUI("CircleBg", wheelGo.transform, new Vector2(318, 318), Vector2.zero, new Color(0.93f, 0.83f, 0.68f, 0.92f), circleSprite);
            wheelBgGo.GetComponent<Image>().raycastTarget = false;

            var outlineGo = CreateCenteredUI("CircleOutline", wheelGo.transform, new Vector2(318, 318), Vector2.zero, new Color(0.45f, 0.29f, 0.17f, 0.85f), circleOutlineSprite);
            outlineGo.GetComponent<Image>().raycastTarget = false;

            var seedWheel = wheelGo.AddComponent<SeedWheel>();

            var daisyPlant = (plantDb != null && plantDb.Count > 0) ? plantDb.Plants[0] : null;
            var lavenderPlant = (plantDb != null && plantDb.Count > 1) ? plantDb.Plants[1] : null;
            var sunflowerPlant = (plantDb != null && plantDb.Count > 2) ? plantDb.Plants[2] : null;

            CreateWheelSector(wheelGo.transform, wheelRt, seedWheel, daisyPlant, true, 15f, 135f, 75f, seedFallbackSprite, lockIconSprite, circleSprite);
            CreateWheelSector(wheelGo.transform, wheelRt, seedWheel, lavenderPlant, false, 255f, 375f, 315f, seedFallbackSprite, lockIconSprite, circleSprite);
            CreateWheelSector(wheelGo.transform, wheelRt, seedWheel, sunflowerPlant, false, 135f, 255f, 195f, seedFallbackSprite, lockIconSprite, circleSprite);

            // A6. Кнопка возврата в Торговый зал EdgeButton (правый край, x 1858->1920, ширина 62, высота 1080) со стрелкой из Figma
            var edgeBtnGo = CreateTopLeftUI("Btn_GreenhouseToShop", parent, new Vector2(62, 1080), new Vector2(1858, 0), new Color(0.32f, 0.21f, 0.13f, 0.14f));
            var edgeArrow = CreateCenteredUI("ArrowIcon", edgeBtnGo.transform, new Vector2(54, 86), Vector2.zero, Color.white, arrowRightFigma);
            edgeArrow.GetComponent<Image>().preserveAspect = true;
            edgeArrow.GetComponent<Image>().raycastTarget = false;

            var edgeBtn = edgeBtnGo.AddComponent<Button>();
            var edgeNav = edgeBtnGo.AddComponent<EdgeButton>();
            var soEdge = new SerializedObject(edgeNav);
            soEdge.FindProperty("arrowIcon").objectReferenceValue = edgeArrow.GetComponent<Image>();
            soEdge.FindProperty("normalColor").colorValue = new Color(0.32f, 0.21f, 0.13f, 0.12f);
            soEdge.FindProperty("hoverColor").colorValue = new Color(0.32f, 0.21f, 0.13f, 0.34f);
            soEdge.FindProperty("pressedColor").colorValue = new Color(0.24f, 0.15f, 0.09f, 0.50f);
            soEdge.ApplyModifiedProperties();

            // Плавающий текст обратной связи (Feedback)
            var feedbackLabel = CreateTopLeftText("FloatingFeedback", parent, new Vector2(800, 50), new Vector2(560, 42), string.Empty, 24, FontStyles.Bold, new Color(0.32f, 0.18f, 0.08f));
            feedbackLabel.gameObject.SetActive(false);

            // Курсор-фолловер с иконкой и тултипом
            var cursorFollower = CreateCenteredUI("CursorFollower", parent, new Vector2(68, 68), Vector2.zero, Color.clear);
            var cfImg = cursorFollower.GetComponent<Image>();
            cfImg.raycastTarget = false;

            var cfCg = cursorFollower.AddComponent<CanvasGroup>();
            cfCg.blocksRaycasts = false;
            cfCg.interactable = false;

            var cursorIconGo = CreateCenteredUI("Icon", cursorFollower.transform, new Vector2(64, 64), Vector2.zero, Color.white);
            var cursorIcon = cursorIconGo.GetComponent<Image>();
            cursorIcon.preserveAspect = true;
            cursorIcon.raycastTarget = false;

            var cursorTooltip = CreateCenteredText("Tooltip", cursorFollower.transform, new Vector2(180, 30), new Vector2(115, 0), string.Empty, 14, FontStyles.Bold, new Color(0.24f, 0.14f, 0.08f));
            cursorTooltip.raycastTarget = false;

            cursorFollower.SetActive(false);

            // Сериализуем InteractionController
            var soInter = new SerializedObject(interactionCtrl);
            soInter.FindProperty("cursorFollower").objectReferenceValue = cursorFollower.GetComponent<RectTransform>();
            soInter.FindProperty("cursorIcon").objectReferenceValue = cursorIcon;
            soInter.FindProperty("cursorTooltip").objectReferenceValue = cursorTooltip;
            soInter.FindProperty("floatingFeedbackLabel").objectReferenceValue = feedbackLabel;
            soInter.FindProperty("parentCanvas").objectReferenceValue = parent.GetComponent<Canvas>();
            soInter.FindProperty("greenhouseCoinsLabel").objectReferenceValue = coinsLabel;
            soInter.FindProperty("fertilizerSprite").objectReferenceValue = fertilizerBarrelSprite;
            soInter.FindProperty("wateringCanSprite").objectReferenceValue = wateringCanSprite;
            soInter.FindProperty("seedSprite").objectReferenceValue = seedFallbackSprite;
            soInter.ApplyModifiedProperties();
        }

        private static GameObject CreateWheelSector(Transform parentWheel, RectTransform wheelRt, SeedWheel wheel, PlantData plant, bool unlocked, float startAngle, float endAngle, float bisectorAngle, Sprite seedSprite, Sprite lockSprite, Sprite circleSprite)
        {
            string plantName = plant != null ? plant.PlantName : "Сорт";
            var sectorGo = CreateCenteredUI($"Sector_{plantName}", parentWheel, new Vector2(318, 318), Vector2.zero, Color.clear);
            var sectorImg = sectorGo.GetComponent<Image>();
            sectorImg.raycastTarget = true;

            // Заполненный сегмент круга (Radial360)
            var fillGo = CreateCenteredUI("Fill", sectorGo.transform, new Vector2(318, 318), Vector2.zero, unlocked ? new Color(0.96f, 0.87f, 0.74f, 0.92f) : new Color(0.76f, 0.67f, 0.56f, 0.85f), circleSprite);
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.fillAmount = 1f / 3f;
            fillImg.raycastTarget = false;
            fillGo.transform.localRotation = Quaternion.Euler(0f, 0f, -startAngle);

            // Разделительная линия в начале сектора
            var dividerGo = CreateCenteredUI("Divider", sectorGo.transform, new Vector2(2f, 159f), Vector2.zero, new Color(0.45f, 0.29f, 0.17f, 0.65f));
            var divRt = dividerGo.GetComponent<RectTransform>();
            divRt.pivot = new Vector2(0.5f, 0f);
            divRt.anchoredPosition = Vector2.zero;
            dividerGo.GetComponent<Image>().raycastTarget = false;
            dividerGo.transform.localRotation = Quaternion.Euler(0f, 0f, -startAngle);

            // Содержимое сектора (не повёрнуто, размещено по биссектрисе на радиусе 88 px)
            float rad = bisectorAngle * Mathf.Deg2Rad;
            float dist = 88f;
            Vector2 contentPos = new Vector2(dist * Mathf.Sin(rad), dist * Mathf.Cos(rad));

            var contentGo = CreateCenteredUI("Content", sectorGo.transform, new Vector2(96, 94), contentPos, Color.clear);
            contentGo.GetComponent<Image>().raycastTarget = false;

            var nameText = CreateCenteredText("Name", contentGo.transform, new Vector2(96, 18), new Vector2(0, 38), plantName, 13, FontStyles.Bold, new Color(0.28f, 0.18f, 0.10f));
            nameText.raycastTarget = false;

            var iconGo = CreateCenteredUI("Icon", contentGo.transform, new Vector2(58, 64), new Vector2(0, -1), Color.white);
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            Sprite pktSprite = plant != null ? (plant.SeedPacketSprite ?? plant.PlantIcon) : null;
            if (pktSprite != null)
            {
                iconImg.sprite = pktSprite;
                iconImg.color = unlocked ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
            }
            else if (plant != null)
            {
                iconImg.color = unlocked ? plant.PlantColor : Color.gray;
            }

            var priceText = CreateCenteredText("Price", contentGo.transform, new Vector2(96, 16), new Vector2(0, -39), unlocked ? $"{plant?.SeedPrice}" : "Закрыто", 13, FontStyles.Bold, unlocked ? new Color(0.32f, 0.20f, 0.10f) : new Color(0.38f, 0.34f, 0.30f));
            priceText.raycastTarget = false;

            // Иконка замка для заблокированных секторов
            var lockOverlay = CreateCenteredUI("LockOverlay", contentGo.transform, new Vector2(24, 24), new Vector2(0, -1), new Color(0.95f, 0.90f, 0.80f, 0.95f), lockSprite);
            lockOverlay.GetComponent<Image>().raycastTarget = false;
            lockOverlay.SetActive(!unlocked);

            // Компонент сектора колеса семян
            var sector = sectorGo.AddComponent<SeedWheelSector>();
            var soSec = new SerializedObject(sector);
            soSec.FindProperty("plant").objectReferenceValue = plant;
            soSec.FindProperty("isUnlocked").boolValue = unlocked;
            soSec.FindProperty("startAngle").floatValue = startAngle;
            soSec.FindProperty("endAngle").floatValue = endAngle;
            soSec.FindProperty("minRadius").floatValue = 15f;
            soSec.FindProperty("maxRadius").floatValue = 158f;
            soSec.FindProperty("wheelRect").objectReferenceValue = wheelRt;
            soSec.FindProperty("fillImage").objectReferenceValue = fillImg;
            soSec.FindProperty("iconImage").objectReferenceValue = iconImg;
            soSec.FindProperty("nameLabel").objectReferenceValue = nameText;
            soSec.FindProperty("priceLabel").objectReferenceValue = priceText;
            soSec.FindProperty("lockOverlay").objectReferenceValue = lockOverlay;
            soSec.ApplyModifiedProperties();

            wheel.RegisterSector(sector);
            return sectorGo;
        }

        private static void BuildShopUI(Transform parent, ShopInventory inventory, CustomerManager customerManager, PlantDatabase plantDb)
        {
            // 1. Загрузка UI-спрайтов и послойной графики Торгового зала из Figma
            var frameRectSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/frame_rect.png");
            var tooltipPanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/tooltip_panel.png");
            var customerSilhouette = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/customer_silhouette.png");
            var flowerPotSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_pot_gerbera.png")
                ?? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_flower_pot.png");
            var defaultSlotPotSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_flower_pot.png")
                ?? flowerPotSprite;
            var questionSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_question.png");

            var wallBaseSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_wall_base.png");
            var wallTexSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_wall_texture.png");
            var floorSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_floor.png");
            var cornerSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_corner.png");
            var shelfRightSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_shelf_right.png");
            var shelfLeftSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_shelf_left.png");
            var paleOverlaySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_pale_overlay.png");
            var doorSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_door.png");
            var windowLightSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_window_light.png");
            var displayRackSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_display_rack.png");
            var counterSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_counter.png");
            var registerSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_register.png");
            var bellSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_bell.png");
            var catSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Shop/shop_cat.png");

            // Загрузка или создание CustomerConfig
            const string CustConfigPath = "Assets/Data/CustomerConfig.asset";
            var custConfig = AssetDatabase.LoadAssetAtPath<CustomerConfig>(CustConfigPath);
            if (custConfig == null)
            {
                custConfig = ScriptableObject.CreateInstance<CustomerConfig>();
                AssetDatabase.CreateAsset(custConfig, CustConfigPath);
                AssetDatabase.SaveAssets();
            }

            // 2. Задний план Торгового зала (послойно по Figma: белый фон фрейма, текстура листьев, полупрозрачный персиковый фон, пол, угол, навесные полки, дымка, дверь, свет)
            var bgRoot = CreateCenteredUI("ShopBackground", parent, new Vector2(1920, 1080), Vector2.zero, Color.clear);
            bgRoot.GetComponent<Image>().raycastTarget = false;

            var wallBackdrop = CreateTopLeftUI("WallBackdrop", bgRoot.transform, new Vector2(1920, 1080), Vector2.zero, Color.white);
            wallBackdrop.GetComponent<Image>().raycastTarget = false;
            CreateShopLayer("WallTexture", bgRoot.transform, Vector2.zero, new Vector2(1870, 991), wallTexSprite);
            CreateShopLayer("WallBase", bgRoot.transform, Vector2.zero, new Vector2(1920, 1080), wallBaseSprite);
            CreateShopLayer("Floor", bgRoot.transform, new Vector2(0, 1019), new Vector2(1920, 61), floorSprite);
            CreateShopLayer("CornerTrim", bgRoot.transform, Vector2.zero, new Vector2(1920, 922), cornerSprite);
            CreateShopLayer("ShelfRight", bgRoot.transform, new Vector2(1177, 39), new Vector2(424, 404), shelfRightSprite);
            CreateShopLayer("ShelfLeft", bgRoot.transform, new Vector2(845, 268), new Vector2(338, 177), shelfLeftSprite);
            CreateShopLayer("PaleOverlay", bgRoot.transform, Vector2.zero, new Vector2(1920, 1080), paleOverlaySprite);
            CreateShopLayer("Door", bgRoot.transform, new Vector2(1673, 6), new Vector2(247, 1032), doorSprite);
            CreateShopLayer("WindowLight", bgRoot.transform, new Vector2(1227, 0), new Vector2(693, 1080), windowLightSprite);
            CreateShopLayer("DisplayRack", bgRoot.transform, new Vector2(85, 66), new Vector2(727, 1007), displayRackSprite);

            // 3. Витрина на стеллаже (ShelfSlots) — 12 позиций (4 ряда x 3 колонки) поверх DisplayRack
            var shelfGo = new GameObject("ShelfSlots", typeof(RectTransform));
            shelfGo.transform.SetParent(parent, false);
            var shelfRt = shelfGo.GetComponent<RectTransform>();
            shelfRt.anchorMin = new Vector2(0.5f, 0.5f);
            shelfRt.anchorMax = new Vector2(0.5f, 0.5f);
            shelfRt.pivot = new Vector2(0.5f, 0.5f);
            shelfRt.sizeDelta = new Vector2(1920f, 1080f);
            shelfRt.anchoredPosition = Vector2.zero;

            var shelfSlots = shelfGo.AddComponent<ShelfSlots>();

            // Координаты опорной точки (дно горшка) по стеллажу Figma:
            // Col X: 204, 448, 679 -> canvas X (px - 960): -756, -512, -281
            // Row Y: 335, 567, 791, 1018 -> canvas Y (540 - py): 205, -27, -251, -478
            float[] colX = new float[] { -756f, -512f, -281f };
            float[] rowY = new float[] {  205f,  -27f, -251f, -478f };

            Transform[] slotRoots = new Transform[12];
            Image[] flowerImages = new Image[12];

            int slotIdx = 0;
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    Vector2 slotPos = new Vector2(colX[c], rowY[r]);
                    var slotRoot = new GameObject($"Slot_{r}_{c}", typeof(RectTransform));
                    slotRoot.transform.SetParent(shelfGo.transform, false);
                    var srt = slotRoot.GetComponent<RectTransform>();
                    srt.anchorMin = new Vector2(0.5f, 0.5f);
                    srt.anchorMax = new Vector2(0.5f, 0.5f);
                    srt.pivot = new Vector2(0.5f, 0f); // основание горшка
                    srt.sizeDelta = new Vector2(150f, 200f);
                    srt.anchoredPosition = slotPos;

                    // Цветок в горшке (дно привязано к полке)
                    var flwGo = new GameObject("FlowerVisual", typeof(RectTransform), typeof(Image));
                    flwGo.transform.SetParent(slotRoot.transform, false);
                    var frt = flwGo.GetComponent<RectTransform>();
                    frt.anchorMin = new Vector2(0.5f, 0f);
                    frt.anchorMax = new Vector2(0.5f, 0f);
                    frt.pivot = new Vector2(0.5f, 0f);
                    frt.sizeDelta = new Vector2(140f, 192f);
                    frt.anchoredPosition = Vector2.zero;
                    var flwImg = flwGo.GetComponent<Image>();
                    flwImg.sprite = flowerPotSprite;
                    flwImg.preserveAspect = true;
                    flwImg.raycastTarget = false;
                    flwGo.SetActive(false);

                    slotRoots[slotIdx] = slotRoot.transform;
                    flowerImages[slotIdx] = flwImg;
                    slotIdx++;
                }
            }
            shelfSlots.SetupSlots(slotRoots, null, flowerImages, plantDb, defaultSlotPotSprite);

            // 4. Опорные точки перемещения покупателя (DoorPoint, CounterPoint, ExitPoint)
            // Покупатель стоит ногами на полу (canvas Y = -478), между стеллажом/дверью и передним слоем прилавка
            var doorPoint = CreateEmptyPoint("DoorPoint", parent, new Vector2(836f, -478f));
            var counterPoint = CreateEmptyPoint("CounterPoint", parent, new Vector2(360f, -478f));
            var exitPoint = CreateEmptyPoint("ExitPoint", parent, new Vector2(836f, -478f));

            // 5. Покупатель (Customer) — рендерится ПОСЛЕ стены/двери и ДО переднего плана прилавка (без костыльных масок)
            var custGo = new GameObject("Customer", typeof(RectTransform));
            custGo.transform.SetParent(parent, false);
            var custRt = custGo.GetComponent<RectTransform>();
            custRt.anchorMin = new Vector2(0.5f, 0.5f);
            custRt.anchorMax = new Vector2(0.5f, 0.5f);
            custRt.pivot = new Vector2(0.5f, 0f); // ноги на полу
            custRt.sizeDelta = new Vector2(200f, 455f);
            custRt.anchoredPosition = new Vector2(836f, -478f);

            var custVisual = CreateCenteredUI("Visual", custGo.transform, new Vector2(200f, 455f), new Vector2(0f, 227.5f), new Color(0.52f, 0.64f, 0.72f, 1f), customerSilhouette);
            var custImg = custVisual.GetComponent<Image>();
            custImg.preserveAspect = true;
            custImg.raycastTarget = false;

            var customerComp = custGo.AddComponent<Customer>();
            var soCustomer = new SerializedObject(customerComp);
            soCustomer.FindProperty("customerImage").objectReferenceValue = custImg;
            soCustomer.FindProperty("visualRoot").objectReferenceValue = custVisual.transform;
            soCustomer.FindProperty("config").objectReferenceValue = custConfig;
            soCustomer.ApplyModifiedProperties();
            custGo.SetActive(false);

            // 6. Передний план Торгового зала (ShopForeground) — стол, касса, звонок, спящий кот перекрывают ноги покупателя естественным порядком слоёв
            var fgRoot = CreateCenteredUI("ShopForeground", parent, new Vector2(1920, 1080), Vector2.zero, Color.clear);
            fgRoot.GetComponent<Image>().raycastTarget = false;

            CreateShopLayer("Counter", fgRoot.transform, new Vector2(803, 888), new Vector2(1117, 192), counterSprite);
            CreateShopLayer("CashRegister", fgRoot.transform, new Vector2(1443, 702), new Vector2(444, 329), registerSprite);
            CreateShopLayer("DeskBell", fgRoot.transform, new Vector2(1412, 895), new Vector2(113, 95), bellSprite);
            var catGo = CreateShopLayer("SleepingCat", fgRoot.transform, new Vector2(821, 761.1f), new Vector2(339, 242), catSprite);
            catGo.GetComponent<Image>().raycastTarget = true;
            var purrTmp = CreateCenteredText("PurrFeedback", catGo.transform, new Vector2(120f, 38f), new Vector2(0f, 136f), "мур~", 24f, FontStyles.Bold, new Color(0.99f, 0.90f, 0.72f, 1f));
            purrTmp.raycastTarget = false;
            var purrOutline = purrTmp.gameObject.AddComponent<Outline>();
            purrOutline.effectColor = new Color(0.28f, 0.17f, 0.09f, 0.95f);
            purrOutline.effectDistance = new Vector2(1.5f, -1.5f);
            purrTmp.gameObject.SetActive(false);
            var catInteractable = catGo.AddComponent<ShopCatInteractable>();
            var catAudioCfg = AssetDatabase.LoadAssetAtPath<AudioConfig>("Assets/Data/AudioConfig.asset");
            catInteractable.SetupReferences(catAudioCfg, catGo.GetComponent<RectTransform>(), purrTmp);

            // 7. Пузырь заказа (OrderBubble) — над головой покупателя
            var bubbleGo = CreateCenteredUI("OrderBubble", parent, new Vector2(158f, 138f), new Vector2(360f, 165f), new Color(0.97f, 0.92f, 0.84f, 0.97f), tooltipPanelSprite, Image.Type.Sliced);
            bubbleGo.GetComponent<Image>().raycastTarget = false;
            var bubbleOutline = CreateCenteredUI("Border", bubbleGo.transform, new Vector2(158f, 138f), Vector2.zero, new Color(0.45f, 0.30f, 0.18f, 0.90f), frameRectSprite, Image.Type.Sliced);
            bubbleOutline.GetComponent<Image>().raycastTarget = false;

            // Иконка цветка в пузыре (или '?' для свободного заказа)
            var bubbleIconGo = CreateCenteredUI("PlantIcon", bubbleGo.transform, new Vector2(68f, 68f), new Vector2(0f, 22f), Color.white, flowerPotSprite);
            var bubbleIconImg = bubbleIconGo.GetComponent<Image>();
            bubbleIconImg.preserveAspect = true;
            bubbleIconImg.raycastTarget = false;

            var questionFallbackText = CreateCenteredText("QuestionFallback", bubbleGo.transform, new Vector2(58f, 58f), new Vector2(0f, 22f), "?", 40, FontStyles.Bold, new Color(0.45f, 0.28f, 0.14f, 1f));
            questionFallbackText.gameObject.SetActive(false);

            // Индикатор терпения
            var patBg = CreateCenteredUI("PatienceBg", bubbleGo.transform, new Vector2(126f, 12f), new Vector2(0f, -24f), new Color(0.28f, 0.18f, 0.11f, 0.92f), frameRectSprite, Image.Type.Sliced);
            patBg.GetComponent<Image>().raycastTarget = false;
            var patFill = CreateCenteredUI("Fill", patBg.transform, new Vector2(120f, 7f), Vector2.zero, new Color(0.29f, 0.87f, 0.50f, 1f));
            var patFillImg = patFill.GetComponent<Image>();
            patFillImg.type = Image.Type.Filled;
            patFillImg.fillMethod = Image.FillMethod.Horizontal;
            patFillImg.fillAmount = 1f;
            patFillImg.raycastTarget = false;

            // Пометка «нет в наличии»
            var outOfStockText = CreateCenteredText("OutOfStock", bubbleGo.transform, new Vector2(146f, 20f), new Vector2(0f, -46f), "<color=#c53030><b>нет в наличии</b></color>", 12, FontStyles.Normal, Color.white);

            var orderBubbleComp = bubbleGo.AddComponent<OrderBubble>();
            var soBubble = new SerializedObject(orderBubbleComp);
            soBubble.FindProperty("bubbleRoot").objectReferenceValue = bubbleGo;
            soBubble.FindProperty("plantIcon").objectReferenceValue = bubbleIconImg;
            soBubble.FindProperty("patienceBarRoot").objectReferenceValue = patBg;
            soBubble.FindProperty("patienceFill").objectReferenceValue = patFillImg;
            soBubble.FindProperty("outOfStockLabel").objectReferenceValue = outOfStockText;
            soBubble.FindProperty("anyFlowerSprite").objectReferenceValue = questionSprite;
            soBubble.FindProperty("questionFallbackText").objectReferenceValue = questionFallbackText;
            soBubble.FindProperty("anyFlowerColor").colorValue = new Color(0.42f, 0.26f, 0.12f, 1f);
            soBubble.ApplyModifiedProperties();
            bubbleGo.SetActive(false);

            // 8. Кнопки кассы (CounterButtons) — столбик у прилавка
            var buttonsRoot = new GameObject("CounterButtons", typeof(RectTransform));
            buttonsRoot.transform.SetParent(parent, false);
            var btnRt = buttonsRoot.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.sizeDelta = new Vector2(240f, 124f);
            btnRt.anchoredPosition = new Vector2(330f, -420f);

            // Кнопка «Продать» (сверху, y = +34)
            var sellBtnGo = CreateCenteredUI("Btn_Sell", buttonsRoot.transform, new Vector2(240f, 56f), new Vector2(0f, 34f), new Color(0.24f, 0.54f, 0.26f, 0.96f), tooltipPanelSprite, Image.Type.Sliced);
            var sellBtn = sellBtnGo.AddComponent<Button>();
            var sellBtnImg = sellBtnGo.GetComponent<Image>();
            var sellText = CreateCenteredText("Text", sellBtnGo.transform, new Vector2(230f, 40f), Vector2.zero, "Продать (+8 м.)", 17, FontStyles.Bold, Color.white);

            // Кнопка «Отказать» (снизу, y = -34)
            var refuseBtnGo = CreateCenteredUI("Btn_Refuse", buttonsRoot.transform, new Vector2(240f, 56f), new Vector2(0f, -34f), new Color(0.45f, 0.34f, 0.25f, 0.94f), tooltipPanelSprite, Image.Type.Sliced);
            var refuseBtn = refuseBtnGo.AddComponent<Button>();
            var refuseBtnImg = refuseBtnGo.GetComponent<Image>();
            var refuseText = CreateCenteredText("Text", refuseBtnGo.transform, new Vector2(230f, 40f), Vector2.zero, "Отказать", 16, FontStyles.Normal, new Color(0.98f, 0.94f, 0.88f));

            var counterButtonsComp = buttonsRoot.AddComponent<CounterButtons>();
            var soButtons = new SerializedObject(counterButtonsComp);
            soButtons.FindProperty("buttonsRoot").objectReferenceValue = buttonsRoot;
            soButtons.FindProperty("sellButton").objectReferenceValue = sellBtn;
            soButtons.FindProperty("refuseButton").objectReferenceValue = refuseBtn;
            soButtons.FindProperty("sellButtonText").objectReferenceValue = sellText;
            soButtons.FindProperty("refuseButtonText").objectReferenceValue = refuseText;
            soButtons.FindProperty("sellButtonBg").objectReferenceValue = sellBtnImg;
            soButtons.FindProperty("refuseButtonBg").objectReferenceValue = refuseBtnImg;
            soButtons.ApplyModifiedProperties();
            buttonsRoot.SetActive(false);

            // 8.5. Компактный индикатор активного дебаффа -10% у прилавка
            var debuffGo = CreateCenteredUI("SaleDebuffBadge", parent, new Vector2(240f, 34f), new Vector2(330f, -335f), new Color(0.68f, 0.18f, 0.16f, 0.94f), tooltipPanelSprite, Image.Type.Sliced);
            debuffGo.GetComponent<Image>().raycastTarget = false;
            var debuffText = CreateCenteredText("Text", debuffGo.transform, new Vector2(228f, 28f), Vector2.zero, "-10% к след. продаже", 14, FontStyles.Bold, new Color(1f, 0.92f, 0.92f, 1f));
            debuffGo.SetActive(false);

            // 8.6. Визуальный индикатор-таймер Авто-продавца (над кассой)
            var autoSellerGo = CreateCenteredUI("AutoSellerBadge", parent, new Vector2(210f, 44f), new Vector2(705f, -110f), new Color(0.28f, 0.19f, 0.12f, 0.94f), tooltipPanelSprite, Image.Type.Sliced);
            autoSellerGo.GetComponent<Image>().raycastTarget = false;
            var autoBarBg = CreateCenteredUI("BarBg", autoSellerGo.transform, new Vector2(186f, 8f), new Vector2(0f, -11f), new Color(0.14f, 0.09f, 0.05f, 1f), frameRectSprite, Image.Type.Sliced);
            autoBarBg.GetComponent<Image>().raycastTarget = false;
            var autoBarFillGo = CreateCenteredUI("Fill", autoBarBg.transform, new Vector2(182f, 5f), Vector2.zero, new Color(0.45f, 0.85f, 0.42f, 1f));
            var autoBarFill = autoBarFillGo.GetComponent<Image>();
            autoBarFill.type = Image.Type.Filled;
            autoBarFill.fillMethod = Image.FillMethod.Horizontal;
            autoBarFill.fillAmount = 0f;
            autoBarFill.raycastTarget = false;
            var autoSellerText = CreateCenteredText("Label", autoSellerGo.transform, new Vector2(194f, 22f), new Vector2(0f, 7f), "Продавец: готов", 13, FontStyles.Bold, new Color(0.98f, 0.94f, 0.86f));
            autoSellerGo.SetActive(false);

            // 9. Настройка CustomerManager
            customerManager.SetupReferences(custConfig, customerComp, orderBubbleComp, counterButtonsComp,
                doorPoint, counterPoint, exitPoint, plantDb, debuffGo, debuffText,
                autoSellerGo, autoBarFill, autoSellerText);
        }

        private static Sprite EnsureSpriteAsset(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureUpgradeSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void BuildUpgradesUI(Transform parent, UpgradeManager manager, PlantDatabase plantDb)
        {
            // 1. Загружаем UI-спрайты и финальные спрайты Figma Frame 4 (Этап 7.8)
            var frameRectSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/frame_rect.png");
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/circle.png");
            var circleOutlineSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/circle_outline.png");
            var availableRingSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/node_ring_available.png");
            var coinIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_coin.png");
            var lockIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/icon_lock.png");
            var arrowUpSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/arrow_up.png");
            var tooltipPointerSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/tooltip_pointer.png");
            var tooltipPanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/tooltip_panel.png");

            const string UpArt = "Assets/Art/Figma/Upgrades/";
            var rootNodeSprite = EnsureUpgradeSprite(UpArt + "начало.png");
            var growthActiveSprite = EnsureUpgradeSprite(UpArt + "Group 199.png");
            var growthLockedSprite = EnsureUpgradeSprite(UpArt + "неактивный (1).png");
            var tradeActiveSprite = EnsureUpgradeSprite(UpArt + "Group 215.png");
            var tradeLockedSprite = EnsureUpgradeSprite(UpArt + "неактивный.png");
            var growthBgSprite = EnsureUpgradeSprite(UpArt + "Rectangle 67.png");
            var growthPatternSprite = EnsureUpgradeSprite(UpArt + "Mask group (2).png");
            var cozyBgSprite = EnsureUpgradeSprite(UpArt + "Rectangle 69.png");
            var cozyPatternSprite = EnsureUpgradeSprite(UpArt + "Group 121.png");
            var tradeBgSprite = EnsureUpgradeSprite(UpArt + "Rectangle 68.png");
            var tradePatternSprite = EnsureUpgradeSprite(UpArt + "Mask group (1).png");
            var innerDividersSprite = EnsureUpgradeSprite(UpArt + "палки внутренние.png");
            var outerFrameSprite = EnsureUpgradeSprite(UpArt + "палки окантовка.png");
            var topBarBaseSprite = EnsureUpgradeSprite(UpArt + "Rectangle 72.png");
            var topBarBgSprite = EnsureUpgradeSprite(UpArt + "Mask group.png");

            // 2. Обновляем TreeStyle с палитрой и спрайтами Figma (Этап 7.8)
            var style = AssetDatabase.LoadAssetAtPath<TreeStyle>("Assets/Data/TreeStyle.asset");
            if (style == null)
            {
                style = ScriptableObject.CreateInstance<TreeStyle>();
                AssetDatabase.CreateAsset(style, "Assets/Data/TreeStyle.asset");
            }
            style.normalNodeDiameter = 94f;
            style.rootNodeDiameter = 94f;
            style.connectionLineWidth = 3f;
            style.connectionLineNormal = new Color(0.55f, 0.39f, 0.25f, 0.65f);
            style.connectionLinePurchased = new Color(0.36f, 0.68f, 0.30f, 0.95f);
            style.availableNodeBorderColor = new Color(0.24f, 0.85f, 0.38f, 1f);
            style.rootNodeSprite = rootNodeSprite;
            style.growthPurchasedSprite = growthActiveSprite;
            style.growthLockedSprite = growthLockedSprite;
            style.tradePurchasedSprite = tradeActiveSprite;
            style.tradeLockedSprite = tradeLockedSprite;
            style.growthBgSprite = growthBgSprite;
            style.growthPatternSprite = growthPatternSprite;
            style.cozyBgSprite = cozyBgSprite;
            style.cozyPatternSprite = cozyPatternSprite;
            style.tradeBgSprite = tradeBgSprite;
            style.tradePatternSprite = tradePatternSprite;
            style.innerDividersSprite = innerDividersSprite;
            style.outerFrameSprite = outerFrameSprite;
            style.topBarBgSprite = topBarBgSprite;
            EditorUtility.SetDirty(style);
            AssetDatabase.SaveAssets();

            // B1 & B5. Интерактивная область карты (MapViewport: 1920x1080 с маской отсечения)
            var viewportGo = CreateTopLeftUI("MapViewport", parent, new Vector2(1920, 1080), Vector2.zero, Color.clear);
            viewportGo.GetComponent<Image>().raycastTarget = true;
            viewportGo.AddComponent<RectMask2D>();

            // Контейнер карты (MapContent)
            var contentGo = new GameObject("MapContent", typeof(RectTransform), typeof(CanvasRenderer), typeof(TreeBackgroundGraphic));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.5f, 0.5f);
            contentRt.anchorMax = new Vector2(0.5f, 0.5f);
            contentRt.pivot = new Vector2(0.5f, 0.5f);
            contentRt.sizeDelta = new Vector2(1920f, 1080f);
            contentRt.anchoredPosition = Vector2.zero;

            // Отключаем старую плоскую заливку (компонент оставлен для совместимости)
            var bgGraphic = contentGo.GetComponent<TreeBackgroundGraphic>();
            bgGraphic.raycastTarget = false;
            bgGraphic.SetStyle(style);
            bgGraphic.enabled = false;

            // Послойные пастельные фоны и паттерны 3 секторов из Figma + внутренние деревянные перегородки
            var bgLayers = CreateTopLeftUI("BackgroundLayers", contentGo.transform, new Vector2(1920, 1080), Vector2.zero, Color.clear);
            bgLayers.GetComponent<Image>().raycastTarget = false;
            CreateShopLayer("Bg_Cozy", bgLayers.transform, Vector2.zero, new Vector2(1920, 1080), cozyBgSprite);
            CreateShopLayer("Bg_CozyPattern", bgLayers.transform, new Vector2(604, 0), new Vector2(1316, 1027), cozyPatternSprite);
            CreateShopLayer("Bg_Growth", bgLayers.transform, Vector2.zero, new Vector2(845, 1080), growthBgSprite);
            CreateShopLayer("Bg_GrowthPattern", bgLayers.transform, Vector2.zero, new Vector2(845, 1080), growthPatternSprite);
            CreateShopLayer("Bg_Trade", bgLayers.transform, new Vector2(847, 0), new Vector2(1073, 1080), tradeBgSprite);
            CreateShopLayer("Bg_TradePattern", bgLayers.transform, new Vector2(847, 0), new Vector2(1073, 1080), tradePatternSprite);
            CreateShopLayer("Bg_InnerDividers", bgLayers.transform, new Vector2(598, 0), new Vector2(1322, 1080), innerDividersSprite);

            // Подписи регионов и центральная заглушка «В разработке» в УЮТ
            var brownText = new Color(0.29f, 0.19f, 0.11f, 1f);
            var lblGrowth = CreateTopLeftText("Label_Growth", contentGo.transform, new Vector2(180, 44), new Vector2(44f, 1002f), "РОСТ", 24, FontStyles.Bold, brownText);
            lblGrowth.raycastTarget = false;
            var lblComfort = CreateTopLeftText("Label_Comfort", contentGo.transform, new Vector2(180, 44), new Vector2(1030f, 610f), "УЮТ", 24, FontStyles.Bold, brownText);
            lblComfort.raycastTarget = false;
            var lblTrade = CreateTopLeftText("Label_Trade", contentGo.transform, new Vector2(220, 44), new Vector2(1660f, 1002f), "ТОРГОВЛЯ", 24, FontStyles.Bold, brownText);
            lblTrade.raycastTarget = false;
            var lblInDev = CreateTopLeftText("Label_ComfortInDev", contentGo.transform, new Vector2(520, 110), new Vector2(760f, 390f), "В разработке", 56, FontStyles.Bold, new Color(0.32f, 0.21f, 0.12f, 0.88f));
            lblInDev.raycastTarget = false;

            // Контейнер линий связей (рендерится под узлами)
            var linesContainer = new GameObject("LinesContainer", typeof(RectTransform));
            linesContainer.transform.SetParent(contentGo.transform, false);
            var linesRt = linesContainer.GetComponent<RectTransform>();
            linesRt.anchorMin = Vector2.zero;
            linesRt.anchorMax = Vector2.one;
            linesRt.sizeDelta = Vector2.zero;
            linesRt.anchoredPosition = Vector2.zero;

            // Контейнер узлов
            var nodesContainer = new GameObject("NodesContainer", typeof(RectTransform));
            nodesContainer.transform.SetParent(contentGo.transform, false);
            var nodesRt = nodesContainer.GetComponent<RectTransform>();
            nodesRt.anchorMin = Vector2.zero;
            nodesRt.anchorMax = Vector2.one;
            nodesRt.sizeDelta = Vector2.zero;
            nodesRt.anchoredPosition = Vector2.zero;

            // B4. Тултип (плашка 263x115 с хвостиком)
            var tooltip = CreateTooltipUI(contentGo.transform, style, tooltipPanelSprite, frameRectSprite, tooltipPointerSprite, coinIconSprite);

            // B1. Непрозрачная подложка (Rectangle 72) + текстурированная плашка (Mask group) + внешняя рамка
            var topHeaderSolid = CreateTopLeftUI("TopWoodBarBase", parent, new Vector2(1920, 134), Vector2.zero, Color.white, topBarBaseSprite);
            topHeaderSolid.GetComponent<Image>().raycastTarget = false;

            var topHeaderBg = CreateTopLeftUI("TopWoodBar", parent, new Vector2(1920, 134), Vector2.zero, Color.white, topBarBgSprite);
            topHeaderBg.GetComponent<Image>().raycastTarget = false;

            var outerFrameGo = CreateTopLeftUI("OuterWoodFrame", parent, new Vector2(1920, 1080), Vector2.zero, Color.white, outerFrameSprite);
            outerFrameGo.GetComponent<Image>().raycastTarget = false;

            // Кнопка возврата в Торговый зал (по центру вверху на деревянной плашке)
            var arrowLeftFigma = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/Nav/nav_arrow_left.png");
            var topBarGo = CreateTopLeftUI("Btn_UpgradesToShop", parent, new Vector2(160, 74), new Vector2(880, 18), Color.clear);
            var arrowIcon = CreateCenteredUI("ArrowIcon", topBarGo.transform, new Vector2(54, 86), Vector2.zero, Color.white, arrowLeftFigma ?? arrowUpSprite);
            var arrowIconImg = arrowIcon.GetComponent<Image>();
            arrowIconImg.preserveAspect = true;
            arrowIconImg.raycastTarget = false;
            if (arrowLeftFigma != null)
            {
                arrowIcon.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }

            var topBtn = topBarGo.AddComponent<Button>();
            topBtn.targetGraphic = arrowIconImg;
            var edgeNav = topBarGo.AddComponent<EdgeButton>();
            var soEdge = new SerializedObject(edgeNav);
            soEdge.FindProperty("arrowIcon").objectReferenceValue = arrowIconImg;
            soEdge.FindProperty("normalColor").colorValue = Color.clear;
            soEdge.FindProperty("hoverColor").colorValue = new Color(1f, 1f, 1f, 0.12f);
            soEdge.FindProperty("pressedColor").colorValue = new Color(0f, 0f, 0f, 0.12f);
            soEdge.ApplyModifiedProperties();

            // B1. Счётчик монет в Улучшениях на такой же тёмной деревянной плашке (идентично Торговому залу и Оранжерее)
            var coinsHudGo = CreateTopLeftUI("CoinsHUD", parent, new Vector2(164, 46), new Vector2(24, 22), new Color(0.28f, 0.18f, 0.11f, 0.90f), tooltipPanelSprite, Image.Type.Sliced);
            coinsHudGo.GetComponent<Image>().raycastTarget = false;
            var upHudOutline = coinsHudGo.AddComponent<Outline>();
            upHudOutline.effectColor = new Color(0.15f, 0.09f, 0.05f, 0.95f);
            upHudOutline.effectDistance = new Vector2(2f, -2f);
            var upHudShadow = coinsHudGo.AddComponent<Shadow>();
            upHudShadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
            upHudShadow.effectDistance = new Vector2(0f, -3f);
            var coinIconGo = CreateTopLeftUI("CoinIcon", coinsHudGo.transform, new Vector2(30, 30), new Vector2(12, 8), Color.white, coinIconSprite);
            coinIconGo.GetComponent<Image>().raycastTarget = false;
            var coinsLabel = CreateTopLeftText("UpgradeCoins", coinsHudGo.transform, new Vector2(106, 46), new Vector2(50, 0), "15", 28, FontStyles.Bold, new Color(0.99f, 0.84f, 0.30f), TextAlignmentOptions.MidlineLeft);
            coinsLabel.raycastTarget = false;

            // Плавающий текст обратной связи (Feedback)
            var feedbackLabel = CreateTopLeftText("FloatingFeedback", parent, new Vector2(800, 50), new Vector2(560, 480), string.Empty, 24, FontStyles.Bold, new Color(1f, 0.85f, 0.35f));
            feedbackLabel.raycastTarget = false;
            feedbackLabel.gameObject.SetActive(false);

            // B5. Контроллер карты UpgradeMapView
            var mapView = viewportGo.AddComponent<UpgradeMapView>();

            // Создаем узлы карты по Figma 156:1143 + Этап 6
            var nodesList = GetInitialTreeNodes();
            var nodeViews = new Dictionary<string, UpgradeNodeView>();

            foreach (var nodeData in nodesList)
            {
                bool isTrade = nodeData.branch == TreeBranch.Trade;
                var purchasedIcon = isTrade ? tradeActiveSprite : growthActiveSprite;
                var grayIcon = isTrade ? tradeLockedSprite : growthLockedSprite;
                var view = CreateNodeUI(nodesContainer.transform, nodeData, style, circleSprite, circleOutlineSprite, availableRingSprite, purchasedIcon, grayIcon, lockIconSprite);
                mapView.RegisterNode(view);
                nodeViews[nodeData.id] = view;
            }

            // Создаем линии связей между родителями и детьми
            foreach (var nodeData in nodesList)
            {
                if (nodeData.prerequisiteIds == null) continue;
                if (!nodeViews.TryGetValue(nodeData.id, out var childView)) continue;

                foreach (var parentId in nodeData.prerequisiteIds)
                {
                    if (nodeViews.TryGetValue(parentId, out var parentView))
                    {
                        var line = CreateConnectionLine(linesContainer.transform, parentView, childView, style);
                        mapView.RegisterLine(line);
                    }
                }
            }

            var soMap = new SerializedObject(mapView);
            soMap.FindProperty("contentRect").objectReferenceValue = contentGo.GetComponent<RectTransform>();
            soMap.FindProperty("style").objectReferenceValue = style;
            soMap.FindProperty("tooltip").objectReferenceValue = tooltip;
            soMap.FindProperty("coinsLabel").objectReferenceValue = coinsLabel;
            soMap.FindProperty("floatingFeedbackLabel").objectReferenceValue = feedbackLabel;
            soMap.ApplyModifiedProperties();

            // Сериализуем UpgradeManager
            var soUp = new SerializedObject(manager);
            soUp.FindProperty("plantDatabase").objectReferenceValue = plantDb;
            soUp.FindProperty("upgradesContainer").objectReferenceValue = null;
            soUp.FindProperty("statusHintLabel").objectReferenceValue = null;
            soUp.ApplyModifiedProperties();
            soUp.ApplyModifiedProperties();
        }

        private static List<TreeNodeData> GetInitialTreeNodes()
        {
            var list = new List<TreeNodeData>();

            // Корень: внизу по центру границы РОСТ / УЮТ / ТОРГОВЛЯ в точке схождения перегородок
            list.Add(new TreeNodeData
            {
                id = "root",
                title = "Зелёная лавка",
                description = "Центр вашего цветочного бизнеса.",
                cost = 0,
                branch = TreeBranch.Growth,
                mapPosition = new Vector2(0.441f, 0.990f),
                isPlaceholder = false
            });

            // ВЕТКА «РОСТ» (выровнена по центру зелёной трапеции с отступом >= 160 px от границы с УЮТ — Этап 7.6):
            list.Add(new TreeNodeData
            {
                id = "new_bed",
                title = "Новая грядка",
                description = "Открывает следующую грядку в оранжерее (спиралью от центра).",
                cost = 20,
                levelCosts = new List<int> { 20, 65, 180, 420, 950, 2100, 4500 },
                branch = TreeBranch.Growth,
                mapPosition = new Vector2(0.215f, 0.760f),
                prerequisiteIds = new List<string> { "root" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "seed_lavender",
                title = "Селекция I: Лаванда",
                description = "Разблокирует посадку Лаванды и заказы покупателей.",
                cost = 40,
                branch = TreeBranch.Growth,
                mapPosition = new Vector2(0.285f, 0.700f),
                prerequisiteIds = new List<string> { "root" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "seed_sunflower",
                title = "Селекция II: Подсолнух",
                description = "Разблокирует посадку Подсолнуха и заказы покупателей.",
                cost = 180,
                branch = TreeBranch.Growth,
                mapPosition = new Vector2(0.215f, 0.540f),
                prerequisiteIds = new List<string> { "seed_lavender" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "fertilizer_boost",
                title = "Улучшение удобрений",
                description = "Повышает срез времени от удобрения.",
                cost = 150,
                levelCosts = new List<int> { 150, 600 },
                levelDescriptions = new List<string>
                {
                    "Уровень 1 (Минеральный концентрат): срез времени удобрением до 25%.",
                    "Уровень 2 (Стимулятор корней): срез времени удобрением до 35%."
                },
                branch = TreeBranch.Growth,
                mapPosition = new Vector2(0.145f, 0.880f),
                prerequisiteIds = new List<string> { "root" },
                isPlaceholder = false
            });

            // ВЕТКА «ТОРГОВЛЯ» (линейная последовательная цепочка на жёлтом регионе по Figma 156:1143 + Этап 6.3):
            list.Add(new TreeNodeData
            {
                id = "fast_customers",
                title = "Приток покупателей",
                description = "Покупатели приходят к прилавку в 2 раза быстрее.",
                cost = 60,
                branch = TreeBranch.Trade,
                mapPosition = new Vector2(0.548f, 0.933f),
                prerequisiteIds = new List<string> { "root" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "craft_packaging",
                title = "Крафтовая упаковка",
                description = "Увеличивает базовую цену продажи всех цветов на +10%.",
                cost = 80,
                branch = TreeBranch.Trade,
                mapPosition = new Vector2(0.614f, 0.844f),
                prerequisiteIds = new List<string> { "fast_customers" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "extra_shelves",
                title = "Дополнительные полки",
                description = "Расширяет вместимость витрины: 6 -> 9 -> 12 слотов.",
                cost = 60,
                levelCosts = new List<int> { 60, 280 },
                levelDescriptions = new List<string>
                {
                    "Уровень 1: расширяет витрину с 6 до 9 слотов.",
                    "Уровень 2: расширяет витрину с 9 до 12 слотов."
                },
                branch = TreeBranch.Trade,
                mapPosition = new Vector2(0.689f, 0.910f),
                prerequisiteIds = new List<string> { "craft_packaging" },
                isPlaceholder = false
            });

            list.Add(new TreeNodeData
            {
                id = "auto_seller",
                title = "Найм Продавца",
                description = "Продавец у кассы автоматически продаёт подходящий цветок раз в 10 сек.",
                cost = 450,
                branch = TreeBranch.Trade,
                mapPosition = new Vector2(0.788f, 0.910f),
                prerequisiteIds = new List<string> { "extra_shelves" },
                isPlaceholder = false
            });

            // ВЕТКА «УЮТ» закрыта неинтерактивной заглушкой «В разработке» (без узлов).
            return list;
        }

        private static UpgradeNodeView CreateNodeUI(Transform parent, TreeNodeData data, TreeStyle style, Sprite circleSprite, Sprite circleOutlineSprite, Sprite ringSprite, Sprite purchasedIconSprite, Sprite grayIconSprite, Sprite lockSprite)
        {
            bool isRoot = data.id == "root";
            float diameter = isRoot ? (style != null ? style.rootNodeDiameter : 94f) : (style != null ? style.nodeDiameter : 94f);

            var nodeGo = new GameObject($"Node_{data.id}", typeof(RectTransform), typeof(Image));
            nodeGo.transform.SetParent(parent, false);

            var rt = nodeGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(diameter, diameter);
            rt.anchoredPosition = new Vector2(data.mapPosition.x * 1920f, -data.mapPosition.y * 1080f);

            var bgImg = nodeGo.GetComponent<Image>();
            bgImg.sprite = isRoot ? (style != null ? style.rootNodeSprite : circleSprite) : grayIconSprite;
            bgImg.preserveAspect = true;
            bgImg.color = Color.white;
            bgImg.raycastTarget = true;

            // 1.5 Сегментированное кольцо для многоуровневых узлов (подогнано под 94 px)
            var segmentImages = new List<Image>();
            if (!isRoot && data.MaxLevel > 1)
            {
                int segCount = data.MaxLevel;
                float gapFrac = 0.018f;
                float segFill = Mathf.Max(0.03f, (1f / segCount) - gapFrac);
                float angleStep = 360f / segCount;

                for (int i = 0; i < segCount; i++)
                {
                    var segGo = CreateCenteredUI($"LevelSeg_{i}", nodeGo.transform, new Vector2(diameter + 14f, diameter + 14f), Vector2.zero, new Color(0.28f, 0.20f, 0.14f, 0.90f), circleOutlineSprite);
                    var segImg = segGo.GetComponent<Image>();
                    segImg.type = Image.Type.Filled;
                    segImg.fillMethod = Image.FillMethod.Radial360;
                    segImg.fillOrigin = (int)Image.Origin360.Top;
                    segImg.fillClockwise = true;
                    segImg.fillAmount = segFill;
                    segImg.raycastTarget = false;
                    segGo.transform.localRotation = Quaternion.Euler(0f, 0f, -i * angleStep);
                    segmentImages.Add(segImg);
                }
            }

            // 2. Зелёное контурное кольцо (Available — подсвечивает доступный узел)
            var ringGo = CreateCenteredUI("RingAvailable", nodeGo.transform, new Vector2(diameter + 12f, diameter + 12f), Vector2.zero, Color.white, ringSprite);
            var ringImg = ringGo.GetComponent<Image>();
            ringImg.raycastTarget = false;
            ringGo.SetActive(false);

            // 3. Резервная иконка (скрыта при использовании цельных 94x94 спрайтов Figma)
            var iconGo = CreateCenteredUI("Icon", nodeGo.transform, new Vector2(diameter, diameter), Vector2.zero, Color.white, grayIconSprite);
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconGo.SetActive(false);

            // 4. Замок для заблокированных (резерв)
            var lockGo = CreateCenteredUI("LockIcon", nodeGo.transform, new Vector2(24, 24), Vector2.zero, new Color(0.7f, 0.7f, 0.7f, 0.9f), lockSprite);
            var lockImg = lockGo.GetComponent<Image>();
            lockImg.raycastTarget = false;
            lockGo.SetActive(false);

            var view = nodeGo.AddComponent<UpgradeNodeView>();
            view.Setup(data, isRoot ? UpgradeNodeState.Purchased : UpgradeNodeState.Locked, style, purchasedIconSprite, grayIconSprite);

            var so = new SerializedObject(view);
            so.FindProperty("rectTransform").objectReferenceValue = rt;
            so.FindProperty("bgImage").objectReferenceValue = bgImg;
            so.FindProperty("ringImage").objectReferenceValue = ringImg;
            so.FindProperty("iconImage").objectReferenceValue = iconImg;
            so.FindProperty("lockIcon").objectReferenceValue = lockImg;
            so.FindProperty("purchasedIcon").objectReferenceValue = purchasedIconSprite;
            so.FindProperty("grayIcon").objectReferenceValue = grayIconSprite;
            so.FindProperty("style").objectReferenceValue = style;

            var segProp = so.FindProperty("levelSegmentImages");
            segProp.arraySize = segmentImages.Count;
            for (int i = 0; i < segmentImages.Count; i++)
            {
                segProp.GetArrayElementAtIndex(i).objectReferenceValue = segmentImages[i];
            }
            so.ApplyModifiedProperties();

            return view;
        }

        private static UpgradeConnectionLine CreateConnectionLine(Transform parent, UpgradeNodeView parentView, UpgradeNodeView childView, TreeStyle style)
        {
            var lineGo = new GameObject($"Line_{parentView.Data.id}_{childView.Data.id}", typeof(RectTransform), typeof(Image), typeof(UpgradeConnectionLine));
            lineGo.transform.SetParent(parent, false);

            var line = lineGo.GetComponent<UpgradeConnectionLine>();
            line.Setup(parentView, childView, style);

            var so = new SerializedObject(line);
            so.FindProperty("lineImage").objectReferenceValue = lineGo.GetComponent<Image>();
            so.FindProperty("rectTransform").objectReferenceValue = lineGo.GetComponent<RectTransform>();
            so.FindProperty("fromNode").objectReferenceValue = parentView.RectTransform;
            so.FindProperty("toNode").objectReferenceValue = childView.RectTransform;
            so.FindProperty("parentNode").objectReferenceValue = parentView;
            so.FindProperty("childNode").objectReferenceValue = childView;
            so.FindProperty("style").objectReferenceValue = style;
            so.ApplyModifiedProperties();

            return line;
        }

        private static UpgradeTooltip CreateTooltipUI(Transform parent, TreeStyle style, Sprite bgSprite, Sprite borderSprite, Sprite pointerSprite, Sprite coinSprite)
        {
            var tooltipGo = CreateTopLeftUI("Tooltip", parent, new Vector2(276, 130), Vector2.zero, style.tooltipBgColor, bgSprite, Image.Type.Sliced);
            var rootRt = tooltipGo.GetComponent<RectTransform>();
            var bgImg = tooltipGo.GetComponent<Image>();
            bgImg.raycastTarget = false;

            // Контурная рамка вокруг тултипа
            var borderGo = CreateCenteredUI("Border", tooltipGo.transform, new Vector2(276, 130), Vector2.zero, style.tooltipBorderColor, borderSprite, Image.Type.Sliced);
            var borderRt = borderGo.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.sizeDelta = Vector2.zero;
            borderRt.anchoredPosition = Vector2.zero;
            borderGo.GetComponent<Image>().raycastTarget = false;

            // Tail (Pointer)
            var tailGo = CreateCenteredUI("Tail", tooltipGo.transform, new Vector2(32, 16), Vector2.zero, style.tooltipBgColor, pointerSprite);
            var tailRt = tailGo.GetComponent<RectTransform>();
            var tailImg = tailGo.GetComponent<Image>();
            tailImg.raycastTarget = false;

            // Title - белый жирный
            var title = CreateTopLeftText("Title", tooltipGo.transform, new Vector2(248, 24), new Vector2(14, 10), "Чернозем", 16, FontStyles.Bold, Color.white, TextAlignmentOptions.TopLeft);

            // Description - контрастный белый
            var desc = CreateTopLeftText("Description", tooltipGo.transform, new Vector2(248, 52), new Vector2(14, 36), "+ 10% скорость роста", 13, FontStyles.Normal, new Color(0.92f, 0.94f, 0.96f, 1f), TextAlignmentOptions.TopLeft);

            // Price Row
            var priceRow = CreateTopLeftUI("PriceRow", tooltipGo.transform, new Vector2(248, 26), new Vector2(14, 92), Color.clear);
            priceRow.GetComponent<Image>().raycastTarget = false;
            var coinIcon = CreateTopLeftUI("CoinIcon", priceRow.transform, new Vector2(22, 22), new Vector2(0, 2), Color.white, coinSprite);
            coinIcon.GetComponent<Image>().raycastTarget = false;
            var priceText = CreateTopLeftText("PriceText", priceRow.transform, new Vector2(100, 24), new Vector2(28, 0), "50", 17, FontStyles.Bold, new Color(0.98f, 0.82f, 0.22f), TextAlignmentOptions.MidlineLeft);

            // Status Text
            var statusText = CreateTopLeftText("StatusText", tooltipGo.transform, new Vector2(248, 24), new Vector2(14, 92), "Куплено", 15, FontStyles.Bold, new Color(0.29f, 0.87f, 0.50f), TextAlignmentOptions.MidlineLeft);
            statusText.gameObject.SetActive(false);

            var tooltip = tooltipGo.AddComponent<UpgradeTooltip>();
            var so = new SerializedObject(tooltip);
            so.FindProperty("rootRect").objectReferenceValue = rootRt;
            so.FindProperty("bgImage").objectReferenceValue = bgImg;
            so.FindProperty("tailRect").objectReferenceValue = tailRt;
            so.FindProperty("tailImage").objectReferenceValue = tailImg;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("descriptionText").objectReferenceValue = desc;
            so.FindProperty("priceRow").objectReferenceValue = priceRow;
            so.FindProperty("priceText").objectReferenceValue = priceText;
            so.FindProperty("coinIcon").objectReferenceValue = coinIcon.GetComponent<Image>();
            so.FindProperty("statusText").objectReferenceValue = statusText;
            so.FindProperty("style").objectReferenceValue = style;
            so.ApplyModifiedProperties();

            tooltipGo.SetActive(false);
            return tooltip;
        }

        private static GameObject CreateTopLeftUI(string name, Transform parent, Vector2 size, Vector2 topLeftPos, Color color, Sprite sprite = null, Image.Type imgType = Image.Type.Simple)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = new Vector2(topLeftPos.x, -topLeftPos.y);

            var img = go.GetComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = imgType;
            }
            return go;
        }

        private static TextMeshProUGUI CreateTopLeftText(string name, Transform parent, Vector2 size, Vector2 topLeftPos, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = new Vector2(topLeftPos.x, -topLeftPos.y);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject CreateCenteredUI(string name, Transform parent, Vector2 size, Vector2 localPos, Color color, Sprite sprite = null, Image.Type imgType = Image.Type.Simple)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = localPos;

            var img = go.GetComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = imgType;
            }
            return go;
        }

        private static TextMeshProUGUI CreateCenteredText(string name, Transform parent, Vector2 size, Vector2 localPos, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = localPos;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject CreateUI(string name, Transform parent, Vector2 size, Vector2 anchoredPos, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            var img = go.GetComponent<Image>();
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 size, Vector2 anchoredPos, string text, float fontSize, FontStyles style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject CreateCutoutMask(string name, Transform parent, Vector2 size, Vector2 localPos, Sprite bgSprite)
        {
            var cutout = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            cutout.transform.SetParent(parent, false);
            var crt = cutout.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = size;
            crt.anchoredPosition = localPos;

            var maskImg = cutout.GetComponent<Image>();
            maskImg.color = Color.clear;
            maskImg.raycastTarget = false;

            // Внутреннее изображение фона с обратным смещением для идеального совпадения пикселей
            var innerGo = new GameObject("BgSlice", typeof(RectTransform), typeof(Image));
            innerGo.transform.SetParent(cutout.transform, false);
            var irt = innerGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(1920f, 1080f);
            irt.anchoredPosition = -localPos;

            var innerImg = innerGo.GetComponent<Image>();
            innerImg.sprite = bgSprite;
            innerImg.color = Color.white;
            innerImg.raycastTarget = false;

            return cutout;
        }

        private static Transform CreateEmptyPoint(string name, Transform parent, Vector2 canvasPos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = canvasPos;
            return go.transform;
        }

        private static void EnsureFigmaSpritesImported()
        {
            const string figmaRoot = "Assets/Art/Figma";
            if (!AssetDatabase.IsValidFolder(figmaRoot))
            {
                AssetDatabase.Refresh();
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { figmaRoot });
            bool dirty = false;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.alphaIsTransparency || importer.mipmapEnabled))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100f;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                    dirty = true;
                }
            }
            if (dirty)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static GameObject CreateShopLayer(string name, Transform parent, Vector2 topLeftPos, Vector2 size, Sprite sprite)
        {
            var go = CreateTopLeftUI(name, parent, size, topLeftPos, Color.white, sprite);
            var img = go.GetComponent<Image>();
            img.preserveAspect = false;
            img.raycastTarget = false;
            return go;
        }

        private static void StyleOverlayNavButton(Transform btnTr, Sprite arrowSprite, float zRotationDeg, Vector2 anchoredPos, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, string labelText)
        {
            var rt = btnTr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = pivot;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = size;
            }

            var btnImg = btnTr.GetComponent<Image>();
            if (btnImg != null)
            {
                btnImg.color = Color.clear;
            }

            var btn = btnTr.GetComponent<Button>();
            if (btn != null)
            {
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.95f, 0.85f, 1f);
                cb.pressedColor = new Color(0.85f, 0.78f, 0.68f, 1f);
                btn.colors = cb;
            }

            // Удаляем старую иконку если она уже была
            var existingArrow = btnTr.Find("ArrowIcon");
            if (existingArrow != null)
            {
                Object.DestroyImmediate(existingArrow.gameObject);
            }

            if (arrowSprite != null)
            {
                var arrowGo = CreateCenteredUI("ArrowIcon", btnTr, new Vector2(56, 86), new Vector2(0, 12), Color.white, arrowSprite);
                var aImg = arrowGo.GetComponent<Image>();
                aImg.preserveAspect = true;
                aImg.raycastTarget = false;
                arrowGo.transform.localRotation = Quaternion.Euler(0f, 0f, zRotationDeg);
                if (btn != null)
                {
                    btn.targetGraphic = aImg;
                }
            }

            // Подпись под/рядом со стрелкой
            var tmp = btnTr.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = labelText;
                tmp.fontSize = 14f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(0.32f, 0.20f, 0.11f, 1f);
                var trt = tmp.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.5f, 0f);
                trt.anchorMax = new Vector2(0.5f, 0f);
                trt.pivot = new Vector2(0.5f, 0f);
                trt.sizeDelta = new Vector2(130f, 22f);
                trt.anchoredPosition = new Vector2(0f, 2f);
                EditorUtility.SetDirty(tmp);
            }

            EditorUtility.SetDirty(btnTr.gameObject);
        }

        private static void BuildSeasonEndHUD(Transform canvasTransform, GameConfig gameConfig)
        {
            var oldBtn = canvasTransform.Find("Btn_FinishSeason");
            if (oldBtn != null) Object.DestroyImmediate(oldBtn.gameObject);

            var oldModal = canvasTransform.Find("SeasonEndModal");
            if (oldModal != null) Object.DestroyImmediate(oldModal.gameObject);

            var seasonUi = canvasTransform.GetComponent<SeasonEndUI>();
            if (seasonUi == null)
            {
                seasonUi = canvasTransform.gameObject.AddComponent<SeasonEndUI>();
            }

            var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/UI/tooltip_panel.png");
            var btnGo = new GameObject("Btn_FinishSeason", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(canvasTransform, false);
            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 1f);
            btnRt.anchorMax = new Vector2(1f, 1f);
            btnRt.pivot = new Vector2(1f, 1f);
            btnRt.anchoredPosition = new Vector2(-24f, -20f);
            btnRt.sizeDelta = new Vector2(228f, 46f);

            var btnImg = btnGo.GetComponent<Image>();
            if (panelSprite != null)
            {
                btnImg.sprite = panelSprite;
                btnImg.type = Image.Type.Sliced;
            }
            btnImg.color = new Color(0.84f, 0.80f, 0.72f, 0.92f);

            var btnOutline = btnGo.AddComponent<Outline>();
            btnOutline.effectColor = new Color(0.42f, 0.28f, 0.16f, 1f);
            btnOutline.effectDistance = new Vector2(2f, -2f);

            var finishBtn = btnGo.GetComponent<Button>();
            finishBtn.targetGraphic = btnImg;
            finishBtn.interactable = false;

            var btnTxtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            btnTxtGo.transform.SetParent(btnGo.transform, false);
            var btnTxtRt = btnTxtGo.GetComponent<RectTransform>();
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.offsetMin = Vector2.zero;
            btnTxtRt.offsetMax = Vector2.zero;
            var btnTmp = btnTxtGo.GetComponent<TextMeshProUGUI>();
            btnTmp.text = "Завершить сезон";
            btnTmp.fontSize = 18f;
            btnTmp.fontStyle = FontStyles.Bold;
            btnTmp.alignment = TextAlignmentOptions.Center;
            btnTmp.color = new Color(0.45f, 0.42f, 0.36f, 1f);

            // Модальное окно конца сезона (перекрывает весь экран)
            var modalGo = new GameObject("SeasonEndModal", typeof(RectTransform), typeof(Image));
            modalGo.transform.SetParent(canvasTransform, false);
            var modalRt = modalGo.GetComponent<RectTransform>();
            modalRt.anchorMin = Vector2.zero;
            modalRt.anchorMax = Vector2.one;
            modalRt.offsetMin = Vector2.zero;
            modalRt.offsetMax = Vector2.zero;
            var modalBackdrop = modalGo.GetComponent<Image>();
            modalBackdrop.color = new Color(0.08f, 0.06f, 0.04f, 0.72f);

            var cardGo = CreateCenteredUI("ModalCard", modalGo.transform, new Vector2(520f, 350f), Vector2.zero, new Color(0.97f, 0.94f, 0.87f, 1f), panelSprite);
            if (panelSprite != null) cardGo.GetComponent<Image>().type = Image.Type.Sliced;
            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.42f, 0.28f, 0.16f, 1f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            var titleTmp = CreateCenteredText("Title", cardGo.transform, new Vector2(460f, 44f), new Vector2(0f, 118f), "Сезон завершён!", 32f, FontStyles.Bold, new Color(0.24f, 0.16f, 0.09f, 1f), TextAlignmentOptions.Center);

            CreateCenteredText("Subtitle", cardGo.transform, new Vector2(460f, 30f), new Vector2(0f, 76f), "Поздравляем! Вы достигли цели сезона.", 18f, FontStyles.Normal, new Color(0.42f, 0.31f, 0.22f, 1f), TextAlignmentOptions.Center);

            var statsCoinsTmp = CreateCenteredText("StatsCoins", cardGo.transform, new Vector2(440f, 36f), new Vector2(0f, 24f), "Накоплено монет: 3000", 22f, FontStyles.Bold, new Color(0.24f, 0.16f, 0.09f, 1f), TextAlignmentOptions.Center);

            var statsSoldTmp = CreateCenteredText("StatsSold", cardGo.transform, new Vector2(440f, 34f), new Vector2(0f, -18f), "Продано цветов: 0", 20f, FontStyles.Normal, new Color(0.28f, 0.20f, 0.12f, 1f), TextAlignmentOptions.Center);

            var contGo = CreateCenteredUI("Btn_Continue", cardGo.transform, new Vector2(205f, 52f), new Vector2(-115f, -104f), new Color(0.32f, 0.62f, 0.33f, 1f));
            var contBtn = contGo.AddComponent<Button>();
            contBtn.targetGraphic = contGo.GetComponent<Image>();
            CreateCenteredText("Text", contGo.transform, new Vector2(195f, 40f), Vector2.zero, "Играть дальше", 19f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);

            var restGo = CreateCenteredUI("Btn_Restart", cardGo.transform, new Vector2(205f, 52f), new Vector2(115f, -104f), new Color(0.75f, 0.34f, 0.27f, 1f));
            var restBtn = restGo.AddComponent<Button>();
            restBtn.targetGraphic = restGo.GetComponent<Image>();
            CreateCenteredText("Text", restGo.transform, new Vector2(195f, 40f), Vector2.zero, "Начать заново", 19f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);

            modalGo.SetActive(false);

            seasonUi.SetupReferences(gameConfig, finishBtn, btnImg, btnTmp, modalGo, statsCoinsTmp, statsSoldTmp, contBtn, restBtn);
            EditorUtility.SetDirty(seasonUi);
        }

        private static AudioConfig CreateOrUpdateAudioConfig()
        {
            const string AudioConfigPath = "Assets/Data/AudioConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<AudioConfig>(AudioConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<AudioConfig>();
                AssetDatabase.CreateAsset(cfg, AudioConfigPath);
            }

            var so = new SerializedObject(cfg);
            so.FindProperty("bgmMain").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bgm_main.mp3");
            so.FindProperty("bgmVolume").floatValue = 0.30f;
            so.FindProperty("sfxVolume").floatValue = 0.85f;
            so.FindProperty("buttonVolumeScale").floatValue = 0.72f;
            so.FindProperty("pitchMin").floatValue = 0.96f;
            so.FindProperty("pitchMax").floatValue = 1.04f;
            so.FindProperty("bigSaleThreshold").intValue = 30;
            so.FindProperty("sfxPlant").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_plant.ogg");
            so.FindProperty("sfxWater").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_water.ogg");
            so.FindProperty("sfxFertilize").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_fertilize.wav");
            so.FindProperty("sfxHarvest").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_harvest.wav");
            so.FindProperty("sfxPickWateringCan").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_pick_watering_can.wav");
            so.FindProperty("sfxPickPack").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_pick_pack.wav");
            so.FindProperty("sfxCoinsSmall").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_coins_small.ogg");
            so.FindProperty("sfxCoinsBig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_coins_big.ogg");
            so.FindProperty("sfxUpgrade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_upgrade.ogg");
            so.FindProperty("sfxButton").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/button_click.mp3");
            so.FindProperty("sfxCatPurr").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_cat_purr.mp3");
            so.FindProperty("catPurrCooldown").floatValue = 10f;
            so.FindProperty("catPurrVolumeScale").floatValue = 1.35f;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        private static void BuildMuteAudioHUD(Transform canvasTransform, AudioManager audioMgr, AudioConfig audioConfig)
        {
            var oldMute = canvasTransform.Find("Btn_MuteAudio");
            if (oldMute != null) Object.DestroyImmediate(oldMute.gameObject);
            var oldSlider = canvasTransform.Find("VolumeSlider");
            if (oldSlider != null) Object.DestroyImmediate(oldSlider.gameObject);

            var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/UI/tooltip_panel.png");
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/circle_white.png");
            var btnGo = new GameObject("Btn_MuteAudio", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(canvasTransform, false);
            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 1f);
            btnRt.anchorMax = new Vector2(1f, 1f);
            btnRt.pivot = new Vector2(1f, 1f);
            btnRt.anchoredPosition = new Vector2(-264f, -20f);
            btnRt.sizeDelta = new Vector2(124f, 46f);

            var btnImg = btnGo.GetComponent<Image>();
            if (panelSprite != null)
            {
                btnImg.sprite = panelSprite;
                btnImg.type = Image.Type.Sliced;
            }
            btnImg.color = new Color(0.95f, 0.90f, 0.78f, 0.96f);

            var outline = btnGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.42f, 0.28f, 0.16f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);

            var muteBtn = btnGo.GetComponent<Button>();
            muteBtn.targetGraphic = btnImg;

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            var lblRt = lblGo.GetComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;
            var lblTmp = lblGo.GetComponent<TextMeshProUGUI>();
            lblTmp.text = "Звук: Вкл";
            lblTmp.fontSize = 17f;
            lblTmp.fontStyle = FontStyles.Bold;
            lblTmp.alignment = TextAlignmentOptions.Center;
            lblTmp.color = new Color(0.24f, 0.16f, 0.09f, 1f);

            // Ползунок громкости слева от Btn_MuteAudio (в единой бежево-коричневой палитре)
            var sliderGo = new GameObject("VolumeSlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(canvasTransform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(1f, 1f);
            sRt.anchoredPosition = new Vector2(-398f, -31f);
            sRt.sizeDelta = new Vector2(120f, 24f);

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            if (panelSprite != null) { bgImg.sprite = panelSprite; bgImg.type = Image.Type.Sliced; }
            bgImg.color = new Color(0.36f, 0.25f, 0.16f, 0.92f);

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(sliderGo.transform, false);
            var faRt = fillAreaGo.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = new Vector2(4f, 0f);
            faRt.offsetMax = new Vector2(-4f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.86f, 0.71f, 0.36f, 1f);

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(sliderGo.transform, false);
            var haRt = handleAreaGo.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f);
            haRt.offsetMax = new Vector2(-8f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 18f);
            var handleImg = handleGo.GetComponent<Image>();
            if (circleSprite != null) handleImg.sprite = circleSprite;
            handleImg.color = new Color(0.96f, 0.91f, 0.80f, 1f);
            var hOut = handleGo.AddComponent<Outline>();
            hOut.effectColor = new Color(0.36f, 0.24f, 0.14f, 1f);
            hOut.effectDistance = new Vector2(1.5f, -1.5f);

            var volSlider = sliderGo.GetComponent<Slider>();
            volSlider.fillRect = fRt;
            volSlider.handleRect = hRt;
            volSlider.targetGraphic = handleImg;
            volSlider.minValue = 0f;
            volSlider.maxValue = 1f;
            volSlider.value = 1f;

            if (audioMgr != null)
            {
                audioMgr.SetupReferences(audioConfig, muteBtn, btnImg, lblTmp, volSlider);
                EditorUtility.SetDirty(audioMgr);
            }
        }

        private static void BuildSoftlockAdvanceHUD(Transform canvasTransform, PlantDatabase plantDb)
        {
            var oldBtn = canvasTransform.Find("Btn_SeedAdvance");
            if (oldBtn != null) Object.DestroyImmediate(oldBtn.gameObject);
            var oldDebt = canvasTransform.Find("SeedDebtBadge");
            if (oldDebt != null) Object.DestroyImmediate(oldDebt.gameObject);

            var softlockUi = canvasTransform.GetComponent<SoftlockAdvanceUI>();
            if (softlockUi == null)
            {
                softlockUi = canvasTransform.gameObject.AddComponent<SoftlockAdvanceUI>();
            }

            var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Figma/UI/tooltip_panel.png");

            // Кнопка «Аванс (+X)» справа от счётчика монет
            var advGo = new GameObject("Btn_SeedAdvance", typeof(RectTransform), typeof(Image), typeof(Button));
            advGo.transform.SetParent(canvasTransform, false);
            var advRt = advGo.GetComponent<RectTransform>();
            advRt.anchorMin = new Vector2(0f, 1f);
            advRt.anchorMax = new Vector2(0f, 1f);
            advRt.pivot = new Vector2(0f, 1f);
            advRt.anchoredPosition = new Vector2(196f, -20f);
            advRt.sizeDelta = new Vector2(186f, 44f);

            var advImg = advGo.GetComponent<Image>();
            if (panelSprite != null) { advImg.sprite = panelSprite; advImg.type = Image.Type.Sliced; }
            advImg.color = new Color(0.97f, 0.88f, 0.62f, 0.98f);
            var advOut = advGo.AddComponent<Outline>();
            advOut.effectColor = new Color(0.45f, 0.30f, 0.16f, 1f);
            advOut.effectDistance = new Vector2(2f, -2f);

            var advBtn = advGo.GetComponent<Button>();
            advBtn.targetGraphic = advImg;

            var advLbl = CreateCenteredText("Label", advGo.transform, new Vector2(176f, 36f), Vector2.zero, "Аванс (+5)", 17f, FontStyles.Bold, new Color(0.24f, 0.16f, 0.09f, 1f));
            advGo.SetActive(false);

            // Бейдж активного долга «Долг: -N»
            var debtGo = new GameObject("SeedDebtBadge", typeof(RectTransform), typeof(Image));
            debtGo.transform.SetParent(canvasTransform, false);
            var dRt = debtGo.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(0f, 1f);
            dRt.pivot = new Vector2(0f, 1f);
            dRt.anchoredPosition = new Vector2(394f, -20f);
            dRt.sizeDelta = new Vector2(138f, 44f);

            var debtImg = debtGo.GetComponent<Image>();
            if (panelSprite != null) { debtImg.sprite = panelSprite; debtImg.type = Image.Type.Sliced; }
            debtImg.color = new Color(0.95f, 0.87f, 0.83f, 0.95f);
            debtImg.raycastTarget = false;
            var dOut = debtGo.AddComponent<Outline>();
            dOut.effectColor = new Color(0.62f, 0.28f, 0.24f, 1f);
            dOut.effectDistance = new Vector2(2f, -2f);

            var debtLbl = CreateCenteredText("Label", debtGo.transform, new Vector2(128f, 36f), Vector2.zero, "Долг: -2", 16f, FontStyles.Bold, new Color(0.65f, 0.20f, 0.18f, 1f));
            debtGo.SetActive(false);

            softlockUi.SetupReferences(plantDb, advBtn, advLbl, debtGo, debtLbl);
            EditorUtility.SetDirty(softlockUi);
        }

        private static void DestroyIfExists(string name)
        {
            var existing = GameObject.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }
        }
    }
}
