using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace EcoElectry.Unity.Player
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class CorridorSignalGlitch : MonoBehaviour
    {
        [SerializeField] private Shader signalShader;
        [Tooltip("Horizontal displacement as a fraction of the picture width.")]
        [SerializeField, Range(0f, 0.015f)] private float displacement = 0.0045f;
        [SerializeField, Min(0.1f)] private float minimumInterval = 3f;
        [SerializeField, Min(0.1f)] private float maximumInterval = 6f;
        [SerializeField, Range(0.05f, 0.4f)] private float pulseDuration = 0.17f;
        [SerializeField, Range(0f, 0.8f)] private float flickerDepth = 0.55f;
        [SerializeField] private Vector2 flickerInterval = new Vector2(3f, 7f);

        private static readonly int Signal = Shader.PropertyToID("_Signal");
        private static readonly int Grain = Shader.PropertyToID("_GrainInterference");
        private static readonly int Scare = Shader.PropertyToID("_ScareInterference");
        private static readonly int Specks = Shader.PropertyToID("_DarkSpecks");
        private static readonly int Snow = Shader.PropertyToID("_TelevisionSnow");
        private static readonly int SnowBlend = Shader.PropertyToID("_TelevisionSnowBlend");
        private static readonly int PowerOff = Shader.PropertyToID("_TelevisionPowerOff");
        private Camera targetCamera;
        private UniversalAdditionalCameraData cameraData;
        private Material material;
        private SignalPass pass;
        private System.Random sequence;
        private CorridorFlicker flicker;
        private float nextPulse;
        private float bandCenter;
        private float direction;

        internal float GrainInterference { get; set; }
        internal float ScareInterference { get; set; }
        internal float DarkSpecks { get; set; }
        internal float TrackingLoss { get; set; }
        internal float TelevisionSnow { get; set; }
        internal float TelevisionSnowBlend { get; set; } = 1f;
        internal float TelevisionPowerOff { get; set; }

        internal void ConfigureExternal(Shader shader)
        {
            enabled = false;
            signalShader = shader;
            displacement = flickerDepth = 0f;
            enabled = shader != null;
        }

        private void OnEnable()
        {
            if (signalShader == null) return;
            targetCamera = GetComponent<Camera>();
            cameraData = targetCamera.GetUniversalAdditionalCameraData();
            material = CoreUtils.CreateEngineMaterial(signalShader);
            pass = new SignalPass(material);
            sequence = new System.Random(421);
            flicker = new CorridorFlicker(flickerInterval, Time.time);
            SchedulePulse(Time.time, 1.4f);
            RenderPipelineManager.beginCameraRendering += RenderSignal;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= RenderSignal;
            CoreUtils.Destroy(material);
        }

        private void SchedulePulse(float now, float delay)
        {
            nextPulse = now + delay;
            bandCenter = Mathf.Lerp(0.12f, 0.88f, (float)sequence.NextDouble());
            direction = sequence.Next(2) == 0 ? -1f : 1f;
        }

        private void RenderSignal(ScriptableRenderContext context, Camera camera)
        {
            if (camera != targetCamera) return;
            float now = Time.time;
            Vector3 glitch = GlitchAt(now);
            if (TrackingLoss > 0f)
            {
                float tear = Mathf.Repeat(now * 7.8f,.8f) + .1f;
                float offset = Mathf.Sin(now * 47f) < 0f ? -.015f : .015f;
                glitch = new Vector3(tear,offset * TrackingLoss,0f);
            }
            float dimming = flickerDepth * flicker.Sample(now);
            if (glitch.y == 0f && dimming == 0f && GrainInterference == 0f &&
                ScareInterference == 0f && TelevisionSnow == 0f && TelevisionPowerOff == 0f) return;

            if (ScareInterference > 0f) dimming *= .25f;
            material.SetVector(Signal, new Vector4(glitch.x, glitch.y, glitch.z, dimming));
            float grain = ScareInterference > 0f && TrackingLoss == 0f
                ? Mathf.Min(GrainInterference,.22f) : GrainInterference;
            material.SetFloat(Grain, grain);
            material.SetFloat(Scare, ScareInterference);
            material.SetFloat(Specks, DarkSpecks);
            material.SetFloat(Snow, TelevisionSnow);
            material.SetFloat(SnowBlend, TelevisionSnowBlend);
            material.SetFloat(PowerOff, TelevisionPowerOff);
            cameraData.scriptableRenderer.EnqueuePass(pass);
        }

        private Vector3 GlitchAt(float now)
        {
            if (displacement <= 0f) return Vector3.zero;
            float elapsed = now - nextPulse;
            if (elapsed < 0f) return Vector3.zero;
            if (elapsed >= pulseDuration)
            {
                float interval = Mathf.Lerp(minimumInterval, Mathf.Max(minimumInterval, maximumInterval),
                    (float)sequence.NextDouble());
                SchedulePulse(now, interval);
                return Vector3.zero;
            }

            return new Vector3(bandCenter, direction * displacement, elapsed / pulseDuration);
        }

        internal sealed class SignalPass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly string label;

            public SignalPass(Material material, string label = "Corridor signal")
            {
                this.material = material;
                this.label = label;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = graph.GetTextureDesc(source);
                desc.name = label;
                desc.clearBuffer = false;
                TextureHandle output = graph.CreateTexture(desc);
                var blit = new RenderGraphUtils.BlitMaterialParameters(source, output, material, 0);
                graph.AddBlitPass(blit, passName: desc.name);
                resources.cameraColor = output;
            }
        }
    }
}
