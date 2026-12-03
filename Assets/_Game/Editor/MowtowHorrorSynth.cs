using System;

namespace Mowtow.EditorTools
{
    /// <summary>Sons placeholder de l'horreur (acouphène, respiration, cœur, porte, néon, moniteur, stinger).</summary>
    public static class MowtowHorrorSynth
    {
        private const int Rate = MowtowAudioSynth.Rate;
        private const double TwoPi = Math.PI * 2;

        private static float[] Buf(float seconds) => new float[(int)(Rate * seconds)];
        private static float Exp(float t, float tau) => (float)Math.Exp(-t / tau);
        private static float Sin(double f, float t) => (float)Math.Sin(TwoPi * f * t);
        private static float Noise(Random r) => (float)r.NextDouble() * 2f - 1f;

        /// <summary>Acouphène : sifflement aigu avec un battement lent. Boucle de 2 s (nombre entier de cycles).</summary>
        public static float[] TinnitusLoop()
        {
            var s = Buf(2f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float beat = 0.75f + 0.25f * Sin(0.5, t);
                s[i] = (Sin(6000, t) + 0.35f * Sin(6003.5, t) + 0.12f * Sin(4000, t)) * beat;
            }
            return Normalize(s, 0.5f);
        }

        /// <summary>Respiration haletante : inspiration (souffle aigu) puis expiration (plus grave). Une respiration par boucle.</summary>
        public static float[] BreathLoop(int seed)
        {
            var r = new Random(seed);
            const float len = 3.4f, inEnd = 1.25f, outStart = 1.45f, outEnd = 3.1f;
            var s = Buf(len);
            float lp = 0f, bp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env, bright;
                if (t < inEnd) { env = (float)Math.Sin(Math.PI * t / inEnd); bright = 0.32f; }
                else if (t > outStart && t < outEnd) { env = (float)Math.Sin(Math.PI * (t - outStart) / (outEnd - outStart)) * 1.2f; bright = 0.18f; }
                else { env = 0f; bright = 0.2f; }
                float w = Noise(r);
                lp += bright * (w - lp);
                bp += 0.04f * (lp - bp);
                // Léger voisement sur l'expiration (soupir)
                float voice = t > outStart ? Sin(140 + 10 * Math.Sin(TwoPi * 3 * t), t) * 0.06f : 0f;
                s[i] = ((lp - bp) * 1.4f + voice) * env * env;
            }
            return Normalize(s, 0.7f);
        }

        /// <summary>Cœur entendu de l'intérieur : « poum-poum » sourd, un battement par seconde (60 bpm à pitch 1).</summary>
        public static float[] HeartbeatLoop()
        {
            var s = Buf(1f);
            foreach (var (start, amp) in new[] { (0.0f, 1f), (0.24f, 0.7f) })
                for (int i = (int)(start * Rate); i < s.Length; i++)
                {
                    float t = i / (float)Rate - start;
                    s[i] += Sin(46 - t * 40, t) * Exp(t, 0.06f) * Math.Min(1f, t / 0.006f) * amp
                          + Sin(92, t) * Exp(t, 0.02f) * 0.25f * amp;
                }
            float lp = 0f;
            for (int i = 0; i < s.Length; i++) { lp += 0.12f * (s[i] - lp); s[i] = lp; }
            return Normalize(s, 0.8f);
        }

