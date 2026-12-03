using System;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Sons placeholder de la R7. Le moteur imite un bicylindre calé à 270° : deux explosions
    /// irrégulières par cycle (270° puis 450°), ce qui donne ce "ronronnement" boiteux caractéristique.
    /// </summary>
    public static class MowtowBikeSynth
    {
        private const int Rate = MowtowAudioSynth.Rate;

        public static float[] EngineLoop(float rpm, float brightness, int seed)
        {
            var rng = new Random(seed);
            float cycle = 120f / rpm; // 720° de vilebrequin
            int cycles = Math.Max(8, (int)Math.Round(1.5f / cycle));
            int n = (int)Math.Round(cycles * cycle * Rate);
            var buf = new float[n];
            float[] firing = { 0f, 270f / 720f };

            float tau = cycle * 0.22f;
            int pulseLen = (int)(tau * 6f * Rate);
            float bodyFreq = 70f + rpm * 0.012f;

            for (int c = 0; c < cycles; c++)
            {
                foreach (float f in firing)
                {
                    int start = (int)((c + f) * cycle * Rate);
                    float amp = 0.85f + (float)rng.NextDouble() * 0.3f;
                    float lp = 0f;
                    for (int i = 0; i < pulseLen; i++)
                    {
                        float t = i / (float)Rate;
                        float env = (float)Math.Exp(-t / tau) * Math.Min(1f, t / 0.0015f);
                        float white = (float)rng.NextDouble() * 2f - 1f;
                        lp += (0.08f + brightness * 0.35f) * (white - lp);
                        float body = (float)Math.Sin(2 * Math.PI * bodyFreq * t) * (float)Math.Exp(-t / (tau * 1.6f));
                        buf[(start + i) % n] += amp * (lp * 1.4f * env + body * 0.9f);
                    }
                }
            }

            // Bruit mécanique (soupapes, chaîne)
            float crank = rpm / 60f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                buf[i] += (float)Math.Sin(2 * Math.PI * crank * 4f * t) * 0.04f * brightness;
            }

            // Filtrage circulaire (2 passes pour que la boucle soit sans couture) + saturation
            float alpha = 0.18f + brightness * 0.5f;
            float state = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    state += alpha * (buf[i] - state);
                    if (pass == 1) buf[i] = state;
                }
            for (int i = 0; i < n; i++) buf[i] = (float)Math.Tanh(buf[i] * 1.8f);
            return Normalize(buf, 0.85f);
        }

        public static float[] Wind(int seed)
        {
            var rng = new Random(seed);
            int n = Rate * 4, fade = Rate / 2;
            var raw = new float[n + fade];
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.12f * (white - lp1);
                lp2 += 0.02f * (white - lp2);
                float gust = 0.75f + 0.25f * (float)Math.Sin(2 * Math.PI * t * 0.5f);
                raw[i] = (lp1 - lp2) * gust + lp2 * 0.6f;
            }
            return Normalize(Crossfade(raw, n, fade), 0.7f);
        }

        public static float[] Scrape(int seed)
        {
            var rng = new Random(seed);
            int n = Rate * 2, fade = Rate / 4;
            var raw = new float[n + fade];
            float prev = 0f, hp = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                hp = 0.9f * (hp + white - prev); prev = white;
                float chatter = 0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 37f * t + Math.Sin(2 * Math.PI * 3f * t) * 4f);
                float squeal = (float)Math.Sin(2 * Math.PI * (2300f + 200f * Math.Sin(2 * Math.PI * 1.3f * t)) * t) * 0.15f;
                raw[i] = hp * chatter + squeal;
            }
            return Normalize(Crossfade(raw, n, fade), 0.6f);
        }

        public static float[] Shift(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.18f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float clunk = (float)Math.Sin(2 * Math.PI * 140f * t) * (float)Math.Exp(-t / 0.03f);
                float click = white * (float)Math.Exp(-t / 0.004f);
                s[i] = clunk + click * 0.6f;
            }
            return Normalize(s, 0.7f);
        }

        public static float[] Backfire(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.25f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.4f * (white - lp);
                float crack = lp * (float)Math.Exp(-t / 0.012f) * 2f;
                float boom = (float)Math.Sin(2 * Math.PI * (60f + 30f * (float)rng.NextDouble()) * t) * (float)Math.Exp(-t / 0.05f);
                s[i] = (float)Math.Tanh((crack + boom) * 2f);
            }
            return Normalize(s, 0.9f);
        }

        public static float[] Starter(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 1.3f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float v = 0f;
                if (t < 0.75f)
                {
                    float am = 0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 11f * t);
                    v += ((float)Math.Sin(2 * Math.PI * 190f * t) + 0.5f * (float)Math.Sin(2 * Math.PI * 380f * t)) * am * 0.35f;
                    v += white * 0.08f * am;
                }
                s[i] = v;
            }
            // L'allumage : quelques explosions qui accélèrent
            float[] fires = { 0.62f, 0.74f, 0.83f, 0.9f, 0.95f, 0.99f, 1.03f, 1.07f, 1.11f };
            foreach (float f in fires)
            {
                int start = (int)(f * Rate);
                float lp = 0f;
                for (int i = 0; i < Rate / 10 && start + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float white = (float)rng.NextDouble() * 2f - 1f;
                    lp += 0.2f * (white - lp);
                    s[start + i] += (lp * 1.5f + (float)Math.Sin(2 * Math.PI * 80f * t)) * (float)Math.Exp(-t / 0.02f);
                }
            }
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t > 1.15f) s[i] *= (float)Math.Exp(-(t - 1.15f) / 0.05f);
            }
            return Normalize(s, 0.8f);
        }

        public static float[] Horn()
        {
            int n = (int)(Rate * 0.45f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Math.Min(1f, t / 0.01f) * Math.Min(1f, (0.45f - t) / 0.04f);
                float a = Math.Sign(Math.Sin(2 * Math.PI * 415f * t));
                float b = Math.Sign(Math.Sin(2 * Math.PI * 500f * t));
                s[i] = (a + b) * 0.5f * env;
            }
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += 0.25f * (s[i] - lp); s[i] = lp; }
            return Normalize(s, 0.6f);
        }

        public static float[] Crash(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 1.4f);
            var s = new float[n];
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.1f * (white - lp);
                hp = 0.85f * (hp + white - prev); prev = white;
                float boom = (float)Math.Sin(2 * Math.PI * (45f - t * 15f) * t) * (float)Math.Exp(-t / 0.18f);
                float crunch = lp * (float)Math.Exp(-t / 0.12f) * 2f;
                float debris = hp * (float)Math.Exp(-t / 0.5f) * 0.3f * (rng.NextDouble() < 0.02 ? 3f : 1f);
                s[i] = (float)Math.Tanh(boom + crunch + debris);
            }
            return Normalize(s, 0.95f);
        }

        private static float[] Crossfade(float[] raw, int n, int fade)
        {
            var s = new float[n];
            Array.Copy(raw, s, n);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                s[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            return s;
        }

        private static float[] Normalize(float[] s, float peak)
        {
            float max = 0.0001f;
            foreach (float v in s) max = Math.Max(max, Math.Abs(v));
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }
    }
}
