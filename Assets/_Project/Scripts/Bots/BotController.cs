using System;
using AimLock.Bots.Peeks;
using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots
{
    /// <summary>
    /// Full M3 Humanoid Peek Bot:
    /// - Standardized 1.80m standing / 1.40m crouching (0.27s transition!) hitboxes
    /// - True 3-point LOS visibility check (Head, Chest, Outer Shoulder) against World cover walls
    /// - Logs exact frame when bot becomes visible to player eye (for true reaction time & TTK)
    /// - Runs any of the 8 human-like IPeekBehavior strategies
    /// </summary>
    public sealed class BotController : MonoBehaviour
    {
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

            _hitboxRoot = new GameObject("Hitboxes").transform;
            _hitboxRoot.SetParent(transform, false);

            // Standardized 1.80m standing dimensions matching Blender bot 1:1
            _headCol = MakeCapsule("HB_Head", HitZone.Head, new Vector3(0f, 1.675f, 0f), 0.118f, 0.23f);
            _chestCol = MakeCapsule("HB_Chest", HitZone.Chest, new Vector3(0f, 1.33f, 0f), 0.175f, 0.38f);
            _stomachCol = MakeCapsule("HB_Stomach", HitZone.Stomach, new Vector3(0f, 1.07f, 0f), 0.135f, 0.28f);
            _shoulderLCol = MakeCapsule("HB_ShoulderL", HitZone.Shoulder, new Vector3(-0.305f, 1.30f, 0f), 0.088f, 0.44f);
            _shoulderRCol = MakeCapsule("HB_ShoulderR", HitZone.Shoulder, new Vector3(0.305f, 1.30f, 0f), 0.088f, 0.44f);
            _legsCol = MakeCapsule("HB_Legs", HitZone.Legs, new Vector3(0f, 0.46f, 0f), 0.145f, 0.92f);

            // Compact muzzle flash indicator when bot shoots back
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            _flashMat = new Material(unlit) { color = new Color(1f, 0.55f, 0.15f, 1f) };
            _muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _muzzleFlash.name = "BotMuzzleFlash";
            _muzzleFlash.transform.SetParent(transform, false);
            _muzzleFlash.transform.localPosition = new Vector3(0.18f, 1.36f, 0.36f);
            _muzzleFlash.transform.localScale = Vector3.one * 0.14f;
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
            CurrentHp = maxHp;
            IsAlive = true;
            WasEverVisible = false;
            FirstVisibleTime = 0f;
            CrouchBlend01 = 0f;
            _stridePhase = 0f;
            _flashTimer = 0f;
            _cycleFinishedSent = false;
            if (_muzzleFlash != null) _muzzleFlash.SetActive(false);

            _behavior = CreateBehavior(type);
            _behavior.Begin(ctx, rng);

            transform.position = ctx.HiddenPos;
            FacePlayerHorizontal(ctx.PlayerEyePos);
            SyncHitboxesToStance(0f);
            if (visualRig != null) visualRig.ApplyPose(0f, 0f, 0f);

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
            // 4-point raycast against World cover layer: head, chest, left & right outer shoulders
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
            transform.position = step.Position;
            FacePlayerHorizontal(playerEyePos);

            // EXACT 0.27s crouch transition between 1.80m standing and 1.40m crouching!
            float crouchSec = Profile != null && Profile.CrouchTransitionSec > 0.05f ? Profile.CrouchTransitionSec : 0.27f;
            float targetCrouch = step.WantsCrouch ? 1f : 0f;
            CrouchBlend01 = Mathf.MoveTowards(CrouchBlend01, targetCrouch, dt / crouchSec);

            _stridePhase += dt * step.SpeedMps * 2.2f;
            if (visualRig != null)
            {
                visualRig.ApplyPose(CrouchBlend01, step.SpeedMps / 5.4f, _stridePhase);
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
                if (_muzzleFlash != null)
                {
                    _muzzleFlash.transform.localPosition = new Vector3(0.18f, Mathf.Lerp(1.36f, 1.02f, CrouchBlend01), 0.36f);
                    _muzzleFlash.SetActive(true);
                    _flashTimer = 0.06f;
                }
                OnBotFiredAtPlayer?.Invoke(this);
            }

            if (step.Phase == PeekPhase.Done && !_cycleFinishedSent)
            {
                _cycleFinishedSent = true;
                // CRITICAL FIX: Despawn bot once it retreats back behind cover so RangeDrillManager
                // immediately schedules the next peek instead of stalling behind the wall forever!
                Despawn();
                OnBotCycleFinished?.Invoke(this);
            }
        }

        private void SyncHitboxesToStance(float crouch01)
        {
            if (_headCol == null) return;
            float standHeadY = Profile != null ? Profile.StandingHeadCenterY : 1.675f;
            float crouchHeadY = Profile != null ? Profile.CrouchingHeadCenterY : 1.275f;

            // Head drops EXACTLY -0.40m (1.80m crown -> 1.40m crown) matching user spec table!
            float headY = Mathf.Lerp(standHeadY, crouchHeadY, crouch01);
            _headCol.transform.localPosition = new Vector3(0f, headY, 0.06f * crouch01);
            _chestCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(1.33f, 0.99f, crouch01), 0.04f * crouch01);
            _stomachCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(1.07f, 0.78f, crouch01), 0f);
            _shoulderLCol.transform.localPosition = new Vector3(-0.305f, Mathf.Lerp(1.30f, 0.96f, crouch01), 0.03f * crouch01);
            _shoulderRCol.transform.localPosition = new Vector3(0.305f, Mathf.Lerp(1.30f, 0.96f, crouch01), 0.03f * crouch01);
            _legsCol.height = Mathf.Lerp(0.92f, 0.62f, crouch01);
            _legsCol.transform.localPosition = new Vector3(0f, Mathf.Lerp(0.46f, 0.31f, crouch01), 0f);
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
                case PeekType.NormalClose:  return new CommitPeekBehavior(PeekType.NormalClose, 0.58f, 0.85f, 0.95f, 0.45f, 0.80f);
                case PeekType.QuickPop:     return new CommitPeekBehavior(PeekType.QuickPop,    0.45f, 0.72f, 1.18f, 0.28f, 0.50f);
                case PeekType.WideSwing:    return new CommitPeekBehavior(PeekType.WideSwing,   1.35f, 2.05f, 1.05f, 0.50f, 0.85f);
                case PeekType.CrouchPeek:   return new CommitPeekBehavior(PeekType.CrouchPeek,  0.65f, 1.05f, 0.94f, 0.48f, 0.82f, crouchMidPeek: true);
                case PeekType.JumpSpot:     return new JumpSpotPeekBehavior();
                default:                    return new CommitPeekBehavior(PeekType.NormalClose, 0.58f, 0.85f, 0.95f, 0.45f, 0.80f);
            }
        }
    }
}
