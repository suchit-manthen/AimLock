using AimLock.Core;
using AimLock.Player;
using AimLock.Weapons;
using NUnit.Framework;

namespace AimLock.Tests.EditMode
{
    public class AccuracyModelTests
    {
        [Test]
        public void ValorantVandal_DeadzoneWalkRunAirborne_MatchExpectedSpread()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile val = GameProfileRepository.FindById(profiles, "valorant");

            // Standing still (inside 27.5% deadzone)
            var still = AccuracyModel.Evaluate(val, new MovementTelemetry(1.2f, 5.4f, true, false, false, false, false, -1, false));
            Assert.IsFalse(still.WasMovingInaccurate);
            Assert.AreEqual(0.25f, still.BaseSpreadDeg, 0.01f);
            Assert.AreEqual(0f, still.MovementErrorDeg, 0.001f);

            // Full Vandal run (5.4 m/s -> ~6.0 deg Patch 9.10)
            var running = AccuracyModel.Evaluate(val, new MovementTelemetry(5.4f, 5.4f, true, false, false, false, false, -1, false));
            Assert.IsTrue(running.WasMovingInaccurate);
            Assert.AreEqual(6.0f, running.MovementErrorDeg, 0.1f);

            // Airborne
            var air = AccuracyModel.Evaluate(val, new MovementTelemetry(3.0f, 5.4f, false, false, false, false, false, -1, false));
            Assert.IsTrue(air.WasAirborne);
            Assert.AreEqual(9.0f, air.MovementErrorDeg, 0.1f);
        }

        [Test]
        public void Cs2Ak47_34PercentDeadzone_AndHighRunningInaccuracy()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile cs2 = GameProfileRepository.FindById(profiles, "cs2");
            float akMaxMps = 215f * 0.0254f;

            // Below 34% threshold (~70 HU/s) -> accurate!
            var deadzone = AccuracyModel.Evaluate(cs2, new MovementTelemetry(akMaxMps * 0.32f, akMaxMps, true, false, false, false, false, -1, false));
            Assert.IsFalse(deadzone.WasMovingInaccurate);
            Assert.AreEqual(0f, deadzone.MovementErrorDeg, 0.001f);
            Assert.AreEqual(0.38f, deadzone.BaseSpreadDeg, 0.01f);

            // Full AK run -> severe inaccuracy (~7.2 deg)
            var running = AccuracyModel.Evaluate(cs2, new MovementTelemetry(akMaxMps, akMaxMps, true, false, false, false, false, -1, false));
            Assert.IsTrue(running.WasMovingInaccurate);
            Assert.Greater(running.MovementErrorDeg, 6.5f);
        }

        [Test]
        public void DeadlockCarbine_MinimalStrafeError_AndDashFireLock()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile dl = GameProfileRepository.FindById(profiles, "deadlock");

            var strafing = AccuracyModel.Evaluate(dl, new MovementTelemetry(6.8f, 6.8f, true, false, false, false, false, -1, false));
            Assert.IsFalse(strafing.WasMovingInaccurate);
            Assert.LessOrEqual(strafing.TotalSpreadDeg, 0.5f);

            var dashing = AccuracyModel.Evaluate(dl, new MovementTelemetry(14.5f, 6.8f, true, false, false, true, false, -1, false));
            Assert.IsTrue(dashing.FireBlocked, "Deadlock ground dash should briefly lock firing.");
        }
    }
}
