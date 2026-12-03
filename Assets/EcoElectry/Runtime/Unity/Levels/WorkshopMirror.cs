using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EcoElectry.Unity.Levels
{
    public sealed class WorkshopMirror : MonoBehaviour
    {
        [SerializeField] private Renderer glass;
        private Camera reflection;
        private RenderTexture picture;
        private Material silver;
        private HorrorCorridorExplorer explorer;
        private float nextFrame;

        internal void Follow(Camera view, HorrorCorridorExplorer walker)
        {
            explorer = walker;
            if (view == null)
            {
                if (reflection != null) reflection.enabled = false;
                return;
            }
            Vector3 offset = view.transform.position - transform.position;
            Vector3 normal = transform.forward;
            bool visible = offset.sqrMagnitude < 22f && Vector3.Dot(offset, normal) > .14f &&
                Vector3.Dot(view.transform.forward, -offset.normalized) > .61f;
            if (!visible)
            {
                if (reflection != null) reflection.enabled = false;
                nextFrame = 0f;
                return;
            }
            if (reflection == null) CreateCamera(view);
            reflection.enabled = Time.unscaledTime >= nextFrame;
            if (!reflection.enabled) return;
            nextFrame = Time.unscaledTime + 1f / 24f;
            Vector3 eye = view.transform.position - 2f * Vector3.Dot(offset, normal) * normal;
            reflection.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(transform.position - eye, transform.up));
            reflection.ResetProjectionMatrix();
            Matrix4x4 matrix = reflection.worldToCameraMatrix;
            Vector3 planePoint = matrix.MultiplyPoint(transform.position + normal * .01f);
            Vector3 planeNormal = matrix.MultiplyVector(normal).normalized;
            reflection.projectionMatrix = reflection.CalculateObliqueMatrix(
                new Vector4(planeNormal.x, planeNormal.y, planeNormal.z, -Vector3.Dot(planePoint, planeNormal)));
        }

        private void CreateCamera(Camera view)
        {
            picture = new RenderTexture(320, 668, 16) { name = "Reflejo M-01", filterMode = FilterMode.Bilinear };
            var cameraObject = new GameObject("Reflejo del espejo");
            cameraObject.transform.SetParent(transform, false);
            reflection = cameraObject.AddComponent<Camera>();
            reflection.CopyFrom(view);
            reflection.targetTexture = picture;
            reflection.cameraType = CameraType.Reflection;
            reflection.depth = view.depth - 2f;
            reflection.cullingMask = view.cullingMask;
            reflection.aspect = (float)picture.width / picture.height;
            reflection.farClipPlane = 11f;
            reflection.fieldOfView = 48f;
            reflection.allowHDR = false;
            reflection.allowMSAA = false;
            var settings = reflection.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            settings.requiresColorOption = CameraOverrideOption.Off;
            settings.requiresDepthOption = CameraOverrideOption.Off;
            silver = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            silver.SetTexture("_BaseMap", picture);
            silver.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            silver.SetTextureOffset("_BaseMap", Vector2.right);
            glass.sharedMaterial = silver;
            RenderPipelineManager.beginCameraRendering += BeforeRender;
            RenderPipelineManager.endCameraRendering += AfterRender;
        }

        private void BeforeRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera != reflection || !explorer) return;
            glass.forceRenderingOff = true;
            explorer.PresentMirrorBody(true);
        }

        private void AfterRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera != reflection || !explorer) return;
            glass.forceRenderingOff = false;
            explorer.PresentMirrorBody(false);
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            RenderPipelineManager.endCameraRendering -= AfterRender;
            if (picture != null) { picture.Release(); Destroy(picture); }
            if (silver != null) Destroy(silver);
        }
    }
}
