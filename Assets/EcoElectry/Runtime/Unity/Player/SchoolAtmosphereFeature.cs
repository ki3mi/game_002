using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace EcoElectry.Unity.Rendering
{
    public sealed class SchoolAtmosphereFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader atmosphere;
        [SerializeField] private Texture2D blueNoise;
        private static readonly Dictionary<Camera, Light> Lamps = new();
        private Material material;
        private AtmospherePass pass;
        private readonly NearbyLighting nearby = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLamps() => Lamps.Clear();
        internal static void Bind(Camera view, Light lamp) => Lamps[view] = lamp;
        internal static void Unbind(Camera view, Light lamp)
        {
            if (view != null && Lamps.TryGetValue(view, out var bound) && bound == lamp) Lamps.Remove(view);
        }

        public override void Create()
        {
            RenderPipelineManager.endCameraRendering -= nearby.RestoreGrading;
            RenderPipelineManager.endCameraRendering += nearby.RestoreGrading;
            nearby.Release();
            CoreUtils.Destroy(material);
            material = atmosphere && atmosphere.isSupported ? CoreUtils.CreateEngineMaterial(atmosphere) : null;
            if (material != null) material.SetTexture("_EcoNoise", blueNoise);
            pass = new AtmospherePass(material);
        }

        protected override void Dispose(bool disposing)
        {
            RenderPipelineManager.endCameraRendering -= nearby.RestoreGrading;
            nearby.Release();
            CoreUtils.Destroy(material);
        }

        public override void OnCameraPreCull(ScriptableRenderer renderer, in CameraData cameraData)
        {
            if (!UnityEngine.Application.isPlaying || cameraData.cameraType != CameraType.Game ||
                cameraData.renderType != CameraRenderType.Base) return;
            var camera = cameraData.camera;
            if (!Lamps.TryGetValue(camera, out var lamp) && !camera.CompareTag("MainCamera")) return;
            if (!material || GamePreferences.Lighting == 0)
            {
                nearby.Release();
                return;
            }
            nearby.Update(camera, lamp, GamePreferences.Lighting == 2 &&
                UniversalRenderPipeline.asset.supportsAdditionalLightShadows);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var data = renderingData.cameraData;
            var camera = data.camera;
            if (!material || GamePreferences.Lighting == 0 || camera.cameraType != CameraType.Game ||
                data.renderType != CameraRenderType.Base || camera.orthographic ||
                (camera.targetTexture && !Lamps.ContainsKey(camera) && !camera.CompareTag("MainCamera"))) return;
            if (data.postProcessEnabled) nearby.ApplyGrading(camera);
            // Request depth on the portable renderer only when its distance haze can use it.
            if (!UniversalRenderPipeline.asset.supportsCameraDepthTexture && !RenderSettings.fog &&
                !UniversalRenderPipeline.asset.supportsAdditionalLightShadows) return;
            renderer.EnqueuePass(pass);
        }

        private sealed class AtmospherePass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly MaterialPropertyBlock props = new();
            public AtmospherePass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 2;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            private struct Cone
            {
                public Vector4 origin, axis, color;
                public float inner;
                public int index;
            }

            private sealed class Draw
            {
                public Material material;
                public MaterialPropertyBlock props;
                public Cone cone;
                public Vector4 settings, texel, flare, flareColor;
                public Color fog;
                public TextureHandle volume, opaque;
                public int samples, particles;
                public bool haze;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (!resources.cameraDepthTexture.IsValid()) return;
                var cameraData = frame.Get<UniversalCameraData>();
                Camera camera = cameraData.camera;
                var optics = VolumeManager.instance.stack.GetComponent<SchoolAtmosphere>();
                if (optics == null || !optics.active) return;
                int quality = GamePreferences.Lighting;
                var settings = new Vector4(optics.scattering.value, optics.airborneDust.value,
                    optics.glare.value, RenderSettings.fog ? optics.distanceHaze.value : 0f);
                var lights = frame.Get<UniversalLightData>();
                Lamps.TryGetValue(camera, out var lamp);
                var cone = new Cone {index = -1};
                Vector4 flare = default, flareColor = default;
                float bestCone = 0f, bestFlare = 0f;
                var position = camera.transform.position;
                int packedIndex = -1;
                for (int i = 0; i < lights.visibleLights.Length; i++)
                {
                    if (i == lights.mainLightIndex) continue;
                    if (++packedIndex >= lights.additionalLightsCount) break;
                    var visible = lights.visibleLights[i];
                    if (visible.lightType != LightType.Spot && visible.lightType != LightType.Point) continue;
                    Vector3 origin = visible.localToWorldMatrix.GetColumn(3);
                    float distanceSq = (position - origin).sqrMagnitude;
                    if (distanceSq > 32f * 32f) continue;
                    var light = visible.light;
                    if (!light || light.intensity <= 0f) continue;
                    var color = visible.finalColor;
                    float strength = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                    if (strength < .01f) continue;
                    if (visible.lightType == LightType.Spot && light.shadows != LightShadows.None &&
                        light.shadowStrength > 0f && distanceSq < (light.range + 8f) * (light.range + 8f))
                    {
                        float rank = light == lamp ? float.MaxValue : strength / (4f + distanceSq);
                        if (rank > bestCone)
                        {
                            bestCone = rank;
                            Vector3 axis = light.transform.forward;
                            cone.origin = new Vector4(origin.x, origin.y, origin.z, Mathf.Min(24f, light.range));
                            cone.axis = new Vector4(axis.x, axis.y, axis.z, Mathf.Cos(light.spotAngle * .5f * Mathf.Deg2Rad));
                            cone.inner = Mathf.Cos(light.innerSpotAngle * .5f * Mathf.Deg2Rad);
                            cone.color = (Vector4)(visible.finalColor * (Mathf.Min(1f, 14f / Mathf.Max(.001f, strength))));
                            cone.index = packedIndex;
                        }
                    }
                    if (quality < 2 || light == lamp || settings.z <= 0f || distanceSq < .36f || strength < .8f) continue;
                    Vector3 view = camera.WorldToViewportPoint(origin);
                    if (view.z < .2f || view.x < .02f || view.x > .98f || view.y < .02f || view.y > .98f) continue;
                    float score = strength / (3f + distanceSq) *
                        Mathf.Clamp01(1f - 1.2f * Vector2.Distance(new Vector2(view.x, view.y), new Vector2(.5f,.5f)));
                    if (score <= bestFlare) continue;
                    bestFlare = score;
                    flare = new Vector4(view.x, view.y, view.z, Mathf.Min(.9f, score * 2f));
                    flareColor = (Vector4)(visible.finalColor / Mathf.Max(.001f, strength));
                }

                bool useBeam = cone.index >= 0 && settings.x > 0f && resources.additionalShadowsTexture.IsValid();
                bool useFlare = bestFlare > 0f && resources.cameraOpaqueTexture.IsValid();
                if (!useBeam && !useFlare && settings.w <= 0f) return;
                TextureHandle volume = TextureHandle.nullHandle;
                Vector4 texel = default;
                if (useBeam)
                {
                    var desc = cameraData.cameraTargetDescriptor;
                    int divisor = quality == 2 ? 2 : 4;
                    int width = Mathf.Max(1,(desc.width + divisor - 1) / divisor);
                    int height = Mathf.Max(1,(desc.height + divisor - 1) / divisor);
                    texel = new Vector4(1f / width, 1f / height, width, height);
                    volume = graph.CreateTexture(new TextureDesc(width, height) {
                        name = "Eco · luz en suspensión", colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                        clearBuffer = false, filterMode = FilterMode.Point
                    });
                    using var builder = graph.AddRasterRenderPass<Draw>("Eco · dispersión del haz", out var draw);
                    draw.material = material;
                    draw.props = props;
                    draw.cone = cone;
                    draw.settings = settings;
                    draw.samples = quality == 2 ? 8 : 4;
                    builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseTexture(resources.additionalShadowsTexture);
                    builder.SetRenderAttachment(volume, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (Draw d, RasterGraphContext ctx) => {
                        SetProperties(d);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity,d.material,0,MeshTopology.Triangles,3,1,d.props);
                    });
                }
                using var composition = graph.AddRasterRenderPass<Draw>("Eco · atmósfera y óptica", out var composite);
                composite.material = material;
                composite.props = props;
                composite.cone = cone;
                composite.settings = settings;
                composite.texel = texel;
                composite.flare = useFlare ? flare : Vector4.zero;
                composite.flareColor = flareColor;
                composite.fog = RenderSettings.fogColor.linear;
                composite.volume = volume;
                composite.opaque = useFlare ? resources.cameraOpaqueTexture : TextureHandle.nullHandle;
                composite.haze = settings.w > 0f;
                composite.particles = useBeam && settings.y > 0 ? (quality == 2 ? 48 : 16) : 0;
                composition.UseTexture(resources.cameraDepthTexture);
                if (useBeam) composition.UseTexture(volume);
                if (composite.particles > 0) composition.UseTexture(resources.additionalShadowsTexture);
                if (useFlare) composition.UseTexture(resources.cameraOpaqueTexture);
                composition.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                composition.SetRenderFunc(static (Draw d, RasterGraphContext ctx) => {
                    SetProperties(d);
                    d.props.SetColor("_EcoFogColor",d.fog);
                    d.props.SetVector("_EcoTexel",d.texel);
                    if (d.volume.IsValid()) d.props.SetTexture("_EcoVolume",d.volume);
                    if (d.volume.IsValid() || d.haze)
                        ctx.cmd.DrawProcedural(Matrix4x4.identity,d.material,1,MeshTopology.Triangles,3,1,d.props);
                    if (d.particles > 0)
                        ctx.cmd.DrawProcedural(Matrix4x4.identity,d.material,2,MeshTopology.Triangles,d.particles*6,1,d.props);
                    if (d.opaque.IsValid())
                    {
                        d.props.SetTexture("_EcoOpaque",d.opaque);
                        d.props.SetVector("_EcoFlare",d.flare);
                        d.props.SetVector("_EcoFlareColor",d.flareColor);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity,d.material,3,MeshTopology.Triangles,6,1,d.props);
                    }
                });
            }

            private static void SetProperties(Draw draw)
            {
                var block = draw.props;
                block.Clear();
                block.SetVector("_EcoOrigin", draw.cone.origin);
                block.SetVector("_EcoAxis", draw.cone.axis);
                block.SetVector("_EcoLight", draw.cone.color);
                block.SetVector("_EcoSettings", draw.settings);
                block.SetVector("_EcoSampling", new Vector4(draw.cone.index,draw.cone.inner,draw.samples,0));
            }
        }
    }
}
