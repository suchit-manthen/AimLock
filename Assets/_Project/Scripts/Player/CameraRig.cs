using AimLock.Core;
using UnityEngine;

namespace AimLock.Player
{
    /// <summary>
    /// Manages First-Person (Valorant, CS2) and Third-Person Right-Shoulder (Deadlock) cameras,
    /// automatic per-game FOV parity, collision pull-in, and crosshair-true aim raycasting.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private LookController lookController;
        [SerializeField] private MovementController movementController;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform thirdPersonBodyVisual;
        [SerializeField] private LayerMask collisionMask = 1; // Default/World layer
        [SerializeField] private float cameraCollisionRadius = 0.18f;

        public GameProfile ActiveProfile { get; private set; }
        public double DeadlockUserHFovDeg { get; private set; } = 90.0;
        public double AppliedVerticalFovDeg { get; private set; } = 70.5328;
        public double AppliedHorizontalFovDeg { get; private set; } = 103.0;
        public bool IsThirdPerson => ActiveProfile != null && ActiveProfile.IsThirdPerson;

        public Camera MainCamera => mainCamera;

        private int _lastWidth;
        private int _lastHeight;

        public void WireReferences(LookController look, MovementController move, Camera cam, Transform tpVisual, LayerMask worldMask)
        {
            lookController = look;
            movementController = move;
            mainCamera = cam;
            thirdPersonBodyVisual = tpVisual;
            collisionMask = worldMask;
        }

        public void WireReferences(LookController look, Camera cam, Transform tpVisual, LayerMask worldMask)
        {
            WireReferences(look, null, cam, tpVisual, worldMask);
        }

        public void ApplyProfile(GameProfile profile, double deadlockUserHFovDeg)
        {
            ActiveProfile = profile;
            DeadlockUserHFovDeg = deadlockUserHFovDeg;

            if (thirdPersonBodyVisual != null)
            {
                thirdPersonBodyVisual.gameObject.SetActive(IsThirdPerson);
            }

            UpdateFov();
            UpdateCameraTransform();
        }

        public void SetDeadlockHorizontalFov(double hFovDeg)
        {
            DeadlockUserHFovDeg = hFovDeg;
            UpdateFov();
        }

        /// <summary>
        /// Aim ray always originates from the camera through screen center (crosshair-true for both FP and TP).
        /// </summary>
        public Ray GetAimRay()
        {
            if (mainCamera == null)
            {
                return new Ray(transform.position, transform.forward);
            }
            return new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        }

        public void UpdateFov()
        {
            if (mainCamera == null)
            {
                return;
            }

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            double aspect = _lastHeight > 0 ? (double)_lastWidth / _lastHeight : FovMath.Aspect16x9;

            FovConfig cfg = ActiveProfile != null ? ActiveProfile.Fov : null;
            AppliedVerticalFovDeg = FovMath.ComputeVerticalFov(cfg, aspect, DeadlockUserHFovDeg);
            AppliedHorizontalFovDeg = FovMath.VerticalToHorizontal(AppliedVerticalFovDeg, aspect);
            mainCamera.fieldOfView = (float)AppliedVerticalFovDeg;
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                UpdateFov();
            }

            UpdateCameraTransform();
        }

        public void UpdateCameraTransform()
        {
            if (mainCamera == null || lookController == null)
            {
                return;
            }

            float eyeHeight = movementController != null
                ? movementController.CurrentEyeHeightMeters
                : (ActiveProfile != null ? ActiveProfile.EyeHeightMeters : 1.63f);
            Vector3 eyePivot = transform.position + Vector3.up * eyeHeight;
            Quaternion lookRot = lookController.Orientation;

            if (!IsThirdPerson)
            {
                mainCamera.transform.SetPositionAndRotation(eyePivot, lookRot);
            }
            else
            {
                // Rotate and crouch-scale third-person body to match movement state
                if (thirdPersonBodyVisual != null)
                {
                    thirdPersonBodyVisual.rotation = lookController.HorizontalOrientation;
                    bool low = movementController != null && (movementController.CurrentState.IsCrouching || movementController.CurrentState.IsSliding);
                    Vector3 targetScale = low ? new Vector3(1.05f, 0.72f, 1.05f) : Vector3.one;
                    thirdPersonBodyVisual.localScale = Vector3.Lerp(thirdPersonBodyVisual.localScale, targetScale, Mathf.Clamp01(Time.unscaledDeltaTime * 16f));
                }

                Vector3 offset = ActiveProfile.ShoulderOffset;
                Vector3 desiredPos = eyePivot + lookRot * offset;
                Vector3 toCam = desiredPos - eyePivot;
                float dist = toCam.magnitude;

                Vector3 finalPos = desiredPos;
                if (dist > 0.01f && Physics.SphereCast(
                        eyePivot,
                        cameraCollisionRadius,
                        toCam / dist,
                        out RaycastHit hit,
                        dist,
                        collisionMask,
                        QueryTriggerInteraction.Ignore))
                {
                    finalPos = eyePivot + (toCam / dist) * Mathf.Max(0.25f, hit.distance - 0.05f);
                }

                mainCamera.transform.SetPositionAndRotation(finalPos, lookRot);
            }
        }
    }
}
