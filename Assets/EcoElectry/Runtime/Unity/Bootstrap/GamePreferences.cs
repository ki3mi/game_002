using UnityEngine;

namespace EcoElectry.Unity.Bootstrap
{
    internal static class GamePreferences
    {
        private const string Prefix = "EcoElectry.UI.";
        internal const string Master = "Volume";
        internal const string Music = "MusicVolume";
        internal const string Window = "WindowMode";
        internal const string FrameRate = "FrameRate";
        internal const string AtmosphereQuality = "LightingQuality";
        internal static int DefaultLighting => !SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("intel") &&
            SystemInfo.graphicsMemorySize >= 4096 && !UnityEngine.Application.isMobilePlatform ? 2 : 1;
        private static int lighting = -1;
        internal static int Lighting
        {
            get
            {
                if (lighting < 0) lighting = Mathf.Clamp(Read(AtmosphereQuality, DefaultLighting), 0, 2);
                return lighting;
            }
        }
        internal const string Grain = "FilmGrain";
        internal const string Movement = "ReducedMotion";
        internal const string Anomalies = "Atmosphere";
        internal const string Guidance = "TutorialGuidance";
        internal const string Sprint = "ToggleSprint";
        internal const string Mouse = "MouseSensitivity";
        internal const string Controller = "ControllerSensitivity";
        internal const string Invert = "InvertLook";

        private static readonly FullScreenMode[] WindowModes = { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        private static readonly int[] FrameRates = { -1, 30, 60, 120, -1 };
        internal static int Read(string key, int fallback) => PlayerPrefs.GetInt(Prefix + key, fallback);
        internal static float Read(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);

        internal static void Write(string key, int value)
        {
            PlayerPrefs.SetInt(Prefix + key, value);
            PlayerPrefs.Save();
            if (key == AtmosphereQuality) lighting = Mathf.Clamp(value, 0, 2);
            if (key == Window || key == FrameRate) ApplyGraphics();
        }

        internal static void Write(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, value);
            PlayerPrefs.Save();
            if (key == Master) AudioListener.volume = Mathf.Clamp01(value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            lighting = -1;
            AudioListener.volume = Mathf.Clamp01(Read(Master, 1f));
            ApplyGraphics();
        }

        private static void ApplyGraphics()
        {
            int window = Read(Window, -1);
            if (window >= 0 && window < WindowModes.Length) Screen.fullScreenMode = WindowModes[window];
            int rate = Mathf.Clamp(Read(FrameRate, 0), 0, FrameRates.Length - 1);
            QualitySettings.vSyncCount = rate == 0 ? 1 : 0;
            UnityEngine.Application.targetFrameRate = FrameRates[rate];
        }
    }
}
