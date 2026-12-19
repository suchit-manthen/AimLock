using AimLock.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace AimLock.UI
{
    /// <summary>
    /// Crisp, zero-GC UI Toolkit crosshair renderer supporting premade pro presets
    /// for Valorant, CS2, and Deadlock (clean static lines, gap, thickness, dot, outlines—no distracting hit rings).
    /// </summary>
    public sealed class CrosshairRenderer
    {
        public VisualElement Root { get; }

        private readonly VisualElement _topLine;
        private readonly VisualElement _bottomLine;
        private readonly VisualElement _leftLine;
        private readonly VisualElement _rightLine;
        private readonly VisualElement _centerDot;

        public CrosshairRenderer(string name = "crosshair-root")
        {
            Root = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.left = Length.Percent(50);
            Root.style.top = Length.Percent(50);
            Root.style.width = 0;
            Root.style.height = 0;

            _topLine = CreatePart("ch-top");
            _bottomLine = CreatePart("ch-bottom");
            _leftLine = CreatePart("ch-left");
            _rightLine = CreatePart("ch-right");
            _centerDot = CreatePart("ch-dot");

            Root.Add(_topLine);
            Root.Add(_bottomLine);
            Root.Add(_leftLine);
            Root.Add(_rightLine);
            Root.Add(_centerDot);
        }

        private static VisualElement CreatePart(string name)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            return el;
        }

        public void ApplyPreset(CrosshairPreset preset, float scale = 1f)
        {
            if (preset == null) return;

            Color mainColor = preset.GetColor();
            float minPanelUnitForOnePx = Screen.height > 0 ? Mathf.Max(1f, 1080f / Screen.height) : 1f;
            float minThickness = Mathf.Max(2f * scale, minPanelUnitForOnePx * 1.25f);
            float outlineW = preset.ShowOutline ? Mathf.Max(minPanelUnitForOnePx, preset.OutlineThickness * scale) : 0f;
            Color outlineColor = new Color(0f, 0f, 0f, Mathf.Clamp01(preset.OutlineOpacity));

            if (preset.ShowLines && preset.LineLength > 0f && preset.LineThickness > 0f)
            {
                float len = Mathf.Max(minThickness * 2f, preset.LineLength * 2.5f * scale);
                float thick = Mathf.Max(minThickness, preset.LineThickness * 1.25f * scale);
                float gap = Mathf.Max(0f, preset.LineGap * 2.5f * scale);
                float halfThick = thick * 0.5f;

                float totalW_V = thick + outlineW * 2f;
                float totalH_V = len + outlineW * 2f;
                float totalW_H = len + outlineW * 2f;
                float totalH_H = thick + outlineW * 2f;

                ConfigureBox(_topLine, -halfThick - outlineW, -(gap + len + outlineW), totalW_V, totalH_V, mainColor, outlineW, outlineColor);
                ConfigureBox(_bottomLine, -halfThick - outlineW, gap - outlineW, totalW_V, totalH_V, mainColor, outlineW, outlineColor);
                ConfigureBox(_leftLine, -(gap + len + outlineW), -halfThick - outlineW, totalW_H, totalH_H, mainColor, outlineW, outlineColor);
                ConfigureBox(_rightLine, gap - outlineW, -halfThick - outlineW, totalW_H, totalH_H, mainColor, outlineW, outlineColor);
            }
            else
            {
                _topLine.style.display = DisplayStyle.None;
                _bottomLine.style.display = DisplayStyle.None;
                _leftLine.style.display = DisplayStyle.None;
                _rightLine.style.display = DisplayStyle.None;
            }

            if (preset.ShowDot && preset.DotSize > 0f)
            {
                float d = Mathf.Max(minThickness * 1.4f, preset.DotSize * 1.5f * scale);
                float totalD = d + outlineW * 2f;
                ConfigureBox(_centerDot, -totalD * 0.5f, -totalD * 0.5f, totalD, totalD, mainColor, outlineW, outlineColor);
                _centerDot.style.borderTopLeftRadius = totalD * 0.5f;
                _centerDot.style.borderTopRightRadius = totalD * 0.5f;
                _centerDot.style.borderBottomLeftRadius = totalD * 0.5f;
                _centerDot.style.borderBottomRightRadius = totalD * 0.5f;
            }
            else
            {
                _centerDot.style.display = DisplayStyle.None;
            }
        }

        private static void ConfigureBox(
            VisualElement el,
            float left,
            float top,
            float width,
            float height,
            Color fill,
            float outlineW,
            Color outlineColor)
        {
            el.style.display = DisplayStyle.Flex;
            el.style.left = left;
            el.style.top = top;
            el.style.width = width;
            el.style.height = height;
            el.style.backgroundColor = fill;
            SetBorder(el, outlineW, outlineColor);
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }
    }
}
