using System;
using System.Collections.Generic;
using AimLock.Bots;
using AimLock.Core;
using AimLock.Input;
using AimLock.Player;
using AimLock.Stats;
using AimLock.Weapons;
using UnityEngine;

namespace AimLock.Scenarios
{
    /// <summary>
    /// Unified scenario manager for ALL Aim_Lock drills:
    ///   - Aim Range (X = 0): Gridshot, Microshot, Square Tiles, Simple Tracking, Strafe & Counter-Strafe, 360 Cal
    ///   - Tactical Peek Arena (X = 60): Corner Peek Duel, Jiggle & Shoulder Bait, Wide/Quick, Crouch & Jump, Double-Peek Pillar
    /// </summary>
    public sealed class RangeDrillManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RawMouseInput rawInput;
        [SerializeField] private LookController lookController;
        [SerializeField] private MovementController movementController;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private HitscanShooter shooter;
        [SerializeField] private Calibration360Controller calibrationController;
        [SerializeField] private GameObject calibrationWallLine;

        [Header("Range Materials & Layout")]
        [SerializeField] private Material ballTargetMaterial;
        [SerializeField] private Material trackingTargetMaterial;
        [SerializeField] private Material hitHighlightMaterial;
        [SerializeField] private Vector3 arenaCenter = new Vector3(0f, 2.2f, 10.5f);
        [SerializeField] private int targetLayer = 6;

        [Header("M3 Tactical Peek Arena")]
        [SerializeField] private BotController peekBotA;
        [SerializeField] private BotController peekBotB;
        [SerializeField] private Vector3 peekArenaOrigin = new Vector3(60f, 0f, 0f);

        public AimDrillType ActiveDrill { get; private set; } = AimDrillType.GridshotBalls;
        public DrillStats Stats { get; } = new DrillStats();
        public float RoundDurationSec { get; private set; } = 60f;
        public bool FreeplayMode { get; private set; } = false;
        public bool IsPaused { get; private set; } = false;
        public int PeekLaneIndex { get; private set; } = 1;       // 0=6m, 1=11m, 2=18m
        public BotDifficulty Difficulty { get; private set; } = BotDifficulty.Medium;

        public event Action<bool> OnTargetHitVisual;
        public event Action OnDrillStateChanged;
        public event Action OnRoundFinished;
        public event Action<string, Color> OnPeekFeedbackToast;

        private readonly List<AimTarget> _spherePool = new List<AimTarget>(4);
        private readonly List<AimTarget> _squarePool = new List<AimTarget>(4);
        private AimTarget _trackingTarget;
        private TrackingMotion _trackingMotion;

        private readonly HashSet<int> _occupiedCells = new HashSet<int>();
        private readonly List<int> _freeCellsBuffer = new List<int>(32);
        private SeededRng _rng = new SeededRng();
        private int _gridCols = 4;
        private int _gridRows = 4;
        private float _gridSpacingX = 1.15f;
        private float _gridSpacingY = 1.05f;
        private float _overrideRowY = -1f;
        private Vector3 _currentTargetScale = Vector3.one * 0.62f;
        private bool _roundEndNotified;
        private bool _poolsInitialized;

        // M3 Peek Arena state
        private AngleNodeData _nodeCornerLeft;
        private AngleNodeData _nodePillarLeft;
        private AngleNodeData _nodePillarRight;
        private AngleNodeData _nodeDoorGap;
        private float _nextWaveDelay;
        private bool _waitingNextWave;
        private bool _botAFirstShotLogged;
        private bool _botBFirstShotLogged;
        private float _botBStaggerTimer;
        private bool _botBPendingSpawn;
        private PeekContext _pendingBotBCtx;
        private PeekType _pendingBotBType;

