using AimLock.Scenarios;
using UnityEngine;
using UnityEngine.UIElements;

namespace AimLock.UI
{
    /// <summary>
    /// Crisp GPU-rendered vector icons/diagrams for every Playlist card using Unity 6 Painter2D.
    /// Explains each drill purely visually — matching the approved HTML blueprint with zero text clutter.
    /// </summary>
    public sealed class PlaylistThumbnail : VisualElement
    {
        private readonly AimDrillType _drill;
        private readonly Color _accent;

        public PlaylistThumbnail(AimDrillType drill, Color accent)
        {
            _drill = drill;
            _accent = accent;
            name = $"thumb-{drill}";
            pickingMode = PickingMode.Ignore;
            style.width = Length.Percent(100);
            style.height = 88;
            style.backgroundColor = new Color(0.045f, 0.062f, 0.090f, 1f);
            style.borderTopLeftRadius = 7;
            style.borderTopRightRadius = 7;
            style.borderBottomLeftRadius = 7;
            style.borderBottomRightRadius = 7;
            style.overflow = Overflow.Hidden;
            generateVisualContent += OnGenerateVisualContent;
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 8f || h < 8f) return;

            var p = mgc.painter2D;
            DrawSubtleGrid(p, w, h);

            switch (_drill)
            {
                case AimDrillType.CornerPeekMixed:    DrawCornerPeek(p, w, h); break;
                case AimDrillType.JiggleShoulderBait: DrawShoulderBait(p, w, h); break;
                case AimDrillType.WideQuickPeek:      DrawWideSwing(p, w, h); break;
                case AimDrillType.CrouchJumpPeeks:    DrawCrouchJump(p, w, h); break;
                case AimDrillType.DoublePeekPillar:   DrawDoublePillar(p, w, h); break;
                case AimDrillType.StrafeCounterStrafe: DrawCounterStrafe(p, w, h); break;
                case AimDrillType.GridshotBalls:      DrawGridshot(p, w, h); break;
                case AimDrillType.MicroshotSmallBalls:DrawMicroshot(p, w, h); break;
                case AimDrillType.SquareTiles:        DrawSquareTiles(p, w, h); break;
                case AimDrillType.SimpleTracking:     DrawTracking(p, w, h); break;
            }
        }

