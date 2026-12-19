using AimLock.Core;
using AimLock.Player;
using UnityEngine;

namespace AimLock.Weapons
{
    /// <summary>
    /// Stylized, detailed weapon framing for all 3 games:
    /// - Valorant (FP): Sculpted crimson/titanium Vandal with handguard ribs, grip hand, and side gun buddy
    /// - CS2 (FP): Classic AK-47 with stamped receiver, walnut wood handguards, cleaning rod, and curved banana mag
    /// - Deadlock (TP): Third-person brass & gunmetal Carbine mounted on the right arm
    /// Includes frame-rate-independent exponential sway, lateral strafe roll, recoil kick, and compact muzzle flash.
    /// </summary>
    public sealed class WeaponViewmodelRig : MonoBehaviour
    {
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private MovementController movementController;
        [SerializeField] private Transform fpSocket;
        [SerializeField] private Transform tpWeaponRoot;

        [SerializeField] private GameObject vandalRoot;
        [SerializeField] private Transform vandalMuzzle;
        [SerializeField] private GameObject vandalFlash;

        [SerializeField] private GameObject ak47Root;
        [SerializeField] private Transform ak47Muzzle;
        [SerializeField] private GameObject ak47Flash;

        [SerializeField] private GameObject deadlockGunRoot;
        [SerializeField] private Transform deadlockMuzzle;
        [SerializeField] private GameObject deadlockFlash;

        public bool ViewmodelVisible { get; private set; } = true;

        private string _activeGameId = "valorant";
        private readonly Vector3 _fpRestLocalPos = new Vector3(0.245f, -0.225f, 0.42f);
        private readonly Vector3 _fpRestLocalEuler = new Vector3(1.2f, -4.5f, 1.2f);
        private float _bobPhase;
        private float _idlePhase;
        private float _recoilKick;
        private float _flashTimer;

        public void WireReferences(
            CameraRig rig,
            MovementController move,
            Transform fpRoot,
            Transform tpRoot,
            GameObject vandal, Transform valMuz, GameObject valFlash,
            GameObject ak, Transform akMuz, GameObject akFl,
            GameObject dlGun, Transform dlMuz, GameObject dlFl)
        {
            cameraRig = rig;
            movementController = move;
            fpSocket = fpRoot;
            tpWeaponRoot = tpRoot;

            vandalRoot = vandal;
            vandalMuzzle = valMuz;
            vandalFlash = valFlash;

            ak47Root = ak;
            ak47Muzzle = akMuz;
            ak47Flash = akFl;

            deadlockGunRoot = dlGun;
            deadlockMuzzle = dlMuz;
            deadlockFlash = dlFl;
        }

        public void SetViewmodelVisible(bool visible)
        {
            ViewmodelVisible = visible;
            ApplyActiveWeaponVisibility();
        }

        public void ApplyProfile(GameProfile profile)
        {
            _activeGameId = profile != null ? profile.Id.ToLowerInvariant() : "valorant";
            _recoilKick = 0f;
            _flashTimer = 0f;
            ApplyActiveWeaponVisibility();
        }

        private void ApplyActiveWeaponVisibility()
        {
            bool isVal = _activeGameId == "valorant";
            bool isCs2 = _activeGameId == "cs2";
            bool isDl = _activeGameId == "deadlock";

            if (vandalRoot != null) vandalRoot.SetActive(ViewmodelVisible && isVal);
            if (ak47Root != null) ak47Root.SetActive(ViewmodelVisible && isCs2);
            if (deadlockGunRoot != null) deadlockGunRoot.SetActive(ViewmodelVisible && isDl);

            SetFlashActive(false);
        }

        public Vector3 GetMuzzleWorldPosition()
        {
            if (_activeGameId == "valorant" && vandalMuzzle != null && vandalRoot != null && vandalRoot.activeInHierarchy)
                return vandalMuzzle.position;
            if (_activeGameId == "cs2" && ak47Muzzle != null && ak47Root != null && ak47Root.activeInHierarchy)
                return ak47Muzzle.position;
            if (_activeGameId == "deadlock" && deadlockMuzzle != null && deadlockGunRoot != null && deadlockGunRoot.activeInHierarchy)
                return deadlockMuzzle.position;

            if (cameraRig != null && cameraRig.MainCamera != null)
            {
                Transform t = cameraRig.MainCamera.transform;
                return t.position + t.right * 0.22f - t.up * 0.16f + t.forward * 0.6f;
            }
            return transform.position;
        }

