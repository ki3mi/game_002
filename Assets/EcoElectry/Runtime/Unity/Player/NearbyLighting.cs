using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Rendering
{
    // Only the two closest eligible fixtures borrow a shadow slot. Authored shadow casters
    // (including the sun, the moon and the flashlight) keep their own settings.
    internal sealed class NearbyLighting
    {
        private Camera owner;
        private Light[] lights;
        private Light first, second;
        private float nextSample, ambient, adaptation;
        private int sceneCount;
        private Bloom bloom;
        private ColorAdjustments grade;
        private float originalBloom, originalExposure;
        private Camera gradedCamera;

        internal void Update(Camera camera, Light lamp, bool shadows)
        {
            if (owner != camera || sceneCount != SceneManager.sceneCount)
            {
                Release();
                owner = camera;
                sceneCount = SceneManager.sceneCount;
                lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            }
            if (Time.unscaledTime >= nextSample)
            {
                nextSample = Time.unscaledTime + .2f;
                Sample(camera.transform.position, lamp, shadows);
            }
            float target = 1f - Mathf.Clamp01(ambient);
            float speed = target > adaptation ? .65f : 3f;
            adaptation = Mathf.Lerp(adaptation, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * speed));
        }

        private void Sample(Vector3 eye, Light lamp, bool shadows)
        {
            Light nearest = null, runnerUp = null;
            float best = float.MaxValue, next = float.MaxValue;
            ambient = 0f;
            foreach (var light in lights)
            {
                if (!light || !light.isActiveAndEnabled || light == lamp || light.intensity <= 0f) continue;
                if (light.type != LightType.Spot && light.type != LightType.Point) continue;
                Vector3 delta = eye - light.transform.position;
                float distanceSq = delta.sqrMagnitude;
                float rangeSq = light.range * light.range;
                if (distanceSq > rangeSq || distanceSq > 100f) continue;
                bool spot = light.type == LightType.Spot;
                if (spot && Vector3.Dot(light.transform.forward, delta.normalized) <
                    Mathf.Cos(.5f * light.spotAngle * Mathf.Deg2Rad)) continue;
                bool borrowed = light == first || light == second;
                bool eligible = shadows && spot && light.spotAngle <= 145f && (borrowed || light.shadows == LightShadows.None);
                if (!eligible && ambient >= 1f) continue;
                // Avoid borrowing for a lamp on the other side of a wall. Stop short of its housing.
                float distance = Mathf.Sqrt(distanceSq);
                if (distance > .35f && Physics.Raycast(eye, -delta / distance, distance - .25f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                ambient += light.intensity * (1f - distanceSq / rangeSq) / (.8f + distanceSq);
                if (!eligible) continue;
                float score = distanceSq * (borrowed ? .75f : 1f);
                if (score < best)
                {
                    next = best;
                    runnerUp = nearest;
                    best = score;
                    nearest = light;
                }
                else if (score < next)
                {
                    next = score;
                    runnerUp = light;
                }
            }
            SetShadows(nearest, runnerUp);
        }

        private void SetShadows(Light a, Light b)
        {
            if (first && first != a && first != b && first.shadows == LightShadows.Soft) first.shadows = LightShadows.None;
            if (second && second != a && second != b && second.shadows == LightShadows.Soft) second.shadows = LightShadows.None;
            first = a;
            second = b;
            if (a && a.shadows == LightShadows.None) a.shadows = LightShadows.Soft;
            if (b && b.shadows == LightShadows.None) b.shadows = LightShadows.Soft;
        }

        internal void ApplyGrading(Camera camera)
        {
            if (camera != owner) return;
            var stack = VolumeManager.instance.stack;
            var optics = stack.GetComponent<SchoolAtmosphere>();
            if (optics == null || !optics.active) return;
            gradedCamera = camera;
            bloom = stack.GetComponent<Bloom>();
            grade = stack.GetComponent<ColorAdjustments>();
            originalBloom = bloom.intensity.value;
            originalExposure = grade.postExposure.value;
            if (originalBloom > 0f) bloom.intensity.value += optics.bloomBoost.value;
            // Respect authored exposure changes during reveals, fades and scares.
            if (Mathf.Abs(originalExposure) < .001f && RenderSettings.fog)
                grade.postExposure.value = adaptation * optics.adaptationEV.value;
        }

        internal void RestoreGrading(ScriptableRenderContext context, Camera camera)
        {
            if (gradedCamera != camera) return;
            if (bloom) bloom.intensity.value = originalBloom;
            if (grade) grade.postExposure.value = originalExposure;
            gradedCamera = null;
        }

        internal void Release()
        {
            SetShadows(null, null);
            owner = null;
            lights = null;
            nextSample = adaptation = 0f;
        }
    }
}
