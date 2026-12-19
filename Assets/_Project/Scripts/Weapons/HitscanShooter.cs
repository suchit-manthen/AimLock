using System;
using AimLock.Core;
using AimLock.Input;
using AimLock.Player;
using UnityEngine;

namespace AimLock.Weapons
{
    public readonly struct ShotResult
    {
        public readonly bool HitTarget;
        public readonly GameObject HitObject;
        public readonly Vector3 HitPoint;
        public readonly float Distance;
        public readonly float BaseSpreadDeg;
        public readonly float MovementErrorDeg;
        public readonly float SampledDeviationDeg;
        public readonly float SpeedFraction;
        public readonly bool WasMovingInaccurate;
        public readonly bool WasAirborne;
        public readonly double CounterStrafeMs;

        public ShotResult(
            bool hitTarget,
            GameObject hitObject,
            Vector3 hitPoint,
            float distance,
            float baseSpreadDeg = 0f,
            float movementErrorDeg = 0f,
            float sampledDeviationDeg = 0f,
            float speedFraction = 0f,
            bool wasMovingInaccurate = false,
            bool wasAirborne = false,
            double counterStrafeMs = -1.0)
        {
            HitTarget = hitTarget;
            HitObject = hitObject;
            HitPoint = hitPoint;
            Distance = distance;
            BaseSpreadDeg = baseSpreadDeg;
            MovementErrorDeg = movementErrorDeg;
            SampledDeviationDeg = sampledDeviationDeg;
            SpeedFraction = speedFraction;
            WasMovingInaccurate = wasMovingInaccurate;
            WasAirborne = wasAirborne;
            CounterStrafeMs = counterStrafeMs;
        }
    }

