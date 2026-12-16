using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreenShop
{
    public enum UpgradeNodeState
    {
        Locked = 0,
        Available = 1,
        Purchased = 2
    }

    /// <summary>
    /// Представление отдельного узла на карте Дерева улучшений (UpgradeNodeView).
    /// Круг диаметром 85 px (корневой 100 px), меняющий цвет и иконку по состоянию:
    /// Locked (серый), Available (зелёный контур, покупка по клику), Purchased (зелёный круг, цветок в горшке).
    /// </summary>
    public class UpgradeNodeView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Данные узла")]
        [SerializeField] private TreeNodeData data;
        [SerializeField] private UpgradeNodeState state = UpgradeNodeState.Locked;
        [SerializeField] private int currentLevel = 0;

        [Header("UI Ссылки")]
        [SerializeField] private RectTransform rectTransform;
        [SerializeField] private Image bgImage;
        [SerializeField] private Image ringImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image lockIcon;
        [SerializeField] private List<Image> levelSegmentImages = new List<Image>();

        [Header("Спрайты")]
        [SerializeField] private Sprite purchasedIcon;
        [SerializeField] private Sprite grayIcon;

        [Header("Стили")]
        [SerializeField] private TreeStyle style;

        private Coroutine shakeRoutine;
        private Vector2 originalPosition;

        public TreeNodeData Data => data;
        public UpgradeNodeState State => state;
        public int CurrentLevel => currentLevel;
        public bool IsPurchased => state == UpgradeNodeState.Purchased;
        public bool IsAvailable => state == UpgradeNodeState.Available;
        public RectTransform RectTransform => rectTransform != null ? rectTransform : (rectTransform = GetComponent<RectTransform>());

        private void Awake()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            originalPosition = rectTransform.anchoredPosition;
        }

        public void Setup(TreeNodeData nodeData, UpgradeNodeState nodeState, TreeStyle treeStyle, Sprite flowerPotSprite, Sprite grayFlowerSprite)
        {
            data = nodeData;
            state = nodeState;
            style = treeStyle;
            purchasedIcon = flowerPotSprite;
            grayIcon = grayFlowerSprite;

            UpdateVisuals();
        }

        public void SetState(UpgradeNodeState newState, int level = 0)
        {
            state = newState;
            currentLevel = level;
            UpdateVisuals();
        }

        public void UpdateVisuals()
        {
            if (data == null) return;

            bool isRoot = data.id == "root";
            float diameter = isRoot ? (style != null ? style.rootNodeDiameter : 94f) : (style != null ? style.nodeDiameter : 94f);
            if (rectTransform != null)
            {
                rectTransform.sizeDelta = new Vector2(diameter, diameter);
            }

            bool hasFullCircleSprites = !isRoot && data.customIcon == null && purchasedIcon != null && grayIcon != null;
            float levelFraction = (data.MaxLevel > 1) ? Mathf.Clamp01((float)currentLevel / data.MaxLevel) : (state == UpgradeNodeState.Purchased ? 1f : 0f);

            // Фоновый круг / готовый спрайт узла из Figma
            if (bgImage != null)
            {
                if (isRoot)
                {
                    if (style != null && style.rootNodeSprite != null)
                    {
                        bgImage.sprite = style.rootNodeSprite;
                        bgImage.color = Color.white;
                    }
                    else
                    {
                        bgImage.color = style != null ? style.lockedNodeBgColor : new Color(0.46f, 0.46f, 0.46f, 1f);
                    }
                }
                else if (hasFullCircleSprites)
                {
                    bool isLockedZero = state == UpgradeNodeState.Locked && currentLevel == 0;
                    bgImage.sprite = isLockedZero ? grayIcon : purchasedIcon;
                    if (isLockedZero)
                    {
                        bgImage.color = Color.white;
                    }
                    else if (state == UpgradeNodeState.Purchased)
                    {
                        bgImage.color = Color.white;
                    }
                    else if (levelFraction > 0f)
                    {
                        bgImage.color = Color.Lerp(new Color(0.80f, 0.80f, 0.80f, 1f), Color.white, levelFraction);
                    }
                    else
                    {
                        bgImage.color = new Color(0.96f, 0.96f, 0.96f, 0.94f);
                    }
                }
                else
                {
                    Color baseBg = style != null ? style.lockedNodeBgColor : new Color(0.46f, 0.46f, 0.46f, 1f);
                    Color purchasedBg = style != null ? style.purchasedNodeBgColor : new Color(0.22f, 0.56f, 0.24f, 1f);
                    if (state == UpgradeNodeState.Purchased) bgImage.color = purchasedBg;
                    else if (levelFraction > 0f) bgImage.color = Color.Lerp(baseBg, purchasedBg, levelFraction);
                    else bgImage.color = baseBg;
                }
            }

            // Контурное кольцо (Available — подсвечивает доступный узел, включая 0-й уровень многоуровневого)
            if (ringImage != null)
            {
                if (state == UpgradeNodeState.Available && !data.isPlaceholder &&
                    (levelSegmentImages == null || levelSegmentImages.Count == 0 || currentLevel == 0))
                {
                    ringImage.gameObject.SetActive(true);
                    ringImage.color = style != null ? style.availableNodeBorderColor : new Color(0.18f, 0.82f, 0.35f, 1f);
                }
                else
                {
                    ringImage.gameObject.SetActive(false);
                }
            }

            // Сегменты многоуровневого кольца прогресса
            if (levelSegmentImages != null && levelSegmentImages.Count > 0)
            {
                Color activeSegColor = style != null ? style.availableNodeBorderColor : new Color(0.18f, 0.82f, 0.35f, 1f);
                Color inactiveSegColor = state == UpgradeNodeState.Available
                    ? new Color(0.28f, 0.20f, 0.14f, 0.92f)
                    : new Color(0.45f, 0.38f, 0.32f, 0.65f);

                for (int i = 0; i < levelSegmentImages.Count; i++)
                {
                    if (levelSegmentImages[i] == null) continue;
                    bool filled = (state == UpgradeNodeState.Purchased) || (i < currentLevel);
                    levelSegmentImages[i].color = filled ? activeSegColor : inactiveSegColor;
                }
            }

            // Иконка узла (скрыта, если используется цельный кружок Figma на bgImage)
            if (iconImage != null)
            {
                if (isRoot || hasFullCircleSprites)
                {
                    iconImage.gameObject.SetActive(false);
                }
                else
                {
                    Color progressiveTint = (data.MaxLevel > 1 && currentLevel > 0 && state != UpgradeNodeState.Purchased)
                        ? Color.Lerp(new Color(0.55f, 0.55f, 0.55f, 1f), Color.white, levelFraction)
                        : Color.white;

                    if (data.customIcon != null)
                    {
                        iconImage.sprite = data.customIcon;
                        iconImage.color = (state == UpgradeNodeState.Purchased) ? Color.white : (currentLevel > 0 ? progressiveTint : Color.gray);
                        iconImage.gameObject.SetActive(true);
                    }
                    else if (state == UpgradeNodeState.Purchased || currentLevel > 0)
                    {
                        if (purchasedIcon != null) iconImage.sprite = purchasedIcon;
                        iconImage.color = (state == UpgradeNodeState.Purchased) ? Color.white : progressiveTint;
                        iconImage.gameObject.SetActive(true);
                    }
                    else
                    {
                        if (grayIcon != null) iconImage.sprite = grayIcon;
                        iconImage.color = Color.white;
                        iconImage.gameObject.SetActive(!data.isPlaceholder);
                    }
                }
            }

            // Значок замка (скрыт для root и заглушек; если иконка уже отражает серый статус, замок только для явно заблокированных)
            if (lockIcon != null)
            {
                lockIcon.gameObject.SetActive(state == UpgradeNodeState.Locked && !isRoot && !data.isPlaceholder && grayIcon == null);
            }
        }

        public void PlayShakeAnimation()
        {
            if (shakeRoutine != null)
            {
                StopCoroutine(shakeRoutine);
                if (rectTransform != null) rectTransform.anchoredPosition = originalPosition;
            }
            shakeRoutine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            float elapsed = 0f;
            float duration = 0.35f;
            float magnitude = 7f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float offset = Mathf.Sin(elapsed * 45f) * magnitude * (1f - elapsed / duration);
                if (rectTransform != null)
                {
                    rectTransform.anchoredPosition = originalPosition + new Vector2(offset, 0f);
                }
                yield return null;
            }

            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = originalPosition;
            }
            shakeRoutine = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            if (data == null) return;

            if (data.isPlaceholder)
            {
                UpgradeMapView.Instance?.ShowFloatingFeedback("Это улучшение станет доступно в следующих обновлениях!");
                return;
            }

            if (state == UpgradeNodeState.Purchased)
            {
                // Уже куплено
                return;
            }

            if (state == UpgradeNodeState.Available)
            {
                bool success = UpgradeMapView.Instance != null && UpgradeMapView.Instance.TryBuyNode(this);
                if (!success)
                {
                    PlayShakeAnimation();
                }
            }
            else
            {
                // Заблокирован
                UpgradeMapView.Instance?.ShowFloatingFeedback("Сначала откройте предыдущее улучшение в ветке!");
                PlayShakeAnimation();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            UpgradeMapView.Instance?.ShowTooltip(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            UpgradeMapView.Instance?.HideTooltip();
        }
    }
}
