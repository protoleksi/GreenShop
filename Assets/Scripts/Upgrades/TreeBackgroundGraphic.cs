using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// Отрисовка двухцветного фона Дерева улучшений через OnPopulateMesh.
    /// Рисует зелёную трапецию «РОСТ» слева, серый полигон «УЮТ / ТОРГОВЛЯ» справа
    /// и тонкую диагональную линию, разделяющую Уют и Торговлю.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TreeBackgroundGraphic : MaskableGraphic
    {
        [Header("Стили")]
        [SerializeField] private TreeStyle style;

        [Header("Цвета по умолчанию")]
        [SerializeField] private Color growthColor = new Color(0.247f, 0.486f, 0.255f, 1f); // #3F7C41
        [SerializeField] private Color neutralColor = new Color(0.741f, 0.741f, 0.741f, 1f); // #BDBDBD
        [SerializeField] private Color tradeColor = new Color(0.918f, 0.898f, 0.353f, 1f); // #EAE55A
        [SerializeField] private Color dividerColor = new Color(0.12f, 0.12f, 0.12f, 0.90f);

        [Header("Пропорции разделения (по Figma 156:1143)")]
        [Range(0.1f, 0.9f)] [SerializeField] private float growthTopX = 0.323f;
        [Range(0.1f, 0.9f)] [SerializeField] private float growthBottomX = 0.442f;
        [Range(0.1f, 0.9f)] [SerializeField] private float diagonalRootX = 0.445f;
        [Range(0.1f, 1.0f)] [SerializeField] private float diagonalTopX = 0.985f;

        public void SetStyle(TreeStyle newStyle)
        {
            style = newStyle;
            if (style != null)
            {
                growthColor = style.growthBgColor;
                neutralColor = style.neutralBgColor;
                tradeColor = style.tradeBgColor;
                dividerColor = style.dividingLineColor;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            float w = r.width;
            float topY = r.yMax;
            float bottomY = r.yMin;

            if (style != null)
            {
                growthColor = style.growthBgColor;
                neutralColor = style.neutralBgColor;
                tradeColor = style.tradeBgColor;
                dividerColor = style.dividingLineColor;
            }

            // Точки перегиба
            float splitTop = r.xMin + growthTopX * w;
            float splitBottom = r.xMin + growthBottomX * w;
            float diagRoot = r.xMin + diagonalRootX * w;
            float diagTop = r.xMin + diagonalTopX * w;

            // 1. Зелёный полигон РОСТ (трапеция слева)
            int v0 = AddVert(vh, new Vector2(r.xMin, bottomY), growthColor);
            int v1 = AddVert(vh, new Vector2(r.xMin, topY), growthColor);
            int v2 = AddVert(vh, new Vector2(splitTop, topY), growthColor);
            int v3 = AddVert(vh, new Vector2(splitBottom, bottomY), growthColor);
            vh.AddTriangle(v0, v1, v2);
            vh.AddTriangle(v2, v3, v0);

            // 2. Серый полигон УЮТ (клин по центру)
            int v4 = AddVert(vh, new Vector2(splitBottom, bottomY), neutralColor);
            int v5 = AddVert(vh, new Vector2(splitTop, topY), neutralColor);
            int v6 = AddVert(vh, new Vector2(diagTop, topY), neutralColor);
            int v7 = AddVert(vh, new Vector2(diagRoot, bottomY), neutralColor);
            vh.AddTriangle(v4, v5, v6);
            vh.AddTriangle(v6, v7, v4);

            // 3. Жёлтый полигон ТОРГОВЛЯ (справа-снизу)
            int v8 = AddVert(vh, new Vector2(diagRoot, bottomY), tradeColor);
            int v9 = AddVert(vh, new Vector2(diagTop, topY), tradeColor);
            int v10 = AddVert(vh, new Vector2(r.xMax, topY), tradeColor);
            int v11 = AddVert(vh, new Vector2(r.xMax, bottomY), tradeColor);
            vh.AddTriangle(v8, v9, v10);
            vh.AddTriangle(v10, v11, v8);

            // 4. Линии границ между регионами
            AddQuadLine(vh, new Vector2(splitTop, topY), new Vector2(splitBottom, bottomY), 2.5f, dividerColor);
            AddQuadLine(vh, new Vector2(diagRoot, bottomY), new Vector2(diagTop, topY), 2.5f, dividerColor);
        }

        private int AddVert(VertexHelper vh, Vector2 pos, Color col)
        {
            var vert = UIVertex.simpleVert;
            vert.position = pos;
            vert.color = col;
            vh.AddVert(vert);
            return vh.currentVertCount - 1;
        }

        private void AddQuadLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color col)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 norm = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);

            int i0 = AddVert(vh, a - norm, col);
            int i1 = AddVert(vh, a + norm, col);
            int i2 = AddVert(vh, b + norm, col);
            int i3 = AddVert(vh, b - norm, col);

            vh.AddTriangle(i0, i1, i2);
            vh.AddTriangle(i2, i3, i0);
        }
    }
}
