using System;
using AimLock.Core;
using AimLock.Player;
using UnityEngine;

namespace AimLock.Weapons
{
    public readonly struct AccuracyEvaluation
    {
        public readonly float BaseSpreadDeg;
        public readonly float MovementErrorDeg;
        public readonly float TotalSpreadDeg;
        public readonly float SpeedFraction;
        public readonly bool WasMovingInaccurate;
        public readonly bool WasAirborne;
        public readonly bool FireBlocked;

        public AccuracyEvaluation(
            float baseSpreadDeg,
            float movementErrorDeg,
            float speedFraction,
            bool wasMovingInaccurate,
            bool wasAirborne,
            bool fireBlocked)
        {
            BaseSpreadDeg = baseSpreadDeg;
            MovementErrorDeg = movementErrorDeg;
            TotalSpreadDeg = baseSpreadDeg + movementErrorDeg;
            SpeedFraction = speedFraction;
            WasMovingInaccurate = wasMovingInaccurate;
            WasAirborne = wasAirborne;
            FireBlocked = fireBlocked;
        }
    }

    /// <summary>
    /// Computes per-game weapon accuracy & movement inaccuracy cones:
    /// - Valorant (Vandal): 0.25 deg standing, 27.5% deadzone, 3.0 deg walk, 6.0 deg run (Patch 9.10), 9.0 deg air
    /// - CS2 (AK-47): 0.38 deg standing, 34% deadzone, quadratic ramp to 7.2 deg run, 11.5 deg air
    /// - Deadlock (Carbine): 0.15 deg standing, minimal 0.45 deg strafe spread, 0.25 deg slide, 1.2 deg air, brief lock during ground dash
    /// </summary>
    public static class AccuracyModel
    {
        public static AccuracyEvaluation Evaluate(GameProfile profile, in MovementTelemetry move)
        {
            AccuracyConfig cfg = profile?.Accuracy ?? new AccuracyConfig();
            string gameId = profile != null ? profile.Id : "valorant";

            if (cfg.LockFireDuringDash && move.IsDashing)
            {
                return new AccuracyEvaluation(cfg.StandingSpreadDeg, 0f, move.SpeedFraction, false, !move.IsGrounded, fireBlocked: true);
            }

            float baseSpread = move.IsCrouching ? cfg.CrouchSpreadDeg : cfg.StandingSpreadDeg;

            // Airborne penalty
            if (!move.IsGrounded)
            {
                return new AccuracyEvaluation(
                    baseSpread,
                    cfg.AirborneSpreadDeg,
                    move.SpeedFraction,
                    wasMovingInaccurate: true,
                    wasAirborne: true,
                    fireBlocked: false);
            }

            // Deadlock: hero-shooter minimal strafe error & accurate slide
            if (string.Equals(gameId, "deadlock", StringComparison.OrdinalIgnoreCase))
            {
                if (move.IsSliding)
                {
                    float slideErr = Mathf.Max(0f, cfg.SlideSpreadDeg - baseSpread);
                    return new AccuracyEvaluation(baseSpread, slideErr, move.SpeedFraction, false, false, false);
                }

                float frac = Mathf.Clamp01(move.SpeedFraction);
                float moveErr = Mathf.Max(0f, cfg.RunSpreadDeg - baseSpread) * frac;
                return new AccuracyEvaluation(baseSpread, moveErr, move.SpeedFraction, false, false, false);
            }

            // Tactical shooters (Valorant & CS2): strict deadzone threshold
            float threshold = Mathf.Clamp(cfg.InaccurateAboveFractionOfMaxSpeed, 0.05f, 0.95f);
            if (move.SpeedFraction <= threshold)
            {
                return new AccuracyEvaluation(baseSpread, 0f, move.SpeedFraction, false, false, false);
            }

            float movementError;
            if (string.Equals(gameId, "valorant", StringComparison.OrdinalIgnoreCase))
            {
                // Valorant Vandal: distinct walk band (~0.55 max speed -> 3.0 deg) and run band (1.0 -> 6.0 deg)
                const float walkBand = 0.60f;
                if (move.SpeedFraction <= walkBand)
                {
                    float t = Mathf.Clamp01((move.SpeedFraction - threshold) / (walkBand - threshold));
                    movementError = Mathf.Lerp(0.8f, cfg.WalkSpreadDeg, Mathf.Pow(t, 0.85f));
                }
                else
                {
                    float t = Mathf.Clamp01((move.SpeedFraction - walkBand) / (1f - walkBand));
                    movementError = Mathf.Lerp(cfg.WalkSpreadDeg, cfg.RunSpreadDeg, Mathf.Pow(t, cfg.MovementRampExponent));
                }
            }
            else
            {
                // CS2 AK-47: ramps sharply above 34% max speed up to full running inaccuracy
                float normalized = Mathf.Clamp01((move.SpeedFraction - threshold) / (1f - threshold));
                float curved = Mathf.Pow(normalized, Mathf.Max(0.5f, cfg.MovementRampExponent));
                movementError = Mathf.Lerp(0.9f, cfg.RunSpreadDeg, curved);
            }

            return new AccuracyEvaluation(
                baseSpread,
                movementError,
                move.SpeedFraction,
                wasMovingInaccurate: true,
                wasAirborne: false,
                fireBlocked: false);
        }

        /// <summary>
        /// Perturbs aimDir uniformly within a circular cone of radius maxSpreadDeg.
        /// </summary>
        public static Vector3 SampleSpreadDirection(Vector3 aimDir, float maxSpreadDeg, SeededRng rng, out float sampledAngleDeg)
        {
            aimDir = aimDir.normalized;
            if (maxSpreadDeg <= 0.0001f || rng == null)
            {
                sampledAngleDeg = 0f;
                return aimDir;
            }

            // Uniform-area disk sampling: radius = sqrt(u) * maxSpreadDeg
            float u = (float)rng.NextDouble();
            float theta = (float)(rng.NextDouble() * Math.PI * 2.0);
            float radiusDeg = Mathf.Sqrt(u) * maxSpreadDeg;
            sampledAngleDeg = radiusDeg;

            // Build orthonormal basis around aimDir
            Vector3 upRef = Mathf.Abs(Vector3.Dot(aimDir, Vector3.up)) > 0.98f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(upRef, aimDir).normalized;
            Vector3 up = Vector3.Cross(aimDir, right).normalized;

            float rad = radiusDeg * Mathf.Deg2Rad;
            float sinR = Mathf.Sin(rad);
            float cosR = Mathf.Cos(rad);
            Vector3 offset = (right * Mathf.Cos(theta) + up * Mathf.Sin(theta)) * sinR;
            return (aimDir * cosR + offset).normalized;
        }
    }
}
