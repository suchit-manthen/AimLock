namespace AimLock.Scenarios
{
    public enum AimDrillType
    {
        GridshotBalls = 0,
        MicroshotSmallBalls = 1,
        SquareTiles = 2,
        SimpleTracking = 3,
        StrafeCounterStrafe = 4,
        Calibration360 = 5,

        // Stage 3 — Tactical Humanoid Peek Arena Drills
        CornerPeekMixed = 6,
        JiggleShoulderBait = 7,
        WideQuickPeek = 8,
        CrouchJumpPeeks = 9,
        DoublePeekPillar = 10
    }

    public static class AimDrillMeta
    {
        public static bool IsPeekArenaDrill(AimDrillType drill)
        {
            return drill >= AimDrillType.CornerPeekMixed && drill <= AimDrillType.DoublePeekPillar;
        }

        public static string GetDisplayName(AimDrillType drill)
        {
            switch (drill)
            {
                case AimDrillType.CornerPeekMixed:    return "Corner Peek Duel";
                case AimDrillType.JiggleShoulderBait: return "Jiggle & Shoulder Bait";
                case AimDrillType.WideQuickPeek:      return "Wide Swing & Quick Peek";
                case AimDrillType.CrouchJumpPeeks:    return "Crouch & Jump Peeks";
                case AimDrillType.DoublePeekPillar:   return "Double-Peek Pillar";
                case AimDrillType.StrafeCounterStrafe: return "Strafe & Counter-Strafe";
                case AimDrillType.GridshotBalls:      return "Gridshot (Speed)";
                case AimDrillType.MicroshotSmallBalls:return "Microshot (Precision)";
                case AimDrillType.SquareTiles:        return "Square Tiles";
                case AimDrillType.SimpleTracking:     return "Smooth Tracking";
                case AimDrillType.Calibration360:     return "360° Sens Calibration";
                default: return drill.ToString();
            }
        }

        public static string GetTag(AimDrillType drill)
        {
            switch (drill)
            {
                case AimDrillType.CornerPeekMixed:    return "M3 • MIXED";
                case AimDrillType.JiggleShoulderBait: return "M3 • BAIT";
                case AimDrillType.WideQuickPeek:      return "M3 • FLICK";
                case AimDrillType.CrouchJumpPeeks:    return "M3 • VERTICAL";
                case AimDrillType.DoublePeekPillar:   return "M3 • 2 BOTS";
                case AimDrillType.StrafeCounterStrafe: return "CORE • MOVE";
                case AimDrillType.GridshotBalls:      return "WARMUP";
                case AimDrillType.MicroshotSmallBalls:return "PRECISION";
                case AimDrillType.SquareTiles:        return "FLICK";
                case AimDrillType.SimpleTracking:     return "TRACK";
                case AimDrillType.Calibration360:     return "TEST";
                default: return "";
            }
        }

        public static string GetDescription(AimDrillType drill)
        {
            switch (drill)
            {
                case AimDrillType.CornerPeekMixed:
                    return "Mixed human-like peeks (normal, jiggle, wide, crouch) around a real corner wall.";
                case AimDrillType.JiggleShoulderBait:
                    return "Rapid corner jiggles & head-hidden shoulder baits. Don't get baited!";
                case AimDrillType.WideQuickPeek:
                    return "Fast pop peeks & Ferrari wide swings that break static crosshair holds.";
                case AimDrillType.CrouchJumpPeeks:
                    return "Mid-stride 1.80m → 1.40m crouch peeks (0.27s) & mid-door jump spots.";
                case AimDrillType.DoublePeekPillar:
                    return "Two bots swing opposite sides of the center pillar staggered 0–260ms.";
                case AimDrillType.StrafeCounterStrafe:
                    return "Strafe A/D, counter-strafe into the green deadzone, tap head-level targets.";
                case AimDrillType.GridshotBalls:
                    return "Classic 3-orb speed flicking with instant non-overlapping respawn.";
                case AimDrillType.MicroshotSmallBalls:
                    return "Small precision orbs in a tight head-level cluster.";
                case AimDrillType.SquareTiles:
                    return "Wide-field flat square tiles inspired by Tile Frenzy.";
                case AimDrillType.SimpleTracking:
                    return "Track the smooth strafing target (hold LMB for bonus score). Ideal for Deadlock.";
                case AimDrillType.Calibration360:
                    return "Verify 1:1 mouse sens against the green laser line (R reset, T auto-proof).";
                default:
                    return string.Empty;
            }
        }
    }
}
