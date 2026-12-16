using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Стили оформления Дерева улучшений (TreeStyle).
    /// Вынесены в ScriptableObject, чтобы художник мог настраивать палитру и размеры без правки кода.
    /// </summary>
    [CreateAssetMenu(fileName = "TreeStyle", menuName = "GreenShop/TreeStyle")]
    public class TreeStyle : ScriptableObject
    {
        [Header("Цвета регионов фона")]
        public Color growthBgColor = new Color(0.247f, 0.486f, 0.255f, 1f); // #3F7C41 (зеленый регион РОСТ)
        public Color neutralBgColor = new Color(0.741f, 0.741f, 0.741f, 1f); // #BDBDBD (серый регион УЮТ)
        public Color tradeBgColor = new Color(0.918f, 0.898f, 0.353f, 1f); // #EAE55A (жёлтый регион ТОРГОВЛЯ)
        public Color dividingLineColor = new Color(0.12f, 0.12f, 0.12f, 0.90f); // диагональные разделители

        [Header("Цвета узлов")]
        public Color lockedNodeBgColor = new Color(0.46f, 0.46f, 0.46f, 1f); // #757575
        public Color lockedNodeBorderColor = new Color(0.16f, 0.16f, 0.16f, 1f);
        public Color availableNodeBorderColor = new Color(0.18f, 0.82f, 0.35f, 1f);
        public Color purchasedNodeBgColor = new Color(0.22f, 0.56f, 0.24f, 1f); // #388E3C

        [Header("Цвета линий связей")]
        public Color connectionLineNormal = new Color(0.55f, 0.39f, 0.25f, 0.65f);
        public Color connectionLinePurchased = new Color(0.36f, 0.68f, 0.30f, 0.95f);

        [Header("Геометрия")]
        public float normalNodeDiameter = 94f;
        public float nodeDiameter => normalNodeDiameter;
        public float rootNodeDiameter = 94f;
        public float connectionLineWidth = 3f;

        [Header("Спрайты макета Figma (Этап 7.8)")]
        public Sprite rootNodeSprite;
        public Sprite growthPurchasedSprite;
        public Sprite growthLockedSprite;
        public Sprite tradePurchasedSprite;
        public Sprite tradeLockedSprite;
        public Sprite growthBgSprite;
        public Sprite growthPatternSprite;
        public Sprite cozyBgSprite;
        public Sprite cozyPatternSprite;
        public Sprite tradeBgSprite;
        public Sprite tradePatternSprite;
        public Sprite innerDividersSprite;
        public Sprite outerFrameSprite;
        public Sprite topBarBgSprite;

        [Header("Тултип")]
        public Color tooltipBgColor = new Color(0.15f, 0.165f, 0.19f, 1f); // #262A30 - плотный непрозрачный темно-серый фон
        public Color tooltipBorderColor = new Color(0.38f, 0.42f, 0.48f, 0.85f); // #616B7A - аккуратный контур
        public Color priceAffordableColor = new Color(0.98f, 0.82f, 0.22f, 1f);
        public Color priceUnaffordableColor = new Color(0.95f, 0.30f, 0.30f, 1f);
    }
}
