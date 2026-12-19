using AimLock.Core;
using AimLock.Input;
using UnityEngine;

namespace AimLock.Player
{
    /// <summary>
    /// Converts raw mouse counts directly into double-precision Yaw & Pitch angles
    /// matching CS2 (0.022), Valorant (0.07), and Deadlock (0.044) 1:1.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class LookController : MonoBehaviour
    {
        [SerializeField] private RawMouseInput rawInput;

        public GameProfile ActiveProfile { get; private set; }
        public double Sensitivity { get; private set; } = 0.4;
        public double Dpi { get; private set; } = 800.0;

        public double YawDeg { get; private set; }
        public double PitchDeg { get; private set; }

        /// <summary>
        /// Unwrapped yaw delta since last calibration reset, for verifying exact 360-degree swipes.
        /// </summary>
        public double UnwrappedYawDeg { get; private set; }
        public double AccumulatedCountsX { get; private set; }
        public double AccumulatedCountsY { get; private set; }

        public Quaternion Orientation => Quaternion.Euler((float)PitchDeg, (float)YawDeg, 0f);
        public Quaternion HorizontalOrientation => Quaternion.Euler(0f, (float)YawDeg, 0f);

        public double CurrentYawDegPerCount => ActiveProfile != null ? ActiveProfile.YawDegPerCount : SensMath.ValorantYawDegPerCount;
        public double CurrentPitchDegPerCount => ActiveProfile != null ? ActiveProfile.PitchDegPerCount : SensMath.ValorantYawDegPerCount;
        public double CurrentCmPer360 => SensMath.CmPer360(Sensitivity, CurrentYawDegPerCount, Dpi);
        public double CurrentCountsPer360 => SensMath.CountsPer360(Sensitivity, CurrentYawDegPerCount);

        public void SetRawInput(RawMouseInput input) => rawInput = input;

        public void Configure(GameProfile profile, double sensitivity, double dpi)
        {
            ActiveProfile = profile;
            Sensitivity = sensitivity > 0.0 ? sensitivity : 0.4;
            Dpi = dpi > 0.0 ? dpi : 800.0;
        }

        public void SetOrientation(double yawDeg, double pitchDeg)
        {
            YawDeg = SensMath.NormalizeYaw(yawDeg);
            PitchDeg = SensMath.ClampPitch(pitchDeg);
        }

        public void ResetCalibrationCounters()
        {
            UnwrappedYawDeg = 0.0;
            AccumulatedCountsX = 0.0;
            AccumulatedCountsY = 0.0;
        }

        /// <summary>
        /// Applies raw mouse counts directly (also used by Calibration360 and automated tests).
        /// </summary>
        public void ApplyRawCounts(double deltaX, double deltaY)
        {
            if (deltaX == 0.0 && deltaY == 0.0)
            {
                return;
            }

            double degX = deltaX * SensMath.DegreesPerCount(Sensitivity, CurrentYawDegPerCount);
            double degY = deltaY * SensMath.DegreesPerCount(Sensitivity, CurrentPitchDegPerCount);

            YawDeg = SensMath.NormalizeYaw(YawDeg + degX);
            UnwrappedYawDeg += degX;
            PitchDeg = SensMath.ClampPitch(PitchDeg - degY);

            AccumulatedCountsX += deltaX;
            AccumulatedCountsY += deltaY;
        }

        private void Update()
        {
            if (rawInput == null || rawInput.GameplayInputBlocked)
            {
                return;
            }

            Vector2 delta = rawInput.RawDelta;
            if (delta.sqrMagnitude > 0f)
            {
                ApplyRawCounts(delta.x, delta.y);
            }
        }
    }
}
