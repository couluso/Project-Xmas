using System;

namespace Mowtow.EditorTools
{
    /// <summary>Sons placeholder des soins (poire, valve, aiguille, gouttes, scotch, comprimés, validation).</summary>
    public static class MowtowCareSynth
    {
        private const int Rate = MowtowAudioSynth.Rate;
        private const double TwoPi = Math.PI * 2;

        private static float[] Buf(float seconds) => new float[(int)(Rate * seconds)];
        private static float Exp(float t, float tau) => (float)Math.Exp(-t / tau);
        private static float Sin(double f, float t) => (float)Math.Sin(TwoPi * f * t);
        private static float Noise(Random r) => (float)r.NextDouble() * 2f - 1f;

        /// <summary>Poire de tensiomètre : souffle d'air + petit grincement de caoutchouc.</summary>
        public static float[] Squeeze(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.3f);
            float lp = 0f, bp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float w = Noise(r);
                lp += 0.35f * (w - lp);
                bp += 0.08f * (lp - bp);
                float air = (lp - bp) * Math.Min(1f, t / 0.02f) * Exp(t, 0.08f) * 1.6f;
                float squeak = Sin(620 - t * 600 + 20 * Math.Sin(TwoPi * 37 * t), t) * Exp(t, 0.05f) * 0.25f;
                s[i] = air + squeak;
            }
            return Normalize(s, 0.75f);
        }

        /// <summary>Velcro du brassard : crépitement dense.</summary>
        public static float[] Velcro(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.38f);
            float hpPrev = 0f, hp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.36f));
                float crackle = r.NextDouble() < 0.06 ? Noise(r) * 2f : 0f;
                float w = Noise(r) * 0.25f + crackle;
                hp = 0.85f * (hp + w - hpPrev); hpPrev = w;
                s[i] = hp * env;
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>Battement au stéthoscope (Korotkoff) : bruit sourd.</summary>
        public static float[] Heart()
        {
            var s = Buf(0.22f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Sin(52 - t * 60, t) * Exp(t, 0.045f) * Math.Min(1f, t / 0.004f)
                     + Sin(95, t) * Exp(t, 0.02f) * 0.4f;
            }
            return Normalize(s, 0.95f);
        }

        /// <summary>Boucle de fuite d'air (valve).</summary>
        public static float[] HissLoop(int seed)
        {
            var r = new Random(seed);
            var s = Buf(1.5f);
            float hpPrev = 0f, hp = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float w = Noise(r);
                hp = 0.7f * (hp + w - hpPrev); hpPrev = w;
                lp += 0.5f * (hp - lp);
                s[i] = lp;
            }
            return Normalize(s, 0.4f);
        }

        /// <summary>Insertion de l'aiguille : clic sec + léger "pop".</summary>
        public static float[] NeedleClick(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.18f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Noise(r) * Exp(t, 0.004f) + Sin(2400, t) * Exp(t, 0.012f) * 0.5f + Sin(180, t) * Exp(t, 0.03f) * 0.4f;
            }
            return Normalize(s, 0.8f);
        }

        /// <summary>Piston : grincement de caoutchouc sur plastique.</summary>
        public static float[] Plunger(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.45f);
            double ph = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                double f = 780 + 90 * Math.Sin(TwoPi * 13 * t) + r.NextDouble() * 40;
                ph += TwoPi * f / Rate;
                float env = Math.Min(1f, t / 0.03f) * Exp(t, 0.18f);
                s[i] = ((float)Math.Sin(ph) + 0.4f * (float)Math.Sin(ph * 2.01)) * env * 0.5f;
            }
            return Normalize(s, 0.45f);
        }

        /// <summary>Poche plastique qu'on manipule.</summary>
        public static float[] Crinkle(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.45f);
            float hpPrev = 0f, hp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, t / 0.44f)), 0.6);
                float w = r.NextDouble() < 0.015 ? Noise(r) * 3f : Noise(r) * 0.05f;
                hp = 0.6f * (hp + w - hpPrev); hpPrev = w;
                s[i] = hp * env;
            }
            return Normalize(s, 0.55f);
        }

        /// <summary>Goutte qui tombe dans la chambre : "plip".</summary>
        public static float[] Drip(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.09f);
            double ph = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                double f = 1500 * Math.Exp(-t / 0.02) + 650;
                ph += TwoPi * f / Rate;
                s[i] = (float)Math.Sin(ph) * Exp(t, 0.018f) * Math.Min(1f, t / 0.001f) + Noise(r) * Exp(t, 0.002f) * 0.2f;
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>Cran de roulette.</summary>
        public static float[] Tick(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.03f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = (Sin(3100, t) * 0.6f + Noise(r) * 0.5f) * Exp(t, 0.003f);
            }
            return Normalize(s, 0.5f);
        }

        /// <summary>Boucle de frottement de compresse.</summary>
        public static float[] RubLoop(int seed)
        {
            var r = new Random(seed);
            var s = Buf(1.2f);
            float lp = 0f, hpPrev = 0f, hp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float w = Noise(r);
                hp = 0.9f * (hp + w - hpPrev); hpPrev = w;
                lp += 0.3f * (hp - lp);
                float wob = 0.6f + 0.4f * (float)Math.Abs(Math.Sin(Math.PI * 5 * t)); // 5 aller-retours par boucle
                float bubbles = r.NextDouble() < 0.002 ? 0.6f : 0f;
                s[i] = lp * wob + bubbles * Noise(r);
            }
            return Normalize(s, 0.4f);
        }

        /// <summary>Pansement qu'on décolle de son papier.</summary>
        public static float[] TapeRip(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.42f);
            float hpPrev = 0f, hp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float density = 0.02f + 0.25f * (t / 0.42f);
                float w = r.NextDouble() < density ? Noise(r) * 1.5f : Noise(r) * 0.1f;
                hp = 0.75f * (hp + w - hpPrev); hpPrev = w;
                float env = Math.Min(1f, t / 0.05f) * (t > 0.36f ? Exp(t - 0.36f, 0.015f) : 1f);
                s[i] = hp * env;
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>Doigt qui lisse le pansement : petite tape feutrée.</summary>
        public static float[] Press(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.1f);
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                lp += 0.12f * (Noise(r) - lp);
                s[i] = (lp * 2f + Sin(140, t) * 0.4f) * Exp(t, 0.02f) * Math.Min(1f, t / 0.002f);
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>Comprimé dans le pilulier en plastique.</summary>
        public static float[] Clink(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.16f);
            float f1 = 2900f + (float)r.NextDouble() * 400f, f2 = 4700f + (float)r.NextDouble() * 500f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float hit = Sin(f1, t) * Exp(t, 0.025f) + Sin(f2, t) * Exp(t, 0.012f) * 0.6f + Noise(r) * Exp(t, 0.0015f);
                float bounce = t > 0.06f ? (Sin(f1 * 1.03f, t) * Exp(t - 0.06f, 0.015f) * 0.4f) : 0f;
                s[i] = hit + bounce;
            }
            return Normalize(s, 0.55f);
        }

        /// <summary>Quelques comprimés qui s'entrechoquent.</summary>
        public static float[] Rattle(int seed)
        {
            var r = new Random(seed);
            var s = Buf(0.3f);
            for (int k = 0; k < 6; k++)
            {
                int start = (int)(r.NextDouble() * 0.2 * Rate);
                float f = 2500f + (float)r.NextDouble() * 2500f;
                float a = 0.4f + (float)r.NextDouble() * 0.6f;
                for (int i = 0; i < Rate * 0.05f && start + i < s.Length; i++)
                {
                    float t = i / (float)Rate;
                    s[start + i] += a * (Sin(f, t) * Exp(t, 0.01f) + Noise(r) * Exp(t, 0.001f) * 0.5f);
                }
            }
            return Normalize(s, 0.45f);
        }

        /// <summary>Validation : deux notes de clochette, douces et un peu mélancoliques.</summary>
        public static float[] Success()
        {
            var s = Buf(1.6f);
            double[] notes = { 659.25, 987.77, 1318.5 }; // mi5, si5, mi6
            float[] starts = { 0f, 0.13f, 0.26f };
            for (int n = 0; n < notes.Length; n++)
                for (int i = (int)(starts[n] * Rate); i < s.Length; i++)
                {
                    float t = i / (float)Rate - starts[n];
                    float env = Math.Min(1f, t / 0.004f) * Exp(t, 0.45f);
                    s[i] += (Sin(notes[n], t) + 0.25f * Sin(notes[n] * 2.76, t) * Exp(t, 0.12f) + 0.1f * Sin(notes[n] * 4.1, t) * Exp(t, 0.05f)) * env * (n == 2 ? 0.6f : 0.8f);
                }
            return Normalize(s, 0.55f);
        }

        /// <summary>Erreur : bourdonnement sourd et dissonant.</summary>
        public static float[] Fail()
        {
            var s = Buf(0.5f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Math.Min(1f, t / 0.01f) * Exp(t, 0.18f);
                float a = Math.Sign(Sin(98, t)) * 0.3f + Sin(98, t);
                float b = Sin(104, t) * 0.8f + Sin(147, t) * 0.3f;
                s[i] = (a + b) * env;
            }
            // passe-bas pour adoucir le carré
            float lp = 0f;
            for (int i = 0; i < s.Length; i++) { lp += 0.15f * (s[i] - lp); s[i] = lp; }
            return Normalize(s, 0.55f);
        }

        /// <summary>Moniteur cardiaque en boucle (72 bpm) : bip court et pur.</summary>
        public static float[] MonitorLoop()
        {
            float period = 60f / 72f;
            var s = Buf(period * 4f);
            for (int b = 0; b < 4; b++)
            {
                int start = (int)(b * period * Rate);
                for (int i = 0; i < Rate * 0.11f; i++)
                {
                    float t = i / (float)Rate;
                    float env = Math.Min(1f, t / 0.004f) * (t > 0.09f ? Exp(t - 0.09f, 0.006f) : 1f);
                    s[start + i] += (Sin(988, t) + 0.15f * Sin(1976, t)) * env;
                }
            }
            return Normalize(s, 0.35f);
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
