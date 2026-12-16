using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Система покупателей в Торговом зале (Зона 0).
    /// Управляет жизненным циклом одного покупателя у прилавка:
    /// спавн у двери, подход к кассе, ожидание заказа с таймером терпения,
    /// продажа / отказ / таймаут и уход через дверь.
    /// Работает непрерывно вне зависимости от текущей зоны камеры.
    /// </summary>
    public class CustomerManager : MonoBehaviour
    {
        public static CustomerManager Instance { get; private set; }

        [Header("Конфигурация")]
        [SerializeField] private CustomerConfig config;

        [Header("База растений и разблокированные заказы")]
        [SerializeField] private PlantDatabase plantDatabase;
        [SerializeField] private List<PlantData> unlockedOrders = new List<PlantData>();

        [Header("Компоненты покупателя и прилавка")]
        [SerializeField] private Customer customer;
        [SerializeField] private OrderBubble orderBubble;
        [SerializeField] private CounterButtons counterButtons;
        [SerializeField] private GameObject debuffIndicator;
        [SerializeField] private TMPro.TMP_Text debuffIndicatorText;

        [Header("Правила заказов и штрафов (Этап 4)")]
        [SerializeField, Range(0f, 1f)] private float anyFlowerOrderChance = 0.30f;
        [SerializeField, Range(0f, 0.9f)] private float refusalDebuffPercent = 0.10f;

        [Header("Авто-продавец (Этап 6 — Найм Продавца)")]
        [SerializeField, Min(1f)] private float autoSellInterval = 10f;
        [SerializeField] private GameObject autoSellerRoot;
        [SerializeField] private UnityEngine.UI.Image autoSellerFill;
        [SerializeField] private TMPro.TMP_Text autoSellerLabel;

        [Header("Точки перемещения")]
        [SerializeField] private Transform doorPoint;
        [SerializeField] private Transform counterPoint;
        [SerializeField] private Transform exitPoint;

        [Header("Статистика")]
        [SerializeField] private int totalServedCount = 0;
        [SerializeField] private int totalXp = 0;

        // Палитра приятных силуэтных оттенков одежды покупателей
        private readonly Color[] customerColors = new Color[]
        {
            new Color(0.35f, 0.55f, 0.75f, 1f), // Синий
            new Color(0.80f, 0.52f, 0.42f, 1f), // Терракотовый
            new Color(0.48f, 0.65f, 0.45f, 1f), // Шалфейный
            new Color(0.72f, 0.55f, 0.70f, 1f), // Лавандовый
            new Color(0.85f, 0.68f, 0.40f, 1f)  // Охристый
        };

        private PlantData currentOrder;
        private bool isAnyFlowerOrder = false;
        private bool hasSaleDebuff = false;
        private bool hasAutoSeller = false;
        private float autoSellTimer = 0f;
        private float currentPatience = 0f;
        private bool isCustomerActive = false;
        private Coroutine customerRoutine;

        public static event Action<int, int> XpChanged; // (delta, total)
        public event Action<bool> SaleDebuffChanged;

        public int TotalServedCount => totalServedCount;
        public int TotalXp => totalXp;
        public bool IsCustomerActive => isCustomerActive;
        public PlantData CurrentOrder => currentOrder;
        public bool IsAnyFlowerOrder => isAnyFlowerOrder;
        public bool HasSaleDebuff => hasSaleDebuff;
        public bool HasAutoSeller => hasAutoSeller;
        public float AutoSellProgress01 => autoSellInterval > 0f ? Mathf.Clamp01(autoSellTimer / autoSellInterval) : 0f;
        public CustomerConfig Config => config;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            InitializeOrders();

            if (customer != null && config != null)
            {
                customer.Initialize(config);
            }

            if (counterButtons != null)
            {
                counterButtons.SellClicked += HandleSellClicked;
                counterButtons.RefuseClicked += HandleRefuseClicked;
            }

            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged += OnInventoryChanged;
            }

            UpdateDebuffUI();
            if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("auto_seller"))
            {
                hasAutoSeller = true;
            }
            UpdateAutoSellerUI();

            // Запускаем непрерывный цикл покупателей
            if (Application.isPlaying)
            {
                customerRoutine = StartCoroutine(CustomerLifecycleRoutine());
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (counterButtons != null)
            {
                counterButtons.SellClicked -= HandleSellClicked;
                counterButtons.RefuseClicked -= HandleRefuseClicked;
            }

            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged -= OnInventoryChanged;
            }

            if (customerRoutine != null)
            {
                StopCoroutine(customerRoutine);
            }
        }

        private void InitializeOrders()
        {
            unlockedOrders.Clear();
            if (plantDatabase != null && plantDatabase.Count > 0)
            {
                // Стартово открыта только Маргаритка (первое растение)
                unlockedOrders.Add(plantDatabase.Plants[0]);

                // Проверяем, не куплена ли уже Лаванда в UpgradeManager
                if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("seed_lavender"))
                {
                    if (plantDatabase.Count > 1)
                    {
                        unlockedOrders.Add(plantDatabase.Plants[1]);
                    }
                }

                // Проверяем, не куплен ли уже Подсолнух в UpgradeManager
                if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("seed_sunflower"))
                {
                    if (plantDatabase.Count > 2)
                    {
                        unlockedOrders.Add(plantDatabase.Plants[2]);
                    }
                }
            }
        }

        private void Update()
        {
            // Обработка ожидания у прилавка
            bool customerWaiting = isCustomerActive && customer != null && customer.IsAtCounter && (currentOrder != null || isAnyFlowerOrder);
            if (customerWaiting)
            {
                bool patienceEnabled = config != null && config.PatienceEnabled;
                float patienceDuration = config != null ? config.PatienceDuration : 25f;
                if (patienceEnabled)
                {
                    currentPatience -= Time.deltaTime;
                }

                bool inStock = CheckOrderInStock(out PlantData previewPlant, out int previewInstancePrice);

                if (orderBubble != null)
                {
                    orderBubble.UpdateProgress(currentPatience, patienceDuration, inStock);
                }

                if (counterButtons != null)
                {
                    int finalPrice = previewPlant != null ? GetFinalSellPrice(previewPlant, previewInstancePrice) : 0;
                    counterButtons.UpdateState(previewPlant, inStock, isAnyFlowerOrder, finalPrice);
                }

                if (hasAutoSeller)
                {
                    TickAutoSeller(inStock);
                }

                if (patienceEnabled && isCustomerActive && currentPatience <= 0f)
                {
                    HandleTimeout();
                }
            }
            else if (hasAutoSeller)
            {
                ResetAutoSellerTimer();
            }
        }

        private void TickAutoSeller(bool inStock)
        {
            if (!inStock)
            {
                ResetAutoSellerTimer();
                return;
            }

            autoSellTimer += Time.deltaTime;
            UpdateAutoSellerUI();

            if (autoSellTimer >= autoSellInterval)
            {
                autoSellTimer = 0f;
                UpdateAutoSellerUI();
                HandleSellClicked();
            }
        }

        private void ResetAutoSellerTimer()
        {
            if (autoSellTimer > 0f)
            {
                autoSellTimer = 0f;
            }
            UpdateAutoSellerUI();
        }

        private IEnumerator CustomerLifecycleRoutine()
        {
            // Задержка перед появлением первого покупателя (по умолчанию 8с)
            float initialDelay = config != null ? config.FirstCustomerDelay : 8f;
            yield return new WaitForSeconds(initialDelay);

            while (true)
            {
                int waveSize = config != null ? config.WaveSize : 3;
                float intraDelay = config != null ? config.IntraWaveDelay : 0f;

                for (int i = 0; i < waveSize; i++)
                {
                    SpawnAndWalkCustomer();

                    // Ждем, пока покупатель не обслужен или не ушел
                    while (isCustomerActive)
                    {
                        yield return null;
                    }

                    // Пауза внутри волны (по умолчанию 0 — следующий идёт сразу после ухода предыдущего)
                    if (i < waveSize - 1 && intraDelay > 0f)
                    {
                        yield return new WaitForSeconds(intraDelay);
                    }
                }

                // Перерыв после завершения группы покупателей (ускоряется улучшением fast_customers)
                float cooldown = config != null ? config.WaveCooldown : 13.3f;
                if (cooldown > 0f)
                {
                    yield return new WaitForSeconds(cooldown);
                }
            }
        }

        private void SpawnAndWalkCustomer()
        {
            if (unlockedOrders.Count == 0 || customer == null) return;

            isCustomerActive = true;
            // 30% шанс на свободный заказ «?» (любой цветок), 70% на конкретный открытый сорт
            isAnyFlowerOrder = UnityEngine.Random.value < anyFlowerOrderChance;
            currentOrder = isAnyFlowerOrder
                ? null
                : unlockedOrders[UnityEngine.Random.Range(0, unlockedOrders.Count)];
            currentPatience = config != null ? config.PatienceDuration : 25f;

            // Выбираем цвет силуэта
            Color col = customerColors[UnityEngine.Random.Range(0, customerColors.Length)];
            customer.SetVisualColor(col);

            Vector3 spawnPos = doorPoint != null ? doorPoint.position : (config != null ? config.DoorPoint : new Vector3(8.4f, -3.4f, 0f));
            Vector3 targetPos = counterPoint != null ? counterPoint.position : (config != null ? config.CounterPoint : new Vector3(3.7f, -3.4f, 0f));

            customer.WalkToCounter(spawnPos, targetPos, OnCustomerArrivedAtCounter);
        }

        private void OnCustomerArrivedAtCounter()
        {
            if (!isCustomerActive || (currentOrder == null && !isAnyFlowerOrder)) return;

            bool inStock = CheckOrderInStock(out PlantData previewPlant, out int previewInstancePrice);
            bool patienceEnabled = config != null && config.PatienceEnabled;
            float patience = config != null ? config.PatienceDuration : 25f;

            if (orderBubble != null)
            {
                orderBubble.Show(currentOrder, patience, inStock, isAnyFlowerOrder, patienceEnabled);
            }

            if (counterButtons != null)
            {
                int finalPrice = previewPlant != null ? GetFinalSellPrice(previewPlant, previewInstancePrice) : 0;
                counterButtons.Show(previewPlant, inStock, isAnyFlowerOrder, finalPrice);
            }
        }

        private void OnInventoryChanged()
        {
            if (isCustomerActive && customer != null && customer.IsAtCounter && (currentOrder != null || isAnyFlowerOrder))
            {
                bool inStock = CheckOrderInStock(out PlantData previewPlant, out int previewInstancePrice);
                if (orderBubble != null)
                {
                    float patience = config != null ? config.PatienceDuration : 30f;
                    orderBubble.UpdateProgress(currentPatience, patience, inStock);
                }
                if (counterButtons != null)
                {
                    int finalPrice = previewPlant != null ? GetFinalSellPrice(previewPlant, previewInstancePrice) : 0;
                    counterButtons.UpdateState(previewPlant, inStock, isAnyFlowerOrder, finalPrice);
                }
            }
        }

        private void HandleSellClicked()
        {
            if (!isCustomerActive || (currentOrder == null && !isAnyFlowerOrder)) return;

            PlantData soldPlant = null;
            int instanceSellPrice = 0;
            if (isAnyFlowerOrder)
            {
                if (ShopInventory.Instance == null || !ShopInventory.Instance.TryConsumeFirstAvailableFlower(plantDatabase, out soldPlant, out instanceSellPrice))
                {
                    return;
                }
            }
            else
            {
                if (currentOrder == null || ShopInventory.Instance == null || !ShopInventory.Instance.TryConsumeFlower(currentOrder, out instanceSellPrice))
                {
                    return;
                }
                soldPlant = currentOrder;
            }

            // Награда за продажу: calculatedSellPrice (синергии клетки) × Крафтовая упаковка × дебафф -10%
            int coinsEarned = GetFinalSellPrice(soldPlant, instanceSellPrice);
            int xpEarned = soldPlant != null ? soldPlant.XpReward : 0;

            if (hasSaleDebuff)
            {
                SetSaleDebuff(false);
            }

            int repay = 0;
            if (GameManager.Instance != null)
            {
                repay = GameManager.Instance.RepaySeedDebtOnSale(coinsEarned, GetMinUnlockedSeedCost());
            }
            int netEarned = Mathf.Max(0, coinsEarned - repay);

            totalServedCount++;
            totalXp += xpEarned;
            XpChanged?.Invoke(xpEarned, totalXp);

            // Всплывающий текст над покупателем (+N или +net (-repay долг))
            Vector3 textPos = customer != null ? customer.transform.position + Vector3.up * 2f : Vector3.zero;
            string rewardText = repay > 0 ? $"+{netEarned} (-{repay} долг)" : $"+{coinsEarned} м.";
            ShowFloatingReward(rewardText, textPos);

            // Глобальное событие продажи
            PlantEvents.TriggerSold(soldPlant, netEarned, xpEarned);

            // Покупатель доволен и уходит
            EndOrderAndLeave(true);
        }

        private void HandleRefuseClicked()
        {
            if (!isCustomerActive) return;
            // Отказ покупателю: вешаем дебафф -10% на следующую продажу (не стакается)
            SetSaleDebuff(true);
            EndOrderAndLeave(false);
        }

        private void HandleTimeout()
        {
            if (!isCustomerActive) return;
            // Таймаут терпения: покупатель уходит, вешаем дебафф -10% на следующую продажу (не стакается)
            SetSaleDebuff(true);
            EndOrderAndLeave(false);
        }

        private void EndOrderAndLeave(bool happy)
        {
            if (orderBubble != null) orderBubble.Hide();
            if (counterButtons != null) counterButtons.Hide();

            currentOrder = null;
            isAnyFlowerOrder = false;

            Vector3 exitPos = exitPoint != null ? exitPoint.position : (config != null ? config.ExitPoint : new Vector3(8.4f, -3.4f, 0f));

            if (customer != null)
            {
                customer.Leave(exitPos, happy, () =>
                {
                    customer.gameObject.SetActive(false);
                    isCustomerActive = false;
                });
            }
            else
            {
                isCustomerActive = false;
            }
        }

        private void ShowFloatingReward(string text, Vector3 worldPos)
        {
            if (FloatingTextSpawner.Instance != null && Camera.main != null)
            {
                Vector2 screenPoint = Camera.main.WorldToScreenPoint(worldPos);
                FloatingTextSpawner.Instance.Spawn(screenPoint, text, new Color(1f, 0.85f, 0.2f, 1f));
            }
        }

        /// <summary>Добавить растение в список доступных для заказа (вызывается при покупке улучшения семян).</summary>
        public void AddPossibleOrder(PlantData plant)
        {
            if (plant != null && !unlockedOrders.Contains(plant))
            {
                unlockedOrders.Add(plant);
                Debug.Log($"[CustomerManager] Сорт «{plant.PlantName}» добавлен в список заказов покупателей.");
            }
        }

        /// <summary>Улучшение «Приток покупателей» ускоряет появление в 2 раза (множитель 0.5).</summary>
        public void ApplyFastCustomersUpgrade(float multiplier = 0.5f)
        {
            if (config != null)
            {
                config.SetSpawnIntervalMultiplier(multiplier);
                Debug.Log($"[CustomerManager] Улучшение «Приток покупателей» применено! Новый интервал: {config.SpawnInterval} с.");
            }
        }

        // Для обратной совместимости
        public void SetCustomerDelay(float delay)
        {
            if (config != null)
            {
                float baseInterval = config.BaseSpawnInterval;
                if (baseInterval > 0f)
                {
                    config.SetSpawnIntervalMultiplier(delay / baseInterval);
                }
            }
        }

        /// <summary>Минимальная цена семени среди открытых сортов (для расчёта безопасного удержания долга).</summary>
        public int GetMinUnlockedSeedCost()
        {
            int minCost = int.MaxValue;
            if (unlockedOrders != null)
            {
                for (int i = 0; i < unlockedOrders.Count; i++)
                {
                    if (unlockedOrders[i] != null && unlockedOrders[i].SeedPrice < minCost)
                    {
                        minCost = unlockedOrders[i].SeedPrice;
                    }
                }
            }
            if (minCost == int.MaxValue && plantDatabase != null && plantDatabase.Count > 0 && plantDatabase.Plants[0] != null)
            {
                minCost = plantDatabase.Plants[0].SeedPrice;
            }
            return minCost == int.MaxValue ? 5 : Mathf.Max(1, minCost);
        }

        public bool CheckOrderInStock(out PlantData plantToSell)
        {
            return CheckOrderInStock(out plantToSell, out _);
        }

        public bool CheckOrderInStock(out PlantData plantToSell, out int instanceSellPrice)
        {
            instanceSellPrice = 0;
            if (ShopInventory.Instance == null)
            {
                plantToSell = null;
                return false;
            }

            if (isAnyFlowerOrder)
            {
                ShopFlowerItem best = ShopInventory.Instance.GetBestAnyFlowerItem(plantDatabase);
                if (best == null)
                {
                    plantToSell = null;
                    return false;
                }

                plantToSell = plantDatabase != null ? plantDatabase.GetById(best.plantId) : null;
                instanceSellPrice = best.calculatedSellPrice;
                return plantToSell != null;
            }

            plantToSell = currentOrder;
            if (currentOrder != null && ShopInventory.Instance.HasFlower(currentOrder))
            {
                instanceSellPrice = ShopInventory.Instance.GetNextFlowerSellPrice(currentOrder);
                return true;
            }
            return false;
        }

        public int GetFinalSellPrice(PlantData plant, int instanceSellPrice = -1)
        {
            if (plant == null) return 0;
            int basePrice = instanceSellPrice > 0 ? instanceSellPrice : plant.SellPrice;
            float packagingMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetSellPriceMultiplier() : 1f;
            float debuffMultiplier = hasSaleDebuff ? (1f - refusalDebuffPercent) : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * packagingMultiplier * debuffMultiplier));
        }

        public void SetSaleDebuff(bool active)
        {
            hasSaleDebuff = active;
            UpdateDebuffUI();
            SaleDebuffChanged?.Invoke(hasSaleDebuff);
            RefreshCurrentOrderPrices();
        }

        public void RefreshCurrentOrderPrices()
        {
            if (isCustomerActive && customer != null && customer.IsAtCounter && counterButtons != null)
            {
                bool inStock = CheckOrderInStock(out PlantData previewPlant, out int previewInstancePrice);
                int finalPrice = previewPlant != null ? GetFinalSellPrice(previewPlant, previewInstancePrice) : 0;
                counterButtons.UpdateState(previewPlant, inStock, isAnyFlowerOrder, finalPrice);
            }
        }

        public void EnableAutoSeller()
        {
            hasAutoSeller = true;
            autoSellTimer = 0f;
            UpdateAutoSellerUI();
            Debug.Log("[CustomerManager] Найм Продавца активирован (авто-продажа каждые 10с).");
        }

        private void UpdateAutoSellerUI()
        {
            if (autoSellerRoot != null)
            {
                autoSellerRoot.SetActive(hasAutoSeller);
            }

            if (!hasAutoSeller) return;

            float progress = AutoSellProgress01;
            if (autoSellerFill != null)
            {
                autoSellerFill.fillAmount = progress;
            }

            if (autoSellerLabel != null)
            {
                bool canSellNow = isCustomerActive && customer != null && customer.IsAtCounter &&
                                  (currentOrder != null || isAnyFlowerOrder) && CheckOrderInStock(out _, out _);
                if (canSellNow)
                {
                    int remSec = Mathf.Max(1, Mathf.CeilToInt(autoSellInterval - autoSellTimer));
                    autoSellerLabel.text = $"Продавец: {remSec}с";
                }
                else
                {
                    autoSellerLabel.text = "Продавец: готов";
                }
            }
        }

        private void UpdateDebuffUI()
        {
            if (debuffIndicator != null)
            {
                debuffIndicator.SetActive(hasSaleDebuff);
            }

            if (debuffIndicatorText != null && hasSaleDebuff)
            {
                int percent = Mathf.RoundToInt(refusalDebuffPercent * 100f);
                debuffIndicatorText.text = $"-{percent}% к след. продаже";
            }
        }

        public void TryServeCurrentCustomer()
        {
            HandleSellClicked();
        }

        public void SetTestOrder(PlantData plant)
        {
            isCustomerActive = true;
            isAnyFlowerOrder = false;
            currentOrder = plant;
            currentPatience = config != null ? config.PatienceDuration : 25f;
        }

        public void SetTestAnyFlowerOrder()
        {
            isCustomerActive = true;
            isAnyFlowerOrder = true;
            currentOrder = null;
            currentPatience = config != null ? config.PatienceDuration : 25f;
        }

        public void ApplySaveData(SaveData data)
        {
            if (data == null) return;
            InitializeOrders();
            SetSaleDebuff(data.hasSaleDebuff);
            totalServedCount = Mathf.Max(0, data.totalSoldFlowers);
            if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("auto_seller"))
            {
                hasAutoSeller = true;
            }
            UpdateAutoSellerUI();
        }

        public void SetupReferences(CustomerConfig cfg, Customer cust, OrderBubble bubble, CounterButtons buttons,
            Transform door, Transform counter, Transform exit, PlantDatabase db,
            GameObject debuffBadge = null, TMPro.TMP_Text debuffText = null,
            GameObject autoSellerObj = null, UnityEngine.UI.Image autoSellerBar = null, TMPro.TMP_Text autoSellerTxt = null)
        {
            config = cfg;
            customer = cust;
            orderBubble = bubble;
            counterButtons = buttons;
            doorPoint = door;
            counterPoint = counter;
            exitPoint = exit;
            plantDatabase = db;
            debuffIndicator = debuffBadge;
            debuffIndicatorText = debuffText;
            autoSellerRoot = autoSellerObj;
            autoSellerFill = autoSellerBar;
            autoSellerLabel = autoSellerTxt;
            UpdateDebuffUI();
            UpdateAutoSellerUI();
        }
    }
}
