using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Bootstrap
{
    internal sealed class WorkshopBroadcast
    {
        private readonly RawImage interference;
        private readonly Material signal;
        private readonly AudioSource music;
        private readonly AudioSource room;
        private readonly Light lamp;
        private readonly Color originalLampColor;
        private readonly (Light Source, float Intensity)[] lights;
        private readonly Color originalAmbient;
        private readonly Transform[] figures;
        private readonly Transform traces;
        private readonly Camera camera;
        private Transform figure;
        private int lastFigure = -1;
        private int lastPosition = -1;
        private Vector3 figureOrigin;
        private static readonly Vector3[] Positions =
        {
            new(2.10f, .01f, 3.15f),
            new(2.93f, -.03f, 3.38f),
            new(3.17f, .11f, 3.72f)
        };
        private readonly Transform[] crowns;
        private Graphic[] graphics;
        private Color[] colors;
        private bool distorted;
        private const float MusicVolume = .42f;

        internal WorkshopBroadcast(Transform owner, RectTransform canvas, GameObject oldShadow, Light lamp, AudioSource room)
        {
            this.room = room;
            this.lamp = lamp;
            originalAmbient = RenderSettings.ambientLight;
            if (lamp != null) originalLampColor = lamp.color;
            var clip = Resources.Load<AudioClip>("WorkshopUi/ElevatorBossaNova");
            if (clip != null)
            {
                music = owner.gameObject.AddComponent<AudioSource>();
                music.clip = clip;
                music.loop = true;
                music.playOnAwake = false;
                music.volume = MusicVolume * Mathf.Clamp01(GamePreferences.Read(GamePreferences.Music, 1f));
                music.Play();
            }

            var shader = Resources.Load<Shader>("WorkshopUi/Interferencia");
            if (shader != null)
            {
                signal = new Material(shader);
                interference = MaintenanceUi.Fill(canvas, "Interferencia de TV").gameObject.AddComponent<RawImage>();
                interference.material = signal;
                interference.raycastTarget = false;
                interference.gameObject.SetActive(false);
            }

            Transform yard = oldShadow != null ? oldShadow.transform.parent.Find("Patio 3D") : null;
            if (oldShadow != null) oldShadow.SetActive(false);
            Transform figuresRoot = yard != null ? yard.Find("Figuras de señal") : null;
            figures = ChildrenOf(figuresRoot);
            Transform wind = yard != null ? yard.Find("Copas con viento") : null;
            crowns = ChildrenOf(wind);

            Transform set = lamp != null ? lamp.transform.root : null;
            camera = set != null ? set.GetComponentInChildren<Camera>() : null;
            traces = set != null ? set.Find("Huellas de interferencia") : null;
            var found = set != null ? set.GetComponentsInChildren<Light>() : System.Array.Empty<Light>();
            lights = new (Light, float)[found.Length];
            for (int i = 0; i < lights.Length; i++) lights[i] = (found[i], found[i].intensity);
        }

        internal void SetPage(RectTransform page)
        {
            Apply(false, 0, false);
            graphics = page.GetComponentsInChildren<Graphic>(true);
            colors = new Color[graphics.Length];
            for (int i = 0; i < graphics.Length; i++) colors[i] = graphics[i].color;
        }

        internal void Apply(bool active, float time, bool glimpse)
        {
            bool reduced = MaintenanceUi.ReducedMotion;
            if (active != distorted)
            {
                distorted = active;
                if (active) ChooseApparition();
                if (traces != null) traces.gameObject.SetActive(active);
                if (interference != null)
                {
                    interference.gameObject.SetActive(active);
                    if (active) interference.transform.SetAsLastSibling();
                }
                foreach (var light in lights)
                    light.Source.intensity = light.Intensity * (active ? (light.Source == lamp ? .62f : .31f) : 1f);
                RenderSettings.ambientLight = active ? new Color(.14f, .075f, .062f) : originalAmbient;
                if (lamp != null) lamp.color = active ? new Color(1f, .64f, .47f) : originalLampColor;
                if (music != null) music.pitch = active ? .76f : 1f;
                if (graphics != null)
                    for (int i = 0; i < graphics.Length; i++)
                        if (graphics[i] != null)
                            graphics[i].color = active ? InterferenceColor(graphics[i], colors[i]) : colors[i];
            }

            if (music != null)
                music.volume = MusicVolume * Mathf.Clamp01(GamePreferences.Read(GamePreferences.Music, 1f)) * (active ? .43f : 1f);
            if (room != null)
                room.volume = active ? .0275f : .11f;

            bool showFigure = active && glimpse;
            if (figure != null)
            {
                if (figure.gameObject.activeSelf != showFigure) figure.gameObject.SetActive(showFigure);
                if (showFigure && !reduced)
                    figure.localPosition = figureOrigin + Vector3.right * (.033f * Mathf.Sin(time * 13f));
            }

            for (int i = 0; i < crowns.Length; i++)
                crowns[i].localRotation = reduced ? Quaternion.identity : Quaternion.Euler(0f, 0f, Mathf.Sin(time * .89f + i * 1.4f) * 3.6f);

            if (!active || signal == null) return;
            signal.SetFloat("_Phase", reduced ? .67f : time);
            signal.SetFloat("_Strength", reduced ? .57f : 1f);
        }

        private void ChooseApparition()
        {
            if (figures.Length == 0) return;
            lastFigure = (lastFigure + 1) % figures.Length;
            lastPosition = lastPosition < 0 ? Random.Range(0, Positions.Length) :
                (lastPosition + Random.Range(1, Positions.Length)) % Positions.Length;
            figure = figures[lastFigure];
            figureOrigin = Positions[lastPosition];
            figure.localPosition = figureOrigin;
            if (camera != null)
            {
                Vector3 away = Vector3.ProjectOnPlane(figure.position - camera.transform.position, Vector3.up);
                figure.rotation = Quaternion.LookRotation(away);
            }
        }

        private static Transform[] ChildrenOf(Transform group)
        {
            var children = new Transform[group != null ? group.childCount : 0];
            for (int i = 0; i < children.Length; i++) children[i] = group.GetChild(i);
            return children;
        }

        private static Color InterferenceColor(Graphic graphic, Color original)
        {
            Color accent = graphic is TMPro.TMP_Text
                ? new Color(.97f, .64f, .55f)
                : new Color(.41f, .067f, .054f);
            accent.a = original.a;
            return accent;
        }

        internal void Dispose()
        {
            if (signal != null) Object.Destroy(signal);
        }
    }
}
