using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoElectry.Unity.Levels
{
    internal sealed class IntroductionRain
    {
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private readonly Material material;
        private readonly ParticleSystem nearRain;
        private readonly ParticleSystem distantRain;
        private readonly Rigidbody cabinShield;
        private readonly Transform truck;
        private readonly GameObject audioRoot;
        private readonly AudioSource[] rainAudio;
        private readonly AudioLowPassFilter[] rainFilters;
        private readonly List<Renderer> asphalt = new();
        private readonly MaterialPropertyBlock roadProperties = new();
        private float intensity;
        private float wetness = -1f;
        private float shelter;
        private bool soundStarted;

        internal IntroductionRain(Transform owner, Transform truck, AudioClip[] clips)
        {
            this.truck = truck;
            if (clips != null && clips.Length == 5)
            {
                audioRoot = new GameObject("Ambiente de lluvia");
                audioRoot.transform.SetParent(owner, false);
                rainAudio = new AudioSource[clips.Length];
                rainFilters = new AudioLowPassFilter[clips.Length];
                for (int i = 0; i < clips.Length; i++)
                {
                    var layer = new GameObject(clips[i] != null ? clips[i].name : "Pista de lluvia");
                    layer.transform.SetParent(audioRoot.transform, false);
                    var source = layer.AddComponent<AudioSource>();
                    source.clip = clips[i];
                    source.loop = true;
                    source.playOnAwake = false;
                    source.volume = 0f;
                    rainAudio[i] = source;
                    rainFilters[i] = layer.AddComponent<AudioLowPassFilter>();
                }
            }

            var shader = Resources.Load<Shader>("IntroductionRain");
            if (shader == null || !shader.isSupported) return;
            material = new Material(shader) { name = "Gotas de carretera" };
            nearRain = CreateEmitter(owner, "Lluvia cercana", new Vector3(12f, 2f, 27f), 480,
                new ParticleSystem.MinMaxCurve(.017f, .032f), .50f, .48f);
            distantRain = CreateEmitter(owner, "Cortina de lluvia", new Vector3(38f, 3f, 52f), 950,
                new ParticleSystem.MinMaxCurve(.024f, .047f), .36f, .16f);
            cabinShield = CreateCabinShield(owner, truck);

            foreach (var renderer in owner.root.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == "Main_Asphalt" || renderer.name == "Access_Asphalt")
                    asphalt.Add(renderer);
        }

        internal static float IntensityAt(float progress) =>
            .28f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, .60f, progress)) +
            .31f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, .76f, progress)) +
            .41f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, .91f, progress));

        internal void Tick(Transform anchor, float progress, bool insideCabin, bool walking)
        {
            bool underRoof = walking && Physics.Raycast(anchor.position, Vector3.up, 20f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float target = IntensityAt(progress);
            MixAudio(target, underRoof ? 1f : insideCabin ? .70f : 0f);
            if (material == null) return;

            if (MaintenanceUi.ReducedMotion) target *= .7f;
            intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime * .55f);
            if (cabinShield != null)
            {
                cabinShield.position = truck.position;
                cabinShield.rotation = truck.rotation;
            }
            Vector3 horizontal = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
            if (horizontal.sqrMagnitude < .001f) horizontal = Vector3.ProjectOnPlane(anchor.up, Vector3.up);
            horizontal.Normalize();
            Quaternion rotation = Quaternion.LookRotation(horizontal);
            Vector3 overhead = anchor.position + Vector3.up * 8f;
            UpdateEmitter(nearRain, overhead + horizontal * 9f, rotation, underRoof ? 0f : intensity * 340f);
            UpdateEmitter(distantRain, overhead + horizontal * 29f, rotation, intensity * 690f);

            if (Mathf.Abs(wetness - intensity) < .035f) return;
            wetness = intensity;
            foreach (Renderer road in asphalt)
            {
                road.GetPropertyBlock(roadProperties);
                roadProperties.SetFloat(Smoothness, Mathf.Lerp(.12f, .54f, wetness));
                road.SetPropertyBlock(roadProperties);
            }
        }

        private void MixAudio(float rain, float cover)
        {
            if (rainAudio == null) return;
            if (rain <= .006f && !soundStarted) return;
            if (!soundStarted)
            {
                soundStarted = true;
                foreach (AudioSource source in rainAudio)
                    if (source.clip != null) source.Play();
            }

            shelter = Mathf.MoveTowards(shelter, cover, Time.deltaTime * 2.2f);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .27f, rain));
            float medium = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.24f, .59f, rain));
            float heavy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 1f, rain));
            float transmission = Mathf.Lerp(1f, .31f, shelter);
            float cutoff = Mathf.Lerp(20000f, 1100f, shelter);
            for (int i = 0; i < rainAudio.Length; i++)
            {
                float layer = i switch
                {
                    0 => open * (1f - medium * .90f) * .94f,
                    1 => open * (1f - medium * .92f) * .85f,
                    2 => medium * (1f - heavy * .86f) * .94f,
                    3 => medium * (1f - heavy * .90f) * .79f,
                    _ => heavy * .39f
                };
                var source = rainAudio[i];
                source.volume = Mathf.MoveTowards(source.volume, layer * transmission, Time.deltaTime * .95f);
                rainFilters[i].cutoffFrequency = cutoff;
            }
        }

        private static Rigidbody CreateCabinShield(Transform owner, Transform truck)
        {
            var proxy = new GameObject("Protección de lluvia de la cabina");
            proxy.transform.SetParent(owner, false);
            // The particle collision mask includes Ignore Raycast, but gameplay queries normally do not.
            proxy.layer = 2;
            proxy.transform.SetPositionAndRotation(truck.position, truck.rotation);
            var body = proxy.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            foreach (MeshFilter filter in truck.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name != "Windshield Front" && filter.name != "Windshield Rear") continue;
                var glass = new GameObject(filter.name) { layer = proxy.layer };
                glass.transform.SetParent(proxy.transform, false);
                glass.transform.localPosition = truck.InverseTransformPoint(filter.transform.position);
                glass.transform.localRotation = Quaternion.Inverse(truck.rotation) * filter.transform.rotation;
                glass.transform.localScale = filter.transform.lossyScale;
                var pane = glass.AddComponent<MeshCollider>();
                pane.convex = true;
                pane.sharedMesh = filter.sharedMesh;
                pane.excludeLayers = ~0;
            }
            return body;
        }

        private ParticleSystem CreateEmitter(Transform owner, string label, Vector3 box, int limit,
            ParticleSystem.MinMaxCurve width, float opacity, float splashChance)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(owner, false);
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.12f);
            main.startSpeed = 0f;
            main.startSize = width;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.60f, .70f, .83f, opacity * .58f), new Color(.76f, .83f, .91f, opacity));
            main.maxParticles = limit;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-2.7f, -1.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(-13f, -10.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(.55f, 1.1f);
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 5.0f;
            renderer.velocityScale = .024f;
            renderer.cameraVelocityScale = .12f;
            renderer.maxParticleSize = .045f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.enableDynamicColliders = true;
            collision.collidesWith = ~(1 << 5 | 1 << 30);
            collision.radiusScale = .35f;
            collision.dampen = .56f;
            collision.bounce = .20f;
            collision.lifetimeLoss = .89f;
            var subEmitters = particles.subEmitters;
            subEmitters.enabled = true;
            subEmitters.AddSubEmitter(CreateSplash(emitter.transform), ParticleSystemSubEmitterType.Collision,
                ParticleSystemSubEmitterProperties.InheritNothing, splashChance);
            return particles;
        }

        private ParticleSystem CreateSplash(Transform parent)
        {
            var splashObject = new GameObject("Rebotes de gotas");
            splashObject.transform.SetParent(parent, false);
            var particles = splashObject.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.09f, .17f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .044f);
            main.gravityModifier = .34f;
            main.startColor = new Color(.72f, .80f, .91f, .42f);
            main.maxParticles = 180;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 59f;
            shape.radius = .035f;
            splashObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 4) });
            var renderer = splashObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        private static void UpdateEmitter(ParticleSystem particles, Vector3 center, Quaternion rotation, float rate)
        {
            particles.transform.SetPositionAndRotation(center, rotation);
            var emission = particles.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !particles.isPlaying) particles.Play();
            else if (rate <= 0f && particles.isEmitting)
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        internal void Dispose()
        {
            if (audioRoot != null) Object.Destroy(audioRoot);
            if (material != null) Object.Destroy(material);
        }
    }
}
