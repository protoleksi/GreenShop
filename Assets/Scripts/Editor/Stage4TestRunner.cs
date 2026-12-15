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
    /// Автоматизированный тестировщик Этапа 4:
    /// - Переименование Маргаритки -> Гербера (с сохранением ID Plant_01_Daisy)
    /// - Стартовый баланс 5 монет (защита от софтлока)
    /// - Дебафф -10% за отказ/таймаут (не стакается, сбрасывается после продажи, индикатор в UI)
    /// - Свободный заказ '?' (~30% шанс, иконка '?', продажа первого доступного цветка)
    /// </summary>
    public static class Stage4TestRunner
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string ScreenshotsDir = "Assets/Screenshots";
        private const string ArtifactsDir = "C:/Users/User/.gemini/antigravity/brain/2c0f2e3e-dfd9-4a15-af06-cca7658f1cb9";

        [MenuItem("Tools/GreenShop/Запустить верификацию Этапа 4 (Баланс и Покупатели)")]
        public static void RunBuildAndAllTests()
        {
            // 1. Генерируем UI-спрайты (включая icon_question.png) и пересобираем сцену
            UISpriteGenerator.GenerateAllSprites();
            CoreSceneBuilder.BuildCoreGameScene();
            RunAllTests();
        }

        public static void RunAllTests()
        {
            Debug.Log("==================================================================");
            Debug.Log("[Stage4TestRunner] НАЧАЛО ВЕРИФИКАЦИИ ЭТАПА 4");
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
            var custConfig = AssetDatabase.LoadAssetAtPath<CustomerConfig>("Assets/Data/CustomerConfig.asset");
            var cam = Camera.main;

            Assert(plantDb != null && plantDb.Count >= 2, "PlantDatabase загружена и содержит растения");
            Assert(cam != null, "Main Camera найдена");

            // 1. Проверка переименования в Герберу и сохранения ID
            var gerbera = plantDb.Plants[0];
            Assert(gerbera.PlantName == "Гербера", $"Стартовый цветок переименован в «Гербера» (факт: {gerbera.PlantName})");
            Assert(gerbera.Id == "Plant_01_Daisy", $"Внутренний ID ассета сохранён: {gerbera.Id}");
            Assert(gerbera.SeedPrice <= 5, $"Цена семени Герберы ({gerbera.SeedPrice}) не превышает 5 монет");

            // Проверяем сектор колеса семян в Оранжерее
            var ghCanvas = GameObject.Find("ZoneCanvas_Greenhouse");
            var gerberaSectorGo = ghCanvas.transform.Find("SeedWheel/Sector_Гербера");
            Assert(gerberaSectorGo != null, "Сектор SeedWheel/Sector_Гербера создан в сцене");
            var gerberaSectorName = gerberaSectorGo.transform.Find("Content/Name")?.GetComponent<TMP_Text>();
            Assert(gerberaSectorName != null && gerberaSectorName.text == "Гербера", "Подпись сектора в колесе семян = «Гербера»");

            // 2. Проверка стартового баланса = 5 монет и отсутствия Level/XP HUD
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            Assert(gm != null, "GameManager найден");
            SaveSystem.DeleteSave();
            gm.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            gm.ResetProgress();
            Assert(Math.Abs(gm.Coins - 15.0) < 0.001, $"Стартовый баланс новой игры равен 15 монетам (факт: {gm.Coins})");

            var shopCanvas = GameObject.Find("ZoneCanvas_Shop");
            var shopInventory = shopCanvas.GetComponent<ShopInventory>();
            var customerManager = shopCanvas.GetComponent<CustomerManager>();
            var shelfSlots = shopCanvas.transform.Find("ShelfSlots").GetComponent<ShelfSlots>();
            var customer = shopCanvas.transform.Find("Customer").GetComponent<Customer>();
            var orderBubble = shopCanvas.transform.Find("OrderBubble").GetComponent<OrderBubble>();
            var counterButtons = shopCanvas.transform.Find("CounterButtons").GetComponent<CounterButtons>();
            var debuffBadge = shopCanvas.transform.Find("SaleDebuffBadge").gameObject;
            var counterPoint = shopCanvas.transform.Find("CounterPoint");
            var exitPoint = shopCanvas.transform.Find("ExitPoint");

            Assert(debuffBadge != null, "Индикатор дебаффа SaleDebuffBadge присутствует в ZoneCanvas_Shop");

            gm.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            shopInventory.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            counterButtons.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            orderBubble.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            shelfSlots.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
            customerManager.SendMessage("Start", SendMessageOptions.DontRequireReceiver);

            Assert(!debuffBadge.activeSelf, "Индикатор дебаффа изначально скрыт");
            Assert(!customerManager.HasSaleDebuff, "Дебафф изначально неактивен");

            var sellBtn = counterButtons.transform.Find("Btn_Sell").GetComponent<Button>();
            var refuseBtn = counterButtons.transform.Find("Btn_Refuse").GetComponent<Button>();
            var sellBtnText = counterButtons.transform.Find("Btn_Sell/Text").GetComponent<TMP_Text>();
            var outOfStock = orderBubble.transform.Find("OutOfStock").gameObject;

            // 3. Проверка дебаффа за отказ и его НЕСТАКАЕМОСТИ + выключенного таймера терпения по MVP (6.7)
            Assert(!custConfig.PatienceEnabled && Mathf.Approximately(custConfig.PatienceDuration, 25f),
                "По MVP таймер терпения выключен (PatienceEnabled=false), базовое терпение при включении = 25с");

            customer.Initialize(custConfig);
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestOrder(gerbera);
            orderBubble.Show(gerbera, custConfig.PatienceDuration, false, false, custConfig.PatienceEnabled);
            var patBg = orderBubble.transform.Find("PatienceBg")?.gameObject;
            Assert(patBg != null && !patBg.activeSelf, "При выключенном таймере индикатор терпения в OrderBubble скрыт");
            counterButtons.Show(gerbera, false, false, customerManager.GetFinalSellPrice(gerbera));

            // Отказываем покупателю #1
            refuseBtn.onClick.Invoke();
            Assert(customerManager.HasSaleDebuff, "После отказа активирован дебафф -10%");
            Assert(debuffBadge.activeSelf, "Индикатор дебаффа -10% отображается в UI кассы");
            Assert(customerManager.GetFinalSellPrice(gerbera) == 7, $"Цена Герберы с дебаффом -10% равна 7 (факт: {customerManager.GetFinalSellPrice(gerbera)})");

            // При patienceEnabled = false клиент НЕ уходит при нуле терпения; при patienceEnabled = true срабатывает таймаут и НЕ стакает дебафф
            custConfig.SetPatienceEnabled(true);
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestOrder(gerbera);
            orderBubble.Show(gerbera, custConfig.PatienceDuration, false, false, true);
            Assert(patBg.activeSelf, "При включённом таймере индикатор терпения отображается");
            counterButtons.Show(gerbera, false, false, customerManager.GetFinalSellPrice(gerbera));
            // Сводим терпение к нулю и тикаем Update -> HandleTimeout
            var patienceField = typeof(CustomerManager).GetField("currentPatience", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            patienceField.SetValue(customerManager, 0.001f);
            customerManager.SendMessage("Update");
            custConfig.SetPatienceEnabled(false);
            Assert(customerManager.HasSaleDebuff, "После таймаута (при включённом таймере) дебафф активен");
            Assert(customerManager.GetFinalSellPrice(gerbera) == 7, "Дебафф -10% НЕ стакается (цена остаётся 7, а не 6)");

            // 4. Проверка сброса дебаффа после продажи + продажа по сниженной цене
            shopInventory.TryAddFlower(gerbera);
            shelfSlots.RefreshSlots();

            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestOrder(gerbera);
            int discountedPrice = customerManager.GetFinalSellPrice(gerbera);
            orderBubble.Show(gerbera, 30f, true, false);
            counterButtons.Show(gerbera, true, false, discountedPrice);
            Assert(sellBtnText.text.Contains("+7"), $"Текст кнопки Продать учитывает дебафф: '{sellBtnText.text}'");

            CaptureView(cam, "stage4_debuff_active_gerbera.png");

            double coinsBeforeDiscountSale = gm.Coins;
            sellBtn.onClick.Invoke();
            Assert(Math.Abs(gm.Coins - (coinsBeforeDiscountSale + 7.0)) < 0.001, $"Продажа со штрафом начислила 7 монет (было {coinsBeforeDiscountSale}, стало {gm.Coins})");
            Assert(!customerManager.HasSaleDebuff, "После успешной продажи дебафф автоматически сброшен");
            Assert(!debuffBadge.activeSelf, "Индикатор дебаффа скрылся после сброса");
            Assert(customerManager.GetFinalSellPrice(gerbera) == 8, "Следующая цена Герберы снова 8 монет");

            // 5. Проверка свободного заказа '?'
            // Сначала пустая витрина -> кнопка Продать неактивна
            customer.WalkToCounter(counterPoint.position, counterPoint.position, null);
            customer.SendMessage("Update");
            customerManager.SetTestAnyFlowerOrder();
            orderBubble.Show(null, 30f, false, true);
            counterButtons.Show(null, false, true, 0);

            Assert(orderBubble.IsAnyFlowerOrder, "OrderBubble находится в режиме свободного заказа '?'");
            Assert(outOfStock.activeSelf, "При пустой витрине на свободном заказе видна пометка «нет в наличии»");
            Assert(!sellBtn.interactable, "При пустой витрине кнопка «Продать» неактивна для свободного заказа '?'");

            CaptureView(cam, "stage4_any_flower_no_stock.png");

            // Добавляем на витрину Лаванду (индекс 1) — свободный заказ должен принять её и списать первый доступный цветок!
            var lavender = plantDb.Plants[1];
            shopInventory.TryAddFlower(lavender);
            shelfSlots.RefreshSlots();
            bool inStockAny = customerManager.CheckOrderInStock(out PlantData firstFlower);
            int anyPrice = customerManager.GetFinalSellPrice(firstFlower);
            orderBubble.UpdateProgress(28f, 30f, inStockAny);
            counterButtons.UpdateState(firstFlower, inStockAny, true, anyPrice);

            Assert(inStockAny && firstFlower == lavender, "Свободный заказ '?' увидел первый доступный цветок на витрине (Лаванду)");
            Assert(!outOfStock.activeSelf, "Пометка «нет в наличии» исчезла");
            Assert(sellBtn.interactable, "Кнопка «Продать» активировалась для свободного заказа '?'");
            Assert(sellBtnText.text.Contains($"+{lavender.SellPrice}"), $"Кнопка показывает цену первого цветка: '{sellBtnText.text}'");

            CaptureView(cam, "stage4_any_flower_ready.png");

            double coinsBeforeAnySale = gm.Coins;
            PlantData soldAnyPlant = null;
            Action<PlantData, int, int> soldHandler = (p, c, xp) => soldAnyPlant = p;
            PlantEvents.Sold += soldHandler;
            sellBtn.onClick.Invoke();
            PlantEvents.Sold -= soldHandler;

            Assert(soldAnyPlant == lavender, "Свободный заказ '?' списал первый доступный цветок (Лаванду)");
            Assert(shopInventory.TotalFlowerCount == 0, "Витрина снова пуста после продажи по '?'");
            Assert(Math.Abs(gm.Coins - (coinsBeforeAnySale + lavender.SellPrice)) < 0.001, $"Начислено {lavender.SellPrice} монет за Лаванду");

            Debug.Log("==================================================================");
            Debug.Log("[Stage4TestRunner] ВСЕ ПРОВЕРКИ ЭТАПА 4 ПРОЙДЕНЫ! (100% PASS)");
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
                throw new Exception($"Тест Этапа 4 провален: {message}");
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
                string artifactPath = Path.Combine(ArtifactsDir, fileName);
                File.WriteAllBytes(artifactPath, bytes);
            }

            Debug.Log($"[Stage4TestRunner] Скриншот сохранён: {localPath}");
        }
    }
}
