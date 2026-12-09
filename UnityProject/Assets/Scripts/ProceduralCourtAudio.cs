using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Synthesizes crisp basketball sound effects (clean net swish, metallic rim clang,
    /// backboard thud, and arcade buzzer) directly in memory using AudioClip.Create.
    /// Zero external .wav/.mp3 asset dependencies required!
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ProceduralCourtAudio : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip swishClip;
        private AudioClip rimClip;
        private AudioClip boardClip;
        private AudioClip buzzerClip;

        private const int SampleRate = 44100;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;

            swishClip = BuildSwishClip();
            rimClip = BuildRimClangClip();
            boardClip = BuildBackboardThudClip();
            buzzerClip = BuildBuzzerClip();
        }

        public void PlaySwish() => source.PlayOneShot(swishClip, 0.85f);
        public void PlayRimHit(float intensity = 1f) => source.PlayOneShot(rimClip, Mathf.Clamp(intensity, 0.25f, 0.9f));
        public void PlayBoardHit(float intensity = 1f) => source.PlayOneShot(boardClip, Mathf.Clamp(intensity, 0.25f, 0.8f));
        public void PlayBuzzer() => source.PlayOneShot(buzzerClip, 0.75f);

        private AudioClip BuildSwishClip()
        {
            // Filtered white-noise burst + rising high-frequency whip ("shhh-wip!")
            int samples = Mathf.RoundToInt(SampleRate * 0.28f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(42);
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 3.2f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Simple high-pass character for crisp nylon cord snap
                float crisp = white - prev * 0.65f;
                prev = white;

                float chime = Mathf.Sin(2f * Mathf.PI * (880f + t * 440f) * (i / (float)SampleRate)) * 0.22f;
                data[i] = Mathf.Clamp((crisp * 0.55f + chime) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProcSwish", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildRimClangClip()
        {
            // Metallic dual-frequency ring + sharp impact transient
            int samples = Mathf.RoundToInt(SampleRate * 0.18f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float env = Mathf.Exp(-sec * 24f);
                float metallic =
                    Mathf.Sin(2f * Mathf.PI * 390f * sec) * 0.6f +
                    Mathf.Sin(2f * Mathf.PI * 615f * sec) * 0.4f;
                data[i] = metallic * env;
            }

            AudioClip clip = AudioClip.Create("ProcRim", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildBackboardThudClip()
        {
            // Low-end plexiglass thump
            int samples = Mathf.RoundToInt(SampleRate * 0.14f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float env = Mathf.Exp(-sec * 30f);
                float freq = Mathf.Lerp(155f, 75f, sec / 0.14f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * sec) * env * 0.85f;
            }

            AudioClip clip = AudioClip.Create("ProcBoard", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildBuzzerClip()
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.65f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float saw = (sec * 145f % 1f) * 2f - 1f;
                float env = sec > 0.55f ? (0.65f - sec) / 0.10f : 1f;
                data[i] = saw * 0.45f * env;
            }

            AudioClip clip = AudioClip.Create("ProcBuzzer", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
