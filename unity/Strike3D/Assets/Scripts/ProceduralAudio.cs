using System;
using UnityEngine;

namespace Strike3D
{
    public enum Sfx
    {
        Shoot, Hit, Kill, Hurt, PickupHealth, PickupAmmo, WaveStart, WaveClear,
        Empty, GameOver, EnemyShoot, Footstep, UiClick, Spawn, BruteStep
    }

    /// <summary>Synthesises every sound effect at runtime (no audio assets on disk).</summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static AudioClip[] clips;

        public static bool Ready => clips != null;

        static float HashUnit(int i, int seed)
        {
            unchecked
            {
                uint h = (uint)(i * 747796405 + seed * 2891336453u);
                h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
                h = (h >> 22) ^ h;
                return (h & 0xFFFFFF) / 8388607.5f - 1f;
            }
        }

        static float Sine(float freq, float t) { return Mathf.Sin(2f * Mathf.PI * freq * t); }
        static float Saw(float freq, float t) { float p = t * freq; return 2f * (p - Mathf.Floor(p + 0.5f)); }
        static float Square(float freq, float t) { return Mathf.Sin(2f * Mathf.PI * freq * t) >= 0f ? 1f : -1f; }
        static float ExpEnv(float t, float decay) { return Mathf.Exp(-t * decay); }
        static float Attack(float t, float attackTime) { return Mathf.Clamp01(t / attackTime); }
        static float Clamp(float v) { return Mathf.Clamp(v, -0.98f, 0.98f); }

