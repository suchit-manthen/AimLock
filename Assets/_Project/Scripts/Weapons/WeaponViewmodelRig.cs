using AimLock.Core;
using AimLock.Player;
using UnityEngine;

namespace AimLock.Weapons
{
    /// <summary>
    /// Procedural stylized weapon framing for all 3 games:
    /// - Valorant (FP): Bottom-right Vandal rifle silhouette with dark receiver, crimson trim & barrel
    /// - CS2 (FP): Bottom-right AK-47 silhouette with dark steel receiver, wood handguard & curved magazine
    /// - Deadlock (TP): Third-person Carbine mounted on the character's right arm
    /// Includes movement sway, recoil kickback, and muzzle flash.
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
        private Vector3 _fpRestLocalPos = new Vector3(0.24f, -0.22f, 0.44f);
        private Vector3 _fpRestLocalEuler = new Vector3(0f, -2.5f, 0f);
        private float _bobPhase;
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
                case "valorant": return new Color(1.0f, 0.42f, 0.12f, 0.95f); // Warm Vandal orange-red tracer
                case "cs2": return new Color(1.0f, 0.85f, 0.30f, 0.95f);      // Classic AK brass-yellow tracer
                case "deadlock": return new Color(0.25f, 0.92f, 1.0f, 0.95f); // Crisp cyan hero tracer
                default: return Color.white;
            }
        }

        public void TriggerFireVisual()
        {
            _recoilKick = 1f;
            _flashTimer = 0.04f;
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
            float dt = Time.unscaledDeltaTime;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f)
                {
                    SetFlashActive(false);
                }
            }

            _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 8.5f);

            float speedFrac = movementController != null ? Mathf.Clamp01(movementController.SpeedFraction) : 0f;
            bool grounded = movementController == null || movementController.CurrentState.IsGrounded;
            bool crouching = movementController != null && movementController.CurrentState.IsCrouching;

            if (fpSocket != null && _activeGameId != "deadlock")
            {
                if (grounded && speedFrac > 0.08f)
                {
                    _bobPhase += dt * Mathf.Lerp(6f, 11.5f, speedFrac);
                }
                else
                {
                    _bobPhase = Mathf.Lerp(_bobPhase, 0f, dt * 6f);
                }

                float bobX = Mathf.Cos(_bobPhase) * 0.011f * speedFrac;
                float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * -0.012f * speedFrac;
                float crouchDip = crouching ? -0.025f : 0f;
                float airDip = grounded ? 0f : -0.03f;

                Vector3 recoilPos = new Vector3(0f, _recoilKick * 0.012f, -_recoilKick * 0.055f);
                Vector3 targetPos = _fpRestLocalPos + new Vector3(bobX, bobY + crouchDip + airDip, 0f) + recoilPos;
                Vector3 targetEuler = _fpRestLocalEuler + new Vector3(-_recoilKick * 5.2f, 0f, -bobX * 140f);

                fpSocket.localPosition = Vector3.Lerp(fpSocket.localPosition, targetPos, Mathf.Clamp01(dt * 28f));
                fpSocket.localRotation = Quaternion.Slerp(fpSocket.localRotation, Quaternion.Euler(targetEuler), Mathf.Clamp01(dt * 28f));
            }
            else if (tpWeaponRoot != null && _activeGameId == "deadlock")
            {
                // Subtle third-person weapon kickback
                Vector3 rest = new Vector3(0.32f, 1.24f, 0.24f);
                tpWeaponRoot.localPosition = rest + new Vector3(0f, 0f, -_recoilKick * 0.05f);
            }
        }
    }
}
