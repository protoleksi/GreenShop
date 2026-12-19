using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Реализация инкрементал-синергий на сетке 5×5 (Этап 5).
    /// Подключается через ICellEffect в GreenhouseGrid.RegisterEffect(...).
    /// При каждой посадке и сборе урожая полностью пересчитывает бонусы всех 25 клеток:
    /// - Опыление: +15% к скорости роста за каждого ортогонального соседа другого вида (макс. +60%).
    /// - Плантация (2×2): 4 одинаковых цветка квадратом 2×2 дают +15% к цене продажи (однократно на клетку).
    /// - Подсолнух: ускоряет рост 4 ортогональных соседей на +35%.
    /// - Лаванда: увеличивает цену продажи 4 ортогональных соседей на +5%.
    /// </summary>
    public class GridSynergyEffect : ICellEffect
    {
        public const float PollinationBonusPerNeighbor = 0.15f;
        public const float MaxPollinationBonus = 0.60f;
        public const float PlantationSellBonus = 0.15f;
        public const float SunflowerGrowthBonus = 0.35f;
        public const float LavenderSellBonus = 0.05f;

        private readonly GreenhouseGrid grid;

        public GridSynergyEffect(GreenhouseGrid greenhouseGrid = null)
        {
            grid = greenhouseGrid;
        }

        public void OnPlanted(GridCell cell, IReadOnlyList<GridCell> orthogonalNeighbors)
        {
            RecalculateAll(grid != null ? grid : GreenhouseGrid.Instance);
        }

        public void OnHarvested(GridCell cell, IReadOnlyList<GridCell> orthogonalNeighbors)
        {
            RecalculateAll(grid != null ? grid : GreenhouseGrid.Instance);
        }

        public void RecalculateAll(GreenhouseGrid targetGrid)
        {
            if (targetGrid == null) return;

            int w = targetGrid.Width;
            int h = targetGrid.Height;

            // 1. Определяем клетки, входящие хотя бы в один квадрат 2×2 из одинаковых посаженных цветов (Плантация)
            var plantationCells = new HashSet<GridCell>();
            for (int x = 0; x < w - 1; x++)
            {
                for (int y = 0; y < h - 1; y++)
                {
                    GridCell c00 = targetGrid.GetCell(x, y);
                    GridCell c10 = targetGrid.GetCell(x + 1, y);
                    GridCell c01 = targetGrid.GetCell(x, y + 1);
                    GridCell c11 = targetGrid.GetCell(x + 1, y + 1);

                    if (!IsPlanted(c00) || !IsPlanted(c10) || !IsPlanted(c01) || !IsPlanted(c11))
                    {
                        continue;
                    }

                    string id = c00.CurrentPlant.Id;
                    if (c10.CurrentPlant.Id == id &&
                        c01.CurrentPlant.Id == id &&
                        c11.CurrentPlant.Id == id)
                    {
                        plantationCells.Add(c00);
                        plantationCells.Add(c10);
                        plantationCells.Add(c01);
                        plantationCells.Add(c11);
                    }
                }
            }

            // 2. Пересчитываем суммарные бонусы для каждой из 25 клеток сетки
            foreach (var cell in targetGrid.AllCells)
            {
                if (cell == null) continue;

                if (!IsPlanted(cell))
                {
                    cell.SetSynergyBonuses(0f, 0f);
                    continue;
                }

                // Созревший цветок с зафиксированным бонусом не теряет и не меняет цену при действиях соседей
                if (cell.State == PlantState.Ripe && cell.IsSellPriceLocked)
                {
                    continue;
                }

                float growthBonus = 0f;
                float priceBonus = 0f;

                // Плантация 2×2 (+15% к цене продажи, однократно)
                if (plantationCells.Contains(cell))
                {
                    priceBonus += PlantationSellBonus;
                }

                // Ортогональные соседи (строго 4: верх, низ, лево, право)
                var neighbors = targetGrid.GetOrthogonalNeighbors(cell);
                int differentSpeciesCount = 0;

                for (int i = 0; i < neighbors.Count; i++)
                {
                    GridCell neighbor = neighbors[i];
                    if (!IsPlanted(neighbor)) continue;

                    PlantData neighborPlant = neighbor.CurrentPlant;

                    // Опыление: +15% скорости за каждого соседа другого вида (макс +60%)
                    if (neighborPlant.Id != cell.CurrentPlant.Id)
                    {
                        differentSpeciesCount++;
                    }

                    // Подсолнух: +35% к скорости роста соседей
                    if (IsSunflower(neighborPlant))
                    {
                        growthBonus += SunflowerGrowthBonus;
                    }

                    // Лаванда: +5% к цене продажи соседей
                    if (IsLavender(neighborPlant))
                    {
                        priceBonus += LavenderSellBonus;
                    }
                }

                float pollination = Mathf.Min(MaxPollinationBonus, differentSpeciesCount * PollinationBonusPerNeighbor);
                growthBonus += pollination;

                cell.SetSynergyBonuses(growthBonus, priceBonus);
                if (cell.State == PlantState.Ripe && !cell.IsSellPriceLocked)
                {
                    cell.LockSellPriceBonus();
                }
            }
        }

        private static bool IsPlanted(GridCell cell)
        {
            return cell != null && cell.IsUnlocked && cell.State != PlantState.Empty && cell.CurrentPlant != null;
        }

        private static bool IsSunflower(PlantData plant)
        {
            if (plant == null) return false;
            return plant.Id.IndexOf("Sunflower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   string.Equals(plant.PlantName, "Подсолнух", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLavender(PlantData plant)
        {
            if (plant == null) return false;
            return plant.Id.IndexOf("Lavender", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   string.Equals(plant.PlantName, "Лаванда", StringComparison.OrdinalIgnoreCase);
        }
    }
}
