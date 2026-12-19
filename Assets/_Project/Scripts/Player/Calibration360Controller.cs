using System;
using AimLock.Core;
using UnityEngine;

namespace AimLock.Player
{
    /// <summary>
    /// Verifies 1:1 mouse sensitivity math and physical swipe parity (Spec §5.12).
    /// Supports both manual 360-degree landmark swipe testing and an automated synthetic counts test.
    /// </summary>
    public sealed class Calibration360Controller : MonoBehaviour
    {
        [SerializeField] private LookController lookController;

        public bool IsAutoTesting { get; private set; }
        public double LastAutoTestErrorDeg { get; private set; }
        public bool HasAutoTestResult { get; private set; }

        private double _remainingAutoCounts;
        private double _autoCountsPerSec;

        public void SetLookController(LookController look) => lookController = look;

        public void ResetToLandmark()
        {
            IsAutoTesting = false;
            _remainingAutoCounts = 0.0;
            if (lookController != null)
            {
                lookController.SetOrientation(0.0, 0.0);
                lookController.ResetCalibrationCounters();
            }
        }

        /// <summary>
        /// Programmatically injects exact countsPer360 over ~0.6s to verify the rotation math returns to 0.000 deg.
        /// </summary>
        public void StartAuto360Test(float durationSec = 0.6f)
        {
            if (lookController == null) return;

            ResetToLandmark();
            double counts = lookController.CurrentCountsPer360;
            if (counts <= 0.0) return;

            _remainingAutoCounts = counts;
            _autoCountsPerSec = counts / Math.Max(0.1, durationSec);
            IsAutoTesting = true;
            HasAutoTestResult = false;
        }

        public double MeasuredCmTraveled => lookController != null && lookController.Dpi > 0.0
            ? Math.Abs(lookController.AccumulatedCountsX) / lookController.Dpi * SensMath.CmPerInch
            : 0.0;

        public double ErrorFrom360Deg => lookController != null
            ? Math.Abs(lookController.UnwrappedYawDeg) - 360.0
            : 0.0;

        private void Update()
        {
            if (!IsAutoTesting || lookController == null)
            {
                return;
            }

            double step = Math.Min(_remainingAutoCounts, _autoCountsPerSec * Time.unscaledDeltaTime);
            lookController.ApplyRawCounts(step, 0.0);
            _remainingAutoCounts -= step;

            if (_remainingAutoCounts <= 1e-9)
            {
                IsAutoTesting = false;
                LastAutoTestErrorDeg = Math.Abs(lookController.UnwrappedYawDeg - 360.0);
                HasAutoTestResult = true;
            }
        }
    }
}
