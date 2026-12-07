using System;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>Synthesises every sound effect at startup (no audio assets needed).</summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static System.Random s_Rng = new System.Random(1234);

        static float Noise() => (float)(s_Rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float seconds, Func<float, float, float> fn)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(fn(t, t / seconds), -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Env(float p, float attack = 0.02f) =>
            p < attack ? p / attack : Mathf.Pow(1f - (p - attack) / (1f - attack), 2f);

        static float Sine(float phase) => Mathf.Sin(phase * Mathf.PI * 2f);
        static float Tri(float phase) => 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + 0.25f, 1f) - 0.5f);

        public static AudioClip Pop() => Make("pop", 0.09f, (t, p) =>
        {
            float f = Mathf.Lerp(520f, 980f, p);
            return Sine(t * f) * Env(p, 0.05f) * 0.7f;
        });

        public static AudioClip Tick() => Make("tick", 0.025f, (t, p) =>
            (Sine(t * 2400f) * 0.6f + Noise() * 0.2f) * (1f - p) * 0.6f);

        public static AudioClip Click() => Make("click", 0.04f, (t, p) =>
            Sine(t * 1500f) * Mathf.Pow(1f - p, 3f) * 0.5f);

        public static AudioClip Launch()
        {
            float lp = 0f;
            return Make("launch", 0.45f, (t, p) =>
            {
                lp += (Noise() - lp) * Mathf.Lerp(0.05f, 0.25f, p);
                float tone = Sine(t * Mathf.Lerp(260f, 620f, p)) * 0.35f;
                return (lp * 0.9f + tone) * Env(p, 0.15f);
            });
        }

        public static AudioClip Impact()
        {
            return Make("impact", 0.14f, (t, p) =>
            {
                float body = Sine(t * Mathf.Lerp(190f, 110f, p)) * Mathf.Exp(-t * 35f);
                float click = Noise() * Mathf.Exp(-t * 200f) * 0.5f;
                return (body + click) * 0.8f;
            });
        }

        public static AudioClip RealImpact()
        {
            return Make("realimpact", 0.22f, (t, p) =>
            {
                float knock = Sine(t * 240f) * Mathf.Exp(-t * 25f) + Sine(t * 610f) * Mathf.Exp(-t * 40f) * 0.5f +
                              Sine(t * 1130f) * Mathf.Exp(-t * 60f) * 0.3f;
                float click = Noise() * Mathf.Exp(-t * 150f) * 0.6f;
                return (knock + click) * 0.6f;
            });
        }

        public static AudioClip Boing()
        {
            double phase = 0;
            return Make("boing", 0.38f, (t, p) =>
            {
                float f = 180f + 260f * Mathf.Exp(-t * 9f) + Mathf.Sin(t * 70f) * 25f * (1f - p);
                phase += f / Rate;
                return Tri((float)phase) * Env(p, 0.01f) * 0.6f;
            });
        }

        public static AudioClip Boost()
        {
            double phase = 0;
            return Make("boost", 0.35f, (t, p) =>
            {
                float f = Mathf.Lerp(280f, 1300f, p * p);
                phase += f / Rate;
                float saw = (float)(phase % 1.0) * 2f - 1f;
                return (saw * 0.35f + Noise() * 0.12f) * Env(p, 0.05f);
            });
        }

        public static AudioClip Coin() => Make("coin", 0.32f, (t, p) =>
        {
            float f = t < 0.08f ? 988f : 1319f;
            float sq = Mathf.Sign(Sine(t * f)) * 0.25f + Sine(t * f) * 0.3f;
            return sq * Mathf.Exp(-t * 9f);
        });

        public static AudioClip SwitchOn() => Make("switch", 0.35f, (t, p) =>
        {
            float click = Noise() * Mathf.Exp(-t * 180f) * 0.6f;
            float chime = (t > 0.04f ? Sine(t * 660f) + Sine(t * 990f) * 0.6f : 0f) * Mathf.Exp(-t * 8f) * 0.35f;
            return click + chime;
        });

        public static AudioClip GateOpen()
        {
            float lp = 0;
            return Make("gate", 0.5f, (t, p) =>
            {
                lp += (Noise() - lp) * 0.04f;
                return (lp * 1.8f + Sine(t * Mathf.Lerp(120f, 70f, p)) * 0.3f) * Env(p, 0.1f);
            });
        }

        public static AudioClip Fanfare()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            return Make("fanfare", 1.1f, (t, p) =>
            {
                float v = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * 0.12f;
                    if (t < start) continue;
                    float lt = t - start;
                    float len = i == notes.Length - 1 ? 0.75f : 0.3f;
                    if (lt > len) continue;
                    float e = Mathf.Exp(-lt * (i == notes.Length - 1 ? 3.5f : 8f));
                    v += (Tri(lt * notes[i]) * 0.5f + Sine(lt * notes[i] * 2f) * 0.15f) * e;
                }
                return v * 0.6f;
            });
        }

        public static AudioClip Star() => Make("star", 0.4f, (t, p) =>
            (Sine(t * 1568f) * 0.4f + Sine(t * 2349f) * 0.25f) * Mathf.Exp(-t * 9f));

        public static AudioClip Fail()
        {
            float[] notes = { 392f, 329.6f, 261.6f };
            return Make("fail", 0.75f, (t, p) =>
            {
                int i = Mathf.Min(2, (int)(t / 0.2f));
                float lt = t - i * 0.2f;
                return Tri(t * notes[i]) * Mathf.Exp(-lt * 6f) * 0.45f;
            });
        }

        public static AudioClip Dissolve()
        {
            float lp = 0;
            return Make("dissolve", 0.3f, (t, p) =>
            {
                lp += (Noise() - lp) * Mathf.Lerp(0.6f, 0.05f, p);
                return lp * (1f - p) * 0.7f;
            });
        }

        public static AudioClip Placed() => Make("placed", 0.12f, (t, p) =>
            (Sine(t * 420f) * 0.5f + Sine(t * 840f) * 0.2f) * Mathf.Exp(-t * 30f) + Noise() * Mathf.Exp(-t * 300f) * 0.3f);

        /// <summary>Seamless looping low rumble for the rolling marble.</summary>
        public static AudioClip Rolling()
        {
            int n = Rate; // 1 s loop
            var data = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                lp += (Noise() - lp) * 0.08f;
                lp2 += (lp - lp2) * 0.08f;
                float t = i / (float)Rate;
                data[i] = lp2 * 3f + Mathf.Sin(t * Mathf.PI * 2f * 55f) * 0.05f;
            }
            // Crossfade the ends so the loop has no click.
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                data[i] = data[i] * a + data[n - fade + i] * (1f - a);
            }
            Array.Resize(ref data, n - fade);
            var clip = AudioClip.Create("rolling", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
