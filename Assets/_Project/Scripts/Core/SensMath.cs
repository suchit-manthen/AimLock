using System;

namespace AimLock.Core
{
    /// <summary>
    /// Exact mouse sensitivity math matching CS2, Valorant, and Deadlock.
    /// Uses double precision throughout to prevent drift over long sessions.
    /// </summary>
    public static class SensMath
    {
        public const double Cs2YawDegPerCount = 0.022;
        public const double ValorantYawDegPerCount = 0.07;
        public const double DeadlockYawDegPerCount = 0.044;
        public const double CmPerInch = 2.54;

        /// <summary>
        /// Degrees rotated per single raw hardware mouse count.
        /// </summary>
        public static double DegreesPerCount(double gameSensitivity, double yawDegPerCount)
        {
            return gameSensitivity * yawDegPerCount;
        }

        /// <summary>
        /// Total raw mouse counts required for a full 360-degree turn.
        /// </summary>
        public static double CountsPer360(double gameSensitivity, double yawDegPerCount)
        {
            double degPerCount = DegreesPerCount(gameSensitivity, yawDegPerCount);
            if (degPerCount <= 0.0)
            {
                return 0.0;
            }
            return 360.0 / degPerCount;
        }

        /// <summary>
        /// Physical mouse travel in inches for a full 360-degree turn.
        /// </summary>
        public static double InchesPer360(double gameSensitivity, double yawDegPerCount, double dpi)
        {
            if (dpi <= 0.0)
            {
                return 0.0;
            }
            return CountsPer360(gameSensitivity, yawDegPerCount) / dpi;
        }

        /// <summary>
        /// Physical mouse travel in centimeters for a full 360-degree turn.
        /// </summary>
        public static double CmPer360(double gameSensitivity, double yawDegPerCount, double dpi)
        {
            return InchesPer360(gameSensitivity, yawDegPerCount, dpi) * CmPerInch;
        }

        /// <summary>
        /// Converts sensitivity between two games preserving exact cm/360 (1:1 360-distance match).
        /// </summary>
        public static double ConvertSensitivity360(double sourceSens, double sourceYaw, double targetYaw)
        {
            if (targetYaw <= 0.0)
            {
                return 0.0;
            }
            return sourceSens * (sourceYaw / targetYaw);
        }

        /// <summary>
        /// Optional monitor-distance sensitivity conversion for differing FOVs.
        /// matchFraction in (0, 1], e.g. 0.5625 (56.25%), 0.75 (75%), 1.0 (100%).
        /// For 0% (focal-length / MDH 0%), uses tan(hFovB/2) / tan(hFovA/2).
        /// </summary>
        public static double ConvertSensitivityMonitorDistance(
            double sourceSens,
            double sourceYaw,
            double targetYaw,
            double sourceHFovDeg,
            double targetHFovDeg,
            double matchFraction)
        {
            if (targetYaw <= 0.0)
            {
                return 0.0;
            }

            double base360 = ConvertSensitivity360(sourceSens, sourceYaw, targetYaw);
            double tanA = Math.Tan(sourceHFovDeg * 0.5 * Math.PI / 180.0);
            double tanB = Math.Tan(targetHFovDeg * 0.5 * Math.PI / 180.0);
            if (tanA <= 0.0 || tanB <= 0.0)
            {
                return base360;
            }

            if (matchFraction <= 1e-6)
            {
                return base360 * (tanB / tanA);
            }

            double num = Math.Atan(matchFraction * tanB);
            double den = Math.Atan(matchFraction * tanA);
            return base360 * (num / den);
        }

        /// <summary>
        /// Wraps yaw into [0, 360) to maintain floating-point precision.
        /// </summary>
        public static double NormalizeYaw(double yawDeg)
        {
            double wrapped = yawDeg % 360.0;
            return wrapped < 0.0 ? wrapped + 360.0 : wrapped;
        }

        /// <summary>
        /// Clamps pitch to [-89, +89] degrees (standard tactical FPS limit).
        /// </summary>
        public static double ClampPitch(double pitchDeg, double minDeg = -89.0, double maxDeg = 89.0)
        {
            if (pitchDeg < minDeg) return minDeg;
            if (pitchDeg > maxDeg) return maxDeg;
            return pitchDeg;
        }

        /// <summary>
        /// Shortest signed angular difference in degrees from angleA to angleB in (-180, 180].
        /// </summary>
        public static double DeltaAngleDeg(double fromDeg, double toDeg)
        {
            double diff = (toDeg - fromDeg) % 360.0;
            if (diff > 180.0) diff -= 360.0;
            if (diff <= -180.0) diff += 360.0;
            return diff;
        }
    }
}
