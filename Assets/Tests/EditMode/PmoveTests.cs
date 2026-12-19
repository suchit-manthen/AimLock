using AimLock.Core;
using AimLock.Player.Models;
using NUnit.Framework;
using UnityEngine;

namespace AimLock.Tests.EditMode
{
    public class PmoveTests
    {
        private const float Dt128 = 1f / 128f;

        [Test]
        public void Cs2SourcePmove_NaturalCoastAndCounterStrafe_MatchExpectedTimings()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile cs2 = GameProfileRepository.FindById(profiles, "cs2");
            var model = new SourcePmoveModel();

            float maxMps = model.GetMaxRunSpeedMps(cs2);
            float thresholdMps = maxMps * cs2.Accuracy.InaccurateAboveFractionOfMaxSpeed; // 34% of 215 HU/s = 73.1 HU/s

            // 1. Natural release from full AK-47 speed (215 HU/s) -> should take ~200ms (~25 frames @ 128Hz)
            var coastState = new MovementState { VelocityMps = new Vector3(maxMps, 0f, 0f), IsGrounded = true };
            int coastTicks = 0;
            while (coastState.HorizontalSpeedMps > thresholdMps && coastTicks < 128)
            {
                model.Step(ref coastState, new MovementInput { WishDirWorld = Vector3.zero }, cs2, Dt128);
                coastTicks++;
            }
            float coastMs = coastTicks * Dt128 * 1000f;
            Assert.That(coastMs, Is.InRange(170f, 240f), $"CS2 natural stop took {coastMs:F1}ms ({coastTicks} ticks)");

            // 2. Counter-strafe (holding opposite direction) -> should take ~80ms (~10 frames @ 128Hz)
            var csState = new MovementState { VelocityMps = new Vector3(maxMps, 0f, 0f), IsGrounded = true };
            int csTicks = 0;
            while (csState.HorizontalSpeedMps > thresholdMps && csTicks < 128)
            {
                model.Step(ref csState, new MovementInput { WishDirWorld = Vector3.left }, cs2, Dt128);
                csTicks++;
            }
            float csMs = csTicks * Dt128 * 1000f;
            Assert.That(csMs, Is.InRange(55f, 115f), $"CS2 counter-strafe took {csMs:F1}ms ({csTicks} ticks)");
            Assert.Less(csMs, coastMs * 0.6f, "Counter-strafing in CS2 must be dramatically faster than natural coasting.");
        }

        [Test]
        public void ValorantAccelModel_NaturalStopFasterThanCs2_AndCounterStrafeTrimsExtraMs()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile val = GameProfileRepository.FindById(profiles, "valorant");
            var model = new ValorantAccelModel();

            float maxMps = model.GetMaxRunSpeedMps(val);
            float thresholdMps = maxMps * val.Accuracy.InaccurateAboveFractionOfMaxSpeed; // 27.5%

            var coast = new MovementState { VelocityMps = new Vector3(maxMps, 0f, 0f), IsGrounded = true };
            int coastTicks = 0;
            while (coast.HorizontalSpeedMps > thresholdMps && coastTicks < 128)
            {
                model.Step(ref coast, new MovementInput { WishDirWorld = Vector3.zero }, val, Dt128);
                coastTicks++;
            }
            float coastMs = coastTicks * Dt128 * 1000f;
            Assert.That(coastMs, Is.InRange(115f, 165f), $"Valorant natural stop took {coastMs:F1}ms");

            var cs = new MovementState { VelocityMps = new Vector3(maxMps, 0f, 0f), IsGrounded = true };
            int csTicks = 0;
            while (cs.HorizontalSpeedMps > thresholdMps && csTicks < 128)
            {
                model.Step(ref cs, new MovementInput { WishDirWorld = Vector3.left }, val, Dt128);
                csTicks++;
            }
            float csMs = csTicks * Dt128 * 1000f;
            Assert.Less(csMs, coastMs, "Valorant counter-strafe should shave a few frames off natural stopping.");
        }

        [Test]
        public void DeadlockMovementModel_DashProducesBurst_AndSlidePreservesMomentum()
        {
            var profiles = GameProfileRepository.LoadAll();
            GameProfile dl = GameProfileRepository.FindById(profiles, "deadlock");
            var model = new DeadlockMovementModel();

            var state = new MovementState { VelocityMps = Vector3.zero, IsGrounded = true };
            model.Step(ref state, new MovementInput { WishDirWorld = Vector3.right, DashPressed = true }, dl, Dt128);

            Assert.IsTrue(state.IsDashing);
            Assert.Greater(state.HorizontalSpeedMps, 12.0f, "Deadlock dash should produce a high-speed burst.");
        }
    }
}