        static AudioClip Build(string name, float seconds, Func<float, int, float> fn, bool loop = false)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[i] = Clamp(fn(t, i));
            }
            // tiny fade out to avoid clicks
            int fade = Mathf.Min(220, count);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[count - 1 - i] *= k;
            }
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip[] BuildAll()
        {
            clips = new AudioClip[Enum.GetValues(typeof(Sfx)).Length];

            // Shoot: punchy rising-electronic rifle snap with a noise transient.
            clips[(int)Sfx.Shoot] = Build("Shoot", 0.22f, (t, i) =>
            {
                float f = 180f + 700f * Mathf.Exp(-t * 30f);
                float phase = 2f * Mathf.PI * (180f * t - 700f / 30f * (Mathf.Exp(-t * 30f) - 1f));
                float body = Mathf.Sin(phase) * 0.7f + Saw(f * 0.5f, t) * 0.2f;
                float noise = HashUnit(i, 11) * ExpEnv(t, 55f) * 0.55f;
                float env = Attack(t, 0.002f) * ExpEnv(t, 15f);
                return (body + noise) * env;
            });

            // Hit: short metallic ping.
            clips[(int)Sfx.Hit] = Build("Hit", 0.12f, (t, i) =>
            {
                float env = Attack(t, 0.001f) * ExpEnv(t, 32f);
                float tone = Sine(1480f, t) * 0.35f + Sine(2210f, t) * 0.25f + Sine(610f, t) * 0.25f;
                float n = HashUnit(i, 23) * ExpEnv(t, 70f) * 0.4f;
                return (tone + n) * env;
            });

            // Kill: explosion, low rumble with a metallic ring.
            clips[(int)Sfx.Kill] = Build("Kill", 0.62f, (t, i) =>
            {
                float env = Attack(t, 0.004f) * ExpEnv(t, 6.5f);
                float noise = HashUnit(i, 31) * 0.55f + HashUnit(i / 3, 37) * 0.35f;
                float boom = Sine(46f + 70f * Mathf.Exp(-t * 14f), t) * 0.8f;
                float ring = Sine(1900f + 400f * ExpEnv(t, 20f), t) * 0.12f * ExpEnv(t, 12f);
                return (noise * 0.7f + boom * 0.65f + ring) * env;
            });

            // Hurt: player takes damage.
            clips[(int)Sfx.Hurt] = Build("Hurt", 0.32f, (t, i) =>
            {
                float env = Attack(t, 0.004f) * ExpEnv(t, 9f);
                float thud = Sine(75f + 70f * Mathf.Exp(-t * 12f), t) * 0.75f;
                float mid = Saw(140f, t) * 0.25f * ExpEnv(t, 18f);
                float n = HashUnit(i, 41) * 0.35f * ExpEnv(t, 20f);
                return (thud + mid + n) * env;
            });

            // Pickup health: bright ascending chime.
            clips[(int)Sfx.PickupHealth] = Build("PickupHealth", 0.36f, (t, i) =>
            {
                float[] notes = { 659.25f, 830.61f, 987.77f };
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.085f;
                    if (nt >= 0f)
                    {
                        float env = Attack(nt, 0.004f) * ExpEnv(nt, 13f);
                        sum += (Sine(notes[n], nt) + 0.35f * Sine(notes[n] * 2f, nt)) * env * 0.45f;
                    }
                }
                return sum;
            });

            // Pickup ammo: mechanical two-tone charge up.
            clips[(int)Sfx.PickupAmmo] = Build("PickupAmmo", 0.32f, (t, i) =>
            {
                float f = 440f + 620f * Mathf.Clamp01(t / 0.18f);
                float env = Attack(t, 0.004f) * ExpEnv(t, 9f);
                float click = (t < 0.035f ? HashUnit(i, 51) * 0.6f : 0f);
                return (Sine(f, t) * 0.45f + Square(f * 0.5f, t) * 0.12f + click) * env;
            });

            // Wave start: two-tone alarm.
            clips[(int)Sfx.WaveStart] = Build("WaveStart", 0.95f, (t, i) =>
            {
                float local = t % 0.475f;
                float f = (t < 0.475f) ? 392f : 523.25f;
                float env = Attack(local, 0.02f) * (1f - Mathf.Clamp01((local - 0.32f) / 0.13f));
                float s = Sine(f, t) * 0.45f + Saw(f, t) * 0.16f + Sine(f * 2f, t) * 0.18f;
                return s * env;
            });

            // Wave clear: short triumphant motif.
            clips[(int)Sfx.WaveClear] = Build("WaveClear", 0.7f, (t, i) =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.11f;
                    if (nt >= 0f)
                    {
                        float env = Attack(nt, 0.006f) * ExpEnv(nt, 7.5f);
                        sum += (Sine(notes[n], nt) * 0.45f + Sine(notes[n] * 2f, nt) * 0.12f) * env;
                    }
                }
                return sum;
            });

            // Empty: dry click.
            clips[(int)Sfx.Empty] = Build("Empty", 0.075f, (t, i) =>
            {
                float env = Attack(t, 0.001f) * ExpEnv(t, 65f);
                return (HashUnit(i, 61) * 0.55f + Sine(310f, t) * 0.35f) * env;
            });

            // Game over.
            clips[(int)Sfx.GameOver] = Build("GameOver", 1.6f, (t, i) =>
            {
                float[] notes = { 392f, 329.63f, 261.63f, 196f };
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.3f;
                    if (nt >= 0f)
                    {
                        float env = Attack(nt, 0.01f) * ExpEnv(nt, 2.8f);
                        float vibrato = 1f + 0.01f * Mathf.Sin(nt * 22f);
                        sum += (Sine(notes[n] * vibrato, nt) * 0.35f + Saw(notes[n] * 0.5f, nt) * 0.18f) * env;
                    }
                }
                return sum;
            });

            // Enemy plasma shot.
            clips[(int)Sfx.EnemyShoot] = Build("EnemyShoot", 0.28f, (t, i) =>
            {
                float f = 260f + 800f * Mathf.Clamp01(t / 0.16f);
                float env = Attack(t, 0.008f) * ExpEnv(t, 10f);
                return (Sine(f, t) * 0.42f + Saw(f * 1.5f, t) * 0.18f + Sine(f * 0.5f, t) * 0.2f) * env;
            });

            // Footstep: soft boot on metal.
            clips[(int)Sfx.Footstep] = Build("Footstep", 0.14f, (t, i) =>
            {
                float env = Attack(t, 0.003f) * ExpEnv(t, 32f);
                float thump = Sine(88f + 30f * ExpEnv(t, 35f), t) * 0.55f;
                float n = HashUnit(i, 71) * 0.35f * ExpEnv(t, 55f);
                return (thump + n) * env;
            });

            // Brute heavy footstep.
            clips[(int)Sfx.BruteStep] = Build("BruteStep", 0.28f, (t, i) =>
            {
                float env = Attack(t, 0.006f) * ExpEnv(t, 15f);
                float thump = Sine(52f + 35f * ExpEnv(t, 20f), t) * 0.8f;
                float n = HashUnit(i, 79) * 0.25f * ExpEnv(t, 30f);
                return (thump + n) * env;
            });

            clips[(int)Sfx.UiClick] = Build("UiClick", 0.075f, (t, i) =>
            {
                float env = Attack(t, 0.002f) * ExpEnv(t, 42f);
                return (Sine(880f, t) * 0.4f + Sine(1320f, t) * 0.25f) * env;
            });

            // Enemy teleport-in.
            clips[(int)Sfx.Spawn] = Build("Spawn", 0.55f, (t, i) =>
            {
                float f = 110f + 780f * Mathf.Pow(Mathf.Clamp01(t / 0.5f), 1.5f);
                float env = Attack(t, 0.05f) * (1f - Mathf.Clamp01((t - 0.38f) / 0.17f));
                return (Sine(f, t) * 0.28f + Saw(f * 0.5f, t) * 0.14f + HashUnit(i, 83) * 0.05f) * env;
            });

            return clips;
        }

        public static AudioClip Get(Sfx id)
        {
            if (clips == null) BuildAll();
            return clips[(int)id];
        }
    }

    /// <summary>Scene-wide audio helper created by GameManager.</summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }
        AudioSource sfxSource;
        AudioSource loopSource;
        AudioSource ambientSource;
        AudioClip ambientClip;

        public static GameAudio Create(Transform parent)
        {
            var go = new GameObject("GameAudio");
            go.transform.SetParent(parent, false);
            return go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            Instance = this;
            ProceduralAudio.BuildAll();
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.85f;

            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;
            ambientSource.volume = 0.2f;
            ambientClip = BuildAmbient();
            ambientSource.clip = ambientClip;
            ambientSource.Play();

            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.playOnAwake = false;
            loopSource.loop = true;
            loopSource.spatialBlend = 0f;
            loopSource.volume = 0f;
        }

        static AudioClip BuildAmbient()
        {
            const int rate = 22050;
            const float len = 6f;
            int count = Mathf.RoundToInt(rate * len);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float hum = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.32f
                          + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.12f
                          + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 165.5f * t) * 0.05f;
                float mod = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * (1f / 3f) * t);
                float hiss = Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.012f + Mathf.Sin(2f * Mathf.PI * 3311f * t) * 0.008f;
                data[i] = hum * mod * 0.55f + hiss;
            }
            var clip = AudioClip.Create("AmbientHum", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Play(Sfx id, float volume = 1f, float pitch = 1f, float pitchJitter = 0.04f)
        {
            if (sfxSource == null) return;
            var clip = ProceduralAudio.Get(id);
            if (clip == null) return;
            sfxSource.pitch = pitch + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            sfxSource.PlayOneShot(clip, volume);
        }

        public void PlayAt(Sfx id, Vector3 position, float volume = 1f, float pitch = 1f, float pitchJitter = 0.06f, float maxDistance = 45f)
        {
            var clip = ProceduralAudio.Get(id);
            if (clip == null) return;
            var go = new GameObject("Sfx_" + id);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.volume = volume;
            src.pitch = pitch + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, src.pitch) + 0.15f);
        }

        public void SetListenerPaused(bool paused)
        {
            AudioListener.pause = paused;
        }

        public void SetMenuDuck(bool menu)
        {
            if (ambientSource != null) ambientSource.volume = menu ? 0.1f : 0.2f;
        }
    }
}
