using AimLock.Bots;
using AimLock.Bots.Peeks;
using AimLock.Core;
using NUnit.Framework;
using UnityEngine;

namespace AimLock.Tests.EditMode
{
    public class PeekBehaviorTests
    {
        private static PeekContext MakeTestContext() => new PeekContext
        {
            HiddenPos = new Vector3(0f, 0f, 0f),
            WallEdgePos = new Vector3(1.2f, 0f, 0f),
            PeekDir = Vector3.right,
            PlayerEyePos = new Vector3(2.0f, 1.65f, -10.0f),
            MaxRunSpeedMps = 5.4f,
            BotDifficultySpeedMult = 1.0f,
            ShootBackDelayMs = 350f,
            ShootBackEnabled = true,
            UseFakeThenSwing = false
        };

        [Test]
        public void StandardTargetProfile_MatchesUserSpecifiedMetrics()
        {
            TargetProfile p = TargetProfile.LoadStandard();
            Assert.AreEqual(1.80f, p.StandingHeightMeters, 0.005f);
            Assert.AreEqual(1.40f, p.CrouchingHeightMeters, 0.005f);
            Assert.AreEqual(0.776f, p.CrouchHeightFraction, 0.005f);
            Assert.AreEqual(0.27f, p.CrouchTransitionSec, 0.005f);
        }

        [Test]
        public void ShoulderBaitPeek_KeepsCenterBehindWallEdge_AndNeverFires()
        {
            var ctx = MakeTestContext();
            var rng = new SeededRng(42);
            var peek = new ShoulderBaitPeekBehavior();
            peek.Begin(ctx, rng);

            float maxX = 0f;
            bool everFired = false;
            for (int i = 0; i < 400; i++)
            {
                var step = peek.Tick(1f / 128f);
                if (step.Position.x > maxX) maxX = step.Position.x;
                if (step.WantsFireNow) everFired = true;
                if (step.Phase == PeekPhase.Done) break;
            }

            Assert.IsFalse(everFired, "Shoulder bait peek should never fire.");
            Assert.Less(maxX, ctx.WallEdgePos.x, "Bot center/head must stay behind cover edge during Shoulder Bait.");
            Assert.Greater(maxX + 0.305f, ctx.WallEdgePos.x, "Outer shoulder must clear the wall edge to bait the shot.");
        }

        [Test]
        public void WideSwing_CommitsFartherPastEdge_ThanNormalClosePeek()
        {
            var ctx = MakeTestContext();
            float MaxReach(IPeekBehavior b)
            {
                b.Begin(ctx, new SeededRng(7));
                float maxX = 0f;
                for (int i = 0; i < 600; i++)
                {
                    var s = b.Tick(1f / 128f);
                    if (s.Position.x > maxX) maxX = s.Position.x;
                    if (s.Phase == PeekPhase.Done) break;
                }
                return maxX;
            }

            float normalMax = MaxReach(new CommitPeekBehavior(PeekType.NormalClose, 0.58f, 0.85f, 0.95f, 0.45f, 0.80f));
            float wideMax = MaxReach(new CommitPeekBehavior(PeekType.WideSwing, 1.35f, 2.05f, 1.05f, 0.50f, 0.85f));
            Assert.Greater(wideMax - normalMax, 0.55f);
        }

        [Test]
        public void CrouchPeek_ActivatesCrouchMidPeek_AndJumpSpotRisesAboveGround()
        {
            var ctx = MakeTestContext();
            var crouch = new CommitPeekBehavior(PeekType.CrouchPeek, 0.65f, 1.05f, 0.94f, 0.48f, 0.82f, crouchMidPeek: true);
            crouch.Begin(ctx, new SeededRng(99));
            bool everCrouched = false;
            for (int i = 0; i < 600; i++)
            {
                if (crouch.Tick(1f / 128f).WantsCrouch) everCrouched = true;
            }
            Assert.IsTrue(everCrouched, "Crouch peek must trigger crouch stance after clearing the wall edge.");

            var jump = new JumpSpotPeekBehavior();
            jump.Begin(ctx, new SeededRng(99));
            float maxY = 0f;
            for (int i = 0; i < 400; i++)
            {
                var s = jump.Tick(1f / 128f);
                if (s.Position.y > maxY) maxY = s.Position.y;
                if (s.Phase == PeekPhase.Done) break;
            }
            Assert.Greater(maxY, 0.9f, "Jump spot peek must follow a clear parabolic arc above 0.9m.");
        }

        [Test]
        public void ValorantPhysics_ReachesDeadzoneInRealisticTime_AndJiggleFinishesCleanly()
        {
            float v = 5.4f;
            float tDeadzone = 0f;
            for (int i = 0; i < 64; i++)
            {
                v = PeekPhysics.StepAxisVelocity(v, 0f, 5.4f, "valorant", 1f / 128f, out _);
                tDeadzone += 1f / 128f;
                if (v <= PeekPhysics.ValorantDeadzoneMps) break;
            }
            Assert.GreaterOrEqual(tDeadzone, 0.07f, "Valorant stop should not be an instant teleport.");
            Assert.LessOrEqual(tDeadzone, 0.14f, "Valorant stop must hit 1.485 m/s deadzone in ~98ms (high friction).");

            // Jiggle peek reverses and completes cleanly with zero softlock
            var ctx = MakeTestContext();
            ctx.GameId = "valorant";
            var jiggle = new JigglePeekBehavior();
            jiggle.Begin(ctx, new SeededRng(17));
            bool done = false;
            float maxVel = 0f;
            for (int i = 0; i < 900; i++)
            {
                var s = jiggle.Tick(1f / 128f);
                if (s.SpeedMps > maxVel) maxVel = s.SpeedMps;
                if (s.Phase == PeekPhase.Done) { done = true; break; }
            }
            Assert.IsTrue(done, "Jiggle peek must always terminate at Done.");
            Assert.Greater(maxVel, 3.0f, "Jiggle peek should accelerate briskly.");

            // Jump spot emits airborne + landing triggers
            var jump = new JumpSpotPeekBehavior();
            jump.Begin(ctx, new SeededRng(23));
            bool sawAir = false, sawLand = false;
            for (int i = 0; i < 400; i++)
            {
                var s = jump.Tick(1f / 128f);
                if (s.IsAirborne) sawAir = true;
                if (s.JustLanded) sawLand = true;
                if (s.Phase == PeekPhase.Done) break;
            }
            Assert.IsTrue(sawAir, "Jump spot must report IsAirborne.");
            Assert.IsTrue(sawLand, "Jump spot must report JustLanded for squash recovery.");
        }
    }
}