        public void WireReferences(
            RawMouseInput input,
            LookController look,
            MovementController move,
            CameraRig rig,
            HitscanShooter hitscan,
            Calibration360Controller calibration,
            GameObject calLine,
            Material ballMat,
            Material trackMat,
            Material highlightMat,
            int layer,
            BotController botA = null,
            BotController botB = null,
            Vector3? peekOrigin = null)
        {
            rawInput = input;
            lookController = look;
            movementController = move;
            cameraRig = rig;
            shooter = hitscan;
            calibrationController = calibration;
            calibrationWallLine = calLine;
            ballTargetMaterial = ballMat;
            trackingTargetMaterial = trackMat;
            hitHighlightMaterial = highlightMat;
            targetLayer = layer;
            peekBotA = botA;
            peekBotB = botB;
            if (peekOrigin.HasValue) peekArenaOrigin = peekOrigin.Value;
        }

        private void Awake()
        {
            BuildAngleNodes();
        }

        private void BuildAngleNodes()
        {
            // Station A: Left Corner Wall (Wall edge at local X = -5.0, Z = 1.0 -> bot behind wall at Z = 2.0)
            _nodeCornerLeft = new AngleNodeData
            {
                Id = "corner_left",
                HiddenPos = peekArenaOrigin + new Vector3(-6.25f, 0f, 2.0f),
                WallEdgePos = peekArenaOrigin + new Vector3(-5.05f, 0f, 2.0f),
                PeekDir = Vector3.right,
                AllowedPeeks = new[] { PeekType.NormalClose, PeekType.Jiggle, PeekType.ShoulderBait, PeekType.QuickPop, PeekType.WideSwing, PeekType.CrouchPeek }
            };

            // Station B: Center Pillar (Pillar X in [-1.15, +1.15], Z in [1.0, 2.4] -> bots at Z = 2.95)
            _nodePillarLeft = new AngleNodeData
            {
                Id = "pillar_left",
                HiddenPos = peekArenaOrigin + new Vector3(-0.35f, 0f, 2.95f),
                WallEdgePos = peekArenaOrigin + new Vector3(-1.25f, 0f, 2.95f),
                PeekDir = Vector3.left,
                AllowedPeeks = new[] { PeekType.NormalClose, PeekType.WideSwing, PeekType.QuickPop, PeekType.CrouchPeek }
            };
            _nodePillarRight = new AngleNodeData
            {
                Id = "pillar_right",
                HiddenPos = peekArenaOrigin + new Vector3(0.35f, 0f, 2.95f),
                WallEdgePos = peekArenaOrigin + new Vector3(1.25f, 0f, 2.95f),
                PeekDir = Vector3.right,
                AllowedPeeks = new[] { PeekType.NormalClose, PeekType.WideSwing, PeekType.QuickPop, PeekType.CrouchPeek }
            };

            // Station C: Mid Door Gap (Gap X in [4.9, 6.7], Z = 1.0 -> bot behind left door edge at Z = 2.15)
            _nodeDoorGap = new AngleNodeData
            {
                Id = "door_gap",
                HiddenPos = peekArenaOrigin + new Vector3(4.0f, 0f, 2.15f),
                WallEdgePos = peekArenaOrigin + new Vector3(4.95f, 0f, 2.15f),
                PeekDir = Vector3.right,
                AllowedPeeks = new[] { PeekType.JumpSpot, PeekType.Jiggle, PeekType.CrouchPeek }
            };
        }

        private void OnEnable()
        {
            if (shooter != null)
            {
                shooter.OnClickShot += HandleClickShot;
                shooter.OnTrackingTick += HandleTrackingTick;
            }
            if (peekBotA != null)
            {
                peekBotA.OnBotFiredAtPlayer += HandleBotFiredAtPlayer;
                peekBotA.OnBotCycleFinished += HandleBotCycleFinished;
            }
            if (peekBotB != null)
            {
                peekBotB.OnBotFiredAtPlayer += HandleBotFiredAtPlayer;
                peekBotB.OnBotCycleFinished += HandleBotCycleFinished;
            }
        }

        private void OnDisable()
        {
            if (shooter != null)
            {
                shooter.OnClickShot -= HandleClickShot;
                shooter.OnTrackingTick -= HandleTrackingTick;
            }
            if (peekBotA != null)
            {
                peekBotA.OnBotFiredAtPlayer -= HandleBotFiredAtPlayer;
                peekBotA.OnBotCycleFinished -= HandleBotCycleFinished;
            }
            if (peekBotB != null)
            {
                peekBotB.OnBotFiredAtPlayer -= HandleBotFiredAtPlayer;
                peekBotB.OnBotCycleFinished -= HandleBotCycleFinished;
            }
        }