        /// <summary>Grincement de gonds : friction modulée, montée de hauteur.</summary>
        public static float[] DoorCreak(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.9f);
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                // Stick-slip : une fréquence qui saute irrégulièrement
                double f = 180 + 260 * t + 40 * Math.Sin(TwoPi * 7 * t) + (r.NextDouble() < 0.002 ? 80 : 0);
                phase += TwoPi * f / Rate;
                float saw = (float)((phase / Math.PI) % 2.0 - 1.0);
                float env = (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.85f)) * (0.6f + 0.4f * (float)Math.Abs(Math.Sin(TwoPi * 11 * t)));
                s[i] = (saw * 0.5f + (float)Math.Sin(phase * 2) * 0.3f + Noise(r) * 0.08f) * env;
            }
            float lp = 0f;
            for (int i = 0; i < s.Length; i++) { lp += 0.25f * (s[i] - lp); s[i] = lp; }
            return Normalize(s, 0.45f);
        }

        /// <summary>Porte qui se ferme doucement : petit choc de bois + clic de pêne.</summary>
        public static float[] DoorClose(int seed) => Impact(seed, 0.45f, 0.5f, 85, true);

        /// <summary>Porte qui claque : gros choc grave, cadre qui vibre, écho de couloir.</summary>
        public static float[] DoorSlam(int seed)
        {
            var s = Impact(seed, 1.6f, 1f, 62, true);
            // Écho court du couloir
            int d = (int)(0.11f * Rate);
            for (int i = s.Length - 1; i >= d; i--) s[i] += s[i - d] * 0.35f;
            return Normalize(s, 0.95f);
        }

        /// <summary>Poignée verrouillée : cliquetis métallique sec, deux fois.</summary>
        public static float[] DoorLocked(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.5f);
            foreach (float start in new[] { 0f, 0.17f })
                for (int i = (int)(start * Rate); i < s.Length; i++)
                {
                    float t = i / (float)Rate - start;
                    s[i] += (Sin(2300, t) * 0.4f + Sin(3410, t) * 0.3f + Noise(r) * 0.5f) * Exp(t, 0.018f)
                          + Sin(180, t) * Exp(t, 0.04f) * 0.4f;
                }
            return Normalize(s, 0.6f);
        }

        /// <summary>Néon qui grille : claquement électrique + grésillement qui s'éteint.</summary>
        public static float[] NeonPop(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.8f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float crack = Noise(r) * Exp(t, 0.012f) * 1.5f;
                float sizzle = (r.NextDouble() < 0.08 * Exp(t, 0.2f) ? Noise(r) : 0f) * 0.8f;
                float hum = Sin(100, t) * Exp(t, 0.25f) * 0.3f;
                s[i] = crack + sizzle + hum;
            }
            return Normalize(s, 0.7f);
        }

        /// <summary>Un seul bip de scope (pour le moniteur piloté par script).</summary>
        public static float[] MonitorBeep()
        {
            var s = Buf(0.13f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Math.Min(1f, t / 0.004f) * (t > 0.09f ? Exp(t - 0.09f, 0.006f) : 1f);
                s[i] = (Sin(988, t) + 0.15f * Sin(1976, t)) * env;
            }
            return Normalize(s, 0.45f);
        }

        /// <summary>Asystolie : bip continu (boucle de 1 s, 988 cycles entiers).</summary>
        public static float[] FlatlineLoop()
        {
            var s = Buf(1f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Sin(988, t) + 0.15f * Sin(1976, t);
            }
            return Normalize(s, 0.4f);
        }

        /// <summary>Stinger : souffle qui monte puis coup sourd, avec un cluster dissonant qui traîne.</summary>
        public static float[] Stinger(int seed)
        {
            var r = new Random(seed);
            var s = Buf(3.2f);
            const float hit = 0.55f;
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                // Montée (souffle inversé)
                float rise = t < hit ? (float)Math.Pow(t / hit, 3) : 0f;
                lp += (0.05f + 0.3f * rise) * (Noise(r) - lp);
                float swell = lp * rise * 0.9f;
                // Impact + cluster grave
                float u = t - hit;
                float boom = u >= 0 ? Sin(38 + 30 * Exp(u, 0.08f), u) * Exp(u, 0.5f) * Math.Min(1f, u / 0.003f) : 0f;
                float cluster = u >= 0 ? (Sin(110, u) + Sin(116.5, u) + Sin(155.6, u) * 0.7f + Sin(233, u) * 0.3f) * Exp(u, 1.1f) * 0.22f : 0f;
                s[i] = swell + boom + cluster;
            }
            return Normalize(s, 0.85f);
        }

        /// <summary>Trois coups contre un mur / une porte.</summary>
        public static float[] Knock(int seed)
        {
            var s = Buf(1.1f);
            float[] starts = { 0f, 0.28f, 0.52f };
            for (int k = 0; k < starts.Length; k++)
            {
                var hitBuf = Impact(seed + k, 0.25f, 0.8f, 120 - k * 6, false);
                int o = (int)(starts[k] * Rate);
                for (int i = 0; i < hitBuf.Length && o + i < s.Length; i++) s[o + i] += hitBuf[i];
            }
            return Normalize(s, 0.8f);
        }

        /// <summary>Choc de bois : mode grave + bruit filtré (+ cliquetis de pêne).</summary>
        private static float[] Impact(int seed, float seconds, float power, double body, bool latch)
        {
            var r = new Random(seed);
            var s = Buf(seconds);
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                lp += 0.2f * (Noise(r) - lp);
                float thump = Sin(body * (1f + 0.4f * Exp(t, 0.02f)), t) * Exp(t, 0.09f * power + 0.03f);
                float wood = (Sin(body * 2.7, t) * 0.5f + Sin(body * 4.1, t) * 0.3f) * Exp(t, 0.05f);
                float noise = lp * Exp(t, 0.03f) * 1.2f;
                float rattle = Sin(body * 9.3, t) * Exp(t, 0.25f * power) * 0.08f * power;
                float click = latch && t > 0.03f ? Sin(3100, t - 0.03f) * Exp(t - 0.03f, 0.006f) * 0.4f : 0f;
                s[i] = (thump + wood + noise + rattle) * Math.Min(1f, t / 0.002f) + click;
            }
            return Normalize(s, 0.9f);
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
