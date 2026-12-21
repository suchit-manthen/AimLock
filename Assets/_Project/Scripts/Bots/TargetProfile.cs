using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace AimLock.Bots
{
    [Serializable]
    public class DamageMultipliersDto
    {
        [JsonProperty("head")] public float Head = 4.0f;
        [JsonProperty("chest")] public float Chest = 1.0f;
        [JsonProperty("stomach")] public float Stomach = 1.25f;
        [JsonProperty("shoulder")] public float Shoulder = 0.85f;
        [JsonProperty("legs")] public float Legs = 0.75f;
    }

    /// <summary>
    /// Standardized bot hitbox & stance metrics (1.80m standing, 1.40m crouching, 0.27s transition).
    /// Loaded from StreamingAssets/targets/aimlock_standard_bot.json.
    /// </summary>
    [Serializable]
    public class TargetProfile
    {
        [JsonProperty("id")] public string Id = "aimlock_standard_bot";
        [JsonProperty("displayName")] public string DisplayName = "Standard Tactical Bot";
        [JsonProperty("standingHeightMeters")] public float StandingHeightMeters = 1.80f;
        [JsonProperty("crouchingHeightMeters")] public float CrouchingHeightMeters = 1.40f;
        [JsonProperty("crouchHeightFraction")] public float CrouchHeightFraction = 0.776f;
        [JsonProperty("crouchTransitionSec")] public float CrouchTransitionSec = 0.27f;
        [JsonProperty("shoulderWidthMeters")] public float ShoulderWidthMeters = 0.62f;
        [JsonProperty("headRadiusMeters")] public float HeadRadiusMeters = 0.115f;
        [JsonProperty("standingHeadCenterY")] public float StandingHeadCenterY = 1.675f;
        [JsonProperty("crouchingHeadCenterY")] public float CrouchingHeadCenterY = 1.275f;
        [JsonProperty("damageMultipliers")] public DamageMultipliersDto DamageMultipliers = new DamageMultipliersDto();

        public static TargetProfile LoadStandard()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "targets", "aimlock_standard_bot.json");
                if (File.Exists(path))
                {
                    var loaded = JsonConvert.DeserializeObject<TargetProfile>(File.ReadAllText(path));
                    if (loaded != null) return loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[TargetProfile] Falling back to defaults: {ex.Message}");
            }
            return new TargetProfile();
        }
    }
}