        public void SetPeekOptions(int laneIndex, BotDifficulty diff)
        {
            PeekLaneIndex = Mathf.Clamp(laneIndex, 0, 2);
            Difficulty = diff;
        }

        public void EnsurePools()
        {
            if (_poolsInitialized) return;
            _poolsInitialized = true;

            for (int i = 0; i < 4; i++)
            {
                _spherePool.Add(CreatePooledTarget($"Target_Sphere_{i}", PrimitiveType.Sphere, ballTargetMaterial));
                _squarePool.Add(CreatePooledTarget($"Target_Square_{i}", PrimitiveType.Cube, ballTargetMaterial));
            }

            _trackingTarget = CreatePooledTarget("Target_Tracking", PrimitiveType.Capsule, trackingTargetMaterial);
            _trackingMotion = _trackingTarget.gameObject.AddComponent<TrackingMotion>();
        }

        private AimTarget CreatePooledTarget(string objName, PrimitiveType primitive, Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = objName;
            go.layer = targetLayer;
            go.transform.SetParent(transform, false);

            var target = go.AddComponent<AimTarget>();
            target.ConfigureMaterials(mat, hitHighlightMaterial);
            target.Despawn();
            return target;
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            if (shooter != null)
            {
                shooter.ShootingEnabled = !paused && ActiveDrill != AimDrillType.Calibration360 && !Stats.IsRoundComplete;
            }
        }

        public void StartDrill(AimDrillType drill, float durationSec, bool freeplay, int? seed = null)
        {
            EnsurePools();
            if (_nodeCornerLeft == null) BuildAngleNodes();

            ActiveDrill = drill;
            RoundDurationSec = durationSec;
            FreeplayMode = freeplay;
            _rng = new SeededRng(seed);
            _roundEndNotified = false;
            _waitingNextWave = false;
            _botBPendingSpawn = false;

            DespawnAllTargets();
            _occupiedCells.Clear();

            bool isTracking = drill == AimDrillType.SimpleTracking;
            bool isCalibration = drill == AimDrillType.Calibration360;
            bool isPeek = AimDrillMeta.IsPeekArenaDrill(drill);

            Stats.Reset(durationSec, freeplay || isCalibration, isTracking, isPeek);

            if (calibrationWallLine != null)
            {
                calibrationWallLine.SetActive(isCalibration);
            }

            if (shooter != null)
            {
                shooter.ContinuousTrackingMode = isTracking;
                shooter.ShootingEnabled = !IsPaused && !isCalibration;
            }

            PositionPlayerForDrill(drill);

            if (isPeek)
            {
                SpawnPeekWave();
            }
            else
            {
                switch (drill)
                {
                    case AimDrillType.GridshotBalls:
                        _gridCols = 4; _gridRows = 4; _gridSpacingX = 1.15f; _gridSpacingY = 1.05f;
                        _currentTargetScale = Vector3.one * 0.65f;
                        SpawnInitialGridTargets(_spherePool, 3, TargetShape.Sphere);
                        break;
                    case AimDrillType.MicroshotSmallBalls:
                        _gridCols = 5; _gridRows = 4; _gridSpacingX = 0.58f; _gridSpacingY = 0.52f;
                        _currentTargetScale = Vector3.one * 0.24f;
                        SpawnInitialGridTargets(_spherePool, 3, TargetShape.Sphere);
                        break;
                    case AimDrillType.SquareTiles:
                        _gridCols = 5; _gridRows = 3; _gridSpacingX = 1.45f; _gridSpacingY = 1.15f;
                        _currentTargetScale = new Vector3(0.62f, 0.62f, 0.14f);
                        SpawnInitialGridTargets(_squarePool, 3, TargetShape.SquareTile);
                        break;
                    case AimDrillType.SimpleTracking:
                        _trackingTarget.Spawn(arenaCenter + new Vector3(0f, 0f, 0.5f), new Vector3(0.58f, 0.72f, 0.58f), TargetShape.TrackingCapsule, isTracking: true);
                        _trackingMotion.StartMotion(arenaCenter + new Vector3(0f, 0f, 0.5f), new Vector3(3.8f, 1.05f, 1.0f), 2.2f, 4.8f, _rng);
                        break;
                    case AimDrillType.StrafeCounterStrafe:
                        _gridCols = 7; _gridRows = 1; _gridSpacingX = 1.25f; _gridSpacingY = 0f;
                        _currentTargetScale = Vector3.one * 0.34f;
                        SpawnInitialGridTargets(_spherePool, 2, TargetShape.Sphere, yOverride: 1.66f);
                        break;
                    case AimDrillType.Calibration360:
                        if (calibrationController != null) calibrationController.ResetToLandmark();
                        break;
                }
            }

            OnDrillStateChanged?.Invoke();
        }

