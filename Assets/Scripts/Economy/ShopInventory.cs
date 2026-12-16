using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GreenShop
{
    [Serializable]
    public class ShopFlowerItem
    {
        public string plantId;
        public int calculatedSellPrice;
    }

    /// <summary>
    /// Склад и витрина готовых растений в Торговом зале.
    /// Сюда попадают собранные из оранжереи цветы, и отсюда они продаются клиентам.
    /// Вместимость витрины ограничена (по умолчанию 6 слотов/цветов).
    /// Хранит каждый экземпляр с его рассчитанной ценой продажи (с учётом синергий клетки).
    /// </summary>
    public class ShopInventory : MonoBehaviour
    {
        public static ShopInventory Instance { get; private set; }

        [Header("Вместимость витрины")]
        [SerializeField] private int maxCapacity = 6;

        [Header("UI Ссылки")]
        [SerializeField] private TMP_Text shelfSummaryLabel;

        private readonly List<ShopFlowerItem> stockedFlowers = new List<ShopFlowerItem>();
        private readonly Dictionary<string, int> flowerStock = new Dictionary<string, int>();

        public event Action InventoryChanged;

        public int MaxCapacity => maxCapacity;
        public IReadOnlyList<ShopFlowerItem> StockedItems => stockedFlowers;

        public int TotalFlowerCount => stockedFlowers.Count;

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
            UpdateUI();
        }

        /// <summary>Проверить, есть ли свободное место на витрине.</summary>
        public bool CanAcceptFlower()
        {
            return TotalFlowerCount < maxCapacity;
        }

        /// <summary>Изменить вместимость витрины (улучшение «Дополнительные полки»: 6 -> 9 -> 12).</summary>
        public void SetMaxCapacity(int newCapacity)
        {
            maxCapacity = Mathf.Clamp(newCapacity, 1, 12);
            UpdateUI();
            InventoryChanged?.Invoke();
            Debug.Log($"[ShopInventory] Вместимость витрины расширена до {maxCapacity} слотов.");
        }

        /// <summary>Попытаться добавить собранный цветок на витрину с базовой ценой.</summary>
        public bool TryAddFlower(PlantData plant, int count = 1)
        {
            int basePrice = plant != null ? plant.SellPrice : 0;
            return TryAddFlower(plant, basePrice, count);
        }

        /// <summary>Попытаться добавить собранный цветок на витрину с рассчитанной ценой продажи (с учётом синергий клетки).</summary>
        public bool TryAddFlower(PlantData plant, int calculatedSellPrice, int count)
        {
            if (plant == null || count <= 0) return false;

            if (TotalFlowerCount + count > maxCapacity)
            {
                Debug.LogWarning($"[ShopInventory] Витрина переполнена! ({TotalFlowerCount}/{maxCapacity})");
                return false;
            }

            int finalPrice = Mathf.Max(1, calculatedSellPrice > 0 ? calculatedSellPrice : plant.SellPrice);
            for (int i = 0; i < count; i++)
            {
                stockedFlowers.Add(new ShopFlowerItem
                {
                    plantId = plant.Id,
                    calculatedSellPrice = finalPrice
                });
            }

            RebuildStockDictionary();
            UpdateUI();
            InventoryChanged?.Invoke();
            Debug.Log($"[ShopInventory] Добавлен цветок: {plant.PlantName} (цена {finalPrice}, +{count}). Всего на витрине: {TotalFlowerCount}/{maxCapacity}");
            return true;
        }

        /// <summary>Добавить собранный цветок на витрину (алиас для совместимости).</summary>
        public bool AddFlower(PlantData plant, int count = 1)
        {
            return TryAddFlower(plant, count);
        }

        /// <summary>Проверить, есть ли на витрине хотя бы один любой цветок.</summary>
        public bool HasAnyFlower()
        {
            return TotalFlowerCount > 0;
        }

        /// <summary>
        /// Выбрать индекс лучшего цветка для свободного заказа «?» по приоритету:
        /// 1) Сорт с наибольшим количеством на витрине;
        /// 2) При равенстве количества — более дорогой сорт;
        /// 3) Среди экземпляров выбранного сорта — самый дорогой экземпляр.
        /// </summary>
        public int FindBestAnyFlowerIndex(PlantDatabase db)
        {
            if (stockedFlowers.Count == 0) return -1;

            int maxCount = 0;
            foreach (var kv in flowerStock)
            {
                if (kv.Value > maxCount)
                {
                    maxCount = kv.Value;
                }
            }

            if (maxCount <= 0) return -1;

            // Определяем целевой сорт среди сортов с максимальным количеством на витрине:
            // при равенстве количества выбираем сорт, у которого выше цена (макс. цена экземпляра / базовая цена)
            string bestSpeciesId = null;
            int bestSpeciesTopPrice = -1;
            int bestSpeciesBasePrice = -1;

            foreach (var kv in flowerStock)
            {
                if (kv.Value != maxCount) continue;

                string id = kv.Key;
                PlantData plant = db != null ? db.GetById(id) : null;
                int basePrice = plant != null ? plant.SellPrice : 0;

                int topInstancePrice = 0;
                for (int i = 0; i < stockedFlowers.Count; i++)
                {
                    if (stockedFlowers[i].plantId == id && stockedFlowers[i].calculatedSellPrice > topInstancePrice)
                    {
                        topInstancePrice = stockedFlowers[i].calculatedSellPrice;
                    }
                }

                int effectiveSpeciesPrice = Mathf.Max(topInstancePrice, basePrice);
                if (bestSpeciesId == null ||
                    effectiveSpeciesPrice > bestSpeciesTopPrice ||
                    (effectiveSpeciesPrice == bestSpeciesTopPrice && basePrice > bestSpeciesBasePrice))
                {
                    bestSpeciesId = id;
                    bestSpeciesTopPrice = effectiveSpeciesPrice;
                    bestSpeciesBasePrice = basePrice;
                }
            }

            if (string.IsNullOrEmpty(bestSpeciesId)) return -1;

            // Среди экземпляров выбранного сорта берём самый дорогой
            int bestIndex = -1;
            int bestItemPrice = -1;
            for (int i = 0; i < stockedFlowers.Count; i++)
            {
                if (stockedFlowers[i].plantId != bestSpeciesId) continue;

                if (stockedFlowers[i].calculatedSellPrice > bestItemPrice)
                {
                    bestItemPrice = stockedFlowers[i].calculatedSellPrice;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        /// <summary>Получить приоритетный экземпляр цветка для свободного заказа «?».</summary>
        public ShopFlowerItem GetBestAnyFlowerItem(PlantDatabase db)
        {
            int idx = FindBestAnyFlowerIndex(db);
            return idx >= 0 && idx < stockedFlowers.Count ? stockedFlowers[idx] : null;
        }

        /// <summary>Получить первый экземпляр цветка на витрине.</summary>
        public ShopFlowerItem GetFirstAvailableFlowerItem()
        {
            return stockedFlowers.Count > 0 ? stockedFlowers[0] : null;
        }

        /// <summary>ID первого доступного цветка на витрине (соответствует первому слоту полки).</summary>
        public string GetFirstAvailableFlowerId()
        {
            return stockedFlowers.Count > 0 ? stockedFlowers[0].plantId : null;
        }

        /// <summary>Получить PlantData первого доступного цветка на витрине.</summary>
        public PlantData GetFirstAvailableFlower(PlantDatabase db)
        {
            if (db == null) return null;
            string id = GetFirstAvailableFlowerId();
            return string.IsNullOrEmpty(id) ? null : db.GetById(id);
        }

        /// <summary>Узнать сохранённую цену продажи следующего экземпляра указанного сорта.</summary>
        public int GetNextFlowerSellPrice(PlantData plant)
        {
            if (plant == null) return 0;
            for (int i = 0; i < stockedFlowers.Count; i++)
            {
                if (stockedFlowers[i].plantId == plant.Id)
                {
                    return stockedFlowers[i].calculatedSellPrice;
                }
            }
            return plant.SellPrice;
        }

        /// <summary>Списать первый доступный цветок с витрины (для свободного заказа «?»).</summary>
        public bool TryConsumeFirstAvailableFlower(PlantDatabase db, out PlantData consumedPlant)
        {
            return TryConsumeFirstAvailableFlower(db, out consumedPlant, out _);
        }

        /// <summary>Списать цветок с витрины для свободного заказа «?» по правилам приоритета.</summary>
        public bool TryConsumeFirstAvailableFlower(PlantDatabase db, out PlantData consumedPlant, out int calculatedSellPrice)
        {
            consumedPlant = null;
            calculatedSellPrice = 0;
            if (stockedFlowers.Count == 0)
            {
                return false;
            }

            int bestIdx = FindBestAnyFlowerIndex(db);
            if (bestIdx < 0 || bestIdx >= stockedFlowers.Count)
            {
                bestIdx = 0;
            }

            ShopFlowerItem item = stockedFlowers[bestIdx];
            stockedFlowers.RemoveAt(bestIdx);
            calculatedSellPrice = item.calculatedSellPrice;

            if (db != null)
            {
                consumedPlant = db.GetById(item.plantId);
            }

            RebuildStockDictionary();
            UpdateUI();
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>Проверить, есть ли цветок в наличии.</summary>
        public bool HasFlower(PlantData plant)
        {
            if (plant == null) return false;
            return flowerStock.TryGetValue(plant.Id, out int count) && count > 0;
        }

        /// <summary>Списать цветок при продаже покупателю.</summary>
        public bool TryConsumeFlower(PlantData plant)
        {
            return TryConsumeFlower(plant, out _);
        }

        /// <summary>Списать цветок указанного сорта и получить его сохранённую цену продажи.</summary>
        public bool TryConsumeFlower(PlantData plant, out int calculatedSellPrice)
        {
            calculatedSellPrice = 0;
            if (plant == null) return false;

            int index = stockedFlowers.FindIndex(item => item.plantId == plant.Id);
            if (index < 0)
            {
                return false;
            }

            calculatedSellPrice = stockedFlowers[index].calculatedSellPrice;
            stockedFlowers.RemoveAt(index);

            RebuildStockDictionary();
            UpdateUI();
            InventoryChanged?.Invoke();
            return true;
        }

        private void RebuildStockDictionary()
        {
            flowerStock.Clear();
            for (int i = 0; i < stockedFlowers.Count; i++)
            {
                string id = stockedFlowers[i].plantId;
                if (!flowerStock.ContainsKey(id))
                {
                    flowerStock[id] = 0;
                }
                flowerStock[id]++;
            }
        }

        /// <summary>Получить количество цветка в наличии.</summary>
        public int GetCount(PlantData plant)
        {
            if (plant == null) return 0;
            return flowerStock.TryGetValue(plant.Id, out int count) ? count : 0;
        }

        public IReadOnlyDictionary<string, int> GetAllStock() => flowerStock;

        public List<ShopFlowerItem> CaptureSaveData()
        {
            return new List<ShopFlowerItem>(stockedFlowers);
        }

        public void ApplySaveData(List<ShopFlowerItem> savedItems)
        {
            stockedFlowers.Clear();
            if (savedItems != null)
            {
                foreach (var item in savedItems)
                {
                    if (item == null || string.IsNullOrEmpty(item.plantId)) continue;
                    stockedFlowers.Add(new ShopFlowerItem
                    {
                        plantId = item.plantId,
                        calculatedSellPrice = Mathf.Max(1, item.calculatedSellPrice)
                    });
                }
            }

            RebuildStockDictionary();
            UpdateUI();
            InventoryChanged?.Invoke();
        }

        public void UpdateUI()
        {
            if (shelfSummaryLabel == null) return;

            var items = new List<string>();
            foreach (var kvp in flowerStock)
            {
                if (kvp.Value > 0)
                {
                    items.Add($"{kvp.Key}: {kvp.Value} шт.");
                }
            }

            if (items.Count == 0)
            {
                shelfSummaryLabel.text = $"<color=#94a3b8>Витрина пуста (0/{maxCapacity} слотов). Соберите цветы в оранжерее!</color>";
            }
            else
            {
                shelfSummaryLabel.text = $"<b>Витрина ({TotalFlowerCount}/{maxCapacity}):</b> {string.Join("  •  ", items)}";
            }
        }
    }
}
