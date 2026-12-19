using UnityEngine;

namespace AimLock.Stats
{
    /// <summary>
    /// Live and end-of-round metrics for M1 Range drills (click-timing and tracking).
    /// </summary>
    public sealed class DrillStats
    {
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        public int TargetsDestroyed { get; private set; }
        public double TotalReactionMs { get; private set; }
        public int ReactionSamples { get; private set; }

        public int TrackingFramesTotal { get; private set; }
        public int TrackingFramesOnTarget { get; private set; }
        public float TrackingScoreAccumulator { get; private set; }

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
        public float TrackingPercent => TrackingFramesTotal > 0 ? (TrackingFramesOnTarget * 100f) / TrackingFramesTotal : 0f;
        public double AverageReactionMs => ReactionSamples > 0 ? TotalReactionMs / ReactionSamples : 0.0;
        public float KillsPerSecond => ElapsedSec > 0.01f ? TargetsDestroyed / ElapsedSec : 0f;
        public float RemainingSec => IsFreeplay ? 0f : Mathf.Max(0f, DurationSec - ElapsedSec);

        public void Reset(float durationSec, bool freeplay, bool isTrackingDrill)
        {
            ShotsFired = 0;
            ShotsHit = 0;
            TargetsDestroyed = 0;
            TotalReactionMs = 0.0;
            ReactionSamples = 0;
            TrackingFramesTotal = 0;
            TrackingFramesOnTarget = 0;
            TrackingScoreAccumulator = 0f;
            Score = 0;
            ElapsedSec = 0f;
            DurationSec = durationSec;
            IsFreeplay = freeplay;
            IsTrackingDrill = isTrackingDrill;
            IsRoundComplete = false;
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

        public void RecordClickShot(bool hit, double reactionMs = -1.0)
        {
            if (IsRoundComplete) return;

            ShotsFired++;
            if (hit)
            {
                ShotsHit++;
                TargetsDestroyed++;
                Score += 100;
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
