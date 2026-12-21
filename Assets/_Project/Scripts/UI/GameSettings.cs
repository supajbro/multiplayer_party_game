using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CouchGuys.UI
{
    public enum SettingKey
    {
        Reticle, HitMarkers, InteractionPrompts, DisplayMode, Resolution, Quality, VSync, FrameLimit,
        MasterVolume, MusicVolume, UiVolume, MuteUnfocused, MouseSensitivity, ControllerSensitivity,
        InvertY, ReverseScroll, ReducedMotion, ReticleScale, SettingsTextScale, CameraShake, DynamicFov, AllowTeammateGrabs, DamageNumbers, Count
    }

    [Serializable]
    public sealed class SettingsSnapshot
    {
        public float[] Values = new float[(int)SettingKey.Count];
        public int Width, Height;
        public float this[SettingKey key] { get => Values[(int)key]; set => Values[(int)key] = value; }
        public SettingsSnapshot Copy() => new SettingsSnapshot { Values = (float[])Values.Clone(), Width = Width, Height = Height };
    }

    /// <summary>Local preferences only; no gameplay/network hierarchy or UI creation.</summary>
    public static class GameSettings
    {
        public static event Action Changed;
        private static SettingsSnapshot s_current, s_saved, s_defaults;
        private static readonly int[] FrameRates = { 30, 60, 120, 144, 165, 240, -1 };
        private static Vector2Int[] s_resolutions;
        public static SettingsSnapshot Current { get { EnsureLoaded(); return s_current; } }
        public static SettingsSnapshot Saved { get { EnsureLoaded(); return s_saved.Copy(); } }
        public static float Get(SettingKey key) => Current[key];
        public static bool Enabled(SettingKey key) => Get(key) > .5f;
        public static float MusicGain => Get(SettingKey.MusicVolume);
        public static float UiGain => Get(SettingKey.UiVolume);
        public static bool ReducedMotion => Enabled(SettingKey.ReducedMotion);
        public static Vector2Int[] Resolutions
        {
            get
            {
                if (s_resolutions != null) return s_resolutions;
                var list = new List<Vector2Int>();
                foreach (var r in Screen.resolutions)
                { var size = new Vector2Int(r.width, r.height); if (!list.Contains(size)) list.Add(size); }
                var current = new Vector2Int(Mathf.Max(640, Screen.width), Mathf.Max(480, Screen.height));
                if (!list.Contains(current)) list.Add(current);
                s_resolutions = list.ToArray(); return s_resolutions;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Application.focusChanged -= FocusChanged;
            s_current = s_saved = s_defaults = null; s_resolutions = null; Changed = null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialise()
        {
            EnsureLoaded(); ApplyGlobals(true); Application.focusChanged += FocusChanged;
        }
        public static SettingsSnapshot Defaults()
        {
            if (s_defaults != null) return s_defaults.Copy();
            var data = new SettingsSnapshot { Width = Screen.width, Height = Screen.height };
            for (int i = 0; i < (int)SettingKey.Count; i++) data.Values[i] = Default((SettingKey)i);
            return data;
        }
        public static float Default(SettingKey key) => s_defaults != null ? s_defaults[key] : InitialDefault(key);
        private static float InitialDefault(SettingKey key) => key switch
        {
            SettingKey.Reticle or SettingKey.DamageNumbers or SettingKey.HitMarkers or SettingKey.InteractionPrompts or SettingKey.CameraShake or SettingKey.DynamicFov or SettingKey.AllowTeammateGrabs => 1,
            SettingKey.DisplayMode => Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 2 : 1,
            SettingKey.Resolution => Array.IndexOf(Resolutions, new Vector2Int(Screen.width, Screen.height)),
            SettingKey.Quality => QualitySettings.GetQualityLevel(),
            SettingKey.VSync => QualitySettings.vSyncCount > 0 ? 1 : 0,
            SettingKey.FrameLimit => 1,
            SettingKey.MasterVolume or SettingKey.MusicVolume or SettingKey.UiVolume or SettingKey.MouseSensitivity or SettingKey.ControllerSensitivity or SettingKey.ReticleScale or SettingKey.SettingsTextScale => 1,
            _ => 0
        };
        private static string Key(SettingKey key) => "CouchGuys.Settings." + key;
        private static void EnsureLoaded()
        {
            if (s_current != null) return;
            s_current = Defaults();
            s_defaults = s_current.Copy();
            for (int i = 0; i < (int)SettingKey.Count; i++)
            {
                var key = (SettingKey)i; float fallback = s_current[key];
                if (key == SettingKey.MasterVolume) fallback = PlayerPrefs.GetFloat("MainMenu.MasterVolume", 1);
                if (key == SettingKey.ReducedMotion) fallback = PlayerPrefs.GetInt("MainMenu.ReducedMotion", 0);
                s_current[key] = Clamp(key, PlayerPrefs.GetFloat(Key(key), fallback));
            }
            s_current.Width = PlayerPrefs.GetInt("CouchGuys.Settings.Width", Screen.width);
            s_current.Height = PlayerPrefs.GetInt("CouchGuys.Settings.Height", Screen.height);
            int resolution = Array.IndexOf(Resolutions, new Vector2Int(s_current.Width, s_current.Height));
            s_current[SettingKey.Resolution] = Mathf.Max(0, resolution);
            s_saved = s_current.Copy();
        }
        public static float Clamp(SettingKey key, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = Default(key);
            return key switch
            {
                SettingKey.MasterVolume or SettingKey.MusicVolume or SettingKey.UiVolume or SettingKey.CameraShake => Mathf.Clamp01(value),
                SettingKey.MouseSensitivity or SettingKey.ControllerSensitivity => Mathf.Clamp(value, .25f, 3),
                SettingKey.ReticleScale => Mathf.Clamp(value, .75f, 1.5f),
                SettingKey.SettingsTextScale => Mathf.Clamp(value, 1, 1.2f),
                _ => Mathf.Clamp(Mathf.Round(value), 0, ChoiceCount(key) - 1)
            };
        }
        public static int ChoiceCount(SettingKey key) => key switch
        { SettingKey.DisplayMode => 3, SettingKey.Resolution => Resolutions.Length, SettingKey.Quality => Mathf.Max(1, QualitySettings.names.Length), SettingKey.FrameLimit => FrameRates.Length, _ => 2 };
        public static string Format(SettingKey key, float value) => key switch
        {
            SettingKey.DisplayMode => new[] { "Windowed", "Borderless", "Fullscreen" }[(int)Clamp(key, value)],
            SettingKey.Resolution => Resolutions[(int)Clamp(key, value)].x + " x " + Resolutions[(int)Clamp(key, value)].y,
            SettingKey.Quality => QualityLabel((int)Clamp(key, value)),
            SettingKey.FrameLimit => FrameRates[(int)Clamp(key, value)] < 0 ? "Unlimited" : FrameRates[(int)Clamp(key, value)] + " FPS",
            SettingKey.MasterVolume or SettingKey.MusicVolume or SettingKey.UiVolume or SettingKey.ReticleScale or SettingKey.SettingsTextScale or SettingKey.CameraShake => Mathf.RoundToInt(value * 100) + "%",
            SettingKey.MouseSensitivity or SettingKey.ControllerSensitivity => value.ToString("0.00") + "x",
            _ => value > .5f ? "ON" : "OFF"
        };
        public static bool VideoChanged(SettingsSnapshot a, SettingsSnapshot b) => a[SettingKey.DisplayMode] != b[SettingKey.DisplayMode] || a.Width != b.Width || a.Height != b.Height;
        private static string QualityLabel(int index) => QualitySettings.names[index] switch { "Mobile" => "Performance", "PC" => "High", var name => name };
        public static bool Equal(SettingsSnapshot a, SettingsSnapshot b)
        {
            for (int i = 0; i < (int)SettingKey.Count; i++) if (!Mathf.Approximately(a.Values[i], b.Values[i])) return false;
            return a.Width == b.Width && a.Height == b.Height;
        }
        public static void Preview(SettingsSnapshot data, bool video = false)
        {
            EnsureLoaded();
            s_current = data.Copy(); ApplyGlobals(video); Changed?.Invoke();
        }
        public static void Commit(SettingsSnapshot data)
        {
            Preview(data, true); s_saved = s_current.Copy();
            for (int i = 0; i < (int)SettingKey.Count; i++) PlayerPrefs.SetFloat(Key((SettingKey)i), data.Values[i]);
            PlayerPrefs.SetInt("CouchGuys.Settings.Width", data.Width); PlayerPrefs.SetInt("CouchGuys.Settings.Height", data.Height);
            PlayerPrefs.SetFloat("MainMenu.MasterVolume", data[SettingKey.MasterVolume]);
            PlayerPrefs.SetInt("MainMenu.ReducedMotion", data[SettingKey.ReducedMotion] > .5f ? 1 : 0); PlayerPrefs.Save();
        }
        public static void Restore() => Preview(Saved, true);
        private static void FocusChanged(bool _) => ApplyAudio();
        private static void ApplyAudio() => AudioListener.volume = !Application.isFocused && Enabled(SettingKey.MuteUnfocused) ? 0 : Get(SettingKey.MasterVolume);
        private static void ApplyGlobals(bool video)
        {
            ApplyAudio();
            if (!video) return;
            int quality = (int)Get(SettingKey.Quality); if (quality != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(quality, true);
            QualitySettings.vSyncCount = Enabled(SettingKey.VSync) ? 1 : 0;
            Application.targetFrameRate = FrameRates[(int)Get(SettingKey.FrameLimit)];
            // Batch renders must retain their render targets and never switch the desktop display.
            if (Application.isBatchMode) return;
            var mode = Get(SettingKey.DisplayMode) < .5f ? FullScreenMode.Windowed : Get(SettingKey.DisplayMode) < 1.5f ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
            if (Screen.width != Current.Width || Screen.height != Current.Height || Screen.fullScreenMode != mode)
                Screen.SetResolution(Mathf.Max(640, Current.Width), Mathf.Max(480, Current.Height), mode);
        }
        public static Vector2 AdjustLook(Vector2 value, bool pad)
        {
            float gain = Get(pad ? SettingKey.ControllerSensitivity : SettingKey.MouseSensitivity);
            if (Enabled(SettingKey.InvertY)) value.y = -value.y;
            return value * gain;
        }
    }
}
