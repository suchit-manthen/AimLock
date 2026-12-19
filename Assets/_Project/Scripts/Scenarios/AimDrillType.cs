namespace AimLock.Scenarios
{
    public enum AimDrillType
    {
        GridshotBalls = 0,
        MicroshotSmallBalls = 1,
        SquareTiles = 2,
        SimpleTracking = 3,
        StrafeCounterStrafe = 4,
        Calibration360 = 5
    }

    public static class AimDrillMeta
    {
        public static string GetDisplayName(AimDrillType drill)
        {
            switch (drill)
            {
                case AimDrillType.GridshotBalls: return "Gridshot (Balls)";
                case AimDrillType.MicroshotSmallBalls: return "Microshot (Small Balls)";
                case AimDrillType.SquareTiles: return "Square Tiles (Tile Frenzy)";
                case AimDrillType.SimpleTracking: return "Simple Tracking (Smooth Strafe)";
                case AimDrillType.StrafeCounterStrafe: return "Strafe & Counter-Strafe";
                case AimDrillType.Calibration360: return "360° Sensitivity Calibration";
                default: return drill.ToString();
            }
        }

        public static string GetDescription(AimDrillType drill)
        {
            switch (drill)
            {
                case AimDrillType.GridshotBalls:
                    return "Classic 3-orb speed flicking on a 4x4 grid. Instant respawn on hit.";
                case AimDrillType.MicroshotSmallBalls:
                    return "Small precision orbs in a tight head-level cluster for micro-adjustments.";
                case AimDrillType.SquareTiles:
                    return "Wide-field flat square tiles inspired by Tile Frenzy for rapid wide flicks.";
                case AimDrillType.SimpleTracking:
                    return "Keep your crosshair on the smoothly strafing target (hold LMB for bonus score). Ideal for Deadlock & tracking.";
                case AimDrillType.StrafeCounterStrafe:
                    return "Head-level targets across a wide horizontal lane. Strafe A/D, counter-strafe into the green deadzone, and tap!";
                case AimDrillType.Calibration360:
                    return "Verify 1:1 mouse sens: swipe a physical 360° or run the Auto-360 math test against the center laser line.";
                default:
                    return string.Empty;
            }
        }
    }
}