    /// <summary>
    /// Instant zero-delay hitscan raycaster originating from CameraRig.GetAimRay() (screen center),
    /// applying per-game movement inaccuracy cones (Vandal / AK-47 / Deadlock), viewmodel kick, and bullet tracers.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class HitscanShooter : MonoBehaviour
    {
        [SerializeField] private RawMouseInput rawInput;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private MovementController movementController;
        [SerializeField] private WeaponViewmodelRig weaponViewmodel;
        [SerializeField] private BulletTracerPool tracerPool;
        [SerializeField] private ProceduralHitAudio hitAudio;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private LayerMask worldMask = 1;
        [SerializeField] private float maxRange = 200f;

        public bool ShootingEnabled { get; set; } = true;
        public bool ContinuousTrackingMode { get; set; } = false;
        public bool ApplyMovementSpread { get; set; } = true;

        public event Action<ShotResult> OnClickShot;
        public event Action<bool, bool, GameObject> OnTrackingTick;

        private SeededRng _spreadRng = new SeededRng();
        private float _trackingTracerCooldown;

        public void WireReferences(
            RawMouseInput input,
            CameraRig rig,
            MovementController move,
            WeaponViewmodelRig viewmodel,
            BulletTracerPool tracers,
            ProceduralHitAudio audio,
            LayerMask targets,
            LayerMask world)
        {
            rawInput = input;
            cameraRig = rig;
            movementController = move;
            weaponViewmodel = viewmodel;
            tracerPool = tracers;
            hitAudio = audio;
            targetMask = targets;
            worldMask = world;
        }

        public void WireReferences(
            RawMouseInput input,
            CameraRig rig,
            ProceduralHitAudio audio,
            LayerMask targets,
            LayerMask world)
        {
            WireReferences(input, rig, null, null, null, audio, targets, world);
        }

        public void SetVolume(float volume)
        {
            if (hitAudio != null) hitAudio.SetVolume(volume);
        }

        public void SetTracersEnabled(bool enabled)
        {
            if (tracerPool != null) tracerPool.TracersEnabled = enabled;
        }

        public void ResetSeed(int? seed = null)
        {
            _spreadRng = new SeededRng(seed);
        }

        public ShotResult FireSingleHitscan()
        {
            if (cameraRig == null)
            {
                return new ShotResult(false, null, Vector3.zero, 0f);
            }

            GameProfile profile = cameraRig.ActiveProfile;
            MovementTelemetry move = movementController != null
                ? movementController.GetTelemetry()
                : new MovementTelemetry(0f, 5.4f, true, false, false, false, false, -1.0, false);

            AccuracyEvaluation acc = ApplyMovementSpread && profile != null
                ? AccuracyModel.Evaluate(profile, move)
                : new AccuracyEvaluation(0f, 0f, move.SpeedFraction, false, !move.IsGrounded, false);

            if (acc.FireBlocked)
            {
                return new ShotResult(false, null, Vector3.zero, 0f, acc.BaseSpreadDeg, acc.MovementErrorDeg, 0f, acc.SpeedFraction, false, acc.WasAirborne, -1.0);
            }

            double csMs = -1.0;
            if (!acc.WasMovingInaccurate && move.HasFreshCounterStrafe)
            {
                csMs = move.LastCounterStrafeMs;
                movementController?.ConsumeCounterStrafeSample();
            }

            Ray centerRay = cameraRig.GetAimRay();
            Vector3 shotDir = AccuracyModel.SampleSpreadDirection(centerRay.direction, acc.TotalSpreadDeg, _spreadRng, out float sampledDeg);
            Ray shotRay = new Ray(centerRay.origin, shotDir);

            int combinedMask = targetMask | worldMask;
            bool hitTarget = false;
            GameObject hitObj = null;
            Vector3 hitPoint = shotRay.origin + shotRay.direction * maxRange;
            float dist = maxRange;
            bool hitSurface = false;

            if (Physics.Raycast(shotRay, out RaycastHit hit, maxRange, combinedMask, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point;
                dist = hit.distance;
                hitSurface = true;
                hitTarget = ((1 << hit.collider.gameObject.layer) & targetMask) != 0;
                if (hitTarget)
                {
                    hitObj = hit.collider.gameObject;
                }
            }

            if (weaponViewmodel != null)
            {
                weaponViewmodel.TriggerFireVisual();
            }

            movementController?.NotifyShotFeedback(acc.WasMovingInaccurate, csMs);

            if (tracerPool != null)
            {
                Vector3 muzzle = weaponViewmodel != null ? weaponViewmodel.GetMuzzleWorldPosition() : centerRay.origin;
                Color tracerColor = acc.WasMovingInaccurate
                    ? new Color(1f, 0.52f, 0.22f, 0.65f)
                    : (weaponViewmodel != null ? weaponViewmodel.GetTracerColor() : Color.white);
                tracerPool.SpawnTracer(muzzle, hitPoint, tracerColor, hitSurface && !hitTarget, emphasizeMovingError: acc.WasMovingInaccurate);
            }

            if (hitAudio != null)
            {
                if (hitTarget) hitAudio.PlayHit();
                else hitAudio.PlayMiss();
            }

            return new ShotResult(
                hitTarget,
                hitObj,
                hitPoint,
                dist,
                acc.BaseSpreadDeg,
                acc.MovementErrorDeg,
                sampledDeg,
                acc.SpeedFraction,
                acc.WasMovingInaccurate,
                acc.WasAirborne,
                csMs);
        }

        private void Update()
        {
            if (!ShootingEnabled || rawInput == null || cameraRig == null || rawInput.GameplayInputBlocked)
            {
                return;
            }

            if (ContinuousTrackingMode)
            {
                Ray ray = cameraRig.GetAimRay();
                int combinedMask = targetMask | worldMask;
                bool onTarget = false;
                GameObject hitObj = null;
                Vector3 hitPoint = ray.origin + ray.direction * 30f;
                bool hitAny = false;

                if (Physics.Raycast(ray, out RaycastHit hit, maxRange, combinedMask, QueryTriggerInteraction.Ignore))
                {
                    hitPoint = hit.point;
                    hitAny = true;
                    if (((1 << hit.collider.gameObject.layer) & targetMask) != 0)
                    {
                        onTarget = true;
                        hitObj = hit.collider.gameObject;
                    }
                }

                bool firingHeld = rawInput.FireHeld;
                bool dashLocked = movementController != null && movementController.CurrentState.IsDashing
                    && cameraRig.ActiveProfile != null && cameraRig.ActiveProfile.Accuracy.LockFireDuringDash;

                if (firingHeld && !dashLocked)
                {
                    _trackingTracerCooldown -= Time.unscaledDeltaTime;
                    if (_trackingTracerCooldown <= 0f)
                    {
                        _trackingTracerCooldown = 0.11f;
                        weaponViewmodel?.TriggerFireVisual();
                        if (tracerPool != null)
                        {
                            Vector3 muzzle = weaponViewmodel != null ? weaponViewmodel.GetMuzzleWorldPosition() : ray.origin;
                            Color c = weaponViewmodel != null ? weaponViewmodel.GetTracerColor() : Color.cyan;
                            tracerPool.SpawnTracer(muzzle, hitPoint, c, hitAny && !onTarget, emphasizeMovingError: false);
                        }
                    }

                    if (onTarget && hitAudio != null)
                    {
                        hitAudio.TryPlayTrackTick();
                    }
                }

                OnTrackingTick?.Invoke(onTarget, firingHeld && !dashLocked, hitObj);
            }
            else if (rawInput.FirePressedThisFrame)
            {
                ShotResult result = FireSingleHitscan();
                if (result.Distance > 0f || result.HitTarget || result.HitPoint != Vector3.zero)
                {
                    OnClickShot?.Invoke(result);
                }
            }
        }
    }
}