        private void PositionPlayerForDrill(AimDrillType drill)
        {
            if (movementController == null || lookController == null) return;

            if (AimDrillMeta.IsPeekArenaDrill(drill))
            {
                // Close = -5m (6m total), Mid = -10m (11m total), Long = -17m (18m total)
                float laneZ = PeekLaneIndex == 0 ? -5.0f : (PeekLaneIndex == 2 ? -17.0f : -10.0f);
                float stationX = drill switch
                {
                    AimDrillType.DoublePeekPillar => 0.0f,
                    AimDrillType.CrouchJumpPeeks => 2.5f,
                    _ => -3.5f
                };

                Vector3 spawnPos = peekArenaOrigin + new Vector3(stationX, 0f, laneZ);
                Vector3 minB = peekArenaOrigin + new Vector3(-9.5f, 0f, -19.5f);
                Vector3 maxB = peekArenaOrigin + new Vector3(9.5f, 6f, -1.5f);
                movementController.TeleportTo(spawnPos, minB, maxB);

                // Pre-aim cleanly toward the active station edge
                Vector3 lookTarget = drill switch
                {
                    AimDrillType.DoublePeekPillar => peekArenaOrigin + new Vector3(0f, 1.60f, 1.0f),
                    AimDrillType.CrouchJumpPeeks => peekArenaOrigin + new Vector3(5.2f, 1.60f, 1.5f),
                    _ => _nodeCornerLeft.WallEdgePos + Vector3.up * 1.60f
                };
                Vector3 dir = lookTarget - (spawnPos + Vector3.up * 1.65f);
                double yaw = Math.Atan2(dir.x, dir.z) * (180.0 / Math.PI);
                lookController.SetOrientation(yaw, 0.0);
            }
            else
            {
                movementController.TeleportTo(Vector3.zero, new Vector3(-9.5f, 0f, -6.5f), new Vector3(9.5f, 6f, 5.5f));
                lookController.SetOrientation(0.0, 0.0);
            }
        }

