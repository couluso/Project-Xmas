using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mowtow.Audio;
using Mowtow.Care;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Night;
using Mowtow.Player;
using Mowtow.UI;
using Mowtow.Vehicles;
using Mowtow.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Jalon J4 : la Nuit 1 complète dans une seule scène (Night01).
    /// Maison (salon/cuisine en désordre) → cour avec la R7 → route de campagne (une silhouette) → clinique :
    /// hall, couloir, 3 chambres dont les soins sont tirés au hasard → réveil en fin de service → retour à moto → fondu.
    /// Tout est posé dans la scène (GameObjects et prefabs réglables dans l'Inspector).
    /// Repère : +Z vers le nord. La maison est à l'origine, la clinique au bout de la route.
    /// </summary>
    public static class MowtowJ4Builder
    {
        private const string Root = "Assets/_Game";
        private const string AudioDir = Root + "/Audio/Placeholder/Night";
        private const string PrefabDir = Root + "/Prefabs";
        private const string ScenePath = Root + "/Scenes/Night01.unity";

        // Clinique : façade sud (porte d'entrée) au bout de la route
        private static readonly Vector3 ClinicOrigin = new Vector3(280f, 0f, 770f);
        private static readonly Vector3 RoadEnd = new Vector3(280f, 0f, 744f);
        [MenuItem("Mowtow/Builders/J4 - Construire la Nuit 1")]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Mowtow J4", "La scène Night01 existe déjà. La reconstruire ?", "Reconstruire", "Annuler")) return;
            Build();
        }

        public static void Build()
        {
            Directory.CreateDirectory(AudioDir);
            AssetDatabase.Refresh();
            var models = RoomDefs.Where(r => r.Model != null).Select(r => r.Model).Distinct().ToArray();
            var beds = models.ToDictionary(n => n, MowtowJ2Builder.BuildPatientBed);
            var seated = models.ToDictionary(n => n, MowtowPatientBuilder.LoadSeated);
            var a = BuildAudio();
            var m = BuildMaterials();
            var objectivePrefab = BuildObjectiveHud();
            var phonePrefab = BuildPhone(a);
            var watcherPrefab = BuildWatcherPrefab(m);
            AssetDatabase.SaveAssets();
            BuildScene(beds, seated, a, m, objectivePrefab, phonePrefab, watcherPrefab);
            Debug.Log("[Mowtow] J4 : Night01 construite.");
        }

        // ------------------------------------------------------------------ Audio

        private class A
        {
            public AudioClip Alarm, RoomTone, Crickets, Fridge, Step, Ding, LiftHum, Slide, Stamp, Flip, Paper, Click, Success, Fail,
                Marker, Screech, LiftMusic, CabOpen, CabClose, Buzz;
            public AudioClip[] Rustle;
        }

        private static A BuildAudio()
        {
            string alarm = AudioDir + "/sfx_alarm_clock.wav";
            string fridge = AudioDir + "/amb_fridge_hum_loop.wav";
            MowtowAudioSynth.WriteWav(alarm, AlarmClock());
            MowtowAudioSynth.WriteWav(fridge, FridgeHum(5));
            string ding = AudioDir + "/sfx_elevator_ding.wav", hum = AudioDir + "/amb_elevator_hum_loop.wav", slide = AudioDir + "/sfx_elevator_doors.wav";
            string stamp = AudioDir + "/sfx_stamp.wav", flip = AudioDir + "/sfx_page_flip.wav";
            MowtowAudioSynth.WriteWav(ding, Ding());
            MowtowAudioSynth.WriteWav(hum, LiftHum(9));
            MowtowAudioSynth.WriteWav(slide, Noise(11, 1.1f, 900f, 0.25f, 0.15f, 0.4f));
            MowtowAudioSynth.WriteWav(stamp, Stamp(3));
            MowtowAudioSynth.WriteWav(flip, Noise(21, 0.32f, 3200f, 0.02f, 0.25f, 0.5f));
            string marker = AudioDir + "/sfx_marker_loop.wav", screech = AudioDir + "/sfx_watcher_screech.wav", music = AudioDir + "/mus_elevator_loop.wav";
            string cabOpen = AudioDir + "/sfx_cabinet_open.wav", cabClose = AudioDir + "/sfx_cabinet_close.wav";
            MowtowAudioSynth.WriteWav(marker, MarkerSqueak(41));
            MowtowAudioSynth.WriteWav(screech, Screech(43));
            MowtowAudioSynth.WriteWav(music, ElevatorMusic());
            MowtowAudioSynth.WriteWav(cabOpen, Cabinet(47, true));
            MowtowAudioSynth.WriteWav(cabClose, Cabinet(53, false));
            string buzz = AudioDir + "/sfx_phone_buzz.wav";
            MowtowAudioSynth.WriteWav(buzz, Buzz(59));
            var rustle = Enumerable.Range(0, 4).Select(i => AudioDir + $"/sfx_run_undergrowth_{i + 1:00}.wav").ToArray();
            for (int i = 0; i < rustle.Length; i++) MowtowAudioSynth.WriteWav(rustle[i], RunStep(61 + i));
            AssetDatabase.Refresh();
            foreach (var c in new[] { screech, cabOpen, cabClose, buzz }.Concat(rustle)) B.ConfigureClip(c, false);
            B.ConfigureClip(marker, true);
            B.ConfigureClip(music, true);
            B.ConfigureClip(alarm, false);
            B.ConfigureClip(fridge, true);
            foreach (var c in new[] { ding, slide, stamp, flip }) B.ConfigureClip(c, false);
            B.ConfigureClip(hum, true);
            AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return new A
            {
                Ding = Clip(ding), LiftHum = Clip(hum), Slide = Clip(slide), Stamp = Clip(stamp), Flip = Clip(flip),
                Marker = Clip(marker), Screech = Clip(screech), LiftMusic = Clip(music), CabOpen = Clip(cabOpen), CabClose = Clip(cabClose), Buzz = Clip(buzz), Rustle = rustle.Select(Clip).ToArray(),
                Paper = Clip(Root + "/Audio/Placeholder/Care/sfx_iv_bag_crinkle.wav"),
                Click = Clip(Root + "/Audio/Placeholder/sfx_switch_click.wav"),
                Success = Clip(Root + "/Audio/Placeholder/Care/sfx_care_success.wav"),
                Fail = Clip(Root + "/Audio/Placeholder/Care/sfx_care_fail.wav"),
                Alarm = AssetDatabase.LoadAssetAtPath<AudioClip>(alarm),
                Fridge = AssetDatabase.LoadAssetAtPath<AudioClip>(fridge),
                RoomTone = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/amb_room_tone_loop.wav"),
                Crickets = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/Bike/amb_crickets_loop.wav"),
                Step = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/sfx_footstep_concrete_02.wav"),
            };
        }

        /// <summary>Réveil numérique : 4 salves de « bip-bip-bip-bip » aigus.</summary>
        private static float[] AlarmClock()
        {
            int rate = MowtowAudioSynth.Rate;
            var s = new float[(int)(rate * 4.2f)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                float burst = t % 1.05f;            // une salve par seconde environ
                if (burst > 0.62f) continue;
                float beep = burst % 0.155f;        // 4 bips par salve
                if (beep > 0.085f) continue;
                float env = Mathf.Min(1f, beep / 0.004f) * Mathf.Min(1f, (0.085f - beep) / 0.006f);
                float tone = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 2730f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2730f * t) * 0.5f;
                s[i] = tone * env * 0.45f;
            }
            return s;
        }

        /// <summary>« Ding » d'ascenseur : deux notes de cloche qui s'éteignent.</summary>
        private static float[] Ding()
        {
            int rate = MowtowAudioSynth.Rate;
            var s = new float[(int)(rate * 1.6f)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                float a = Mathf.Exp(-t * 3.2f) * (Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2636f * t));
                float t2 = t - 0.28f;
                float b = t2 > 0f ? Mathf.Exp(-t2 * 2.6f) * (Mathf.Sin(2f * Mathf.PI * 1046f * t2) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2092f * t2)) : 0f;
                s[i] = (a + b) * 0.28f * Mathf.Min(1f, t / 0.003f);
            }
            return s;
        }

        /// <summary>Foulée de course dans les fourrés : appui sourd, feuilles et brindilles qui craquent.</summary>
        private static float[] RunStep(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * 0.32f);
            var s = new float[n];
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (noise - lp);
                hp = noise - prev; prev = noise;
                float thump = Mathf.Sin(2f * Mathf.PI * (60f + 30f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 22f) * 0.8f;
                float leaves = lp * Mathf.Exp(-t * 11f) * 0.55f;
                float twigs = rng.NextDouble() < 0.004 * Mathf.Exp(-t * 8f) ? hp * 2.5f : hp * 0.08f * Mathf.Exp(-t * 15f);
                s[i] = (thump + leaves + twigs) * Mathf.Min(1f, t / 0.004f) * 0.8f;
            }
            return s;
        }

        /// <summary>Téléphone en vibreur : deux bourdonnements du moteur, la coque qui frise sur la table.</summary>
        private static float[] Buzz(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * 1.05f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float local = t < 0.5f ? t : t - 0.55f;
                float env = local < 0f || local > 0.4f ? 0f : Mathf.Min(1f, local / 0.02f) * Mathf.Min(1f, (0.4f - local) / 0.03f);
                float motor = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 168f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 336f * t) * 0.3f;
                float rattle = ((float)rng.NextDouble() * 2f - 1f) * (Mathf.Sin(2f * Mathf.PI * 56f * t) > 0.5f ? 0.45f : 0.1f);
                lp += 0.35f * (motor + rattle - lp);
                s[i] = lp * env * 0.3f;
            }
            return s;
        }

        /// <summary>Moteur d'ascenseur : grondement grave et câbles qui frottent, bouclable.</summary>
        private static float[] LiftHum(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = rate * 4;
            var s = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float w = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.01f * (w - lp);
                lp2 += 0.15f * (w - lp2);
                s[i] = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.2f + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.07f + lp * 1.4f + lp2 * 0.03f;
            }
            return s;
        }

        /// <summary>Bruit filtré à enveloppe (portes qui coulissent, page qui tourne).</summary>
        private static float[] Noise(int seed, float duration, float cutoff, float attack, float release, float gain)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * duration);
            var s = new float[n];
            float k = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate), lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp += k * ((float)rng.NextDouble() * 2f - 1f - lp);
                float env = Mathf.Min(1f, t / attack) * Mathf.Min(1f, (duration - t) / release);
                s[i] = lp * env * gain * (0.8f + 0.2f * Mathf.Sin(t * 37f));
            }
            return s;
        }

        /// <summary>Tampon encreur : coup sourd et claquement du bois.</summary>
        private static float[] Stamp(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * 0.25f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp += 0.25f * ((float)rng.NextDouble() * 2f - 1f - lp);
                s[i] = (Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 40f) * 0.8f + lp * Mathf.Exp(-t * 90f) * 0.9f);
            }
            return s;
        }

        /// <summary>Feutre sur tableau blanc : frottement aigu et petits crissements irréguliers, bouclable.</summary>
        private static float[] MarkerSqueak(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = rate * 2;
            var s = new float[n];
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float w = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (w - lp);
                hp = lp - prev; prev = lp;  // souffle aigu
                // Le feutre « accroche » par à-coups : un crissement tonal qui glisse
                float stroke = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3.1f)), 3f);
                float squeak = Mathf.Sin(2f * Mathf.PI * (2300f + 400f * Mathf.Sin(t * 5.3f)) * t) * 0.18f * stroke;
                float env = Mathf.Min(1f, t / 0.02f) * Mathf.Min(1f, (2f - t) / 0.02f);
                s[i] = (hp * 0.9f * (0.4f + 0.6f * stroke) + squeak) * env * 0.6f;
            }
            return s;
        }

        /// <summary>
        /// Violons stridents « film d'horreur » : coups d'archet très aigus et dissonants (seconde mineure),
        /// répétés, puis une note tenue qui grimpe. Cordes = dents de scie à harmoniques limitées, ensemble
        /// légèrement désaccordé, vibrato, grain d'archet, petite réverbération.
        /// </summary>
        private static float[] Screech(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate;
            float dur = 3.6f;
            var dry = new float[(int)(rate * dur)];
            // (début, durée, note 1, note 2) : Ré#7/Mi7 puis Ré7/Ré#7, en alternance, puis la tenue
            var strokes = new (float start, float len, float f1, float f2)[]
            {
                (0f, 0.24f, 2489f, 2637f), (0.29f, 0.24f, 2349f, 2489f),
                (0.58f, 0.24f, 2489f, 2637f), (0.87f, 0.24f, 2349f, 2489f),
                (1.16f, 2.1f, 2637f, 2794f),
            };
            float[] detune = { 1f, 1.0047f, 0.9953f };
            var phase = new double[strokes.Length * 2 * detune.Length];
            float noiseLp = 0f, toneLp = 0f;
            for (int i = 0; i < dry.Length; i++)
            {
                float t = i / (float)rate;
                float sum = 0f;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                noiseLp += 0.35f * (noise - noiseLp);
                for (int j = 0; j < strokes.Length; j++)
                {
                    var st = strokes[j];
                    float local = t - st.start;
                    if (local < 0f || local > st.len + 0.2f) continue;
                    bool held = j == strokes.Length - 1;
                    float env = Mathf.Min(1f, local / 0.01f);
                    if (local > st.len) env *= Mathf.Exp(-(local - st.len) / 0.05f);
                    if (held) env *= Mathf.Exp(-local * 0.8f);
                    float accent = 1f + 0.7f * Mathf.Exp(-local * 25f); // attaque sforzando
                    float vib = 1f + 0.007f * Mathf.Sin(2f * Mathf.PI * 6.3f * t) * Mathf.Clamp01(local / 0.12f);
                    float glide = held ? 1f + 0.05f * local * local : 1f;
                    for (int n = 0; n < 2; n++)
                        for (int d = 0; d < detune.Length; d++)
                        {
                            int idx = (j * 2 + n) * detune.Length + d;
                            float f = (n == 0 ? st.f1 : st.f2) * detune[d] * vib * glide;
                            phase[idx] += f / rate;
                            double ph = 2.0 * System.Math.PI * phase[idx];
                            float saw = 0f;
                            for (int k = 1; k <= 5; k++) saw += (float)System.Math.Sin(k * ph) / k;
                            sum += saw * env * accent / (2 * detune.Length);
                        }
                    sum += noiseLp * env * accent * 0.12f; // grain d'archet
                }
                toneLp += 0.55f * (sum - toneLp);
                dry[i] = toneLp;
            }
            // Petite salle : quatre filtres en peigne
            var s = new float[dry.Length];
            int[] delays = { (int)(rate * 0.0297f), (int)(rate * 0.0371f), (int)(rate * 0.0411f), (int)(rate * 0.0437f) };
            var bufs = new float[delays.Length][];
            for (int c = 0; c < delays.Length; c++) bufs[c] = new float[delays[c]];
            float peak = 0f;
            for (int i = 0; i < dry.Length; i++)
            {
                float wet = 0f;
                for (int c = 0; c < delays.Length; c++)
                {
                    int k = i % delays[c];
                    float y = bufs[c][k];
                    bufs[c][k] = dry[i] + y * 0.72f;
                    wet += y;
                }
                s[i] = dry[i] + wet * 0.09f;
                peak = Mathf.Max(peak, Mathf.Abs(s[i]));
            }
            for (int i = 0; i < s.Length; i++) s[i] *= 0.9f / Mathf.Max(peak, 1e-4f);
            return s;
        }

        /// <summary>Musique d'ascenseur : petit bossa en accords doux (Fmaj7 Em7 Dm7 G7), légère dérive de bande, bouclable.</summary>
        private static float[] ElevatorMusic()
        {
            int rate = MowtowAudioSynth.Rate;
            float bar = 2.4f;
            int n = (int)(rate * bar * 4f);
            var s = new float[n];
            float[][] chords =
            {
                new[] { 174.6f, 220f, 261.6f, 329.6f },   // Fa maj7
                new[] { 164.8f, 196f, 246.9f, 293.7f },   // Mi m7
                new[] { 146.8f, 174.6f, 220f, 261.6f },   // Ré m7
                new[] { 196f, 246.9f, 293.7f, 349.2f },   // Sol 7
            };
            float[] bass = { 87.3f, 82.4f, 73.4f, 98f };
            int[] pattern = { 0, 2, 1, 3, 2, 1, 3, 2 }; // arpège en croches
            float eighth = bar / 8f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                int c = Mathf.Min(3, (int)(t / bar));
                float tb = t - c * bar;
                float wow = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 0.35f * t);
                float v = 0f;
                // Nappe tenue
                foreach (float f in chords[c]) v += Mathf.Sin(2f * Mathf.PI * f * wow * t) * 0.045f;
                // Vibraphone : arpège
                int step = (int)(tb / eighth);
                float te = tb - step * eighth;
                float note = chords[c][pattern[step % 8]] * 2f;
                v += (Mathf.Sin(2f * Mathf.PI * note * wow * te) + 0.25f * Mathf.Sin(4f * Mathf.PI * note * wow * te)) * Mathf.Exp(-te * 5f) * 0.11f;
                // Basse sur les temps 1 et 3
                float tq = tb % (bar / 2f);
                v += Mathf.Sin(2f * Mathf.PI * bass[c] * t) * Mathf.Exp(-tq * 3f) * 0.16f;
                s[i] = v * Mathf.Min(1f, t / 0.05f) * Mathf.Min(1f, (n / (float)rate - t) / 0.05f);
            }
            return s;
        }

        /// <summary>Porte de placard : petit déclic puis souffle du bois (ouverture), ou claquement sourd (fermeture).</summary>
        private static float[] Cabinet(int seed, bool open)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate;
            float dur = open ? 0.45f : 0.3f;
            var s = new float[(int)(rate * dur)];
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                lp += (open ? 0.08f : 0.2f) * ((float)rng.NextDouble() * 2f - 1f - lp);
                float click = t < 0.012f ? ((float)rng.NextDouble() * 2f - 1f) * (1f - t / 0.012f) * 0.6f : 0f;
                float body = open
                    ? lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur)) * 1.6f
                    : Mathf.Sin(2f * Mathf.PI * 120f * t) * Mathf.Exp(-t * 30f) * 0.7f + lp * Mathf.Exp(-t * 25f) * 1.2f;
                s[i] = (click + body) * 0.8f;
            }
            return s;
        }

        /// <summary>Ronronnement de frigo (50 Hz + harmoniques, souffle léger), bouclable.</summary>
        private static float[] FridgeHum(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = rate * 4;
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp += 0.02f * ((float)rng.NextDouble() * 2f - 1f - lp);
                s[i] = Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.18f
                     + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.06f + lp * 0.6f;
            }
            return s;
        }

        // ------------------------------------------------------------------ Matériaux

        private class Mt
        {
            public Material HouseWall, HouseFloor, Rug, Sofa, Blanket, Counter, Cabinet, Fridge, Cardboard, Can, ClothA, ClothB,
                Ceramic, TV, TVGlow, WindowWarm, Roof, ExtWall, Gravel, Grass, Asphalt, Line, Rail, Paper, Wood, Dark, Chrome,
                ClinicWall, ClinicFloor, ClinicCeiling, Curtain, ClinicExt, Sign, Glass, Plant, Deer, DeerDark, EyeShine, Helmet, Book,
                Steel, ChairPlastic, Locker, ButtonGlow, CardBlue, StampGreen, StampRed,
                Whiteboard, MarkerBlue, Watcher, WatcherEye, FridgeInside, Bottle, Display;
        }

        private static Mt BuildMaterials()
        {
            Material L(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/{n}.mat");
            return new Mt
            {
                HouseWall = B.Mat("M_HouseWall", B.Hex("B9A487"), 0.12f),
                HouseFloor = B.Mat("M_HouseFloor", B.Hex("5E412C"), 0.35f),
                Rug = B.Mat("M_Rug", B.Hex("6E3434"), 0.05f),
                Sofa = B.Mat("M_Sofa", B.Hex("3F4D5C"), 0.1f),
                Blanket = B.Mat("M_Blanket", B.Hex("A9814F"), 0.05f),
                Counter = B.Mat("M_KitchenCounter", B.Hex("CFC8B8"), 0.45f),
                Cabinet = B.Mat("M_KitchenCabinet", B.Hex("56634F"), 0.3f),
                Fridge = B.Mat("M_Fridge", B.Hex("D6D6D0"), 0.6f),
                Cardboard = B.Mat("M_Cardboard", B.Hex("A27A4C"), 0.05f),
                Can = B.Mat("M_Can", B.Hex("A31C1C"), 0.7f, 0.6f),
                ClothA = B.Mat("M_ClothBlue", B.Hex("2C3B58"), 0.05f),
                ClothB = B.Mat("M_ClothPink", B.Hex("8C3756"), 0.05f),
                Ceramic = B.Mat("M_Ceramic", B.Hex("E6E2D8"), 0.7f),
                TV = B.Mat("M_TVBody", B.Hex("121316"), 0.6f),
                TVGlow = B.Mat("M_TVScreen", B.Hex("0B1220"), 0.9f, 0f, B.Hex("3A5A9A") * 1.6f),
                WindowWarm = B.Mat("M_WindowWarm", B.Hex("3A2A18"), 0.9f, 0f, B.Hex("FFB45A") * 1.8f),
                Roof = B.Mat("M_Roof", B.Hex("3A2F2A"), 0.2f),
                ExtWall = B.Mat("M_HouseExterior", B.Hex("8A8274"), 0.1f),
                Gravel = L("M_Gravel"), Grass = L("M_Grass"), Asphalt = L("M_Asphalt"), Line = L("M_RoadLine"), Rail = L("M_Guardrail"),
                Paper = L("M_Paper"), Wood = L("M_DeskWood"), Dark = L("M_Dark"), Chrome = L("M_Chrome"),
                ClinicWall = L("M_ClinicWall"), ClinicFloor = L("M_ClinicLino"), ClinicCeiling = L("M_ClinicCeiling"), Curtain = L("M_Curtain"),
                ClinicExt = B.Mat("M_ClinicExterior", B.Hex("9DA39A"), 0.15f),
                Sign = B.Mat("M_ClinicSign", B.Hex("B8D8C0"), 0.6f, 0f, B.ClinicNeon * 0.6f),
                Glass = B.Mat("M_DarkGlass", B.Hex("0A1013"), 0.95f),
                Plant = B.Mat("M_Plant", B.Hex("2D4A2A"), 0.2f),
                Deer = B.Mat("M_Deer", B.Hex("6B4A30"), 0.1f),
                DeerDark = B.Mat("M_DeerDark", B.Hex("2E2218"), 0.1f),
                EyeShine = B.Mat("M_EyeShine", B.Hex("C8F0D0"), 0.9f, 0f, B.Hex("C8F0D0") * 3f),
                Helmet = B.Mat("M_Helmet", B.Hex("111114"), 0.85f, 0.2f),
                Steel = L("M_SteelTable"),
                ChairPlastic = B.Mat("M_ChairPlastic", B.Hex("3E5E66"), 0.35f),
                Locker = B.Mat("M_Locker", B.Hex("7C8A8E"), 0.4f, 0.3f),
                ButtonGlow = B.Mat("M_ButtonGlow", B.Hex("5A3A10"), 0.8f, 0f, B.Hex("FFB040") * 2.5f),
                CardBlue = B.Mat("M_CardBlue", B.Hex("B9CCDD"), 0.5f),
                StampGreen = B.Mat("M_StampGreen", B.Hex("2E6B3A"), 0.4f),
                StampRed = B.Mat("M_StampRed", B.Hex("8A1E1E"), 0.4f),
                Book = B.Mat("M_Book", B.Hex("1E3FAF"), 0.2f),
                Whiteboard = B.Mat("M_Whiteboard", B.Hex("F1F2EE"), 0.85f),
                MarkerBlue = B.Mat("M_MarkerBlue", B.Hex("1C3A8C"), 0.4f),
                Watcher = B.Mat("M_Watcher", B.Hex("0C0D0F"), 0.2f),
                WatcherEye = B.Mat("M_WatcherEye", B.Hex("F2F4E8"), 0.9f, 0f, B.Hex("E6F0DC") * 12f),
                FridgeInside = B.Mat("M_FridgeInside", B.Hex("E9EEF0"), 0.5f, 0f, B.Hex("E9EEF0") * 0.08f),
                Bottle = B.Mat("M_Bottle", B.Hex("3C6B3A"), 0.85f),
                Display = B.Mat("M_LiftDisplay", B.Hex("0A0806"), 0.8f),
            };
        }

        // ------------------------------------------------------------------ Prefabs propres à la nuit

        private static GameObject BuildObjectiveHud()
        {
            var root = new GameObject("ObjectiveHUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(48f, -44f);
            panel.sizeDelta = new Vector2(900f, 80f);
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            var bar = new GameObject("Accent", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(panel, false);
            bar.anchorMin = new Vector2(0f, 0.15f); bar.anchorMax = new Vector2(0f, 0.85f);
            bar.offsetMin = Vector2.zero; bar.offsetMax = new Vector2(4f, 0f);
            bar.gameObject.AddComponent<Image>().color = B.ClinicNeon * new Color(1, 1, 1, 0.8f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            var lr = labelGo.GetComponent<RectTransform>();
            lr.SetParent(panel, false);
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(20f, 0f); lr.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.fontSize = 30f;
            label.color = B.DirtyWhite;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.characterSpacing = 4f;
            label.raycastTarget = false;
            var sh = labelGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.75f);
            sh.effectDistance = new Vector2(2, -2);

            var hud = root.AddComponent<ObjectiveHUD>();
            B.Set(hud, "group", group);
            B.Set(hud, "panel", panel);
            B.Set(hud, "label", label);
            return B.SavePrefab(root, PrefabDir + "/UI/ObjectiveHUD.prefab");
        }

        /// <summary>
        /// Téléphone / menu pause : smartphone tenu en bas à droite de l'écran (façon Fears to Fathom), écran sombre,
        /// barre d'applis en bas (Patients, Nuit, Messages, Réglages). Notification de message en bas à droite quand il est rangé.
        /// → Prefabs/UI/Phone.prefab
        /// </summary>
        private static GameObject BuildPhone(A a)
        {
            // Rectangle arrondi découpable (9-slice) : rayon 48 px, bord de 56
            var round = UiTexture("T_Phone_Arrondi", 128, 128, (x, y) =>
            {
                const float R = 48f;
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - 64f) - (64f - R));
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - 64f) - (64f - R));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(R - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f));
            }, new Vector4(56f, 56f, 56f, 56f));
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject("Telephone", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120; // au-dessus des cartons noirs : Échap reste utilisable
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();

            RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 pos)
            {
                var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(parent, false);
                r.sizeDelta = size;
                r.anchoredPosition = pos;
                return r;
            }
            RectTransform Stretch(Transform parent, string name, float left, float bottom, float right, float top)
            {
                var r = Rect(parent, name, Vector2.zero, Vector2.zero);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
                return r;
            }
            RectTransform Top(Transform parent, string name, float height, float y)
            {
                var r = Rect(parent, name, new Vector2(0f, height), new Vector2(0f, y));
                r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
                return r;
            }
            Image Img(RectTransform r, Color c, Sprite sprite = null, float radiusScale = 0f)
            {
                var img = r.gameObject.AddComponent<Image>();
                img.color = c;
                img.sprite = sprite;
                img.raycastTarget = false;
                if (sprite == round) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = radiusScale > 0f ? radiusScale : 1f; }
                return img;
            }
            TextMeshProUGUI Txt(RectTransform r, string text, float size, Color c, TextAlignmentOptions align)
            {
                var t = r.gameObject.AddComponent<TextMeshProUGUI>();
                t.text = text; t.fontSize = size; t.color = c; t.alignment = align;
                t.raycastTarget = false;
                return t;
            }
            Button Btn(RectTransform r, Image target)
            {
                target.raycastTarget = true;
                var btn = r.gameObject.AddComponent<Button>();
                btn.targetGraphic = target;
                var cols = btn.colors; cols.highlightedColor = new Color(1.15f, 1.15f, 1.2f); cols.pressedColor = new Color(0.75f, 0.75f, 0.8f); btn.colors = cols;
                return btn;
            }
            Color text = B.Hex("E8EAF0"), grey = B.Hex("8B90A0"), blue = B.Hex("4C8DF6");

            // --- Contenu qui monte (assombrissement + téléphone)
            var content = Stretch(root.transform, "Contenu", 0f, 0f, 0f, 0f);
            var group = content.gameObject.AddComponent<CanvasGroup>();
            Img(Stretch(content, "Assombri", 0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.35f));

            const float W = 440f, H = 880f;
            var handset = Rect(content, "Combine", new Vector2(W, H), new Vector2(0f, -40f));
            handset.anchorMin = handset.anchorMax = new Vector2(0.74f, 0.5f);
            handset.localRotation = Quaternion.Euler(0f, 0f, -3f);
            Img(Rect(handset, "Ombre", new Vector2(W + 24f, H + 24f), new Vector2(14f, -18f)), new Color(0f, 0f, 0f, 0.5f), round, 0.85f);
            Img(Rect(handset, "Coque", new Vector2(W, H), Vector2.zero), B.Hex("2B2D33"), round, 0.85f);
            Img(Rect(handset, "Bouton_Volume", new Vector2(6f, 70f), new Vector2(-W / 2f - 2f, 200f)), B.Hex("1C1D21"));
            Img(Rect(handset, "Bouton_Veille", new Vector2(6f, 90f), new Vector2(W / 2f + 2f, 160f)), B.Hex("1C1D21"));
            var screen = Stretch(handset, "Ecran", 14f, 14f, 14f, 14f);
            Img(screen, B.Hex("0E1014"), round, 1.1f);
            Img(Top(screen, "Camera", 22f, -12f), Color.black, round, 4f).rectTransform.sizeDelta = new Vector2(-300f, 22f);

            // Barre d'état
            var clock = Txt(Rect(screen, "Heure", new Vector2(100f, 28f), new Vector2(34f, -10f)), "23:12", 17f, text, TextAlignmentOptions.Left);
            clock.fontStyle = FontStyles.Bold;
            clock.rectTransform.anchorMin = clock.rectTransform.anchorMax = clock.rectTransform.pivot = new Vector2(0f, 1f);
            var net = Txt(Rect(screen, "Reseau", new Vector2(60f, 28f), new Vector2(-70f, -10f)), "4G", 15f, text, TextAlignmentOptions.Right);
            net.rectTransform.anchorMin = net.rectTransform.anchorMax = net.rectTransform.pivot = Vector2.one;
            var battery = Rect(screen, "Batterie", new Vector2(30f, 14f), new Vector2(-30f, -17f));
            battery.anchorMin = battery.anchorMax = battery.pivot = Vector2.one;
            Img(battery, new Color(1f, 1f, 1f, 0.35f), round, 9f);
            var fill = Stretch(battery, "Charge", 2f, 2f, 9f, 2f);
            Img(fill, text, round, 12f);

            var title = Txt(Top(screen, "Titre", 48f, -44f), "Patients", 28f, text, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.margin = new Vector4(24f, 0f, 24f, 0f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;

            var pages = Stretch(screen, "Pages", 0f, 104f, 0f, 96f);

            // --- Barre d'applis
            var nav = Rect(screen, "Applis", new Vector2(0f, 84f), new Vector2(0f, 16f));
            nav.anchorMin = Vector2.zero; nav.anchorMax = new Vector2(1f, 0f); nav.pivot = new Vector2(0.5f, 0f);
            Img(Top(nav, "Separateur", 1f, 0f), new Color(1f, 1f, 1f, 0.08f));
            Img(Rect(screen, "Barre_Accueil", new Vector2(130f, 5f), new Vector2(0f, 9f)), new Color(1f, 1f, 1f, 0.45f), round, 10f)
                .rectTransform.anchorMin = new Vector2(0.5f, 0f);
            var navBar = screen.Find("Barre_Accueil") as RectTransform; navBar.anchorMax = navBar.anchorMin;
            string[] names = { "Patients", "Nuit", "Messages", "Réglages" };
            string[] glyphs = { "+", "", "…", "≡" };
            Color[] colors = { B.Hex("D0574B"), B.Hex("5466C4"), B.Hex("3FB45A"), B.Hex("70747F") };
            var appButtons = new List<(Button b, Image icon)>();
            GameObject badge = null; TextMeshProUGUI badgeText = null;
            for (int i = 0; i < 4; i++)
            {
                var cell = Rect(nav, "Appli_" + names[i], new Vector2(0f, 84f), Vector2.zero);
                cell.anchorMin = new Vector2(i / 4f, 0f); cell.anchorMax = new Vector2((i + 1) / 4f, 1f);
                cell.offsetMin = cell.offsetMax = Vector2.zero;
                var hit = Img(cell, new Color(1f, 1f, 1f, 0f));
                var icon = Img(Rect(cell, "Icone", new Vector2(40f, 40f), new Vector2(0f, 12f)), colors[i], round, 3.5f);
                var g = Txt(Rect(icon.rectTransform, "Symbole", new Vector2(40f, 40f), Vector2.zero), glyphs[i], 24f, Color.white, TextAlignmentOptions.Center);
                g.fontStyle = FontStyles.Bold;
                if (i == 1)
                {
                    // Lune : un disque blanc mordu par un disque de la couleur de l'icône
                    Img(Rect(icon.rectTransform, "Lune", new Vector2(22f, 22f), new Vector2(-2f, 0f)), Color.white, knob);
                    Img(Rect(icon.rectTransform, "Lune_Ombre", new Vector2(19f, 19f), new Vector2(5f, 4f)), colors[i], knob);
                }
                Txt(Rect(cell, "Nom", new Vector2(100f, 20f), new Vector2(0f, -22f)), names[i], 13f, grey, TextAlignmentOptions.Center);
                var btn = Btn(cell, hit);
                var cols = btn.colors; cols.highlightedColor = new Color(1f, 1f, 1f, 0.06f); cols.normalColor = Color.white; btn.colors = cols;
                if (i == 2)
                {
                    var bd = Rect(icon.rectTransform, "Pastille", new Vector2(22f, 22f), new Vector2(18f, 18f));
                    Img(bd, B.Hex("E5483B"), knob);
                    badgeText = Txt(Rect(bd, "Nombre", new Vector2(22f, 22f), Vector2.zero), "1", 13f, Color.white, TextAlignmentOptions.Center);
                    badgeText.fontStyle = FontStyles.Bold;
                    badge = bd.gameObject;
                }
                appButtons.Add((btn, icon));
            }

            // --- Pages texte
            TextMeshProUGUI TextPage(string name)
            {
                var page = Stretch(pages, name, 24f, 8f, 24f, 4f);
                var t = Txt(page, "", 18f, text, TextAlignmentOptions.TopLeft);
                t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = 18f;
                t.lineSpacing = 2f;
                return t;
            }
            var patientsText = TextPage("Page_Patients");
            var nightText = TextPage("Page_Nuit");

            // --- Messages : liste des conversations / conversation ouverte
            var pageMessages = Stretch(pages, "Page_Messages", 0f, 0f, 0f, 0f);
            var listView = Stretch(pageMessages, "Liste", 0f, 0f, 0f, 0f);
            listView.gameObject.AddComponent<RectMask2D>();
            var listContent = Top(listView, "Conversations", 0f, 0f);
            var row = Top(listContent, "Modele_Contact", 76f, 0f);
            var rowHit = Img(row, new Color(1f, 1f, 1f, 0f));
            var contactTemplate = Btn(row, rowHit);
            { var c = contactTemplate.colors; c.highlightedColor = new Color(1f, 1f, 1f, 0.05f); c.pressedColor = new Color(1f, 1f, 1f, 0.1f); contactTemplate.colors = c; }
            RectTransform Left(RectTransform parent, string name, Vector2 size, Vector2 pos)
            {
                var r = Rect(parent, name, size, pos);
                r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f);
                return r;
            }
            var avatar = Left(row, "Avatar", new Vector2(48f, 48f), new Vector2(20f, 0f));
            Img(avatar, B.Hex("5486C4"), knob);
            Txt(Rect(avatar, "Initiale", new Vector2(48f, 48f), Vector2.zero), "C", 22f, Color.white, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            var cname = Txt(Left(row, "Nom", new Vector2(220f, 26f), new Vector2(82f, 12f)), "Contact", 18f, text, TextAlignmentOptions.Left);
            cname.textWrappingMode = TextWrappingModes.NoWrap; cname.overflowMode = TextOverflowModes.Ellipsis;
            var time = Txt(Rect(row, "Heure", new Vector2(70f, 22f), new Vector2(-18f, 12f)), "23:00", 13f, grey, TextAlignmentOptions.Right);
            time.rectTransform.anchorMin = time.rectTransform.anchorMax = time.rectTransform.pivot = new Vector2(1f, 0.5f);
            var preview = Txt(Left(row, "Apercu", new Vector2(270f, 22f), new Vector2(82f, -13f)), "…", 14f, grey, TextAlignmentOptions.Left);
            preview.textWrappingMode = TextWrappingModes.NoWrap; preview.overflowMode = TextOverflowModes.Ellipsis;
            var dot = Rect(row, "Pastille", new Vector2(12f, 12f), new Vector2(-24f, -13f));
            dot.anchorMin = dot.anchorMax = new Vector2(1f, 0.5f);
            Img(dot, blue, knob);
            var sep = Rect(row, "Separateur", new Vector2(-82f, 1f), Vector2.zero);
            sep.anchorMin = new Vector2(0f, 0f); sep.anchorMax = new Vector2(1f, 0f); sep.pivot = new Vector2(0f, 0f);
            sep.anchoredPosition = new Vector2(82f, 0f);
            Img(sep, new Color(1f, 1f, 1f, 0.07f));

            var threadView = Stretch(pageMessages, "Conversation", 0f, 0f, 0f, 0f);
            var back = Rect(threadView, "Retour", new Vector2(120f, 34f), new Vector2(14f, 0f));
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0f, 1f);
            var backHit = Img(back, new Color(1f, 1f, 1f, 0f));
            Txt(Rect(back, "Texte", new Vector2(120f, 34f), Vector2.zero), "‹ Retour", 17f, blue, TextAlignmentOptions.Left);
            var backButton = Btn(back, backHit);
            var viewport = Stretch(threadView, "Fenetre", 0f, 0f, 0f, 40f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Img(viewport, new Color(1f, 1f, 1f, 0f)).raycastTarget = true;
            var bubbles = Top(viewport, "Bulles", 0f, 0f);
            var scroll = threadView.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = bubbles;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;
            var bubble = Rect(bubbles, "Modele_Bulle", new Vector2(200f, 40f), Vector2.zero);
            Img(bubble, B.Hex("33353F"), round, 2.8f);
            var btext = Txt(Stretch(bubble, "Texte", 14f, 8f, 14f, 8f), "", 16f, Color.white, TextAlignmentOptions.TopLeft);
            btext.textWrappingMode = TextWrappingModes.Normal;
            var stamp = Txt(Top(bubbles, "Modele_Heure", 26f, 0f), "23:00", 12f, grey, TextAlignmentOptions.Center);

            // --- Réglages = pause
            var pageSettings = Stretch(pages, "Page_Reglages", 0f, 0f, 0f, 0f);
            Txt(Top(pageSettings, "Sous_Titre", 30f, -4f), "La nuit attendra.", 16f, grey, TextAlignmentOptions.Left).margin = new Vector4(24f, 0f, 24f, 0f);
            Button Row(string label, float y, Color c)
            {
                var r = Top(pageSettings, "Bouton_" + label, 56f, y);
                r.offsetMin = new Vector2(20f, r.offsetMin.y); r.offsetMax = new Vector2(-20f, r.offsetMax.y);
                var img = Img(r, B.Hex("1E2027"), round, 3.2f);
                Txt(Stretch(r, "Texte", 20f, 0f, 20f, 0f), label, 19f, c, TextAlignmentOptions.Left);
                return Btn(r, img);
            }
            var resume = Row("Reprendre", -50f, text);
            var restart = Row("Recommencer la nuit", -116f, text);
            var quit = Row("Quitter", -182f, B.Hex("E5675C"));
            var help = Txt(Stretch(pageSettings, "Aide", 24f, 10f, 24f, 0f), "TAB : téléphone   ·   Échap : ranger", 14f, B.Hex("6A6F80"), TextAlignmentOptions.BottomLeft);

            // --- Notification (hors du groupe : visible téléphone rangé)
            var toastRect = Rect(root.transform, "Notification", new Vector2(380f, 104f), new Vector2(-40f, 40f));
            toastRect.anchorMin = toastRect.anchorMax = toastRect.pivot = new Vector2(1f, 0f);
            var toast = toastRect.gameObject.AddComponent<CanvasGroup>();
            toast.blocksRaycasts = false; toast.interactable = false;
            Img(toastRect, new Color(0.08f, 0.09f, 0.11f, 0.94f), round, 2.2f);
            var tIcon = Left(toastRect, "Icone", new Vector2(40f, 40f), new Vector2(16f, 0f));
            Img(tIcon, colors[2], round, 3.5f);
            Txt(Rect(tIcon, "Symbole", new Vector2(40f, 40f), Vector2.zero), glyphs[2], 24f, Color.white, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            var toastText = Txt(Stretch(toastRect, "Texte", 70f, 10f, 14f, 10f), "", 17f, text, TextAlignmentOptions.Left);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f; src.ignoreListenerPause = true; src.ignoreListenerVolume = true;

            var phone = root.AddComponent<Phone>();
            B.Set(phone, "group", group);
            B.Set(phone, "handset", handset);
            var so = new SerializedObject(phone);
            var ap = so.FindProperty("apps");
            ap.arraySize = 4;
            var pageObjects = new[] { patientsText.gameObject, nightText.gameObject, pageMessages.gameObject, pageSettings.gameObject };
            for (int i = 0; i < 4; i++)
            {
                var el = ap.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("title").stringValue = names[i];
                el.FindPropertyRelative("button").objectReferenceValue = appButtons[i].b;
                el.FindPropertyRelative("icon").objectReferenceValue = appButtons[i].icon;
                el.FindPropertyRelative("page").objectReferenceValue = pageObjects[i];
            }
            // Conversation de départ (modifiable dans l'Inspector)
            var th = so.FindProperty("threads");
            th.arraySize = 1;
            var t0 = th.GetArrayElementAtIndex(0);
            t0.FindPropertyRelative("contact").stringValue = "Clinique des Pains";
            t0.FindPropertyRelative("color").colorValue = B.Hex("3E8E7E");
            t0.FindPropertyRelative("unread").intValue = 0;
            var msgs = t0.FindPropertyRelative("messages");
            (bool me, string time, string body)[] start =
            {
                (false, "17:58", "Rappel : vous êtes de garde cette nuit, 23 h – 6 h. Deux entrées prévues. Le badge de la porte de service marche à nouveau."),
                (true, "18:04", "Bien reçu, j'y serai."),
            };
            msgs.arraySize = start.Length;
            for (int i = 0; i < start.Length; i++)
            {
                var m = msgs.GetArrayElementAtIndex(i);
                m.FindPropertyRelative("fromMe").boolValue = start[i].me;
                m.FindPropertyRelative("time").stringValue = start[i].time;
                m.FindPropertyRelative("text").stringValue = start[i].body;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            B.Set(phone, "titleText", title);
            B.Set(phone, "clockText", clock);
            B.Set(phone, "patientsText", patientsText);
            B.Set(phone, "nightText", nightText);
            B.Set(phone, "listView", listView.gameObject);
            B.Set(phone, "listContent", listContent);
            B.Set(phone, "contactTemplate", contactTemplate);
            B.Set(phone, "threadView", threadView.gameObject);
            B.Set(phone, "backButton", backButton);
            B.Set(phone, "threadScroll", scroll);
            B.Set(phone, "bubbleTemplate", bubble);
            B.Set(phone, "stampTemplate", stamp);
            B.Set(phone, "badge", badge);
            B.Set(phone, "badgeText", badgeText);
            B.Set(phone, "toast", toast);
            B.Set(phone, "toastText", toastText);
            B.Set(phone, "resumeButton", resume);
            B.Set(phone, "restartButton", restart);
            B.Set(phone, "quitButton", quit);
            B.Set(phone, "source", src);
            B.Set(phone, "openClip", a.Click);
            B.Set(phone, "tapClip", a.Click);
            B.Set(phone, "buzzClip", a.Buzz);
            return B.SavePrefab(root, PrefabDir + "/UI/Phone.prefab");
        }

        /// <summary>Texture d'interface générée (PNG importé en sprite) : Art/UI/&lt;nom&gt;.png.</summary>
        private static Sprite UiTexture(string name, int w, int h, Func<int, int, Color> pixel, Vector4 border = default)
        {
            string dir = Root + "/Art/UI";
            Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            // La bordure 9-slice ne passe que par les réglages complets de l'importeur
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteBorder = border;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// Silhouette humaine : vrai corps (modèle Renderpeople des patientes) teint en noir mat, un peu trop grand,
        /// bras ballants, deux yeux qui brillent. Pivot au sol, regarde vers +Z.
        /// Hiérarchie : racine (événement + chemin de fuite) → Figure (se déplace) → Corps (rebondit) → Modele (os).
        /// </summary>
        private static GameObject BuildWatcherPrefab(Mt m)
        {
            var root = new GameObject("Silhouette");
            var figure = B.Child(root.transform, "Figure", Vector3.zero);
            var body = B.Child(figure, "Corps", Vector3.zero);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Source/Patients/Carla.glb");
            var inst = (GameObject)Object.Instantiate(model, body);
            inst.name = "Modele";
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = inst.GetComponentsInChildren<Transform>()
                .GroupBy(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"_\d+$", ""))
                .ToDictionary(g => g.Key, g => g.First());
            Transform Bone(string n) => bones[n];

            // Taille : 2 m, un peu trop grande
            float height = Bone("head_end").position.y - Mathf.Min(Bone("foot_end_l").position.y, Bone("ball_l").position.y);
            inst.transform.localScale *= 2f / height;
            // Face à +Z
            Vector3 up = (Bone("head").position - Bone("hip").position).normalized;
            Vector3 left = Vector3.ProjectOnPlane(Bone("upperarm_l").position - Bone("upperarm_r").position, up).normalized;
            Quaternion current = Quaternion.LookRotation(Vector3.Cross(up, left), up);
            inst.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(current) * inst.transform.rotation;
            // Bras ballants le long du corps, légèrement en avant
            foreach (var (arm, side) in new[] { ("l", 1f), ("r", -1f) })
            {
                var upper = Bone("upperarm_" + arm);
                Vector3 dir = Bone("lowerarm_" + arm).position - upper.position;
                Vector3 want = new Vector3(-side * 0.1f, -1f, 0.06f).normalized;
                upper.rotation = Quaternion.FromToRotation(dir, want) * upper.rotation;
                var lower = Bone("lowerarm_" + arm);
                Vector3 dir2 = Bone("hand_" + arm).position - lower.position;
                lower.rotation = Quaternion.FromToRotation(dir2, new Vector3(-side * 0.04f, -1f, 0.1f).normalized) * lower.rotation;
            }
            // Pieds au sol
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            float minY = baked.vertices.Min(v => smr.transform.TransformPoint(v).y);
            inst.transform.position += Vector3.up * (root.transform.position.y - minY);
            Object.DestroyImmediate(baked);

            smr.sharedMaterial = m.Watcher;
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var head = Bone("head");
            // Deux yeux qui brillent, juste devant les globes oculaires
            var face = new GameObject("Visage").transform;
            face.SetParent(head, false);
            face.position = (Bone("eye_l").position + Bone("eye_r").position) * 0.5f + Vector3.forward * 0.02f;
            foreach (var eye in new[] { Bone("eye_l"), Bone("eye_r") })
            {
                var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(e.GetComponent<Collider>());
                e.name = "Oeil";
                e.transform.SetParent(head, false);
                e.transform.position = eye.position + Vector3.forward * 0.024f; // devant la peau : lisibles de loin
                e.transform.rotation = Quaternion.identity;
                Vector3 ls = head.lossyScale;
                e.transform.localScale = new Vector3(0.026f / ls.x, 0.016f / ls.y, 0.01f / ls.z);
                var r = e.GetComponent<MeshRenderer>();
                r.sharedMaterial = m.WatcherEye;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var legs = new List<Transform> { Bone("upperleg_l"), Bone("upperleg_r") };
            var arms = new List<Transform> { Bone("upperarm_l"), Bone("upperarm_r") };
            // Lueur froide devant elle, en hauteur : on la distingue dans le noir (sans ombre, coût nul)
            var rim = B.Child(figure, "Lueur_Froide", new Vector3(0.3f, 2.6f, 1.3f)).gameObject.AddComponent<Light>();
            rim.type = LightType.Point; rim.color = B.Hex("9FB4D8"); rim.intensity = 1f; rim.range = 3.5f; rim.shadows = LightShadows.None;
            var src = figure.gameObject.AddComponent<AudioSource>();
            // Ses pas doivent passer par-dessus le moteur : portée large, à moitié « dans la tête »
            src.playOnAwake = false; src.spatialBlend = 0.6f; src.minDistance = 8f; src.maxDistance = 60f;
            var ev = root.AddComponent<WatcherEvent>();
            B.Set(ev, "figure", figure);
            B.Set(ev, "head", head);
            B.Set(ev, "lookPoint", face);
            B.SetArray(ev, "legs", legs.Cast<Object>().ToArray());
            B.SetArray(ev, "arms", arms.Cast<Object>().ToArray());
            B.Set(ev, "source", src);
            SetF(ev, "stress", 0f);
            SetB(ev, "playOnStart", true);
            return B.SavePrefab(root, PrefabDir + "/World/Silhouette.prefab");
        }

        // ------------------------------------------------------------------ Scène

        private static void BuildScene(Dictionary<string, GameObject> beds, Dictionary<string, GameObject> seated, A a, Mt m, GameObject objectivePrefab, GameObject phonePrefab, GameObject watcherPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.038f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = B.NightTeal;
            RenderSettings.fogDensity = 0.026f;

            var env = new GameObject("--- ENVIRONNEMENT ---").transform;
            var lighting = new GameObject("--- LUMIÈRES ---").transform;
            var gameplay = new GameObject("--- GAMEPLAY ---").transform;
            var night = new GameObject("--- NUIT 1 ---").transform;

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(lighting);
            moonGo.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.9f);
            moon.intensity = 0.2f;
            moon.shadows = LightShadows.Soft;
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.transform.SetParent(lighting);
            volume.isGlobal = true;
            volume.sharedProfile = B.BuildVolumeProfile();

            // Sol de campagne (sous le niveau de la route), et dalles plates sous la maison et la clinique
            B.Box(env, "Ground", new Vector3(150f, -0.9f, 380f), new Vector3(1400f, 1f, 1400f), m.Grass, true);

            var house = BuildHouse(env, lighting, scene, m, a);
            var road = BuildRoad(env, scene, m);
            var clinic = BuildClinic(env, lighting, gameplay, scene, m, a, beds, seated);

            // --- Joueur, moto, HUD
            var player = Instance(Load<GameObject>(PrefabDir + "/Player/Player.prefab"), scene, gameplay, house.PlayerSpawn.position, house.PlayerSpawn.rotation);
            var controller = player.GetComponent<FirstPersonController>();
            var interactor = player.GetComponentInChildren<PlayerInteractor>();

            var faderGo = Instance(Load<GameObject>(PrefabDir + "/UI/ScreenFader.prefab"), scene, gameplay, Vector3.zero, Quaternion.identity);
            SetB(faderGo.GetComponent<ScreenFader>(), "startBlack", false);

            var bikeGo = Instance(Load<GameObject>(PrefabDir + "/Vehicles/YamahaR7.prefab"), scene, gameplay, house.BikeSpot.position, house.BikeSpot.rotation);
            var crash = bikeGo.GetComponent<BikeCrashHandler>();
            B.Set(crash, "fader", faderGo.GetComponent<ScreenFader>());
            B.Set(crash, "road", road);
            var rider = bikeGo.GetComponent<MotorcycleRider>();
            var bike = bikeGo.GetComponent<MotorcycleController>();

            var careHud = Instance(Load<GameObject>(PrefabDir + "/UI/CareHUD.prefab"), scene, gameplay, Vector3.zero, Quaternion.identity).GetComponent<CareHUD>();
            foreach (var st in clinic.Beds.SelectMany(p => p.GetComponentsInChildren<CareStation>(true))) B.Set(st, "hud", careHud);
            B.Set(clinic.Admission, "hud", careHud);
            Instance(objectivePrefab, scene, gameplay, Vector3.zero, Quaternion.identity);
            var phone = Instance(phonePrefab, scene, gameplay, Vector3.zero, Quaternion.identity).GetComponent<Phone>();
            var eventSystem = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            eventSystem.transform.SetParent(gameplay);
            var card = Instance(Load<GameObject>(PrefabDir + "/UI/TitleCard.prefab"), scene, gameplay, Vector3.zero, Quaternion.identity).GetComponent<TitleCard>();
            SetB(card, "startBlack", true);

            var tracker = new GameObject("ShiftTracker").AddComponent<ShiftTracker>();
            tracker.transform.SetParent(gameplay);
            B.SetArray(tracker, "stations", new Object[0]);
            B.SetArray(tracker, "patients", new Object[0]); // les lits sont comptés par le tirage de la nuit
            B.Set(tracker, "hud", careHud);
            B.Set(clinic.Roster, "tracker", tracker);

            var stress = Instance(Load<GameObject>(PrefabDir + "/Horror/StressManager.prefab"), scene, night, Vector3.zero, Quaternion.identity).GetComponent<StressManager>();
            B.Set(stress, "shaker", player.GetComponentInChildren<CameraShaker>());
            B.Set(stress, "fovKick", player.GetComponentInChildren<FovKick>());
            SetF(stress, "baseline", 0.04f);

            // --- Déroulé de la nuit (un GameObject par étape, enchaînées par UnityEvents)
            var flow = new GameObject("Deroule").transform;
            flow.SetParent(night);

            var intro = Ev<TitleCardEvent>(flow, "01_Carton_Nuit1", 0f, 0.5f);
            B.Set(intro, "card", card);
            B.Set(intro, "player", controller);
            B.Set(intro, "interactor", interactor);
            SetB(intro, "playOnStart", true);
            var goClinic = Objective(flow, "02_Objectif_Clinique", "Prendre la moto et aller à la clinique");
            Hook(intro, "onFinished", goClinic);
            var enter = Objective(flow, "03_Objectif_Entrer", "Garer la moto et entrer");
            var admit = Objective(flow, "04_Objectif_Admissions", "Admettre les patientes en salle d'attente (accueil)");
            var round = Objective(flow, "04b_Objectif_Tournee", "Faire la tournée des patientes (TAB : téléphone)");
            Hook(clinic.Roster, "onAllAdmitted", round);

            // Fin du service : on rentre (le réveil sonnera après la nuit de sommeil)
            var goHome = Objective(flow, "06_Objectif_Rentrer", "Fin du service. Rentrer à la maison");
            Hook(tracker, "onShiftComplete", goHome);
            var sms = Ev<PhoneMessageEvent>(flow, "06b_SMS_FinDeGarde", 0f, 3f);
            B.Set(sms, "contact", "Clinique des Pains");
            B.Set(sms, "text", "Garde validée, merci. Reposez-vous bien.");
            Hook(tracker, "onShiftComplete", sms);
            var ride = Ev<RideHomeEvent>(flow, "07_Trajet_Retour", 0f, 0f);
            B.Set(ride, "rider", rider);
            B.Set(ride, "bike", bike);
            B.Set(ride, "card", card);
            SetF(ride, "rideDuration", 45f);
            // Fondu sur la route du retour, assez tôt (~200 m après la clinique)
            var fadeZone = B.Child(flow, "Zone_Fondu_Retour", Vector3.zero);
            fadeZone.position = road.GetSample((int)(road.SampleCount * 0.85f), out _);
            B.Set(ride, "fadeZone", fadeZone);
            B.Set(ride, "homeBikePoint", house.BikeSpot);
            B.Set(ride, "homePlayerPoint", house.PlayerSpawn);
            var clear = Objective(flow, "07b_Objectif_Efface", "");
            B.SetArray(ride, "onDeparture", new Object[] { clear });
            Hook(tracker, "onShiftComplete", ride);

            // À la maison : dormir sur le canapé → noir, réveil, nuit 2
            var goSleep = Objective(flow, "08_Objectif_Dormir", "Aller dormir (canapé)");
            Hook(ride, "onFinished", goSleep);
            var alarmSrc = B.Child(flow, "Reveil_Source", Vector3.zero).gameObject.AddComponent<AudioSource>();
            alarmSrc.playOnAwake = false; alarmSrc.spatialBlend = 0f; alarmSrc.ignoreListenerPause = true;
            var sleep = Ev<SleepEvent>(flow, "09_Dormir_Reveil", 0f, 0f);
            B.Set(sleep, "card", card);
            B.Set(sleep, "player", controller);
            B.Set(sleep, "interactor", interactor);
            B.Set(sleep, "alarmSource", alarmSrc);
            B.Set(sleep, "alarmClip", a.Alarm);
            UnityEventTools.AddVoidPersistentListener(RideFinished(ride), sleep.Allow);
            var clearSleep = Objective(flow, "09b_Objectif_Efface", "");
            Hook(sleep, "onStarted", clearSleep);
            var sofa = FindDeep(house.PlayerSpawn.root, "Canape");
            var spot = sofa.gameObject.AddComponent<SleepSpot>();
            B.Set(spot, "sleep", sleep);
            sofa.gameObject.AddComponent<InteractableHighlight>();

            // --- Dérangements de la nuit 1 : discrets
            var events = new GameObject("Evenements").transform;
            events.SetParent(night);

            // La silhouette attend au bord de la route, côté droit, tournée vers la chaussée
            int watchSample = (int)(road.SampleCount * 0.42f) + 30;
            Vector3 wPos = road.GetSample(watchSample, out Vector3 wFwd);
            Vector3 wRight = Vector3.Cross(Vector3.up, wFwd).normalized;
            var watcher = Instance(watcherPrefab, scene, events, wPos + wRight * (road.RoadWidth * 0.5f + 5.5f), Quaternion.LookRotation(-wRight));
            watcher.name = "Silhouette_Route";
            var watchEv = watcher.GetComponent<WatcherEvent>();
            B.Set(watchEv, "bike", bike);
            B.Set(watchEv, "road", road);
            B.Set(watchEv, "screech", a.Screech);
            B.SetArray(watchEv, "steps", a.Rustle.Cast<Object>().ToArray());
            var flee1 = B.Child(watcher.transform, "Fuite_1", Vector3.zero);
            flee1.position = wPos + wRight * (road.RoadWidth * 0.5f + 12f) + wFwd * 2f + Vector3.down * 0.3f;
            var flee2 = B.Child(watcher.transform, "Fuite_2", Vector3.zero);
            flee2.position = wPos + wRight * (road.RoadWidth * 0.5f + 27f) + wFwd * 6f + Vector3.down * 0.4f;
            B.SetArray(watchEv, "fleePath", new Object[] { flee1, flee2 });

            var monitorEv = Ev<MonitorEvent>(events, "Moniteur_Desynchro", 0.08f, 2f);
            B.Set(monitorEv, "monitor", clinic.Monitor);
            SetF(monitorEv, "duration", 8f);

            var doorClose = Ev<DoorEvent>(events, "Porte_SeReferme", 0.1f, 0f);
            B.Set(doorClose, "door", clinic.Doors["Chambre 2"]);
            SetI(doorClose, "action", (int)DoorEvent.Action.SlowClose);

            var storeLock = Ev<DoorEvent>(events, "Reserve_Verrouillee", 0f, 0f);
            B.Set(storeLock, "door", clinic.Doors["Réserve"]);
            SetI(storeLock, "action", (int)DoorEvent.Action.Lock);
            SetB(storeLock, "playOnStart", true);
            var sealedLock = Ev<DoorEvent>(events, "Salle9_Verrouillee", 0f, 0f);
            B.Set(sealedLock, "door", clinic.Doors["Salle 9"]);
            SetI(sealedLock, "action", (int)DoorEvent.Action.Lock);
            SetB(sealedLock, "playOnStart", true);

            var stare = Ev<PatientEvent>(events, "Lit7_Regard", 0.15f, 0f);
            B.Set(stare, "patient", clinic.BedByRoom["Chambre 7"].GetComponentInChildren<PatientBreathing>(true));
            SetI(stare, "action", (int)PatientEvent.Action.Stare);
            SetF(stare, "hold", 4f);

            // --- Zones
            var zones = new GameObject("Zones").transform;
            zones.SetParent(night);
            var zonePrefab = Load<GameObject>(PrefabDir + "/Horror/TriggerZone.prefab");
            Zone(zonePrefab, scene, zones, "Zone_Parking", ClinicOrigin + new Vector3(0f, 0f, -16f), Quaternion.identity, new Vector3(36f, 3f, 6f), TriggerZone.LookCondition.None, null, enter);
            // Arrivée : les dossiers apparaissent dans le téléphone
            UnityEventTools.AddVoidPersistentListener(EventOf(enter, "onStarted"), phone.RevealPatients);

            // Parking : la moto freine seule en arrivant ; dès la première patiente prise en charge, elle est
            // remise garée sur une place, tournée vers la route
            var parking = new GameObject("Parking_Moto").AddComponent<ClinicParking>();
            parking.transform.SetParent(night, false);
            var stop = B.Child(parking.transform, "Arret_Arrivee", Vector3.zero);
            stop.SetPositionAndRotation(ClinicOrigin + new Vector3(0f, 0f, -11f), Quaternion.LookRotation((ClinicOrigin + new Vector3(0f, 0f, -11f)) - RoadEnd));
            var brakeStart = B.Child(parking.transform, "Entree_Freinage", Vector3.zero);
            brakeStart.SetPositionAndRotation(RoadEnd + stop.forward * 3f, stop.rotation);
            B.Set(parking, "brakeStart", brakeStart);
            var parked = B.Child(parking.transform, "Place_Retour", Vector3.zero);
            parked.SetPositionAndRotation(ClinicOrigin + new Vector3(-8f, 0f, -6f), Quaternion.LookRotation(Vector3.back));
            B.Set(parking, "bike", bike);
            B.Set(parking, "rider", rider);
            B.Set(parking, "stopPoint", stop);
            B.Set(parking, "parkedPoint", parked);
            var first = typeof(NightRoster).GetField("onFirstPatient", BindingFlags.Instance | BindingFlags.NonPublic);
            var firstEvt = (UnityEvent)first.GetValue(clinic.Roster) ?? new UnityEvent();
            first.SetValue(clinic.Roster, firstEvt);
            UnityEventTools.AddVoidPersistentListener(firstEvt, parking.Park);
            Zone(zonePrefab, scene, zones, "Zone_Hall", ClinicOrigin + new Vector3(0f, 0f, 1.5f), Quaternion.identity, new Vector3(11f, 2.5f, 2f), TriggerZone.LookCondition.None, null, admit);
            Zone(zonePrefab, scene, zones, "Zone_Chambre1", clinic.RoomCenters["Chambre 1"], Quaternion.identity, new Vector3(3f, 2.5f, 3.5f), TriggerZone.LookCondition.None, null, monitorEv);
            Zone(zonePrefab, scene, zones, "Zone_Couloir_Fond", ClinicOrigin + new Vector3(0f, 0f, 21.5f), Quaternion.identity, new Vector3(2f, 2.5f, 1.5f),
                TriggerZone.LookCondition.LookingAway, clinic.Doors["Chambre 2"].transform, doorClose);
            Zone(zonePrefab, scene, zones, "Zone_Lit7", clinic.RoomCenters["Chambre 7"], Quaternion.identity, new Vector3(3f, 2.5f, 3.5f),
                TriggerZone.LookCondition.LookingAway, FindDeep(clinic.BedByRoom["Chambre 7"].transform, "HeadPivot"), stare);

            // Les sons continus (machines, néons, frigo, ambiances) sont étouffés derrière les murs et les portes
            foreach (var root in scene.GetRootGameObjects())
                foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (src.spatialBlend < 0.9f || src.GetComponentInParent<FirstPersonController>(true) != null || src.GetComponentInParent<MotorcycleController>(true) != null) continue;
                    if (src.GetComponent<AudioOcclusion>() == null) src.gameObject.AddComponent<AudioOcclusion>();
                }

            // Budget d'ombres : seules les lampes les plus proches projettent des ombres (sinon ~13 FPS près de la clinique)
            var budget = new GameObject("Budget_Ombres").AddComponent<LightBudget>();
            budget.transform.SetParent(lighting, false);
            B.SetArray(budget, "ignore", bike.GetComponentsInChildren<Light>(true).Cast<Object>().ToArray());

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Maison

        private class House
        {
            public Transform PlayerSpawn, BikeSpot;
        }

        /// <summary>Petite maison de plain-pied : salon à l'ouest, cuisine à l'est, porte au nord sur la cour.</summary>
        private static House BuildHouse(Transform env, Transform lighting, Scene scene, Mt m, A a)
        {
            var root = new GameObject("Maison").transform;
            root.SetParent(env);
            const float W = 4f, D = 3f, H = 2.6f, doorX = 1.5f;

            B.Box(root, "Dalle_Cour", new Vector3(1f, -0.5f, 5f), new Vector3(26f, 1f, 22f), m.Gravel, true);
            B.Box(root, "Floor", new Vector3(0f, 0.01f, 0f), new Vector3(W * 2f, 0.02f, D * 2f), m.HouseFloor, true);
            B.Box(root, "Ceiling", new Vector3(0f, H + 0.05f, 0f), new Vector3(W * 2f + 0.4f, 0.1f, D * 2f + 0.4f), m.HouseWall, true);
            B.Box(root, "Roof", new Vector3(0f, H + 0.35f, 0f), new Vector3(W * 2f + 1f, 0.5f, D * 2f + 1f), m.Roof, true);
            // Murs (la face intérieure est le papier peint, l'extérieur un crépi)
            Wall(root, "Wall_S", new Vector3(0f, H / 2f, -D - 0.1f), new Vector3(W * 2f + 0.4f, H, 0.2f), m);
            Wall(root, "Wall_W", new Vector3(-W - 0.1f, H / 2f, 0f), new Vector3(0.2f, H, D * 2f), m);
            Wall(root, "Wall_E", new Vector3(W + 0.1f, H / 2f, 0f), new Vector3(0.2f, H, D * 2f), m);
            float half = 0.57f;
            Wall(root, "Wall_N_West", new Vector3((-W - 0.2f + doorX - half) / 2f, H / 2f, D + 0.1f), new Vector3(doorX - half + W + 0.2f, H, 0.2f), m);
            Wall(root, "Wall_N_East", new Vector3((doorX + half + W + 0.2f) / 2f, H / 2f, D + 0.1f), new Vector3(W + 0.2f - doorX - half, H, 0.2f), m);
            Wall(root, "Wall_N_Lintel", new Vector3(doorX, (2.2f + H) / 2f, D + 0.1f), new Vector3(half * 2f, H - 2.2f, 0.2f), m);
            var door = Instance(Load<GameObject>(PrefabDir + "/Horror/Door.prefab"), scene, root, new Vector3(doorX, 0f, D + 0.1f), Quaternion.identity);
            door.name = "Porte_Maison";

            // Fenêtres : chaude lueur vue de la cour, vitre sombre à l'intérieur
            foreach (var x in new[] { -2.4f, 3.2f })
            {
                B.Box(root, "Window_Out", new Vector3(x, 1.4f, D + 0.22f), new Vector3(1.1f, 0.9f, 0.01f), m.WindowWarm, false);
                B.Box(root, "Window_In", new Vector3(x, 1.4f, D - 0.012f), new Vector3(1.1f, 0.9f, 0.01f), m.Glass, false);
            }
            B.Box(root, "Window_Out_W", new Vector3(-W - 0.22f, 1.4f, 0.5f), new Vector3(0.01f, 0.9f, 1.1f), m.WindowWarm, false);

            var props = B.Child(root, "Desordre", Vector3.zero);
            var rng = new Random(12);

            // --- Salon (ouest)
            B.Box(props, "Rug", new Vector3(-2.2f, 0.025f, -0.4f), new Vector3(2.6f, 0.01f, 1.9f), m.Rug, false);
            var sofa = B.Child(props, "Canape", new Vector3(-2.2f, 0f, -2.4f));
            B.Box(sofa, "Seat", new Vector3(0f, 0.23f, 0f), new Vector3(2f, 0.42f, 0.85f), m.Sofa, true);
            B.Box(sofa, "Back", new Vector3(0f, 0.6f, -0.35f), new Vector3(2f, 0.5f, 0.2f), m.Sofa, true);
            B.Box(sofa, "Arm_L", new Vector3(-1.05f, 0.4f, 0f), new Vector3(0.18f, 0.35f, 0.87f), m.Sofa, true);
            B.Box(sofa, "Arm_R", new Vector3(1.05f, 0.4f, 0f), new Vector3(0.18f, 0.35f, 0.87f), m.Sofa, true);
            Rot(B.Box(sofa, "Plaid", new Vector3(0.45f, 0.47f, 0.05f), new Vector3(0.9f, 0.06f, 0.75f), m.Blanket, false), 0f, 12f, 4f);
            Rot(B.Box(sofa, "Coussin", new Vector3(-0.7f, 0.55f, -0.15f), new Vector3(0.4f, 0.35f, 0.14f), m.ClothB, false), -20f, 15f, 0f);

            var table = B.Child(props, "TableBasse", new Vector3(-2.2f, 0f, -0.9f));
            B.Box(table, "Top", new Vector3(0f, 0.4f, 0f), new Vector3(1.1f, 0.04f, 0.6f), m.Wood, true);
            foreach (var c in new[] { new Vector2(-0.5f, -0.25f), new Vector2(0.5f, -0.25f), new Vector2(-0.5f, 0.25f), new Vector2(0.5f, 0.25f) })
                B.Box(table, "Leg", new Vector3(c.x, 0.19f, c.y), new Vector3(0.04f, 0.38f, 0.04f), m.Wood, false);
            Rot(B.Box(table, "PizzaBox", new Vector3(-0.2f, 0.445f, 0.05f), new Vector3(0.42f, 0.05f, 0.42f), m.Cardboard, false), 0f, 17f, 0f);
            Rot(B.Box(table, "PizzaBox_2", new Vector3(-0.17f, 0.498f, 0.02f), new Vector3(0.42f, 0.05f, 0.42f), m.Cardboard, false), 0f, -8f, 0f);
            for (int i = 0; i < 4; i++)
            {
                var can = P(table, "Canette", PrimitiveType.Cylinder, new Vector3(0.25f + i * 0.07f, 0.48f, -0.12f + (i % 2) * 0.18f), new Vector3(0.065f, 0.06f, 0.065f), Vector3.zero, m.Can);
                if (i == 3) { can.transform.localPosition = new Vector3(0.35f, 0.455f, 0.22f); can.transform.localRotation = Quaternion.Euler(0, 40, 90); }
            }
            // Le manuel de soins infirmiers ouvert, et le casque prêt à partir
            Rot(B.Box(table, "Manuel_Soins", new Vector3(0.3f, 0.43f, 0.15f), new Vector3(0.3f, 0.03f, 0.22f), m.Book, false), 0f, -25f, 0f);
            Rot(B.Box(table, "Manuel_Pages", new Vector3(0.3f, 0.447f, 0.15f), new Vector3(0.28f, 0.006f, 0.2f), m.Paper, false), 0f, -25f, 0f);

            var tvStand = B.Child(props, "TV", new Vector3(-2.2f, 0f, 1.9f));
            B.Box(tvStand, "Meuble", new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.5f, 0.45f), m.Wood, true);
            B.Box(tvStand, "Ecran", new Vector3(0f, 0.85f, 0.05f), new Vector3(1.1f, 0.65f, 0.06f), m.TV, true);
            B.Box(tvStand, "Image", new Vector3(0f, 0.85f, 0.016f), new Vector3(1.02f, 0.57f, 0.01f), m.TVGlow, false);
            var tvLight = B.Child(tvStand, "Lueur", new Vector3(0f, 0.85f, -0.5f)).gameObject.AddComponent<Light>();
            tvLight.type = LightType.Point; tvLight.color = new Color(0.45f, 0.6f, 1f); tvLight.intensity = 1f; tvLight.range = 3.5f;

            // Linge et chaussures par terre
            for (int i = 0; i < 7; i++)
            {
                var pos = new Vector3(-3.6f + (float)rng.NextDouble() * 3.4f, 0.04f, -2.6f + (float)rng.NextDouble() * 4.6f);
                if (Mathf.Abs(pos.x + 2.2f) < 0.7f && Mathf.Abs(pos.z + 0.9f) < 0.5f) continue;
                Rot(B.Box(props, "Vetement", pos, new Vector3(0.35f + (float)rng.NextDouble() * 0.3f, 0.04f, 0.3f + (float)rng.NextDouble() * 0.2f), i % 2 == 0 ? m.ClothA : m.ClothB, false),
                    (float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 360f, 0f);
            }
            foreach (var (x, z, r) in new[] { (2.55f, 2.6f, 20f), (2.8f, 2.45f, -35f), (3.1f, 2.65f, 80f) })
                Rot(B.Box(props, "Chaussure", new Vector3(x, 0.05f, z), new Vector3(0.11f, 0.1f, 0.28f), m.Dark, false), 0f, r, 0f);
            var helmet = P(props, "Casque", PrimitiveType.Sphere, new Vector3(3.72f, 1.06f, 2.3f), new Vector3(0.3f, 0.28f, 0.32f), Vector3.zero, m.Helmet);
            B.Box(props, "Console_Entree", new Vector3(3.8f, 0.45f, 2.3f), new Vector3(0.35f, 0.9f, 0.9f), m.Wood, true);
            Drawer(props, "Tiroir_Console_Haut", "le tiroir", new Vector3(3.615f, 0.76f, 2.3f), Vector3.left, 0.8f, 0.16f, 0.3f, m.Wood, m, a, out var trayA);
            B.Box(trayA, "Clefs", new Vector3(0.02f, -0.05f, -0.15f), new Vector3(0.05f, 0.01f, 0.07f), m.Chrome, false);
            Rot(B.Box(trayA, "Enveloppes", new Vector3(-0.02f, -0.055f, 0.12f), new Vector3(0.16f, 0.01f, 0.24f), m.Paper, false), 0f, 8f, 0f);
            Drawer(props, "Tiroir_Console_Bas", "le tiroir", new Vector3(3.615f, 0.56f, 2.3f), Vector3.left, 0.8f, 0.16f, 0.3f, m.Wood, m, a, out var trayB);
            B.Box(trayB, "Gants", new Vector3(0f, -0.05f, 0.05f), new Vector3(0.12f, 0.03f, 0.2f), m.Dark, false);
            _ = helmet;

            var floorLamp = B.Child(props, "Lampadaire", new Vector3(-3.6f, 0f, -2.6f));
            P(floorLamp, "Pied", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(0.04f, 0.75f, 0.04f), Vector3.zero, m.Dark);
            P(floorLamp, "Abat-jour", PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.38f, 0.16f, 0.38f), Vector3.zero, m.Blanket);
            WarmLight(floorLamp, new Vector3(0f, 1.5f, 0f), 2.2f, 6.5f);

            // --- Cuisine (est)
            var kitchen = B.Child(props, "Cuisine", Vector3.zero);
            // Meubles bas et hauts creux : les portes s'ouvrent sur casseroles, vaisselle, paquets
            CabinetRun(kitchen, "Placards_Bas", "le placard", new Vector3(3.6f, 0f, -0.4f), 90f, 5, 0.64f, 0f, 0.9f, 0.7f, 1, m.Cabinet, m.Cabinet, m, a, true,
                (f, c, w, d) =>
                {
                    if (c.y < 0.2f) P(f, "Casserole", PrimitiveType.Cylinder, c + new Vector3(-0.08f, 0.06f, 0f), new Vector3(0.22f, 0.06f, 0.22f), Vector3.zero, m.Chrome);
                    else B.Box(f, "Paquet", c + new Vector3(0.1f, 0.1f, 0.05f), new Vector3(0.12f, 0.2f, 0.08f), rng.Next(2) == 0 ? m.Cardboard : m.ClothB, false);
                });
            B.Box(kitchen, "Plan_Travail", new Vector3(3.6f, 0.92f, -0.4f), new Vector3(0.74f, 0.04f, 3.24f), m.Counter, true);
            CabinetRun(kitchen, "Placards_Hauts", "le placard", new Vector3(3.79f, 0f, -0.4f), 90f, 5, 0.64f, 1.5f, 0.7f, 0.4f, 1, m.Cabinet, m.Cabinet, m, a, false,
                (f, c, w, d) =>
                {
                    if (c.y < 1.6f) for (int i = 0; i < 4; i++) P(f, "Assiette", PrimitiveType.Cylinder, c + new Vector3(-0.1f, 0.006f + i * 0.014f, 0f), new Vector3(0.22f, 0.006f, 0.22f), Vector3.zero, m.Ceramic);
                    else { P(f, "Verre", PrimitiveType.Cylinder, c + new Vector3(0.12f, 0.06f, 0f), new Vector3(0.07f, 0.06f, 0.07f), Vector3.zero, m.Glass); B.Box(f, "Cereales", c + new Vector3(-0.08f, 0.13f, 0.02f), new Vector3(0.2f, 0.26f, 0.07f), m.Cardboard, false); }
                });
            B.Box(kitchen, "Evier", new Vector3(3.6f, 0.946f, -0.2f), new Vector3(0.5f, 0.012f, 0.6f), m.Chrome, false);
            Fridge(kitchen, "Frigo", new Vector3(3.6f, 0f, -2.55f), 90f, 0.7f, 1.8f, 0.7f, m, a, 31);

            // Micro-ondes sur le plan de travail
            var micro = B.Child(kitchen, "Micro_Ondes", new Vector3(3.66f, 0.94f, -1.35f));
            micro.localRotation = Quaternion.Euler(0f, 90f, 0f);
            B.Box(micro, "Dos", new Vector3(0f, 0.15f, 0.18f), new Vector3(0.5f, 0.3f, 0.04f), m.Fridge, true);
            B.Box(micro, "Dessus", new Vector3(0f, 0.29f, 0f), new Vector3(0.5f, 0.02f, 0.4f), m.Fridge, false);
            B.Box(micro, "Dessous", new Vector3(0f, 0.01f, 0f), new Vector3(0.5f, 0.02f, 0.4f), m.Fridge, false);
            B.Box(micro, "Flanc", new Vector3(-0.24f, 0.15f, 0f), new Vector3(0.02f, 0.3f, 0.4f), m.Fridge, false);
            B.Box(micro, "Commandes", new Vector3(0.19f, 0.15f, 0f), new Vector3(0.12f, 0.3f, 0.4f), m.Dark, true);
            B.Box(micro, "Cavite", new Vector3(-0.06f, 0.15f, 0.155f), new Vector3(0.34f, 0.26f, 0.005f), m.FridgeInside, false);
            P(micro, "Bol", PrimitiveType.Sphere, new Vector3(-0.06f, 0.06f, 0.02f), new Vector3(0.14f, 0.07f, 0.14f), Vector3.zero, m.Ceramic);
            Text3D(micro, "Heure", new Vector3(0.19f, 0.23f, -0.201f), Quaternion.identity, "00:12", 0.35f, new Color(0.4f, 1f, 0.6f), new Vector2(0.1f, 0.04f));
            var microLight = B.Child(micro, "Lumiere", new Vector3(-0.06f, 0.24f, 0f)).gameObject.AddComponent<Light>();
            microLight.type = LightType.Point; microLight.color = new Color(1f, 0.85f, 0.6f); microLight.intensity = 0.6f; microLight.range = 0.7f; microLight.enabled = false;
            var microDoor = HingedDoor(micro, "Porte", "le micro-ondes", new Vector3(-0.25f, 0.15f, -0.2f), Vector3.right, Vector3.back, 0.37f, 0.28f, 0.02f, 100f, m.Dark, m, a);
            B.Set(microDoor, "innerLight", microLight);
            // Vaisselle empilée dans l'évier et sur le plan
            for (int i = 0; i < 6; i++)
                P(kitchen, "Assiette", PrimitiveType.Cylinder, new Vector3(3.55f + (i % 2) * 0.05f, 0.958f + i * 0.02f, -0.25f + (i % 3) * 0.03f), new Vector3(0.24f, 0.008f, 0.24f), Vector3.zero, m.Ceramic);
            for (int i = 0; i < 4; i++)
                P(kitchen, "Tasse", PrimitiveType.Cylinder, new Vector3(3.45f + (float)rng.NextDouble() * 0.2f, 0.99f, 0.4f + i * 0.22f), new Vector3(0.08f, 0.05f, 0.08f), Vector3.zero, m.Ceramic);
            Rot(B.Box(kitchen, "Sac_Courses", new Vector3(3.55f, 1.1f, 0.95f), new Vector3(0.3f, 0.32f, 0.2f), m.Cardboard, false), 0f, 10f, 0f);
            var kTable = B.Child(kitchen, "Table", new Vector3(1.6f, 0f, -1.4f));
            B.Box(kTable, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(1.1f, 0.04f, 0.8f), m.Wood, true);
            foreach (var c in new[] { new Vector2(-0.5f, -0.35f), new Vector2(0.5f, -0.35f), new Vector2(-0.5f, 0.35f), new Vector2(0.5f, 0.35f) })
                B.Box(kTable, "Leg", new Vector3(c.x, 0.36f, c.y), new Vector3(0.05f, 0.72f, 0.05f), m.Wood, false);
            Rot(B.Box(kTable, "Chaise", new Vector3(-0.2f, 0.3f, 0.75f), new Vector3(0.45f, 0.46f, 0.45f), m.Wood, true), 0f, 0f, 70f);
            Rot(B.Box(kTable, "Cours_Imprimes", new Vector3(0.1f, 0.77f, 0f), new Vector3(0.3f, 0.02f, 0.4f), m.Paper, false), 0f, 12f, 0f);
            P(kTable, "Bol", PrimitiveType.Sphere, new Vector3(-0.3f, 0.79f, -0.15f), new Vector3(0.16f, 0.07f, 0.16f), Vector3.zero, m.Ceramic);
            var pendant = B.Child(kitchen, "Suspension", new Vector3(1.6f, 2.2f, -1.4f));
            P(pendant, "Abat-jour", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.35f, 0.1f, 0.35f), Vector3.zero, m.Dark);
            WarmLight(pendant, new Vector3(0f, -0.15f, 0f), 2.4f, 6f);
            var fridgeHum = B.Child(kitchen, "Ronron_Frigo", new Vector3(3.6f, 1f, -2.5f)).gameObject.AddComponent<AudioSource>();
            fridgeHum.clip = a.Fridge; fridgeHum.loop = true; fridgeHum.playOnAwake = true; fridgeHum.volume = 0.12f;
            fridgeHum.spatialBlend = 1f; fridgeHum.minDistance = 1f; fridgeHum.maxDistance = 9f;

            // --- Cour
            var porch = B.Child(root, "Applique_Porche", new Vector3(doorX + 0.9f, 2.2f, D + 0.3f));
            P(porch, "Globe", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.16f, Vector3.zero, m.WindowWarm);
            WarmLight(porch, new Vector3(0f, -0.1f, 0.3f), 1.6f, 9f);
            var crickets = B.Child(root, "Grillons", new Vector3(0f, 1f, 10f)).gameObject.AddComponent<AudioSource>();
            crickets.clip = a.Crickets; crickets.loop = true; crickets.playOnAwake = true; crickets.volume = 0.28f;
            crickets.spatialBlend = 1f; crickets.minDistance = 8f; crickets.maxDistance = 45f;
            var roomTone = B.Child(root, "Ambiance_Interieur", new Vector3(0f, 1.3f, 0f)).gameObject.AddComponent<AudioSource>();
            roomTone.clip = a.RoomTone; roomTone.loop = true; roomTone.playOnAwake = true; roomTone.volume = 0.18f;
            roomTone.spatialBlend = 1f; roomTone.minDistance = 3f; roomTone.maxDistance = 8f;
            for (int i = 0; i < 9; i++)
                B.Box(root, "Cloture", new Vector3(-9f + i * 2.2f, 0.5f, 15.2f), new Vector3(0.1f, 1f, 0.1f), m.Wood, false);

            var spawn = B.Child(root, "PlayerSpawn", new Vector3(-0.8f, 0f, -1.6f));
            spawn.rotation = Quaternion.Euler(0f, 30f, 0f);
            var bikeSpot = B.Child(root, "BikeSpot", new Vector3(4.2f, 0f, 8f));
            bikeSpot.rotation = Quaternion.Euler(0f, -20f, 0f);
            return new House { PlayerSpawn = spawn, BikeSpot = bikeSpot };
        }

        private static void Wall(Transform parent, string name, Vector3 pos, Vector3 scale, Mt m)
        {
            var wall = B.Box(parent, name, pos, scale, m.HouseWall, true);
            // Crépi extérieur : une fine peau un peu plus grande
            var skin = B.Box(parent, name + "_Ext", pos, scale + new Vector3(scale.x < 0.3f ? 0.02f : 0.02f, 0f, scale.z < 0.3f ? 0.02f : 0.02f), m.ExtWall, false);
            skin.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Le crépi ne doit pas recouvrir l'intérieur : on le décale vers l'extérieur
            Vector3 outward = new Vector3(Mathf.Sign(pos.x) * (scale.x < 0.3f ? 1f : 0f), 0f, Mathf.Sign(pos.z) * (scale.z < 0.3f ? 1f : 0f));
            skin.transform.localPosition = pos + outward * 0.02f;
            skin.transform.localScale = new Vector3(scale.x < 0.3f ? 0.17f : scale.x + 0.02f, scale.y, scale.z < 0.3f ? 0.17f : scale.z + 0.02f);
            _ = wall;
        }

        private static void WarmLight(Transform parent, Vector3 pos, float intensity, float range)
        {
            var l = B.Child(parent, "Light", pos).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = B.HeadlightWarm;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.Soft;
        }

        // ------------------------------------------------------------------ Route

        private static RoadPath BuildRoad(Transform env, Scene scene, Mt m)
        {
            var roadGo = new GameObject("Route_Maison_Clinique");
            roadGo.transform.SetParent(env);
            var road = roadGo.AddComponent<RoadPath>();
            SetB(road, "closedLoop", false);
            // Environ 1,3 km de petite route vallonnée, de la cour au parking de la clinique
            road.SetPoints(new[]
            {
                new Vector3(4, 0, 14), new Vector3(4, 0, 50), new Vector3(-14, 1, 120), new Vector3(-8, 2, 200), new Vector3(36, 2.5f, 268),
                new Vector3(104, 2, 300), new Vector3(170, 1.5f, 292), new Vector3(222, 1, 336), new Vector3(236, 0.5f, 420),
                new Vector3(212, 1, 500), new Vector3(236, 1, 580), new Vector3(286, 0.5f, 640), new Vector3(292, 0, 700), RoadEnd,
            });
            B.Set(road, "asphaltMaterial", m.Asphalt);
            B.Set(road, "lineMaterial", m.Line);
            B.Set(road, "shoulderMaterial", m.Gravel);
            B.Set(road, "vergeMaterial", m.Grass);
            B.Set(road, "railMaterial", m.Rail);
            road.Rebuild();

            // Pins le long de la route (pas sur la maison ni la clinique)
            var pine = Load<GameObject>(PrefabDir + "/World/Pine.prefab");
            var trees = new GameObject("Arbres").transform;
            trees.SetParent(env);
            var rng = new Random(77);
            var samples = Enumerable.Range(0, road.SampleCount).Select(i => road.GetSample(i, out _)).ToArray();
            int placed = 0;
            for (int attempt = 0; attempt < 7000 && placed < 650; attempt++)
            {
                Vector3 basePos = road.GetSample(rng.Next(samples.Length), out Vector3 fwd);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float dist = 11f + (float)Math.Pow(rng.NextDouble(), 1.5) * 45f;
                Vector3 p = basePos + right * (rng.NextDouble() < 0.5 ? -1f : 1f) * dist + fwd * (float)(rng.NextDouble() * 4 - 2);
                if (samples.Min(s => (new Vector2(s.x, s.z) - new Vector2(p.x, p.z)).sqrMagnitude) < 10f * 10f) continue;
                if (InRect(p, new Vector3(1f, 0f, 3f), 22f, 20f) || InRect(p, ClinicOrigin + new Vector3(0f, 0f, 4f), 40f, 52f)) continue;
                p.y = -0.4f;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(pine, scene);
                tree.transform.SetParent(trees);
                tree.transform.SetPositionAndRotation(p, Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0));
                float sc = 0.8f + (float)rng.NextDouble() * 0.9f;
                tree.transform.localScale = new Vector3(sc, sc * (0.9f + (float)rng.NextDouble() * 0.3f), sc);
                tree.isStatic = true;
                placed++;
            }

            // Quelques lampadaires seulement : la route est surtout éclairée par le phare
            var lamp = Load<GameObject>(PrefabDir + "/World/StreetLamp.prefab");
            var lamps = new GameObject("Lampadaires").transform;
            lamps.SetParent(env);
            foreach (float f in new[] { 0.05f, 0.3f, 0.62f, 0.93f })
            {
                Vector3 p = road.GetSample((int)(road.SampleCount * f), out Vector3 fwd);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                var l = (GameObject)PrefabUtility.InstantiatePrefab(lamp, scene);
                l.transform.SetParent(lamps);
                l.transform.SetPositionAndRotation(p + right * (road.RoadWidth * 0.5f + 2.2f), Quaternion.LookRotation(-right));
            }
            return road;
        }

        private static bool InRect(Vector3 p, Vector3 c, float halfX, float halfZ) => Mathf.Abs(p.x - c.x) < halfX && Mathf.Abs(p.z - c.z) < halfZ;

        // ------------------------------------------------------------------ Clinique

        // Repère local de la clinique : porte d'entrée au sud en z = 0, couloir le long de +Z, ascenseur au fond.
        private const float H = 3f;             // hauteur sous plafond
        private const float FloorH = 3.4f;      // d'un niveau à l'autre (plafond + dalle)
        private const float SlotLen = 4.8f;     // longueur d'une chambre le long du couloir
        private const float CorridorStart = 8f, CorridorEnd = 24.4f;
        private const float DoorHalf = 0.57f;

        private enum RoomKind { Patient, Pause, Reserve, Station, Locked }

        private class RoomDef
        {
            public string Label, Model;
            public int Level, Index;
            public bool West, AlwaysInBed;
            public RoomKind Kind;
            public RoomDef(string label, int level, bool west, int index, RoomKind kind, string model = null, bool always = false)
            {
                Label = label; Level = level; West = west; Index = index; Kind = kind; Model = model; AlwaysInBed = always;
            }
            public float Y => Level * FloorH;
            // Chambre à l'ouest : tournée de -90° (sa tête de lit vers le nord) ; à l'est : +90°
            public Vector3 Pos => West ? new Vector3(-3.5f, Y, CorridorStart + 3.2f + SlotLen * Index) : new Vector3(3.5f, Y, CorridorStart + 1.6f + SlotLen * Index);
            public float DoorZ => West ? Pos.z - 1f : Pos.z + 1f;
            public string Id => Label.Replace(' ', '_').Replace("é", "e");
        }

        private static readonly RoomDef[] RoomDefs =
        {
            new RoomDef("Chambre 1", 0, true, 0, RoomKind.Patient, "Claudia"),
            new RoomDef("Chambre 2", 0, true, 1, RoomKind.Patient, "Carla"),
            new RoomDef("Réserve", 0, true, 2, RoomKind.Reserve),
            new RoomDef("Salle de pause", 0, false, 0, RoomKind.Pause),
            new RoomDef("Chambre 3", 0, false, 1, RoomKind.Patient, "Claudia"),
            new RoomDef("Chambre 4", 0, false, 2, RoomKind.Patient, "Carla"),
            // Étage : en sortant de l'ascenseur (bout du couloir, emplacement 2), on a la chambre 5 devant soi ;
            // la salle 9 est tout au fond
            new RoomDef("Chambre 5", 1, true, 2, RoomKind.Patient, "Carla"),
            new RoomDef("Chambre 6", 1, true, 1, RoomKind.Patient, "Claudia"),
            new RoomDef("Chambre 7", 1, true, 0, RoomKind.Patient, "Claudia", true),
            new RoomDef("Poste de soins", 1, false, 2, RoomKind.Station),
            new RoomDef("Chambre 8", 1, false, 1, RoomKind.Patient, "Carla"),
            new RoomDef("Salle 9", 1, false, 0, RoomKind.Locked),
        };

        private class Clinic
        {
            public NightRoster Roster;
            public AdmissionStation Admission;
            public readonly List<PatientCare> Beds = new List<PatientCare>();
            public readonly Dictionary<string, Vector3> RoomCenters = new Dictionary<string, Vector3>();
            public readonly Dictionary<string, Door> Doors = new Dictionary<string, Door>();
            public readonly Dictionary<string, PatientCare> BedByRoom = new Dictionary<string, PatientCare>();
            public HeartMonitor Monitor;
        }

        private static Clinic BuildClinic(Transform env, Transform lighting, Transform gameplay, Scene scene, Mt m, A a,
            Dictionary<string, GameObject> beds, Dictionary<string, GameObject> seated)
        {
            var c = new Clinic();
            var root = new GameObject("Clinique").transform;
            root.SetParent(env);
            root.position = ClinicOrigin;
            var doorPrefab = Load<GameObject>(PrefabDir + "/Horror/Door.prefab");
            var neonPrefab = Load<GameObject>(PrefabDir + "/World/NeonTube.prefab");

            // Parking et dalle
            B.Box(root, "Dalle", new Vector3(0f, -0.515f, 5f), new Vector3(50f, 1f, 62f), m.Gravel, true);
            B.Box(root, "Parking", new Vector3(0f, 0.002f, -12f), new Vector3(30f, 0.01f, 20f), m.Asphalt, false);
            for (int i = 0; i < 6; i++)
                B.Box(root, "Marquage", new Vector3(-10f + i * 4f, 0.016f, -6f), new Vector3(0.12f, 0.01f, 4.5f), m.Line, false);

            var hall = B.Child(root, "Accueil_Hall", Vector3.zero);
            var board = BuildHall(hall, root, scene, m, a, doorPrefab, out var admission, out var seats);
            c.Admission = admission;

            // --- Deux niveaux de couloir
            for (int level = 0; level < 2; level++)
            {
                float y = level * FloorH;
                // Le mur du RDC monte jusque sous la dalle de l'étage : pas de fente visible de l'extérieur
                float wallH = level == 0 ? FloorH - 0.01f : H;
                var lv = B.Child(root, level == 0 ? "RDC" : "Etage", Vector3.zero);
                B.Box(lv, "Sol_Couloir", new Vector3(0f, y - 0.1f, (CorridorStart + CorridorEnd + 0.2f) / 2f), new Vector3(2.3f, 0.2f, CorridorEnd + 0.2f - CorridorStart), m.ClinicFloor, true);
                B.Box(lv, "Plafond_Couloir", new Vector3(0f, y + H + 0.1f, (CorridorStart + CorridorEnd + 0.2f) / 2f), new Vector3(2.3f, 0.2f, CorridorEnd + 0.2f - CorridorStart), m.ClinicCeiling, true);
                foreach (bool west in new[] { true, false })
                {
                    float x = west ? -1.1f : 1.1f;
                    var doors = RoomDefs.Where(r => r.Level == level && r.West == west).Select(r => r.DoorZ).OrderBy(z => z).ToArray();
                    CorridorWall(lv, west ? "Couloir_Mur_Ouest" : "Couloir_Mur_Est", x, CorridorStart, CorridorEnd + 0.2f, doors, y, wallH, m, west ? 1f : -1f);
                }
                if (level == 1)
                {
                    // L'étage s'arrête au-dessus du hall : mur avec une fenêtre sur la nuit
                    WallX(lv, "Couloir_Fond_Sud", -1.2f, 1.2f, CorridorStart - 0.1f, y, H, m.ClinicWall);
                    B.Box(lv, "Fenetre", new Vector3(0f, y + 1.5f, CorridorStart - 0.005f), new Vector3(1f, 0.8f, 0.02f), m.Glass, false);
                    B.Box(root, "Toit_Etage", new Vector3(0f, y + H + 0.45f, 17.4f), new Vector3(10.2f, 0.5f, 19.4f), m.Roof, true);
                }

                var neons = new List<NeonLight>();
                foreach (float z in new[] { 10f, 15f, 19.8f, 23.6f })
                    neons.Add(Instance(neonPrefab, scene, lighting, root.TransformPoint(new Vector3(0f, y + H - 0.03f, z)), Quaternion.identity).GetComponent<NeonLight>());
                SetF(neons[3], "flickerAmount", level == 1 ? 0.45f : 0.2f);
            }

            // --- Salles
            var monitorPrefab = Load<GameObject>(PrefabDir + "/Horror/HeartMonitor.prefab");
            var waiting = B.Child(hall, "Patientes_Assises", Vector3.zero);
            var slots = new List<NightRoster.Slot>();
            int seatIndex = 0;
            foreach (var r in RoomDefs)
            {
                var room = RoomShell(root, r, m);
                c.RoomCenters[r.Label] = room.TransformPoint(new Vector3(-0.6f, 0f, -1.1f));
                var door = RoomDoor(root, r, scene, doorPrefab, m);
                c.Doors[r.Label] = door;

                var neon = Instance(neonPrefab, scene, lighting, room.TransformPoint(new Vector3(-0.6f, H - 0.03f, -0.4f)), room.rotation).GetComponent<NeonLight>();
                SetF(neon, "flickerAmount", r.AlwaysInBed ? 0.5f : 0.1f);

                switch (r.Kind)
                {
                    case RoomKind.Patient:
                        var bedGo = (GameObject)PrefabUtility.InstantiatePrefab(beds[r.Model], scene);
                        bedGo.transform.SetParent(room, false);
                        bedGo.name = "Lit_" + r.Id;
                        var care = bedGo.GetComponent<PatientCare>();
                        c.Beds.Add(care);
                        c.BedByRoom[r.Label] = care;
                        GameObject sit = null;
                        if (!r.AlwaysInBed)
                        {
                            sit = (GameObject)PrefabUtility.InstantiatePrefab(seated[r.Model], scene);
                            sit.name = "Assise_" + r.Id;
                            sit.transform.SetParent(waiting);
                            var seat = seats[seatIndex++ % seats.Length];
                            sit.transform.SetPositionAndRotation(seat.position, seat.rotation);
                            sit.SetActive(false);
                        }
                        slots.Add(new NightRoster.Slot
                        {
                            room = r.Label, bed = care, seated = sit, alwaysInBed = r.AlwaysInBed,
                            fixedName = r.AlwaysInBed ? "Inconnue" : "", fixedLabel = r.AlwaysInBed ? "la patiente du lit 7" : "",
                        });
                        if (r.Label == "Chambre 1")
                            c.Monitor = Instance(monitorPrefab, scene, room, room.TransformPoint(new Vector3(1.25f, 0f, 0.95f)), room.rotation * Quaternion.Euler(0f, 200f, 0f)).GetComponent<HeartMonitor>();
                        break;
                    case RoomKind.Pause: PauseRoom(room, m, a); break;
                    case RoomKind.Station: NurseStation(room, m, a); break;
                    case RoomKind.Reserve: Storeroom(room, m); break;
                    case RoomKind.Locked: SealedRoom(room, m); break;
                }
            }

            BuildElevator(root, scene, m, a);

            var tone = B.Child(root, "Ambiance_Vide", new Vector3(0f, 1.5f, 14f)).gameObject.AddComponent<AudioSource>();
            tone.clip = a.RoomTone; tone.loop = true; tone.playOnAwake = true; tone.volume = 0.3f;
            tone.spatialBlend = 1f; tone.minDistance = 10f; tone.maxDistance = 30f;
            var outside = B.Child(root, "Grillons_Parking", new Vector3(0f, 1f, -14f)).gameObject.AddComponent<AudioSource>();
            outside.clip = a.Crickets; outside.loop = true; outside.playOnAwake = true; outside.volume = 0.25f;
            outside.spatialBlend = 1f; outside.minDistance = 10f; outside.maxDistance = 40f;

            // --- Tirage des patientes de la nuit
            var roster = new GameObject("Patientes_De_La_Nuit").AddComponent<NightRoster>();
            roster.transform.SetParent(gameplay);
            var so = new SerializedObject(roster);
            var list = so.FindProperty("slots");
            list.arraySize = slots.Count;
            for (int i = 0; i < slots.Count; i++)
            {
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("room").stringValue = slots[i].room;
                el.FindPropertyRelative("bed").objectReferenceValue = slots[i].bed;
                el.FindPropertyRelative("seated").objectReferenceValue = slots[i].seated;
                el.FindPropertyRelative("alwaysInBed").boolValue = slots[i].alwaysInBed;
                el.FindPropertyRelative("fixedName").stringValue = slots[i].fixedName;
                el.FindPropertyRelative("fixedLabel").stringValue = slots[i].fixedLabel;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            B.SetArray(roster, "waitingSeats", seats.Cast<Object>().ToArray());
            B.Set(roster, "board", board);
            B.Set(admission, "roster", roster);
            c.Roster = roster;
            return c;
        }

        // ------------------------------------------------------------------ Hall, accueil, salle d'attente

        /// <summary>Hall x[-6,6] z[0,8] : accueil à l'ouest (admissions), salle d'attente à l'est.</summary>
        private static TextMeshPro BuildHall(Transform hall, Transform root, Scene scene, Mt m, A a, GameObject doorPrefab,
            out AdmissionStation admission, out Transform[] seats)
        {
            B.Box(hall, "Sol_Hall", new Vector3(0f, -0.1f, 3.95f), new Vector3(12.4f, 0.2f, 8.1f), m.ClinicFloor, true);
            B.Box(hall, "Plafond_Hall", new Vector3(0f, H + 0.1f, 3.925f), new Vector3(12.4f, 0.2f, 8.05f), m.ClinicCeiling, true);
            B.Box(hall, "Toit_Hall", new Vector3(0f, H + 0.45f, 3.825f), new Vector3(12.8f, 0.5f, 8.25f), m.Roof, true);

            WallX(hall, "Facade_Ouest", -6.2f, -DoorHalf, 0f, 0f, H, m.ClinicWall);
            WallX(hall, "Facade_Est", DoorHalf, 6.2f, 0f, 0f, H, m.ClinicWall);
            B.Box(hall, "Facade_Linteau", new Vector3(0f, (2.2f + H) / 2f, 0f), new Vector3(DoorHalf * 2f, H - 2.2f, 0.2f), m.ClinicWall, true);
            var entry = Instance(doorPrefab, scene, hall, ClinicOrigin, Quaternion.identity);
            entry.name = "Porte_Entree";
            WallZ(hall, "Hall_Mur_Ouest", 0.1f, 8f, -6.1f, 0f, H, m, 0f);
            WallZ(hall, "Hall_Mur_Est", 0.1f, 8f, 6.1f, 0f, H, m, 0f);
            // Mur nord du hall : il bouche aussi le vide entre les chambres et la façade, sur toute la hauteur
            WallX(hall, "Hall_Mur_Nord_Ouest", -6f, -1f, 7.9f, 0f, FloorH - 0.01f, m.ClinicWall);
            WallX(hall, "Hall_Mur_Nord_Est", 1f, 6f, 7.9f, 0f, FloorH - 0.01f, m.ClinicWall);
            // Fenêtres sombres de la façade
            foreach (float x in new[] { -4.2f, -2.4f, 2.4f, 4.2f })
                B.Box(hall, "Fenetre", new Vector3(x, 1.6f, -0.11f), new Vector3(1.1f, 1f, 0.01f), m.Glass, false);

            var sign = B.Child(hall, "Enseigne", new Vector3(0f, 2.65f, -0.16f));
            B.Box(sign, "Panneau", Vector3.zero, new Vector3(3.2f, 0.45f, 0.08f), m.Sign, false);
            var signText = Text3D(sign, "Texte", new Vector3(0f, 0f, -0.045f), Quaternion.identity, "CLINIQUE DES PAINS", 3.2f, new Color(0.06f, 0.1f, 0.08f), new Vector2(3.1f, 0.4f));
            signText.fontStyle = FontStyles.Bold;
            var signLight = B.Child(sign, "Light", new Vector3(0f, -0.4f, -0.8f)).gameObject.AddComponent<Light>();
            signLight.type = LightType.Point; signLight.color = B.ClinicNeon; signLight.intensity = 1.2f; signLight.range = 7f;

            var neonPrefab = Load<GameObject>(PrefabDir + "/World/NeonTube.prefab");
            foreach (var p in new[] { new Vector3(-3.4f, H - 0.03f, 4f), new Vector3(3.4f, H - 0.03f, 4f), new Vector3(0f, H - 0.03f, 6.6f) })
                Instance(neonPrefab, scene, hall, root.TransformPoint(p), Quaternion.Euler(0f, 90f, 0f));

            // Accueil, et tableau blanc des entrées dans son dos (réécrit par le tirage de la nuit)
            admission = BuildAdmissionDesk(hall, m, a, out var plan);

            // Salle d'attente : deux rangées de chaises tournées vers l'accueil
            var waitingRoom = B.Child(hall, "Salle_Attente", Vector3.zero);
            var seatList = new List<Transform>();
            foreach (float x in new[] { 3.3f, 4.7f })
                for (int i = 0; i < 3; i++)
                {
                    var chair = Chair(waitingRoom, $"Chaise_{seatList.Count + 1}", new Vector3(x, 0f, 2.7f + i * 0.72f), -90f, m);
                    seatList.Add(chair);
                }
            seats = seatList.ToArray();
            var lowTable = B.Child(waitingRoom, "Table_Basse", new Vector3(2.2f, 0f, 3.4f));
            B.Box(lowTable, "Plateau", new Vector3(0f, 0.38f, 0f), new Vector3(0.5f, 0.04f, 1.1f), m.Wood, true);
            B.Box(lowTable, "Pied", new Vector3(0f, 0.18f, 0f), new Vector3(0.36f, 0.36f, 0.9f), m.Wood, false);
            for (int i = 0; i < 3; i++)
                Rot(B.Box(lowTable, "Magazine", new Vector3(-0.05f + i * 0.04f, 0.406f + i * 0.007f, -0.3f + i * 0.25f), new Vector3(0.21f, 0.006f, 0.28f), i == 1 ? m.Book : m.Paper, false), 0f, 10f - i * 17f, 0f);
            P(waitingRoom, "Plante", PrimitiveType.Sphere, new Vector3(5.5f, 0.6f, 0.7f), new Vector3(0.6f, 0.9f, 0.6f), Vector3.zero, m.Plant);
            P(waitingRoom, "Pot", PrimitiveType.Cylinder, new Vector3(5.5f, 0.2f, 0.7f), new Vector3(0.4f, 0.2f, 0.4f), Vector3.zero, m.Dark);
            // Distributeur de boissons : seule lueur chaude du hall
            var vending = B.Child(waitingRoom, "Distributeur", new Vector3(5.6f, 0f, 6.9f));
            B.Box(vending, "Caisse", new Vector3(0f, 0.95f, 0f), new Vector3(0.8f, 1.9f, 0.7f), m.Dark, true);
            B.Box(vending, "Vitrine", new Vector3(-0.401f, 1.15f, 0.05f), new Vector3(0.01f, 1.1f, 0.5f), m.WindowWarm, false);
            var vLight = B.Child(vending, "Lueur", new Vector3(-0.8f, 1.2f, 0f)).gameObject.AddComponent<Light>();
            vLight.type = LightType.Point; vLight.color = new Color(1f, 0.75f, 0.45f); vLight.intensity = 0.7f; vLight.range = 3f;
            return plan;
        }

        /// <summary>Chaise d'attente. Son repère : sol sous le bord avant de l'assise, face à +Z local.</summary>
        private static Transform Chair(Transform parent, string name, Vector3 pos, float yaw, Mt m)
        {
            var chair = B.Child(parent, name, pos);
            chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
            B.Box(chair, "Assise", new Vector3(0f, 0.43f, -0.23f), new Vector3(0.5f, 0.06f, 0.46f), m.ChairPlastic, true);
            B.Box(chair, "Dossier", new Vector3(0f, 0.74f, -0.47f), new Vector3(0.5f, 0.5f, 0.04f), m.ChairPlastic, true);
            foreach (var (x, z) in new[] { (-0.22f, -0.03f), (0.22f, -0.03f), (-0.22f, -0.43f), (0.22f, -0.43f) })
                P(chair, "Pied", PrimitiveType.Cylinder, new Vector3(x, 0.2f, z), new Vector3(0.025f, 0.2f, 0.025f), Vector3.zero, m.Chrome);
            return chair;
        }

        /// <summary>
        /// Comptoir d'accueil : dossier d'admission, carte d'identité, deux tampons, et tableau blanc au mur derrière.
        /// Repère local : +Z vers le hall, l'infirmière se tient côté -Z (la caméra y passe pendant l'admission).
        /// Tout est à grande échelle de texte : on doit lire le dossier et la carte sans plisser les yeux.
        /// </summary>
        private static AdmissionStation BuildAdmissionDesk(Transform hall, Mt m, A a, out TextMeshPro board)
        {
            var root = B.Child(hall, "Accueil", new Vector3(-3.9f, 0f, 4f));
            root.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var counter = B.Box(root, "Comptoir", new Vector3(0f, 0.55f, 0.42f), new Vector3(2.6f, 1.1f, 0.22f), m.Wood, true);
            B.Box(root, "Comptoir_Tablette", new Vector3(0f, 1.12f, 0.45f), new Vector3(2.7f, 0.04f, 0.36f), m.Counter, true);
            B.Box(root, "Bureau", new Vector3(0f, 0.74f, -0.05f), new Vector3(2.4f, 0.04f, 0.7f), m.Counter, true);
            B.Box(root, "Caisson", new Vector3(-0.9f, 0.36f, -0.05f), new Vector3(0.5f, 0.72f, 0.6f), m.Wood, true);
            B.Box(root, "Ecran", new Vector3(0.95f, 1f, 0.16f), new Vector3(0.5f, 0.34f, 0.04f), m.TV, false);
            B.Box(root, "Ecran_Lueur", new Vector3(0.95f, 1f, 0.138f), new Vector3(0.45f, 0.28f, 0.005f), m.Sign, false);
            B.Box(root, "Ecran_Pied", new Vector3(0.95f, 0.81f, 0.18f), new Vector3(0.06f, 0.1f, 0.06f), m.Dark, false);
            B.Box(root, "Clavier", new Vector3(0.85f, 0.768f, -0.12f), new Vector3(0.42f, 0.016f, 0.14f), m.Dark, false);
            var lampGo = B.Child(root, "Lampe", new Vector3(-0.55f, 1.05f, 0.1f));
            P(lampGo, "Abat-jour", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.16f, 0.05f, 0.16f), new Vector3(15f, 0f, 0f), m.Dark);
            // Lumière assez blanche pour lire
            var lamp = B.Child(lampGo, "Light", new Vector3(0.1f, -0.08f, -0.15f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point; lamp.color = new Color(1f, 0.93f, 0.82f); lamp.intensity = 1.1f; lamp.range = 2.2f; lamp.shadows = LightShadows.Soft;

            // Dossier A4 posé à plat
            var form = B.Child(root, "Dossier", new Vector3(-0.07f, 0.761f, -0.13f));
            var formBox = B.Box(form, "Feuille", Vector3.zero, new Vector3(0.21f, 0.002f, 0.297f), m.Paper, true);
            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Color ink = new Color(0.08f, 0.09f, 0.14f);
            Text3D(form, "Titre", new Vector3(0f, 0.0015f, 0.128f), flat, "<b>DOSSIER D'ADMISSION</b>", 0.2f, ink, new Vector2(0.2f, 0.03f));
            Text3D(form, "Clinique", new Vector3(0f, 0.0015f, 0.106f), flat, "Clinique des Pains — service de nuit", 0.11f, ink, new Vector2(0.2f, 0.02f));
            string[] names = { "Nom", "Né(e) le", "Motif", "Allergies", "Chambre" };
            var fieldTexts = new List<TextMeshPro>();
            var fieldCols = new List<Collider>();
            for (int i = 0; i < names.Length; i++)
            {
                float z = 0.074f - i * 0.038f;
                var label = Text3D(form, "Libelle_" + names[i], new Vector3(-0.068f, 0.0015f, z), flat, names[i] + " :", 0.13f, ink, new Vector2(0.06f, 0.026f));
                label.alignment = TextAlignmentOptions.Left;
                var field = B.Child(form, "Champ_" + names[i], new Vector3(0.036f, 0.002f, z));
                var t = Text3D(field, "Texte", new Vector3(0f, 0f, 0f), flat, "", 0.18f, new Color(0.03f, 0.08f, 0.38f), new Vector2(0.135f, 0.03f));
                t.alignment = TextAlignmentOptions.Left;
                t.fontStyle = FontStyles.Bold;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.enableAutoSizing = true; t.fontSizeMin = 0.09f; t.fontSizeMax = 0.18f;
                B.Box(form, "Ligne_" + names[i], new Vector3(0.036f, 0.0019f, z - 0.012f), new Vector3(0.135f, 0.0006f, 0.0008f), m.Dark, false);
                if (i < 4)
                {
                    var col = field.gameObject.AddComponent<BoxCollider>();
                    col.size = new Vector3(0.15f, 0.008f, 0.034f);
                    fieldCols.Add(col);
                }
                fieldTexts.Add(t);
            }
            var conformMark = Text3D(form, "Marque_Conforme", new Vector3(0.045f, 0.0025f, -0.114f), Quaternion.Euler(90f, 0f, 8f), "<b>CONFORME</b>", 0.2f, new Color(0.15f, 0.5f, 0.25f, 0.85f), new Vector2(0.18f, 0.03f)).gameObject;
            var admitMark = Text3D(form, "Marque_Admis", new Vector3(-0.05f, 0.0028f, -0.13f), Quaternion.Euler(90f, 0f, -7f), "<b>ADMIS</b>", 0.3f, new Color(0.62f, 0.08f, 0.08f, 0.9f), new Vector2(0.16f, 0.04f)).gameObject;

            // Carte d'identité, plus grande que nature pour être lisible
            var card = B.Child(root, "Carte_Identite", new Vector3(0.17f, 0.762f, -0.1f));
            card.localRotation = Quaternion.Euler(0f, -5f, 0f);
            B.Box(card, "Carte", Vector3.zero, new Vector3(0.16f, 0.003f, 0.1f), m.CardBlue, false);
            B.Box(card, "Photo", new Vector3(-0.052f, 0.0024f, -0.006f), new Vector3(0.04f, 0.0012f, 0.054f), m.Dark, false);
            Text3D(card, "Entete", new Vector3(0.012f, 0.002f, 0.038f), flat, "<b>CARTE D'IDENTITÉ</b>", 0.1f, ink, new Vector2(0.13f, 0.016f));
            var cardName = Text3D(card, "Nom", new Vector3(0.024f, 0.002f, 0.008f), flat, "", 0.13f, ink, new Vector2(0.105f, 0.022f));
            var cardBirth = Text3D(card, "Naissance", new Vector3(0.024f, 0.002f, -0.022f), flat, "", 0.13f, ink, new Vector2(0.105f, 0.022f));
            foreach (var t in new[] { cardName, cardBirth })
            {
                t.alignment = TextAlignmentOptions.Left;
                t.fontStyle = FontStyles.Bold;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.enableAutoSizing = true; t.fontSizeMin = 0.07f; t.fontSizeMax = 0.13f;
            }

            // Tampons
            Transform Stamp(string name, Vector3 pos, Material ink2, string word)
            {
                var s = B.Child(root, name, pos);
                B.Box(s, "Semelle", new Vector3(0f, 0.012f, 0f), new Vector3(0.06f, 0.024f, 0.04f), m.Dark, true);
                P(s, "Manche", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.026f, 0.03f, 0.026f), Vector3.zero, ink2);
                P(s, "Pommeau", PrimitiveType.Sphere, new Vector3(0f, 0.085f, 0f), Vector3.one * 0.036f, Vector3.zero, ink2);
                Text3D(s, "Mot", new Vector3(0f, 0.0245f, 0f), flat, word, 0.07f, B.DirtyWhite, new Vector2(0.06f, 0.015f));
                // Le tampon se déplace : pas « static »
                foreach (var t in s.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                return s;
            }
            var conformStamp = Stamp("Tampon_Conforme", new Vector3(0.34f, 0.76f, -0.2f), m.StampGreen, "CONFORME");
            var admitStamp = Stamp("Tampon_Admis", new Vector3(0.34f, 0.76f, -0.05f), m.StampRed, "ADMIS");

            // Tableau blanc, au mur derrière l'infirmière : on s'y retourne pour noter chaque entrée
            var wb = B.Child(root, "Tableau_Blanc", new Vector3(0f, 1.5f, -2.07f));
            var wbBox = B.Box(wb, "Surface", Vector3.zero, new Vector3(1.5f, 0.95f, 0.03f), m.Whiteboard, true);
            foreach (var (pos, size) in new[] { (new Vector3(0f, 0.485f, 0.01f), new Vector3(1.54f, 0.025f, 0.04f)), (new Vector3(0f, -0.485f, 0.01f), new Vector3(1.54f, 0.025f, 0.04f)),
                                                (new Vector3(-0.76f, 0f, 0.01f), new Vector3(0.025f, 0.99f, 0.04f)), (new Vector3(0.76f, 0f, 0.01f), new Vector3(0.025f, 0.99f, 0.04f)) })
                B.Box(wb, "Cadre", pos, size, m.Chrome, false);
            B.Box(wb, "Rebord", new Vector3(0f, -0.5f, 0.04f), new Vector3(1.3f, 0.02f, 0.07f), m.Chrome, false);
            board = Text3D(wb, "Texte", new Vector3(0f, 0f, 0.0165f), Quaternion.Euler(0f, 180f, 0f), "", 0.36f, new Color(0.1f, 0.18f, 0.5f), new Vector2(1.36f, 0.86f));
            board.alignment = TextAlignmentOptions.TopLeft;
            board.enableAutoSizing = true; board.fontSizeMin = 0.3f; board.fontSizeMax = 0.75f;
            board.fontStyle = FontStyles.Italic;
            var marker = B.Child(wb, "Feutre", new Vector3(0.45f, -0.475f, 0.05f));
            marker.localRotation = Quaternion.Euler(0f, 0f, 90f);
            P(marker, "Corps", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.018f, 0.06f, 0.018f), Vector3.zero, m.Ceramic);
            P(marker, "Bouchon", PrimitiveType.Cylinder, new Vector3(0f, 0.065f, 0f), new Vector3(0.02f, 0.012f, 0.02f), Vector3.zero, m.MarkerBlue);
            var squeak = wb.gameObject.AddComponent<AudioSource>();
            squeak.clip = a.Marker; squeak.loop = true; squeak.playOnAwake = false; squeak.spatialBlend = 0.5f; squeak.volume = 0.5f;
            var boardView = B.Child(root, "ViewPoint_Tableau", new Vector3(0f, 1.55f, -0.95f));
            boardView.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.48f, -2.06f) - boardView.localPosition);

            var st = root.gameObject;
            var view = B.Child(root, "ViewPoint", new Vector3(0.1f, 1.13f, -0.36f));
            view.localRotation = Quaternion.LookRotation(new Vector3(0.1f, 0.76f, -0.1f) - view.localPosition);
            var sfx = st.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0.3f;
            var adm = st.AddComponent<AdmissionStation>();
            B.Set(adm, "careName", "Admission");
            B.Set(adm, "promptText", "Admettre");
            B.Set(adm, "viewPoint", view);
            B.Set(adm, "sfx", sfx);
            B.Set(adm, "successClip", a.Success);
            B.Set(adm, "failClip", a.Fail);
            B.Set(adm, "pickupClip", a.Paper);
            var fso = new SerializedObject(adm);
            var fp = fso.FindProperty("fields");
            fp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                fp.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue = fieldTexts[i];
                fp.GetArrayElementAtIndex(i).FindPropertyRelative("collider").objectReferenceValue = fieldCols[i];
            }
            fso.ApplyModifiedPropertiesWithoutUndo();
            B.Set(adm, "roomText", fieldTexts[4]);
            B.Set(adm, "cardName", cardName);
            B.Set(adm, "cardBirth", cardBirth);
            B.Set(adm, "conformStamp", conformStamp);
            B.Set(adm, "admitStamp", admitStamp);
            B.Set(adm, "conformMark", conformMark);
            B.Set(adm, "admitMark", admitMark);
            B.Set(adm, "boardView", boardView);
            B.Set(adm, "boardText", board);
            B.Set(adm, "boardCollider", wbBox.GetComponent<Collider>());
            B.Set(adm, "marker", marker);
            B.Set(adm, "markerLoop", squeak);
            B.Set(adm, "stampClip", a.Stamp);
            B.Set(adm, "paperClip", a.Paper);
            var hl = st.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", new Object[] { formBox.GetComponent<Renderer>(), counter.GetComponent<Renderer>() });
            return adm;
        }

        // ------------------------------------------------------------------ Salles

        /// <summary>Murs, sol et plafond d'une salle. Repère local (celui du lit) : couloir en z = -2.35, mur du fond en z = +1.25.</summary>
        private static Transform RoomShell(Transform root, RoomDef r, Mt m)
        {
            float wallH = r.Level == 0 ? FloorH - 0.01f : H;
            var room = B.Child(root, r.Id, r.Pos);
            room.localRotation = Quaternion.Euler(0f, r.West ? -90f : 90f, 0f);
            B.Box(room, "Sol", new Vector3(-0.8f, -0.1f, -0.575f), new Vector3(4.6f, 0.2f, 3.55f), m.ClinicFloor, true);
            B.Box(room, "Plafond", new Vector3(-0.8f, H + 0.1f, -0.575f), new Vector3(4.6f, 0.2f, 3.55f), m.ClinicCeiling, true);
            B.Box(room, "Mur_Fond", new Vector3(-0.8f, wallH / 2f, 1.25f), new Vector3(4.78f, wallH, 0.2f), m.ClinicWall, true);
            B.Box(room, "Mur_Tete", new Vector3(1.5f, wallH / 2f, -0.55f), new Vector3(0.2f, wallH, 3.5f), m.ClinicWall, true);
            B.Box(room, "Mur_Pied", new Vector3(-3.1f, wallH / 2f, -0.55f), new Vector3(0.2f, wallH, 3.5f), m.ClinicWall, true);
            B.Box(room, "Lambris", new Vector3(-0.8f, 0.45f, 1.14f), new Vector3(4.38f, 0.9f, 0.02f), m.Curtain, false);
            return room;
        }

        private static Door RoomDoor(Transform root, RoomDef r, Scene scene, GameObject doorPrefab, Mt m)
        {
            float x = r.West ? -1.1f : 1.1f;
            var door = Instance(doorPrefab, scene, root, root.TransformPoint(new Vector3(x, r.Y, r.DoorZ)), Quaternion.Euler(0f, r.West ? 90f : -90f, 0f));
            door.name = "Porte_" + r.Id;
            // Toutes les portes sont fermées au début de la garde
            SetB(door.GetComponent<Door>(), "startOpen", false);
            // Petite plaquette murale à côté de la porte (côté entrée du couloir), à hauteur des yeux
            float wallX = r.West ? -0.99f : 0.99f;
            var plate = B.Child(root, "Plaquette_" + r.Id, new Vector3(wallX, r.Y + 1.5f, r.DoorZ - 0.78f));
            plate.localRotation = Quaternion.Euler(0f, r.West ? -90f : 90f, 0f);
            B.Box(plate, "Support", new Vector3(0f, 0f, 0.006f), new Vector3(0.3f, 0.11f, 0.012f), m.Steel, false);
            B.Box(plate, "Fond", new Vector3(0f, 0f, -0.0005f), new Vector3(0.28f, 0.09f, 0.002f), m.Paper, false);
            Text3D(plate, "Texte", new Vector3(0f, 0f, -0.003f), Quaternion.identity, r.Label, 0.32f, B.Hex("1E2440"), new Vector2(0.26f, 0.08f));
            return door.GetComponent<Door>();
        }

        /// <summary>Salle de pause. La porte est en (-1, -2.35) : rien ne doit se trouver devant.</summary>
        private static void PauseRoom(Transform room, Mt m, A a)
        {
            var t = B.Child(room, "Table", new Vector3(-1.85f, 0f, -0.4f));
            B.Box(t, "Plateau", new Vector3(0f, 0.74f, 0f), new Vector3(0.7f, 0.04f, 1f), m.Wood, true);
            P(t, "Pied", PrimitiveType.Cylinder, new Vector3(0f, 0.36f, 0f), new Vector3(0.08f, 0.36f, 0.08f), Vector3.zero, m.Chrome);
            P(t, "Tasse", PrimitiveType.Cylinder, new Vector3(0.1f, 0.8f, 0.2f), new Vector3(0.08f, 0.05f, 0.08f), Vector3.zero, m.Ceramic);
            Rot(B.Box(t, "Journal", new Vector3(-0.05f, 0.764f, -0.2f), new Vector3(0.3f, 0.008f, 0.4f), m.Paper, false), 0f, 14f, 0f);
            Chair(room, "Chaise_1", new Vector3(-2.45f, 0f, -0.4f), 90f, m);
            Chair(room, "Chaise_2", new Vector3(-1.25f, 0f, -0.4f), -90f, m);
            // Machine à café sur un meuble bas (placards), frigo contre le mur du fond
            var coffee = B.Child(room, "Machine_Cafe", new Vector3(0.6f, 0f, 0.9f));
            CabinetRun(coffee, "Meuble", "le placard", Vector3.zero, 0f, 2, 0.7f, 0f, 0.9f, 0.5f, 0, m.Cabinet, m.Cabinet, m, a, true,
                (f, c, w, d) => B.Box(f, "Boite_Cafe", c + new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.16f, 0.1f), m.Cardboard, false));
            B.Box(coffee, "Plan", new Vector3(0f, 0.92f, 0f), new Vector3(1.44f, 0.04f, 0.54f), m.Counter, true);
            B.Box(coffee, "Machine", new Vector3(-0.3f, 1.12f, 0.05f), new Vector3(0.3f, 0.36f, 0.3f), m.Dark, false);
            B.Box(coffee, "Voyant", new Vector3(-0.3f, 1.2f, -0.101f), new Vector3(0.03f, 0.03f, 0.005f), m.ButtonGlow, false);
            Fridge(room, "Frigo", new Vector3(-2.65f, 0f, 0.85f), -90f, 0.6f, 1.5f, 0.6f, m, a, 77);
            // Casiers du personnel (contre le mur, façade vers la salle)
            CabinetRun(room, "Casiers", "le casier", new Vector3(1.15f, 0f, -1.14f), 90f, 3, 0.46f, 0f, 1.9f, 0.44f, 1, m.Locker, m.Locker, m, a, true,
                (f, c, w, d) =>
                {
                    if (c.y < 0.2f) B.Box(f, "Chaussures", c + new Vector3(0f, 0.05f, 0f), new Vector3(0.24f, 0.1f, 0.26f), m.Dark, false);
                    else B.Box(f, "Blouse", c + new Vector3(0f, 0.35f, 0.02f), new Vector3(0.34f, 0.7f, 0.06f), m.Ceramic, false);
                });
            var light = B.Child(room, "Lumiere_Chaude", new Vector3(-0.8f, 2.4f, -0.5f));
            WarmLight(light, Vector3.zero, 0.9f, 5f);
        }

        private static void NurseStation(Transform room, Mt m, A a)
        {
            var desk = B.Child(room, "Bureau", new Vector3(-0.6f, 0f, 0.8f));
            B.Box(desk, "Plateau", new Vector3(0f, 0.74f, 0f), new Vector3(2.2f, 0.04f, 0.7f), m.Counter, true);
            B.Box(desk, "Caisson", new Vector3(0.8f, 0.36f, 0.01f), new Vector3(0.5f, 0.72f, 0.58f), m.Cabinet, true);
            B.Box(desk, "Ecran", new Vector3(-0.3f, 1f, 0.2f), new Vector3(0.5f, 0.34f, 0.04f), m.TV, false);
            B.Box(desk, "Ecran_Lueur", new Vector3(-0.3f, 1f, 0.178f), new Vector3(0.45f, 0.28f, 0.005f), m.Sign, false);
            B.Box(desk, "Telephone", new Vector3(0.55f, 0.79f, 0.1f), new Vector3(0.2f, 0.06f, 0.18f), m.Dark, false);
            for (int i = 0; i < 4; i++)
                Rot(B.Box(desk, "Feuille", new Vector3(0.1f + i * 0.03f, 0.762f + i * 0.002f, -0.1f), new Vector3(0.21f, 0.0015f, 0.297f), m.Paper, false), 0f, -10f + i * 9f, 0f);
            // Tiroirs du caisson, côté chaise
            for (int i = 0; i < 3; i++)
            {
                Drawer(desk, $"Tiroir_{i + 1}", "le tiroir", new Vector3(0.8f, 0.6f - i * 0.23f, -0.29f), Vector3.back, 0.46f, 0.2f, 0.5f, m.Cabinet, m, a, out var tray);
                Rot(B.Box(tray, "Papiers", new Vector3(0f, -0.07f, 0f), new Vector3(0.21f, 0.02f, 0.3f), m.Paper, false), 0f, 6f * i, 0f);
                if (i == 0) P(tray, "Stylo", PrimitiveType.Cylinder, new Vector3(0.1f, -0.06f, 0.05f), new Vector3(0.012f, 0.07f, 0.012f), new Vector3(90f, 30f, 0f), m.Book);
            }
            Chair(room, "Chaise", new Vector3(-0.6f, 0f, 0.15f), 0f, m);
            // Armoire à pharmacie, portes vitrées
            CabinetRun(room, "Armoire_Pharmacie", "l'armoire", new Vector3(1.15f, 0f, -0.9f), 90f, 2, 0.55f, 0f, 2f, 0.45f, 3, m.Cabinet, m.Glass, m, a, true,
                (f, c, w, d) =>
                {
                    if (c.y < 0.2f) return;
                    for (int k = 0; k < 2; k++)
                        B.Box(f, "Boite", c + new Vector3(-0.12f + k * 0.24f, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.16f), k == 0 ? m.Paper : m.CardBlue, false);
                });
        }

        private static void Storeroom(Transform room, Mt m)
        {
            for (int s = 0; s < 2; s++)
            {
                var shelf = B.Child(room, "Etagere", new Vector3(-1.9f + s * 2.2f, 0f, 0.9f));
                for (int k = 0; k < 4; k++)
                    B.Box(shelf, "Planche", new Vector3(0f, 0.3f + k * 0.5f, 0f), new Vector3(1.6f, 0.03f, 0.45f), m.Chrome, true);
                for (int k = 0; k < 6; k++)
                    B.Box(shelf, "Carton", new Vector3(-0.55f + (k % 3) * 0.5f, 0.48f + (k / 3) * 1f, 0f), new Vector3(0.4f, 0.32f, 0.38f), m.Cardboard, false);
            }
        }

        private static void SealedRoom(Transform room, Mt m)
        {
            // On n'y entre pas cette nuit. Un lit vide, une veilleuse rouge.
            var bed = B.Child(room, "Lit_Vide", Vector3.zero);
            B.Box(bed, "Cadre", new Vector3(0f, 0.42f, 0.55f), new Vector3(2f, 0.08f, 0.95f), m.Chrome, true);
            B.Box(bed, "Matelas", new Vector3(0f, 0.53f, 0.55f), new Vector3(1.95f, 0.14f, 0.92f), m.Curtain, true);
            var glow = B.Child(room, "Veilleuse", new Vector3(1.3f, 0.4f, 1.1f)).gameObject.AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(1f, 0.15f, 0.1f); glow.intensity = 0.6f; glow.range = 3f;
        }

        // ------------------------------------------------------------------ Ascenseur

        /// <summary>Une cabine identique par étage au fond du couloir ; le composant Elevator passe de l'une à l'autre.</summary>
        private static void BuildElevator(Transform root, Scene scene, Mt m, A a)
        {
            var lift = B.Child(root, "Ascenseur", Vector3.zero);
            var elevator = lift.gameObject.AddComponent<Elevator>();
            var so = new SerializedObject(elevator);
            var stops = so.FindProperty("stops");
            stops.arraySize = 2;
            var buttons = new List<(ElevatorButton b, int stop)>();
            for (int level = 0; level < 2; level++)
            {
                float y = level * FloorH;
                var lv = B.Child(lift, level == 0 ? "Cabine_RDC" : "Cabine_Etage", new Vector3(0f, y, 0f));
                // Mur du fond du couloir percé de la porte palière
                float wallH = level == 0 ? FloorH - 0.01f : H;
                WallX(lv, "Mur_Palier_Ouest", -1f, -0.6f, CorridorEnd + 0.1f, 0f, wallH, m.ClinicWall);
                WallX(lv, "Mur_Palier_Est", 0.6f, 1f, CorridorEnd + 0.1f, 0f, wallH, m.ClinicWall);
                B.Box(lv, "Linteau", new Vector3(0f, (2.15f + wallH) / 2f, CorridorEnd + 0.1f), new Vector3(1.2f, wallH - 2.15f, 0.2f), m.ClinicWall, true);
                B.Box(lv, "Encadrement", new Vector3(0f, 2.17f, CorridorEnd - 0.005f), new Vector3(1.3f, 0.05f, 0.01f), m.Steel, false);
                // Afficheur au-dessus des portes : étage de la cabine, flèche qui clignote quand elle arrive
                B.Box(lv, "Afficheur_Palier", new Vector3(0f, 2.4f, CorridorEnd - 0.006f), new Vector3(0.46f, 0.16f, 0.012f), m.Display, false);
                var landing = Text3D(lv, "Afficheur_Palier_Texte", new Vector3(0f, 2.4f, CorridorEnd - 0.014f), Quaternion.identity, "RDC", 1.1f, new Color(1f, 0.55f, 0.15f), new Vector2(0.44f, 0.15f));

                // Cabine : z de CorridorEnd + 0.2 à + 2.4
                const float z0 = CorridorEnd + 0.2f, depth = 2.2f;
                float zc = z0 + depth / 2f;
                B.Box(lv, "Cabine_Sol", new Vector3(0f, -0.1f, zc), new Vector3(2.2f, 0.2f, depth), m.Steel, true);
                B.Box(lv, "Cabine_Plafond", new Vector3(0f, 2.5f, zc), new Vector3(2.2f, 0.2f, depth), m.Steel, true);
                B.Box(lv, "Cabine_Fond", new Vector3(0f, wallH / 2f, z0 + depth + 0.1f), new Vector3(2.6f, wallH, 0.2f), m.Steel, true);
                B.Box(lv, "Cabine_Ouest", new Vector3(-1.2f, wallH / 2f, zc), new Vector3(0.2f, wallH, depth), m.Steel, true);
                B.Box(lv, "Cabine_Est", new Vector3(1.2f, wallH / 2f, zc), new Vector3(0.2f, wallH, depth), m.Steel, true);
                B.Box(lv, "Gaine", new Vector3(0f, (2.6f + wallH) / 2f, zc), new Vector3(2.2f, wallH - 2.6f, depth), m.Dark, false);
                B.Box(lv, "Main_Courante", new Vector3(0f, 0.95f, z0 + depth - 0.04f), new Vector3(1.6f, 0.04f, 0.04f), m.Chrome, false);
                B.Box(lv, "Miroir", new Vector3(0f, 1.5f, z0 + depth - 0.005f), new Vector3(1.4f, 1f, 0.01f), m.Glass, false);
                B.Box(lv, "Plafonnier", new Vector3(0f, 2.395f, zc), new Vector3(0.8f, 0.01f, 0.8f), m.Sign, false);
                var cl = B.Child(lv, "Lumiere_Cabine", new Vector3(0f, 2.2f, zc)).gameObject.AddComponent<Light>();
                cl.type = LightType.Point; cl.color = B.ClinicNeon; cl.intensity = 1.1f; cl.range = 3.2f;
                var cabin = B.Child(lv, "Repere_Cabine", new Vector3(0f, 0f, zc));

                // Portes coulissantes (glissent sous les parois de la cabine)
                // Dans l'épaisseur du mur, pile dans l'ouverture (1,2 × 2,15 m) : en s'ouvrant elles rentrent dans le mur
                var doors = B.Child(lv, "Portes", new Vector3(0f, 0f, CorridorEnd + 0.1f));
                var left = B.Box(doors, "Porte_Gauche", new Vector3(-0.3f, 1.075f, 0f), new Vector3(0.6f, 2.15f, 0.05f), m.Steel, true).transform;
                var right = B.Box(doors, "Porte_Droite", new Vector3(0.3f, 1.075f, 0f), new Vector3(0.6f, 2.15f, 0.05f), m.Steel, true).transform;
                foreach (float x in new[] { -0.625f, 0.625f })
                    B.Box(lv, "Montant", new Vector3(x, 1.085f, CorridorEnd - 0.005f), new Vector3(0.05f, 2.17f, 0.01f), m.Steel, false);
                // Les portes bougent : surtout pas « static » (sinon elles restent figées à l'écran)
                left.gameObject.isStatic = right.gameObject.isStatic = false;

                // Afficheur côté cabine, au-dessus des portes
                B.Box(lv, "Afficheur_Cabine", new Vector3(0f, 2.32f, z0 + 0.006f), new Vector3(0.36f, 0.13f, 0.012f), m.Display, false);
                var inside = Text3D(lv, "Afficheur_Cabine_Texte", new Vector3(0f, 2.32f, z0 + 0.014f), Quaternion.Euler(0f, 180f, 0f), "RDC", 0.9f, new Color(1f, 0.55f, 0.15f), new Vector2(0.34f, 0.12f));

                // Sons de cet étage (aux portes) et musique de la cabine
                var sound = B.Child(lv, "Son_Portes", new Vector3(0f, 2f, CorridorEnd + 0.3f)).gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false; sound.spatialBlend = 1f; sound.minDistance = 2f; sound.maxDistance = 18f;
                var music = B.Child(lv, "Musique", new Vector3(0f, 2.3f, zc)).gameObject.AddComponent<AudioSource>();
                music.clip = a.LiftMusic; music.loop = true; music.playOnAwake = true; music.volume = 0.3f;
                music.spatialBlend = 1f; music.minDistance = 0.8f; music.maxDistance = 6f; music.rolloffMode = AudioRolloffMode.Linear;

                var st = stops.GetArrayElementAtIndex(level);
                st.FindPropertyRelative("label").stringValue = level == 0 ? "RDC" : "Étage";
                st.FindPropertyRelative("cabin").objectReferenceValue = cabin;
                st.FindPropertyRelative("doorLeft").objectReferenceValue = left;
                st.FindPropertyRelative("doorRight").objectReferenceValue = right;
                st.FindPropertyRelative("cabinLight").objectReferenceValue = cl;
                st.FindPropertyRelative("sound").objectReferenceValue = sound;
                st.FindPropertyRelative("music").objectReferenceValue = music;
                st.FindPropertyRelative("landingDisplay").objectReferenceValue = landing;
                st.FindPropertyRelative("cabinDisplay").objectReferenceValue = inside;

                buttons.Add((Button(lv, "Bouton_Appel", new Vector3(0.85f, 1.15f, CorridorEnd - 0.01f), Quaternion.identity, m, a), level));
                buttons.Add((Button(lv, "Bouton_Cabine", new Vector3(1.09f, 1.15f, z0 + 0.5f), Quaternion.Euler(0f, 90f, 0f), m, a), level + 10));
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var hum = B.Child(lift, "Bourdonnement", Vector3.zero).gameObject.AddComponent<AudioSource>();
            hum.clip = a.LiftHum; hum.loop = true; hum.playOnAwake = false; hum.volume = 0.5f; hum.spatialBlend = 0.6f;
            B.Set(elevator, "hum", hum);
            B.Set(elevator, "dingClip", a.Ding);
            B.Set(elevator, "doorsClip", a.Slide);
            foreach (var (b, code) in buttons)
            {
                B.Set(b, "elevator", elevator);
                SetI(b, "stop", code % 10);
                SetB(b, "inCabin", code >= 10);
            }
        }

        private static ElevatorButton Button(Transform parent, string name, Vector3 pos, Quaternion rot, Mt m, A a)
        {
            var root = B.Child(parent, name, pos);
            root.localRotation = rot;
            B.Box(root, "Plaque", Vector3.zero, new Vector3(0.12f, 0.2f, 0.02f), m.Steel, true);
            B.Box(root, "Bouton", new Vector3(0f, 0f, -0.013f), new Vector3(0.045f, 0.045f, 0.01f), m.Chrome, false);
            var lamp = B.Box(root, "Voyant", new Vector3(0f, 0.06f, -0.012f), new Vector3(0.02f, 0.02f, 0.006f), m.ButtonGlow, false);
            var click = root.gameObject.AddComponent<AudioSource>();
            click.clip = a.Click; click.playOnAwake = false; click.spatialBlend = 1f; click.volume = 0.6f;
            var b = root.gameObject.AddComponent<ElevatorButton>();
            B.Set(b, "lamp", lamp.GetComponent<Renderer>());
            B.Set(b, "cap", root.Find("Bouton"));
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            B.Set(b, "click", click);
            var hl = root.gameObject.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", new Object[] { root.Find("Bouton").GetComponent<Renderer>() });
            return b;
        }

        // ------------------------------------------------------------------ Meubles qui s'ouvrent

        /// <summary>
        /// Porte sur charnière : pivot sur le bord <paramref name="hinge"/>, panneau qui s'étend le long de
        /// <paramref name="span"/> et s'ouvre du côté de <paramref name="outward"/> (repère du parent).
        /// </summary>
        private static Openable HingedDoor(Transform parent, string name, string label, Vector3 hinge, Vector3 span, Vector3 outward,
            float width, float height, float thickness, float angle, Material mat, Mt m, A a)
        {
            span = span.normalized;
            outward = outward.normalized;
            var pivot = B.Child(parent, name, hinge);
            Vector3 Size(float alongSpan, float h, float alongOut) =>
                new Vector3(Mathf.Abs(span.x) * alongSpan + Mathf.Abs(outward.x) * alongOut, h, Mathf.Abs(span.z) * alongSpan + Mathf.Abs(outward.z) * alongOut);
            var panel = B.Box(pivot, "Panneau", span * (width / 2f) + outward * (thickness / 2f), Size(width, height, thickness), mat, true);
            var handle = B.Box(pivot, "Poignee", span * (width - 0.05f) + outward * (thickness + 0.01f), Size(0.02f, Mathf.Min(0.16f, height * 0.4f), 0.02f), m.Chrome, false);
            // Le bord libre part du côté « extérieur »
            float sign = Mathf.Sign(Vector3.Cross(span, outward).y);
            return MakeOpenable(pivot, label, Openable.Kind.Hinge, angle * sign, Vector3.zero, a, panel.GetComponent<Renderer>(), handle.GetComponent<Renderer>());
        }

        /// <summary>Tiroir : façade au ras du meuble, caisson caché dedans, qui coulisse vers <paramref name="outward"/>.</summary>
        private static Openable Drawer(Transform parent, string name, string label, Vector3 front, Vector3 outward, float width, float height, float depth,
            Material mat, Mt m, A a, out Transform tray)
        {
            outward = outward.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 Size(float alongSide, float h, float alongOut) =>
                new Vector3(Mathf.Abs(side.x) * alongSide + Mathf.Abs(outward.x) * alongOut, h, Mathf.Abs(side.z) * alongSide + Mathf.Abs(outward.z) * alongOut);
            var pivot = B.Child(parent, name, front);
            var face = B.Box(pivot, "Facade", Vector3.zero, Size(width, height, 0.02f), mat, true);
            var handle = B.Box(pivot, "Poignee", outward * 0.018f, Size(width * 0.35f, 0.015f, 0.015f), m.Chrome, false);
            tray = B.Child(pivot, "Caisson", -outward * (depth / 2f));
            B.Box(tray, "Fond", new Vector3(0f, -height / 2f + 0.02f, 0f), Size(width - 0.04f, 0.01f, depth - 0.02f), m.Dark, false);
            foreach (float k in new[] { -1f, 1f })
                B.Box(tray, "Cote", side * (k * (width / 2f - 0.025f)) + Vector3.up * -0.01f, Size(0.01f, height - 0.06f, depth - 0.02f), mat, false);
            B.Box(tray, "Dos", -outward * (depth / 2f - 0.015f) + Vector3.up * -0.01f, Size(width - 0.04f, height - 0.06f, 0.01f), mat, false);
            return MakeOpenable(pivot, label, Openable.Kind.Slide, 0f, outward * (depth * 0.7f), a, face.GetComponent<Renderer>(), handle.GetComponent<Renderer>());
        }

        private static Openable MakeOpenable(Transform pivot, string label, Openable.Kind kind, float angle, Vector3 slide, A a, params Renderer[] highlight)
        {
            foreach (var t in pivot.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var src = pivot.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1f; src.maxDistance = 10f;
            var op = pivot.gameObject.AddComponent<Openable>();
            B.Set(op, "objectName", label);
            SetI(op, "kind", (int)kind);
            B.Set(op, "moving", pivot);
            SetF(op, "openAngle", angle);
            Prop(op, "slideOffset", pp => pp.vector3Value = slide);
            B.Set(op, "source", src);
            B.Set(op, "openClip", a.CabOpen);
            B.Set(op, "closeClip", a.CabClose);
            var hl = pivot.gameObject.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", highlight.Cast<Object>().ToArray());
            return op;
        }

        /// <summary>
        /// Rangée de placards creux (repère : façade vers -Z, rangée le long de X, sol en y = 0).
        /// <paramref name="fill"/> remplit chaque case : (case, centre du fond de la case, largeur, profondeur).
        /// </summary>
        private static Transform CabinetRun(Transform parent, string name, string label, Vector3 pos, float yaw, int doors, float doorW, float y0,
            float height, float depth, int shelves, Material body, Material doorMat, Mt m, A a, bool solid, Action<Transform, Vector3, float, float> fill)
        {
            var frame = B.Child(parent, name, pos);
            frame.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float run = doors * doorW;
            float baseH = y0 < 0.01f ? 0.08f : 0.02f;
            B.Box(frame, "Fond", new Vector3(0f, y0 + height / 2f, depth / 2f - 0.01f), new Vector3(run, height, 0.02f), body, true);
            B.Box(frame, "Dessus", new Vector3(0f, y0 + height - 0.01f, 0f), new Vector3(run, 0.02f, depth), body, false);
            B.Box(frame, "Dessous", new Vector3(0f, y0 + baseH / 2f, 0f), new Vector3(run, baseH, depth), y0 < 0.01f ? m.Dark : body, false);
            for (int i = 0; i <= doors; i++)
                B.Box(frame, "Montant", new Vector3(-run / 2f + i * doorW, y0 + height / 2f, 0f), new Vector3(0.02f, height, depth), body, false);
            var levels = new List<float> { y0 + baseH };
            for (int k = 1; k <= shelves; k++)
            {
                float y = y0 + baseH + (height - baseH) * k / (shelves + 1f);
                B.Box(frame, "Etagere", new Vector3(0f, y, 0.01f), new Vector3(run - 0.02f, 0.015f, depth - 0.04f), body, false);
                levels.Add(y + 0.0075f);
            }
            if (solid)
            {
                // Volume de collision (on ne rentre pas dans le meuble ouvert)
                var col = B.Child(frame, "Collision", new Vector3(0f, y0 + height / 2f, 0.01f)).gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(run, height, depth - 0.02f);
            }
            if (fill != null)
                for (int i = 0; i < doors; i++)
                    foreach (float y in levels)
                        fill(frame, new Vector3(-run / 2f + (i + 0.5f) * doorW, y, 0.02f), doorW - 0.04f, depth - 0.06f);
            for (int i = 0; i < doors; i++)
            {
                float x0 = -run / 2f + i * doorW;
                bool left = i % 2 == 0;
                HingedDoor(frame, $"Porte_{i + 1}", label, new Vector3(left ? x0 + 0.005f : x0 + doorW - 0.005f, y0 + height / 2f, -depth / 2f),
                    left ? Vector3.right : Vector3.left, Vector3.back, doorW - 0.01f, height - 0.02f, 0.02f, 105f, doorMat, m, a);
            }
            return frame;
        }

        /// <summary>Frigo creux, éclairé à l'ouverture (repère : façade vers -Z, sol en y = 0).</summary>
        private static Transform Fridge(Transform parent, string name, Vector3 pos, float yaw, float w, float h, float d, Mt m, A a, int seed)
        {
            var frame = B.Child(parent, name, pos);
            frame.localRotation = Quaternion.Euler(0f, yaw, 0f);
            B.Box(frame, "Dos", new Vector3(0f, h / 2f, d / 2f - 0.05f), new Vector3(w, h, 0.1f), m.Fridge, true);
            foreach (float k in new[] { -1f, 1f })
                B.Box(frame, "Flanc", new Vector3(k * (w / 2f - 0.02f), h / 2f, 0f), new Vector3(0.04f, h, d), m.Fridge, true);
            B.Box(frame, "Dessus", new Vector3(0f, h - 0.02f, 0f), new Vector3(w, 0.04f, d), m.Fridge, false);
            B.Box(frame, "Dessous", new Vector3(0f, 0.04f, 0f), new Vector3(w, 0.08f, d), m.Fridge, false);
            B.Box(frame, "Paroi", new Vector3(0f, h / 2f, d / 2f - 0.101f), new Vector3(w - 0.08f, h - 0.12f, 0.002f), m.FridgeInside, false);
            var rng = new Random(seed);
            foreach (float f in new[] { 0.3f, 0.55f, 0.78f })
            {
                float y = h * f;
                B.Box(frame, "Clayette", new Vector3(0f, y, 0.0f), new Vector3(w - 0.08f, 0.01f, d - 0.14f), m.FridgeInside, false);
                // Un peu de tout : bouteilles, canettes, boîtes, restes
                for (int i = 0; i < 3; i++)
                {
                    float x = -w / 2f + 0.1f + i * (w - 0.2f) / 2f + (float)rng.NextDouble() * 0.04f;
                    float z = -0.05f + (float)rng.NextDouble() * 0.1f;
                    switch (rng.Next(4))
                    {
                        case 0: P(frame, "Bouteille", PrimitiveType.Cylinder, new Vector3(x, y + 0.12f, z), new Vector3(0.07f, 0.115f, 0.07f), Vector3.zero, m.Bottle); break;
                        case 1: P(frame, "Canette", PrimitiveType.Cylinder, new Vector3(x, y + 0.065f, z), new Vector3(0.065f, 0.06f, 0.065f), Vector3.zero, m.Can); break;
                        case 2: B.Box(frame, "Boite", new Vector3(x, y + 0.05f, z), new Vector3(0.14f, 0.09f, 0.12f), m.Cardboard, false); break;
                        default: B.Box(frame, "Brique", new Vector3(x, y + 0.1f, z), new Vector3(0.07f, 0.19f, 0.07f), m.Paper, false); break;
                    }
                }
            }
            var col = B.Child(frame, "Collision", new Vector3(0f, h / 2f, 0.01f)).gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(w, h, d - 0.02f);
            var light = B.Child(frame, "Lumiere", new Vector3(0f, h * 0.88f, -0.05f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(0.85f, 0.94f, 1f); light.intensity = 0.9f; light.range = 1.4f; light.shadows = LightShadows.None;
            light.enabled = false;
            var door = HingedDoor(frame, "Porte", "le frigo", new Vector3(-w / 2f, h / 2f, -d / 2f), Vector3.right, Vector3.back, w, h - 0.02f, 0.05f, 105f, m.Fridge, m, a);
            B.Set(door, "innerLight", light);
            return frame;
        }

        // ------------------------------------------------------------------ Murs

        /// <summary>Mur le long de Z (épaisseur en X). <paramref name="wainSide"/> : face qui reçoit le lambris (-1, +1, 0 = aucun).</summary>
        private static void WallZ(Transform p, string name, float za, float zb, float x, float y0, float h, Mt m, float wainSide)
        {
            if (zb - za < 0.01f) return;
            B.Box(p, name, new Vector3(x, y0 + h / 2f, (za + zb) / 2f), new Vector3(0.2f, h, zb - za), m.ClinicWall, true);
            // Le lambris s'arrête 1 cm avant chaque ouverture : il ne traverse plus les portes
            if (wainSide != 0f && zb - za > 0.04f)
                B.Box(p, name + "_Lambris", new Vector3(x + wainSide * 0.11f, y0 + 0.45f, (za + zb) / 2f), new Vector3(0.02f, 0.9f, zb - za - 0.02f), m.Curtain, false);
        }

        /// <summary>Mur le long de X (épaisseur en Z).</summary>
        private static void WallX(Transform p, string name, float xa, float xb, float z, float y0, float h, Material mat)
        {
            if (xb - xa < 0.01f) return;
            B.Box(p, name, new Vector3((xa + xb) / 2f, y0 + h / 2f, z), new Vector3(xb - xa, h, 0.2f), mat, true);
        }

        private static void CorridorWall(Transform p, string name, float x, float z0, float z1, float[] doorZs, float y0, float h, Mt m, float wainSide)
        {
            float z = z0;
            foreach (float d in doorZs)
            {
                WallZ(p, name, z, d - DoorHalf, x, y0, h, m, wainSide);
                B.Box(p, name + "_Linteau", new Vector3(x, y0 + (2.2f + h) / 2f, d), new Vector3(0.2f, h - 2.2f, DoorHalf * 2f), m.ClinicWall, true);
                z = d + DoorHalf;
            }
            WallZ(p, name, z, z1, x, y0, h, m, wainSide);
        }

        private static TextMeshPro Text3D(Transform parent, string name, Vector3 pos, Quaternion rot, string text, float size, Color color, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            ((RectTransform)go.transform).sizeDelta = box;
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            return t;
        }

        // ------------------------------------------------------------------ Helpers

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException($"[Mowtow] J4 : asset introuvable {path} (lancer les builders J0 à J3).");
            return asset;
        }

        private static T Ev<T>(Transform parent, string name, float stress, float delay) where T : HorrorEvent
        {
            var e = new GameObject(name).AddComponent<T>();
            e.transform.SetParent(parent, false);
            SetF(e, "stress", stress);
            SetF(e, "delay", delay);
            return e;
        }

        private static ObjectiveEvent Objective(Transform parent, string name, string text)
        {
            var e = Ev<ObjectiveEvent>(parent, name, 0f, 0f);
            var so = new SerializedObject(e);
            so.FindProperty("text").stringValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
            return e;
        }

        private static void Zone(GameObject prefab, Scene scene, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size,
            TriggerZone.LookCondition look, Transform lookTarget, params HorrorEvent[] events)
        {
            var go = Instance(prefab, scene, parent, pos, rot);
            go.name = name;
            var box = go.GetComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            var z = go.GetComponent<TriggerZone>();
            SetI(z, "look", (int)look);
            if (lookTarget != null) B.Set(z, "lookTarget", lookTarget);
            B.SetArray(z, "events", events.Cast<Object>().ToArray());
        }

        /// <summary>Ajoute <paramref name="target"/>.Play comme écouteur persistant d'un UnityEvent privé (visible dans l'Inspector).</summary>
        private static UnityEvent RideFinished(HorrorEvent e) => EventOf(e, "onFinished");

        /// <summary>UnityEvent privé d'un événement (onStarted / onFinished), pour y brancher un appel persistant.</summary>
        private static UnityEvent EventOf(HorrorEvent e, string field)
        {
            var f = typeof(HorrorEvent).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            var evt = (UnityEvent)f.GetValue(e);
            if (evt == null) { evt = new UnityEvent(); f.SetValue(e, evt); }
            return evt;
        }

        private static void Hook(Object owner, string field, HorrorEvent target)
        {
            FieldInfo f = null;
            for (var t = owner.GetType(); t != null && f == null; t = t.BaseType)
                f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) { Debug.LogError($"[Mowtow] UnityEvent introuvable : {owner.GetType().Name}.{field}"); return; }
            var evt = (UnityEvent)f.GetValue(owner);
            if (evt == null) { evt = new UnityEvent(); f.SetValue(owner, evt); }
            UnityEventTools.AddVoidPersistentListener(evt, target.Play);
            EditorUtility.SetDirty(owner);
        }

        private static GameObject Instance(GameObject prefab, Scene scene, Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static GameObject P(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Rot(GameObject go, float x, float y, float z) => go.transform.localRotation = Quaternion.Euler(x, y, z);

        private static void SetF(Object target, string field, float v) => Prop(target, field, p => p.floatValue = v);
        private static void SetI(Object target, string field, int v) => Prop(target, field, p => p.intValue = v);
        private static void SetB(Object target, string field, bool v) => Prop(target, field, p => p.boolValue = v);

        private static void Prop(Object target, string field, Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[Mowtow] Champ introuvable : {target.GetType().Name}.{field}"); return; }
            set(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
