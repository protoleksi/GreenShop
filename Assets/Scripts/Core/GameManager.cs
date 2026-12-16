using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Центральное состояние игры: монеты, доход в секунду, статистика и данные для сохранения.
    /// Должен быть один на всю игру (переживает смену сцен).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Стартовые значения (если сохранения нет)")]
        [SerializeField] private double startingCoins = 15.0;
        [SerializeField] private double startingIncomePerSecond = 0.0;

        [Header("Сохранение")]
        [SerializeField] private bool loadSaveOnStart = true;
        [SerializeField] private bool persistBetweenScenes = true;

        /// <summary>Текущее количество монет.</summary>
        public double Coins { get; private set; }

        /// <summary>Пассивный доход в секунду.</summary>
        public double IncomePerSecond { get; private set; }

        /// <summary>Долг за аванс на семена (списывается автоматически с будущих продаж).</summary>
        public int SeedDebt { get; private set; }

        /// <summary>Всего продано цветов за сессию/сохранение.</summary>
        public int TotalSoldFlowers { get; private set; }

        /// <summary>Загруженное сохранение, ожидающее применения к объектам сцены.</summary>
        public SaveData PendingSaveData { get; private set; }

        /// <summary>Всего кликов за игру.</summary>
        public long TotalClicks { get; private set; }

        /// <summary>Суммарное время в игре, секунды.</summary>
        public double TotalPlayTimeSeconds { get; private set; }

        /// <summary>Состояния растений для сохранения (заполняется системой грядок).</summary>
        public List<PlantSaveData> PlantStates { get; } = new List<PlantSaveData>();

        /// <summary>Открытые зоны (имена зон или сцен).</summary>
        public List<string> UnlockedZones { get; } = new List<string>();

        public event Action<double> CoinsChanged;
        public event Action<int> SeedDebtChanged;
        public event Action<int> TotalSoldChanged;
        public event Action<double> IncomeChanged;
        public event Action<long> ClickCountChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Application.runInBackground = true;
            if (persistBetweenScenes && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (loadSaveOnStart && SaveSystem.HasSave)
            {
                ApplySaveData(SaveSystem.Load());
            }
            else
            {
                ResetToDefaults();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            TotalPlayTimeSeconds += Time.deltaTime;
        }

        /// <summary>Начислить монеты (клик, доход, награда).</summary>
        public void AddCoins(double amount)
        {
            if (amount <= 0.0 || double.IsNaN(amount) || double.IsInfinity(amount))
            {
                return;
            }

            Coins += amount;
            CoinsChanged?.Invoke(Coins);
        }

        /// <summary>Списать монеты, если их достаточно. Возвращает false, если не хватает.</summary>
        public bool TrySpendCoins(double amount)
        {
            if (amount < 0.0 || Coins < amount)
            {
                return false;
            }

            Coins -= amount;
            CoinsChanged?.Invoke(Coins);
            return true;
        }

        /// <summary>Задать пассивный доход в секунду.</summary>
        public void SetIncome(double perSecond)
        {
            IncomePerSecond = Math.Max(0.0, perSecond);
            IncomeChanged?.Invoke(IncomePerSecond);
        }

        /// <summary>Добавить (или отнять) доход в секунду.</summary>
        public void AddIncome(double delta)
        {
            SetIncome(IncomePerSecond + delta);
        }

        /// <summary>Учесть продажу цветка.</summary>
        public void RecordFlowerSold(int count = 1)
        {
            if (count <= 0) return;
            TotalSoldFlowers += count;
            TotalSoldChanged?.Invoke(TotalSoldFlowers);
        }

        /// <summary>Увеличить долг по авансу на семена.</summary>
        public void AddSeedDebt(int amount)
        {
            if (amount <= 0) return;
            SeedDebt += amount;
            SeedDebtChanged?.Invoke(SeedDebt);
        }

        /// <summary>
        /// Начислить монеты за продажу цветка с автоматическим удержанием долга без повторного софтлока.
        /// Возвращает удержанную сумму долга.
        /// </summary>
        public int RepaySeedDebtOnSale(int salePrice, int minUnlockedSeedCost)
        {
            if (salePrice <= 0) return 0;

            int currentCoins = Mathf.FloorToInt((float)Coins);
            int repay = SeedDebt > 0
                ? Mathf.Min(SeedDebt, Mathf.Max(0, currentCoins + salePrice - minUnlockedSeedCost))
                : 0;

            if (repay > 0)
            {
                SeedDebt -= repay;
                SeedDebtChanged?.Invoke(SeedDebt);
            }

            int netEarned = Mathf.Max(0, salePrice - repay);
            if (netEarned > 0)
            {
                AddCoins(netEarned);
            }

            return repay;
        }

        public void ClearPendingSaveData()
        {
            PendingSaveData = null;
        }

        /// <summary>Учесть один клик по кликеру.</summary>
        public void RegisterClick()
        {
            TotalClicks++;
            ClickCountChanged?.Invoke(TotalClicks);
        }

        /// <summary>Открыть зону (повторные вызовы игнорируются).</summary>
        public void UnlockZone(string zoneName)
        {
            if (string.IsNullOrWhiteSpace(zoneName) || UnlockedZones.Contains(zoneName))
            {
                return;
            }

            UnlockedZones.Add(zoneName);
        }

        /// <summary>Собрать данные для записи в сохранение.</summary>
        public SaveData CaptureSaveData()
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                coins = Coins,
                seedDebt = SeedDebt,
                totalSoldFlowers = TotalSoldFlowers,
                hasSaleDebuff = CustomerManager.Instance != null && CustomerManager.Instance.HasSaleDebuff,
                incomePerSecond = IncomePerSecond,
                totalClicks = TotalClicks,
                totalPlayTimeSeconds = TotalPlayTimeSeconds,
                upgrades = UpgradeManager.Instance != null ? UpgradeManager.Instance.CaptureSaveData() : new List<UpgradeSaveData>(),
                cells = GreenhouseGrid.Instance != null ? GreenhouseGrid.Instance.CaptureSaveData() : new List<GridCellSaveData>(),
                shopInventory = ShopInventory.Instance != null ? ShopInventory.Instance.CaptureSaveData() : new List<ShopFlowerItem>(),
                plants = new List<PlantSaveData>(PlantStates),
                unlockedZones = new List<string>(UnlockedZones)
            };

            return data;
        }

        /// <summary>Применить загруженные данные (или сбросить состояние при null).</summary>
        public void ApplySaveData(SaveData data)
        {
            if (data == null)
            {
                PendingSaveData = null;
                ResetToDefaults();
                return;
            }

            PendingSaveData = data;
            Coins = Math.Max(0.0, data.coins);
            SeedDebt = Math.Max(0, data.seedDebt);
            TotalSoldFlowers = Math.Max(0, data.totalSoldFlowers);
            IncomePerSecond = Math.Max(0.0, data.incomePerSecond);
            TotalClicks = Math.Max(0L, data.totalClicks);
            TotalPlayTimeSeconds = Math.Max(0.0, data.totalPlayTimeSeconds);

            PlantStates.Clear();
            if (data.plants != null)
            {
                PlantStates.AddRange(data.plants);
            }

            UnlockedZones.Clear();
            if (data.unlockedZones != null)
            {
                UnlockedZones.AddRange(data.unlockedZones);
            }

            CoinsChanged?.Invoke(Coins);
            SeedDebtChanged?.Invoke(SeedDebt);
            TotalSoldChanged?.Invoke(TotalSoldFlowers);
            IncomeChanged?.Invoke(IncomePerSecond);
            ClickCountChanged?.Invoke(TotalClicks);
        }

        /// <summary>Сбросить прогресс в памяти (сам файл сохранения не удаляется).</summary>
        public void ResetProgress()
        {
            PendingSaveData = null;
            ResetToDefaults();
            CoinsChanged?.Invoke(Coins);
            SeedDebtChanged?.Invoke(SeedDebt);
            TotalSoldChanged?.Invoke(TotalSoldFlowers);
            IncomeChanged?.Invoke(IncomePerSecond);
            ClickCountChanged?.Invoke(TotalClicks);
        }

        private void ResetToDefaults()
        {
            Coins = Math.Max(0.0, startingCoins);
            SeedDebt = 0;
            TotalSoldFlowers = 0;
            IncomePerSecond = Math.Max(0.0, startingIncomePerSecond);
            TotalClicks = 0;
            TotalPlayTimeSeconds = 0.0;
            PlantStates.Clear();
            UnlockedZones.Clear();
        }
    }
}
