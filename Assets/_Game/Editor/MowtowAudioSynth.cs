using System;
using System.IO;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Synthèse de sons placeholder (pas, clics, bourdonnements) écrits en WAV.
    /// À remplacer par de vrais enregistrements plus tard : les prefabs pointent juste vers les clips.
    /// </summary>
    public static class MowtowAudioSynth
    {
        public const int Rate = 44100;

        public static float[] Footstep(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.22f);
            var s = new float[n];
            float lp = 0f, hpPrev = 0f, hpOut = 0f;
            float thumpFreq = 70f + (float)rng.NextDouble() * 25f;
            float grit = 0.6f + (float)rng.NextDouble() * 0.4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.22f * (white - lp);
                hpOut = 0.92f * (hpOut + white - hpPrev); hpPrev = white;
                float attack = Math.Min(1f, t / 0.002f);
                float body = lp * (float)Math.Exp(-t / 0.035f) * 1.4f;
                float scuff = hpOut * (float)Math.Exp(-Math.Max(0f, t - 0.015f) / 0.05f) * 0.12f * grit;
                float thump = (float)Math.Sin(2 * Math.PI * thumpFreq * t) * (float)Math.Exp(-t / 0.04f) * 0.55f;
                s[i] = attack * (body + scuff + thump);
            }
            return Normalize(s, 0.8f);
        }

        public static float[] Landing(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.4f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.15f * (white - lp);
                float attack = Math.Min(1f, t / 0.003f);
                float thump = (float)Math.Sin(2 * Math.PI * (55f - t * 40f) * t) * (float)Math.Exp(-t / 0.09f);
                float body = lp * (float)Math.Exp(-t / 0.07f) * 1.6f;
                s[i] = attack * (thump + body);
            }
            return Normalize(s, 0.9f);
        }

        public static float[] SwitchClick(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.12f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float a = ClickAt(t, 0f, 2600f, noise);
                float b = ClickAt(t, 0.035f, 1500f, noise) * 0.6f;
                s[i] = a + b;
            }
            return Normalize(s, 0.7f);
        }

        private static float ClickAt(float t, float start, float freq, float noise)
        {
            float u = t - start;
            if (u < 0f) return 0f;
            return (float)Math.Sin(2 * Math.PI * freq * u) * (float)Math.Exp(-u / 0.006f)
                 + (float)Math.Sin(2 * Math.PI * freq * 0.37f * u) * (float)Math.Exp(-u / 0.012f) * 0.6f
                 + noise * (float)Math.Exp(-u / 0.0025f) * 0.8f;
        }

        public static float[] SoftInteract(int seed)
        {
            var rng = new Random(seed);
            int n = (int)(Rate * 0.32f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float cutoff = 0.05f + 0.25f * (t / 0.32f);
                lp += cutoff * (white - lp);
                float env = (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.3f));
                float latch = (float)Math.Sin(2 * Math.PI * 1100f * Math.Max(0f, t - 0.22f)) * (t > 0.22f ? (float)Math.Exp(-(t - 0.22f) / 0.01f) : 0f);
                s[i] = lp * env * 0.9f + latch * 0.5f;
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>Bourdonnement de néon 100 Hz, bouclable (nombre entier de périodes).</summary>
        public static float[] NeonBuzz(int seed)
        {
            var rng = new Random(seed);
            int n = Rate * 2;
            var s = new float[n];
            float[] harm = { 1f, 0.55f, 0.4f, 0.22f, 0.18f, 0.1f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int h = 0; h < harm.Length; h++) v += (float)Math.Sin(2 * Math.PI * 100f * (h + 1) * t) * harm[h];
                v = (float)Math.Tanh(v * 1.6f);
                float crackle = rng.NextDouble() < 0.0006 ? ((float)rng.NextDouble() * 2f - 1f) * 0.8f : 0f;
                s[i] = v * 0.35f + ((float)rng.NextDouble() * 2f - 1f) * 0.02f + crackle;
            }
            return Normalize(s, 0.5f);
        }

        /// <summary>Ambiance de pièce (souffle grave + ronflement électrique), bouclage par fondu.</summary>
        public static float[] RoomTone(int seed)
        {
            var rng = new Random(seed);
            int n = Rate * 8;
            int fade = Rate;
            var raw = new float[n + fade];
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.03f * (white - lp1);
                lp2 += 0.004f * (white - lp2);
                float hum = (float)Math.Sin(2 * Math.PI * 50f * t) * 0.04f + (float)Math.Sin(2 * Math.PI * 150f * t) * 0.012f;
                float swell = 0.7f + 0.3f * (float)Math.Sin(2 * Math.PI * t / 4f);
                raw[i] = lp1 * 1.5f * swell + lp2 * 4f + hum;
            }
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                s[i] = raw[i] * k + raw[n + i] * (1f - k);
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

        /// <summary>
        /// Écrit un WAV mono 16 bits. Un son remplacé par un vrai enregistrement (voir <see cref="MowtowAudioCutter"/>)
        /// n'est jamais écrasé par sa version synthétique, sauf <paramref name="force"/>.
        /// </summary>
        public static void WriteWav(string path, float[] samples, bool force = false)
        {
            if (!force && UnityEditor.AssetImporter.GetAtPath(path)?.userData == MowtowAudioCutter.RealTag) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var fs = new FileStream(path, FileMode.Create);
            using var bw = new BinaryWriter(fs);
            int dataSize = samples.Length * 2;
            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataSize);
            bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(Rate);
            bw.Write(Rate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataSize);
            foreach (float v in samples) bw.Write((short)(Math.Max(-1f, Math.Min(1f, v)) * 32767f));
        }
    }
}
