using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoElectry.Unity.Levels
{
    internal sealed class WorkshopRecorder
    {
        internal const float FrameSide = 76f;
        internal const float FrameBottom = 57f;
        internal const float FrameTop = 51f;
        internal static string EvidenceRoot => Path.Combine(UnityEngine.Application.persistentDataPath, "RegistroM01");

        private static readonly Color Phosphor = new Color32(236,239,213,255);
        private static readonly int Camcorder = Shader.PropertyToID("_Camcorder");
        private readonly RectTransform overlay;
        private readonly Text clock, signalGuide, channel, evidenceGuide;
        private readonly Camera view;
        private readonly UniversalAdditionalCameraData cameraData;
        private readonly Material filter;
        private readonly CorridorSignalGlitch.SignalPass pass;
        private readonly string folder;
        private readonly HashSet<string> identified = new(StringComparer.Ordinal);
        private float recordedSeconds;
        private int shots, lastRecordedFrame = -1;
        private bool capturing;
        private bool? cinematicVisibility;
        internal (string Folder, float Recorded, int Shots) State => (folder,recordedSeconds,shots);
        internal (TimeSpan Duration, int EvidenceCount, int IdentifiedCount) Stats => (Duration,shots,identified.Count);
        private TimeSpan Duration => TimeSpan.FromSeconds(recordedSeconds);

        internal WorkshopRecorder(Transform parent, Camera view, (string Folder, float Recorded, int Shots)? previous = null)
        {
            this.view = view;
            recordedSeconds = previous?.Recorded ?? 0f;
            folder = previous?.Folder ?? Path.Combine(EvidenceRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            shots = previous?.Shots ?? 0;
            if (previous.HasValue)
                foreach (WorkshopEvidence photo in WorkshopEvidence.Read(folder))
                    if (photo.Subject != null) identified.Add(photo.Subject);
            overlay = MaintenanceUi.CanvasFor(parent, "Monitor de la cámara de casco", 17);
            Shader shader = Resources.Load<Shader>("WorkshopUi/Camcorder");
            if (shader != null && view != null)
            {
                cameraData = view.GetUniversalAdditionalCameraData();
                filter = CoreUtils.CreateEngineMaterial(shader);
                pass = new CorridorSignalGlitch.SignalPass(filter, "Cámara de casco");
                RenderPipelineManager.beginCameraRendering += ApplyFilter;
            }

            for (int x=0; x<2; x++)
            for (int y=0; y<2; y++)
            {
                Vector2 anchor = new(x,y);
                float edge = x == 0 ? FrameSide : -FrameSide;
                float line = y == 0 ? FrameBottom : -FrameTop;
                Stroke(anchor,edge-(x==1?76:0),line,76,2);
                Stroke(anchor,edge,line-(y==1?40:0),2,40);
            }
            Stroke(Vector2.up,FrameSide+25,-FrameTop-30,10,10,new Color32(214,79,57,255));
            Label("Grabación","REC",Vector2.up,FrameSide+48,-FrameTop-46,65,40,27,TextAnchor.MiddleLeft,true);
            clock = Label("Contador","00:00:00",Vector2.up,FrameSide+113,-FrameTop-46,154,40,27,TextAnchor.MiddleLeft);
            signalGuide = Label("Ajustar señal","[B]  Ajustar señal",Vector2.up,
                FrameSide+24,-FrameTop-79,285,30,22,TextAnchor.MiddleLeft);
            channel = Label("Canal","[C]  Canal de mantenimiento",Vector2.right,-FrameSide-532,FrameBottom+57,
                503,42,26,TextAnchor.MiddleRight);
            evidenceGuide = Label("Evidencia","[K]  Guardar evidencia",Vector2.right,-FrameSide-532,FrameBottom+17,
                503,42,28,TextAnchor.MiddleRight,true);
            if (!previous.HasValue) Record("Cámara de casco conectada");
        }

        internal void SetCinematicRecording(bool visible)
        {
            cinematicVisibility = visible;
            overlay.gameObject.SetActive(visible);
            ShowGuides(false,false);
        }

        internal void Tick(bool visible, bool radio)
        {
            visible = cinematicVisibility ?? visible;
            overlay.gameObject.SetActive(visible);
            if (!visible) return;
            if (lastRecordedFrame != Time.frameCount)
            {
                recordedSeconds += Time.unscaledDeltaTime;
                lastRecordedFrame = Time.frameCount;
            }
            int seconds = Mathf.FloorToInt(recordedSeconds);
            if (seconds != lastSecond) { lastSecond = seconds; clock.text = Stamp(); }
            ShowGuides(!cinematicVisibility.HasValue,radio);
        }

        private void ShowGuides(bool visible, bool radio)
        {
            signalGuide.gameObject.SetActive(visible);
            channel.gameObject.SetActive(visible && radio);
            evidenceGuide.gameObject.SetActive(visible);
        }

        private int lastSecond = -1;

        private void ApplyFilter(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view) return;
            bool animated = !MaintenanceUi.ReducedMotion;
            filter.SetVector(Camcorder,new Vector4(WorkshopCameraSettings.Static / 100f,
                WorkshopCameraSettings.Interference / 100f * (animated ? 1f : .25f),animated ? 1f : 0f,0f));
            cameraData.scriptableRenderer.EnqueuePass(pass);
        }

        internal bool Record(string entry)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder,"turno.log"),$"{Stamp()}  {entry}{Environment.NewLine}");
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal IEnumerator TakeEvidence(Func<bool> ready, Func<string> identify, Action<bool,string> finish)
        {
            if (capturing) yield break;
            capturing = true;
            yield return new WaitForEndOfFrame();
            if (view == null || !ready())
            {
                capturing = false;
                yield break;
            }
            string subject = identify?.Invoke();
            string name = $"Evidencia-{shots+1:000}.png";
            bool saved = SaveFrame(name,ref subject);
            capturing = false;
            if (saved)
            {
                shots++;
                if (WorkshopEvidence.IsKnown(subject)) identified.Add(subject);
                Record("Fotograma guardado · " + name + (subject == null ? "" : " · " + WorkshopEvidence.DisplayName(subject)));
            }
            finish(saved,saved ? subject : null);
        }

        private bool SaveFrame(string name,ref string subject)
        {
            Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (texture == null) return false;
            try
            {
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder,name);
                byte[] png = texture.EncodeToPNG();
                if (png == null || png.Length == 0) return false;
                File.WriteAllBytes(file,png);
                if (!WorkshopEvidence.TryWriteDetails(file,subject,view.gameObject.scene.name,Stamp())) subject = null;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally { Object.Destroy(texture); }
        }

        internal void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= ApplyFilter;
            CoreUtils.Destroy(filter);
            if (overlay != null) Object.Destroy(overlay.gameObject);
        }

        private void Stroke(Vector2 anchor, float x, float y, float width, float height, Color? tint = null)
        {
            var image = MaintenanceUi.Tint(MaintenanceUi.Rect(overlay,"Marca óptica",anchor,x,y,width,height),tint ?? Phosphor);
            MaintenanceUi.ShadowText(image,1);
        }

        private Text Label(string name, string text, Vector2 anchor, float x, float y,float w,float h,int size,TextAnchor alignment,bool bold = false)
        {
            Text label = IntroductionDrivingCall.Label(overlay,name,Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                x,y,w,h,size,Phosphor);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.supportRichText = true;
            label.text = MaintenanceUi.FormatKeyHints(text);
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            MaintenanceUi.ShadowText(label);
            return label;
        }

        private string Stamp()
        {
            TimeSpan elapsed = Duration;
            return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }
    }

    internal static class WorkshopCameraSettings
    {
        internal const int DefaultStatic = 24;
        internal const int DefaultInterference = 18;
        private const string StaticKey = "EcoElectry.Workshop.CameraStatic";
        private const string InterferenceKey = "EcoElectry.Workshop.CameraInterference";

        internal static int Static { get; private set; } = Mathf.Clamp(PlayerPrefs.GetInt(StaticKey,DefaultStatic),0,100);
        internal static int Interference { get; private set; } = Mathf.Clamp(PlayerPrefs.GetInt(InterferenceKey,DefaultInterference),0,100);

        internal static void Set(int noise, int interference)
        {
            Static = noise;
            Interference = interference;
            PlayerPrefs.SetInt(StaticKey,noise);
            PlayerPrefs.SetInt(InterferenceKey,interference);
        }
    }
}
