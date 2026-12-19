using System;

namespace AimLock.Core
{
    /// <summary>
    /// Exact horizontal/vertical FOV conversions for Unity Camera.fieldOfView (which is vertical).
    /// </summary>
    public static class FovMath
    {
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;
        public const double Aspect4x3 = 4.0 / 3.0;
        public const double Aspect16x9 = 16.0 / 9.0;

        /// <summary>
        /// Converts horizontal FOV (degrees) to vertical FOV (degrees) for a given aspect ratio (width / height).
        /// </summary>
        public static double HorizontalToVertical(double hFovDeg, double aspect)
        {
            double clampedH = Math.Clamp(hFovDeg, 1.0, 179.0);
            double safeAspect = Math.Max(aspect, 0.1);
            double halfHRad = clampedH * 0.5 * DegToRad;
            double vRad = 2.0 * Math.Atan(Math.Tan(halfHRad) / safeAspect);
            return vRad * RadToDeg;
        }

        /// <summary>
        /// Converts vertical FOV (degrees) to horizontal FOV (degrees) for a given aspect ratio (width / height).
        /// </summary>
        public static double VerticalToHorizontal(double vFovDeg, double aspect)
        {
            double clampedV = Math.Clamp(vFovDeg, 1.0, 179.0);
            double safeAspect = Math.Max(aspect, 0.1);
            double halfVRad = clampedV * 0.5 * DegToRad;
            double hRad = 2.0 * Math.Atan(Math.Tan(halfVRad) * safeAspect);
            return hRad * RadToDeg;
        }

        /// <summary>
        /// Computes Unity's vertical Camera.fieldOfView for a given game FOV profile and display aspect ratio.
        /// </summary>
        public static double ComputeVerticalFov(FovConfig config, double currentAspect, double userOverrideHFovDeg = 0.0)
        {
            if (config == null)
            {
                return 70.5328;
            }

            switch (config.Mode)
            {
                case "fixed_vertical":
                    return config.VFovDeg > 0.0 ? config.VFovDeg : HorizontalToVertical(103.0, Aspect16x9);

                case "hor_plus_from_4x3":
                    double baseH = config.BaseHFovDeg > 0.0 ? config.BaseHFovDeg : 90.0;
                    return HorizontalToVertical(baseH, Aspect4x3);

                case "user_horizontal":
                    double desiredH = userOverrideHFovDeg > 0.0 ? userOverrideHFovDeg : (config.HFovDeg > 0.0 ? config.HFovDeg : 90.0);
                    double minH = config.MinHFovDeg > 0.0 ? config.MinHFovDeg : 70.0;
                    double maxH = config.MaxHFovDeg > 0.0 ? config.MaxHFovDeg : 110.0;
                    desiredH = Math.Clamp(desiredH, minH, maxH);
                    return HorizontalToVertical(desiredH, currentAspect);

                default:
                    return config.VFovDeg > 0.0 ? config.VFovDeg : 70.5328;
            }
        }
    }
}
