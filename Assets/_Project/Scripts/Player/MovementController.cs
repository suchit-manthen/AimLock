using AimLock.Core;
using AimLock.Input;
using AimLock.Player.Models;
using UnityEngine;

namespace AimLock.Player
{
    public enum StrafeFeedbackKind
    {
        None = 0,
        CleanStop = 1,
        MovingShot = 2,
        OverStrafed = 3
    }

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
    /// Fixed-step 128 Hz player movement controller with smooth render-frame interpolation
    /// (eliminating high-FPS stepping/choppiness), game-accurate CS2/Valorant/Deadlock models,
    /// and counter-strafe + over-strafe telemetry detection.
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

        // Live strafe UI telemetry
        public float LocalLateralSpeedFraction { get; private set; } // -1 = full left, +1 = full right
        public float RawMoveInputX { get; private set; }
        public StrafeFeedbackKind RecentFeedback { get; private set; }
        public double RecentFeedbackValueMs { get; private set; }
        public float RecentFeedbackTimer { get; private set; }

        private IMovementModel _model = new ValorantAccelModel();
        private MovementState _state = new MovementState { IsGrounded = true };
        private float _accumulator;
        private Vector3 _spawnPosition;
        private Vector3 _prevSimPos;
        private Vector3 _currSimPos;

