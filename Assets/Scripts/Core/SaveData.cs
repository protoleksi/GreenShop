using System;
using System.Collections.Generic;

namespace GreenShop
{
    /// <summary>
    /// Корневая структура сохранения. Хранится в PlayerPrefs (ключ greenshop_save).
    /// При добавлении новых полей увеличивай CurrentVersion и дописывай миграцию в SaveSystem.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        public double coins = 15.0;
        public int seedDebt = 0;
        public int totalSoldFlowers = 0;
        public bool hasSaleDebuff = false;

        public double incomePerSecond;
        public long totalClicks;
        public double totalPlayTimeSeconds;
        public string lastSaveUtc = string.Empty;

        public List<UpgradeSaveData> upgrades = new List<UpgradeSaveData>();
        public List<GridCellSaveData> cells = new List<GridCellSaveData>();
        public List<ShopFlowerItem> shopInventory = new List<ShopFlowerItem>();

        // Устаревшие поля для обратной совместимости
        public List<PlantSaveData> plants = new List<PlantSaveData>();
        public List<string> unlockedZones = new List<string>();
    }

    /// <summary>Состояние улучшения и его текущего уровня.</summary>
    [Serializable]
    public class UpgradeSaveData
    {
        public string id = string.Empty;
        public int currentLevel;
        public bool isPurchased;
    }

    /// <summary>Состояние одной клетки сетки 5x5.</summary>
    [Serializable]
    public class GridCellSaveData
    {
        public int x;
        public int y;
        public bool isUnlocked;
        public string plantId = string.Empty;
        public int state; // PlantState (0=Empty, 1=Growing, 2=NeedsWater, 3=Ripe)
        public float remainingGrowthSeconds;
        public int wateringsCompleted;
        public int fertilizeCount;
        public bool hasLockedSellPriceBonus;
        public float lockedSellPriceBonus;
    }

    /// <summary>Состояние одного растения на грядке (обратная совместимость v1).</summary>
    [Serializable]
    public class PlantSaveData
    {
        public string plantId = string.Empty;
        public int plotIndex = -1;
        public bool isPlanted;
        public double growthSeconds;
    }
}
