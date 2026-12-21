using UnityEngine;

namespace AimLock.Stats
{
    public readonly struct ShotErrorSample
    {
        public readonly float BaseSpreadDeg;
        public readonly float MovementErrorDeg;
        public readonly float SampledDeviationDeg;
        public readonly bool WasMovingInaccurate;
        public readonly bool HitTarget;
        public readonly double CounterStrafeMs;

        public ShotErrorSample(
            float baseSpreadDeg,
            float movementErrorDeg,
            float sampledDeviationDeg,
            bool wasMovingInaccurate,
            bool hitTarget,
            double counterStrafeMs)
        {
            BaseSpreadDeg = baseSpreadDeg;
            MovementErrorDeg = movementErrorDeg;
            SampledDeviationDeg = sampledDeviationDeg;
            WasMovingInaccurate = wasMovingInaccurate;
            HitTarget = hitTarget;
            CounterStrafeMs = counterStrafeMs;
        }
    }

    /// <summary>
    /// Live and end-of-round metrics for M1/M2 drills: accuracy, reaction, tracking,
    /// moving-shot error rate, counter-strafe ms, and a 16-shot Valorant-style Shooting Error history.
    /// </summary>
    public sealed class DrillStats
    {
        public const int ErrorHistoryCapacity = 16;

        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        public int TargetsDestroyed { get; private set; }
        public double TotalReactionMs { get; private set; }
        public int ReactionSamples { get; private set; }

        // M2 Movement & Counter-Strafe metrics
        public int MovingInaccurateShots { get; private set; }
        public int AccurateStopShots { get; private set; }
        public int CounterStrafeSamples { get; private set; }
        public double TotalCounterStrafeMs { get; private set; }
        public double BestCounterStrafeMs { get; private set; }
        public double LastCounterStrafeMs { get; private set; } = -1.0;
        public float LastShotBaseSpreadDeg { get; private set; }
        public float LastShotMovementErrorDeg { get; private set; }
        public bool LastShotWasMoving { get; private set; }

        private readonly ShotErrorSample[] _errorHistory = new ShotErrorSample[ErrorHistoryCapacity];
        private int _errorWriteIndex;
        public int ErrorHistoryCount { get; private set; }
        public int ErrorHistoryVersion { get; private set; }

        // Tracking metrics
        public int TrackingFramesTotal { get; private set; }
        public int TrackingFramesOnTarget { get; private set; }
        public float TrackingScoreAccumulator { get; private set; }

        // M3 Peek Bot metrics
        public int Headshots { get; private set; }
        public int BodyHits { get; private set; }
        public int ShoulderBaits { get; private set; }
        public int PlayerDeaths { get; private set; }
        public double TotalTtkMs { get; private set; }
        public int TtkSamples { get; private set; }
        public double TotalFlickErrorDeg { get; private set; }
        public int FlickErrorSamples { get; private set; }
        public bool IsPeekDrill { get; private set; }

        public float HeadshotPercent => ShotsHit > 0 ? (Headshots * 100f) / ShotsHit : 0f;
        public double AverageTtkMs => TtkSamples > 0 ? TotalTtkMs / TtkSamples : 0.0;
        public double AverageFlickErrorDeg => FlickErrorSamples > 0 ? TotalFlickErrorDeg / FlickErrorSamples : 0.0;

        public int Score { get; private set; }
        public float ElapsedSec { get; private set; }
        public float DurationSec { get; private set; }
        public bool IsFreeplay { get; private set; }
        public bool IsTrackingDrill { get; private set; }
        public bool IsRoundComplete { get; private set; }

        public float SmoothedFps { get; private set; }
        public float FrameTimeMs { get; private set; }

        private float _fpsSampleAccum;
        private int _fpsSampleCount;

        public float AccuracyPercent => ShotsFired > 0 ? (ShotsHit * 100f) / ShotsFired : 100f;
        public float MovingShotPercent => ShotsFired > 0 ? (MovingInaccurateShots * 100f) / ShotsFired : 0f;
        public float AccurateStopPercent => ShotsFired > 0 ? (AccurateStopShots * 100f) / ShotsFired : 100f;
        public double AvgCounterStrafeMs => CounterStrafeSamples > 0 ? TotalCounterStrafeMs / CounterStrafeSamples : 0.0;
        public float TrackingPercent => TrackingFramesTotal > 0 ? (TrackingFramesOnTarget * 100f) / TrackingFramesTotal : 0f;
        public double AverageReactionMs => ReactionSamples > 0 ? TotalReactionMs / ReactionSamples : 0.0;
        public float KillsPerSecond => ElapsedSec > 0.01f ? TargetsDestroyed / ElapsedSec : 0f;
        public float RemainingSec => IsFreeplay ? 0f : Mathf.Max(0f, DurationSec - ElapsedSec);

        public ShotErrorSample GetErrorHistorySample(int chronologicalIndex)
        {
            if (ErrorHistoryCount <= 0) return default;
            int start = ErrorHistoryCount < ErrorHistoryCapacity ? 0 : _errorWriteIndex;
            int idx = (start + chronologicalIndex) % ErrorHistoryCapacity;
            return _errorHistory[idx];
        }

