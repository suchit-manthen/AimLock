using UnityEngine;

namespace AimLock.Weapons
{
    /// <summary>
    /// Generates crisp, zero-asset procedural Aim Lab-style hit/miss/tracking audio cues at runtime.
    /// </summary>
    public sealed class ProceduralHitAudio : MonoBehaviour
    {
        private AudioSource _source;
        private AudioClip _hitClip;
        private AudioClip _missClip;
        private AudioClip _trackTickClip;
        private float _volume = 0.65f;
        private float _lastTrackTickTime;

        public void SetVolume(float volume)
        {
            _volume = Mathf.Clamp01(volume);
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
            }
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _hitClip = BuildToneClip("HitPop", 0.055f, 920f, 1480f, 0.45f);
            _missClip = BuildToneClip("MissThud", 0.04f, 190f, 120f, 0.16f);
            _trackTickClip = BuildToneClip("TrackTick", 0.025f, 1240f, 1360f, 0.22f);
        }

        public void PlayHit()
        {
            if (_source != null && _hitClip != null && _volume > 0.001f)
            {
                _source.PlayOneShot(_hitClip, _volume);
            }
        }

        public void PlayMiss()
        {
            if (_source != null && _missClip != null && _volume > 0.001f)
            {
                _source.PlayOneShot(_missClip, _volume * 0.6f);
            }
        }

        public void TryPlayTrackTick()
        {
            if (_source == null || _trackTickClip == null || _volume <= 0.001f) return;
            float now = Time.unscaledTime;
            if (now - _lastTrackTickTime >= 0.085f)
            {
                _lastTrackTickTime = now;
                _source.PlayOneShot(_trackTickClip, _volume * 0.55f);
            }
        }

        private static AudioClip BuildToneClip(string name, float durationSec, float startHz, float endHz, float amplitude)
        {
            const int sampleRate = 44100;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSec));
            var data = new float[samples];

            double phase = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2.0 * System.Math.PI * freq) / sampleRate;
                float envelope = Mathf.Pow(1f - t, 2.2f);
                data[i] = Mathf.Sin((float)phase) * amplitude * envelope;
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
