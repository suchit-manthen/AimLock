using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots.Peeks
{
    /// <summary>
    /// Authentic game-accurate ground acceleration &amp; braking physics for enemy bots:
    ///   - Valorant: accel 19.5 m/s², flat friction 28.6 m/s² + exp damping 3.3*v (deadzone 1.485 m/s in ~98ms!)
    ///   - CS2: Source pmove (sv_accelerate 5.5, sv_friction 5.2, sv_stopspeed 80 HU/s, counter-strafe whip)
    ///   - Deadlock: snappy hero-shooter strafe (6.8 m/s)
    /// Crucially, bots do NOT elevator-creep toward waypoints — they run at real pace and brake sharply
    /// right through their deadzone window exactly like human players in competitive matches.
    /// </summary>
    internal static class PeekPhysics
    {
        public const float ValorantDeadzoneMps = 1.485f; // 27.5% of 5.4 m/s rifle run speed
        public const float ValorantJumpVelMps = 7.1f;    // ~1.2m peak height with 21 m/s² gravity
        public const float ValorantGravityMps2 = 21.0f;

        /// <summary>
        /// Computes realistic braking distance for the active game's friction so bots plant &amp; stop naturally
        /// right around their intended peek distance (instead of pre-braking half a meter too early!).
        /// </summary>
        public static float EstimateStopDist(float speed, string gameId)
        {
            float absV = Mathf.Abs(speed);
            if (absV < 0.05f) return 0f;
            if (gameId == "cs2")
            {
                // Active counter-strafe stops ~1.6x faster than coasting
                return (absV * absV) / (2f * 31.0f);
            }
            if (gameId == "deadlock")
            {
                return (absV * absV) / (2f * 36.0f);
            }
            // Valorant exact average effective decel from v to 0: ~28.6 + 1.65*v
            float effDecel = 28.6f + 1.65f * absV;
            return (absV * absV) / (2f * effDecel);
        }

        /// <summary>
        /// Steps scalar velocity along the peek axis using real game physics.
        /// wishDir: -1, 0, or +1.
        /// </summary>
        public static float StepAxisVelocity(float vel, float wishDir, float maxSpeed, string gameId, float dt, out float accelOut)
        {
            float prev = vel;
            if (gameId == "cs2")
            {
                const float u2m = 0.0254f;
                float vHu = vel / u2m;
                float maxHu = maxSpeed / u2m;
                // Source friction
                float speedHu = Mathf.Abs(vHu);
                if (speedHu > 0.1f)
                {
                    float control = Mathf.Max(speedHu, 80f);
                    float drop = control * 5.2f * dt;
                    float newSpd = Mathf.Max(0f, speedHu - drop);
                    vHu *= newSpd / speedHu;
                }
                else
                {
                    vHu = 0f;
                }
                // Source accelerate (natural sharp counter-strafe when wishDir opposes velocity!)
                if (Mathf.Abs(wishDir) > 0.01f)
                {
                    float cur = vHu * wishDir;
                    float add = maxHu - cur;
                    if (add > 0f)
                    {
                        float accelSpd = Mathf.Min(5.5f * dt * maxHu, add);
                        vHu += wishDir * accelSpd;
                    }
                }
                vel = vHu * u2m;
            }
            else if (gameId == "deadlock")
            {
                if (Mathf.Abs(wishDir) < 0.01f)
                {
                    vel = Mathf.MoveTowards(vel, 0f, 36.0f * dt);
                }
                else
                {
                    bool opposing = Mathf.Abs(vel) > 0.1f && Mathf.Sign(vel) != Mathf.Sign(wishDir);
                    float rate = opposing ? 48.0f : 30.0f;
                    vel = Mathf.MoveTowards(vel, wishDir * maxSpeed, rate * dt);
                }
            }
            else
            {
                // Valorant authentic physics:
                // Friction decel dv/dt = -(3.3*|v| + 28.6) * sign(v), accel ~19.5 m/s² scaling smoothly toward maxSpeed.
                // Key-release and counter-strafe follow crisp high-friction stop (~98ms to deadzone, ~145ms to 0).
                if (Mathf.Abs(wishDir) < 0.01f)
                {
                    if (Mathf.Abs(vel) > 0.001f)
                    {
                        float decel = 3.3f * Mathf.Abs(vel) + 28.6f;
                        vel = Mathf.MoveTowards(vel, 0f, decel * dt);
                    }
                    else vel = 0f;
                }
                else
                {
                    bool opposing = Mathf.Abs(vel) > 0.08f && Mathf.Sign(vel) != Mathf.Sign(wishDir);
                    if (opposing)
                    {
                        // Real high-friction braking + tiny counter-input snap
                        float decel = 3.3f * Mathf.Abs(vel) + 31.0f;
                        vel = Mathf.MoveTowards(vel, 0f, decel * dt);
                    }
                    else
                    {
                        // Smooth asymptotic-feeling ramp matching Valorant's 18.75-21 m/s² rifle accel
                        float accelRate = 21.5f;
                        vel = Mathf.MoveTowards(vel, wishDir * maxSpeed, accelRate * dt);
                    }
                }
            }

            accelOut = dt > 0.0001f ? (vel - prev) / dt : 0f;
            return vel;
        }

        public static Vector3 ComputeDepthDrift(Vector3 peekDir, float offsetPastEdge, float depthAmp)
        {
            if (Mathf.Abs(depthAmp) < 0.001f || offsetPastEdge <= 0f) return Vector3.zero;
            // Gentle forward angle curve toward lane (matches real diagonal corner clearing in Ferrari/Wide swings!)
            Vector3 perp = new Vector3(-peekDir.z, 0f, peekDir.x);
            // Push toward player's side (-Z) slightly as bot clears edge
            if (perp.z > 0f) perp = -perp;
            float t = Mathf.Clamp01(offsetPastEdge / 1.85f);
            return perp * (Mathf.Sin(t * Mathf.PI * 0.5f) * depthAmp);
        }

        public static float GetBaseRunSpeed(in PeekContext ctx)
        {
            return (ctx.MaxRunSpeedMps > 0.5f ? ctx.MaxRunSpeedMps : 5.4f) * (ctx.BotDifficultySpeedMult > 0.1f ? ctx.BotDifficultySpeedMult : 1.0f);
        }
    }

    /// <summary>1. Static Angle Hold — stands alive in athletic bladed stance and fires after reaction delay.</summary>
    public sealed class HoldPeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.Hold;
        private PeekContext _ctx;
        private float _timer;
        private float _holdMax;
        private bool _fired;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _timer = 0f;
            _fired = false;
            _holdMax = rng.RangeFloat(1.7f, 2.7f);
        }

        public PeekStepOutput Tick(float dt)
        {
            _timer += dt;
            bool fire = false;
            if (_ctx.ShootBackEnabled && !_fired && _timer * 1000f >= _ctx.ShootBackDelayMs + 80f)
            {
                _fired = true;
                fire = true;
            }

            return new PeekStepOutput
            {
                Position = _ctx.WallEdgePos + _ctx.PeekDir * 0.65f,
                VelocityWorld = Vector3.zero,
                AccelWorld = Vector3.zero,
                SpeedMps = 0f,
                WantsCrouch = false,
                WantsFireNow = fire,
                Phase = _timer >= _holdMax ? PeekPhase.Done : PeekPhase.ExposedHold
            };
        }
    }

    /// <summary>
    /// 2. Jiggle Peek (Info / Bait / Deadzone Tap):
    /// Rapid real-physics A/D taps where hips whip across the corner edge with true momentum reversal
    /// (zero robotic pauses!). Optionally fires a crisp deadzone shot during reversal or fakes into a wide swing!
    /// </summary>
    public sealed class JigglePeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.Jiggle;
        private PeekContext _ctx;
        private SeededRng _rng;
        private float _waitTimer;
        private float _offset;
        private float _vel;
        private float _targetOffset;
        private int _jigglesRemaining;
        private PeekPhase _phase;
        private bool _doFinalWide;
        private bool _fired;
        private bool _deadzoneTapEnabled;
        private float _exposedTimer;
        private float _holdTimer;
        private float _edgeLocal;
        private float _depthAmp;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _rng = rng;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _offset = 0f;
            _vel = 0f;
            _jigglesRemaining = rng.RangeInt(1, 3);
            _waitTimer = rng.RangeFloat(0.20f, 0.72f);
            _doFinalWide = ctx.UseFakeThenSwing && rng.NextDouble() < 0.48;
            _deadzoneTapEnabled = ctx.ShootBackEnabled && !_doFinalWide && rng.NextDouble() < 0.35;
            _fired = false;
            _exposedTimer = 0f;
            _holdTimer = 0f;
            _depthAmp = rng.RangeFloat(0.06f, 0.16f);
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float spd = PeekPhysics.GetBaseRunSpeed(_ctx);
            bool fire = false;
            float wish = 0f;
            bool stopping = false;

            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f)
                    {
                        bool committing = (_jigglesRemaining == 0 && _doFinalWide);
                        _targetOffset = committing
                            ? _edgeLocal + _rng.RangeFloat(1.38f, 1.98f)
                            : _edgeLocal + _rng.RangeFloat(0.32f, 0.56f);
                        _holdTimer = committing ? _rng.RangeFloat(0.30f, 0.52f) : 0.0f; // Pure jiggle reverses immediately!
                        _phase = PeekPhase.PeekingOut;
                    }
                    break;

                case PeekPhase.PeekingOut:
                {
                    float brakeDist = PeekPhysics.EstimateStopDist(_vel, _ctx.GameId);
                    float distLeft = _targetOffset - _offset;
                    if (distLeft <= brakeDist + 0.03f && _vel > 0.1f)
                    {
                        // Real counter-strafe reversal!
                        wish = -1f;
                        stopping = true;
                        // Deadzone tap right as velocity enters <= 1.485 m/s!
                        if (_deadzoneTapEnabled && !_fired && _jigglesRemaining == 0 && _vel <= PeekPhysics.ValorantDeadzoneMps)
                        {
                            _fired = true;
                            fire = true;
                        }
                    }
                    else
                    {
                        wish = 1f;
                    }
                    break;
                }

                case PeekPhase.ExposedHold:
                    wish = 0f;
                    stopping = true;
                    _exposedTimer += dt;
                    _holdTimer -= dt;
                    if (_jigglesRemaining == 0 && _doFinalWide && _ctx.ShootBackEnabled && !_fired && _exposedTimer * 1000f >= _ctx.ShootBackDelayMs)
                    {
                        _fired = true;
                        fire = true;
                    }
                    if (_holdTimer <= 0f)
                    {
                        _targetOffset = 0f;
                        _phase = PeekPhase.Retreating;
                    }
                    break;

                case PeekPhase.Retreating:
                    wish = -1f;
                    break;
            }

            float accel = 0f;
            if (_phase != PeekPhase.Hidden)
            {
                _vel = PeekPhysics.StepAxisVelocity(_vel, wish, spd, _ctx.GameId, dt, out accel);
                _offset += _vel * dt;

                if (_phase == PeekPhase.PeekingOut)
                {
                    bool committing = (_jigglesRemaining == 0 && _doFinalWide);
                    if (!committing && _offset >= _targetOffset - 0.02f && _vel <= 0.35f)
                    {
                        // True momentum reversal jiggle: immediately whips back into cover!
                        _phase = PeekPhase.Retreating;
                    }
                    else if (committing && (_offset >= _targetOffset - 0.04f || (_vel <= 0.25f && _offset > _edgeLocal + 0.4f)))
                    {
                        _exposedTimer = 0f;
                        _phase = PeekPhase.ExposedHold;
                    }
                }
                else if (_phase == PeekPhase.Retreating && _offset <= 0.03f)
                {
                    _offset = 0f;
                    _vel = 0f;
                    if (_jigglesRemaining > 0)
                    {
                        _jigglesRemaining--;
                        _waitTimer = _rng.RangeFloat(0.10f, 0.38f);
                        _phase = PeekPhase.Hidden;
                    }
                    else
                    {
                        _phase = PeekPhase.Done;
                    }
                }
            }

            Vector3 drift = PeekPhysics.ComputeDepthDrift(_ctx.PeekDir, _offset - _edgeLocal, _depthAmp);
            Vector3 velW = _ctx.PeekDir * _vel;
            Vector3 accW = _ctx.PeekDir * accel;

            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset + drift,
                VelocityWorld = velW,
                AccelWorld = accW,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = false,
                WantsFireNow = fire,
                IsStopping = stopping,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// 3. Shoulder Bait Peek (anti-OP/AWP):
    /// Snappy hip-whip where ONLY the lead shoulder/knee/elbow pokes around the corner edge while head stays behind cover.
    /// </summary>
    public sealed class ShoulderBaitPeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.ShoulderBait;
        private PeekContext _ctx;
        private SeededRng _rng;
        private float _offset, _vel, _edgeLocal, _targetOffset, _waitTimer;
        private int _baitsLeft;
        private PeekPhase _phase;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _rng = rng;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _offset = 0f;
            _vel = 0f;
            _baitsLeft = rng.RangeInt(1, 3);
            _waitTimer = rng.RangeFloat(0.22f, 0.72f);
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float spd = PeekPhysics.GetBaseRunSpeed(_ctx);
            float wish = 0f;
            bool stopping = false;
            float accel = 0f;

            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f)
                    {
                        _targetOffset = _edgeLocal - _rng.RangeFloat(0.08f, 0.16f);
                        _phase = PeekPhase.PeekingOut;
                    }
                    break;
                case PeekPhase.PeekingOut:
                {
                    float brakeDist = PeekPhysics.EstimateStopDist(_vel, _ctx.GameId);
                    if (_targetOffset - _offset <= brakeDist + 0.02f && _vel > 0.1f)
                    {
                        wish = -1f;
                        stopping = true;
                    }
                    else
                    {
                        wish = 1f;
                    }
                    _vel = PeekPhysics.StepAxisVelocity(_vel, wish, spd, _ctx.GameId, dt, out accel);
                    _offset += _vel * dt;
                    if (_offset >= _targetOffset - 0.03f && _vel <= 0.4f)
                    {
                        _phase = PeekPhase.Retreating;
                    }
                    break;
                }
                case PeekPhase.Retreating:
                    wish = -1f;
                    _vel = PeekPhysics.StepAxisVelocity(_vel, wish, spd, _ctx.GameId, dt, out accel);
                    _offset += _vel * dt;
                    if (_offset <= 0.03f)
                    {
                        _offset = 0f; _vel = 0f;
                        if (_baitsLeft > 0) { _baitsLeft--; _waitTimer = _rng.RangeFloat(0.16f, 0.46f); _phase = PeekPhase.Hidden; }
                        else _phase = PeekPhase.Done;
                    }
                    break;
            }

            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset,
                VelocityWorld = _ctx.PeekDir * _vel,
                AccelWorld = _ctx.PeekDir * accel,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = false,
                WantsFireNow = false,
                IsStopping = stopping,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// 4–6. Authentic Commit Peeks (Normal Close / Short Peek, Ferrari / Quick Pop, Wide Swing, Crouch Peek):
    ///   - Real Valorant/CS2/Deadlock acceleration ramp + full commit run pace past the corner
    ///   - Sharp high-friction braking stop (NO elevator pre-creep!)
    ///   - Natural subtle depth curve toward lane so the bot feels 3D
    ///   - Optional mid-fight micro-strafe juke after shooting instead of freezing like a statue
    ///   - Turns &amp; sprints dynamically back behind cover
    /// </summary>
    public sealed class CommitPeekBehavior : IPeekBehavior
    {
        public PeekType Type { get; }
        private readonly float _minPastEdge;
        private readonly float _maxPastEdge;
        private readonly float _speedMult;
        private readonly float _holdMin;
        private readonly float _holdMax;
        private readonly bool _crouchMidPeek;

        private PeekContext _ctx;
        private SeededRng _rng;
        private float _edgeLocal, _offset, _vel, _targetOffset, _waitTimer, _holdTimer, _exposedTimer;
        private float _depthAmp;
        private float _microJukeOffset;
        private float _microJukeTimer;
        private bool _doMicroJuke;
        private bool _fired, _wantsCrouch;
        private PeekPhase _phase;

        public CommitPeekBehavior(PeekType type, float minPastEdge, float maxPastEdge, float speedMult, float holdMin, float holdMax, bool crouchMidPeek = false)
        {
            Type = type;
            _minPastEdge = minPastEdge;
            _maxPastEdge = maxPastEdge;
            _speedMult = speedMult;
            _holdMin = holdMin;
            _holdMax = holdMax;
            _crouchMidPeek = crouchMidPeek;
        }

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _rng = rng;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _targetOffset = _edgeLocal + rng.RangeFloat(_minPastEdge, _maxPastEdge);
            _waitTimer = rng.RangeFloat(0.22f, 0.90f);
            _holdTimer = rng.RangeFloat(_holdMin, _holdMax);
            // Wide swings & Ferrari peeks push slightly forward diagonally across your depth plane!
            _depthAmp = (Type == PeekType.WideSwing || Type == PeekType.QuickPop)
                ? rng.RangeFloat(0.16f, 0.42f)
                : rng.RangeFloat(0.05f, 0.16f);
            _doMicroJuke = !_crouchMidPeek && (Type == PeekType.NormalClose || Type == PeekType.WideSwing) && rng.NextDouble() < 0.42;
            _microJukeOffset = rng.NextDouble() < 0.5 ? -rng.RangeFloat(0.28f, 0.45f) : rng.RangeFloat(0.28f, 0.48f);
            _microJukeTimer = rng.RangeFloat(0.14f, 0.24f);
            _offset = 0f;
            _vel = 0f;
            _exposedTimer = 0f;
            _fired = false;
            _wantsCrouch = false;
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float baseSpd = PeekPhysics.GetBaseRunSpeed(_ctx) * _speedMult;
            // Crouch walking slows naturally (~42% of rifle speed once dropped)
            float spd = _wantsCrouch ? Mathf.Min(baseSpd, baseSpd * 0.46f) : baseSpd;
            bool fire = false;
            float wish = 0f;
            bool stopping = false;
            float accel = 0f;

            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f) _phase = PeekPhase.PeekingOut;
                    break;

                case PeekPhase.PeekingOut:
                {
                    // Drop crouch right as the bot clears the wall edge (0.27s transition to 1.40m!)
                    if (_crouchMidPeek && _offset > _edgeLocal + 0.10f) _wantsCrouch = true;

                    float distLeft = _targetOffset - _offset;
                    float brakeDist = PeekPhysics.EstimateStopDist(_vel, _ctx.GameId);
                    if (distLeft <= brakeDist + 0.03f && _vel > 0.1f)
                    {
                        wish = 0f; // High-friction authentic Valorant release stop!
                        stopping = true;
                    }
                    else
                    {
                        wish = 1f;
                    }

                    _vel = PeekPhysics.StepAxisVelocity(_vel, wish, spd, _ctx.GameId, dt, out accel);
                    _offset += _vel * dt;

                    // Allow accurate deadzone firing right as the bot stops inside <= 1.485 m/s!
                    if (_ctx.ShootBackEnabled && !_fired && _offset > _edgeLocal + 0.25f && stopping && Mathf.Abs(_vel) <= PeekPhysics.ValorantDeadzoneMps)
                    {
                        _exposedTimer += dt;
                        if (_exposedTimer * 1000f >= _ctx.ShootBackDelayMs)
                        {
                            _fired = true;
                            fire = true;
                        }
                    }

                    if ((distLeft <= 0.04f && Mathf.Abs(_vel) <= 0.35f) || (stopping && Mathf.Abs(_vel) <= 0.12f))
                    {
                        _vel = 0f;
                        _phase = PeekPhase.ExposedHold;
                    }
                    break;
                }

                case PeekPhase.ExposedHold:
                    _exposedTimer += dt;
                    if (_crouchMidPeek) _wantsCrouch = true;

                    if (_ctx.ShootBackEnabled && !_fired && _exposedTimer * 1000f >= _ctx.ShootBackDelayMs)
                    {
                        _fired = true;
                        fire = true;
                    }

                    // Human post-shot micro-strafe juke (feels alive instead of frozen!)
                    if (_fired && _doMicroJuke && _microJukeTimer > 0f)
                    {
                        _microJukeTimer -= dt;
                        float goal = _targetOffset + _microJukeOffset;
                        wish = Mathf.Sign(goal - _offset);
                        _vel = PeekPhysics.StepAxisVelocity(_vel, wish, baseSpd * 0.88f, _ctx.GameId, dt, out accel);
                        _offset += _vel * dt;
                    }
                    else
                    {
                        stopping = Mathf.Abs(_vel) > 0.1f;
                        _vel = PeekPhysics.StepAxisVelocity(_vel, 0f, spd, _ctx.GameId, dt, out accel);
                        _offset += _vel * dt;
                    }

                    _holdTimer -= dt;
                    if (_holdTimer <= 0f)
                    {
                        _wantsCrouch = false;
                        _phase = PeekPhase.Retreating;
                    }
                    break;

                case PeekPhase.Retreating:
                    wish = -1f;
                    // Sprint back energetically behind cover (no stiff moonwalk!)
                    _vel = PeekPhysics.StepAxisVelocity(_vel, wish, baseSpd * 1.02f, _ctx.GameId, dt, out accel);
                    _offset += _vel * dt;
                    if (_offset <= 0.03f)
                    {
                        _offset = 0f; _vel = 0f;
                        _phase = PeekPhase.Done;
                    }
                    break;
            }

            Vector3 drift = PeekPhysics.ComputeDepthDrift(_ctx.PeekDir, _offset - _edgeLocal, _depthAmp);
            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset + drift,
                VelocityWorld = _ctx.PeekDir * _vel,
                AccelWorld = _ctx.PeekDir * accel,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = _wantsCrouch,
                WantsFireNow = fire,
                IsStopping = stopping,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// 7. Jump Spot Peek:
    /// Authentic Valorant jump arc (1.2m peak height, ~0.68s air time with g = 21 m/s²),
    /// feeding airborne state + landing trigger to BotVisualRig for tucked jump legs &amp; landing squash!
    /// </summary>
    public sealed class JumpSpotPeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.JumpSpot;
        private PeekContext _ctx;
        private float _waitTimer, _airTimer, _airDuration, _peakOffset, _peakHeight;
        private float _edgeLocal;
        private float _landRecoverTimer;
        private PeekPhase _phase;
        private Vector3 _prevPos;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _waitTimer = rng.RangeFloat(0.24f, 0.78f);
            _airTimer = 0f;
            _airDuration = rng.RangeFloat(0.62f, 0.70f);
            _peakOffset = _edgeLocal + rng.RangeFloat(0.95f, 1.48f);
            _peakHeight = rng.RangeFloat(1.12f, 1.24f);
            _landRecoverTimer = 0f;
            _prevPos = ctx.HiddenPos;
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            Vector3 pos = _ctx.HiddenPos;
            Vector3 vel = Vector3.zero;
            bool airborne = false;
            float airProg = 0f;
            bool justLanded = false;

            if (_phase == PeekPhase.Hidden)
            {
                _waitTimer -= dt;
                if (_waitTimer <= 0f) _phase = PeekPhase.PeekingOut;
            }
            else if (_landRecoverTimer > 0f)
            {
                _landRecoverTimer -= dt;
                pos = _ctx.HiddenPos;
                if (_landRecoverTimer <= 0f) _phase = PeekPhase.Done;
            }
            else if (_phase != PeekPhase.Done)
            {
                _airTimer += dt;
                float u = Mathf.Clamp01(_airTimer / _airDuration);
                float horiz = Mathf.Sin(u * Mathf.PI) * _peakOffset;
                float vert = 4f * u * (1f - u) * _peakHeight;
                pos = _ctx.HiddenPos + _ctx.PeekDir * horiz + Vector3.up * vert;
                vel = dt > 0.0001f ? (pos - _prevPos) / dt : Vector3.zero;
                airborne = u < 1f;
                airProg = u;
                _phase = u < 0.5f ? PeekPhase.PeekingOut : PeekPhase.Retreating;
                if (u >= 1f)
                {
                    justLanded = true;
                    _landRecoverTimer = 0.08f; // Brief contact tick so rig plays landing squash cleanly
                }
            }

            _prevPos = pos;
            float hSpeed = new Vector2(vel.x, vel.z).magnitude;
            return new PeekStepOutput
            {
                Position = pos,
                VelocityWorld = vel,
                AccelWorld = Vector3.zero,
                SpeedMps = hSpeed,
                WantsCrouch = false,
                WantsFireNow = false,
                IsAirborne = airborne,
                AirProgress01 = airProg,
                JustLanded = justLanded,
                Phase = _phase
            };
        }
    }
}
