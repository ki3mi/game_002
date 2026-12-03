using System;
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
        private readonly Text clock, channel;
        private readonly Camera view;
        private readonly UniversalAdditionalCameraData cameraData;
        private readonly Material filter;
        private readonly CorridorSignalGlitch.SignalPass pass;
        private readonly string folder;
        private readonly float startedAt;
        private int shots;
        internal (string Folder, float Started, int Shots) State => (folder,startedAt,shots);

        internal WorkshopRecorder(Transform parent, Camera view, (string Folder, float Started, int Shots)? previous = null)
        {
            this.view = view;
            startedAt = previous?.Started ?? Time.unscaledTime;
            folder = previous?.Folder ?? Path.Combine(EvidenceRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            shots = previous?.Shots ?? 0;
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
            Label("Ajustar señal","[B]  Ajustar señal",Vector2.up,FrameSide+24,-FrameTop-79,285,30,22,TextAnchor.MiddleLeft);
            channel = Label("Canal","[C]  Canal de mantenimiento",Vector2.right,-FrameSide-532,FrameBottom+57,
                503,42,26,TextAnchor.MiddleRight);
            Label("Evidencia","[K]  Guardar evidencia",Vector2.right,-FrameSide-532,FrameBottom+17,
                503,42,28,TextAnchor.MiddleRight,true);
            if (!previous.HasValue) Record("Cámara de casco conectada");
        }

        internal void Tick(bool visible, bool radio)
        {
            overlay.gameObject.SetActive(visible);
            if (!visible) return;
            int seconds = Mathf.FloorToInt(Time.unscaledTime-startedAt);
            if (seconds != lastSecond) { lastSecond = seconds; clock.text = Stamp(); }
            channel.gameObject.SetActive(radio);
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

        internal bool TakeEvidence()
        {
            string name = $"Evidencia-{shots+1:000}.png";
            if (!Record("Fotograma guardado · " + name)) return false;
            shots++;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,name));
            return true;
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
            label.text = text;
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            MaintenanceUi.ShadowText(label);
            return label;
        }

        private string Stamp() => TimeSpan.FromSeconds(Math.Max(0, Time.unscaledTime-startedAt)).ToString(@"hh\:mm\:ss");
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
