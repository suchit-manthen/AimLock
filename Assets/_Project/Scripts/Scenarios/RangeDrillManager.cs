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
    /// Orchestrates all M1 Aim Lab-inspired drills (Gridshot Balls, Microshot Small Balls,
    /// Square Tiles, Simple Tracking, and 360° Sensitivity Calibration) using pooled targets.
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

        [Header("Materials")]
        [SerializeField] private Material ballTargetMaterial;
        [SerializeField] private Material trackingTargetMaterial;
        [SerializeField] private Material hitHighlightMaterial;

        [Header("Arena Layout")]
        [SerializeField] private Vector3 arenaCenter = new Vector3(0f, 2.2f, 10.5f);
        [SerializeField] private int targetLayer = 6; // "Target" layer

        public AimDrillType ActiveDrill { get; private set; } = AimDrillType.GridshotBalls;
        public DrillStats Stats { get; } = new DrillStats();
        public float RoundDurationSec { get; private set; } = 60f;
        public bool FreeplayMode { get; private set; } = false;
        public bool IsPaused { get; private set; } = false;

        public event Action<bool> OnTargetHitVisual; // true = hit, false = miss
        public event Action OnDrillStateChanged;
        public event Action OnRoundFinished;

        private readonly List<AimTarget> _spherePool = new List<AimTarget>(4);
        private readonly List<AimTarget> _squarePool = new List<AimTarget>(4);
        private AimTarget _trackingTarget;
        private TrackingMotion _trackingMotion;

        private readonly HashSet<int> _occupiedCells = new HashSet<int>();
        private readonly List<int> _freeCellsBuffer = new List<int>(32);
        private SeededRng _rng;
        private int _gridCols = 4;
        private int _gridRows = 4;
        private float _gridSpacingX = 1.15f;
        private float _gridSpacingY = 1.05f;
        private Vector3 _currentTargetScale = Vector3.one * 0.62f;
        private bool _roundEndNotified;
        private bool _poolsInitialized;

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
            int layer)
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
        }

        private void OnEnable()
        {
            if (shooter != null)
            {
                shooter.OnClickShot += HandleClickShot;
                shooter.OnTrackingTick += HandleTrackingTick;
            }
        }

        private void OnDisable()
        {
            if (shooter != null)
            {
                shooter.OnClickShot -= HandleClickShot;
                shooter.OnTrackingTick -= HandleTrackingTick;
            }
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

            ActiveDrill = drill;
            RoundDurationSec = durationSec;
            FreeplayMode = freeplay;
            _rng = new SeededRng(seed);
            _roundEndNotified = false;

            DespawnAllTargets();
            _occupiedCells.Clear();

            bool isTracking = drill == AimDrillType.SimpleTracking;
            bool isCalibration = drill == AimDrillType.Calibration360;

            Stats.Reset(durationSec, freeplay || isCalibration, isTracking);

            if (calibrationWallLine != null)
            {
                calibrationWallLine.SetActive(isCalibration);
            }

            if (shooter != null)
            {
                shooter.ContinuousTrackingMode = isTracking;
                shooter.ShootingEnabled = !IsPaused && !isCalibration;
            }

            switch (drill)
            {
                case AimDrillType.GridshotBalls:
                    _gridCols = 4;
                    _gridRows = 4;
                    _gridSpacingX = 1.15f;
                    _gridSpacingY = 1.05f;
                    _currentTargetScale = Vector3.one * 0.65f;
                    SpawnInitialGridTargets(_spherePool, 3, TargetShape.Sphere);
                    break;

                case AimDrillType.MicroshotSmallBalls:
                    _gridCols = 5;
                    _gridRows = 4;
                    _gridSpacingX = 0.58f;
                    _gridSpacingY = 0.52f;
                    _currentTargetScale = Vector3.one * 0.24f;
                    SpawnInitialGridTargets(_spherePool, 3, TargetShape.Sphere);
                    break;

                case AimDrillType.SquareTiles:
                    _gridCols = 5;
                    _gridRows = 3;
                    _gridSpacingX = 1.45f;
                    _gridSpacingY = 1.15f;
                    _currentTargetScale = new Vector3(0.62f, 0.62f, 0.14f);
                    SpawnInitialGridTargets(_squarePool, 3, TargetShape.SquareTile);
                    break;

                case AimDrillType.SimpleTracking:
                    _trackingTarget.Spawn(
                        arenaCenter + new Vector3(0f, 0f, 0.5f),
                        new Vector3(0.58f, 0.72f, 0.58f),
                        TargetShape.TrackingCapsule,
                        isTracking: true);
                    _trackingMotion.StartMotion(
                        arenaCenter + new Vector3(0f, 0f, 0.5f),
                        new Vector3(3.8f, 1.05f, 1.0f),
                        minSpeed: 2.2f,
                        maxSpeed: 4.8f,
                        rng: _rng);
                    break;

                case AimDrillType.StrafeCounterStrafe:
                    _gridCols = 7;
                    _gridRows = 1;
                    _gridSpacingX = 1.25f;
                    _gridSpacingY = 0f;
                    _currentTargetScale = Vector3.one * 0.34f;
                    SpawnInitialGridTargets(_spherePool, 2, TargetShape.Sphere, yOverride: 1.66f);
                    break;

                case AimDrillType.Calibration360:
                    if (movementController != null)
                    {
                        movementController.ResetPositionAndVelocity();
                    }
                    if (calibrationController != null)
                    {
                        calibrationController.ResetToLandmark();
                    }
                    break;
            }

            OnDrillStateChanged?.Invoke();
        }

        public void RestartActiveDrill()
        {
            if (movementController != null)
            {
                movementController.ResetPositionAndVelocity();
            }
            StartDrill(ActiveDrill, RoundDurationSec, FreeplayMode);
        }

        private void DespawnAllTargets()
        {
            for (int i = 0; i < _spherePool.Count; i++) _spherePool[i].Despawn();
            for (int i = 0; i < _squarePool.Count; i++) _squarePool[i].Despawn();
            if (_trackingMotion != null) _trackingMotion.StopMotion();
            if (_trackingTarget != null) _trackingTarget.Despawn();
        }

        private float _overrideRowY = -1f;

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

            if (_freeCellsBuffer.Count == 0)
            {
                return 0;
            }

            return _freeCellsBuffer[_rng.RangeInt(0, _freeCellsBuffer.Count)];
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
            if (IsPaused || Stats.IsRoundComplete || ActiveDrill == AimDrillType.Calibration360)
            {
                return;
            }

            if (result.HitTarget && result.HitObject != null)
            {
                var target = result.HitObject.GetComponentInParent<AimTarget>();
                if (target != null && target.IsAlive && !target.IsTrackingTarget)
                {
                    double reactionMs = (Time.unscaledTime - target.SpawnTime) * 1000.0;
                    Stats.RecordClickShot(
                        hit: true,
                        reactionMs: reactionMs,
                        baseSpreadDeg: result.BaseSpreadDeg,
                        movementErrorDeg: result.MovementErrorDeg,
                        sampledDeviationDeg: result.SampledDeviationDeg,
                        wasMovingInaccurate: result.WasMovingInaccurate,
                        counterStrafeMs: result.CounterStrafeMs);
                    OnTargetHitVisual?.Invoke(true);

                    int oldCell = target.GridCellIndex;
                    _occupiedCells.Remove(oldCell);
                    int nextCell = PickFreeCell(oldCell);
                    _occupiedCells.Add(nextCell);
                    target.Spawn(CellToWorld(nextCell), _currentTargetScale, target.Shape, isTracking: false, gridCellIndex: nextCell);
                    return;
                }
            }

            Stats.RecordClickShot(
                hit: false,
                reactionMs: -1.0,
                baseSpreadDeg: result.BaseSpreadDeg,
                movementErrorDeg: result.MovementErrorDeg,
                sampledDeviationDeg: result.SampledDeviationDeg,
                wasMovingInaccurate: result.WasMovingInaccurate,
                counterStrafeMs: result.CounterStrafeMs);
            OnTargetHitVisual?.Invoke(false);
        }

        private void HandleTrackingTick(bool onTarget, bool firingHeld, GameObject hitObj)
        {
            if (IsPaused || Stats.IsRoundComplete || ActiveDrill != AimDrillType.SimpleTracking)
            {
                return;
            }

            if (_trackingTarget != null)
            {
                _trackingTarget.SetTrackingHighlight(onTarget);
            }

            Stats.RecordTrackingSample(onTarget, firingHeld, Time.unscaledDeltaTime);
        }

        private void Update()
        {
            bool drillRunning = !IsPaused && ActiveDrill != AimDrillType.Calibration360;
            Stats.TickFrame(Time.unscaledDeltaTime, drillRunning);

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
