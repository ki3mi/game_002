using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed class WorkshopLuminaire : MonoBehaviour
    {
        [SerializeField] private Light beam;
        [SerializeField] private Light spill;
        [SerializeField] private Renderer diffuser;
        [SerializeField] private Material unlit, lit;
        [SerializeField] private AudioClip hum;
        private AudioSource buzz;
        public bool Powered { get; private set; }

        public void SetPower(bool powered)
        {
            Powered = powered;
            beam.enabled = powered;
            if (spill != null) spill.enabled = powered;
            if (diffuser != null) diffuser.sharedMaterial = powered ? lit : unlit;
            if (hum == null) return;
            if (buzz == null && powered)
            {
                buzz = GameplayAudio.Loop(transform, hum, .20f, 5.5f);
                if (buzz != null) buzz.time = hum.length * (transform.localPosition.x < 0f ? .15f : .49f);
            }
            else if (buzz != null)
            {
                if (powered && !buzz.isPlaying) buzz.Play();
                else if (!powered && buzz.isPlaying) buzz.Stop();
            }
        }
    }
}
