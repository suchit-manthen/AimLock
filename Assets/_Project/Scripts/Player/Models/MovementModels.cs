using AimLock.Core;
using UnityEngine;

namespace AimLock.Player.Models
{
    public struct MovementInput
    {
        public Vector3 WishDirWorld; // Normalized XZ direction in world space (or zero)
        public bool WalkHeld;
        public bool CrouchHeld;
        public bool DashPressed;
        public bool JumpPressed;
    }

    public struct MovementState
    {
        public Vector3 VelocityMps; // World-space velocity in m/s
        public bool IsGrounded;
        public bool IsCrouching;
        public bool IsWalking;
        public bool IsDashing;
        public bool IsSliding;
        public float DashTimer;
        public float DashCooldownTimer;
        public Vector3 DashDir;

        public float HorizontalSpeedMps => new Vector2(VelocityMps.x, VelocityMps.z).magnitude;
    }

    public interface IMovementModel
    {
        float GetMaxRunSpeedMps(GameProfile profile);
        void Step(ref MovementState state, in MovementInput input, GameProfile profile, float dt);
    }

    /// <summary>
    /// Exact Quake/Source pmove integration for CS2 (128 Hz fixed step in Hammer Units).
    /// Naturally coasts from 215 HU/s to below 34% (73.1 HU/s) in ~200ms, or ~80ms when counter-strafing.
    /// </summary>
    public sealed class SourcePmoveModel : IMovementModel
    {
        public float GetMaxRunSpeedMps(GameProfile profile)
        {
            float hu = profile?.MovementParams?.MaxSpeedUnits > 0f ? profile.MovementParams.MaxSpeedUnits : 215f;
            float u2m = profile != null && profile.UnitToMeters > 0f ? profile.UnitToMeters : 0.0254f;
            return hu * u2m;
        }

        public void Step(ref MovementState state, in MovementInput input, GameProfile profile, float dt)
        {
            MovementConfig cfg = profile?.MovementParams ?? new MovementConfig();
            float u2m = profile != null && profile.UnitToMeters > 0f ? profile.UnitToMeters : 0.0254f;
            float m2u = 1f / u2m;

            float baseMaxHu = cfg.MaxSpeedUnits > 0f ? cfg.MaxSpeedUnits : 215f;
            float maxHu = baseMaxHu;
            if (input.CrouchHeld) maxHu *= cfg.DuckMultiplier;
            else if (input.WalkHeld) maxHu *= cfg.WalkMultiplier;

            state.IsCrouching = input.CrouchHeld;
            state.IsWalking = input.WalkHeld && !input.CrouchHeld;
            state.IsDashing = false;
            state.IsSliding = false;

            Vector2 velHu = new Vector2(state.VelocityMps.x * m2u, state.VelocityMps.z * m2u);
            Vector2 wish = new Vector2(input.WishDirWorld.x, input.WishDirWorld.z);
            float wishMag = wish.magnitude;
            if (wishMag > 0.0001f) wish /= wishMag;

            if (state.IsGrounded)
            {
                // 1. Source ground friction
                float speed = velHu.magnitude;
                if (speed > 0.001f)
                {
                    float control = Mathf.Max(speed, cfg.SvStopSpeed);
                    float drop = control * cfg.SvFriction * dt;
                    float newSpeed = Mathf.Max(0f, speed - drop);
                    velHu *= (newSpeed / speed);
                }
                else
                {
                    velHu = Vector2.zero;
                }

                // 2. Source ground accelerate
                if (wishMag > 0.0001f)
                {
                    float wishSpeed = maxHu * Mathf.Min(1f, wishMag);
                    float curSpeed = Vector2.Dot(velHu, wish);
                    float addSpeed = wishSpeed - curSpeed;
                    if (addSpeed > 0f)
                    {
                        float accelSpeed = Mathf.Min(cfg.SvAccelerate * dt * wishSpeed, addSpeed);
                        velHu += wish * accelSpeed;
                    }
                }

                // Clamp max horizontal speed slightly above cap for crisp feel
                float horiz = velHu.magnitude;
                if (horiz > maxHu && wishMag > 0.0001f)
                {
                    // Allow smooth deceleration when transitioning from run -> walk/crouch
                    float target = Mathf.MoveTowards(horiz, maxHu, baseMaxHu * cfg.SvFriction * dt);
                    velHu = velHu.normalized * target;
                }

                if (input.JumpPressed)
                {
                    state.VelocityMps.y = cfg.JumpVelocityMps;
                    state.IsGrounded = false;
                }
            }
            else
            {
                // Light Source air-strafe control
                if (wishMag > 0.0001f)
                {
                    float airWish = Mathf.Min(30f, maxHu);
                    float curSpeed = Vector2.Dot(velHu, wish);
                    float addSpeed = airWish - curSpeed;
                    if (addSpeed > 0f)
                    {
                        float accelSpeed = Mathf.Min(12f * dt * airWish, addSpeed);
                        velHu += wish * accelSpeed;
                    }
                }
                state.VelocityMps.y -= cfg.GravityMps2 * dt;
            }

            state.VelocityMps.x = velHu.x * u2m;
            state.VelocityMps.z = velHu.y * u2m;
        }
    }