        // Counter-strafe & over-strafe detector
        private bool _trackingCounterStrafe;
        private double _counterStrafeStartTime;
        private Vector3 _counterStrafeInitialDir;
        private bool _recentlyEnteredDeadzoneFromStrafe;
        private double _enteredDeadzoneTime;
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
            _prevSimPos = _spawnPosition;
            _currSimPos = _spawnPosition;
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
            TeleportTo(_spawnPosition, arenaBoundsMin, arenaBoundsMax);
        }

        public void TeleportTo(Vector3 worldPos, Vector3 newBoundsMin, Vector3 newBoundsMax)
        {
            _spawnPosition = worldPos;
            arenaBoundsMin = newBoundsMin;
            arenaBoundsMax = newBoundsMax;
            transform.position = worldPos;
            _prevSimPos = worldPos;
            _currSimPos = worldPos;
            _state = new MovementState { IsGrounded = true };
            _accumulator = 0f;
            _trackingCounterStrafe = false;
            _recentlyEnteredDeadzoneFromStrafe = false;
            _lastCompletedCounterStrafeMs = -1.0;
            _lastCompletedCounterStrafeAt = -999.0;
            _pendingJump = false;
            _pendingDash = false;
            LocalLateralSpeedFraction = 0f;
            RawMoveInputX = 0f;
            RecentFeedback = StrafeFeedbackKind.None;
            RecentFeedbackTimer = 0f;
            CurrentEyeHeightMeters = ActiveProfile != null ? ActiveProfile.EyeHeightMeters : 1.65f;
        }

        internal void SetVelocityForTest(Vector3 velMps, bool grounded = true)
        {
            _state.VelocityMps = velMps;
            _state.IsGrounded = grounded;
        }

        public void NotifyShotFeedback(bool wasMovingInaccurate, double counterStrafeMs)
        {
            if (wasMovingInaccurate)
            {
                RecentFeedback = StrafeFeedbackKind.MovingShot;
                RecentFeedbackValueMs = 0.0;
                RecentFeedbackTimer = 1.1f;
            }
            else if (counterStrafeMs >= 0.0)
            {
                RecentFeedback = StrafeFeedbackKind.CleanStop;
                RecentFeedbackValueMs = counterStrafeMs;
                RecentFeedbackTimer = 1.3f;
            }
        }

        public MovementTelemetry GetTelemetry()
        {
            double now = Time.unscaledTimeAsDouble;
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
            _recentlyEnteredDeadzoneFromStrafe = false;
        }

        public string FormatSpeedDisplay()
        {
            if (ActiveProfile != null && ActiveProfile.MovementModel == "source_pmove")
            {
                float u2m = ActiveProfile.UnitToMeters > 0f ? ActiveProfile.UnitToMeters : 0.0254f;
                float hu = HorizontalSpeedMps / u2m;
                return $"{hu:F0} HU/s";
            }
            return $"{HorizontalSpeedMps:F2} m/s";
        }

        private void Update()
        {
            if (rawInput == null || lookController == null) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (RecentFeedbackTimer > 0f)
            {
                RecentFeedbackTimer = Mathf.Max(0f, RecentFeedbackTimer - dt);
                if (RecentFeedbackTimer <= 0f) RecentFeedback = StrafeFeedbackKind.None;
            }

            if (!MovementEnabled || rawInput.GameplayInputBlocked)
            {
                _state.VelocityMps = Vector3.zero;
                _state.IsDashing = false;
                _state.IsSliding = false;
                _state.IsCrouching = false;
                _state.IsWalking = false;
                _pendingJump = false;
                _pendingDash = false;
                _prevSimPos = transform.position;
                _currSimPos = transform.position;
                _accumulator = 0f;
                LocalLateralSpeedFraction = 0f;
                RawMoveInputX = 0f;
                UpdateEyeHeight(dt);
                return;
            }

            if (rawInput.JumpPressed) _pendingJump = true;
            if (rawInput.DashPressed) _pendingDash = true;

            Vector2 move2D = rawInput.MoveInput;
            RawMoveInputX = move2D.x;

            Quaternion yawRot = lookController.HorizontalOrientation;
            Vector3 forward = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;
            Vector3 wishWorld = forward * move2D.y + right * move2D.x;
            if (wishWorld.sqrMagnitude > 1f) wishWorld.Normalize();

            // Detect counter-strafe initiation (pressing opposite direction while moving above deadzone)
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
                    _counterStrafeInitialDir = horizVel.normalized;
                    _recentlyEnteredDeadzoneFromStrafe = false;
                }
            }
            _lastMoveInput = move2D;

            // Fixed 128 Hz simulation + smooth render interpolation between _prevSimPos and _currSimPos
            _accumulator += dt;
            int steps = 0;
            while (_accumulator >= FixedStepDt && steps < 8)
            {
                _accumulator -= FixedStepDt;
                steps++;
                _prevSimPos = _currSimPos;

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

                Vector3 pos = _currSimPos + _state.VelocityMps * FixedStepDt;

                // Ground contact
                if (pos.y <= _spawnPosition.y)
                {
                    pos.y = _spawnPosition.y;
                    _state.VelocityMps.y = 0f;
                    _state.IsGrounded = true;
                }

                // Arena floor bounds
                if (pos.x < arenaBoundsMin.x) { pos.x = arenaBoundsMin.x; _state.VelocityMps.x = Mathf.Max(0f, _state.VelocityMps.x); }
                else if (pos.x > arenaBoundsMax.x) { pos.x = arenaBoundsMax.x; _state.VelocityMps.x = Mathf.Min(0f, _state.VelocityMps.x); }

                if (pos.z < arenaBoundsMin.z) { pos.z = arenaBoundsMin.z; _state.VelocityMps.z = Mathf.Max(0f, _state.VelocityMps.z); }
                else if (pos.z > arenaBoundsMax.z) { pos.z = arenaBoundsMax.z; _state.VelocityMps.z = Mathf.Min(0f, _state.VelocityMps.z); }

                _currSimPos = pos;

                float newSpeed = _state.HorizontalSpeedMps;
                double now = Time.unscaledTimeAsDouble;

                // Completed counter-strafe entering deadzone
                if (_trackingCounterStrafe && prevSpeed > thresholdMps && newSpeed <= thresholdMps)
                {
                    double elapsedMs = (now - _counterStrafeStartTime) * 1000.0;
                    if (elapsedMs >= 10.0 && elapsedMs <= 500.0)
                    {
                        _lastCompletedCounterStrafeMs = elapsedMs;
                        _lastCompletedCounterStrafeAt = now;
                        _recentlyEnteredDeadzoneFromStrafe = true;
                        _enteredDeadzoneTime = now;
                        RecentFeedback = StrafeFeedbackKind.CleanStop;
                        RecentFeedbackValueMs = elapsedMs;
                        RecentFeedbackTimer = 1.0f;
                    }
                    _trackingCounterStrafe = false;
                }
                else if (_trackingCounterStrafe && (now - _counterStrafeStartTime) > 0.6)
                {
                    _trackingCounterStrafe = false;
                }

                // Detect Over-Strafe: crossed into deadzone then immediately accelerated back out in the opposite direction within 220ms
                if (_recentlyEnteredDeadzoneFromStrafe && (now - _enteredDeadzoneTime) <= 0.24)
                {
                    if (newSpeed > thresholdMps * 1.15f)
                    {
                        Vector3 newDir = new Vector3(_state.VelocityMps.x, 0f, _state.VelocityMps.z).normalized;
                        if (Vector3.Dot(newDir, _counterStrafeInitialDir) < -0.5f)
                        {
                            RecentFeedback = StrafeFeedbackKind.OverStrafed;
                            RecentFeedbackTimer = 0.9f;
                            _recentlyEnteredDeadzoneFromStrafe = false;
                        }
                    }
                }
                else if (_recentlyEnteredDeadzoneFromStrafe && (now - _enteredDeadzoneTime) > 0.24)
                {
                    _recentlyEnteredDeadzoneFromStrafe = false;
                }
            }

            // Smooth sub-step visual interpolation (eliminates all 128Hz-vs-display-Hz jitter!)
            float alpha = Mathf.Clamp01(_accumulator / FixedStepDt);
            transform.position = Vector3.Lerp(_prevSimPos, _currSimPos, alpha);

            // Compute signed lateral speed (-1 left .. +1 right) for strafing meter
            float lateralMps = Vector3.Dot(new Vector3(_state.VelocityMps.x, 0f, _state.VelocityMps.z), right);
            LocalLateralSpeedFraction = Mathf.Clamp(lateralMps / Mathf.Max(0.1f, MaxRunSpeedMps), -1f, 1f);

            UpdateEyeHeight(dt);
        }

        private void UpdateEyeHeight(float dt)
        {
            float standH = ActiveProfile != null ? ActiveProfile.EyeHeightMeters : 1.65f;
            float crouchH = ActiveProfile != null ? ActiveProfile.CrouchEyeHeightMeters : standH * 0.776f;
            float targetH = (_state.IsCrouching || _state.IsSliding) ? crouchH : standH;
            // Exact 0.27s full crouch transition speed matching standardized tactical spec
            float speed = Mathf.Abs(standH - crouchH) / 0.27f;
            CurrentEyeHeightMeters = Mathf.MoveTowards(CurrentEyeHeightMeters, targetH, speed * dt);
        }
    }
}