        private static void DrawSubtleGrid(Painter2D p, float w, float h)
        {
            p.strokeColor = new Color(1f, 1f, 1f, 0.045f);
            p.lineWidth = 1f;
            float step = 22f;
            for (float x = step; x < w; x += step)
            {
                p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, h)); p.Stroke();
            }
            for (float y = step; y < h; y += step)
            {
                p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(w, y)); p.Stroke();
            }
        }

        private static void FillRect(Painter2D p, float x, float y, float w, float h, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        private static void FillCircle(Painter2D p, float cx, float cy, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r, 0f, 360f);
            p.Fill();
        }

        private static void StrokeCircle(Painter2D p, float cx, float cy, float r, float lw, Color col)
        {
            p.strokeColor = col;
            p.lineWidth = lw;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r, 0f, 360f);
            p.Stroke();
        }

        private static void StrokeLine(Painter2D p, Vector2 a, Vector2 b, float lw, Color col)
        {
            p.strokeColor = col;
            p.lineWidth = lw;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void DrawDashedLine(Painter2D p, Vector2 a, Vector2 b, float dash, float gap, float lw, Color col)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 1f) return;
            Vector2 dir = delta / len;
            float d = 0f;
            while (d < len)
            {
                float end = Mathf.Min(len, d + dash);
                StrokeLine(p, a + dir * d, a + dir * end, lw, col);
                d += dash + gap;
            }
        }

        private static void DrawBotIcon(Painter2D p, float cx, float cy, float scale, Color headCol, Color bodyCol)
        {
            FillRect(p, cx - 10f * scale, cy + 1f * scale, 20f * scale, 18f * scale, bodyCol);
            FillCircle(p, cx, cy - 6f * scale, 7.5f * scale, headCol);
            // tiny cyan visor triangle dot
            FillCircle(p, cx, cy - 6f * scale, 2.2f * scale, new Color(0.25f, 0.95f, 1f, 0.95f));
        }

        private static void DrawArrowHead(Painter2D p, Vector2 tip, Vector2 dir, float size, Color col)
        {
            dir.Normalize();
            Vector2 perp = new Vector2(-dir.y, dir.x);
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(tip - dir * size + perp * (size * 0.55f));
            p.LineTo(tip - dir * size - perp * (size * 0.55f));
            p.ClosePath();
            p.Fill();
        }

        // 1. Corner Wall + Bot clearing the edge
        private void DrawCornerPeek(Painter2D p, float w, float h)
        {
            float wallRight = w * 0.44f;
            // Bot emerging past edge
            DrawDashedLine(p, new Vector2(wallRight - 22f, h * 0.52f), new Vector2(wallRight + 24f, h * 0.52f), 5f, 4f, 2f, new Color(_accent.r, _accent.g, _accent.b, 0.7f));
            DrawBotIcon(p, wallRight + 28f, h * 0.50f, 1.0f, new Color(1f, 0.34f, 0.32f), new Color(0.28f, 0.38f, 0.52f));
            // Foreground corner wall
            FillRect(p, 0f, h * 0.24f, wallRight, h * 0.76f, new Color(0.18f, 0.22f, 0.29f, 1f));
            StrokeLine(p, new Vector2(wallRight, h * 0.24f), new Vector2(wallRight, h), 2.5f, new Color(0.95f, 0.65f, 0.22f, 0.95f));
            DrawArrowHead(p, new Vector2(wallRight + 15f, h * 0.52f), Vector2.right, 6f, _accent);
        }

        // 2. Shoulder Bait (head hidden behind wall, only shoulder pokes out!)
        private void DrawShoulderBait(Painter2D p, float w, float h)
        {
            float wallRight = w * 0.50f;
            // Bot head stays behind wall, shoulder crosses right edge
            FillCircle(p, wallRight - 8f, h * 0.42f, 7.5f, new Color(0.35f, 0.40f, 0.48f, 0.55f));
            FillRect(p, wallRight - 16f, h * 0.51f, 30f, 18f, new Color(1f, 0.68f, 0.16f, 0.95f));
            // Wall covers head
            FillRect(p, 0f, h * 0.18f, wallRight, h * 0.82f, new Color(0.18f, 0.22f, 0.29f, 1f));
            StrokeLine(p, new Vector2(wallRight, h * 0.18f), new Vector2(wallRight, h), 2.5f, new Color(1f, 0.72f, 0.20f, 0.95f));
            // Highlight tiny shoulder sliver
            StrokeCircle(p, wallRight + 7f, h * 0.60f, 11f, 1.5f, new Color(1f, 0.76f, 0.22f, 0.8f));
        }

        // 3. Wide Swing / Ferrari Peek
        private void DrawWideSwing(Painter2D p, float w, float h)
        {
            float wallRight = w * 0.30f;
            float preAimX = w * 0.42f;
            FillRect(p, 0f, h * 0.24f, wallRight, h * 0.76f, new Color(0.18f, 0.22f, 0.29f, 1f));
            // Pre-aim dashed line
            DrawDashedLine(p, new Vector2(preAimX, 10f), new Vector2(preAimX, h - 10f), 4f, 4f, 1.5f, new Color(1f, 1f, 1f, 0.32f));
            // Long fast sprint arrow flying way past pre-aim
            StrokeLine(p, new Vector2(wallRight + 6f, h * 0.55f), new Vector2(w * 0.73f, h * 0.55f), 2.8f, _accent);
            DrawArrowHead(p, new Vector2(w * 0.75f, h * 0.55f), Vector2.right, 7f, _accent);
            DrawBotIcon(p, w * 0.82f, h * 0.52f, 0.95f, _accent, new Color(0.28f, 0.36f, 0.48f));
        }

        // 4. Crouch Drop + Jump Spot Arc
        private void DrawCrouchJump(Painter2D p, float w, float h)
        {
            // Left: Stand -> Crouch drop (-0.40m)
            StrokeCircle(p, w * 0.30f, h * 0.30f, 8.5f, 1.8f, new Color(1f, 1f, 1f, 0.38f));
            StrokeLine(p, new Vector2(w * 0.30f, h * 0.42f), new Vector2(w * 0.30f, h * 0.56f), 2.2f, _accent);
            DrawArrowHead(p, new Vector2(w * 0.30f, h * 0.58f), new Vector2(0f, 1f), 6f, _accent);
            FillCircle(p, w * 0.30f, h * 0.69f, 8.5f, _accent);

            // Right: Parabolic Jump Spot arc
            p.strokeColor = new Color(0.25f, 0.90f, 1f, 0.85f);
            p.lineWidth = 2f;
            p.BeginPath();
            Vector2 prev = new Vector2(w * 0.52f, h * 0.76f);
            p.MoveTo(prev);
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                float x = Mathf.Lerp(w * 0.52f, w * 0.88f, t);
                float y = h * 0.76f - 4f * t * (1f - t) * (h * 0.54f);
                p.LineTo(new Vector2(x, y));
            }
            p.Stroke();
            FillCircle(p, w * 0.70f, h * 0.24f, 6.5f, new Color(0.25f, 0.90f, 1f, 1f));
        }

        // 5. Double Peek Pillar (2 bots left + right)
        private void DrawDoublePillar(Painter2D p, float w, float h)
        {
            float cx = w * 0.50f;
            DrawBotIcon(p, cx - 44f, h * 0.52f, 0.92f, new Color(1f, 0.70f, 0.18f), new Color(0.28f, 0.36f, 0.48f));
            DrawBotIcon(p, cx + 44f, h * 0.52f, 0.92f, new Color(1f, 0.34f, 0.32f), new Color(0.28f, 0.36f, 0.48f));
            FillRect(p, cx - 22f, h * 0.18f, 44f, h * 0.68f, new Color(0.20f, 0.24f, 0.31f, 1f));
            StrokeLine(p, new Vector2(cx - 22f, h * 0.18f), new Vector2(cx - 22f, h * 0.86f), 2f, new Color(1f, 0.72f, 0.20f, 0.85f));
            StrokeLine(p, new Vector2(cx + 22f, h * 0.18f), new Vector2(cx + 22f, h * 0.86f), 2f, new Color(1f, 0.36f, 0.32f, 0.85f));
        }

        // 6. Strafe & Counter-Strafe A/D Deadzone
        private void DrawCounterStrafe(Painter2D p, float w, float h)
        {
            float y = h * 0.58f;
            float barX = w * 0.14f, barW = w * 0.72f;
            FillRect(p, barX, y - 6f, barW, 12f, new Color(0.14f, 0.18f, 0.25f, 1f));
            // Center green accurate deadzone
            FillRect(p, w * 0.50f - 18f, y - 6f, 36f, 12f, new Color(0.22f, 0.92f, 0.52f, 0.65f));
            StrokeLine(p, new Vector2(w * 0.50f, y - 10f), new Vector2(w * 0.50f, y + 10f), 2f, Color.white);
            // Left / Right counter-strafe arrows
            StrokeLine(p, new Vector2(w * 0.18f, h * 0.32f), new Vector2(w * 0.42f, h * 0.32f), 2f, _accent);
            DrawArrowHead(p, new Vector2(w * 0.44f, h * 0.32f), Vector2.right, 6f, _accent);
            StrokeLine(p, new Vector2(w * 0.82f, h * 0.32f), new Vector2(w * 0.58f, h * 0.32f), 2f, _accent);
            DrawArrowHead(p, new Vector2(w * 0.56f, h * 0.32f), Vector2.left, 6f, _accent);
        }

        // 7. Gridshot Balls
        private void DrawGridshot(Painter2D p, float w, float h)
        {
            FillCircle(p, w * 0.30f, h * 0.38f, 12f, _accent);
            FillCircle(p, w * 0.54f, h * 0.64f, 12f, new Color(_accent.r, _accent.g, _accent.b, 0.85f));
            FillCircle(p, w * 0.72f, h * 0.30f, 12f, new Color(_accent.r, _accent.g, _accent.b, 0.72f));
        }

        // 8. Microshot Tiny Orbs
        private void DrawMicroshot(Painter2D p, float w, float h)
        {
            StrokeCircle(p, w * 0.50f, h * 0.50f, 26f, 1.4f, new Color(_accent.r, _accent.g, _accent.b, 0.32f));
            FillCircle(p, w * 0.40f, h * 0.44f, 4.8f, _accent);
            FillCircle(p, w * 0.56f, h * 0.58f, 4.8f, _accent);
            FillCircle(p, w * 0.60f, h * 0.38f, 4.8f, _accent);
        }

        // 9. Square Tiles
        private void DrawSquareTiles(Painter2D p, float w, float h)
        {
            FillRect(p, w * 0.20f, h * 0.26f, 22f, 22f, _accent);
            FillRect(p, w * 0.46f, h * 0.48f, 22f, 22f, new Color(_accent.r, _accent.g, _accent.b, 0.82f));
            FillRect(p, w * 0.68f, h * 0.20f, 22f, 22f, new Color(_accent.r, _accent.g, _accent.b, 0.68f));
        }

        // 10. Smooth Tracking Wave
        private void DrawTracking(Painter2D p, float w, float h)
        {
            p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.55f);
            p.lineWidth = 2f;
            p.BeginPath();
            for (int i = 0; i <= 24; i++)
            {
                float t = i / 24f;
                float x = Mathf.Lerp(w * 0.12f, w * 0.88f, t);
                float y = h * 0.50f + Mathf.Sin(t * Mathf.PI * 2f) * (h * 0.22f);
                if (i == 0) p.MoveTo(new Vector2(x, y));
                else p.LineTo(new Vector2(x, y));
            }
            p.Stroke();
            // Vertical capsule target centered on wave peak
            float cx = w * 0.31f, cy = h * 0.29f;
            FillCircle(p, cx, cy, 8f, _accent);
            FillRect(p, cx - 8f, cy, 16f, 22f, _accent);
            FillCircle(p, cx, cy + 22f, 8f, _accent);
        }
    }
}
