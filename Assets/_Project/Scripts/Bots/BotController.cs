using System;
using AimLock.Bots.Peeks;
using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots
{
    /// <summary>
    /// Full M3 Humanoid Peek Bot (upgraded with Valorant-reference biomechanical movement!):
    /// - Standardized 1.80m standing / 1.40m crouching (0.27s transition!) hitboxes
    /// - Zero-slip athletic stride integration driven directly by real meters displaced
    /// - Hip-yaw split, momentum banking, landing squash, rifle recoil kick &amp; real barrel muzzle flash
    /// - True 4-point LOS visibility check (Head, Chest, Left/Right Shoulders) against World cover walls
    /// - Automatic despawn after retreating behind cover so peek waves NEVER softlock
    /// </summary>
    public sealed class BotController : MonoBehaviour
    {
        private const float StrideCycleMeters = 1.90f; // Full Left+Right athletic running cycle

        [SerializeField] private BotVisualRig visualRig;
        [SerializeField] private LayerMask worldOcclusionMask = 1; // Default layer
        [SerializeField] private int targetLayer = 6;
        [SerializeField] private int maxHp = 100;

        public TargetProfile Profile { get; private set; }
        public PeekType ActivePeekType { get; private set; }
        public PeekPhase CurrentPhase { get; private set; } = PeekPhase.Done;
        public bool IsAlive { get; private set; }
        public bool WasEverVisible { get; private set; }
        public float FirstVisibleTime { get; private set; }
        public int CurrentHp { get; private set; }
        public float CrouchBlend01 { get; private set; }
        public float LastHipYawDeg => visualRig != null ? visualRig.CurrentHipYawDeg : 0f;

        public event Action<BotController> OnBotFiredAtPlayer;
        public event Action<BotController> OnBotCycleFinished;

        private IPeekBehavior _behavior;
        private Transform _hitboxRoot;
        private CapsuleCollider _headCol;
        private CapsuleCollider _chestCol;
        private CapsuleCollider _stomachCol;
        private CapsuleCollider _shoulderLCol;
        private CapsuleCollider _shoulderRCol;
        private CapsuleCollider _legsCol;

        private float _stridePhase;
        private float _maxRunSpeedMps = 5.4f;
        private Vector3 _prevPos;
        private Vector3 _playerEye;
        private bool _hitboxesBuilt;
        private bool _cycleFinishedSent;
        private GameObject _muzzleFlash;
        private float _flashTimer;
        private Material _flashMat;

        public void Initialize(BotVisualRig rig, TargetProfile profile, LayerMask worldMask, int layer)
        {
            visualRig = rig;
            Profile = profile ?? TargetProfile.LoadStandard();
            worldOcclusionMask = worldMask;
            targetLayer = layer;
            BuildHitboxes();
        }

        private void BuildHitboxes()
        {
            if (_hitboxesBuilt) return;
            _hitboxesBuilt = true;

            // Reuse serialized Hitboxes child created during scene build (never duplicate at runtime!)
            Transform existing = transform.Find("Hitboxes");
            if (existing != null)
            {
                _hitboxRoot = existing;
                _headCol = existing.Find("HB_Head")?.GetComponent<CapsuleCollider>();
                _chestCol = existing.Find("HB_Chest")?.GetComponent<CapsuleCollider>();
                _stomachCol = existing.Find("HB_Stomach")?.GetComponent<CapsuleCollider>();
                _shoulderLCol = existing.Find("HB_ShoulderL")?.GetComponent<CapsuleCollider>();
                _shoulderRCol = existing.Find("HB_ShoulderR")?.GetComponent<CapsuleCollider>();
                _legsCol = existing.Find("HB_Legs")?.GetComponent<CapsuleCollider>();
                if (_headCol != null && _chestCol != null && _stomachCol != null && _shoulderLCol != null && _shoulderRCol != null && _legsCol != null)
                {
                    foreach (var hb in existing.GetComponentsInChildren<Hitbox>(true))
                    {
                        hb.Initialize(this, hb.Zone);
                    }
                    Transform existingFlash = transform.Find("BotMuzzleFlash");
                    if (existingFlash != null)
                    {
                        _muzzleFlash = existingFlash.gameObject;
                        _muzzleFlash.SetActive(false);
                    }
                    return;
                }
            }

            if (_hitboxRoot == null)
            {
                _hitboxRoot = new GameObject("Hitboxes").transform;
                _hitboxRoot.SetParent(transform, false);
            }

            // Standardized 1.80m standing dimensions matching Blender bot 1:1
            _headCol = MakeCapsule("HB_Head", HitZone.Head, new Vector3(0f, 1.675f, 0f), 0.118f, 0.23f);
            _chestCol = MakeCapsule("HB_Chest", HitZone.Chest, new Vector3(0f, 1.33f, 0f), 0.175f, 0.38f);
            _stomachCol = MakeCapsule("HB_Stomach", HitZone.Stomach, new Vector3(0f, 1.07f, 0f), 0.135f, 0.28f);
            _shoulderLCol = MakeCapsule("HB_ShoulderL", HitZone.Shoulder, new Vector3(-0.305f, 1.30f, 0f), 0.088f, 0.44f);
            _shoulderRCol = MakeCapsule("HB_ShoulderR", HitZone.Shoulder, new Vector3(0.305f, 1.30f, 0f), 0.088f, 0.44f);
            _legsCol = MakeCapsule("HB_Legs", HitZone.Legs, new Vector3(0f, 0.46f, 0f), 0.145f, 0.92f);

            // Compact muzzle flash anchored dynamically to BotVisualRig.MuzzleTip!
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            _flashMat = new Material(unlit) { color = new Color(1f, 0.62f, 0.20f, 1f) };
            _muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _muzzleFlash.name = "BotMuzzleFlash";
            _muzzleFlash.transform.SetParent(transform, false);
            _muzzleFlash.transform.localPosition = new Vector3(0.11f, 1.38f, 0.72f);
            _muzzleFlash.transform.localScale = Vector3.one * 0.13f;
            var flashCol = _muzzleFlash.GetComponent<Collider>();
            if (flashCol != null)
            {
                if (Application.isPlaying) Destroy(flashCol);
                else DestroyImmediate(flashCol);
            }
            _muzzleFlash.GetComponent<Renderer>().sharedMaterial = _flashMat;
            _muzzleFlash.SetActive(false);
        }

        private CapsuleCollider MakeCapsule(string objName, HitZone zone, Vector3 localCenter, float radius, float height)
        {
            var go = new GameObject(objName);
            go.layer = targetLayer;
            go.transform.SetParent(_hitboxRoot, false);
            go.transform.localPosition = localCenter;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
            col.isTrigger = false;
            var hb = go.AddComponent<Hitbox>();
            hb.Initialize(this, zone);
            return col;
        }

        public void SpawnPeek(PeekType type, in PeekContext ctx, SeededRng rng)
        {
            if (Profile == null) Profile = TargetProfile.LoadStandard();
            if (!_hitboxesBuilt) BuildHitboxes();

            ActivePeekType = type;
            _playerEye = ctx.PlayerEyePos;
            _maxRunSpeedMps = ctx.MaxRunSpeedMps > 0.5f ? ctx.MaxRunSpeedMps : 5.4f;
            CurrentHp = maxHp;
            IsAlive = true;
            WasEverVisible = false;
            FirstVisibleTime = 0f;
            CrouchBlend01 = 0f;
            _stridePhase = rng.RangeFloat(0f, Mathf.PI * 2f); // Never spawn two identical robots in lockstep!
            _flashTimer = 0f;
            _cycleFinishedSent = false;
            if (_muzzleFlash != null) _muzzleFlash.SetActive(false);

            _behavior = CreateBehavior(type);
            _behavior.Begin(ctx, rng);

            transform.position = ctx.HiddenPos;
            _prevPos = ctx.HiddenPos;
            FacePlayerHorizontal(ctx.PlayerEyePos);
            SyncHitboxesToStance(0f);
            if (visualRig != null)
            {
                visualRig.ResetMotionState();
                visualRig.ApplyDynamicPose(0f, Vector3.zero, Vector3.zero, _maxRunSpeedMps, _stridePhase, false, 0f, false, 0.016f);
            }

            CurrentPhase = PeekPhase.Hidden;
            gameObject.SetActive(true);
        }

        public void Despawn()
        {
            IsAlive = false;
            CurrentPhase = PeekPhase.Done;
            gameObject.SetActive(false);
        }

        public bool ApplyHit(HitZone zone, out int damageDealt, out bool killed)
        {
            if (!IsAlive)
            {
                damageDealt = 0;
                killed = false;
                return false;
            }

            float baseDmg = 36f;
            var mults = Profile != null ? Profile.DamageMultipliers : new DamageMultipliersDto();
            float mult = zone switch
            {
                HitZone.Head => mults.Head,
                HitZone.Chest => mults.Chest,
                HitZone.Stomach => mults.Stomach,
                HitZone.Shoulder => mults.Shoulder,
                _ => mults.Legs
            };

            damageDealt = Mathf.RoundToInt(baseDmg * mult);
            CurrentHp = Mathf.Max(0, CurrentHp - damageDealt);
            killed = CurrentHp <= 0;

            if (killed)
            {
                Despawn();
            }
            return true;
        }

        public Vector3 GetHeadWorldCenter()
        {
            if (_headCol != null) return _headCol.transform.position;
            return transform.position + Vector3.up * Mathf.Lerp(1.675f, 1.275f, CrouchBlend01);
        }

        public bool CheckAnyPartVisible(Vector3 eyePos)
        {
            Vector3 head = GetHeadWorldCenter();
            Vector3 chest = _chestCol != null ? _chestCol.transform.position : (transform.position + Vector3.up * 1.3f);
            Vector3 shL = _shoulderLCol != null ? _shoulderLCol.transform.position : chest;
            Vector3 shR = _shoulderRCol != null ? _shoulderRCol.transform.position : chest;

            return IsPointUnoccluded(eyePos, head)
                || IsPointUnoccluded(eyePos, chest)
                || IsPointUnoccluded(eyePos, shL)
                || IsPointUnoccluded(eyePos, shR);
        }

        private bool IsPointUnoccluded(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.05f) return true;
            return !Physics.Raycast(from, d / dist, dist - 0.04f, worldOcclusionMask, QueryTriggerInteraction.Ignore);
        }

        public void TickBot(float dt, Vector3 playerEyePos)
        {
            if (!IsAlive || _behavior == null) return;
            _playerEye = playerEyePos;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && _muzzleFlash != null) _muzzleFlash.SetActive(false);
            }

            PeekStepOutput step = _behavior.Tick(dt);
            Vector3 delta = step.Position - _prevPos;
            float horizDisp = new Vector2(delta.x, delta.z).magnitude;
            _prevPos = step.Position;

            transform.position = step.Position;
            FacePlayerHorizontal(playerEyePos);

            // EXACT 0.27s crouch transition between 1.80m standing and 1.40m crouching!
            float crouchSec = Profile != null && Profile.CrouchTransitionSec > 0.05f ? Profile.CrouchTransitionSec : 0.27f;
            float targetCrouch = step.WantsCrouch ? 1f : 0f;
            CrouchBlend01 = Mathf.MoveTowards(CrouchBlend01, targetCrouch, dt / crouchSec);

            // ZERO-SLIP stride phase driven directly by real world meters displaced!
            if (!step.IsAirborne && horizDisp > 0.0001f)
            {
                _stridePhase += (horizDisp / StrideCycleMeters) * (Mathf.PI * 2f);
            }

            Vector3 localVel = transform.InverseTransformDirection(step.VelocityWorld);
            Vector3 localAcc = transform.InverseTransformDirection(step.AccelWorld);

            if (visualRig != null)
            {
                if (step.JustLanded) visualRig.NotifyLanded();
                visualRig.ApplyDynamicPose(
                    CrouchBlend01,
                    localVel,
                    localAcc,
                    _maxRunSpeedMps,
                    _stridePhase,
                    step.IsAirborne,
                    step.AirProgress01,
                    step.IsStopping,
                    dt);
            }
            SyncHitboxesToStance(CrouchBlend01);

            CurrentPhase = step.Phase;

            // True LOS exposure timer (starts exact frame a pixel clears cover edge!)
            if (!WasEverVisible && CheckAnyPartVisible(_playerEye))
            {
                WasEverVisible = true;
                FirstVisibleTime = Time.unscaledTime;
            }

            if (step.WantsFireNow && CheckAnyPartVisible(_playerEye))
            {
                if (visualRig != null) visualRig.NotifyShotFired();
                if (_muzzleFlash != null)
                {
                    if (visualRig != null && visualRig.MuzzleTip != null)
                    {
                        _muzzleFlash.transform.position = visualRig.MuzzleTip.position;
                    }
                    else
                    {
                        _muzzleFlash.transform.localPosition = new Vector3(0.11f, Mathf.Lerp(1.38f, 1.04f, CrouchBlend01), 0.72f);
                    }
                    _muzzleFlash.SetActive(true);
                    _flashTimer = 0.055f;
                }
                OnBotFiredAtPlayer?.Invoke(this);
            }

            if (step.Phase == PeekPhase.Done && !_cycleFinishedSent)
            {
                _cycleFinishedSent = true;
                Despawn();
                OnBotCycleFinished?.Invoke(this);
            }
        }

        private void SyncHitboxesToStance(float crouch01)
        {
            if (_headCol == null) return;
            float standHeadY = Profile != null ? Profile.StandingHeadCenterY : 1.675f;
            float crouchHeadY = Profile != null ? Profile.CrouchingHeadCenterY : 1.275f;

            // Smooth ease-out-heavy visual match (strictly 1.80m -> 1.40m crown in 0.27s!)
            float c = 1f - Mathf.Pow(1f - Mathf.Clamp01(crouch01), 1.75f);
            float headY = Mathf.Lerp(standHeadY, crouchHeadY, c);
            _headCol.transform.localPosition = new Vector3(0f, headY, 0.06f * c);
            _chestCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(1.33f, 0.99f, c), 0.04f * c);
            _stomachCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(1.07f, 0.78f, c), 0f);
            _shoulderLCol.transform.localPosition = new Vector3(-0.305f, Mathf.Lerp(1.30f, 0.96f, c), 0.03f * c);
            _shoulderRCol.transform.localPosition = new Vector3(0.305f, Mathf.Lerp(1.30f, 0.96f, c), 0.03f * c);
            _legsCol.height = Mathf.Lerp(0.92f, 0.62f, c);
            _legsCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(0.46f, 0.31f, c), 0f);
        }

        private void FacePlayerHorizontal(Vector3 eyePos)
        {
            Vector3 toPlayer = eyePos - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
        }

        private static IPeekBehavior CreateBehavior(PeekType type)
        {
            switch (type)
            {
                case PeekType.Hold:         return new HoldPeekBehavior();
                case PeekType.Jiggle:       return new JigglePeekBehavior();
                case PeekType.ShoulderBait: return new ShoulderBaitPeekBehavior();
                case PeekType.NormalClose:  return new CommitPeekBehavior(PeekType.NormalClose, 0.56f, 0.86f, 1.00f, 0.36f, 0.68f);
                // QuickPop = Ferrari Peek burst (high speed momentum swing matching Valorant video!)
                case PeekType.QuickPop:     return new CommitPeekBehavior(PeekType.QuickPop,    0.85f, 1.45f, 1.22f, 0.24f, 0.44f);
                case PeekType.WideSwing:    return new CommitPeekBehavior(PeekType.WideSwing,   1.45f, 2.20f, 1.06f, 0.40f, 0.72f);
                case PeekType.CrouchPeek:   return new CommitPeekBehavior(PeekType.CrouchPeek,  0.65f, 1.05f, 0.96f, 0.42f, 0.76f, crouchMidPeek: true);
                case PeekType.JumpSpot:     return new JumpSpotPeekBehavior();
                default:                    return new CommitPeekBehavior(PeekType.NormalClose, 0.56f, 0.86f, 1.00f, 0.36f, 0.68f);
            }
        }
    }
}