        public Color GetTracerColor()
        {
            switch (_activeGameId)
            {
                case "valorant": return new Color(1.0f, 0.62f, 0.30f, 0.48f); // Subtle warm Vandal streak
                case "cs2": return new Color(1.0f, 0.90f, 0.55f, 0.45f);      // Subtle brass-white AK streak
                case "deadlock": return new Color(0.45f, 0.92f, 1.0f, 0.52f); // Crisp cyan hero streak
                default: return Color.white;
            }
        }

        public void TriggerFireVisual()
        {
            _recoilKick = 1f;
            _flashTimer = 0.028f; // Ultra-brief 2-frame tactical flash
            SetFlashActive(true);
        }

        private void SetFlashActive(bool active)
        {
            if (vandalFlash != null) vandalFlash.SetActive(active && _activeGameId == "valorant" && ViewmodelVisible);
            if (ak47Flash != null) ak47Flash.SetActive(active && _activeGameId == "cs2" && ViewmodelVisible);
            if (deadlockFlash != null) deadlockFlash.SetActive(active && _activeGameId == "deadlock" && ViewmodelVisible);
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f) SetFlashActive(false);
            }

            // Crisp exponential recoil recovery
            _recoilKick *= Mathf.Exp(-15f * dt);
            if (_recoilKick < 0.002f) _recoilKick = 0f;

            float speedFrac = movementController != null ? Mathf.Clamp01(movementController.SpeedFraction) : 0f;
            float lateralFrac = movementController != null ? movementController.LocalLateralSpeedFraction : 0f;
            bool grounded = movementController == null || movementController.CurrentState.IsGrounded;
            bool crouching = movementController != null && movementController.CurrentState.IsCrouching;

            if (fpSocket != null && _activeGameId != "deadlock")
            {
                _idlePhase += dt * 1.8f;
                float idleY = Mathf.Sin(_idlePhase) * 0.0018f;

                if (grounded && speedFrac > 0.06f)
                {
                    _bobPhase += dt * Mathf.Lerp(6.5f, 10.5f, speedFrac);
                }

                float bobScale = grounded ? speedFrac : 0f;
                float bobX = Mathf.Cos(_bobPhase) * 0.0075f * bobScale;
                float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * -0.0085f * bobScale;
                float crouchDip = crouching ? -0.018f : 0f;
                float airDip = grounded ? 0f : -0.024f;

                Vector3 recoilPos = new Vector3(0f, _recoilKick * 0.008f, -_recoilKick * 0.042f);
                Vector3 targetPos = _fpRestLocalPos + new Vector3(bobX - lateralFrac * 0.008f, idleY + bobY + crouchDip + airDip, 0f) + recoilPos;
                Vector3 targetEuler = _fpRestLocalEuler + new Vector3(-_recoilKick * 3.8f, 0f, -lateralFrac * 2.2f);

                float smooth = 1f - Mathf.Exp(-22f * dt);
                fpSocket.localPosition = Vector3.Lerp(fpSocket.localPosition, targetPos, smooth);
                fpSocket.localRotation = Quaternion.Slerp(fpSocket.localRotation, Quaternion.Euler(targetEuler), smooth);
            }
            else if (tpWeaponRoot != null && _activeGameId == "deadlock")
            {
                Vector3 rest = new Vector3(0.32f, 1.24f, 0.24f);
                Vector3 target = rest + new Vector3(0f, 0f, -_recoilKick * 0.04f);
                float smooth = 1f - Mathf.Exp(-22f * dt);
                tpWeaponRoot.localPosition = Vector3.Lerp(tpWeaponRoot.localPosition, target, smooth);
            }
        }
    }
}
