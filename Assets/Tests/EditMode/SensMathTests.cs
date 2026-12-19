using AimLock.Core;
using NUnit.Framework;

namespace AimLock.Tests.EditMode
{
    public class SensMathTests
    {
        [Test]
        public void SpecTestVector_Valorant04At800Dpi_MatchesExactExpectedValues()
        {
            const double valSens = 0.4;
            const double dpi = 800.0;

            double degPerCount = SensMath.DegreesPerCount(valSens, SensMath.ValorantYawDegPerCount);
            double counts360 = SensMath.CountsPer360(valSens, SensMath.ValorantYawDegPerCount);
            double cm360 = SensMath.CmPer360(valSens, SensMath.ValorantYawDegPerCount, dpi);
            double cs2Equiv = SensMath.ConvertSensitivity360(valSens, SensMath.ValorantYawDegPerCount, SensMath.Cs2YawDegPerCount);
            double dlEquiv = SensMath.ConvertSensitivity360(valSens, SensMath.ValorantYawDegPerCount, SensMath.DeadlockYawDegPerCount);

            Assert.AreEqual(0.028, degPerCount, 1e-9);
            Assert.AreEqual(12857.142857142857, counts360, 1e-6);
            Assert.AreEqual(40.82142857142857, cm360, 1e-4);
            Assert.AreEqual(1.2727272727272727, cs2Equiv, 1e-6);
            Assert.AreEqual(0.6363636363636364, dlEquiv, 1e-6);
        }

        [Test]
        public void RoundTripConversions_AcrossAllThreeGames_PreserveWithin1e9()
        {
            const double originalCs2 = 1.85;

            double toVal = SensMath.ConvertSensitivity360(originalCs2, SensMath.Cs2YawDegPerCount, SensMath.ValorantYawDegPerCount);
            double toDeadlock = SensMath.ConvertSensitivity360(toVal, SensMath.ValorantYawDegPerCount, SensMath.DeadlockYawDegPerCount);
            double backToCs2 = SensMath.ConvertSensitivity360(toDeadlock, SensMath.DeadlockYawDegPerCount, SensMath.Cs2YawDegPerCount);

            Assert.AreEqual(originalCs2, backToCs2, 1e-9);

            // Deadlock yaw is exactly 2x CS2 yaw -> Deadlock sens is half CS2 sens for identical cm/360
            Assert.AreEqual(originalCs2 * 0.5, toDeadlock, 1e-9);

            // cm/360 must match across all three
            double cmCs2 = SensMath.CmPer360(originalCs2, SensMath.Cs2YawDegPerCount, 1600.0);
            double cmVal = SensMath.CmPer360(toVal, SensMath.ValorantYawDegPerCount, 1600.0);
            double cmDl = SensMath.CmPer360(toDeadlock, SensMath.DeadlockYawDegPerCount, 1600.0);
            Assert.AreEqual(cmCs2, cmVal, 1e-9);
            Assert.AreEqual(cmCs2, cmDl, 1e-9);
        }

        [Test]
        public void YawNormalizationAndPitchClamping_BehaveDeterministically()
        {
            Assert.AreEqual(350.0, SensMath.NormalizeYaw(-10.0), 1e-9);
            Assert.AreEqual(10.0, SensMath.NormalizeYaw(370.0), 1e-9);
            Assert.AreEqual(0.0, SensMath.NormalizeYaw(360.0), 1e-9);

            Assert.AreEqual(89.0, SensMath.ClampPitch(120.0), 1e-9);
            Assert.AreEqual(-89.0, SensMath.ClampPitch(-95.0), 1e-9);
            Assert.AreEqual(12.5, SensMath.ClampPitch(12.5), 1e-9);
        }
    }
}
