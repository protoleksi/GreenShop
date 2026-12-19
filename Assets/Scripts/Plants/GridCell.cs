using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreenShop
{
    public enum PlantState
    {
        Empty = 0,
        Growing = 1,
        NeedsWater = 2,
        Ripe = 3
    }

    public enum CellHighlight
    {
        None = 0,
        Valid = 1,
        Invalid = 2
    }

    /// <summary>
    /// Модель клетки оранжереи (GridCell).
    /// Реализует CanApply(item), Apply(item), SetHighlight(highlight) и стейт-машину растения:
    /// Empty -> Growing -> NeedsWater -> Growing -> Ripe.
    /// Под клеткой размещается полоска времени TimeBar (154x24 px).
    /// </summary>
    public class GridCell : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IDropHandler
    {
        [Header("Координаты в сетке")]
        [SerializeField] private int gridX;
        [SerializeField] private int gridY;
        [SerializeField] private bool isUnlocked;

        [Header("UI Ссылки")]
        [SerializeField] private Image cellBackground;
        [SerializeField] private Image highlightBorder;
        [SerializeField] private Image emptyMoundVisual;
        [SerializeField] private Image plantVisual;
        [SerializeField] private TimeBar timeBar;
        [SerializeField] private GameObject lockOverlay;
        [SerializeField] private GameObject synergyBadgeRoot;
        [SerializeField] private TMP_Text synergyBadgeText;
        [SerializeField] private TMP_Text cellPriceText;
        [SerializeField] private GameObject fertilizerPriceRoot;
        [SerializeField] private TMP_Text fertilizerPriceText;

        [Header("Цвета подсветки")]
        [SerializeField] private Color highlightValidColor = new Color(0.30f, 0.85f, 0.40f, 0.90f);
        [SerializeField] private Color highlightInvalidColor = new Color(0.95f, 0.25f, 0.25f, 0.90f);
        [SerializeField] private Color defaultCellColor = new Color(0f, 0f, 0f, 0f);
        [SerializeField] private Color lockedCellColor = new Color(0f, 0f, 0f, 0f);

        private PlantState state = PlantState.Empty;
        private PlantData currentPlant;
        private float growthProgress = 0f;
        private float elapsedGrowthTime = 0f;
        private bool hasBeenWatered = false;
        private int wateringsCompleted = 0;
        private float nextWaterAt = float.MaxValue;
        private int fertilizeCount = 0;
        private float growthSpeedMultiplier = 1f;
        private float synergyGrowthBonus = 0f;
        private float synergySellPriceBonus = 0f;
        private bool isSellPriceLocked = false;

        public int X => gridX;
        public int Y => gridY;
        public bool IsUnlocked => isUnlocked;
        public PlantState State => state;
        public PlantData CurrentPlant => currentPlant;
        public float GrowthProgress => growthProgress;
        public int FertilizeCount => fertilizeCount;
        public TimeBar TimeBarComponent => timeBar;
        public float SynergyGrowthBonus => synergyGrowthBonus;
        public float SynergySellPriceBonus => synergySellPriceBonus;
        public bool IsSellPriceLocked => isSellPriceLocked;
        public float EffectiveGrowthSpeedMultiplier => Mathf.Max(0.1f, growthSpeedMultiplier * (1f + synergyGrowthBonus));
        public int LastHarvestedSellPrice { get; private set; }

        public event Action<GridCell> StateChanged;
        public event Action<GridCell> CellClicked;

        private void OnEnable()
        {
            InteractionController.HandItemChanged -= OnHandItemChanged;
            InteractionController.HandItemChanged += OnHandItemChanged;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged -= OnCoinsChanged;
                GameManager.Instance.CoinsChanged += OnCoinsChanged;
            }
        }

        private void OnDisable()
        {
            InteractionController.HandItemChanged -= OnHandItemChanged;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged -= OnCoinsChanged;
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged -= OnCoinsChanged;
                GameManager.Instance.CoinsChanged += OnCoinsChanged;
            }
            if (!isUnlocked)
            {
                state = PlantState.Empty;
            }
            UpdateVisuals();
            SetHighlight(CellHighlight.None);
        }

        private void OnHandItemChanged(ItemInHand _) => UpdateFertilizerPriceBadge();
        private void OnCoinsChanged(double _) => UpdateFertilizerPriceBadge();

        private void Update()
        {
            if (!isUnlocked || currentPlant == null) return;

            if (state == PlantState.Growing)
            {
                float speedMult = EffectiveGrowthSpeedMultiplier;
                float baseGrowTime = Mathf.Max(0.1f, currentPlant.GrowTime);

                // Запрос полива
                if (currentPlant.NeedsWaterTime > 0f && elapsedGrowthTime >= nextWaterAt && nextWaterAt < baseGrowTime - 0.1f)
                {
                    state = PlantState.NeedsWater;
                    UpdateVisuals();
                    StateChanged?.Invoke(this);
                    return;
                }

                elapsedGrowthTime += Time.deltaTime * speedMult;
                growthProgress = Mathf.Clamp01(elapsedGrowthTime / baseGrowTime);
                float remainingSec = Mathf.Max(0f, (baseGrowTime - elapsedGrowthTime) / speedMult);

                if (timeBar != null)
                {
                    timeBar.SetGrowing(growthProgress, remainingSec);
                }

                if (plantVisual != null)
                {
                    float scale = Mathf.Lerp(0.75f, 1.0f, growthProgress);
                    plantVisual.transform.localScale = new Vector3(scale, scale, 1f);
                }

                if (growthProgress >= 1f)
                {
                    state = PlantState.Ripe;
                    LockSellPriceBonus();
                    UpdateVisuals();
                    StateChanged?.Invoke(this);
                }
            }
        }

        public void Initialize(int x, int y, bool unlocked)
        {
            gridX = x;
            gridY = y;
            isUnlocked = unlocked;
            synergyGrowthBonus = 0f;
            synergySellPriceBonus = 0f;
            isSellPriceLocked = false;
            state = PlantState.Empty;
            UpdateVisuals();
        }

        public void Unlock()
        {
            if (isUnlocked) return;
            isUnlocked = true;
            synergyGrowthBonus = 0f;
            synergySellPriceBonus = 0f;
            isSellPriceLocked = false;
            state = PlantState.Empty;
            UpdateVisuals();
            StateChanged?.Invoke(this);
        }

        /// <summary>
        /// Проверка, применим ли предмет в руке к данной клетке.
        /// Возвращает false и понятную причину, если действие недопустимо.
        /// </summary>
        public bool CanApply(ItemInHand item, out string reason)
        {
            reason = string.Empty;

            if (!isUnlocked)
            {
                reason = "Клетка заблокирована";
                return false;
            }

            switch (item.Type)
            {
                case HandItemType.Seed:
                    if (state != PlantState.Empty)
                    {
                        reason = "Клетка уже занята";
                        return false;
                    }
                    if (item.Plant == null)
                    {
                        reason = "Семя не выбрано";
                        return false;
                    }
                    if (GameManager.Instance != null && GameManager.Instance.Coins < item.Plant.SeedPrice)
                    {
                        reason = $"Не хватает монет ({item.Plant.SeedPrice} монет)";
                        return false;
                    }
                    return true;

                case HandItemType.WateringCan:
                    if (state != PlantState.NeedsWater)
                    {
                        reason = (state == PlantState.Empty) ? "В клетке ничего не растёт" : "Растению не нужна вода";
                        return false;
                    }
                    return true;

                case HandItemType.Fertilizer:
                    if (state != PlantState.Growing)
                    {
                        reason = (state == PlantState.Ripe) ? "Растение уже созрело" :
                                 (state == PlantState.NeedsWater) ? "Сначала полейте растение" : "Удобрять можно только растущее растение";
                        return false;
                    }
                    if (currentPlant != null)
                    {
                        int fertCost = currentPlant.FertilizerCost;
                        if (GameManager.Instance != null && GameManager.Instance.Coins < fertCost)
                        {
                            reason = $"Не хватает монет на удобрение ({fertCost} монет)";
                            return false;
                        }
                    }
                    int maxFert = GreenhouseGrid.Instance?.Config != null ? GreenhouseGrid.Instance.Config.maxFertilizerPerPlant : 1;
                    if (fertilizeCount >= maxFert)
                    {
                        reason = "Растение уже удобрено";
                        return false;
                    }
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Применить предмет из руки к клетке (посадка, полив, удобрение).
        /// </summary>
        public bool Apply(ItemInHand item)
        {
            if (!CanApply(item, out string reason))
            {
                InteractionController.Instance?.ShowFloatingFeedback(reason);
                SetHighlight(CellHighlight.Invalid);
                return false;
            }

            switch (item.Type)
            {
                case HandItemType.Seed:
                    int seedCost = item.Plant.SeedPrice;
                    if (GameManager.Instance != null && !GameManager.Instance.TrySpendCoins(seedCost))
                    {
                        InteractionController.Instance?.ShowFloatingFeedback($"Не хватает монет ({seedCost} монет)");
                        return false;
                    }
                    return Plant(item.Plant);

                case HandItemType.WateringCan:
                    return Water();

                case HandItemType.Fertilizer:
                    int fertCost = currentPlant != null ? currentPlant.FertilizerCost : 1;
                    if (GameManager.Instance != null && !GameManager.Instance.TrySpendCoins(fertCost))
                    {
                        InteractionController.Instance?.ShowFloatingFeedback($"Не хватает монет ({fertCost} монет)");
                        return false;
                    }
                    float baseCut = GreenhouseGrid.Instance?.Config != null ? GreenhouseGrid.Instance.Config.defaultFertilizerCutPercent : 0.15f;
                    float bonusCut = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetFertilizerCutBonus() : 0f;
                    return Fertilize(baseCut + bonusCut);

                default:
                    return false;
            }
        }

        public bool Plant(PlantData plant)
        {
            if (!isUnlocked || state != PlantState.Empty || plant == null)
            {
                return false;
            }

            currentPlant = plant;
            growthProgress = 0f;
            elapsedGrowthTime = 0f;
            hasBeenWatered = false;
            wateringsCompleted = 0;
            nextWaterAt = (plant.NeedsWaterTime > 0f && plant.NeedsWaterTime < plant.GrowTime - 0.1f)
                ? plant.NeedsWaterTime
                : float.MaxValue;
            fertilizeCount = 0;
            synergyGrowthBonus = 0f;
            synergySellPriceBonus = 0f;
            isSellPriceLocked = false;
            state = PlantState.Growing;

            UpdateVisuals();
            StateChanged?.Invoke(this);
            PlantEvents.TriggerPlanted(this, plant);
            return true;
        }

        public bool Water()
        {
            if (!isUnlocked || state != PlantState.NeedsWater || currentPlant == null)
            {
                return false;
            }

            wateringsCompleted++;
            hasBeenWatered = true;
            if (currentPlant.RepeatWatering && currentPlant.NeedsWaterTime > 0f)
            {
                nextWaterAt = (wateringsCompleted + 1) * currentPlant.NeedsWaterTime;
            }
            else
            {
                nextWaterAt = float.MaxValue;
            }
            state = PlantState.Growing;

            UpdateVisuals();
            StateChanged?.Invoke(this);
            PlantEvents.TriggerWatered(this, currentPlant);
            return true;
        }

        public bool Fertilize(float cutPercent)
        {
            if (!isUnlocked || state != PlantState.Growing || currentPlant == null)
            {
                return false;
            }

            float baseGrowTime = Mathf.Max(0.1f, currentPlant.GrowTime);
            float remainingProgressTime = Mathf.Max(0f, baseGrowTime - elapsedGrowthTime);
            float timeCut = remainingProgressTime * Mathf.Clamp01(cutPercent);

            elapsedGrowthTime += timeCut;
            growthProgress = Mathf.Clamp01(elapsedGrowthTime / baseGrowTime);
            fertilizeCount++;

            if (growthProgress >= 1f)
            {
                state = PlantState.Ripe;
                LockSellPriceBonus();
            }

            UpdateVisuals();
            StateChanged?.Invoke(this);
            PlantEvents.TriggerFertilized(this, currentPlant);
            return true;
        }

        public PlantData Harvest()
        {
            if (!isUnlocked || state != PlantState.Ripe || currentPlant == null)
            {
                return null;
            }

            // Фиксируем итоговую цену цветка с учётом синергий клетки до сброса состояния
            LastHarvestedSellPrice = GetCalculatedSellPrice();

            PlantData harvested = currentPlant;
            currentPlant = null;
            growthProgress = 0f;
            elapsedGrowthTime = 0f;
            hasBeenWatered = false;
            wateringsCompleted = 0;
            nextWaterAt = float.MaxValue;
            fertilizeCount = 0;
            synergyGrowthBonus = 0f;
            synergySellPriceBonus = 0f;
            isSellPriceLocked = false;
            state = PlantState.Empty;

            UpdateVisuals();
            StateChanged?.Invoke(this);
            PlantEvents.TriggerHarvested(this, harvested);
            return harvested;
        }

        public void SetSpeedMultiplier(float mult)
        {
            growthSpeedMultiplier = Mathf.Max(0.1f, mult);
            UpdateVisuals();
        }

        public void LockSellPriceBonus()
        {
            if (state == PlantState.Ripe && currentPlant != null)
            {
                isSellPriceLocked = true;
            }
        }

        public void SetSynergyBonuses(float growthBonus, float sellPriceBonus)
        {
            if (state == PlantState.Ripe && isSellPriceLocked)
            {
                return;
            }

            synergyGrowthBonus = Mathf.Max(0f, growthBonus);
            synergySellPriceBonus = Mathf.Max(0f, sellPriceBonus);
            UpdateSynergyVisuals();
            if (state == PlantState.Growing && timeBar != null && currentPlant != null)
            {
                float speedMult = EffectiveGrowthSpeedMultiplier;
                float rem = Mathf.Max(0f, (Mathf.Max(0.1f, currentPlant.GrowTime) - elapsedGrowthTime) / speedMult);
                timeBar.SetGrowing(growthProgress, rem);
            }
        }

        public int GetCalculatedSellPrice()
        {
            if (currentPlant == null) return 0;
            return Mathf.Max(1, Mathf.RoundToInt(currentPlant.SellPrice * (1f + synergySellPriceBonus)));
        }

        public string GetSynergySummaryText()
        {
            if (!isUnlocked || state == PlantState.Empty || currentPlant == null)
                return string.Empty;

            bool hasGrowth = synergyGrowthBonus > 0.001f;
            bool hasPrice = synergySellPriceBonus > 0.001f;

            if (!hasGrowth && !hasPrice)
                return string.Empty;

            string growthStr = hasGrowth ? $"x{(1f + synergyGrowthBonus).ToString("0.##", CultureInfo.InvariantCulture)} рост" : string.Empty;
            string priceStr = hasPrice ? $"+{Mathf.RoundToInt(synergySellPriceBonus * 100f)}% цена" : string.Empty;

            if (hasGrowth && hasPrice)
                return $"{growthStr}  {priceStr}";

            return hasGrowth ? growthStr : priceStr;
        }

        public void SetHighlight(CellHighlight highlight)
        {
            if (highlightBorder == null) return;

            switch (highlight)
            {
                case CellHighlight.None:
                    highlightBorder.gameObject.SetActive(false);
                    break;
                case CellHighlight.Valid:
                    highlightBorder.gameObject.SetActive(true);
                    highlightBorder.color = highlightValidColor;
                    break;
                case CellHighlight.Invalid:
                    highlightBorder.gameObject.SetActive(true);
                    highlightBorder.color = highlightInvalidColor;
                    break;
            }
        }

        public void UpdateVisuals()
        {
            if (lockOverlay != null)
            {
                lockOverlay.SetActive(!isUnlocked);
            }

            if (cellBackground != null)
            {
                cellBackground.color = isUnlocked ? defaultCellColor : lockedCellColor;
            }

            if (!isUnlocked || state == PlantState.Empty)
            {
                if (emptyMoundVisual != null) emptyMoundVisual.gameObject.SetActive(isUnlocked);
                if (plantVisual != null) plantVisual.gameObject.SetActive(false);
                if (timeBar != null) timeBar.SetHidden();
                UpdateSynergyVisuals();
                return;
            }

            if (emptyMoundVisual != null) emptyMoundVisual.gameObject.SetActive(false);

            switch (state)
            {
                case PlantState.Growing:
                    if (plantVisual != null)
                    {
                        plantVisual.gameObject.SetActive(true);
                        Sprite growingSp = currentPlant != null ? currentPlant.GrowingSprite : null;
                        plantVisual.sprite = growingSp;
                        plantVisual.preserveAspect = true;
                        plantVisual.color = growingSp != null ? Color.white : (currentPlant != null ? currentPlant.PlantColor : Color.white);
                        float scale = Mathf.Lerp(0.75f, 1.0f, growthProgress);
                        plantVisual.transform.localScale = new Vector3(scale, scale, 1f);
                    }
                    if (timeBar != null && currentPlant != null)
                    {
                        float speedMult = EffectiveGrowthSpeedMultiplier;
                        float rem = Mathf.Max(0f, (Mathf.Max(0.1f, currentPlant.GrowTime) - elapsedGrowthTime) / speedMult);
                        timeBar.SetGrowing(growthProgress, rem);
                    }
                    break;

                case PlantState.NeedsWater:
                    if (plantVisual != null)
                    {
                        plantVisual.gameObject.SetActive(true);
                        Sprite waterSp = currentPlant != null ? currentPlant.GrowingSprite : null;
                        plantVisual.sprite = waterSp;
                        plantVisual.preserveAspect = true;
                        plantVisual.color = waterSp != null ? new Color(0.84f, 0.90f, 1f, 1f) : (currentPlant != null ? currentPlant.PlantColor : Color.white);
                    }
                    if (timeBar != null)
                    {
                        timeBar.SetNeedsWater(growthProgress);
                    }
                    break;

                case PlantState.Ripe:
                    if (plantVisual != null)
                    {
                        plantVisual.gameObject.SetActive(true);
                        Sprite ripeSp = currentPlant != null ? currentPlant.RipeSprite : null;
                        plantVisual.sprite = ripeSp;
                        plantVisual.preserveAspect = true;
                        plantVisual.transform.localScale = Vector3.one;
                        plantVisual.color = ripeSp != null ? Color.white : (currentPlant != null ? currentPlant.PlantColor : Color.white);
                    }
                    if (timeBar != null)
                    {
                        timeBar.SetRipe();
                    }
                    break;
            }

            UpdateSynergyVisuals();
        }

        private void UpdateSynergyVisuals()
        {
            string summary = GetSynergySummaryText();
            bool showBadge = !string.IsNullOrEmpty(summary);

            if (synergyBadgeRoot != null)
            {
                synergyBadgeRoot.SetActive(showBadge);
            }
            if (synergyBadgeText != null && showBadge)
            {
                synergyBadgeText.text = summary;
            }

            if (cellPriceText != null)
            {
                bool showPrice = isUnlocked && state != PlantState.Empty && currentPlant != null;
                cellPriceText.gameObject.SetActive(showPrice);
                if (showPrice)
                {
                    int calcPrice = GetCalculatedSellPrice();
                    bool hasBonus = synergySellPriceBonus > 0.001f;
                    cellPriceText.text = hasBonus ? $"<color=#4ade80>{calcPrice}</color>" : $"{calcPrice}";
                }
            }

            UpdateFertilizerPriceBadge();
        }

        public void UpdateFertilizerPriceBadge()
        {
            if (fertilizerPriceRoot == null && fertilizerPriceText == null) return;

            bool holdingFertilizer = InteractionController.Instance != null
                && InteractionController.Instance.CurrentItem.Type == HandItemType.Fertilizer;
            int maxFert = GreenhouseGrid.Instance?.Config != null ? GreenhouseGrid.Instance.Config.maxFertilizerPerPlant : 1;
            bool canFertilizeHere = holdingFertilizer
                && isUnlocked
                && state == PlantState.Growing
                && currentPlant != null
                && fertilizeCount < maxFert;

            if (fertilizerPriceRoot != null)
            {
                fertilizerPriceRoot.SetActive(canFertilizeHere);
            }
            else if (fertilizerPriceText != null)
            {
                fertilizerPriceText.gameObject.SetActive(canFertilizeHere);
            }

            if (canFertilizeHere && fertilizerPriceText != null)
            {
                int cost = currentPlant.FertilizerCost;
                bool canAfford = GameManager.Instance == null || GameManager.Instance.Coins >= cost;
                fertilizerPriceText.text = cost.ToString();
                fertilizerPriceText.color = canAfford
                    ? new Color(1f, 0.90f, 0.42f, 1f)
                    : new Color(0.97f, 0.36f, 0.36f, 1f);
            }
        }

        public GridCellSaveData CaptureSaveData()
        {
            float remaining = 0f;
            if (isUnlocked && currentPlant != null && (state == PlantState.Growing || state == PlantState.NeedsWater))
            {
                remaining = Mathf.Max(0f, currentPlant.GrowTime - elapsedGrowthTime);
            }

            bool saveLocked = isUnlocked && state == PlantState.Ripe && currentPlant != null && isSellPriceLocked;
            return new GridCellSaveData
            {
                x = gridX,
                y = gridY,
                isUnlocked = isUnlocked,
                plantId = currentPlant != null ? currentPlant.Id : string.Empty,
                state = (int)state,
                remainingGrowthSeconds = remaining,
                wateringsCompleted = wateringsCompleted,
                fertilizeCount = fertilizeCount,
                hasLockedSellPriceBonus = saveLocked,
                lockedSellPriceBonus = saveLocked ? synergySellPriceBonus : 0f
            };
        }

        public void ApplySaveData(GridCellSaveData data, PlantDatabase db)
        {
            if (data == null) return;

            isUnlocked = data.isUnlocked;
            wateringsCompleted = Mathf.Max(0, data.wateringsCompleted);
            fertilizeCount = Mathf.Max(0, data.fertilizeCount);
            hasBeenWatered = wateringsCompleted > 0;
            synergyGrowthBonus = 0f;
            synergySellPriceBonus = 0f;
            isSellPriceLocked = false;

            PlantData plant = (!string.IsNullOrEmpty(data.plantId) && db != null) ? db.GetById(data.plantId) : null;
            if (!isUnlocked || plant == null || data.state == (int)PlantState.Empty)
            {
                currentPlant = null;
                state = PlantState.Empty;
                growthProgress = 0f;
                elapsedGrowthTime = 0f;
                nextWaterAt = float.MaxValue;
                UpdateVisuals();
                return;
            }

            currentPlant = plant;
            float baseGrowTime = Mathf.Max(0.1f, plant.GrowTime);
            state = (PlantState)Mathf.Clamp(data.state, 0, 3);

            if (state == PlantState.Ripe)
            {
                elapsedGrowthTime = baseGrowTime;
                growthProgress = 1f;
                nextWaterAt = float.MaxValue;
                if (data.hasLockedSellPriceBonus)
                {
                    synergySellPriceBonus = Mathf.Max(0f, data.lockedSellPriceBonus);
                    isSellPriceLocked = true;
                }
            }
            else
            {
                elapsedGrowthTime = Mathf.Clamp(baseGrowTime - Mathf.Max(0f, data.remainingGrowthSeconds), 0f, baseGrowTime);
                growthProgress = Mathf.Clamp01(elapsedGrowthTime / baseGrowTime);
                if (plant.NeedsWaterTime > 0f && (plant.RepeatWatering || wateringsCompleted == 0))
                {
                    float candidate = (wateringsCompleted + 1) * plant.NeedsWaterTime;
                    nextWaterAt = candidate < baseGrowTime - 0.1f ? candidate : float.MaxValue;
                }
                else
                {
                    nextWaterAt = float.MaxValue;
                }
            }

            UpdateVisuals();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (!isUnlocked)
            {
                InteractionController.Instance?.ShowFloatingFeedback("Клетка заблокирована. Откройте в Дереве улучшений!");
                return;
            }

            CellClicked?.Invoke(this);
            InteractionController.Instance?.OnCellClicked(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            InteractionController.Instance?.OnCellPointerEnter(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            InteractionController.Instance?.OnCellPointerExit(this);
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (!isUnlocked) return;
            InteractionController.Instance?.OnCellDrop(this);
        }
    }
}
