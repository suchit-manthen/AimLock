using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace AimLock.Core
{
    [Serializable]
    public class CrosshairPreset
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("game")] public string Game; // "valorant" | "cs2" | "deadlock"
        [JsonProperty("player")] public string Player;
        [JsonProperty("description")] public string Description;
        [JsonProperty("colorHex")] public string ColorHex = "#00FFFF";
        [JsonProperty("opacity")] public float Opacity = 1.0f;
        [JsonProperty("showLines")] public bool ShowLines = true;
        [JsonProperty("lineLength")] public float LineLength = 4f;
        [JsonProperty("lineThickness")] public float LineThickness = 2f;
        [JsonProperty("lineGap")] public float LineGap = 1f;
        [JsonProperty("showDot")] public bool ShowDot = false;
        [JsonProperty("dotSize")] public float DotSize = 2f;
        [JsonProperty("showOutline")] public bool ShowOutline = false;
        [JsonProperty("outlineThickness")] public float OutlineThickness = 1f;
        [JsonProperty("outlineOpacity")] public float OutlineOpacity = 0.85f;
        [JsonProperty("sourceCode")] public string SourceCode;

        public Color GetColor()
        {
            if (ColorUtility.TryParseHtmlString(ColorHex, out Color parsed))
            {
                parsed.a = Mathf.Clamp01(Opacity);
                return parsed;
            }
            return new Color(0f, 1f, 1f, Mathf.Clamp01(Opacity));
        }
    }

    [Serializable]
    public class CrosshairPresetCatalog
    {
        [JsonProperty("presets")] public List<CrosshairPreset> Presets = new List<CrosshairPreset>();
    }

    public static class CrosshairRepository
    {
        public static List<CrosshairPreset> LoadAll(string streamingAssetsRoot = null)
        {
            string root = string.IsNullOrEmpty(streamingAssetsRoot)
                ? Application.streamingAssetsPath
                : streamingAssetsRoot;
            string path = Path.Combine(root, "crosshairs", "presets.json");

            if (File.Exists(path))
            {
                var catalog = JsonConvert.DeserializeObject<CrosshairPresetCatalog>(File.ReadAllText(path));
                if (catalog != null && catalog.Presets != null && catalog.Presets.Count > 0)
                {
                    return catalog.Presets;
                }
            }

            return new List<CrosshairPreset>
            {
                new CrosshairPreset
                {
                    Id = "val_tenz",
                    Name = "TenZ (Cyan Cross)",
                    Game = "valorant",
                    Player = "TenZ",
                    ColorHex = "#00FFFF",
                    LineLength = 4f,
                    LineThickness = 2f,
                    LineGap = 0f,
                    ShowLines = true,
                    ShowDot = false,
                    ShowOutline = false
                }
            };
        }

        public static CrosshairPreset FindById(IReadOnlyList<CrosshairPreset> presets, string id)
        {
            if (presets == null || presets.Count == 0) return new CrosshairPreset();
            for (int i = 0; i < presets.Count; i++)
            {
                if (string.Equals(presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return presets[i];
                }
            }
            return presets[0];
        }
    }
}