        private void SpawnPeekWave()
        {
            if (peekBotA == null) return;
            _waitingNextWave = false;
            _botBPendingSpawn = false;
            _botAFirstShotLogged = false;
            _botBFirstShotLogged = false;

            float maxRunMps = movementController != null ? movementController.MaxRunSpeedMps : 5.4f;
            float diffSpeed = Difficulty == BotDifficulty.Easy ? 0.85f : (Difficulty == BotDifficulty.Hard ? 1.12f : 1.0f);
            float shootBackMs = Difficulty == BotDifficulty.Easy ? 540f : (Difficulty == BotDifficulty.Hard ? 240f : 370f);
            Vector3 playerEye = cameraRig != null && cameraRig.MainCamera != null
                ? cameraRig.MainCamera.transform.position
                : transform.position + Vector3.up * 1.65f;

            // Optional slight random wall-depth offset so bots demonstrate true perspective/angle variety!
            float depthJitter = _rng.RangeFloat(-0.25f, 1.35f);

            string activeGameId = movementController != null && movementController.ActiveProfile != null
                ? movementController.ActiveProfile.Id
                : "valorant";

            PeekContext MakeCtx(AngleNodeData node, bool fakeMix) => new PeekContext
            {
                HiddenPos = node.HiddenPos + Vector3.forward * depthJitter,
                WallEdgePos = node.WallEdgePos + Vector3.forward * depthJitter,
                PeekDir = node.PeekDir,
                PlayerEyePos = playerEye,
                MaxRunSpeedMps = maxRunMps,
                BotDifficultySpeedMult = diffSpeed,
                ShootBackDelayMs = shootBackMs,
                ShootBackEnabled = true,
                UseFakeThenSwing = fakeMix,
                GameId = activeGameId
            };

            switch (ActiveDrill)
            {
                case AimDrillType.CornerPeekMixed:
                {
                    PeekType[] pool = { PeekType.NormalClose, PeekType.Jiggle, PeekType.QuickPop, PeekType.WideSwing, PeekType.CrouchPeek, PeekType.ShoulderBait };
                    PeekType picked = pool[_rng.RangeInt(0, pool.Length)];
                    peekBotA.SpawnPeek(picked, MakeCtx(_nodeCornerLeft, fakeMix: true), _rng);
                    break;
                }
                case AimDrillType.JiggleShoulderBait:
                {
                    PeekType picked = _rng.NextDouble() < 0.55 ? PeekType.ShoulderBait : PeekType.Jiggle;
                    peekBotA.SpawnPeek(picked, MakeCtx(_nodeCornerLeft, fakeMix: true), _rng);
                    break;
                }
                case AimDrillType.WideQuickPeek:
                {
                    PeekType picked = _rng.NextDouble() < 0.5 ? PeekType.WideSwing : PeekType.QuickPop;
                    peekBotA.SpawnPeek(picked, MakeCtx(_nodeCornerLeft, fakeMix: false), _rng);
                    break;
                }
                case AimDrillType.CrouchJumpPeeks:
                {
                    bool doJump = _rng.NextDouble() < 0.45;
                    if (doJump) peekBotA.SpawnPeek(PeekType.JumpSpot, MakeCtx(_nodeDoorGap, false), _rng);
                    else peekBotA.SpawnPeek(PeekType.CrouchPeek, MakeCtx(_nodeCornerLeft, false), _rng);
                    break;
                }
                case AimDrillType.DoublePeekPillar:
                {
                    PeekType[] pool = { PeekType.NormalClose, PeekType.WideSwing, PeekType.QuickPop, PeekType.CrouchPeek };
                    peekBotA.SpawnPeek(pool[_rng.RangeInt(0, pool.Length)], MakeCtx(_nodePillarLeft, false), _rng);
                    if (peekBotB != null)
                    {
                        _pendingBotBCtx = MakeCtx(_nodePillarRight, false);
                        _pendingBotBType = pool[_rng.RangeInt(0, pool.Length)];
                        _botBStaggerTimer = _rng.RangeFloat(0.0f, 0.26f);
                        _botBPendingSpawn = true;
                    }
                    break;
                }
            }
        }

        private void HandleBotFiredAtPlayer(BotController bot)
        {
            if (IsPaused || Stats.IsRoundComplete || !AimDrillMeta.IsPeekArenaDrill(ActiveDrill)) return;
            Stats.RecordPlayerDeath();
            OnPeekFeedbackToast?.Invoke("HIT BY BOT (-50)", new Color(1f, 0.30f, 0.25f));
        }

        private void HandleBotCycleFinished(BotController bot)
        {
            CheckWaveEnd();
        }

        private void CheckWaveEnd()
        {
            if (!AimDrillMeta.IsPeekArenaDrill(ActiveDrill) || _waitingNextWave || Stats.IsRoundComplete) return;
            bool aDone = peekBotA == null || !peekBotA.IsAlive;
            bool bDone = !_botBPendingSpawn && (peekBotB == null || !peekBotB.IsAlive);
            if (aDone && bDone)
            {
                _waitingNextWave = true;
                _nextWaveDelay = _rng.RangeFloat(0.24f, 0.52f);
            }
        }

        public void RestartActiveDrill()
        {
            StartDrill(ActiveDrill, RoundDurationSec, FreeplayMode);
        }

        private void DespawnAllTargets()
        {
            for (int i = 0; i < _spherePool.Count; i++) _spherePool[i].Despawn();
            for (int i = 0; i < _squarePool.Count; i++) _squarePool[i].Despawn();
            if (_trackingMotion != null) _trackingMotion.StopMotion();
            if (_trackingTarget != null) _trackingTarget.Despawn();
            if (peekBotA != null) peekBotA.Despawn();
            if (peekBotB != null) peekBotB.Despawn();
        }

