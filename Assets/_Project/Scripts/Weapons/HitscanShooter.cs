using System;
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

        public ShotResult(bool hitTarget, GameObject hitObject, Vector3 hitPoint, float distance)
        {
            HitTarget = hitTarget;
            HitObject = hitObject;
            HitPoint = hitPoint;
            Distance = distance;
        }
    }

    /// <summary>
    /// Instant zero-delay hitscan raycaster originating from CameraRig.GetAimRay() (screen center).
    /// Supports click-timing shots and continuous frame-by-frame tracking sampling.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class HitscanShooter : MonoBehaviour
    {
        [SerializeField] private RawMouseInput rawInput;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private ProceduralHitAudio hitAudio;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private LayerMask worldMask = 1;
        [SerializeField] private float maxRange = 200f;

        public bool ShootingEnabled { get; set; } = true;
        public bool ContinuousTrackingMode { get; set; } = false;

        public event Action<ShotResult> OnClickShot;
        public event Action<bool, bool, GameObject> OnTrackingTick;

        public void WireReferences(
            RawMouseInput input,
            CameraRig rig,
            ProceduralHitAudio audio,
            LayerMask targets,
            LayerMask world)
        {
            rawInput = input;
            cameraRig = rig;
            hitAudio = audio;
            targetMask = targets;
            worldMask = world;
        }

        public void SetVolume(float volume)
        {
            if (hitAudio != null) hitAudio.SetVolume(volume);
        }

        /// <summary>
        /// Performs an immediate hitscan raycast from the current camera center.
        /// Can also be invoked directly from automated tests.
        /// </summary>
        public ShotResult FireSingleHitscan()
        {
            if (cameraRig == null)
            {
                return new ShotResult(false, null, Vector3.zero, 0f);
            }

            Ray ray = cameraRig.GetAimRay();
            int combinedMask = targetMask | worldMask;

            if (Physics.Raycast(ray, out RaycastHit hit, maxRange, combinedMask, QueryTriggerInteraction.Ignore))
            {
                bool isTarget = ((1 << hit.collider.gameObject.layer) & targetMask) != 0;
                if (isTarget)
                {
                    if (hitAudio != null) hitAudio.PlayHit();
                    return new ShotResult(true, hit.collider.gameObject, hit.point, hit.distance);
                }

                if (hitAudio != null) hitAudio.PlayMiss();
                return new ShotResult(false, null, hit.point, hit.distance);
            }

            if (hitAudio != null) hitAudio.PlayMiss();
            return new ShotResult(false, null, ray.origin + ray.direction * maxRange, maxRange);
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

                if (Physics.Raycast(ray, out RaycastHit hit, maxRange, combinedMask, QueryTriggerInteraction.Ignore))
                {
                    if (((1 << hit.collider.gameObject.layer) & targetMask) != 0)
                    {
                        onTarget = true;
                        hitObj = hit.collider.gameObject;
                    }
                }

                bool firingHeld = rawInput.FireHeld;
                if (onTarget && firingHeld && hitAudio != null)
                {
                    hitAudio.TryPlayTrackTick();
                }

                OnTrackingTick?.Invoke(onTarget, firingHeld, hitObj);
            }
            else if (rawInput.FirePressedThisFrame)
            {
                ShotResult result = FireSingleHitscan();
                OnClickShot?.Invoke(result);
            }
        }
    }
}
