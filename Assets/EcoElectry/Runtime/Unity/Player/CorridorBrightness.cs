using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Levels;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Player
{
    internal sealed class CorridorBrightness
    {
        private const string DefaultBrightnessPreferenceKey = "EcoElectry.Corridor.Brightness";
        private const string DefaultGrainPreferenceKey = "EcoElectry.Corridor.FilmGrain";
        private const int DefaultLevel = 100;
        private const int MinLevel = 1;
        private const int MaxLevel = 220;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private readonly Camera view;
        private readonly IntroductionSkyCycle skyCycle;
        private readonly string brightnessPreferenceKey;
        private readonly string grainPreferenceKey;
        private readonly Color ambient;
        private readonly Color fog;
        private readonly Color background;
        private readonly float reflections;
        private readonly List<(Light Source, float Intensity)> lights = new();
        private readonly List<(Renderer Surface, int Slot, Vector4 Color)> emissions = new();
        private readonly MaterialPropertyBlock properties = new();
        private readonly FilmGrain grain;
        private readonly CorridorSignalGlitch cameraSignal;
        private readonly int defaultGrainLevel;
        private int level;
        private int grainLevel;
        private bool changed;

        internal bool IsOpen { get; private set; }
        internal bool WorkshopCamera { get; set; }

        internal CorridorBrightness(Camera view, Light flashlight, string brightnessPreferenceKey, string grainPreferenceKey)
        {
            this.view = view;
            skyCycle = view.transform.root.GetComponentInChildren<IntroductionSkyCycle>(true);
            this.brightnessPreferenceKey = string.IsNullOrEmpty(brightnessPreferenceKey)
                ? DefaultBrightnessPreferenceKey
                : brightnessPreferenceKey;
            this.grainPreferenceKey = string.IsNullOrEmpty(grainPreferenceKey) ? DefaultGrainPreferenceKey : grainPreferenceKey;
            cameraSignal = view.GetComponent<CorridorSignalGlitch>();
            ambient = RenderSettings.ambientLight;
            fog = RenderSettings.fogColor;
            background = view.backgroundColor;
            reflections = RenderSettings.reflectionIntensity;

            foreach (GameObject root in view.gameObject.scene.GetRootGameObjects())
            {
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light != flashlight && (skyCycle == null || !skyCycle.ControlsLight(light)))
                        lights.Add((light, light.intensity));
                }

                foreach (Renderer surface in root.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = surface.sharedMaterials;
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        Material material = materials[slot];
                        if (material != null && material.HasProperty(EmissionColor) && material.IsKeywordEnabled("_EMISSION"))
                            emissions.Add((surface, slot, material.GetVector(EmissionColor)));
                    }
                }
            }

            level = Mathf.Clamp(PlayerPrefs.GetInt(this.brightnessPreferenceKey, DefaultLevel), MinLevel, MaxLevel);
            Apply();

            var volume = view.GetComponentInChildren<Volume>();
            if (volume != null && volume.profile.TryGet<FilmGrain>(out grain))
            {
                defaultGrainLevel = Mathf.RoundToInt(grain.intensity.value * 100f);
                int savedSceneLevel = PlayerPrefs.GetInt(this.grainPreferenceKey, defaultGrainLevel);
                int preference = Mathf.Clamp(GamePreferences.Read(GamePreferences.Grain, 0), 0, 5);
                grainLevel = preference == 0 ? Mathf.Clamp(savedSceneLevel, 0, 100) : (preference - 1) * 25;
                ApplyGrain();
            }
        }

        internal void Open() => IsOpen = true;

        internal void Close()
        {
            IsOpen = false;
            if (!changed) return;
            PlayerPrefs.SetInt(brightnessPreferenceKey, level);
            if (grain != null) PlayerPrefs.SetInt(grainPreferenceKey, grainLevel);
            PlayerPrefs.Save();
            changed = false;
        }

        private static GUIStyle imageTitle;
        private static GUIStyle sliderLabel;
        private static GUIStyle sliderValue;
        private static GUIStyle sliderThumb;
        private static Texture2D imageBackdrop;

        internal void Draw(string closeKey)
        {
            float width = WorkshopCamera ? 420f : 360f;
            float height = (grain != null ? 226f : 162f) + (WorkshopCamera ? 126f : 0f);
            float scale = Mathf.Min(Mathf.Clamp(Screen.height / 640f, 0.85f, 1.6f),
                Screen.width / (width + 24f), Screen.height / (height + 48f));
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float x = (Screen.width / scale - width) * 0.5f;
            float y = Screen.height / scale - height - 24f;
            if (imageBackdrop == null) imageBackdrop = Bootstrap.MaintenanceUi.Readability();
            float backdropHeight = 2.2f * height;
            GUI.DrawTexture(new Rect(0, Screen.height / scale - backdropHeight, Screen.width / scale, backdropHeight),
                imageBackdrop);
            imageTitle ??= new GUIStyle(GUI.skin.label) { font = Bootstrap.MaintenanceUi.PrintFont,
                fontSize = 38, alignment = TextAnchor.MiddleLeft };
            imageTitle.normal.textColor = Bootstrap.MaintenanceUi.Paper;
            if (WorkshopCamera)
            {
                MaintenanceUi.Paint(new Rect(x,y,width,height),new Color32(21,27,36,156));
                MaintenanceUi.Paint(new Rect(x,y,1f,height),new Color32(190,197,207,62));
                MaintenanceUi.Paint(new Rect(x+16,y+44,39,2),MaintenanceUi.Brass);
            }
            GUI.Label(new Rect(x + 14f, y, width - 28f, 45f), WorkshopCamera ? "Señal de cámara" : "Imagen", imageTitle);

            int next = DrawSlider(x + 16f, y + 50f, width - 32f, "Brillo del entorno", level, MinLevel, MaxLevel);
            int nextGrain = grain != null
                ? DrawSlider(x + 16f, y + 113f, width - 32f, "Grano de la cámara", grainLevel, 0, 100)
                : grainLevel;
            int noise = WorkshopCameraSettings.Static;
            int interference = WorkshopCameraSettings.Interference;
            if (WorkshopCamera)
            {
                float signalY = y + (grain != null ? 176f : 113f);
                noise = DrawSlider(x+16,signalY,width-32,"Estática de la señal",noise,0,100);
                interference = DrawSlider(x+16,signalY+63,width-32,"Interferencia de cinta",interference,0,100);
            }
            GUI.Label(new Rect(x + 16f, y + height - 37f, 165f, 22f), $"{closeKey}  Cerrar");
            if (GUI.Button(new Rect(x + width - 132f, y + height - 40f, 116f, 28f), "Restablecer",
                Bootstrap.MaintenanceUi.ButtonStyle))
            {
                next = DefaultLevel;
                nextGrain = defaultGrainLevel;
                noise = WorkshopCameraSettings.DefaultStatic;
                interference = WorkshopCameraSettings.DefaultInterference;
            }
            GUI.matrix = matrix;

            if (WorkshopCamera && (noise != WorkshopCameraSettings.Static || interference != WorkshopCameraSettings.Interference))
            {
                WorkshopCameraSettings.Set(noise,interference);
                changed = true;
            }
            if (next == level && nextGrain == grainLevel) return;
            changed = true;
            if (next != level)
            {
                level = next;
                Apply();
            }
            if (grain != null && nextGrain != grainLevel)
            {
                grainLevel = nextGrain;
                ApplyGrain();
            }
        }

        private static int DrawSlider(float x, float y, float width, string label, int value, int min, int max)
        {
            sliderLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
            sliderValue ??= new GUIStyle(sliderLabel) { alignment = TextAnchor.MiddleRight };
            sliderLabel.normal.textColor = MaintenanceUi.Paper;
            sliderValue.normal.textColor = MaintenanceUi.Brass;
            GUI.Label(new Rect(x, y, 225f, 24f), label, sliderLabel);
            GUI.Label(new Rect(x + width - 62f, y, 62f, 24f), $"{value} %", sliderValue);
            sliderThumb ??= new GUIStyle(GUIStyle.none) { fixedWidth = 12f, fixedHeight = 20f };
            float marker = x + 6f + (width - 12f) * Mathf.InverseLerp(min, max, value);
            for (int i = 0; i <= 10; i++)
            {
                float tick = x + 6f + (width - 12f) * i / 10f;
                Bootstrap.MaintenanceUi.Paint(new Rect(tick, y + 28f, 1f, 11f), Bootstrap.MaintenanceUi.Muted);
            }
            Bootstrap.MaintenanceUi.Paint(new Rect(marker - 1f, y + 24f, 3f, 21f), Bootstrap.MaintenanceUi.Brass);
            return Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x, y + 22f, width, 25f), value, min, max,
                GUIStyle.none, sliderThumb));
        }

        private void ApplyGrain()
        {
            float intensity = grainLevel / 100f;
            grain.intensity.Override(intensity);
            if (cameraSignal != null)
            {
                float boost = Mathf.InverseLerp(0.65f, 1f, intensity);
                cameraSignal.GrainInterference = boost * boost;
            }
        }

        private void Apply() => ApplyEnvironment(level / 100f);

        internal void RestoreEnvironment() => ApplyEnvironment(1f);

        private void ApplyEnvironment(float multiplier)
        {
            if (view.gameObject.scene == SceneManager.GetActiveScene())
            {
                // Both introduction cameras adjust the current phase instead of restoring a captured light level.
                if (skyCycle != null) skyCycle.SetEnvironmentBrightness(multiplier);
                else
                {
                    RenderSettings.ambientLight = ScaleColor(ambient, multiplier);
                    RenderSettings.fogColor = ScaleColor(fog, multiplier);
                    RenderSettings.reflectionIntensity = Mathf.Clamp01(reflections * multiplier);
                }
            }
            view.backgroundColor = ScaleColor(background, multiplier);

            foreach (var light in lights)
            {
                if (light.Source != null) light.Source.intensity = light.Intensity * multiplier;
            }

            foreach (var emission in emissions)
            {
                if (emission.Surface == null) continue;
                emission.Surface.GetPropertyBlock(properties, emission.Slot);
                Vector4 color = emission.Color * multiplier;
                color.w = emission.Color.w;
                properties.SetVector(EmissionColor, color);
                emission.Surface.SetPropertyBlock(properties, emission.Slot);
            }
        }

        private static Color ScaleColor(Color source, float multiplier)
        {
            Color scaled = source.linear * multiplier;
            scaled.a = source.a;
            return scaled.gamma;
        }
    }
}