        private void SpawnInitialGridTargets(List<AimTarget> pool, int count, TargetShape shape, float yOverride = -1f)
        {
            _overrideRowY = yOverride;
            int spawnCount = Mathf.Min(count, pool.Count);
            for (int i = 0; i < spawnCount; i++)
            {
                int cell = PickFreeCell(-1);
                _occupiedCells.Add(cell);
                pool[i].Spawn(CellToWorld(cell), _currentTargetScale, shape, isTracking: false, gridCellIndex: cell);
            }
        }

        private int PickFreeCell(int excludeCell)
        {
            _freeCellsBuffer.Clear();
            int total = _gridCols * _gridRows;
            for (int c = 0; c < total; c++)
            {
                if (c != excludeCell && !_occupiedCells.Contains(c))
                {
                    _freeCellsBuffer.Add(c);
                }
            }
            return _freeCellsBuffer.Count == 0 ? 0 : _freeCellsBuffer[_rng.RangeInt(0, _freeCellsBuffer.Count)];
        }

        private Vector3 CellToWorld(int cell)
        {
            int col = cell % _gridCols;
            int row = cell / _gridCols;
            float x = (col - (_gridCols - 1) * 0.5f) * _gridSpacingX;
            float y = (row - (_gridRows - 1) * 0.5f) * _gridSpacingY;
            Vector3 p = arenaCenter + new Vector3(x, y, 0f);
            if (_overrideRowY > 0f) p.y = _overrideRowY;
            return p;
        }

        private void HandleClickShot(ShotResult result)
        {
            if (IsPaused || Stats.IsRoundComplete || ActiveDrill == AimDrillType.Calibration360) return;

            if (AimDrillMeta.IsPeekArenaDrill(ActiveDrill))
            {
                HandlePeekShot(result);
                return;
            }

            if (result.HitTarget && result.HitObject != null)
            {
                var target = result.HitObject.GetComponentInParent<AimTarget>();
                if (target != null && target.IsAlive && !target.IsTrackingTarget)
                {
                    double reactionMs = (Time.unscaledTime - target.SpawnTime) * 1000.0;
                    Stats.RecordClickShot(true, reactionMs, result.BaseSpreadDeg, result.MovementErrorDeg, result.SampledDeviationDeg, result.WasMovingInaccurate, result.CounterStrafeMs);
                    OnTargetHitVisual?.Invoke(true);

                    int oldCell = target.GridCellIndex;
                    _occupiedCells.Remove(oldCell);
                    int nextCell = PickFreeCell(oldCell);
                    _occupiedCells.Add(nextCell);
                    target.Spawn(CellToWorld(nextCell), _currentTargetScale, target.Shape, isTracking: false, gridCellIndex: nextCell);
                    return;
                }
            }

            Stats.RecordClickShot(false, -1.0, result.BaseSpreadDeg, result.MovementErrorDeg, result.SampledDeviationDeg, result.WasMovingInaccurate, result.CounterStrafeMs);
            OnTargetHitVisual?.Invoke(false);
        }

