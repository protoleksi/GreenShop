using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// Всплывающий пузырь заказа над головой покупателя (Этап 3).
    /// Показывает иконку желаемого цветка, индикатор терпения и пометку «нет в наличии».
    /// </summary>
    public class OrderBubble : MonoBehaviour
    {
        [Header("UI Элементы")]
        [SerializeField] private GameObject bubbleRoot;
        [SerializeField] private Image plantIcon;
        [SerializeField] private GameObject patienceBarRoot;
        [SerializeField] private Image patienceFill;
        [SerializeField] private TMP_Text outOfStockLabel;
        [SerializeField] private Sprite anyFlowerSprite;
        [SerializeField] private TMP_Text questionFallbackText;

        [Header("Палитра терпения")]
        [SerializeField] private Color patienceHigh = new Color(0.29f, 0.87f, 0.50f, 1f);   // #4ade80
        [SerializeField] private Color patienceMedium = new Color(0.98f, 0.80f, 0.08f, 1f); // #facc15
        [SerializeField] private Color patienceLow = new Color(0.94f, 0.27f, 0.27f, 1f);    // #ef4444
        [SerializeField] private Color anyFlowerColor = new Color(0.98f, 0.85f, 0.35f, 1f);

        private PlantData currentPlant;
        private float totalDuration = 25f;
        private bool showPatienceBar = false;

        public bool IsVisible => bubbleRoot != null && bubbleRoot.activeSelf;
        public PlantData CurrentOrder => currentPlant;
        public bool IsAnyFlowerOrder { get; private set; }

        private void Awake()
        {
            if (bubbleRoot == null)
            {
                bubbleRoot = gameObject;
            }
            if (patienceBarRoot == null && patienceFill != null && patienceFill.transform.parent != null)
            {
                patienceBarRoot = patienceFill.transform.parent.gameObject;
            }
        }

        public void Show(PlantData plant, float duration, bool inStock)
        {
            Show(plant, duration, inStock, false, false);
        }

        public void Show(PlantData plant, float duration, bool inStock, bool isAnyFlower, bool patienceEnabled = false)
        {
            showPatienceBar = patienceEnabled;
            IsAnyFlowerOrder = isAnyFlower;
            currentPlant = isAnyFlower ? null : plant;
            totalDuration = Mathf.Max(0.1f, duration);

            if (isAnyFlower)
            {
                if (anyFlowerSprite != null)
                {
                    if (plantIcon != null)
                    {
                        plantIcon.gameObject.SetActive(true);
                        plantIcon.sprite = anyFlowerSprite;
                        plantIcon.preserveAspect = true;
                        plantIcon.color = anyFlowerColor;
                    }
                    if (questionFallbackText != null)
                    {
                        questionFallbackText.gameObject.SetActive(false);
                    }
                }
                else
                {
                    if (plantIcon != null)
                    {
                        plantIcon.gameObject.SetActive(false);
                    }
                    if (questionFallbackText != null)
                    {
                        questionFallbackText.gameObject.SetActive(true);
                        questionFallbackText.text = "?";
                    }
                }
            }
            else if (plantIcon != null && plant != null)
            {
                plantIcon.gameObject.SetActive(true);
                if (questionFallbackText != null)
                {
                    questionFallbackText.gameObject.SetActive(false);
                }

                Sprite orderSprite = plant.GrownSprite != null ? plant.GrownSprite : plant.Icon;
                if (orderSprite != null)
                {
                    plantIcon.sprite = orderSprite;
                    plantIcon.preserveAspect = true;
                    plantIcon.color = Color.white;
                }
                else
                {
                    plantIcon.sprite = null;
                    plantIcon.color = plant.PlantColor;
                }
            }

            UpdateProgress(totalDuration, totalDuration, inStock);

            if (bubbleRoot != null)
            {
                bubbleRoot.SetActive(true);
            }
        }

        public void UpdateProgress(float currentPatience, float maxPatience, bool inStock)
        {
            if (patienceBarRoot == null && patienceFill != null && patienceFill.transform.parent != null)
            {
                patienceBarRoot = patienceFill.transform.parent.gameObject;
            }
            if (patienceBarRoot != null)
            {
                patienceBarRoot.SetActive(showPatienceBar);
            }

            if (showPatienceBar && patienceFill != null)
            {
                float progress = Mathf.Clamp01(currentPatience / Mathf.Max(0.1f, maxPatience));
                patienceFill.fillAmount = progress;

                // Плавная смена цвета: Зеленый -> Желтый -> Красный
                Color fillColor;
                if (progress > 0.5f)
                {
                    float t = (progress - 0.5f) * 2f;
                    fillColor = Color.Lerp(patienceMedium, patienceHigh, t);
                }
                else
                {
                    float t = progress * 2f;
                    fillColor = Color.Lerp(patienceLow, patienceMedium, t);
                }
                patienceFill.color = fillColor;
            }

            if (outOfStockLabel != null)
            {
                // Пометка «нет в наличии» видна только если цветка нет на витрине
                outOfStockLabel.gameObject.SetActive(!inStock);
            }
        }

        public void Hide()
        {
            currentPlant = null;
            if (bubbleRoot != null)
            {
                bubbleRoot.SetActive(false);
            }
        }
    }
}
