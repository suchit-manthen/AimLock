using AimLock.Core;
using AimLock.Input;
using AimLock.Player.Models;
using UnityEngine;

namespace AimLock.Player
{
    public readonly struct MovementTelemetry
    {
        public readonly float HorizontalSpeedMps;
        public readonly float MaxRunSpeedMps;
        public readonly float SpeedFraction;
        public readonly bool IsGrounded;
        public readonly bool IsCrouching;
        public readonly bool IsWalking;
        public readonly bool IsDashing;
        public readonly bool IsSliding;
        public readonly double LastCounterStrafeMs;
        public readonly bool HasFreshCounterStrafe;

        public MovementTelemetry(
            float speedMps,
            float maxRunSpeedMps,
            bool grounded,
            bool crouching,
            bool walking,
            bool dashing,
            bool sliding,
            double lastCounterStrafeMs,
            bool hasFreshCounterStrafe)
        {
            HorizontalSpeedMps = speedMps;
            MaxRunSpeedMps = maxRunSpeedMps > 0.001f ? maxRunSpeedMps : 5.4f;
            SpeedFraction = speedMps / MaxRunSpeedMps;
            IsGrounded = grounded;
            IsCrouching = crouching;
            IsWalking = walking;
            IsDashing = dashing;
            IsSliding = sliding;
            LastCounterStrafeMs = lastCounterStrafeMs;
            HasFreshCounterStrafe = hasFreshCounterStrafe;
        }
    }

    /// <summary>
    /// Fixed-step 128 Hz player movement controller with game-accurate CS2 pmove,
    /// Valorant high-friction braking, and Deadlock dash/slide + counter-strafe timing detection.
    /// Runs right after LookController (-90) and before CameraRig (-80).
    /// </summary>
    [DefaultExecutionOrder(-85)]
    public sealed class MovementController : MonoBehaviour
    {
        private const float FixedStepDt = 1f / 128f;

        [SerializeField] private RawMouseInput rawInput;
        [SerializeField] private LookController lookController;
        [SerializeField] private Vector3 arenaBoundsMin = new Vector3(-9.5f, 0f, -6.5f);
        [SerializeField] private Vector3 arenaBoundsMax = new Vector3(9.5f, 6f, 5.5f);

        public bool MovementEnabled { get; set; } = true;
        public GameProfile ActiveProfile { get; private set; }
        public float CurrentEyeHeightMeters { get; private set; } = 1.63f;

        public MovementState CurrentState => _state;
        public float HorizontalSpeedMps => _state.HorizontalSpeedMps;
        public float MaxRunSpeedMps => _model != null ? _model.GetMaxRunSpeedMps(ActiveProfile) : 5.4f;
        public float SpeedFraction => MaxRunSpeedMps > 0.001f ? HorizontalSpeedMps / MaxRunSpeedMps : 0f;
        public float AccuracyThresholdFraction => ActiveProfile?.Accuracy?.InaccurateAboveFractionOfMaxSpeed ?? 0.275f;
        public bool IsInAccurateDeadzone => _state.IsGrounded && !_state.IsDashing && SpeedFraction <= AccuracyThresholdFraction;

        private IMovementModel _model = new ValorantAccelModel();
        private MovementState _state = new MovementState { IsGrounded = true };
        private float _accumulator;
        private Vector3 _spawnPosition;

        // Counter-strafe timing detector
        private bool _trackingCounterStrafe;
        private double _counterStrafeStartTime;
        private double _lastCompletedCounterStrafeMs = -1.0;
        private double _lastCompletedCounterStrafeAt = -999.0;
        private Vector2 _lastMoveInput;
        private bool _pendingJump;
        private bool _pendingDash;

        public void WireReferences(RawMouseInput input, LookController look)
        {
            rawInput = input;
            lookController = look;
        }

        private void Awake()
        {
            _spawnPosition = transform.position;
        }

