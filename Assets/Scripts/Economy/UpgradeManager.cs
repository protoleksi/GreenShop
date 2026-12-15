using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    [Serializable]
    public class UpgradeItem
    {
        public string id;
        public string title;
        [TextArea] public string description;
        public int cost;
        public int[] levelCosts;
        public string category; // "Рост", "Торговля", "Уют"
        public int currentLevel;
        public bool isPurchased;

        public int MaxLevel => (levelCosts != null && levelCosts.Length > 0) ? levelCosts.Length : 1;
        public bool IsMaxed => currentLevel >= MaxLevel || isPurchased;

        public int GetCurrentCost()
        {
            if (levelCosts != null && levelCosts.Length > 0)
            {
                int idx = Mathf.Clamp(currentLevel, 0, levelCosts.Length - 1);
                return levelCosts[idx];
            }
            return cost;
        }

        // UI references
        [HideInInspector] public Button buyButton;
        [HideInInspector] public TMP_Text costLabel;
        [HideInInspector] public Image cardBackground;
    }

    /// <summary>
    /// Дерево улучшений (Зона 2).
    /// Позволяет тратить монеты на открытие новых грядок, сортов цветов, удобрений, витрины и продавца.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        [Header("База растений")]
        [SerializeField] private PlantDatabase plantDatabase;

        [Header("UI Контейнер")]
        [SerializeField] private Transform upgradesContainer;
        [SerializeField] private TMP_Text statusHintLabel;

        [Header("Список доступных улучшений (Этап 6)")]
        [SerializeField]
        private List<UpgradeItem> upgrades = new List<UpgradeItem>
        {
            new UpgradeItem
            {
                id = "new_bed",
                title = "Новая грядка",
                description = "Открывает следующую грядку в оранжерее (спиралью от центра).",
                cost = 20,
                levelCosts = new int[] { 20, 65, 180, 420, 950, 2100, 4500 },
                category = "Рост"
            },
            new UpgradeItem
            {
                id = "seed_lavender",
                title = "Селекция I (Лаванда)",
                description = "Разблокирует посадку Лаванды и заказы покупателей.",
                cost = 40,
                category = "Рост"
            },
            new UpgradeItem
            {
                id = "seed_sunflower",
                title = "Селекция II (Подсолнух)",
                description = "Разблокирует посадку Подсолнуха и заказы покупателей.",
                cost = 180,
                category = "Рост"
            },
            new UpgradeItem
            {
                id = "fertilizer_boost",
                title = "Улучшение удобрений",
                description = "Повышает срез времени от удобрения: 25% -> 35%.",
                cost = 150,
                levelCosts = new int[] { 150, 600 },
                category = "Рост"
            },
            new UpgradeItem
            {
                id = "drip_irrigation",
                title = "Капельный полив",
                description = "Автополив: растения не встают на паузу при запросе воды.",
                cost = 300,
                category = "Рост"
            },
            new UpgradeItem
            {
                id = "fast_customers",
                title = "Приток покупателей",
                description = "Покупатели приходят к прилавку в 2 раза быстрее.",
                cost = 60,
                category = "Торговля"
            },
            new UpgradeItem
            {
                id = "craft_packaging",
                title = "Крафтовая упаковка",
                description = "Увеличивает цену продажи всех цветов на +10%.",
                cost = 80,
                category = "Торговля"
            },
            new UpgradeItem
            {
                id = "extra_shelves",
                title = "Дополнительные полки",
                description = "Расширяет вместимость витрины: 6 -> 9 -> 12 слотов.",
                cost = 60,
                levelCosts = new int[] { 60, 280 },
                category = "Торговля"
            },
            new UpgradeItem
            {
                id = "auto_seller",
                title = "Найм Продавца",
                description = "Продавец автоматически продаёт подходящий цветок раз в 10 секунд.",
                cost = 450,
                category = "Торговля"
            }
        };

        private readonly HashSet<string> purchasedSet = new HashSet<string>();

        public event Action<UpgradeItem> UpgradePurchased;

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
            if (upgradesContainer != null)
            {
                BuildUI();
            }
            UpdateHint("Выберите улучшение для прокачки лавки. Прогресс моментально применяется к оранжерее и магазину.");
        }

        public IReadOnlyList<UpgradeItem> Upgrades => upgrades;
        public UpgradeItem GetUpgrade(string id) => upgrades.Find(u => u.id == id);
        public bool IsPurchased(string id) => purchasedSet.Contains(id);
        public int GetUpgradeLevel(string id)
        {
            var item = GetUpgrade(id);
            return item != null ? item.currentLevel : (IsPurchased(id) ? 1 : 0);
        }
        public float GetSellPriceMultiplier() => IsPurchased("craft_packaging") ? 1.10f : 1.0f;
        public bool HasAutoWatering() => IsPurchased("drip_irrigation");
        public float GetFertilizerCutBonus()
        {
            int level = GetUpgradeLevel("fertilizer_boost");
            if (level >= 2) return 0.20f; // итого 15% + 20% = 35%
            if (level == 1) return 0.10f; // итого 15% + 10% = 25%
            return 0f;
        }

        public bool TryBuyUpgrade(string id)
        {
            var item = upgrades.Find(u => u.id == id);
            if (item == null || item.IsMaxed) return false;

            int currentCost = item.GetCurrentCost();
            if (GameManager.Instance == null || !GameManager.Instance.TrySpendCoins(currentCost))
            {
                UpdateHint($"<color=#f87171>Недостаточно монет для покупки «{item.title}» (нужно {currentCost} монет)!</color>");
                return false;
            }

            item.currentLevel++;
            if (item.currentLevel >= item.MaxLevel)
            {
                item.isPurchased = true;
                purchasedSet.Add(item.id);
            }

            ApplyUpgradeEffect(item, item.currentLevel);
            RefreshUI();

            UpdateHint($"<color=#4ade80>Улучшение «{item.title}» (Ур. {item.currentLevel}/{item.MaxLevel}) приобретено!</color>");
            UpgradePurchased?.Invoke(item);
            return true;
        }

        private void ApplyUpgradeEffect(UpgradeItem item, int newLevel)
        {
            switch (item.id)
            {
                case "new_bed":
                case "pot_2":
                case "pot_3":
                    GreenhouseGrid.Instance?.UnlockNextCell();
                    break;

                case "seed_lavender":
                    UnlockPlantInShopAndGreenhouse(1);
                    break;

                case "seed_sunflower":
                    UnlockPlantInShopAndGreenhouse(2);
                    break;

                case "fertilizer_boost":
                    // Бонус к срезу времени от удобрения учитывается через GetFertilizerCutBonus()
                    break;

                case "drip_irrigation":
                    // Мгновенно поливаем все растения, которые сейчас ожидают полив
                    if (GreenhouseGrid.Instance != null)
                    {
                        foreach (var cell in GreenhouseGrid.Instance.AllCells)
                        {
                            if (cell != null && cell.State == PlantState.NeedsWater)
                            {
                                cell.Water();
                            }
                        }
                    }
                    break;

                case "fast_customers":
                    CustomerManager.Instance?.ApplyFastCustomersUpgrade(0.5f);
                    break;

                case "craft_packaging":
                    CustomerManager.Instance?.RefreshCurrentOrderPrices();
                    break;

                case "extra_shelves":
                    int targetCapacity = newLevel <= 1 ? 9 : 12;
                    ShopInventory.Instance?.SetMaxCapacity(targetCapacity);
                    break;

                case "auto_seller":
                    CustomerManager.Instance?.EnableAutoSeller();
                    break;
            }
        }

        private void UnlockPlantInShopAndGreenhouse(int plantIndex)
        {
            if (plantDatabase == null || plantDatabase.Count <= plantIndex) return;

            var plant = plantDatabase.Plants[plantIndex];
            var shelfSources = UnityEngine.Object.FindObjectsByType<ShelfItemSource>(FindObjectsInactive.Include);
            foreach (var src in shelfSources)
            {
                if (src.ItemType == HandItemType.Seed && src.SeedPlant == plant)
                {
                    src.Unlock();
                }
            }
            SeedWheel.Instance?.UnlockPlant(plant);
            CustomerManager.Instance?.AddPossibleOrder(plant);
        }

        public void BuildUI()
        {
            if (upgradesContainer == null) return;

            // Очищаем старые элементы
            for (int i = upgradesContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(upgradesContainer.GetChild(i).gameObject);
            }

            foreach (var item in upgrades)
            {
                var cardGo = new GameObject($"Card_{item.id}", typeof(RectTransform), typeof(Image));
                cardGo.transform.SetParent(upgradesContainer, false);

                var rt = cardGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(480f, 90f);

                var img = cardGo.GetComponent<Image>();
                img.color = item.isPurchased ? new Color(0.12f, 0.35f, 0.22f, 0.95f) : new Color(0.16f, 0.22f, 0.32f, 0.95f);
                item.cardBackground = img;

                // Заголовок и описание
                var textGo = new GameObject("InfoText", typeof(RectTransform), typeof(TextMeshProUGUI));
                textGo.transform.SetParent(cardGo.transform, false);

                var textRt = textGo.GetComponent<RectTransform>();
                textRt.anchorMin = new Vector2(0f, 0f);
                textRt.anchorMax = new Vector2(0.68f, 1f);
                textRt.offsetMin = new Vector2(15f, 8f);
                textRt.offsetMax = new Vector2(-5f, -8f);

                var tmp = textGo.GetComponent<TextMeshProUGUI>();
                tmp.text = $"<b>{item.title}</b> <size=13><color=#94a3b8>({item.category})</color></size>\n<size=14>{item.description}</size>";
                tmp.fontSize = 17f;
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.color = Color.white;
                tmp.raycastTarget = false;

                // Кнопка покупки
                var btnGo = new GameObject("BuyButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(cardGo.transform, false);

                var btnRt = btnGo.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0.70f, 0.15f);
                btnRt.anchorMax = new Vector2(0.97f, 0.85f);
                btnRt.offsetMin = Vector2.zero;
                btnRt.offsetMax = Vector2.zero;

                var btnImg = btnGo.GetComponent<Image>();
                btnImg.color = item.isPurchased ? new Color(0.20f, 0.55f, 0.35f) : new Color(0.14f, 0.44f, 0.90f);

                var btnTextGo = new GameObject("BtnText", typeof(RectTransform), typeof(TextMeshProUGUI));
                btnTextGo.transform.SetParent(btnGo.transform, false);

                var btnTextRt = btnTextGo.GetComponent<RectTransform>();
                btnTextRt.anchorMin = Vector2.zero;
                btnTextRt.anchorMax = Vector2.one;
                btnTextRt.offsetMin = Vector2.zero;
                btnTextRt.offsetMax = Vector2.zero;

                var btnTmp = btnTextGo.GetComponent<TextMeshProUGUI>();
                btnTmp.text = item.isPurchased ? "Куплено" : $"Купить ({item.cost} монет)";
                btnTmp.fontSize = 16f;
                btnTmp.fontStyle = FontStyles.Bold;
                btnTmp.alignment = TextAlignmentOptions.Center;
                btnTmp.color = Color.white;
                btnTmp.raycastTarget = false;

                var btn = btnGo.GetComponent<Button>();
                btn.interactable = !item.isPurchased;
                string upgradeId = item.id;
                btn.onClick.AddListener(() => TryBuyUpgrade(upgradeId));

                item.buyButton = btn;
                item.costLabel = btnTmp;
            }
        }

        public void RefreshUI()
        {
            foreach (var item in upgrades)
            {
                if (item.buyButton != null)
                {
                    item.buyButton.interactable = !item.isPurchased;
                }
                if (item.costLabel != null)
                {
                    item.costLabel.text = item.isPurchased ? "Куплено" : $"Купить ({item.cost} монет)";
                }
                if (item.cardBackground != null)
                {
                    item.cardBackground.color = item.isPurchased
                        ? new Color(0.12f, 0.35f, 0.22f, 0.95f)
                        : new Color(0.16f, 0.22f, 0.32f, 0.95f);
                }
            }
        }

        public List<UpgradeSaveData> CaptureSaveData()
        {
            var list = new List<UpgradeSaveData>(upgrades.Count);
            foreach (var item in upgrades)
            {
                if (item == null) continue;
                list.Add(new UpgradeSaveData
                {
                    id = item.id,
                    currentLevel = item.currentLevel,
                    isPurchased = item.isPurchased
                });
            }
            return list;
        }

        public void ApplySaveData(List<UpgradeSaveData> savedUpgrades)
        {
            purchasedSet.Clear();
            foreach (var item in upgrades)
            {
                if (item == null) continue;
                item.currentLevel = 0;
                item.isPurchased = false;
            }

            if (savedUpgrades != null)
            {
                foreach (var saved in savedUpgrades)
                {
                    if (saved == null || string.IsNullOrEmpty(saved.id)) continue;
                    var item = GetUpgrade(saved.id);
                    if (item == null) continue;

                    item.currentLevel = Mathf.Clamp(saved.currentLevel, 0, item.MaxLevel);
                    item.isPurchased = saved.isPurchased || item.currentLevel >= item.MaxLevel;
                    if (item.isPurchased)
                    {
                        purchasedSet.Add(item.id);
                    }

                    // Восстанавливаем эффекты уровней (без повторной разблокировки грядок — клетки восстанавливаются через GreenhouseGrid)
                    switch (item.id)
                    {
                        case "seed_lavender":
                            if (item.currentLevel > 0) UnlockPlantInShopAndGreenhouse(1);
                            break;
                        case "seed_sunflower":
                            if (item.currentLevel > 0) UnlockPlantInShopAndGreenhouse(2);
                            break;
                        case "fast_customers":
                            if (item.currentLevel > 0) CustomerManager.Instance?.ApplyFastCustomersUpgrade(0.5f);
                            break;
                        case "extra_shelves":
                            if (item.currentLevel > 0)
                            {
                                int cap = item.currentLevel <= 1 ? 9 : 12;
                                ShopInventory.Instance?.SetMaxCapacity(cap);
                            }
                            break;
                        case "auto_seller":
                            if (item.currentLevel > 0) CustomerManager.Instance?.EnableAutoSeller();
                            break;
                    }
                }
            }

            RefreshUI();
            UpgradeMapView.Instance?.RefreshAllNodes();
        }

        private void UpdateHint(string message)
        {
            if (statusHintLabel != null)
            {
                statusHintLabel.text = message;
            }
        }
    }
}
