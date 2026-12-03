using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    internal sealed class IntroductionDrivingCall
    {
        private const int ParkingClip = 5;
        private const float AutoAnswerDelay = 6f;

        private const float ApproachCueDistance = 680f;
        private const float FragmentPause = 1f;
        private static readonly Color32 Amber = MaintenanceUi.Brass;
        private static readonly Color32 Paper = MaintenanceUi.Paper;
        private static readonly string[][] Captions =
        {
            new[]
            {
                "¿Me escuchas? Bien. Te llamo para confirmar que vas rumbo al colegio.",
                "El viaje es largo, así que aprovecho para explicarte el trabajo antes de que llegues."
            },
            new[]
            {
                "Es un colegio rural grande, bastante lejos de la ciudad. No hay talleres ni proveedores cerca.",
                "Si algo falla, tendrás que resolverlo allí mismo con las herramientas y repuestos que encuentres."
            },
            new[]
            {
                "Por eso te quedarás en el recinto durante todo el contrato. Ya deben tenerte preparado un cuarto.",
                "Organiza tus cosas para pasar allí las semanas de trabajo. No cuentes con volver a la ciudad cada noche."
            },
            new[]
            {
                "Harás el mantenimiento de noche. Durante el día las clases siguen sin interrupción y no podemos meternos en medio.",
                "Cuando empieza el toque de queda, los estudiantes se quedan dentro y tienes vía libre para revisar las instalaciones y hacer tus tareas."
            },
            new[]
            {
                "Una cosa más. La gente de la zona cuenta que pasan cosas raras alrededor del colegio.",
                "No sé cuánto creerles, pero si oyes algo fuera, mantente alerta y avisa antes de salir a investigar.",
                "Ya casi llegas. Busca la entrada iluminada junto a la caseta."
            },
            new[]
            {
                "Bien, ya llegaste. Puedes bajar de la camioneta.",
                "¿Ves la caseta iluminada junto a la entrada? Ve para allá. El guardia te está esperando."
            },
            new[]
            {
                "Dile al guardia que vienes por el trabajo de mantenimiento. Él te indicará cómo llegar a la sala.",
                "Te dejé una cinta con las instrucciones para el primer turno. Hablamos luego."
            }
        };

        private readonly AudioClip[] clips;
        private readonly GameObject receiver;
        private readonly AudioSource voice;
        private readonly AudioSource ringer;
        private readonly AudioClip ringTone;
        private readonly AudioClip hangupTone;
        private readonly IntroductionWaypoint waypoint;
        private readonly RectTransform panel;
        private readonly RectTransform guide;
        private readonly Text caption;
        private readonly TMPro.TextMeshProUGUI contact;
        private readonly RectTransform answer;
        private readonly Texture2D readability;
        private readonly CanvasGroup panelFade;
        private readonly CanvasGroup guideFade;
        private float panelOpenedAt;
        private float guideOpenedAt;
        private bool ringing;
        private float autoAnswerAt;
        private bool answered;
        private int next;
        private int playing = -1;
        private bool approachQueued;
        private float nextFragmentAt;
        private bool closed;
        private float closeTime;
        internal IntroductionWaypoint Waypoint => waypoint;
        internal bool IsSpeaking => voice.isPlaying;

        internal bool TryYieldToGuard()
        {
            if (answered && (!closed || Time.time < closeTime)) return false;
            if (ringing) Stop();
            return true;
        }

        internal void ShowGuardLine(string line) => ShowSceneLine("Vigilante Mauricio", line);

        internal void ShowSceneLine(string speaker, string line)
        {
            contact.text = speaker;
            caption.text = line;
            caption.gameObject.SetActive(true);
            answer.gameObject.SetActive(false);
            RevealPanel();
        }

        internal void HideGuardLine() { if (panel != null) panel.gameObject.SetActive(false); }
        internal void HideSceneLine(string speaker)
        {
            if (contact != null && contact.text == speaker) HideGuardLine();
        }

        internal IntroductionDrivingCall(Transform parent, AudioClip[] clips)
        {
            this.clips = clips;
            receiver = new GameObject("Interfaz de conducción", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(receiver, parent.gameObject.scene);
            var canvas = receiver.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = receiver.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var channel = new GameObject("Canal telefónico");
            channel.transform.SetParent(receiver.transform, false);
            voice = channel.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            channel.AddComponent<AudioHighPassFilter>().cutoffFrequency = 300f;
            channel.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3400f;
            channel.AddComponent<AudioDistortionFilter>().distortionLevel = 0.10f;
            ringer = receiver.AddComponent<AudioSource>();
            ringer.playOnAwake = false;
            ringer.loop = true;
            ringer.volume = 0.55f;
            ringTone = CreateRingTone();
            hangupTone = CreateHangupTone();
            ringer.clip = ringTone;

            var bottom = new Vector2(.5f, 0f);
            readability = MaintenanceUi.Readability();
            panel = MaintenanceUi.Rect(receiver.transform, "Conversación", Vector2.zero, 0, 0, 0, 268);
            panel.anchorMax = Vector2.right;
            panelFade = panel.gameObject.AddComponent<CanvasGroup>();
            MaintenanceUi.ImageArt(MaintenanceUi.Fill(panel, "Contraste de subtítulos"), readability, Color.white);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var column = MaintenanceUi.Rect(panel, "Columna de lectura", bottom, -505, 29, 1010, 178);
            contact = MaintenanceUi.Display(MaintenanceUi.Rect(column, "Hablante", Vector2.zero, 0, 98, 1010, 50), "Guille", 39, Amber);
            contact.alignment = TMPro.TextAlignmentOptions.Center;
            caption = Label(column, "Subtítulo", font, 0, 8, 1010, 88, 30, Paper);
            caption.alignment = TextAnchor.UpperCenter;
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 25;
            caption.resizeTextMaxSize = 30;
            MaintenanceUi.ShadowText(caption);
            answer = MaintenanceUi.Rect(column, "Responder", bottom, -122, 43, 244, 45);
            Keycap(answer, font, "E", 0, 1);
            Label(answer, "Acción", font, 61, 1, 179, 44, 29, Paper).text = "Responder";
            panel.gameObject.SetActive(false);

            guide = MaintenanceUi.Rect(receiver.transform, "Guía de conducción", Vector2.zero, 0, 0, 0, 193);
            guide.anchorMax = Vector2.right;
            guideFade = guide.gameObject.AddComponent<CanvasGroup>();
            MaintenanceUi.ImageArt(MaintenanceUi.Fill(guide, "Contraste de teclas"), readability, Color.white);
            var keys = MaintenanceUi.Rect(guide, "Controles", bottom, -324, 56, 648, 52);
            Keycap(keys, font, "W", 0, 4);
            Label(keys, "Acelerar", font, 56, 4, 123, 40, 25, Paper).text = "Acelerar";
            Keycap(keys, font, "S", 199, 4);
            Label(keys, "Frenar", font, 254, 4, 178, 40, 25, Paper).text = "Frenar / atrás";
            Keycap(keys, font, "A", 447, 4);
            Keycap(keys, font, "D", 499, 4);
            Label(keys, "Girar", font, 554, 4, 94, 40, 25, Paper).text = "Girar";
            guide.gameObject.SetActive(false);
            waypoint = new IntroductionWaypoint((RectTransform)receiver.transform, font);
        }

        internal void ShowGuide(bool visible)
        {
            if (guide == null) return;
            if (visible)
            {
                guideOpenedAt = Time.unscaledTime;
                guideFade.alpha = MaintenanceUi.ReducedMotion ? 1f : 0f;
            }
            guide.gameObject.SetActive(visible);
        }

        internal void Animate()
        {
            float now = Time.unscaledTime;
            if (panel.gameObject.activeSelf) panelFade.alpha = FadeIn(now - panelOpenedAt);
            if (guide.gameObject.activeSelf) guideFade.alpha = FadeIn(now - guideOpenedAt);
        }

        private static float FadeIn(float elapsed) =>
            MaintenanceUi.ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, elapsed / .18f);

        private void RevealPanel()
        {
            if (panel.gameObject.activeSelf) return;
            panelOpenedAt = Time.unscaledTime;
            panelFade.alpha = FadeIn(0);
            panel.gameObject.SetActive(true);
        }

        internal void Ring()
        {
            if (clips == null || clips.Length != Captions.Length || clips[0] == null || answered || ringing) return;
            ringing = true;
            autoAnswerAt = Time.time + AutoAnswerDelay;
            contact.text = "Llama Guille";
            RevealPanel();
            caption.gameObject.SetActive(false);
            answer.gameObject.SetActive(true);
            ringer.Play();
        }

        internal void Tick(float roadRemaining, bool canAnswer, bool arriving, bool parked, bool walking)
        {
            approachQueued |= arriving || roadRemaining <= ApproachCueDistance;
            if (closed)
            {
                if (Time.time >= closeTime && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            if (ringing)
            {
                if (!canAnswer) return;
                bool answeredManually = Keyboard.current?.eKey.wasPressedThisFrame == true;
                if (!answeredManually && Time.time < autoAnswerAt) return;
                ringing = false;
                answered = true;
                ringer.Stop();
                contact.text = "Guille";
                caption.gameObject.SetActive(true);
                answer.gameObject.SetActive(false);
            }

            if (!answered) return;
            if (playing >= 0)
            {
                if (voice.isPlaying)
                {
                    PaintCaption((float)voice.timeSamples / voice.clip.samples);
                    return;
                }

                bool ended = playing == Captions.Length - 1;
                playing = -1;
                nextFragmentAt = Time.time + FragmentPause;
                if (ended)
                {
                    closed = true;
                    closeTime = Time.time + 1.15f;
                    contact.text = "Fin de la llamada";
                    caption.gameObject.SetActive(false);
                    ringer.PlayOneShot(hangupTone);
                    return;
                }
                caption.gameObject.SetActive(false);
            }

            if (next >= clips.Length || Time.time < nextFragmentAt) return;
            bool waitingForApproach = next == ParkingClip - 1 && !approachQueued;
            bool waitingForParking = next >= ParkingClip && (!parked || (next > ParkingClip && !walking));
            if (waitingForApproach || waitingForParking)
            {
                panel.gameObject.SetActive(false);
                return;
            }

            int index = next++;
            if (clips[index] == null) return;
            playing = index;
            voice.clip = clips[index];
            caption.gameObject.SetActive(true);
            PaintCaption(0f);
            RevealPanel();
            voice.Play();
        }

        internal void Stop()
        {
            if (ringer != null) ringer.Stop();
            ringing = false;
            if (voice != null) voice.Stop();
            if (panel != null) panel.gameObject.SetActive(false);
            playing = -1;
        }

        internal void Dispose()
        {
            Object.Destroy(ringTone);
            Object.Destroy(hangupTone);
            Object.Destroy(readability);
            Object.Destroy(receiver);
        }

        private static AudioClip CreateHangupTone()
        {
            const int rate = 24000;
            var samples = new float[rate / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float pulse = time < 0.20f ? time : time - 0.20f;
                if (pulse >= 0.12f) continue;
                float envelope = Mathf.Clamp01(Mathf.Min(pulse, 0.12f - pulse) / 0.014f);
                float frequency = time < 0.20f ? 510f : 360f;
                samples[i] = envelope * 0.32f * Mathf.Sin(2f * Mathf.PI * frequency * pulse);
            }
            AudioClip clip = AudioClip.Create("Fin de llamada", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateRingTone()
        {
            const int rate = 24000;
            const float pulse = 0.22f;
            var samples = new float[rate * 3];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float phase = time < 0.34f ? time : time - 0.34f;
                if (phase >= pulse) continue;
                float envelope = Mathf.Clamp01(Mathf.Min(phase, pulse - phase) / 0.018f);
                samples[i] = envelope * 0.25f * (Mathf.Sin(2f * Mathf.PI * 660f * time) +
                    0.4f * Mathf.Sin(2f * Mathf.PI * 880f * time));
            }
            AudioClip clip = AudioClip.Create("Timbre de cabina", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void Keycap(Transform parent, Font font, string key, float x, float y)
        {
            Text glyph = Label(parent, "Tecla " + key, font, x, y, 44, 40, 26, Amber);
            glyph.text = $"[{key}]";
            glyph.fontStyle = FontStyle.Bold;
            glyph.alignment = TextAnchor.MiddleCenter;
            MaintenanceUi.ShadowText(glyph);
        }

        private void PaintCaption(float progress)
        {
            string[] pages = Captions[playing];
            int totalLength = 0;
            foreach (string page in pages) totalLength += page.Length;

            float position = progress * totalLength;
            foreach (string page in pages)
            {
                if (position <= page.Length)
                {
                    if (caption.text != page) caption.text = page;
                    return;
                }
                position -= page.Length;
            }
        }

        internal static RectTransform Plate(Transform parent, string name, float x, float y, float width, float height, Color tint)
        {
            RectTransform rect = Place(parent, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = tint;
            image.raycastTarget = false;
            return rect;
        }

        internal static Text Label(Transform parent, string name, Font font, float x, float y, float width, float height,
            int size, Color tint)
        {
            var label = Place(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = tint;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
    }
}