    /// <summary>
    /// Crisp high-friction tactical acceleration/braking model for Valorant (Vandal = 5.4 m/s).
    /// High natural stopping power (~140ms to deadzone); counter-strafing shaves ~30ms (~105ms).
    /// </summary>
    public sealed class ValorantAccelModel : IMovementModel
    {
        public float GetMaxRunSpeedMps(GameProfile profile)
        {
            return profile?.MovementParams?.RunSpeed > 0f ? profile.MovementParams.RunSpeed : 5.4f;
        }

        public void Step(ref MovementState state, in MovementInput input, GameProfile profile, float dt)
        {
            MovementConfig cfg = profile?.MovementParams ?? new MovementConfig();
            float maxSpeed = GetMaxRunSpeedMps(profile);
            if (input.CrouchHeld) maxSpeed *= cfg.DuckMultiplier;
            else if (input.WalkHeld) maxSpeed *= cfg.WalkMultiplier;

            state.IsCrouching = input.CrouchHeld;
            state.IsWalking = input.WalkHeld && !input.CrouchHeld;
            state.IsDashing = false;
            state.IsSliding = false;

            Vector2 vel = new Vector2(state.VelocityMps.x, state.VelocityMps.z);
            Vector2 wish = new Vector2(input.WishDirWorld.x, input.WishDirWorld.z);
            bool hasInput = wish.sqrMagnitude > 0.0001f;
            if (hasInput) wish.Normalize();

            if (state.IsGrounded)
            {
                if (!hasInput)
                {
                    vel = Vector2.MoveTowards(vel, Vector2.zero, cfg.BrakingDecel * dt);
                }
                else
                {
                    Vector2 targetVel = wish * maxSpeed;
                    bool opposing = vel.sqrMagnitude > 0.01f && Vector2.Dot(vel.normalized, wish) < -0.25f;
                    float rate = opposing ? cfg.BrakingDecel * cfg.CounterStrafeBoost : cfg.Accel;
                    vel = Vector2.MoveTowards(vel, targetVel, rate * dt);
                }

                if (input.JumpPressed)
                {
                    state.VelocityMps.y = cfg.JumpVelocityMps;
                    state.IsGrounded = false;
                }
            }
            else
            {
                if (hasInput)
                {
                    vel = Vector2.MoveTowards(vel, wish * maxSpeed, cfg.Accel * 0.14f * dt);
                }
                state.VelocityMps.y -= cfg.GravityMps2 * dt;
            }

            state.VelocityMps.x = vel.x;
            state.VelocityMps.z = vel.y;
        }
    }

    /// <summary>
    /// Fast third-person hero-shooter movement for Deadlock:
    /// quick omnidirectional strafing, Shift directional Dash, and Ctrl Slide momentum.
    /// </summary>
    public sealed class DeadlockMovementModel : IMovementModel
    {
        public float GetMaxRunSpeedMps(GameProfile profile)
        {
            return profile?.MovementParams?.RunSpeed > 0f ? profile.MovementParams.RunSpeed : 6.8f;
        }

