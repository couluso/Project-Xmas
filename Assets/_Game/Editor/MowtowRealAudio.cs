using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Mowtow.EditorTools.MowtowAudioCutter;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Remplace les sons synthétisés par de vrais enregistrements Freesound (CC0, voir Docs/CREDITS.md).
    /// Chaque recette découpe / boucle / nettoie une source de Audio/Source/Freesound et écrit le WAV
    /// au chemin du placeholder : les prefabs et scènes gardent leurs références.
    /// Restent synthétisés : klaxon, acouphène, sons de validation / d'échec.
    /// </summary>
    public static class MowtowRealAudio
    {
        private const string Src = "Assets/_Game/Audio/Source/Freesound/";
        private const string Dst = "Assets/_Game/Audio/Placeholder/";
        private const string BikePrefab = "Assets/_Game/Prefabs/Vehicles/YamahaR7.prefab";

        // Régime d'enregistrement des boucles moteur (4 cylindres 4 temps : allumages/s × 30)
        public const float LowRpm = 1500f, MidRpm = 3810f, HighRpm = 7530f;

        private static readonly Dictionary<string, float[]> cache = new();

        [MenuItem("Mowtow/Builders/Sons réels - Remplacer les placeholders")]
        public static void Build()
        {
            cache.Clear();
            // Pas de StartAssetEditing : la lecture des MP3 a besoin de réimports immédiats
            try { Player(); Bike(); Care(); Horror(); }
            finally { cache.Clear(); }
            SetEngineRpms();
            Debug.Log("[Mowtow] Sons réels générés.");
        }

        // ------------------------------------------------------------------ Joueur / clinique

        private static void Player()
        {
            // Baskets sur carrelage : 5 pas pris dans la même prise
            var steps = Clean(Get("170506__SpliceSound"), 70f, 9000f);
            float[] at = { 1.00f, 1.66f, 2.34f, 2.96f, 3.64f };
            for (int i = 0; i < at.Length; i++)
                One($"sfx_footstep_concrete_{i + 1:00}", Cut(steps, at[i], 0.42f, 0.003f, 0.12f), -4f);

            // Réception : chute de corps, assourdie
            One("sfx_land_concrete_01", Cut(Clean(Get("417994__DylanTheFish"), 40f, 5000f), 0.25f, 0.6f, 0.003f, 0.2f), -3f);
            One("sfx_switch_click", Cut(Clean(Get("257958__FillSoko"), 120f, 12000f), 2.15f, 0.25f, 0.002f, 0.06f), -6f);
            One("sfx_interact_soft", Cut(Clean(Get("536418__Rudmer_Rotteveel"), 100f, 10000f), 0.02f, 0.4f, 0.003f, 0.12f), -8f);

            // Ambiances : plus basses qu'avant, pour un mix plus propre
            // Ambiances épurées : un bourdonnement de néon discret et une pièce vide (pas de bruits d'hôpital)
            Amb("amb_neon_buzz_loop", Loop(Clean(Get("119910__ftpalad"), 80f, 7000f), 5f, 8f, 0.5f), -34f);
            Amb("amb_room_tone_loop", Loop(Clean(Get("144046__gchase"), 40f, 5000f), 20f, 20f, 1.5f), -38f);
        }

        // ------------------------------------------------------------------ Moto

        private static void Bike()
        {
            Amb("Bike/amb_crickets_loop", Loop(Clean(Get("333221__hdfreema"), 300f, 12000f), 20f, 20f, 1f), -26f);
            Amb("Bike/amb_wind_speed_loop", Loop(Clean(Get("376534__keirofinch"), 30f, 9000f), 2f, 15f, 1f), -18f);

            // Moteur : chaque boucle = nombre entier de cycles d'allumage pour éviter les battements au raccord
            var zx = Clean(Get("211668__Sclolex"), 25f, 12000f);
            var hornet = Clean(Get("181161__martian"), 25f, 12000f);
            Amb("Bike/eng_r7_low_loop", TunedLoop(zx, 1.25f, 2.6f, LowRpm / 30f, 0.2f), -14f);
            Amb("Bike/eng_r7_mid_loop", TunedLoop(hornet, 115.0f, 2.5f, MidRpm / 30f, 0.15f), -14f);
            Amb("Bike/eng_r7_high_loop", TunedLoop(hornet, 124.35f, 0.7f, HighRpm / 30f, 0.08f), -14f);
            One("Bike/sfx_r7_starter", Cut(zx, 0f, 1.25f, 0.005f, 0.15f), -3f);

            // Pétarades : même détonation, trois vitesses de lecture
            var pop = Cut(Clean(Get("705363__mudflea2"), 40f, 12000f), 10.58f, 0.35f, 0.002f, 0.15f);
            One("Bike/sfx_backfire_01", pop.Clone() as float[], -2f);
            One("Bike/sfx_backfire_02", Speed(pop, 0.88f), -2f);
            One("Bike/sfx_backfire_03", Speed(pop, 1.14f), -2f);

            var crash = Clean(Get("151624__qubodup"), 30f, 12000f);
            One("Bike/sfx_bike_crash", Cut(crash, 0f, crash.Length / 44100f, 0.002f, 0.1f), -1f);
            One("Bike/sfx_bike_impact", LowPass(Cut(crash, 0f, 0.35f, 0.002f, 0.12f), 3000f), -3f);
            One("Bike/sfx_gear_shift", Cut(Clean(Get("449441__What4candles"), 60f, 9000f), 14.16f, 0.3f, 0.002f, 0.1f), -6f);
            Amb("Bike/sfx_metal_scrape_loop", Loop(Clean(Get("530075__magnuswaker"), 120f, 12000f), 0.2f, 0.8f, 0.15f), -14f);
        }

        // ------------------------------------------------------------------ Soins

        private static void Care()
        {
            // Moniteur : 4 bips réels (~78 bpm), boucle calée sur la période
            var monitor = Clean(Get("517508__gustavo.hanke"), 200f, 9000f);
            Amb("Care/amb_heart_monitor_loop", Loop(monitor, 0.14f, 4f * 0.766f, 0.02f), -26f);

            Amb("Care/loop_swab_rub", Loop(Clean(Get("554561__dynamique"), 150f, 9000f), 1.56f, 2.2f, 0.2f), -22f);
            Amb("Care/loop_valve_hiss", Loop(Clean(Get("416080__davidlay1"), 200f, 10000f), 0.3f, 1.5f, 0.3f), -20f);
            One("Care/sfx_bp_heartbeat", Cut(LowPass(Get("22417__Lunardrive"), 600f), 0.02f, 0.35f, 0.003f, 0.12f), -4f);
            One("Care/sfx_bp_squeeze", Cut(Clean(Get("361771__Jofae"), 80f, 9000f), 0.15f, 0.32f, 0.003f, 0.1f), -5f);
            One("Care/sfx_bp_velcro", Cut(Clean(Get("119862__kbnevel"), 150f, 12000f), 0.05f, 1.0f, 0.005f, 0.15f), -6f);
            One("Care/sfx_iv_bag_crinkle", Cut(Clean(Get("218337__SpliceSound"), 150f, 12000f), 0.2f, 0.8f, 0.02f, 0.2f), -8f);
            var drip = Clean(Get("546279__Mega-X-stream"), 150f, 12000f);
            One("Care/sfx_iv_drip", Cut(drip, 0f, drip.Length / 44100f, 0.002f, 0.05f), -6f);
            One("Care/sfx_iv_roller_tick", AtOnset(Clean(Get("398235__pooky1"), 300f, 12000f), 0, 0.005f, 0.09f), -8f);
            One("Care/sfx_needle_insert", AtOnset(Clean(Get("362649__lordvanye"), 200f, 10000f), 0, 0.01f, 0.3f), -8f);
            One("Care/sfx_pill_clink", Cut(Clean(Get("197878__Millavsb"), 300f, 14000f), 0.54f, 0.3f, 0.002f, 0.1f), -7f);
            var rattle = Clean(Get("315836__gneube"), 200f, 14000f);
            One("Care/sfx_pill_rattle", Cut(rattle, 0f, rattle.Length / 44100f, 0.01f, 0.1f), -6f);
            One("Care/sfx_syringe_plunger", Cut(Clean(Get("465495__taure"), 150f, 12000f), 0.44f, 0.6f, 0.005f, 0.15f), -7f);
            One("Care/sfx_tape_press", Cut(Clean(Get("235499__ekfink"), 150f, 12000f), 0.33f, 0.35f, 0.003f, 0.1f), -8f);
            One("Care/sfx_tape_rip", Cut(Clean(Get("369915__Mrthenoronha"), 150f, 14000f), 0.07f, 0.9f, 0.003f, 0.2f), -5f);
        }

        // ------------------------------------------------------------------ Horreur

        private static void Horror()
        {
            Amb("Horror/loop_breath_panic", Loop(Clean(Get("534473__khenshom"), 100f, 9000f), 2.55f, 7f, 0.3f), -18f);
            // Cœur à 60 bpm, très assourdi : on l'entend « de l'intérieur »
            Amb("Horror/loop_heartbeat_inner", Loop(LowPass(Get("213181__FenrirFangs"), 250f), 0.06f, 3.03f, 0.05f), -16f);

            var monitor = Clean(Get("517508__gustavo.hanke"), 200f, 9000f);
            One("Horror/sfx_monitor_beep", Cut(monitor, 0.17f, 0.35f, 0.002f, 0.08f), -6f);
            Amb("Horror/loop_monitor_flatline", Loop(monitor, 5f, 4f, 0.3f), -16f);

            var creak = Clean(Get("219499__JarredGibb"), 80f, 10000f);
            // Grincement adouci : plus sourd et plus bas
            One("Horror/sfx_door_creak", Cut(LowPass(creak, 3200f), 0f, creak.Length / 44100f, 0.04f, 0.3f), -12f);
            One("Horror/sfx_door_close", Cut(Clean(Get("872998__SignatureSoundsOrg"), 40f, 10000f), 0.28f, 1.3f, 0.003f, 0.3f), -3f);
            One("Horror/sfx_door_slam", Cut(Clean(Get("571797__NachtmahrTV"), 30f, 12000f), 1.0f, 1.55f, 0.002f, 0.35f), -1f);
            One("Horror/sfx_door_locked", Cut(Clean(Get("256606__Kodack"), 60f, 10000f), 1.55f, 1.2f, 0.005f, 0.25f), -4f);
            One("Horror/sfx_neon_pop", Cut(Clean(Get("484157__TemperMode"), 100f, 12000f), 0.05f, 0.55f, 0.002f, 0.15f), -5f);
            var stinger = Clean(Get("177242__deleted_user_3277771"), 25f, 12000f);
            One("Horror/sfx_stinger_low", Cut(stinger, 0f, stinger.Length / 44100f, 0.01f, 1.5f), -2f);
            // Coups étouffés à travers un mur
            One("Horror/sfx_knock_wall", Cut(LowPass(Clean(Get("268500__wjtaylor"), 60f, 12000f), 1600f), 0.25f, 1.2f, 0.003f, 0.25f), -4f);
        }

        // ------------------------------------------------------------------ Outils

        private static float[] Get(string file)
        {
            if (!cache.TryGetValue(file, out var s)) cache[file] = s = Load(Src + file + ".mp3");
            return s;
        }

        /// <summary>Passe-haut + passe-bas : retire le grondement de micro et le souffle aigu.</summary>
        private static float[] Clean(float[] s, float hp, float lp) => LowPass(HighPass(s, hp), lp);

        /// <summary>Boucle de longueur arrondie à un nombre entier de périodes de <paramref name="hz"/>.</summary>
        private static float[] TunedLoop(float[] s, float start, float approx, float hz, float crossfade)
        {
            float length = Mathf.Max(1f, Mathf.Round(approx * hz)) / hz;
            return Loop(s, start, length, crossfade);
        }

        private static float[] AtOnset(float[] s, int index, float pre, float length)
        {
            var onsets = Onsets(s);
            float t = onsets.Count > index ? onsets[index] : 0f;
            return Cut(s, Mathf.Max(0f, t - pre), length, 0.002f, Mathf.Min(0.05f, length * 0.4f));
        }

        private static void One(string name, float[] s, float peakDb) => Save(Dst + name + ".wav", Normalize(s, peakDb), false);

        private static void Amb(string name, float[] s, float rmsDb) => Save(Dst + name + ".wav", NormalizeRms(s, rmsDb, -1f), true);

        /// <summary>Cale le fondu entre couches moteur sur les régimes réels des boucles.</summary>
        private static void SetEngineRpms()
        {
            var root = PrefabUtility.LoadPrefabContents(BikePrefab);
            try
            {
                var engine = root.GetComponentInChildren<Mowtow.Vehicles.EngineAudio>(true);
                if (engine == null) throw new InvalidOperationException("[Mowtow] EngineAudio introuvable dans YamahaR7.");
                var so = new SerializedObject(engine);
                so.FindProperty("lowBaseRpm").floatValue = LowRpm;
                so.FindProperty("midBaseRpm").floatValue = MidRpm;
                so.FindProperty("highBaseRpm").floatValue = HighRpm;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, BikePrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
