using UnityEngine;

namespace EcoElectry.Unity
{
    public sealed class GameplayAudio : ScriptableObject
    {
        private static GameplayAudio shared;
        internal static GameplayAudio Shared => shared != null ? shared : shared = Resources.Load<GameplayAudio>("GameplayAudio");

        [SerializeField] internal AudioClip fluorescentHum;
        [SerializeField] internal AudioClip schoolHall;
        [SerializeField] internal AudioClip door;
        [SerializeField] internal AudioClip cableConnect;
        [SerializeField] internal AudioClip panelVerify;
        [SerializeField] internal AudioClip partInstall;
        [SerializeField] internal AudioClip partPickup;
        [SerializeField] internal AudioClip concreteStep;
        [SerializeField] internal AudioClip grassStep;
        [SerializeField] internal AudioClip vhsInsert;
        [SerializeField] internal AudioClip maleSprintBreath, femaleSprintBreath;

        public static void PlayDoor(Transform doorAnchor) => Play(doorAnchor, Shared?.door, .65f, 8f);

        public static void PlayBoardSwitch(Transform anchor, AudioClip blackout = null)
        {
            Play(anchor,Shared?.partInstall,.53f,7f);
            if (blackout == null) return;
            var emitter = new GameObject("Caída de alimentación");
            emitter.transform.SetParent(anchor,false);
            var source = AddSource(emitter,14f);
            var lowPass = emitter.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 345f;
            source.clip = blackout;
            source.volume = .88f;
            source.pitch = .72f;
            source.Play();
            Destroy(emitter,blackout.length / source.pitch + .1f);
        }

        internal static AudioSource AddSource(GameObject owner, float range)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = range > 0f ? 1f : 0f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = Mathf.Max(2f, range);
            return source;
        }

        internal static AudioSource Loop(Transform anchor, AudioClip clip, float volume, float range = 0f)
        {
            if (anchor == null || clip == null) return null;
            var emitter = new GameObject(clip.name);
            emitter.transform.SetParent(anchor, false);
            var source = AddSource(emitter, range);
            source.loop = true;
            source.clip = clip;
            source.volume = volume;
            source.Play();
            return source;
        }

        internal static void Play(Transform anchor, AudioClip clip, float volume, float range = 0f)
        {
            if (clip == null) return;
            var emitter = new GameObject(clip.name);
            emitter.transform.SetParent(anchor, false);
            var source = AddSource(emitter, range);
            source.clip = clip;
            source.volume = volume;
            source.Play();
            Destroy(emitter, clip.length + .1f);
        }
    }
}
