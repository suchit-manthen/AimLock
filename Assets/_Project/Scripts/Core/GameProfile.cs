using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace AimLock.Core
{
    [Serializable]
    public class FovConfig
    {
        [JsonProperty("mode")] public string Mode = "fixed_vertical";
        [JsonProperty("vFovDeg")] public double VFovDeg;
        [JsonProperty("baseHFovDeg")] public double BaseHFovDeg;
        [JsonProperty("hFovDeg")] public double HFovDeg;
        [JsonProperty("minHFovDeg")] public double MinHFovDeg = 70.0;
        [JsonProperty("maxHFovDeg")] public double MaxHFovDeg = 110.0;
    }

    [Serializable]
    public class Vec3Dto
    {
        [JsonProperty("x")] public float X;
        [JsonProperty("y")] public float Y;
        [JsonProperty("z")] public float Z;

        public Vector3 ToVector3() => new Vector3(X, Y, Z);
    }

    [Serializable]
    public class MovementConfig
    {
        // CS2 Source pmove params (HU/s)
        [JsonProperty("maxSpeedUnits")] public float MaxSpeedUnits = 215f;
        [JsonProperty("sv_accelerate")] public float SvAccelerate = 5.5f;
        [JsonProperty("sv_friction")] public float SvFriction = 5.2f;
        [JsonProperty("sv_stopspeed")] public float SvStopSpeed = 80f;

        // Valorant & Deadlock metric params (m/s)
        [JsonProperty("runSpeed")] public float RunSpeed = 5.4f;
        [JsonProperty("walkMultiplier")] public float WalkMultiplier = 0.55f;
        [JsonProperty("duckMultiplier")] public float DuckMultiplier = 0.42f;
        [JsonProperty("accel")] public float Accel = 34f;
        [JsonProperty("brakingDecel")] public float BrakingDecel = 28f;
        [JsonProperty("counterStrafeBoost")] public float CounterStrafeBoost = 1.32f;

        // Deadlock dash / slide params
        [JsonProperty("dashSpeed")] public float DashSpeed = 14.5f;
        [JsonProperty("dashDurationSec")] public float DashDurationSec = 0.22f;
        [JsonProperty("dashCooldownSec")] public float DashCooldownSec = 1.2f;
        [JsonProperty("slideInitialBoost")] public float SlideInitialBoost = 1.15f;
        [JsonProperty("slideDecel")] public float SlideDecel = 6.5f;

        // Vertical jump/gravity
        [JsonProperty("jumpVelocityMps")] public float JumpVelocityMps = 4.8f;
        [JsonProperty("gravityMps2")] public float GravityMps2 = 15.5f;
    }

    [Serializable]
    public class AccuracyConfig
    {
        [JsonProperty("inaccurateAboveFractionOfMaxSpeed")] public float InaccurateAboveFractionOfMaxSpeed = 0.275f;
        [JsonProperty("standingSpreadDeg")] public float StandingSpreadDeg = 0.25f;
        [JsonProperty("crouchSpreadDeg")] public float CrouchSpreadDeg = 0.18f;
        [JsonProperty("walkSpreadDeg")] public float WalkSpreadDeg = 3.0f;
        [JsonProperty("runSpreadDeg")] public float RunSpreadDeg = 6.0f;
        [JsonProperty("slideSpreadDeg")] public float SlideSpreadDeg = 0.25f;
        [JsonProperty("airborneSpreadDeg")] public float AirborneSpreadDeg = 9.0f;
        [JsonProperty("movementRampExponent")] public float MovementRampExponent = 1.1f;
        [JsonProperty("lockFireDuringDash")] public bool LockFireDuringDash = false;
    }

    [Serializable]
    public class GameProfile
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("displayName")] public string DisplayName;
        [JsonProperty("weaponDisplayName")] public string WeaponDisplayName = "Rifle";
        [JsonProperty("yawDegPerCount")] public double YawDegPerCount;
        [JsonProperty("pitchDegPerCount")] public double PitchDegPerCount;
        [JsonProperty("fov")] public FovConfig Fov = new FovConfig();
        [JsonProperty("cameraMode")] public string CameraMode = "first_person";
        [JsonProperty("eyeHeightUnits")] public float EyeHeightUnits = 64f;
        [JsonProperty("crouchEyeHeightUnits")] public float CrouchEyeHeightUnits = 46f;
        [JsonProperty("unitToMeters")] public float UnitToMeters = 0.0254f;
        [JsonProperty("shoulderOffsetMeters")] public Vec3Dto ShoulderOffsetMeters;
        [JsonProperty("defaultSensitivity")] public double DefaultSensitivity = 1.0;
        [JsonProperty("movementModel")] public string MovementModel = "accel_brake";
        [JsonProperty("movementParams")] public MovementConfig MovementParams = new MovementConfig();
        [JsonProperty("accuracy")] public AccuracyConfig Accuracy = new AccuracyConfig();

        [JsonIgnore]
        public bool IsThirdPerson => string.Equals(CameraMode, "shoulder", StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public float EyeHeightMeters => EyeHeightUnits > 0f && UnitToMeters > 0f
            ? EyeHeightUnits * UnitToMeters
            : 1.63f;

        [JsonIgnore]
        public float CrouchEyeHeightMeters => CrouchEyeHeightUnits > 0f && UnitToMeters > 0f
            ? CrouchEyeHeightUnits * UnitToMeters
            : 1.15f;

        [JsonIgnore]
        public Vector3 ShoulderOffset => ShoulderOffsetMeters != null
            ? ShoulderOffsetMeters.ToVector3()
            : new Vector3(0.62f, 0.25f, -2.35f);
    }

    public static class GameProfileRepository
    {
        private static readonly string[] OrderedIds = { "valorant", "cs2", "deadlock" };

        public static List<GameProfile> LoadAll(string streamingAssetsRoot = null)
        {
            string root = string.IsNullOrEmpty(streamingAssetsRoot)
                ? Application.streamingAssetsPath
                : streamingAssetsRoot;
            string dir = Path.Combine(root, "profiles");

            var results = new List<GameProfile>();
            if (Directory.Exists(dir))
            {
                foreach (string id in OrderedIds)
                {
                    string path = Path.Combine(dir, id + ".json");
                    if (File.Exists(path))
                    {
                        var profile = JsonConvert.DeserializeObject<GameProfile>(File.ReadAllText(path));
                        if (profile != null)
                        {
                            if (profile.MovementParams == null) profile.MovementParams = new MovementConfig();
                            if (profile.Accuracy == null) profile.Accuracy = new AccuracyConfig();
                            results.Add(profile);
                        }
                    }
                }

                foreach (string file in Directory.GetFiles(dir, "*.json"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    bool alreadyLoaded = results.Exists(p => string.Equals(p.Id, name, StringComparison.OrdinalIgnoreCase));
                    if (!alreadyLoaded)
                    {
                        var profile = JsonConvert.DeserializeObject<GameProfile>(File.ReadAllText(file));
                        if (profile != null)
                        {
                            if (profile.MovementParams == null) profile.MovementParams = new MovementConfig();
                            if (profile.Accuracy == null) profile.Accuracy = new AccuracyConfig();
                            results.Add(profile);
                        }
                    }
                }
            }

            if (results.Count == 0)
            {
                results.Add(CreateFallbackValorant());
                results.Add(CreateFallbackCs2());
                results.Add(CreateFallbackDeadlock());
            }

            return results;
        }

        public static GameProfile FindById(IReadOnlyList<GameProfile> profiles, string id)
        {
            if (profiles == null || profiles.Count == 0) return CreateFallbackValorant();
            for (int i = 0; i < profiles.Count; i++)
            {
                if (string.Equals(profiles[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return profiles[i];
                }
            }
            return profiles[0];
        }

        private static GameProfile CreateFallbackValorant() => new GameProfile
        {
            Id = "valorant",
            DisplayName = "Valorant",
            WeaponDisplayName = "Vandal",
            YawDegPerCount = SensMath.ValorantYawDegPerCount,
            PitchDegPerCount = SensMath.ValorantYawDegPerCount,
            Fov = new FovConfig { Mode = "fixed_vertical", VFovDeg = 70.5328 },
            CameraMode = "first_person",
            EyeHeightUnits = 165f,
            CrouchEyeHeightUnits = 115f,
            UnitToMeters = 0.01f,
            DefaultSensitivity = 0.4,
            MovementModel = "accel_brake"
        };

        private static GameProfile CreateFallbackCs2() => new GameProfile
        {
            Id = "cs2",
            DisplayName = "Counter-Strike 2",
            WeaponDisplayName = "AK-47",
            YawDegPerCount = SensMath.Cs2YawDegPerCount,
            PitchDegPerCount = SensMath.Cs2YawDegPerCount,
            Fov = new FovConfig { Mode = "hor_plus_from_4x3", BaseHFovDeg = 90.0 },
            CameraMode = "first_person",
            EyeHeightUnits = 64f,
            CrouchEyeHeightUnits = 46f,
            UnitToMeters = 0.0254f,
            DefaultSensitivity = 1.27,
            MovementModel = "source_pmove",
            Accuracy = new AccuracyConfig
            {
                InaccurateAboveFractionOfMaxSpeed = 0.34f,
                StandingSpreadDeg = 0.38f,
                CrouchSpreadDeg = 0.29f,
                WalkSpreadDeg = 1.6f,
                RunSpreadDeg = 7.2f,
                AirborneSpreadDeg = 11.5f,
                MovementRampExponent = 1.35f
            }
        };

        private static GameProfile CreateFallbackDeadlock() => new GameProfile
        {
            Id = "deadlock",
            DisplayName = "Deadlock",
            WeaponDisplayName = "Carbine",
            YawDegPerCount = SensMath.DeadlockYawDegPerCount,
            PitchDegPerCount = SensMath.DeadlockYawDegPerCount,
            Fov = new FovConfig { Mode = "user_horizontal", HFovDeg = 90.0, MinHFovDeg = 70.0, MaxHFovDeg = 110.0 },
            CameraMode = "shoulder",
            EyeHeightUnits = 64f,
            CrouchEyeHeightUnits = 40f,
            ShoulderOffsetMeters = new Vec3Dto { X = 0.62f, Y = 0.25f, Z = -2.35f },
            UnitToMeters = 0.0254f,
            DefaultSensitivity = 0.64,
            MovementModel = "deadlock_kinematic",
            MovementParams = new MovementConfig { RunSpeed = 6.8f, Accel = 42f, BrakingDecel = 34f },
            Accuracy = new AccuracyConfig
            {
                InaccurateAboveFractionOfMaxSpeed = 0.95f,
                StandingSpreadDeg = 0.15f,
                CrouchSpreadDeg = 0.12f,
                WalkSpreadDeg = 0.3f,
                RunSpreadDeg = 0.45f,
                SlideSpreadDeg = 0.25f,
                AirborneSpreadDeg = 1.2f,
                LockFireDuringDash = true
            }
        };
    }
}