        public void Reset(float durationSec, bool freeplay, bool isTrackingDrill, bool isPeekDrill = false)
        {
            ShotsFired = 0;
            ShotsHit = 0;
            TargetsDestroyed = 0;
            TotalReactionMs = 0.0;
            ReactionSamples = 0;

            MovingInaccurateShots = 0;
            AccurateStopShots = 0;
            CounterStrafeSamples = 0;
            TotalCounterStrafeMs = 0.0;
            BestCounterStrafeMs = 0.0;
            LastCounterStrafeMs = -1.0;
            LastShotBaseSpreadDeg = 0f;
            LastShotMovementErrorDeg = 0f;
            LastShotWasMoving = false;
            _errorWriteIndex = 0;
            ErrorHistoryCount = 0;
            ErrorHistoryVersion++;

            TrackingFramesTotal = 0;
            TrackingFramesOnTarget = 0;
            TrackingScoreAccumulator = 0f;

            Headshots = 0;
            BodyHits = 0;
            ShoulderBaits = 0;
            PlayerDeaths = 0;
            TotalTtkMs = 0.0;
            TtkSamples = 0;
            TotalFlickErrorDeg = 0.0;
            FlickErrorSamples = 0;
            IsPeekDrill = isPeekDrill;

            Score = 0;
            ElapsedSec = 0f;
            DurationSec = durationSec;
            IsFreeplay = freeplay;
            IsTrackingDrill = isTrackingDrill;
            IsRoundComplete = false;
        }

        public void RecordPeekZoneHit(bool isHead, bool isShoulderBait, bool killed, double reactionMs, double ttkMs, double flickErrorDeg)
        {
            if (IsRoundComplete) return;
            if (isHead) Headshots++;
            else if (isShoulderBait) ShoulderBaits++;
            else BodyHits++;

            if (reactionMs >= 0.0)
            {
                TotalReactionMs += reactionMs;
                ReactionSamples++;
            }
            if (killed && ttkMs >= 0.0)
            {
                TotalTtkMs += ttkMs;
                TtkSamples++;
            }
            if (flickErrorDeg >= 0.0)
            {
                TotalFlickErrorDeg += flickErrorDeg;
                FlickErrorSamples++;
            }
        }

        public void RecordPlayerDeath()
        {
            if (IsRoundComplete) return;
            PlayerDeaths++;
            Score = Mathf.Max(0, Score - 50);
        }

        public void TickFrame(float unscaledDt, bool drillActive)
        {
            if (unscaledDt > 0f)
            {
                FrameTimeMs = unscaledDt * 1000f;
                _fpsSampleAccum += unscaledDt;
                _fpsSampleCount++;
                if (_fpsSampleAccum >= 0.25f)
                {
                    SmoothedFps = _fpsSampleCount / _fpsSampleAccum;
                    _fpsSampleAccum = 0f;
                    _fpsSampleCount = 0;
                }
            }

            if (!drillActive || IsRoundComplete)
            {
                return;
            }

            ElapsedSec += unscaledDt;
            if (!IsFreeplay && ElapsedSec >= DurationSec)
            {
                ElapsedSec = DurationSec;
                IsRoundComplete = true;
            }
        }

        public void RecordClickShot(
            bool hit,
            double reactionMs = -1.0,
            float baseSpreadDeg = 0f,
            float movementErrorDeg = 0f,
            float sampledDeviationDeg = 0f,
            bool wasMovingInaccurate = false,
            double counterStrafeMs = -1.0)
        {
            if (IsRoundComplete) return;

            ShotsFired++;
            LastShotBaseSpreadDeg = baseSpreadDeg;
            LastShotMovementErrorDeg = movementErrorDeg;
            LastShotWasMoving = wasMovingInaccurate;

            if (wasMovingInaccurate)
            {
                MovingInaccurateShots++;
            }
            else
            {
                AccurateStopShots++;
            }

            if (counterStrafeMs >= 0.0)
            {
                CounterStrafeSamples++;
                TotalCounterStrafeMs += counterStrafeMs;
                LastCounterStrafeMs = counterStrafeMs;
                if (BestCounterStrafeMs <= 0.0 || counterStrafeMs < BestCounterStrafeMs)
                {
                    BestCounterStrafeMs = counterStrafeMs;
                }
            }

            _errorHistory[_errorWriteIndex] = new ShotErrorSample(
                baseSpreadDeg, movementErrorDeg, sampledDeviationDeg, wasMovingInaccurate, hit, counterStrafeMs);
            _errorWriteIndex = (_errorWriteIndex + 1) % ErrorHistoryCapacity;
            if (ErrorHistoryCount < ErrorHistoryCapacity) ErrorHistoryCount++;
            ErrorHistoryVersion++;

            if (hit)
            {
                ShotsHit++;
                TargetsDestroyed++;
                int bonus = (!wasMovingInaccurate && counterStrafeMs >= 0.0) ? 25 : 0;
                Score += 100 + bonus;
                if (reactionMs >= 0.0)
                {
                    TotalReactionMs += reactionMs;
                    ReactionSamples++;
                }
            }
            else
            {
                Score = Mathf.Max(0, Score - 25);
            }
        }

        public void RecordTrackingSample(bool onTarget, bool firingHeld, float dt)
        {
            if (IsRoundComplete) return;

            TrackingFramesTotal++;
            if (onTarget)
            {
                TrackingFramesOnTarget++;
                float multiplier = firingHeld ? 250f : 125f;
                TrackingScoreAccumulator += multiplier * dt;
                Score = Mathf.RoundToInt(TrackingScoreAccumulator);
            }
        }
    }
}