        public void Step(ref MovementState state, in MovementInput input, GameProfile profile, float dt)
        {
            MovementConfig cfg = profile?.MovementParams ?? new MovementConfig();
            float maxSpeed = GetMaxRunSpeedMps(profile);

            if (state.DashCooldownTimer > 0f) state.DashCooldownTimer = Mathf.Max(0f, state.DashCooldownTimer - dt);

            Vector2 vel = new Vector2(state.VelocityMps.x, state.VelocityMps.z);
            Vector2 wish = new Vector2(input.WishDirWorld.x, input.WishDirWorld.z);
            bool hasInput = wish.sqrMagnitude > 0.0001f;
            if (hasInput) wish.Normalize();

            // Trigger directional Dash on Shift press
            if (input.DashPressed && state.DashCooldownTimer <= 0f && !state.IsDashing)
            {
                Vector2 dir = hasInput ? wish : (vel.sqrMagnitude > 0.01f ? vel.normalized : new Vector2(0f, 1f));
                state.DashDir = new Vector3(dir.x, 0f, dir.y);
                state.DashTimer = cfg.DashDurationSec;
                state.DashCooldownTimer = cfg.DashCooldownSec;
                state.IsDashing = true;
                state.IsSliding = false;
            }

            if (state.IsDashing)
            {
                state.DashTimer -= dt;
                float dashFrac = Mathf.Clamp01(state.DashTimer / Mathf.Max(0.01f, cfg.DashDurationSec));
                // Smooth ease-out near end of dash so transition back to running feels fluid
                float currentDashSpd = Mathf.Lerp(maxSpeed * 1.08f, cfg.DashSpeed, Mathf.Sqrt(dashFrac));
                vel = new Vector2(state.DashDir.x, state.DashDir.z) * currentDashSpd;
                state.IsCrouching = false;
                state.IsWalking = false;

                // Dash-into-slide cancel on Ctrl!
                if (input.CrouchHeld && state.IsGrounded && state.DashTimer <= cfg.DashDurationSec * 0.65f)
                {
                    state.IsDashing = false;
                    state.IsSliding = true;
                    state.IsCrouching = true;
                    vel *= cfg.SlideInitialBoost * 0.78f;
                }
                else if (state.DashTimer <= 0f)
                {
                    state.IsDashing = false;
                }
            }
            else if (state.IsGrounded)
            {
                // Slide if holding crouch while moving fast
                if (input.CrouchHeld && (state.IsSliding || vel.magnitude > maxSpeed * 0.75f))
                {
                    if (!state.IsSliding)
                    {
                        state.IsSliding = true;
                        vel *= cfg.SlideInitialBoost;
                    }
                    state.IsCrouching = true;
                    state.IsWalking = false;
                    vel = Vector2.MoveTowards(vel, Vector2.zero, cfg.SlideDecel * dt);
                    if (vel.magnitude < maxSpeed * 0.35f)
                    {
                        state.IsSliding = false;
                    }
                }
                else
                {
                    state.IsSliding = false;
                    state.IsCrouching = input.CrouchHeld;
                    state.IsWalking = false;

                    float cap = state.IsCrouching ? maxSpeed * cfg.DuckMultiplier : maxSpeed;
                    if (hasInput)
                    {
                        vel = Vector2.MoveTowards(vel, wish * cap, cfg.Accel * dt);
                    }
                    else
                    {
                        vel = Vector2.MoveTowards(vel, Vector2.zero, cfg.BrakingDecel * dt);
                    }
                }

                if (input.JumpPressed)
                {
                    state.VelocityMps.y = cfg.JumpVelocityMps;
                    state.IsGrounded = false;
                    state.IsSliding = false;
                }
            }
            else
            {
                state.IsSliding = false;
                state.IsCrouching = input.CrouchHeld;
                if (hasInput)
                {
                    vel = Vector2.MoveTowards(vel, wish * maxSpeed, cfg.Accel * 0.32f * dt);
                }
                state.VelocityMps.y -= cfg.GravityMps2 * dt;
            }

            state.VelocityMps.x = vel.x;
            state.VelocityMps.z = vel.y;
        }
    }
}