        public void Configure(GameProfile profile)
        {
            ActiveProfile = profile;
            string modelId = profile != null ? profile.MovementModel : "accel_brake";
            switch (modelId)
            {
                case "source_pmove":
                    _model = new SourcePmoveModel();
                    break;
                case "deadlock_kinematic":
                    _model = new DeadlockMovementModel();
                    break;
                default:
                    _model = new ValorantAccelModel();
                    break;
            }

            CurrentEyeHeightMeters = profile != null ? profile.EyeHeightMeters : 1.63f;
        }

        public void ResetPositionAndVelocity()
        {
            transform.position = _spawnPosition;
            _state = new MovementState { IsGrounded = true };
            _accumulator = 0f;
            _trackingCounterStrafe = false;
            _lastCompletedCounterStrafeMs = -1.0;
            _lastCompletedCounterStrafeAt = -999.0;
            _pendingJump = false;
            _pendingDash = false;
            CurrentEyeHeightMeters = ActiveProfile != null ? ActiveProfile.EyeHeightMeters : 1.63f;
        }

        /// <summary>
        /// Forces a synthetic velocity for automated tests.
        /// </summary>
        internal void SetVelocityForTest(Vector3 velMps, bool grounded = true)
        {
            _state.VelocityMps = velMps;
            _state.IsGrounded = grounded;
        }

        public MovementTelemetry GetTelemetry()
        {
            double now = Time.unscaledTimeAsDouble;
            // Consider a completed counter-strafe "fresh" for 0.6s after entering deadzone,
            // or measure in-flight if the player shoots right as they cross into the deadzone.
            bool hasFresh = _lastCompletedCounterStrafeMs >= 0.0 && (now - _lastCompletedCounterStrafeAt) <= 0.65;
            double csMs = hasFresh ? _lastCompletedCounterStrafeMs : -1.0;

            return new MovementTelemetry(
                HorizontalSpeedMps,
                MaxRunSpeedMps,
                _state.IsGrounded,
                _state.IsCrouching,
                _state.IsWalking,
                _state.IsDashing,
                _state.IsSliding,
                csMs,
                hasFresh);
        }

        public void ConsumeCounterStrafeSample()
        {
            _lastCompletedCounterStrafeAt = -999.0;
        }

        public string FormatSpeedDisplay()
        {
            if (ActiveProfile != null && ActiveProfile.MovementModel == "source_pmove")
            {
                float u2m = ActiveProfile.UnitToMeters > 0f ? ActiveProfile.UnitToMeters : 0.0254f;
                float hu = HorizontalSpeedMps / u2m;
                return $"{hu:F0} HU/s ({SpeedFraction * 100f:F0}%)";
            }
            return $"{HorizontalSpeedMps:F2} m/s ({SpeedFraction * 100f:F0}%)";
        }

