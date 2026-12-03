using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Boîte à outils pour transformer de vrais enregistrements (Freesound, CC0) en sons de jeu :
    /// lecture d'un clip importé, analyse (enveloppe, attaques, hauteur), découpe, fondus, boucles sans couture.
    /// Tout est ramené en mono 44,1 kHz, comme les sons synthétisés.
    /// </summary>
    public static class MowtowAudioCutter
    {
        private const int Rate = MowtowAudioSynth.Rate;

        /// <summary>Marque posée sur l'importeur d'un WAV tiré d'un vrai enregistrement : les builders ne l'écrasent plus.</summary>
        public const string RealTag = "mowtow:real";

        // ------------------------------------------------------------------ Lecture

        /// <summary>Échantillons mono 44,1 kHz d'un clip du projet (MP3, WAV, AIFF...).</summary>
        public static float[] Load(string assetPath)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(assetPath);
            if (importer == null) throw new ArgumentException($"[Mowtow] Clip introuvable : {assetPath}");
            var s = importer.defaultSampleSettings;
            if (s.loadType != AudioClipLoadType.DecompressOnLoad || !importer.forceToMono)
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = s;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            if (clip.channels > 1)
            {
                var mono = new float[clip.samples];
                for (int i = 0; i < mono.Length; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < clip.channels; c++) sum += data[i * clip.channels + c];
                    mono[i] = sum / clip.channels;
                }
                data = mono;
            }
            return clip.frequency == Rate ? data : Resample(data, clip.frequency, Rate);
        }

        private static float[] Resample(float[] src, int from, int to)
        {
            var dst = new float[(int)((long)src.Length * to / from)];
            double step = (double)from / to;
            for (int i = 0; i < dst.Length; i++)
            {
                double p = i * step;
                int a = (int)p;
                float f = (float)(p - a);
                float x0 = src[Math.Min(a, src.Length - 1)], x1 = src[Math.Min(a + 1, src.Length - 1)];
                dst[i] = x0 + (x1 - x0) * f;
            }
            return dst;
        }

        // ------------------------------------------------------------------ Analyse

        /// <summary>
        /// Résumé texte d'un son : durée, crête, enveloppe RMS (un chiffre 0-9 par pas), attaques détectées.
        /// Sert à choisir les points de coupe sans pouvoir écouter.
        /// </summary>
        public static string Analyze(string assetPath, float step = 0.1f, bool pitch = false)
        {
            var s = Load(assetPath);
            var sb = new StringBuilder();
            float peak = s.Length > 0 ? s.Max(Math.Abs) : 0f;
            sb.Append($"{System.IO.Path.GetFileName(assetPath)}  {s.Length / (float)Rate:0.00}s  crête {Db(peak):0.0} dB\n");

            int win = Mathf.Max(1, (int)(step * Rate));
            var rms = new List<float>();
            for (int i = 0; i + win <= s.Length; i += win) rms.Add(Rms(s, i, win));
            float maxRms = rms.Count > 0 ? rms.Max() : 1e-6f;
            // 0 = -60 dB sous le max, 9 = max
            sb.Append("env: ");
            foreach (float r in rms) sb.Append(Mathf.Clamp(Mathf.RoundToInt(9f + Db(r / maxRms) / 60f * 9f), 0, 9));
            sb.Append('\n');

            sb.Append("attaques: ");
            sb.Append(string.Join(" ", Onsets(s).Select(t => t.ToString("0.00"))));
            sb.Append('\n');

            if (pitch)
            {
                sb.Append("hauteur (Hz, toutes les 0,25 s): ");
                for (float t = 0f; t + 0.2f < s.Length / (float)Rate; t += 0.25f)
                    sb.Append(Mathf.RoundToInt(Pitch(s, (int)(t * Rate), (int)(0.2f * Rate), 25f, 400f))).Append(' ');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Temps (s) des attaques : montée brusque de l'énergie sur 10 ms.</summary>
        public static List<float> Onsets(float[] s, float thresholdDb = 9f, float minGap = 0.12f)
        {
            int win = Rate / 100;
            var e = new List<float>();
            for (int i = 0; i + win <= s.Length; i += win) e.Add(Rms(s, i, win));
            float floor = Percentile(e, 0.3f);
            float max = e.Count > 0 ? e.Max() : 0f;
            var result = new List<float>();
            float last = -10f;
            for (int i = 3; i < e.Count; i++)
            {
                float before = (e[i - 1] + e[i - 2] + e[i - 3]) / 3f + 1e-6f;
                float t = i * win / (float)Rate;
                if (Db(e[i] / before) > thresholdDb && e[i] > floor * 2f && e[i] > max * 0.08f && t - last > minGap)
                {
                    result.Add(t);
                    last = t;
                }
            }
            return result;
        }

        /// <summary>Fréquence fondamentale par autocorrélation (0 si rien de net).</summary>
        public static float Pitch(float[] s, int start, int len, float minHz, float maxHz)
        {
            if (start + len > s.Length) return 0f;
            int minLag = (int)(Rate / maxHz), maxLag = (int)(Rate / minHz);
            float best = 0f; int bestLag = 0;
            float energy = 0f;
            for (int i = 0; i < len; i++) energy += s[start + i] * s[start + i];
            if (energy < 1e-6f) return 0f;
            for (int lag = minLag; lag <= maxLag && start + len + lag < s.Length; lag++)
            {
                float c = 0f;
                for (int i = 0; i < len; i += 2) c += s[start + i] * s[start + i + lag];
                if (c > best) { best = c; bestLag = lag; }
            }
            return best / (energy * 0.5f) > 0.3f && bestLag > 0 ? Rate / (float)bestLag : 0f;
        }

        /// <summary>
        /// Hauteur robuste aux erreurs d'octave : on garde le plus petit décalage dont la corrélation
        /// atteint 85 % de la meilleure (le fondamental, pas un sous-multiple).
        /// </summary>
        public static float PitchFirstPeak(float[] s, int start, int len, float minHz, float maxHz)
        {
            if (start + len + (int)(Rate / minHz) >= s.Length) return 0f;
            int minLag = (int)(Rate / maxHz), maxLag = (int)(Rate / minHz);
            var c = new float[maxLag + 1];
            float energy = 0f, best = 0f;
            for (int i = 0; i < len; i++) energy += s[start + i] * s[start + i];
            if (energy < 1e-6f) return 0f;
            for (int lag = minLag; lag <= maxLag; lag++)
            {
                float sum = 0f;
                for (int i = 0; i < len; i += 2) sum += s[start + i] * s[start + i + lag];
                c[lag] = sum;
                best = Mathf.Max(best, sum);
            }
            if (best / (energy * 0.5f) < 0.3f) return 0f;
            for (int lag = minLag + 1; lag < maxLag; lag++)
                if (c[lag] >= best * 0.85f && c[lag] >= c[lag - 1] && c[lag] >= c[lag + 1]) return Rate / (float)lag;
            return 0f;
        }

        /// <summary>Plages (début, durée, Hz) où la hauteur reste stable à ±<paramref name="tolerance"/> pendant au moins <paramref name="minLength"/> s.</summary>
        public static List<(float start, float length, float hz)> StableSegments(float[] s, float minHz, float maxHz, float minLength, float tolerance = 0.04f)
        {
            var lp = LowPass(s, maxHz * 3f);
            const float hop = 0.1f;
            var track = new List<float>();
            for (float t = 0f; t + 0.25f < s.Length / (float)Rate; t += hop)
                track.Add(PitchFirstPeak(lp, (int)(t * Rate), (int)(0.15f * Rate), minHz, maxHz));
            var result = new List<(float, float, float)>();
            int a = 0;
            while (a < track.Count)
            {
                if (track[a] <= 0f) { a++; continue; }
                int b = a + 1;
                float sum = track[a];
                while (b < track.Count && track[b] > 0f && Mathf.Abs(track[b] - sum / (b - a)) / (sum / (b - a)) < tolerance) { sum += track[b]; b++; }
                float len = (b - a) * hop;
                if (len >= minLength) result.Add((a * hop, len, sum / (b - a)));
                a = b;
            }
            return result;
        }

        // ------------------------------------------------------------------ Transformations

        /// <summary>Extrait [start, start+length] (s), avec fondus (s).</summary>
        public static float[] Cut(float[] s, float start, float length, float fadeIn = 0.005f, float fadeOut = 0.02f)
        {
            int a = Mathf.Clamp((int)(start * Rate), 0, s.Length);
            int n = Mathf.Clamp((int)(length * Rate), 0, s.Length - a);
            var o = new float[n];
            Array.Copy(s, a, o, 0, n);
            Fade(o, fadeIn, fadeOut);
            return o;
        }

        public static void Fade(float[] o, float fadeIn, float fadeOut)
        {
            int fi = Mathf.Min((int)(fadeIn * Rate), o.Length / 2), fo = Mathf.Min((int)(fadeOut * Rate), o.Length / 2);
            for (int i = 0; i < fi; i++) o[i] *= i / (float)fi;
            for (int i = 0; i < fo; i++) o[o.Length - 1 - i] *= i / (float)fo;
        }

        /// <summary>Boucle sans couture : la fin est fondue (puissance constante) dans le début.</summary>
        public static float[] Loop(float[] s, float start, float length, float crossfade = 0.25f)
        {
            int a = (int)(start * Rate), n = (int)(length * Rate), x = (int)(crossfade * Rate);
            if (a + n + x > s.Length) throw new ArgumentException("[Mowtow] Boucle hors du son source.");
            var o = new float[n];
            Array.Copy(s, a, o, 0, n);
            // Les x échantillons qui suivent la boucle se fondent dans son début
            for (int i = 0; i < x; i++)
            {
                float t = i / (float)x;
                o[i] = o[i] * Mathf.Sin(t * Mathf.PI * 0.5f) + s[a + n + i] * Mathf.Cos(t * Mathf.PI * 0.5f);
            }
            return o;
        }

        /// <summary>Passe-haut simple (enlève le grondement de micro / la manipulation).</summary>
        public static float[] HighPass(float[] s, float hz)
        {
            float rc = 1f / (2f * Mathf.PI * hz), dt = 1f / Rate, k = rc / (rc + dt);
            var o = new float[s.Length];
            float prevIn = 0f, prevOut = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                prevOut = k * (prevOut + s[i] - prevIn);
                prevIn = s[i];
                o[i] = prevOut;
            }
            return o;
        }

        /// <summary>Passe-bas simple (adoucit un son trop sifflant).</summary>
        public static float[] LowPass(float[] s, float hz)
        {
            float rc = 1f / (2f * Mathf.PI * hz), dt = 1f / Rate, k = dt / (rc + dt);
            var o = new float[s.Length];
            float y = 0f;
            for (int i = 0; i < s.Length; i++) { y += k * (s[i] - y); o[i] = y; }
            return o;
        }

        /// <summary>Normalise la crête à <paramref name="peakDb"/> (dBFS).</summary>
        public static float[] Normalize(float[] s, float peakDb)
        {
            float peak = s.Length > 0 ? s.Max(Math.Abs) : 0f;
            if (peak < 1e-6f) return s;
            float k = Mathf.Pow(10f, peakDb / 20f) / peak;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }

        /// <summary>Normalise le niveau moyen (RMS) : pour les boucles d'ambiance, plus homogène qu'une crête.</summary>
        public static float[] NormalizeRms(float[] s, float rmsDb, float ceilingDb = -1f)
        {
            float r = Rms(s, 0, s.Length);
            if (r < 1e-6f) return s;
            float k = Mathf.Pow(10f, rmsDb / 20f) / r;
            float peak = s.Max(Math.Abs) * k, ceiling = Mathf.Pow(10f, ceilingDb / 20f);
            if (peak > ceiling) k *= ceiling / peak;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }

        /// <summary>Accélère (factor &gt; 1) ou ralentit le son : hauteur et durée changent ensemble, comme une bande.</summary>
        public static float[] Speed(float[] s, float factor) => Resample(s, Mathf.RoundToInt(Rate * factor), Rate);

        /// <summary>Additionne <paramref name="b"/> (gain <paramref name="gainB"/>) dans <paramref name="a"/> à partir de <paramref name="offset"/> s.</summary>
        public static float[] Mix(float[] a, float[] b, float gainB = 1f, float offset = 0f)
        {
            int o = (int)(offset * Rate);
            var r = new float[Math.Max(a.Length, o + b.Length)];
            Array.Copy(a, r, a.Length);
            for (int i = 0; i < b.Length; i++) r[o + i] += b[i] * gainB;
            return r;
        }

        public static float[] Concat(params float[][] parts)
        {
            var o = new float[parts.Sum(p => p.Length)];
            int i = 0;
            foreach (var p in parts) { Array.Copy(p, 0, o, i, p.Length); i += p.Length; }
            return o;
        }

        /// <summary>Écrit le WAV et le marque comme « vrai son » (les builders ne le régénèrent plus).</summary>
        public static void Save(string path, float[] samples, bool loop)
        {
            MowtowAudioSynth.WriteWav(path, samples, force: true);
            AssetDatabase.ImportAsset(path);
            var imp = AssetImporter.GetAtPath(path);
            if (imp != null && imp.userData != RealTag)
            {
                imp.userData = RealTag;
                imp.SaveAndReimport();
            }
            MowtowJ0Builder.ConfigureClip(path, loop);
        }

        // ------------------------------------------------------------------ Utilitaires

        public static float Rms(float[] s, int start, int len)
        {
            double sum = 0;
            int end = Math.Min(s.Length, start + len);
            for (int i = start; i < end; i++) sum += s[i] * s[i];
            return end > start ? (float)Math.Sqrt(sum / (end - start)) : 0f;
        }

        private static float Db(float x) => 20f * Mathf.Log10(Mathf.Max(x, 1e-6f));

        private static float Percentile(List<float> v, float p)
        {
            if (v.Count == 0) return 0f;
            var sorted = v.OrderBy(x => x).ToList();
            return sorted[Mathf.Clamp((int)(p * sorted.Count), 0, sorted.Count - 1)];
        }
    }
}
