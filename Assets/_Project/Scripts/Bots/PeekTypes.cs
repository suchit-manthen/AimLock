using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots
{
    public enum PeekType
    {
        Hold = 0,
        Jiggle = 1,
        ShoulderBait = 2,
        NormalClose = 3,
        QuickPop = 4,
        WideSwing = 5,
        CrouchPeek = 6,
        JumpSpot = 7
    }

    public enum PeekPhase
    {
        Hidden = 0,
        PeekingOut = 1,
        Stopping = 2,
        ExposedHold = 3,
        Retreating = 4,
        Done = 5
    }

    public enum BotDifficulty
    {
        Easy = 0,
        Medium = 1,
        Hard = 2
    }

    public struct PeekContext
    {
        public Vector3 HiddenPos;       // Behind cover wall
        public Vector3 WallEdgePos;     // Lateral edge coordinate at bot depth
        public Vector3 PeekDir;         // Normalized XZ direction from cover out into lane
        public Vector3 PlayerEyePos;
        public float MaxRunSpeedMps;    // Game-accurate speed (Val 5.4m/s, CS2 5.46m/s, DL 6.8m/s)
        public float BotDifficultySpeedMult;
        public float ShootBackDelayMs;
        public bool ShootBackEnabled;
        public bool UseFakeThenSwing;
        public string GameId;           // "valorant", "cs2", "deadlock" — selects authentic ground physics!
    }

    public struct PeekStepOutput
    {
        public Vector3 Position;
        public Vector3 VelocityWorld;
        public Vector3 AccelWorld;
        public float SpeedMps;
        public bool WantsCrouch;
        public bool WantsFireNow;
        public bool IsAirborne;
        public float AirProgress01;
        public bool JustLanded;
        public bool IsStopping;
        public PeekPhase Phase;
    }

    public interface IPeekBehavior
    {
        PeekType Type { get; }
        void Begin(in PeekContext ctx, SeededRng rng);
        PeekStepOutput Tick(float dt);
    }
}