        private void Update()
        {
            if (rawInput == null || lookController == null) return;

            if (!MovementEnabled || rawInput.GameplayInputBlocked)
            {
                _state.VelocityMps = Vector3.zero;
                _state.IsDashing = false;
                _state.IsSliding = false;
                _state.IsCrouching = false;
                _state.IsWalking = false;
                _pendingJump = false;
                _pendingDash = false;
                UpdateEyeHeight(Time.unscaledDeltaTime);
                return;
            }

            if (rawInput.JumpPressed) _pendingJump = true;
            if (rawInput.DashPressed) _pendingDash = true;

            Vector2 move2D = rawInput.MoveInput;
            Quaternion yawRot = lookController.HorizontalOrientation;
            Vector3 forward = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;
            Vector3 wishWorld = forward * move2D.y + right * move2D.x;
            if (wishWorld.sqrMagnitude > 1f) wishWorld.Normalize();

            // Detect counter-strafe initiation: pressing an input opposing current horizontal velocity while moving fast
            float thresholdMps = MaxRunSpeedMps * AccuracyThresholdFraction;
            Vector3 horizVel = new Vector3(_state.VelocityMps.x, 0f, _state.VelocityMps.z);
            if (_state.IsGrounded && horizVel.magnitude > thresholdMps && wishWorld.sqrMagnitude > 0.01f)
            {
                float align = Vector3.Dot(horizVel.normalized, wishWorld.normalized);
                bool newlyOpposing = align < -0.5f && (move2D != _lastMoveInput || !_trackingCounterStrafe);
                if (newlyOpposing && !_trackingCounterStrafe)
                {
                    _trackingCounterStrafe = true;
                    _counterStrafeStartTime = Time.unscaledTimeAsDouble;
                }
            }
            _lastMoveInput = move2D;

            // Fixed 128 Hz integration
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _accumulator += dt;
            while (_accumulator >= FixedStepDt)
            {
                _accumulator -= FixedStepDt;

                var stepInput = new MovementInput
                {
                    WishDirWorld = wishWorld,
                    WalkHeld = rawInput.WalkHeld,
                    CrouchHeld = rawInput.CrouchHeld,
                    DashPressed = _pendingDash,
                    JumpPressed = _pendingJump
                };
                _pendingJump = false;
                _pendingDash = false;

                float prevSpeed = _state.HorizontalSpeedMps;
                _model.Step(ref _state, stepInput, ActiveProfile, FixedStepDt);

                Vector3 pos = transform.position + _state.VelocityMps * FixedStepDt;

                // Floor check
                if (pos.y <= _spawnPosition.y)
                {
                    pos.y = _spawnPosition.y;
                    _state.VelocityMps.y = 0f;
                    _state.IsGrounded = true;
                }

                // Keep player smoothly inside the Range floor bounds
                if (pos.x < arenaBoundsMin.x) { pos.x = arenaBoundsMin.x; _state.VelocityMps.x = Mathf.Max(0f, _state.VelocityMps.x); }
                else if (pos.x > arenaBoundsMax.x) { pos.x = arenaBoundsMax.x; _state.VelocityMps.x = Mathf.Min(0f, _state.VelocityMps.x); }

                if (pos.z < arenaBoundsMin.z) { pos.z = arenaBoundsMin.z; _state.VelocityMps.z = Mathf.Max(0f, _state.VelocityMps.z); }
                else if (pos.z > arenaBoundsMax.z) { pos.z = arenaBoundsMax.z; _state.VelocityMps.z = Mathf.Min(0f, _state.VelocityMps.z); }

                transform.position = pos;

                // Complete counter-strafe timing the instant speed crosses down into the accurate deadzone!
                float newSpeed = _state.HorizontalSpeedMps;
                if (_trackingCounterStrafe && prevSpeed > thresholdMps && newSpeed <= thresholdMps)
                {
                    double now = Time.unscaledTimeAsDouble;
                    double elapsedMs = (now - _counterStrafeStartTime) * 1000.0;
                    if (elapsedMs >= 10.0 && elapsedMs <= 500.0)
                    {
                        _lastCompletedCounterStrafeMs = elapsedMs;
                        _lastCompletedCounterStrafeAt = now;
                    }
                    _trackingCounterStrafe = false;
                }
                else if (_trackingCounterStrafe && (Time.unscaledTimeAsDouble - _counterStrafeStartTime) > 0.6)
                {
                    _trackingCounterStrafe = false;
                }
            }

            UpdateEyeHeight(dt);
        }

        private void UpdateEyeHeight(float dt)
        {
            float standH = ActiveProfile != null ? ActiveProfile.EyeHeightMeters : 1.63f;
            float crouchH = ActiveProfile != null ? ActiveProfile.CrouchEyeHeightMeters : 1.15f;
            float targetH = (_state.IsCrouching || _state.IsSliding) ? crouchH : standH;
            CurrentEyeHeightMeters = Mathf.MoveTowards(CurrentEyeHeightMeters, targetH, 4.5f * dt);
        }
    }
}
