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
    public class GameProfile
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("displayName")] public string DisplayName;
        [JsonProperty("yawDegPerCount")] public double YawDegPerCount;
        [JsonProperty("pitchDegPerCount")] public double PitchDegPerCount;
        [JsonProperty("fov")] public FovConfig Fov = new FovConfig();
        [JsonProperty("cameraMode")] public string CameraMode = "first_person";
        [JsonProperty("eyeHeightUnits")] public float EyeHeightUnits = 64f;
        [JsonProperty("crouchEyeHeightUnits")] public float CrouchEyeHeightUnits = 46f;
        [JsonProperty("unitToMeters")] public float UnitToMeters = 0.0254f;
        [JsonProperty("shoulderOffsetMeters")] public Vec3Dto ShoulderOffsetMeters;
        [JsonProperty("defaultSensitivity")] public double DefaultSensitivity = 1.0;

        [JsonIgnore]
        public bool IsThirdPerson => string.Equals(CameraMode, "shoulder", StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public float EyeHeightMeters => EyeHeightUnits > 0f && UnitToMeters > 0f
            ? EyeHeightUnits * UnitToMeters
            : 1.63f;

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
                            results.Add(profile);
                        }
                    }
                }

                // Load any additional custom profiles not in the default order
                foreach (string file in Directory.GetFiles(dir, "*.json"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    bool alreadyLoaded = results.Exists(p => string.Equals(p.Id, name, StringComparison.OrdinalIgnoreCase));
                    if (!alreadyLoaded)
                    {
                        var profile = JsonConvert.DeserializeObject<GameProfile>(File.ReadAllText(file));
                        if (profile != null)
                        {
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
            YawDegPerCount = SensMath.ValorantYawDegPerCount,
            PitchDegPerCount = SensMath.ValorantYawDegPerCount,
            Fov = new FovConfig { Mode = "fixed_vertical", VFovDeg = 70.5328 },
            CameraMode = "first_person",
            EyeHeightUnits = 165f,
            UnitToMeters = 0.01f,
            DefaultSensitivity = 0.4
        };

        private static GameProfile CreateFallbackCs2() => new GameProfile
        {
            Id = "cs2",
            DisplayName = "Counter-Strike 2",
            YawDegPerCount = SensMath.Cs2YawDegPerCount,
            PitchDegPerCount = SensMath.Cs2YawDegPerCount,
            Fov = new FovConfig { Mode = "hor_plus_from_4x3", BaseHFovDeg = 90.0 },
            CameraMode = "first_person",
            EyeHeightUnits = 64f,
            UnitToMeters = 0.0254f,
            DefaultSensitivity = 1.27
        };

        private static GameProfile CreateFallbackDeadlock() => new GameProfile
        {
            Id = "deadlock",
            DisplayName = "Deadlock",
            YawDegPerCount = SensMath.DeadlockYawDegPerCount,
            PitchDegPerCount = SensMath.DeadlockYawDegPerCount,
            Fov = new FovConfig { Mode = "user_horizontal", HFovDeg = 90.0, MinHFovDeg = 70.0, MaxHFovDeg = 110.0 },
            CameraMode = "shoulder",
            EyeHeightUnits = 64f,
            UnitToMeters = 0.0254f,
            ShoulderOffsetMeters = new Vec3Dto { X = 0.62f, Y = 0.25f, Z = -2.35f },
            DefaultSensitivity = 0.64
        };
    }
}
