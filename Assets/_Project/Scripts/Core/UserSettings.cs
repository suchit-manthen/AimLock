using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace AimLock.Core
{
    [Serializable]
    public class UserSettings
    {
        [JsonProperty("activeGameId")] public string ActiveGameId = "valorant";
        [JsonProperty("sensitivity")] public double Sensitivity = 0.4;
        [JsonProperty("dpi")] public double Dpi = 800.0;
        [JsonProperty("deadlockHFovDeg")] public double DeadlockHFovDeg = 90.0;
        [JsonProperty("preserveCm360OnGameSwitch")] public bool PreserveCm360OnGameSwitch = true;
        [JsonProperty("crosshairPresetId")] public string CrosshairPresetId = "val_tenz";
        [JsonProperty("activeDrillIndex")] public int ActiveDrillIndex = 0;
        [JsonProperty("roundDurationSec")] public float RoundDurationSec = 60f;
        [JsonProperty("freeplayMode")] public bool FreeplayMode = false;
        [JsonProperty("targetFrameRate")] public int TargetFrameRate = -1; // -1 = uncapped
        [JsonProperty("audioVolume")] public float AudioVolume = 0.65f;
        [JsonProperty("allowMovement")] public bool AllowMovement = true;
        [JsonProperty("showViewmodel")] public bool ShowViewmodel = true;
        [JsonProperty("showBulletTracers")] public bool ShowBulletTracers = true;
        [JsonProperty("showShootingErrorGraph")] public bool ShowShootingErrorGraph = true;
        [JsonProperty("peekLaneIndex")] public int PeekLaneIndex = 1;       // 0=Close 6m, 1=Mid 11m, 2=Long 18m
        [JsonProperty("botDifficultyIndex")] public int BotDifficultyIndex = 1; // 0=Easy, 1=Medium, 2=Hard
    }

    public static class UserSettingsStore
    {
        private static string FilePath => Path.Combine(Application.persistentDataPath, "user_settings.json");

        public static UserSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonConvert.DeserializeObject<UserSettings>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        if (loaded.Sensitivity <= 0.0) loaded.Sensitivity = 0.4;
                        if (loaded.Dpi <= 0.0) loaded.Dpi = 800.0;
                        if (loaded.DeadlockHFovDeg < 70.0 || loaded.DeadlockHFovDeg > 110.0) loaded.DeadlockHFovDeg = 90.0;
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UserSettingsStore] Failed to load settings, using defaults: {ex.Message}");
            }

            return new UserSettings();
        }

        public static void Save(UserSettings settings)
        {
            if (settings == null) return;
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(settings, Formatting.Indented));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UserSettingsStore] Failed to save settings: {ex.Message}");
            }
        }
    }
}
