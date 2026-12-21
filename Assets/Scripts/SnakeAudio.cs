using UnityEngine;

namespace NeonSnake
{
    /// <summary>
    /// Procedural 0-latency arcade sound effects for NeonSnake.
    /// Zero external audio files required.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SnakeAudio : MonoBehaviour
    {
        private AudioSource _source;
        private AudioClip _eatClip;
        private AudioClip _bonusClip;
        private AudioClip _turnClip;
        private AudioClip _crashClip;
        private AudioClip _buttonClip;
        private const int SampleRate = 44100;

        public bool Muted { get; set; }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _eatClip = CreateTone("Eat", 0.11f, 520f, 880f, 0.28f, true);
            _bonusClip = CreateArpeggio("Bonus", new[] { 660f, 880f, 1175f }, 0.075f, 0.30f);
            _turnClip = CreateTone("Turn", 0.03f, 340f, 300f, 0.06f, false);
            _crashClip = CreateCrash("Crash", 0.38f, 0.32f);
            _buttonClip = CreateTone("Button", 0.055f, 600f, 760f, 0.18f, false);
        }

        public void PlayEat(int comboStep)
        {
            if (Muted || _source == null) return;
            _source.pitch = Mathf.Clamp(0.95f + comboStep * 0.04f, 0.95f, 1.45f);
            _source.PlayOneShot(_eatClip);
            _source.pitch = 1f;
        }

        public void PlayBonus()
        {
            if (Muted || _source == null) return;
            _source.pitch = 1f;
            _source.PlayOneShot(_bonusClip);
        }

        public void PlayTurn()
        {
            if (Muted || _source == null) return;
            _source.pitch = 1f;
            _source.PlayOneShot(_turnClip);
        }

        public void PlayCrash()
        {
            if (Muted || _source == null) return;
            _source.pitch = 1f;
            _source.PlayOneShot(_crashClip);
        }

        public void PlayButton()
        {
            if (Muted || _source == null) return;
            _source.pitch = 1f;
            _source.PlayOneShot(_buttonClip);
        }

        private static AudioClip CreateTone(string name, float duration, float startHz, float endHz, float volume, bool sineRich)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Sin(t * Mathf.PI);
                if (t > 0.15f) env *= (1f - t) * 1.15f;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float w = sineRich
                    ? Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f
                    : Mathf.Sin(phase);
                data[i] = Mathf.Clamp(w * env * volume, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateArpeggio(string name, float[] notes, float noteDur, float volume)
        {
            int perNote = Mathf.RoundToInt(noteDur * SampleRate);
            int total = perNote * notes.Length;
            float[] data = new float[total];
            float phase = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                for (int i = 0; i < perNote; i++)
                {
                    float t = (float)i / perNote;
                    float env = Mathf.Min(1f, t * 12f) * (1f - t * 0.7f);
                    phase += (2f * Mathf.PI * freq) / SampleRate;
                    float w = Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.3f;
                    data[n * perNote + i] = Mathf.Clamp(w * env * volume, -1f, 1f);
                }
            }
            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCrash(string name, float duration, float volume)
        {
            int samples = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[samples];
            float phase = 0f;
            uint rng = 0x5A3C91F7u;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Pow(1f - t, 1.8f);
                float freq = Mathf.Lerp(210f, 52f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                float saw = Mathf.Repeat(phase / (2f * Mathf.PI), 1f) * 2f - 1f;
                data[i] = Mathf.Clamp((saw * 0.55f + noise * 0.45f) * env * volume, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}