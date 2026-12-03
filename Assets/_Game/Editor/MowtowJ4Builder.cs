using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
    /// Maison (salon/cuisine en désordre) → cour avec la R7 → route de campagne (un cerf) → clinique :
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
        private static readonly (string patient, string label, Vector3 pos, bool west)[] Rooms =
        {
            ("Claudia", "Chambre 1", new Vector3(-3.5f, 0f, 10f), true),
            ("Carla", "Chambre 2", new Vector3(3.5f, 0f, 14f), false),
            ("Claudia", "Lit 7", new Vector3(-3.5f, 0f, 19.5f), true),
        };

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
            var beds = Rooms.Select(r => r.patient).Distinct().ToDictionary(n => n, MowtowJ2Builder.BuildPatientBed);
            var a = BuildAudio();
            var m = BuildMaterials();
            var objectivePrefab = BuildObjectiveHud();
            var deerPrefab = BuildDeerPrefab(m);
            AssetDatabase.SaveAssets();
            BuildScene(beds, a, m, objectivePrefab, deerPrefab);
            Debug.Log("[Mowtow] J4 : Night01 construite.");
        }

        // ------------------------------------------------------------------ Audio

        private class A
        {
            public AudioClip Alarm, RoomTone, Crickets, Fridge, Step;
        }

        private static A BuildAudio()
        {
            string alarm = AudioDir + "/sfx_alarm_clock.wav";
            string fridge = AudioDir + "/amb_fridge_hum_loop.wav";
            MowtowAudioSynth.WriteWav(alarm, AlarmClock());
            MowtowAudioSynth.WriteWav(fridge, FridgeHum(5));
            AssetDatabase.Refresh();
            B.ConfigureClip(alarm, false);
            B.ConfigureClip(fridge, true);
            return new A
            {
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
                ClinicWall, ClinicFloor, ClinicCeiling, Curtain, ClinicExt, Sign, Glass, Plant, Deer, DeerDark, EyeShine, Helmet, Book;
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
                Book = B.Mat("M_Book", B.Hex("1E3FAF"), 0.2f),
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

        /// <summary>Cerf low poly : pivot au sol, regarde vers +Z. Pattes sur pivots (hanche), tête sur pivot (cou).</summary>
        private static GameObject BuildDeerPrefab(Mt m)
        {
            var root = new GameObject("Deer");
            var body = B.Child(root.transform, "Body", Vector3.zero);
            P(body, "Torso", PrimitiveType.Capsule, new Vector3(0, 1.0f, 0), new Vector3(0.42f, 0.62f, 0.5f), new Vector3(90, 0, 0), m.Deer);
            P(body, "Rump", PrimitiveType.Sphere, new Vector3(0, 1.02f, -0.48f), new Vector3(0.44f, 0.46f, 0.42f), Vector3.zero, m.Deer);
            P(body, "Tail", PrimitiveType.Cube, new Vector3(0, 1.12f, -0.7f), new Vector3(0.08f, 0.14f, 0.05f), new Vector3(-30, 0, 0), m.Deer);
            var legs = new List<Transform>();
            foreach (var (x, z) in new[] { (-0.13f, 0.42f), (0.13f, 0.42f), (-0.13f, -0.45f), (0.13f, -0.45f) })
            {
                var hip = B.Child(body, "Leg", new Vector3(x, 0.92f, z));
                P(hip, "Upper", PrimitiveType.Cube, new Vector3(0, -0.2f, 0), new Vector3(0.09f, 0.4f, 0.11f), Vector3.zero, m.Deer);
                P(hip, "Lower", PrimitiveType.Cube, new Vector3(0, -0.62f, 0), new Vector3(0.05f, 0.46f, 0.06f), Vector3.zero, m.DeerDark);
                P(hip, "Hoof", PrimitiveType.Cube, new Vector3(0, -0.88f, 0.01f), new Vector3(0.06f, 0.06f, 0.08f), Vector3.zero, m.DeerDark);
                legs.Add(hip);
            }
            P(body, "Neck", PrimitiveType.Cube, new Vector3(0, 1.32f, 0.5f), new Vector3(0.16f, 0.5f, 0.18f), new Vector3(30, 0, 0), m.Deer);
            var head = B.Child(body, "Head", new Vector3(0, 1.55f, 0.64f));
            P(head, "Skull", PrimitiveType.Cube, new Vector3(0, 0.02f, 0.06f), new Vector3(0.17f, 0.18f, 0.24f), Vector3.zero, m.Deer);
            P(head, "Muzzle", PrimitiveType.Cube, new Vector3(0, -0.03f, 0.22f), new Vector3(0.11f, 0.11f, 0.16f), Vector3.zero, m.DeerDark);
            foreach (float s in new[] { -1f, 1f })
            {
                P(head, "Ear", PrimitiveType.Cube, new Vector3(s * 0.12f, 0.12f, 0f), new Vector3(0.12f, 0.05f, 0.04f), new Vector3(0, 0, s * 25f), m.Deer);
                // Les yeux renvoient la lumière du phare
                P(head, "Eye", PrimitiveType.Sphere, new Vector3(s * 0.075f, 0.05f, 0.13f), Vector3.one * 0.03f, Vector3.zero, m.EyeShine);
                var antler = B.Child(head, "Antler", new Vector3(s * 0.05f, 0.11f, 0.02f));
                antler.localRotation = Quaternion.Euler(-15f, 0f, s * -20f);
                P(antler, "Beam", PrimitiveType.Cube, new Vector3(0, 0.17f, 0), new Vector3(0.025f, 0.34f, 0.025f), Vector3.zero, m.DeerDark);
                P(antler, "Tine_A", PrimitiveType.Cube, new Vector3(s * 0.05f, 0.2f, 0.05f), new Vector3(0.02f, 0.14f, 0.02f), new Vector3(35, 0, s * -30f), m.DeerDark);
                P(antler, "Tine_B", PrimitiveType.Cube, new Vector3(-s * 0.03f, 0.3f, 0.04f), new Vector3(0.02f, 0.12f, 0.02f), new Vector3(30, 0, s * 25f), m.DeerDark);
            }
            body.gameObject.SetActive(false); // apparaît au déclenchement
            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 2f; src.maxDistance = 40f;
            var ev = root.AddComponent<CrossingEvent>();
            B.Set(ev, "subject", body);
            B.Set(ev, "head", head);
            B.SetArray(ev, "legs", legs.Cast<Object>().ToArray());
            B.Set(ev, "source", src);
            return B.SavePrefab(root, PrefabDir + "/World/Deer.prefab");
        }

        // ------------------------------------------------------------------ Scène

        private static void BuildScene(Dictionary<string, GameObject> beds, A a, Mt m, GameObject objectivePrefab, GameObject deerPrefab)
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
            var clinic = BuildClinic(env, lighting, gameplay, scene, m, a, beds);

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
            foreach (var st in clinic.Patients.SelectMany(p => p.GetComponentsInChildren<CareStation>(true))) B.Set(st, "hud", careHud);
            Instance(objectivePrefab, scene, gameplay, Vector3.zero, Quaternion.identity);
            var card = Instance(Load<GameObject>(PrefabDir + "/UI/TitleCard.prefab"), scene, gameplay, Vector3.zero, Quaternion.identity).GetComponent<TitleCard>();
            SetB(card, "startBlack", true);

            var tracker = new GameObject("ShiftTracker").AddComponent<ShiftTracker>();
            tracker.transform.SetParent(gameplay);
            B.SetArray(tracker, "stations", new Object[0]);
            B.SetArray(tracker, "patients", clinic.Patients.Cast<Object>().ToArray());
            B.Set(tracker, "hud", careHud);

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
            var round = Objective(flow, "04_Objectif_Tournee", "Faire la tournée des patientes");

            var alarmSrc = B.Child(flow, "Reveil_Source", Vector3.zero).gameObject.AddComponent<AudioSource>();
            alarmSrc.playOnAwake = false; alarmSrc.spatialBlend = 0f;
            var alarm = Ev<SoundEvent>(flow, "05_Reveil_FinDeService", 0f, 1.2f);
            B.Set(alarm, "source", alarmSrc);
            B.SetArray(alarm, "clips", new Object[] { a.Alarm });
            SetF(alarm, "volume", 0.7f);
            Hook(tracker, "onShiftComplete", alarm);
            var goHome = Objective(flow, "06_Objectif_Rentrer", "Fin du service. Rentrer à la maison");
            Hook(alarm, "onFinished", goHome);
            var ride = Ev<RideHomeEvent>(flow, "07_Trajet_Retour", 0f, 0f);
            B.Set(ride, "rider", rider);
            B.Set(ride, "bike", bike);
            B.Set(ride, "card", card);
            SetF(ride, "rideDuration", 40f);
            var clear = Objective(flow, "07b_Objectif_Efface", "");
            B.SetArray(ride, "onDeparture", new Object[] { clear });
            Hook(alarm, "onFinished", ride);

            // --- Dérangements de la nuit 1 : discrets
            var events = new GameObject("Evenements").transform;
            events.SetParent(night);

            int deerSample = (int)(road.SampleCount * 0.42f);
            var deer = Instance(deerPrefab, scene, events, road.GetSample(deerSample + 30, out _), Quaternion.identity);
            deer.name = "Cerf_Route";
            var deerEv = deer.GetComponent<CrossingEvent>();
            SetF(deerEv, "stress", 0.08f);
            B.SetArray(deerEv, "steps", new Object[] { a.Step });
            SetF(deerEv, "speed", 7f);
            SetF(deerEv, "pauseAt", 0.25f);
            Vector3 dPos = road.GetSample(deerSample + 30, out Vector3 dFwd);
            Vector3 dRight = Vector3.Cross(Vector3.up, dFwd).normalized;
            var dFrom = B.Child(deer.transform, "From", Vector3.zero);
            dFrom.position = dPos - dRight * 14f + dFwd * 3f;
            var dMid = B.Child(deer.transform, "Middle", Vector3.zero);
            dMid.position = dPos;
            var dTo = B.Child(deer.transform, "To", Vector3.zero);
            dTo.position = dPos + dRight * 16f - dFwd * 2f;
            B.SetArray(deerEv, "path", new Object[] { dFrom, dMid, dTo });

            var monitorEv = Ev<MonitorEvent>(events, "Moniteur_Desynchro", 0.08f, 2f);
            B.Set(monitorEv, "monitor", clinic.Monitor);
            SetF(monitorEv, "duration", 8f);

            var doorClose = Ev<DoorEvent>(events, "Porte_SeReferme", 0.1f, 0f);
            B.Set(doorClose, "door", clinic.Room2Door);
            SetI(doorClose, "action", (int)DoorEvent.Action.SlowClose);

            var storeLock = Ev<DoorEvent>(events, "Reserve_Verrouillee", 0f, 0f);
            B.Set(storeLock, "door", clinic.StoreDoor);
            SetI(storeLock, "action", (int)DoorEvent.Action.Lock);
            SetB(storeLock, "playOnStart", true);

            var stare = Ev<PatientEvent>(events, "Lit7_Regard", 0.15f, 0f);
            B.Set(stare, "patient", clinic.Patients[2].GetComponentInChildren<PatientBreathing>());
            SetI(stare, "action", (int)PatientEvent.Action.Stare);
            SetF(stare, "hold", 4f);

            // --- Zones
            var zones = new GameObject("Zones").transform;
            zones.SetParent(night);
            var zonePrefab = Load<GameObject>(PrefabDir + "/Horror/TriggerZone.prefab");
            Vector3 zPos = road.GetSample(deerSample, out Vector3 zFwd);
            Zone(zonePrefab, scene, zones, "Zone_Cerf", zPos, Quaternion.LookRotation(zFwd), new Vector3(road.RoadWidth + 4f, 3f, 3f), TriggerZone.LookCondition.None, null, deerEv);
            Zone(zonePrefab, scene, zones, "Zone_Parking", ClinicOrigin + new Vector3(0f, 0f, -16f), Quaternion.identity, new Vector3(36f, 3f, 6f), TriggerZone.LookCondition.None, null, enter);
            Zone(zonePrefab, scene, zones, "Zone_Hall", ClinicOrigin + new Vector3(0f, 0f, 2f), Quaternion.identity, new Vector3(9f, 2.5f, 2f), TriggerZone.LookCondition.None, null, round);
            Zone(zonePrefab, scene, zones, "Zone_Chambre1", clinic.RoomCenters[0], Quaternion.identity, new Vector3(3f, 2.5f, 3.5f), TriggerZone.LookCondition.None, null, monitorEv);
            Zone(zonePrefab, scene, zones, "Zone_Couloir_Fond", ClinicOrigin + new Vector3(0f, 0f, 18.5f), Quaternion.identity, new Vector3(2f, 2.5f, 1.5f),
                TriggerZone.LookCondition.LookingAway, clinic.Room2Door.transform, doorClose);
            Zone(zonePrefab, scene, zones, "Zone_Lit7", clinic.RoomCenters[2], Quaternion.identity, new Vector3(3f, 2.5f, 3.5f),
                TriggerZone.LookCondition.LookingAway, FindDeep(clinic.Patients[2].transform, "HeadPivot"), stare);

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
            B.Box(sofa, "Arm_L", new Vector3(-1.05f, 0.4f, 0f), new Vector3(0.18f, 0.35f, 0.85f), m.Sofa, true);
            B.Box(sofa, "Arm_R", new Vector3(1.05f, 0.4f, 0f), new Vector3(0.18f, 0.35f, 0.85f), m.Sofa, true);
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
            _ = helmet;

            var floorLamp = B.Child(props, "Lampadaire", new Vector3(-3.6f, 0f, -2.6f));
            P(floorLamp, "Pied", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(0.04f, 0.75f, 0.04f), Vector3.zero, m.Dark);
            P(floorLamp, "Abat-jour", PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.38f, 0.16f, 0.38f), Vector3.zero, m.Blanket);
            WarmLight(floorLamp, new Vector3(0f, 1.5f, 0f), 2.2f, 6.5f);

            // --- Cuisine (est)
            var kitchen = B.Child(props, "Cuisine", Vector3.zero);
            B.Box(kitchen, "Plan_Bas", new Vector3(3.6f, 0.45f, -0.4f), new Vector3(0.7f, 0.9f, 3.2f), m.Cabinet, true);
            B.Box(kitchen, "Plan_Travail", new Vector3(3.6f, 0.92f, -0.4f), new Vector3(0.74f, 0.04f, 3.24f), m.Counter, true);
            B.Box(kitchen, "Placards_Hauts", new Vector3(3.79f, 1.85f, -0.4f), new Vector3(0.4f, 0.7f, 3.2f), m.Cabinet, true);
            B.Box(kitchen, "Evier", new Vector3(3.6f, 0.946f, -0.2f), new Vector3(0.5f, 0.012f, 0.6f), m.Chrome, false);
            B.Box(kitchen, "Frigo", new Vector3(3.6f, 0.9f, -2.55f), new Vector3(0.7f, 1.8f, 0.7f), m.Fridge, true);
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

        private class Clinic
        {
            public List<PatientCare> Patients = new List<PatientCare>();
            public List<Vector3> RoomCenters = new List<Vector3>();
            public HeartMonitor Monitor;
            public Door Room2Door, StoreDoor;
        }

        /// <summary>
        /// Clinique (repère local, porte d'entrée au sud en z = 0) : hall x[-5,5] z[0,6], couloir x[-1.1,1.1] z[6,22],
        /// chambres de part et d'autre du couloir, réserve au fond.
        /// </summary>
        private static Clinic BuildClinic(Transform env, Transform lighting, Transform gameplay, Scene scene, Mt m, A a, Dictionary<string, GameObject> beds)
        {
            var c = new Clinic();
            var root = new GameObject("Clinique").transform;
            root.SetParent(env);
            root.position = ClinicOrigin;
            const float H = 3f;
            var doorPrefab = Load<GameObject>(PrefabDir + "/Horror/Door.prefab");
            var neonPrefab = Load<GameObject>(PrefabDir + "/World/NeonTube.prefab");

            // Parking et dalle
            B.Box(root, "Dalle", new Vector3(0f, -0.5f, 5f), new Vector3(50f, 1f, 62f), m.Gravel, true);
            B.Box(root, "Parking", new Vector3(0f, 0.005f, -12f), new Vector3(30f, 0.01f, 20f), m.Asphalt, false);
            for (int i = 0; i < 6; i++)
                B.Box(root, "Marquage", new Vector3(-10f + i * 4f, 0.012f, -6f), new Vector3(0.12f, 0.01f, 4.5f), m.Line, false);

            // Sol et plafonds
            B.Box(root, "Sol_Hall", new Vector3(0f, -0.1f, 3f), new Vector3(10.4f, 0.2f, 6.4f), m.ClinicFloor, true);
            B.Box(root, "Plafond_Hall", new Vector3(0f, H + 0.1f, 3f), new Vector3(10.4f, 0.2f, 6.4f), m.ClinicCeiling, true);
            B.Box(root, "Sol_Couloir", new Vector3(0f, -0.1f, 14.1f), new Vector3(2.4f, 0.2f, 16.2f), m.ClinicFloor, true);
            B.Box(root, "Plafond_Couloir", new Vector3(0f, H + 0.1f, 14.1f), new Vector3(2.4f, 0.2f, 16.2f), m.ClinicCeiling, true);
            B.Box(root, "Toit", new Vector3(0f, H + 0.45f, 11f), new Vector3(11f, 0.5f, 23f), m.Roof, true);

            // Hall : façade sud percée de la porte d'entrée, mur nord ouvert sur le couloir
            SpanX(root, "Facade_Ouest", -5.2f, -0.57f, 0f, H, 0f, m.ClinicWall);
            SpanX(root, "Facade_Est", 0.57f, 5.2f, 0f, H, 0f, m.ClinicWall);
            SpanX(root, "Facade_Linteau", -0.57f, 0.57f, 2.2f, H, 0f, m.ClinicWall);
            var entry = Instance(doorPrefab, scene, root, ClinicOrigin, Quaternion.identity);
            entry.name = "Porte_Entree";
            SpanZ(root, "Hall_Mur_Ouest", 0f, 6f, -5.1f, H, m.ClinicWall);
            SpanZ(root, "Hall_Mur_Est", 0f, 6f, 5.1f, H, m.ClinicWall);
            SpanX(root, "Hall_Mur_Nord_Ouest", -5.2f, -1.2f, 0f, H, 6.1f, m.ClinicWall);
            SpanX(root, "Hall_Mur_Nord_Est", 1.2f, 5.2f, 0f, H, 6.1f, m.ClinicWall);

            var sign = B.Child(root, "Enseigne", new Vector3(0f, 2.65f, -0.15f));
            B.Box(sign, "Panneau", Vector3.zero, new Vector3(3.2f, 0.45f, 0.08f), m.Sign, false);
            var signText = new GameObject("Texte", typeof(RectTransform)).AddComponent<TextMeshPro>();
            signText.transform.SetParent(sign, false);
            signText.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            signText.transform.localRotation = Quaternion.identity;
            ((RectTransform)signText.transform).sizeDelta = new Vector2(3.1f, 0.4f);
            signText.text = "CLINIQUE DES PINS";
            signText.fontSize = 3.2f;
            signText.fontStyle = FontStyles.Bold;
            signText.alignment = TextAlignmentOptions.Center;
            signText.color = new Color(0.06f, 0.1f, 0.08f);
            var signLight = B.Child(sign, "Light", new Vector3(0f, -0.4f, -0.8f)).gameObject.AddComponent<Light>();
            signLight.type = LightType.Point; signLight.color = B.ClinicNeon; signLight.intensity = 1.2f; signLight.range = 7f;

            // Accueil
            var desk = B.Child(root, "Accueil", new Vector3(-2.6f, 0f, 3.6f));
            B.Box(desk, "Comptoir", new Vector3(0f, 0.55f, 0f), new Vector3(2.6f, 1.1f, 0.6f), m.Wood, true);
            B.Box(desk, "Tablette", new Vector3(0f, 1.12f, -0.1f), new Vector3(2.7f, 0.04f, 0.8f), m.Counter, true);
            B.Box(desk, "Ecran", new Vector3(0.6f, 1.35f, 0.1f), new Vector3(0.5f, 0.35f, 0.05f), m.TV, false);
            B.Box(desk, "Ecran_Lueur", new Vector3(0.6f, 1.35f, 0.074f), new Vector3(0.44f, 0.28f, 0.005f), m.Sign, false);
            Rot(B.Box(desk, "Classeur", new Vector3(-0.7f, 1.16f, -0.2f), new Vector3(0.3f, 0.05f, 0.24f), m.Book, false), 0f, 8f, 0f);
            // Planning de garde punaisé au mur
            var board = B.Child(root, "Planning_Garde", new Vector3(-5f, 1.5f, 2f));
            board.localRotation = Quaternion.Euler(0f, -90f, 0f);
            B.Box(board, "Liege", Vector3.zero, new Vector3(1.4f, 0.9f, 0.03f), m.Cardboard, false);
            B.Box(board, "Feuille", new Vector3(0f, 0f, -0.02f), new Vector3(0.6f, 0.8f, 0.005f), m.Paper, false);
            var plan = new GameObject("Texte", typeof(RectTransform)).AddComponent<TextMeshPro>();
            plan.transform.SetParent(board, false);
            plan.transform.localPosition = new Vector3(0f, 0f, -0.026f);
            ((RectTransform)plan.transform).sizeDelta = new Vector2(0.56f, 0.76f);
            plan.text = "<b>GARDE DE NUIT</b>\n\nChambre 1 — Claudia\nChambre 2 — Carla\nLit 7 — ???\n\n<size=70%>Faire les soins prescrits.\nNe pas réveiller les patientes.</size>";
            plan.fontSize = 0.5f;
            plan.color = new Color(0.12f, 0.12f, 0.16f);
            plan.alignment = TextAlignmentOptions.Top;
            for (int i = 0; i < 4; i++)
                B.Box(root, "Chaise_Attente", new Vector3(2.5f + i * 0.6f, 0.23f, 5.4f), new Vector3(0.5f, 0.46f, 0.5f), m.Curtain, true);
            P(root, "Plante", PrimitiveType.Sphere, new Vector3(4.5f, 0.6f, 0.6f), new Vector3(0.6f, 0.9f, 0.6f), Vector3.zero, m.Plant);

            // Couloir : murs percés des portes des chambres, réserve verrouillée au fond
            var doorsWest = Rooms.Where(r => r.west).Select(r => r.pos.z - 1f).OrderBy(z => z).ToArray();
            var doorsEast = Rooms.Where(r => !r.west).Select(r => r.pos.z + 1f).OrderBy(z => z).ToArray();
            CorridorWall(root, "Couloir_Mur_Ouest", -1.1f, 6.1f, 22f, doorsWest, H, m);
            CorridorWall(root, "Couloir_Mur_Est", 1.1f, 6.1f, 22f, doorsEast, H, m);
            SpanX(root, "Couloir_Fond_Ouest", -1.2f, -0.57f, 0f, H, 22.1f, m.ClinicWall);
            SpanX(root, "Couloir_Fond_Est", 0.57f, 1.2f, 0f, H, 22.1f, m.ClinicWall);
            SpanX(root, "Couloir_Fond_Linteau", -0.57f, 0.57f, 2.2f, H, 22.1f, m.ClinicWall);
            var store = Instance(doorPrefab, scene, root, root.TransformPoint(new Vector3(0f, 0f, 22.1f)), Quaternion.Euler(0f, 180f, 0f));
            store.name = "Porte_Reserve";
            c.StoreDoor = store.GetComponent<Door>();
            B.Box(root, "Reserve_Noir", new Vector3(0f, H / 2f, 22.8f), new Vector3(2.4f, H, 1.2f), m.Dark, true);
            B.Box(root, "Plinthes_Ouest", new Vector3(-0.99f, 0.45f, 14f), new Vector3(0.02f, 0.9f, 15.8f), m.Curtain, false);
            B.Box(root, "Plinthes_Est", new Vector3(0.99f, 0.45f, 14f), new Vector3(0.02f, 0.9f, 15.8f), m.Curtain, false);

            var neons = new List<NeonLight>();
            foreach (var p in new[] { new Vector3(-2.5f, H - 0.03f, 3f), new Vector3(2.5f, H - 0.03f, 3f), new Vector3(0f, H - 0.03f, 9f), new Vector3(0f, H - 0.03f, 14.5f), new Vector3(0f, H - 0.03f, 20f) })
                neons.Add(Instance(neonPrefab, scene, lighting, root.TransformPoint(p), Quaternion.identity).GetComponent<NeonLight>());
            SetF(neons[4], "flickerAmount", 0.4f);

            var tone = B.Child(root, "Ambiance_Vide", new Vector3(0f, 1.5f, 11f)).gameObject.AddComponent<AudioSource>();
            tone.clip = a.RoomTone; tone.loop = true; tone.playOnAwake = true; tone.volume = 0.3f;
            tone.spatialBlend = 1f; tone.minDistance = 10f; tone.maxDistance = 22f;
            var outside = B.Child(root, "Grillons_Parking", new Vector3(0f, 1f, -14f)).gameObject.AddComponent<AudioSource>();
            outside.clip = a.Crickets; outside.loop = true; outside.playOnAwake = true; outside.volume = 0.25f;
            outside.spatialBlend = 1f; outside.minDistance = 10f; outside.maxDistance = 40f;

            // Chambres
            var monitorPrefab = Load<GameObject>(PrefabDir + "/Horror/HeartMonitor.prefab");
            for (int i = 0; i < Rooms.Length; i++)
            {
                var r = Rooms[i];
                var room = B.Child(root, $"Chambre_{i + 1}", r.pos);
                room.localRotation = Quaternion.Euler(0f, r.west ? -90f : 90f, 0f);
                // Repère local de la chambre = celui du lit : couloir en z = -2.3, lit contre le mur z = +1.15
                B.Box(room, "Sol", new Vector3(-0.8f, -0.1f, -0.6f), new Vector3(4.6f, 0.2f, 3.6f), m.ClinicFloor, true);
                B.Box(room, "Plafond", new Vector3(-0.8f, H + 0.1f, -0.6f), new Vector3(4.6f, 0.2f, 3.6f), m.ClinicCeiling, true);
                B.Box(room, "Mur_Fond", new Vector3(-0.8f, H / 2f, 1.25f), new Vector3(4.6f, H, 0.2f), m.ClinicWall, true);
                B.Box(room, "Mur_Tete", new Vector3(1.5f, H / 2f, -0.6f), new Vector3(0.2f, H, 3.6f), m.ClinicWall, true);
                B.Box(room, "Mur_Pied", new Vector3(-3.1f, H / 2f, -0.6f), new Vector3(0.2f, H, 3.6f), m.ClinicWall, true);
                B.Box(room, "Lambris", new Vector3(-0.8f, 0.45f, 1.14f), new Vector3(4.4f, 0.9f, 0.02f), m.Curtain, false);
                var bed = (GameObject)PrefabUtility.InstantiatePrefab(beds[r.patient], scene);
                bed.transform.SetParent(room, false);
                bed.name = $"Lit_{r.label.Replace(' ', '_')}";
                var care = bed.GetComponent<PatientCare>();
                B.Set(care, "patientLabel", r.label == "Lit 7" ? "la patiente du lit 7" : r.patient);
                c.Patients.Add(care);
                c.RoomCenters.Add(room.TransformPoint(new Vector3(-0.6f, 0f, -1.1f)));

                var neon = Instance(neonPrefab, scene, lighting, room.TransformPoint(new Vector3(-0.6f, H - 0.03f, -0.4f)), room.rotation).GetComponent<NeonLight>();
                SetF(neon, "flickerAmount", i == 2 ? 0.5f : 0.1f);
                var number = new GameObject("Numero", typeof(RectTransform)).AddComponent<TextMeshPro>();
                number.transform.SetParent(root, false);
                bool west = r.west;
                float doorZ = west ? r.pos.z - 1f : r.pos.z + 1f;
                number.transform.localPosition = new Vector3(west ? -0.99f : 0.99f, 2.45f, doorZ);
                number.transform.localRotation = Quaternion.Euler(0f, west ? -90f : 90f, 0f);
                ((RectTransform)number.transform).sizeDelta = new Vector2(1f, 0.3f);
                number.text = r.label.ToUpperInvariant();
                number.fontSize = 1.6f;
                number.alignment = TextAlignmentOptions.Center;
                number.color = B.DirtyWhite;

                var door = Instance(doorPrefab, scene, root, root.TransformPoint(new Vector3(west ? -1.1f : 1.1f, 0f, doorZ)), Quaternion.Euler(0f, west ? 90f : -90f, 0f));
                door.name = $"Porte_{r.label.Replace(' ', '_')}";
                SetB(door.GetComponent<Door>(), "startOpen", true);
                if (i == 1) c.Room2Door = door.GetComponent<Door>();

                if (i == 0)
                {
                    var mon = Instance(monitorPrefab, scene, room, room.TransformPoint(new Vector3(1.25f, 0f, 0.95f)), room.rotation * Quaternion.Euler(0f, 200f, 0f));
                    c.Monitor = mon.GetComponent<HeartMonitor>();
                }
            }
            return c;
        }

        private static void CorridorWall(Transform root, string name, float x, float z0, float z1, float[] doorZs, float h, Mt m)
        {
            float z = z0;
            foreach (float d in doorZs)
            {
                SpanZ(root, name, z, d - 0.57f, x, h, m.ClinicWall);
                var lintel = B.Box(root, name + "_Linteau", new Vector3(x, (2.2f + h) / 2f, d), new Vector3(0.2f, h - 2.2f, 1.14f), m.ClinicWall, true);
                _ = lintel;
                z = d + 0.57f;
            }
            SpanZ(root, name, z, z1, x, h, m.ClinicWall);
        }

        private static void SpanX(Transform parent, string name, float xa, float xb, float ya, float yb, float z, Material mat) =>
            B.Box(parent, name, new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, z), new Vector3(xb - xa, yb - ya, 0.2f), mat, true);

        private static void SpanZ(Transform parent, string name, float za, float zb, float x, float h, Material mat)
        {
            if (zb - za < 0.01f) return;
            B.Box(parent, name, new Vector3(x, h / 2f, (za + zb) * 0.5f), new Vector3(0.2f, h, zb - za), mat, true);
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