        private void HandlePeekShot(ShotResult result)
        {
            if (result.HitTarget && result.HitObject != null)
            {
                var hb = result.HitObject.GetComponent<Hitbox>();
                if (hb != null && hb.Owner != null && hb.Owner.IsAlive)
                {
                    BotController bot = hb.Owner;
                    bool isFirst = (bot == peekBotA) ? !_botAFirstShotLogged : !_botBFirstShotLogged;
                    if (bot == peekBotA) _botAFirstShotLogged = true; else _botBFirstShotLogged = true;

                    double reactionMs = (isFirst && bot.WasEverVisible) ? (Time.unscaledTime - bot.FirstVisibleTime) * 1000.0 : -1.0;
                    double flickErr = -1.0;
                    if (isFirst && cameraRig != null && cameraRig.MainCamera != null)
                    {
                        Vector3 toHead = (bot.GetHeadWorldCenter() - cameraRig.MainCamera.transform.position).normalized;
                        flickErr = Vector3.Angle(cameraRig.MainCamera.transform.forward, toHead);
                    }

                    bool wasBait = hb.Zone == HitZone.Shoulder && bot.ActivePeekType == PeekType.ShoulderBait;
                    bool wasHead = hb.Zone == HitZone.Head;

                    bot.ApplyHit(hb.Zone, out int dmg, out bool killed);
                    double ttkMs = (killed && bot.WasEverVisible) ? (Time.unscaledTime - bot.FirstVisibleTime) * 1000.0 : -1.0;

                    Stats.RecordClickShot(true, -1.0, result.BaseSpreadDeg, result.MovementErrorDeg, result.SampledDeviationDeg, result.WasMovingInaccurate, result.CounterStrafeMs);
                    Stats.RecordPeekZoneHit(wasHead, wasBait, killed, reactionMs, ttkMs, flickErr);
                    OnTargetHitVisual?.Invoke(true);

                    if (wasBait) OnPeekFeedbackToast?.Invoke("BAITED! (Shoulder Only)", new Color(1f, 0.78f, 0.22f));
                    else if (wasHead) OnPeekFeedbackToast?.Invoke(reactionMs > 0 ? $"HEADSHOT  {reactionMs:F0}ms" : "HEADSHOT!", new Color(0.28f, 1f, 0.56f));
                    else if (killed) OnPeekFeedbackToast?.Invoke(ttkMs > 0 ? $"ELIMINATED  TTK {ttkMs:F0}ms" : "ELIMINATED", new Color(0.55f, 0.90f, 1f));
                    else OnPeekFeedbackToast?.Invoke($"{hb.Zone.ToString().ToUpperInvariant()}  -{dmg} HP", new Color(0.86f, 0.90f, 0.96f));

                    CheckWaveEnd();
                    return;
                }
            }

            Stats.RecordClickShot(false, -1.0, result.BaseSpreadDeg, result.MovementErrorDeg, result.SampledDeviationDeg, result.WasMovingInaccurate, result.CounterStrafeMs);
            OnTargetHitVisual?.Invoke(false);
        }

        private void HandleTrackingTick(bool onTarget, bool firingHeld, GameObject hitObj)
        {
            if (IsPaused || Stats.IsRoundComplete || ActiveDrill != AimDrillType.SimpleTracking) return;
            if (_trackingTarget != null) _trackingTarget.SetTrackingHighlight(onTarget);
            Stats.RecordTrackingSample(onTarget, firingHeld, Time.unscaledDeltaTime);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool drillRunning = !IsPaused && ActiveDrill != AimDrillType.Calibration360;
            Stats.TickFrame(dt, drillRunning);

            if (drillRunning && AimDrillMeta.IsPeekArenaDrill(ActiveDrill))
            {
                Vector3 playerEye = cameraRig != null && cameraRig.MainCamera != null
                    ? cameraRig.MainCamera.transform.position
                    : transform.position + Vector3.up * 1.65f;

                if (_botBPendingSpawn)
                {
                    _botBStaggerTimer -= dt;
                    if (_botBStaggerTimer <= 0f)
                    {
                        _botBPendingSpawn = false;
                        peekBotB?.SpawnPeek(_pendingBotBType, _pendingBotBCtx, _rng);
                    }
                }

                peekBotA?.TickBot(dt, playerEye);
                peekBotB?.TickBot(dt, playerEye);

                // Safety net: ensure a new wave always queues if both bots are inactive/retreated
                if (!_waitingNextWave)
                {
                    CheckWaveEnd();
                }

                if (_waitingNextWave)
                {
                    _nextWaveDelay -= dt;
                    if (_nextWaveDelay <= 0f)
                    {
                        SpawnPeekWave();
                    }
                }
            }

            if (Stats.IsRoundComplete && !_roundEndNotified)
            {
                _roundEndNotified = true;
                if (shooter != null) shooter.ShootingEnabled = false;
                OnRoundFinished?.Invoke();
            }

            if (!IsPaused && rawInput != null && rawInput.RestartPressed)
            {
                RestartActiveDrill();
            }
        }
    }
}
