using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots.Peeks
{
    /// <summary>
    /// Shared smooth acceleration/deceleration shaping helper so bots NEVER move with dumb flat linear velocity.
    /// Mimics Source pmove / Valorant accel ramp -> peak -> counter-strafe stop.
    /// </summary>
    internal static class PeekCurveMath
    {
        public static float SmoothOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        public static float SmoothInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        }

        public static float MoveTowardHuman(float current, float target, float maxSpeed, float accel, float decel, ref float vel, float dt)
        {
            float dist = target - current;
            float absDist = Mathf.Abs(dist);
            if (absDist < 0.002f && Mathf.Abs(vel) < 0.05f)
            {
                vel = 0f;
                return target;
            }

            float dir = Mathf.Sign(dist);
            // Braking distance v^2 / (2 * decel) triggers crisp counter-strafe stop cleanly!
            float brakeDist = (vel * vel) / (2f * Mathf.Max(1f, decel));
            if (absDist <= brakeDist + 0.01f && Mathf.Sign(vel) == dir)
            {
                vel = Mathf.MoveTowards(vel, 0f, decel * dt);
            }
            else
            {
                vel = Mathf.MoveTowards(vel, dir * maxSpeed, accel * dt);
            }

            float next = current + vel * dt;
            if ((dir > 0f && next > target && absDist < 0.15f) || (dir < 0f && next < target && absDist < 0.15f))
            {
                next = target;
                vel = 0f;
            }
            return next;
        }
    }

    /// <summary>1. Static Angle Hold — stands exposed on the angle and fires back after reaction delay.</summary>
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
            _holdMax = rng.RangeFloat(1.6f, 2.8f);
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
                SpeedMps = 0f,
                WantsCrouch = false,
                WantsFireNow = fire,
                Phase = _timer >= _holdMax ? PeekPhase.Done : PeekPhase.ExposedHold
            };
        }
    }

    /// <summary>
    /// 2. Jiggle Peek (Info / Bait): 1–3 rapid A/D corner taps (140–230ms out, no full stop).
    /// Optionally fakes a jiggle then commits to a surprise wide swing!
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
        private float _dwellTimer;
        private PeekPhase _phase;
        private bool _doFinalWide;
        private bool _fired;
        private float _exposedTimer;
        private float _edgeLocal;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _rng = rng;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _offset = 0f;
            _vel = 0f;
            _jigglesRemaining = rng.RangeInt(1, 3);
            _waitTimer = rng.RangeFloat(0.28f, 0.95f);
            _doFinalWide = ctx.UseFakeThenSwing && rng.NextDouble() < 0.45;
            _fired = false;
            _exposedTimer = 0f;
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float spd = _ctx.MaxRunSpeedMps * _ctx.BotDifficultySpeedMult;
            bool fire = false;

            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f)
                    {
                        bool committing = (_jigglesRemaining == 0 && _doFinalWide);
                        _targetOffset = committing
                            ? _edgeLocal + _rng.RangeFloat(1.30f, 1.85f)
                            : _edgeLocal + _rng.RangeFloat(0.28f, 0.46f);
                        _dwellTimer = committing ? _rng.RangeFloat(0.45f, 0.72f) : _rng.RangeFloat(0.05f, 0.14f);
                        _phase = PeekPhase.PeekingOut;
                    }
                    break;

                case PeekPhase.PeekingOut:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, _targetOffset, spd, 38f, 44f, ref _vel, dt);
                    if (Mathf.Abs(_offset - _targetOffset) < 0.03f)
                    {
                        _phase = PeekPhase.ExposedHold;
                        _exposedTimer = 0f;
                    }
                    break;

                case PeekPhase.ExposedHold:
                    _dwellTimer -= dt;
                    _exposedTimer += dt;
                    if (_jigglesRemaining == 0 && _doFinalWide && _ctx.ShootBackEnabled && !_fired && _exposedTimer * 1000f >= _ctx.ShootBackDelayMs)
                    {
                        _fired = true;
                        fire = true;
                    }
                    if (_dwellTimer <= 0f)
                    {
                        _targetOffset = 0f;
                        _phase = PeekPhase.Retreating;
                    }
                    break;

                case PeekPhase.Retreating:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, 0f, spd, 40f, 46f, ref _vel, dt);
                    if (_offset <= 0.02f)
                    {
                        _offset = 0f;
                        _vel = 0f;
                        if (_jigglesRemaining > 0)
                        {
                            _jigglesRemaining--;
                            _waitTimer = _rng.RangeFloat(0.18f, 0.52f);
                            _phase = PeekPhase.Hidden;
                        }
                        else
                        {
                            _phase = PeekPhase.Done;
                        }
                    }
                    break;
            }

            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = false,
                WantsFireNow = fire,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// 3. Shoulder Bait Peek (anti-OP/AWP): ONLY outer shoulder capsule crosses edge (0.18–0.28m);
    /// head stays strictly behind cover! Trains trigger discipline.
    /// </summary>
    public sealed class ShoulderBaitPeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.ShoulderBait;
        private PeekContext _ctx;
        private SeededRng _rng;
        private float _offset, _vel, _edgeLocal, _targetOffset, _waitTimer, _dwellTimer;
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
            _waitTimer = rng.RangeFloat(0.25f, 0.85f);
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float spd = _ctx.MaxRunSpeedMps * _ctx.BotDifficultySpeedMult;
            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f)
                    {
                        // Outer shoulder is ~0.35m from bot center, so center stops BEFORE edge while shoulder pokes out!
                        _targetOffset = _edgeLocal - _rng.RangeFloat(0.08f, 0.17f);
                        _dwellTimer = _rng.RangeFloat(0.05f, 0.12f);
                        _phase = PeekPhase.PeekingOut;
                    }
                    break;
                case PeekPhase.PeekingOut:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, _targetOffset, spd, 42f, 50f, ref _vel, dt);
                    if (Mathf.Abs(_offset - _targetOffset) < 0.02f) _phase = PeekPhase.ExposedHold;
                    break;
                case PeekPhase.ExposedHold:
                    _dwellTimer -= dt;
                    if (_dwellTimer <= 0f) _phase = PeekPhase.Retreating;
                    break;
                case PeekPhase.Retreating:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, 0f, spd, 44f, 50f, ref _vel, dt);
                    if (_offset <= 0.02f)
                    {
                        _offset = 0f; _vel = 0f;
                        if (_baitsLeft > 0) { _baitsLeft--; _waitTimer = _rng.RangeFloat(0.22f, 0.58f); _phase = PeekPhase.Hidden; }
                        else _phase = PeekPhase.Done;
                    }
                    break;
            }

            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = false,
                WantsFireNow = false,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// Shared base for commit peeks (Normal Close, Quick/Pop, Wide Swing, Crouch Peek):
    /// randomized hesitation -> accel around corner -> real counter-strafe stop -> shoot back -> retreat.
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
        private float _edgeLocal, _offset, _vel, _targetOffset, _waitTimer, _holdTimer, _exposedTimer;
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
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _targetOffset = _edgeLocal + rng.RangeFloat(_minPastEdge, _maxPastEdge);
            _waitTimer = rng.RangeFloat(0.28f, 1.15f);
            _holdTimer = rng.RangeFloat(_holdMin, _holdMax);
            _offset = 0f;
            _vel = 0f;
            _exposedTimer = 0f;
            _fired = false;
            _wantsCrouch = false;
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            float spd = _ctx.MaxRunSpeedMps * _speedMult * _ctx.BotDifficultySpeedMult;
            bool fire = false;

            switch (_phase)
            {
                case PeekPhase.Hidden:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f) _phase = PeekPhase.PeekingOut;
                    break;

                case PeekPhase.PeekingOut:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, _targetOffset, spd, 36f, 44f, ref _vel, dt);
                    // Drop crouch right as the bot clears the wall corner (0.27s transition to 1.40m!)
                    if (_crouchMidPeek && _offset > _edgeLocal + 0.12f) _wantsCrouch = true;
                    if (Mathf.Abs(_offset - _targetOffset) < 0.03f && Mathf.Abs(_vel) < 0.25f)
                    {
                        _vel = 0f;
                        _exposedTimer = 0f;
                        _phase = PeekPhase.ExposedHold;
                    }
                    break;

                case PeekPhase.ExposedHold:
                    _exposedTimer += dt;
                    if (_crouchMidPeek) _wantsCrouch = true;
                    if (_ctx.ShootBackEnabled && !_fired && _exposedTimer * 1000f >= _ctx.ShootBackDelayMs)
                    {
                        _fired = true;
                        fire = true;
                    }
                    _holdTimer -= dt;
                    if (_holdTimer <= 0f)
                    {
                        _wantsCrouch = false;
                        _phase = PeekPhase.Retreating;
                    }
                    break;

                case PeekPhase.Retreating:
                    _offset = PeekCurveMath.MoveTowardHuman(_offset, 0f, spd, 34f, 42f, ref _vel, dt);
                    if (_offset <= 0.02f)
                    {
                        _offset = 0f; _vel = 0f;
                        _phase = PeekPhase.Done;
                    }
                    break;
            }

            return new PeekStepOutput
            {
                Position = _ctx.HiddenPos + _ctx.PeekDir * _offset,
                SpeedMps = Mathf.Abs(_vel),
                WantsCrouch = _wantsCrouch,
                WantsFireNow = fire,
                Phase = _phase
            };
        }
    }

    /// <summary>
    /// 7. Jump Spot Peek: parabolic air-strafe leap across the corner gap (~0.60s airborne) and curve back to cover.
    /// </summary>
    public sealed class JumpSpotPeekBehavior : IPeekBehavior
    {
        public PeekType Type => PeekType.JumpSpot;
        private PeekContext _ctx;
        private float _waitTimer, _airTimer, _airDuration, _peakOffset, _peakHeight;
        private float _edgeLocal;
        private PeekPhase _phase;

        public void Begin(in PeekContext ctx, SeededRng rng)
        {
            _ctx = ctx;
            _edgeLocal = Vector3.Dot(ctx.WallEdgePos - ctx.HiddenPos, ctx.PeekDir);
            _waitTimer = rng.RangeFloat(0.28f, 0.90f);
            _airTimer = 0f;
            _airDuration = rng.RangeFloat(0.56f, 0.66f);
            _peakOffset = _edgeLocal + rng.RangeFloat(0.85f, 1.35f);
            _peakHeight = rng.RangeFloat(1.05f, 1.25f);
            _phase = PeekPhase.Hidden;
        }

        public PeekStepOutput Tick(float dt)
        {
            Vector3 pos = _ctx.HiddenPos;
            float spd = 0f;

            if (_phase == PeekPhase.Hidden)
            {
                _waitTimer -= dt;
                if (_waitTimer <= 0f) _phase = PeekPhase.PeekingOut;
            }
            else if (_phase != PeekPhase.Done)
            {
                _airTimer += dt;
                float u = Mathf.Clamp01(_airTimer / _airDuration);
                // Smooth out-and-back air-strafe arc
                float horiz = Mathf.Sin(u * Mathf.PI) * _peakOffset;
                float vert = 4f * u * (1f - u) * _peakHeight;
                pos = _ctx.HiddenPos + _ctx.PeekDir * horiz + Vector3.up * vert;
                spd = _ctx.MaxRunSpeedMps;
                _phase = u < 0.5f ? PeekPhase.PeekingOut : PeekPhase.Retreating;
                if (u >= 1f) _phase = PeekPhase.Done;
            }

            return new PeekStepOutput
            {
                Position = pos,
                SpeedMps = spd,
                WantsCrouch = false,
                WantsFireNow = false,
                Phase = _phase
            };
        }
    }
}
