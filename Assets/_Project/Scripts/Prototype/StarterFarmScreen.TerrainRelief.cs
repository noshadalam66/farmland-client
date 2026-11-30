using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private const int ReliefAxis = 9;
        private VisualElement reliefPanel;
        private VisualElement reliefCanvas;
        private float[] reliefHeights;
        private bool[] reliefWater;
        private float reliefMin;
        private float reliefRange;
        private int reliefQuarterTurns;
        private int reliefRequestVersion;

        private void BuildTerrainRelief()
        {
            reliefPanel = new VisualElement();
            reliefPanel.style.display = DisplayStyle.None;
            reliefCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            reliefCanvas.style.height = 140;
            reliefCanvas.generateVisualContent += DrawTerrainRelief;
            reliefPanel.Add(reliefCanvas);
            reliefPanel.Add(new Button(() =>
            {
                reliefQuarterTurns = (reliefQuarterTurns + 1) % 4;
                reliefCanvas.MarkDirtyRepaint();
            }) { text = "Rotate terrain preview" });
            worldPanel.Add(reliefPanel);
        }

        private void ClearTerrainPreview()
        {
            reliefRequestVersion++;
            terrainPreview.text = string.Empty;
            reliefHeights = null;
            reliefWater = null;
            if (reliefPanel != null) reliefPanel.style.display = DisplayStyle.None;
        }

        private void SetTerrainRelief(JObject grid)
        {
            const int samples = ReliefAxis * ReliefAxis;
            if (grid?["axis"]?.Value<int>() != ReliefAxis ||
                grid["heightsMeters"] is not JArray heights || heights.Count != samples) return;

            var elevation = new float[samples];
            var water = grid["water"] as JArray;
            bool[] mask = water?.Count == samples ? new bool[samples] : null;
            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
            for (int i = 0; i < samples; i++)
            {
                if (heights[i].Type != JTokenType.Float && heights[i].Type != JTokenType.Integer) return;
                float height = heights[i].Value<float>();
                if (float.IsNaN(height) || float.IsInfinity(height) || Mathf.Abs(height) > 20000) return;
                elevation[i] = height;
                min = Mathf.Min(min, height);
                max = Mathf.Max(max, height);
                if (mask != null)
                {
                    if (water[i].Type != JTokenType.Integer || water[i].Value<int>() < 0 || water[i].Value<int>() > 1) return;
                    mask[i] = water[i].Value<int>() == 1;
                }
            }

            reliefHeights = elevation;
            reliefWater = mask;
            reliefMin = min;
            reliefRange = Mathf.Max(1, max - min);
            reliefQuarterTurns = 0;
            reliefPanel.style.display = DisplayStyle.Flex;
            reliefCanvas.MarkDirtyRepaint();
        }

        private int ReliefIndex(int x, int y)
        {
            const int last = ReliefAxis - 1;
            return reliefQuarterTurns switch
            {
                1 => (last - x) * ReliefAxis + y,
                2 => (last - y) * ReliefAxis + last - x,
                3 => x * ReliefAxis + last - y,
                _ => y * ReliefAxis + x,
            };
        }

        private Vector2 ProjectRelief(int x, int y, Rect bounds)
        {
            float horizontal = Mathf.Min(bounds.width * 0.45f, bounds.height * 0.8f);
            float height = (reliefHeights[ReliefIndex(x, y)] - reliefMin) / reliefRange;
            return new Vector2(
                bounds.center.x + (x - y) * horizontal / (ReliefAxis - 1),
                bounds.y + bounds.height * (0.35f + (x + y) * 0.035f - height * 0.25f));
        }

        private void DrawTerrainRelief(MeshGenerationContext context)
        {
            if (reliefHeights == null) return;
            Rect bounds = reliefCanvas.contentRect;
            if (bounds.width <= 0 || bounds.height <= 0) return;

            Painter2D painter = context.painter2D;
            for (int diagonal = 0; diagonal <= 2 * (ReliefAxis - 2); diagonal++)
            {
                for (int x = Mathf.Max(0, diagonal - ReliefAxis + 2); x <= Mathf.Min(diagonal, ReliefAxis - 2); x++)
                {
                    int y = diagonal - x;
                    int index = ReliefIndex(x, y);
                    float height = (reliefHeights[index] - reliefMin) / reliefRange;
                    painter.fillColor = reliefWater?[index] == true ? new Color(0.22f, 0.53f, 0.73f) :
                        Color.Lerp(new Color(0.38f, 0.63f, 0.35f), new Color(0.78f, 0.71f, 0.48f), height);
                    painter.BeginPath();
                    painter.MoveTo(ProjectRelief(x, y, bounds));
                    painter.LineTo(ProjectRelief(x + 1, y, bounds));
                    painter.LineTo(ProjectRelief(x + 1, y + 1, bounds));
                    painter.LineTo(ProjectRelief(x, y + 1, bounds));
                    painter.ClosePath();
                    painter.Fill();
                }
            }
        }
    }
}
