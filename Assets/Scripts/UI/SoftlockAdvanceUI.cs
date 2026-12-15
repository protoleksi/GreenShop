using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// Защита от софтлока (Этап 7.7):
    /// Показывает кнопку «Аванс (+X)» в общем HUD, только если игрок реально в софтлоке:
    /// Coins &lt; minUnlockedSeedCost, 0 посаженных растений на сетке и 0 цветов на витрине.
    /// При активном долге отображает бейдж «Долг: -N» рядом со счётчиком монет.
    /// </summary>
    public class SoftlockAdvanceUI : MonoBehaviour
    {
        public static SoftlockAdvanceUI Instance { get; private set; }

        [Header("Данные растений")]
        [SerializeField] private PlantDatabase plantDatabase;

        [Header("UI Кнопка аванса")]
        [SerializeField] private Button advanceButton;
        [SerializeField] private TMP_Text advanceLabel;

        [Header("UI Бейдж долга")]
        [SerializeField] private GameObject debtBadgeRoot;
        [SerializeField] private TMP_Text debtBadgeText;

        private bool eventsSubscribed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SubscribeEvents();
            if (advanceButton != null)
            {
                advanceButton.onClick.RemoveListener(TakeAdvance);
                advanceButton.onClick.AddListener(TakeAdvance);
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            if (advanceButton != null)
            {
                advanceButton.onClick.RemoveListener(TakeAdvance);
            }
        }

        private void Start()
        {
            SubscribeEvents();
            Refresh();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            if (Instance == this) Instance = null;
        }

        public void SetupReferences(PlantDatabase db, Button btn, TMP_Text lbl, GameObject debtRoot, TMP_Text debtTxt)
        {
            plantDatabase = db;
            advanceButton = btn;
            advanceLabel = lbl;
            debtBadgeRoot = debtRoot;
            debtBadgeText = debtTxt;
            Refresh();
        }

        public int GetMinUnlockedSeedCost()
        {
            int minCost = int.MaxValue;
            if (plantDatabase != null && plantDatabase.Count > 0)
            {
                for (int i = 0; i < plantDatabase.Count; i++)
                {
                    var plant = plantDatabase.Plants[i];
                    if (plant == null) continue;

                    bool unlocked = i == 0
                        || (i == 1 && UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("seed_lavender"))
                        || (i == 2 && UpgradeManager.Instance != null && UpgradeManager.Instance.IsPurchased("seed_sunflower"));

                    if (unlocked && plant.SeedPrice < minCost)
                    {
                        minCost = plant.SeedPrice;
                    }
                }
            }
            return minCost == int.MaxValue ? 5 : Mathf.Max(1, minCost);
        }

        public bool IsSoftlocked()
        {
            if (GameManager.Instance == null) return false;

            int minSeedCost = GetMinUnlockedSeedCost();
            if (GameManager.Instance.Coins >= minSeedCost) return false;

            if (ShopInventory.Instance != null && ShopInventory.Instance.TotalFlowerCount > 0)
            {
                return false;
            }

            if (GreenhouseGrid.Instance != null)
            {
                foreach (var cell in GreenhouseGrid.Instance.AllCells)
                {
                    if (cell != null && cell.IsUnlocked && cell.State != PlantState.Empty)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public void TakeAdvance()
        {
            if (!IsSoftlocked() || GameManager.Instance == null) return;

            int minCost = GetMinUnlockedSeedCost();
            int currentCoins = Mathf.FloorToInt((float)GameManager.Instance.Coins);
            int advance = Mathf.Max(0, minCost - currentCoins);
            if (advance <= 0) return;

            AudioManager.Instance?.PlayButtonClick();
            GameManager.Instance.AddCoins(advance);
            GameManager.Instance.AddSeedDebt(advance);
            SaveManager.Instance?.SaveNow();
            Refresh();
        }

        public void Refresh()
        {
            bool softlocked = IsSoftlocked();
            if (advanceButton != null)
            {
                advanceButton.gameObject.SetActive(softlocked);
                if (softlocked && advanceLabel != null && GameManager.Instance != null)
                {
                    int minCost = GetMinUnlockedSeedCost();
                    int advance = Mathf.Max(1, minCost - Mathf.FloorToInt((float)GameManager.Instance.Coins));
                    advanceLabel.text = $"Аванс (+{advance})";
                }
            }

            int debt = GameManager.Instance != null ? GameManager.Instance.SeedDebt : 0;
            if (debtBadgeRoot != null)
            {
                debtBadgeRoot.SetActive(debt > 0);
            }
            if (debtBadgeText != null && debt > 0)
            {
                debtBadgeText.text = $"Долг: -{debt}";
            }
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed) return;
            eventsSubscribed = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged += OnCoinsChanged;
                GameManager.Instance.SeedDebtChanged += OnSeedDebtChanged;
            }
            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged += Refresh;
            }
            PlantEvents.Planted += OnPlantChanged;
            PlantEvents.Harvested += OnPlantChanged;
            PlantEvents.Sold += OnPlantSold;
            UpgradeManager.AnyUpgradePurchased += OnUpgradePurchased;
        }

        private void UnsubscribeEvents()
        {
            if (!eventsSubscribed) return;
            eventsSubscribed = false;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged -= OnCoinsChanged;
                GameManager.Instance.SeedDebtChanged -= OnSeedDebtChanged;
            }
            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged -= Refresh;
            }
            PlantEvents.Planted -= OnPlantChanged;
            PlantEvents.Harvested -= OnPlantChanged;
            PlantEvents.Sold -= OnPlantSold;
            UpgradeManager.AnyUpgradePurchased -= OnUpgradePurchased;
        }

        private void OnCoinsChanged(double _) => Refresh();
        private void OnSeedDebtChanged(int _) => Refresh();
        private void OnPlantChanged(GridCell _, PlantData __) => Refresh();
        private void OnPlantSold(PlantData _, int __, int ___) => Refresh();
        private void OnUpgradePurchased(UpgradeItem _) => Refresh();
    }
}
