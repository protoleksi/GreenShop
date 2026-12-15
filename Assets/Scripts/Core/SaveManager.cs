using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreenShop
{
    /// <summary>
    /// Менеджер автосохранений и восстановления состояния сцены (Этап 7).
    /// Сохраняет в PlayerPrefs (через SaveSystem) с группировкой частых событий (не чаще 1 раза/сек)
    /// и немедленной записью при паузе, потере фокуса и выходе.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        [Header("Ссылки")]
        [SerializeField] private PlantDatabase plantDatabase;
        [SerializeField] private GameConfig gameConfig;

        [Header("Настройки автосохранения")]
        [SerializeField, Min(1f)] private float autoSaveIntervalSeconds = 30f;
        [SerializeField, Min(0.2f)] private float minThrottleSeconds = 1.0f;
        [SerializeField] private bool saveOnApplicationPause = true;
        [SerializeField] private bool logSaves;

        private float periodicTimer;
        private float lastSaveUnscaledTime = -10f;
        private bool savePending;
        private bool suppressSaves;

        private UpgradeManager boundUpgradeManager;
        private CustomerManager boundCustomerManager;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            PlantEvents.Planted += OnPlantEvent;
            PlantEvents.Watered += OnPlantEvent;
            PlantEvents.Fertilized += OnPlantEvent;
            PlantEvents.Harvested += OnPlantEvent;
            PlantEvents.Sold += OnPlantSold;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PlantEvents.Planted -= OnPlantEvent;
            PlantEvents.Watered -= OnPlantEvent;
            PlantEvents.Fertilized -= OnPlantEvent;
            PlantEvents.Harvested -= OnPlantEvent;
            PlantEvents.Sold -= OnPlantSold;
            UnbindSceneEvents();
        }

        private void Start()
        {
            BindSceneEvents();
            ApplyPendingSaveToScene();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            suppressSaves = false;
            savePending = false;
            BindSceneEvents();
            ApplyPendingSaveToScene();
        }

        private void BindSceneEvents()
        {
            UnbindSceneEvents();

            boundUpgradeManager = UpgradeManager.Instance;
            if (boundUpgradeManager != null)
            {
                boundUpgradeManager.UpgradePurchased += OnUpgradePurchased;
            }

            boundCustomerManager = CustomerManager.Instance;
            if (boundCustomerManager != null)
            {
                boundCustomerManager.SaleDebuffChanged += OnSaleDebuffChanged;
            }
        }

        private void UnbindSceneEvents()
        {
            if (boundUpgradeManager != null)
            {
                boundUpgradeManager.UpgradePurchased -= OnUpgradePurchased;
                boundUpgradeManager = null;
            }
            if (boundCustomerManager != null)
            {
                boundCustomerManager.SaleDebuffChanged -= OnSaleDebuffChanged;
                boundCustomerManager = null;
            }
        }

        public void ApplyPendingSaveToScene()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.PendingSaveData == null) return;

            SaveData data = gm.PendingSaveData;
            if (UpgradeManager.Instance != null)
            {
                UpgradeManager.Instance.ApplySaveData(data.upgrades);
            }
            if (GreenhouseGrid.Instance != null)
            {
                GreenhouseGrid.Instance.ApplySaveData(data.cells, plantDatabase);
            }
            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.ApplySaveData(data.shopInventory);
            }
            if (CustomerManager.Instance != null)
            {
                CustomerManager.Instance.ApplySaveData(data);
            }
            UpgradeMapView.Instance?.RefreshAllNodes();
            SeasonEndUI.Instance?.RefreshFinishButton();

            gm.ClearPendingSaveData();
        }

        private void Update()
        {
            if (GameManager.Instance == null || suppressSaves) return;

            float throttle = gameConfig != null ? gameConfig.AutoSaveThrottleSeconds : minThrottleSeconds;
            if (savePending && Time.unscaledTime - lastSaveUnscaledTime >= throttle)
            {
                savePending = false;
                SaveNow();
                return;
            }

            periodicTimer += Time.unscaledDeltaTime;
            if (periodicTimer >= autoSaveIntervalSeconds)
            {
                periodicTimer = 0f;
                SaveNow();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (saveOnApplicationPause && paused && !suppressSaves)
            {
                SaveNow();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !suppressSaves)
            {
                SaveNow();
            }
        }

        private void OnApplicationQuit()
        {
            if (!suppressSaves)
            {
                SaveNow();
            }
        }

        public void RequestSave()
        {
            if (suppressSaves) return;
            savePending = true;
        }

        public void SaveNow()
        {
            if (GameManager.Instance == null || suppressSaves) return;

            SaveData data = GameManager.Instance.CaptureSaveData();
            data.lastSaveUtc = DateTime.UtcNow.ToString("o");
            SaveSystem.Save(data);

            lastSaveUnscaledTime = Time.unscaledTime;
            savePending = false;

            if (logSaves)
            {
                Debug.Log($"[SaveManager] Сохранено в PlayerPrefs ({SaveSystem.PlayerPrefsKey}).");
            }
        }

        public void RestartNewGame()
        {
            suppressSaves = true;
            savePending = false;
            SaveSystem.DeleteSave();

            var freshData = new SaveData
            {
                coins = gameConfig != null ? gameConfig.StartingCoins : 15.0
            };

            GameManager.Instance?.ApplySaveData(freshData);
            UpgradeManager.Instance?.ApplySaveData(freshData.upgrades);
            GreenhouseGrid.Instance?.ApplySaveData(freshData.cells, plantDatabase);
            ShopInventory.Instance?.ApplySaveData(freshData.shopInventory);
            CustomerManager.Instance?.ApplySaveData(freshData);

            if (Application.isPlaying)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
            else
            {
                suppressSaves = false;
            }
        }

        public void SetupReferences(PlantDatabase db, GameConfig cfg)
        {
            plantDatabase = db;
            gameConfig = cfg;
        }

        private void OnPlantEvent(GridCell cell, PlantData plant) => RequestSave();
        private void OnUpgradePurchased(UpgradeItem item) => RequestSave();
        private void OnSaleDebuffChanged(bool active) => RequestSave();

        private void OnPlantSold(PlantData plant, int coinsEarned, int xpEarned)
        {
            GameManager.Instance?.RecordFlowerSold(1);
            RequestSave();
        }
    }
}
