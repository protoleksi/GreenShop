using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// Витрина на стеллаже Торгового зала (Этап 3).
    /// Управляет 12 позициями на полках (4 ряда × 3 колонки).
    /// Количество доступных слотов определяется вместимостью ShopInventory.MaxCapacity (по умолчанию 6).
    /// Слоты заполняются строго по порядку (ряд за рядом, слева направо) на основе реального склада.
    /// </summary>
    public class ShelfSlots : MonoBehaviour
    {
        [Header("База растений для сопоставления")]
        [SerializeField] private PlantDatabase plantDatabase;

        [Header("Спрайт-заглушка для цветка")]
        [SerializeField] private Sprite defaultFlowerSprite;

        [Header("Точки слотов (12 позиций)")]
        [SerializeField] private Transform[] slotRoots = new Transform[12];
        [SerializeField] private SpriteRenderer[] flowerRenderers = new SpriteRenderer[12];
        [SerializeField] private UnityEngine.UI.Image[] flowerImages = new UnityEngine.UI.Image[12];

        // 4 ряда × 3 колонки опорных мировых координат по основанию горшка (по стеллажу Figma):
        // Col X: 204, 448, 679 px -> -7.56, -5.12, -2.81
        // Row Y (дно горшка): 335, 567, 791, 1018 px -> 2.05, -0.27, -2.51, -4.78
        public static readonly Vector3[] DefaultSlotPositions = new Vector3[]
        {
            new Vector3(-7.56f,  2.05f, 0f), // Ряд 0, Кол 0
            new Vector3(-5.12f,  2.05f, 0f), // Ряд 0, Кол 1
            new Vector3(-2.81f,  2.05f, 0f), // Ряд 0, Кол 2

            new Vector3(-7.56f, -0.27f, 0f), // Ряд 1, Кол 0
            new Vector3(-5.12f, -0.27f, 0f), // Ряд 1, Кол 1
            new Vector3(-2.81f, -0.27f, 0f), // Ряд 1, Кол 2

            new Vector3(-7.56f, -2.51f, 0f), // Ряд 2, Кол 0
            new Vector3(-5.12f, -2.51f, 0f), // Ряд 2, Кол 1
            new Vector3(-2.81f, -2.51f, 0f), // Ряд 2, Кол 2

            new Vector3(-7.56f, -4.78f, 0f), // Ряд 3, Кол 0
            new Vector3(-5.12f, -4.78f, 0f), // Ряд 3, Кол 1
            new Vector3(-2.81f, -4.78f, 0f), // Ряд 3, Кол 2
        };

        private void Start()
        {
            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged += RefreshSlots;
            }

            RefreshSlots();
        }

        private void OnDestroy()
        {
            if (ShopInventory.Instance != null)
            {
                ShopInventory.Instance.InventoryChanged -= RefreshSlots;
            }
        }

        /// <summary>
        /// Перерисовывает витрину на основе актуального содержимого ShopInventory.
        /// </summary>
        public void RefreshSlots()
        {
            if (ShopInventory.Instance == null) return;

            int capacity = ShopInventory.Instance.MaxCapacity;
            var stockedItems = ShopInventory.Instance.StockedItems;

            // Собираем развёрнутый список всех цветков на витрине в точном порядке хранения
            List<PlantData> flowersOnShelf = new List<PlantData>(stockedItems.Count);
            for (int i = 0; i < stockedItems.Count; i++)
            {
                PlantData plant = FindPlantById(stockedItems[i].plantId);
                if (plant != null)
                {
                    flowersOnShelf.Add(plant);
                }
            }

            // Обновляем отображение 12 позиций
            int totalSlots = Mathf.Max(flowerRenderers != null ? flowerRenderers.Length : 0, flowerImages != null ? flowerImages.Length : 0);
            totalSlots = Mathf.Min(12, totalSlots);

            for (int i = 0; i < totalSlots; i++)
            {
                var renderer = (flowerRenderers != null && i < flowerRenderers.Length) ? flowerRenderers[i] : null;
                var img = (flowerImages != null && i < flowerImages.Length) ? flowerImages[i] : null;

                if (renderer == null && img == null) continue;

                if (i < flowersOnShelf.Count && i < capacity)
                {
                    // Занятый слот
                    PlantData plant = flowersOnShelf[i];
                    Sprite sprite = plant.GrownSprite != null ? plant.GrownSprite : plant.Icon;
                    bool hasPlantSprite = sprite != null;
                    if (sprite == null) sprite = defaultFlowerSprite;
                    Color col = hasPlantSprite ? Color.white : plant.PlantColor;

                    if (renderer != null)
                    {
                        renderer.gameObject.SetActive(true);
                        renderer.sprite = sprite;
                        renderer.color = col;
                    }
                    if (img != null)
                    {
                        img.gameObject.SetActive(true);
                        img.sprite = sprite;
                        img.preserveAspect = true;
                        img.color = col;
                    }
                }
                else
                {
                    // Пустой слот (или превышающий вместимость)
                    if (renderer != null) renderer.gameObject.SetActive(false);
                    if (img != null) img.gameObject.SetActive(false);
                }
            }
        }

        private PlantData FindPlantById(string id)
        {
            if (plantDatabase != null)
            {
                return plantDatabase.GetById(id);
            }
            return null;
        }

        public void SetupSlots(Transform[] roots, SpriteRenderer[] renderers, Image[] images, PlantDatabase db, Sprite flowerSprite)
        {
            slotRoots = roots;
            flowerRenderers = renderers;
            flowerImages = images;
            plantDatabase = db;
            defaultFlowerSprite = flowerSprite;
        }
    }
}
