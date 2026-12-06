using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mowtow.Audio;
using Mowtow.Feel;
using Mowtow.Interaction;
using Mowtow.UI;
using Mowtow.Vehicles;
using Mowtow.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Jalon J1 : génère la Yamaha R7 (prefab), ses sons, la route de test et la scène RoadTest.
    /// Comme pour J0, tout devient des prefabs/GameObjects normaux, éditables ensuite.
    /// </summary>
    public static class MowtowJ1Builder
    {
        private const string Root = "Assets/_Game";
        private const string AudioDir = Root + "/Audio/Placeholder/Bike";
        private const string PrefabDir = Root + "/Prefabs";
        private const string GeneratedDir = Root + "/Art/Models/Generated";
        private const string RoadScenePath = Root + "/Scenes/RoadTest.unity";
        private const string R6Path = Root + "/Art/Models/Source/R6/Yamaha_R6_2015.glb";

        [MenuItem("Mowtow/Builders/J1 - Construire R7 + RoadTest")]
        public static void BuildFromMenu()
        {
            bool overwrite = !File.Exists(RoadScenePath) ||
                EditorUtility.DisplayDialog("Mowtow J1", "La scène RoadTest existe déjà. La reconstruire ?", "Reconstruire", "Assets seulement");
            Build(overwrite);
        }

        public static void Build(bool rebuildScene)
        {
            Directory.CreateDirectory(AudioDir);
            Directory.CreateDirectory(GeneratedDir);
            Directory.CreateDirectory(PrefabDir + "/Vehicles");
            Directory.CreateDirectory(PrefabDir + "/UI");
            AssetDatabase.Refresh();

            var audio = BuildAudio();
            var m = BuildMaterials();

            GameObject bike = BuildBikePrefab(m, audio);
            GameObject fader = BuildFaderPrefab();
            GameObject pine = BuildPinePrefab(m);
            GameObject lamp = BuildLampPrefab(m);
            AssetDatabase.SaveAssets();

            if (rebuildScene) BuildRoadScene(bike, fader, pine, lamp, m, audio);
            Debug.Log("[Mowtow] J1 construit.");
        }

        // ------------------------------------------------------------------ Audio

        private class BikeAudio
        {
            public AudioClip Low, Mid, High, Wind, Scrape, Shift, Starter, Horn, Crash, Crickets, Impact;
            public AudioClip[] Backfires;
        }

        private static BikeAudio BuildAudio()
        {
            string low = Wav("eng_r7_low_loop", MowtowBikeSynth.EngineLoop(2000f, 0.15f, 21));
            string mid = Wav("eng_r7_mid_loop", MowtowBikeSynth.EngineLoop(5000f, 0.35f, 22));
            string high = Wav("eng_r7_high_loop", MowtowBikeSynth.EngineLoop(8500f, 0.6f, 23));
            string wind = Wav("amb_wind_speed_loop", MowtowBikeSynth.Wind(24));
            string scrape = Wav("sfx_metal_scrape_loop", MowtowBikeSynth.Scrape(25));
            string crickets = Wav("amb_crickets_loop", Crickets(31));
            string shift = Wav("sfx_gear_shift", MowtowBikeSynth.Shift(26));
            string starter = Wav("sfx_r7_starter", MowtowBikeSynth.Starter(27));
            string horn = Wav("sfx_r7_horn", MowtowBikeSynth.Horn());
            string crash = Wav("sfx_bike_crash", MowtowBikeSynth.Crash(28));
            string impact = Wav("sfx_bike_impact", MowtowAudioSynth.Landing(29));
            var backfires = new[] { 0, 1, 2 }.Select(i => Wav($"sfx_backfire_{i + 1:00}", MowtowBikeSynth.Backfire(40 + i))).ToArray();
            AssetDatabase.Refresh();

            foreach (string p in new[] { low, mid, high, wind, scrape, crickets }) B.ConfigureClip(p, true);
            foreach (string p in new[] { shift, starter, horn, crash, impact }.Concat(backfires)) B.ConfigureClip(p, false);

            AudioClip L(string p) => AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            return new BikeAudio
            {
                Low = L(low), Mid = L(mid), High = L(high), Wind = L(wind), Scrape = L(scrape), Crickets = L(crickets),
                Shift = L(shift), Starter = L(starter), Horn = L(horn), Crash = L(crash), Impact = L(impact),
                Backfires = backfires.Select(L).ToArray(),
            };
        }

        private static string Wav(string name, float[] samples)
        {
            string path = $"{AudioDir}/{name}.wav";
            MowtowAudioSynth.WriteWav(path, samples);
            return path;
        }

        private static float[] Crickets(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate;
            int n = rate * 6;
            var s = new float[n];
            for (int c = 0; c < 5; c++)
            {
                float freq = 4200f + (float)rng.NextDouble() * 900f;
                float period = 0.45f + (float)rng.NextDouble() * 0.5f;
                float amp = 0.15f + (float)rng.NextDouble() * 0.3f;
                float offset = (float)rng.NextDouble() * period;
                for (float t0 = offset; t0 < 6f; t0 += period)
                {
                    for (int p = 0; p < 3; p++)
                    {
                        int start = (int)((t0 + p * 0.03f) * rate);
                        for (int i = 0; i < rate * 0.018f; i++)
                        {
                            float t = i / (float)rate;
                            float env = (float)Math.Sin(Math.PI * t / 0.018f);
                            s[(start + i) % n] += (float)Math.Sin(2 * Math.PI * freq * t) * env * amp;
                        }
                    }
                }
            }
            float max = s.Max(x => Math.Abs(x));
            for (int i = 0; i < n; i++) s[i] *= 0.5f / max;
            return s;
        }

        // ------------------------------------------------------------------ Matériaux

        private class M
        {
            public Material Blue, Black, Tire, Frame, Gold, Chrome, Headlight, Drl, Tail, Glove, Jacket, Screen, Seat;
            public Material Asphalt, Line, Gravel, Grass, Rail, Needles, Bark, Sodium, Pole;
        }

        private static M BuildMaterials()
        {
            var m = new M
            {
                Blue = B.Mat("M_YamahaBlue", B.YamahaBlue, 0.65f, 0.3f),
                Black = B.Mat("M_BikeBlackGloss", B.Hex("0B0B0D"), 0.82f, 0.35f),
                Tire = B.Mat("M_Tire", B.Hex("141414"), 0.3f),
                Frame = B.Mat("M_FrameBlack", B.Hex("1A1A1C"), 0.45f, 0.4f),
                Gold = B.Mat("M_ForkGold", B.Hex("C8A04A"), 0.6f, 0.85f),
                Chrome = B.Mat("M_Chrome", B.Hex("9AA0A6"), 0.7f, 0.9f),
                Headlight = B.Mat("M_Headlight", B.Hex("FFF4E0"), 0.9f, 0f, B.Hex("FFF4E0") * 5f),
                Drl = B.Mat("M_LedDRL", B.Hex("E8F0FF"), 0.9f, 0f, B.Hex("E8F0FF") * 3f),
                Tail = B.Mat("M_TailLight", B.Hex("5A0000"), 0.8f, 0f, B.Hex("FF1A1A") * 2.5f),
                Glove = B.Mat("M_Glove", B.Hex("18181A"), 0.25f),
                Jacket = B.Mat("M_Jacket", B.Hex("25282E"), 0.2f),
                Screen = B.Mat("M_DashScreen", B.Hex("06080A"), 0.9f),
                Seat = B.Mat("M_Seat", B.Hex("101012"), 0.15f),
                Asphalt = B.Mat("M_Asphalt", B.Hex("2A2D30"), 0.45f),
                Line = B.Mat("M_RoadLine", B.Hex("CFCAB8"), 0.3f),
                Gravel = B.Mat("M_Gravel", B.Hex("3B3833"), 0.1f),
                Grass = B.Mat("M_Grass", B.Hex("1C2620"), 0.05f),
                Rail = B.Mat("M_Guardrail", B.Hex("8A9096"), 0.5f, 0.7f),
                Needles = B.Mat("M_PineNeedles", B.Hex("16241C"), 0.05f),
                Bark = B.Mat("M_Bark", B.Hex("2E2219"), 0.05f),
                Sodium = B.Mat("M_SodiumLamp", B.Hex("FFB060"), 0.5f, 0f, B.Hex("FF9A3C") * 4f),
                Pole = B.Mat("M_LampPole", B.Hex("3A3D40"), 0.4f, 0.6f),
            };
            m.Needles.enableInstancing = true;
            m.Bark.enableInstancing = true;
            return m;
        }

        // ------------------------------------------------------------------ R7

        private static GameObject BuildBikePrefab(M m, BikeAudio audio)
        {
            var root = new GameObject("YamahaR7");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 200f;
            rb.useGravity = false;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.75f, 0f);
            col.size = new Vector3(0.5f, 0.8f, 1.9f);

            var lean = B.Child(root.transform, "LeanPivot", Vector3.zero);
            var bodyRig = AssetDatabase.LoadAssetAtPath<GameObject>(R6Path) != null ? BuildR6Body(lean, m) : BuildPrimitiveBody(lean, m);
            Transform steering = bodyRig.Steering, front = bodyRig.Front, rear = bodyRig.Rear;

            // --- Lumières
            var headlightGo = B.Child(lean, "Headlight", bodyRig.HeadlightPos).gameObject;
            headlightGo.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            var headlight = headlightGo.AddComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.color = B.Hex("FFF1DC");
            headlight.intensity = 24f;
            headlight.range = 65f;
            headlight.spotAngle = 70f;
            headlight.innerSpotAngle = 35f;
            headlight.shadows = LightShadows.Soft;

            var tailGo = B.Child(lean, "TailLightGlow", bodyRig.TailPos).gameObject;
            var tail = tailGo.AddComponent<Light>();
            tail.type = LightType.Point;
            tail.color = new Color(1f, 0.1f, 0.08f);
            tail.intensity = 0.8f;
            tail.range = 3f;

            // --- Tableau de bord TFT
            var dash = B.Child(lean, "Dashboard", bodyRig.DashPos);
            dash.localRotation = Quaternion.Euler(bodyRig.DashTilt, 0f, 0f);
            dash.localScale = Vector3.one * bodyRig.DashScale;
            if (bodyRig.DashBacking) Part(dash, "Screen", PrimitiveType.Cube, new Vector3(0, 0, 0.012f), new Vector3(0.18f, 0.105f, 0.02f), Vector3.zero, m.Screen);
            BuildDashboard(dash, root);

            // --- Contacts sol
            B.Child(root.transform, "FrontContact", new Vector3(0, 0, bodyRig.ContactZ));
            B.Child(root.transform, "RearContact", new Vector3(0, 0, -bodyRig.ContactZ));
            var dismount = B.Child(root.transform, "DismountPoint", new Vector3(-1f, 0f, 0f));

            // --- Caméra pilote
            var rig = B.Child(root.transform, "RiderRig", bodyRig.RiderEyes);
            var shakeT = B.Child(rig, "CameraShake", Vector3.zero);
            var shaker = shakeT.gameObject.AddComponent<CameraShaker>();
            var camGo = B.Child(shakeT, "RiderCamera", Vector3.zero).gameObject;
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 250f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = B.NightTeal;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();

            // --- Audio
            var audioRoot = B.Child(root.transform, "Audio", new Vector3(0, 0.5f, 0));
            AudioSource Loop(string name, AudioClip clip, bool lowPass)
            {
                var go = B.Child(audioRoot, name, Vector3.zero).gameObject;
                var src = go.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.playOnAwake = false; src.volume = 0f;
                src.spatialBlend = 1f; src.minDistance = 2.5f; src.maxDistance = 60f; src.dopplerLevel = 0f;
                if (lowPass) go.AddComponent<AudioLowPassFilter>();
                return src;
            }
            var low = Loop("Engine_Low", audio.Low, true);
            var mid = Loop("Engine_Mid", audio.Mid, true);
            var high = Loop("Engine_High", audio.High, true);
            var wind = Loop("Wind", audio.Wind, false);
            wind.spatialBlend = 0f;
            var scrape = Loop("Scrape", audio.Scrape, false);
            AudioSource Shot(string name)
            {
                var src = B.Child(audioRoot, name, Vector3.zero).gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 2.5f; src.maxDistance = 60f; src.dopplerLevel = 0f;
                return src;
            }
            var oneShot = Shot("OneShots");
            var impact = Shot("Impacts");

            // --- Étincelles
            var sparks = BuildSparks(root.transform);

            // --- Composants
            var input = root.AddComponent<BikeInput>();
            var refs = AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions").OfType<InputActionReference>().ToArray();
            InputActionReference Ref(string a) => refs.FirstOrDefault(r => r.action != null && r.action.actionMap.name == "Player" && r.action.name == a);
            B.Set(input, "moveAction", Ref("Move"));
            B.Set(input, "lookAction", Ref("Look"));
            B.Set(input, "dismountAction", Ref("Interact"));
            B.Set(input, "hornAction", Ref("Jump"));

            var ctrl = root.AddComponent<MotorcycleController>();
            B.Set(ctrl, "input", input);
            B.Set(ctrl, "leanPivot", lean);
            B.Set(ctrl, "steeringPivot", steering);
            B.Set(ctrl, "frontWheel", front);
            B.Set(ctrl, "rearWheel", rear);
            B.Set(ctrl, "frontContact", root.transform.Find("FrontContact"));
            B.Set(ctrl, "rearContact", root.transform.Find("RearContact"));
            var ctrlSo = new SerializedObject(ctrl);
            ctrlSo.FindProperty("steerAxis").vector3Value = bodyRig.SteerAxis;
            ctrlSo.FindProperty("wheelSpinAxis").vector3Value = bodyRig.SpinAxis;
            ctrlSo.FindProperty("wheelSpinSign").floatValue = bodyRig.SpinSign;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            if (bodyRig.Needle != null)
            {
                var needle = root.AddComponent<GaugeNeedle>();
                B.Set(needle, "bike", ctrl);
                B.Set(needle, "needle", bodyRig.Needle);
            }

            var engine = root.AddComponent<EngineAudio>();
            B.Set(engine, "bike", ctrl);
            B.Set(engine, "input", input);
            B.Set(engine, "low", low);
            B.Set(engine, "mid", mid);
            B.Set(engine, "high", high);
            B.Set(engine, "wind", wind);
            B.Set(engine, "oneShot", oneShot);
            B.Set(engine, "starterClip", audio.Starter);
            B.Set(engine, "shiftClip", audio.Shift);
            B.Set(engine, "hornClip", audio.Horn);
            B.SetArray(engine, "backfireClips", audio.Backfires.Cast<Object>().ToArray());

            var bikeCam = rig.gameObject.AddComponent<BikeCamera>();
            B.Set(bikeCam, "bike", ctrl);
            B.Set(bikeCam, "input", input);
            B.Set(bikeCam, "cam", cam);
            B.Set(bikeCam, "shaker", shaker);

            var effects = root.AddComponent<BikeEffects>();
            B.Set(effects, "bike", ctrl);
            B.Set(effects, "sparks", sparks);
            B.Set(effects, "scrapeLoop", scrape);
            B.Set(effects, "impactSource", impact);
            B.SetArray(effects, "impactClips", new Object[] { audio.Impact });

            var crash = root.AddComponent<BikeCrashHandler>();
            B.Set(crash, "bike", ctrl);
            B.Set(crash, "source", impact);
            B.Set(crash, "crashClip", audio.Crash);

            var rider = root.AddComponent<MotorcycleRider>();
            B.Set(rider, "bike", ctrl);
            B.Set(rider, "input", input);
            B.Set(rider, "engine", engine);
            B.Set(rider, "riderRig", rig.gameObject);
            B.Set(rider, "dismountPoint", dismount);
            B.SetArray(rider, "riderArms", root.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("Glove_") || t.name.StartsWith("Forearm_"))
                .Select(t => (Object)t.gameObject).ToArray());

            var mount = root.AddComponent<BikeMountInteractable>();
            B.Set(mount, "rider", rider);
            B.Set(mount, "promptText", "Monter sur la moto");
            var highlight = root.AddComponent<InteractableHighlight>();
            B.SetArray(highlight, "renderers", bodyRig.Highlight.Cast<Object>().ToArray());

            var dashComp = dash.GetComponentInChildren<BikeDashboard>();
            B.Set(dashComp, "bike", ctrl);

            rig.gameObject.SetActive(false);
            return B.SavePrefab(root, PrefabDir + "/Vehicles/YamahaR7.prefab");
        }

        // ------------------------------------------------------------------ Carrosseries

        private class BodyRig
        {
            public Transform Steering, Front, Rear, Needle;
            public Vector3 SteerAxis = Vector3.up, SpinAxis = Vector3.right;
            public float SpinSign = 1f;
            public Vector3 HeadlightPos = new Vector3(0, 0.86f, 0.86f);
            public Vector3 TailPos = new Vector3(0, 0.96f, -0.95f);
            public Vector3 DashPos = new Vector3(0, 1.035f, 0.43f);
            public Vector3 RiderEyes = new Vector3(0, 1.5f, -0.14f);
            public float DashTilt = 40f, DashScale = 1f, ContactZ = 0.7f;
            public bool DashBacking = true;
            public Renderer[] Highlight = new Renderer[0];
        }

        /// <summary>Carrosserie de secours en primitives (si le modèle R6 est absent).</summary>
        private static BodyRig BuildPrimitiveBody(Transform lean, M m)
        {
            var body = B.Child(lean, "Body", Vector3.zero);

            // --- Partie cycle
            Part(body, "Engine", PrimitiveType.Cube, new Vector3(0, 0.46f, 0.05f), new Vector3(0.3f, 0.34f, 0.55f), Vector3.zero, m.Frame);
            Part(body, "Frame_L", PrimitiveType.Cube, new Vector3(-0.13f, 0.72f, 0.2f), new Vector3(0.04f, 0.08f, 0.75f), new Vector3(-12, 0, 0), m.Frame);
            Part(body, "Frame_R", PrimitiveType.Cube, new Vector3(0.13f, 0.72f, 0.2f), new Vector3(0.04f, 0.08f, 0.75f), new Vector3(-12, 0, 0), m.Frame);
            Part(body, "Swingarm", PrimitiveType.Cube, new Vector3(0, 0.36f, -0.4f), new Vector3(0.24f, 0.07f, 0.62f), new Vector3(-6, 0, 0), m.Frame);
            Part(body, "Exhaust", PrimitiveType.Cylinder, new Vector3(0.13f, 0.28f, -0.22f), new Vector3(0.1f, 0.18f, 0.1f), new Vector3(90, 0, 0), m.Chrome);
            Part(body, "ExhaustTip", PrimitiveType.Cylinder, new Vector3(0.13f, 0.28f, -0.41f), new Vector3(0.08f, 0.02f, 0.08f), new Vector3(90, 0, 0), m.Frame);

            // --- Carrosserie
            Part(body, "Tank", PrimitiveType.Cube, new Vector3(0, 0.88f, 0.08f), new Vector3(0.36f, 0.2f, 0.46f), new Vector3(-8, 0, 0), m.Black);
            Part(body, "TankTop", PrimitiveType.Cube, new Vector3(0, 0.985f, 0.06f), new Vector3(0.22f, 0.02f, 0.36f), new Vector3(-8, 0, 0), m.Frame);
            Part(body, "Seat", PrimitiveType.Cube, new Vector3(0, 0.84f, -0.36f), new Vector3(0.26f, 0.07f, 0.42f), new Vector3(-4, 0, 0), m.Seat);
            Part(body, "Tail", PrimitiveType.Cube, new Vector3(0, 0.93f, -0.68f), new Vector3(0.2f, 0.11f, 0.38f), new Vector3(-14, 0, 0), m.Black);
            Part(body, "TailLight", PrimitiveType.Cube, new Vector3(0, 0.96f, -0.88f), new Vector3(0.12f, 0.025f, 0.02f), new Vector3(-14, 0, 0), m.Tail);
            Part(body, "Fairing_L", PrimitiveType.Cube, new Vector3(-0.19f, 0.62f, 0.42f), new Vector3(0.04f, 0.34f, 0.62f), new Vector3(-10, -6, 0), m.Black);
            Part(body, "Fairing_R", PrimitiveType.Cube, new Vector3(0.19f, 0.62f, 0.42f), new Vector3(0.04f, 0.34f, 0.62f), new Vector3(-10, 6, 0), m.Black);
            Part(body, "BellyPan", PrimitiveType.Cube, new Vector3(0, 0.3f, 0.3f), new Vector3(0.3f, 0.06f, 0.5f), Vector3.zero, m.Frame);
            Part(body, "Nose", PrimitiveType.Cube, new Vector3(0, 0.88f, 0.67f), new Vector3(0.36f, 0.17f, 0.3f), new Vector3(28, 0, 0), m.Black);
            Part(body, "Fairing_Upper_L", PrimitiveType.Cube, new Vector3(-0.16f, 0.83f, 0.6f), new Vector3(0.12f, 0.2f, 0.3f), new Vector3(20, -14, 0), m.Black);
            Part(body, "Fairing_Upper_R", PrimitiveType.Cube, new Vector3(0.16f, 0.83f, 0.6f), new Vector3(0.12f, 0.2f, 0.3f), new Vector3(20, 14, 0), m.Black);

            // Le "M" : prise d'air centrale avec le projecteur, et les deux feux de position effilés
            Part(body, "M_Duct", PrimitiveType.Cube, new Vector3(0, 0.86f, 0.79f), new Vector3(0.13f, 0.12f, 0.08f), new Vector3(10, 0, 0), m.Frame);
            Part(body, "Projector", PrimitiveType.Cube, new Vector3(0, 0.86f, 0.83f), new Vector3(0.06f, 0.05f, 0.02f), new Vector3(10, 0, 0), m.Headlight);
            Part(body, "DRL_L", PrimitiveType.Cube, new Vector3(-0.12f, 0.98f, 0.76f), new Vector3(0.11f, 0.014f, 0.02f), new Vector3(28, -18, 12), m.Drl);
            Part(body, "DRL_R", PrimitiveType.Cube, new Vector3(0.12f, 0.98f, 0.76f), new Vector3(0.11f, 0.014f, 0.02f), new Vector3(28, 18, -12), m.Drl);
            Part(body, "Windscreen", PrimitiveType.Cube, new Vector3(0, 0.99f, 0.62f), new Vector3(0.28f, 0.015f, 0.17f), new Vector3(-38, 0, 0), m.Screen);
            Part(body, "Mirror_L", PrimitiveType.Cube, new Vector3(-0.3f, 1.06f, 0.5f), new Vector3(0.12f, 0.06f, 0.03f), new Vector3(0, 10, 0), m.Black);
            Part(body, "Mirror_R", PrimitiveType.Cube, new Vector3(0.3f, 1.06f, 0.5f), new Vector3(0.12f, 0.06f, 0.03f), new Vector3(0, -10, 0), m.Black);
            Part(body, "MirrorStalk_L", PrimitiveType.Cube, new Vector3(-0.24f, 1.03f, 0.53f), new Vector3(0.08f, 0.015f, 0.015f), Vector3.zero, m.Frame);
            Part(body, "MirrorStalk_R", PrimitiveType.Cube, new Vector3(0.24f, 1.03f, 0.53f), new Vector3(0.08f, 0.015f, 0.015f), Vector3.zero, m.Frame);

            // --- Roue arrière
            var rear = B.Child(lean, "RearWheel", new Vector3(0, 0.31f, -0.7f));
            Wheel(rear, m, 0.09f);

            // --- Direction : fourche dorée, roue avant, guidons bracelets, gants
            var steering = B.Child(lean, "SteeringPivot", new Vector3(0, 0.31f, 0.7f));
            var front = B.Child(steering, "FrontWheel", Vector3.zero);
            Wheel(front, m, 0.065f);
            Part(steering, "Fork_L", PrimitiveType.Cylinder, new Vector3(-0.1f, 0.34f, -0.12f), new Vector3(0.045f, 0.36f, 0.045f), new Vector3(-24, 0, 0), m.Gold);
            Part(steering, "Fork_R", PrimitiveType.Cylinder, new Vector3(0.1f, 0.34f, -0.12f), new Vector3(0.045f, 0.36f, 0.045f), new Vector3(-24, 0, 0), m.Gold);
            Part(steering, "Fender", PrimitiveType.Cube, new Vector3(0, 0.34f, 0.02f), new Vector3(0.14f, 0.03f, 0.42f), new Vector3(-10, 0, 0), m.Black);
            Part(steering, "TripleClamp", PrimitiveType.Cube, new Vector3(0, 0.66f, -0.27f), new Vector3(0.28f, 0.03f, 0.1f), Vector3.zero, m.Frame);
            Part(steering, "Bar_L", PrimitiveType.Cube, new Vector3(-0.21f, 0.64f, -0.3f), new Vector3(0.2f, 0.03f, 0.03f), new Vector3(0, 12, -6), m.Frame);
            Part(steering, "Bar_R", PrimitiveType.Cube, new Vector3(0.21f, 0.64f, -0.3f), new Vector3(0.2f, 0.03f, 0.03f), new Vector3(0, -12, 6), m.Frame);
            Part(steering, "Glove_L", PrimitiveType.Cube, new Vector3(-0.28f, 0.66f, -0.33f), new Vector3(0.09f, 0.06f, 0.11f), new Vector3(10, 12, 0), m.Glove);
            Part(steering, "Glove_R", PrimitiveType.Cube, new Vector3(0.28f, 0.66f, -0.33f), new Vector3(0.09f, 0.06f, 0.11f), new Vector3(10, -12, 0), m.Glove);
            Part(steering, "Forearm_L", PrimitiveType.Cube, new Vector3(-0.27f, 0.74f, -0.52f), new Vector3(0.1f, 0.1f, 0.34f), new Vector3(-28, 6, 0), m.Jacket);
            Part(steering, "Forearm_R", PrimitiveType.Cube, new Vector3(0.27f, 0.74f, -0.52f), new Vector3(0.1f, 0.1f, 0.34f), new Vector3(-28, -6, 0), m.Jacket);

            return new BodyRig
            {
                Steering = steering, Front = front, Rear = rear,
                Highlight = lean.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.sharedMaterial == m.Black || r.sharedMaterial == m.Gold || r.sharedMaterial == m.Chrome)
                    .Cast<Renderer>().ToArray(),
            };
        }

        /// <summary>
        /// "2015 YAMAHA YZF-R6" par dragos12_ (Sketchfab, CC-BY-4.0). Modèle riggé : on pilote directement
        /// ses os (guidon, roues, aiguille du compte-tours). La livrée est repeinte en noir.
        /// </summary>
        private static BodyRig BuildR6Body(Transform lean, M m)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(R6Path);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "R6_Model";
            model.transform.SetParent(lean, false);

            Transform Bone(string n) => model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            Object.DestroyImmediate(Bone("bikestand_19").gameObject);

            // Le modèle regarde vers -X : on oriente sa racine glTF vers +Z
            Transform sceneRoot = Bone("GLTF_SceneRootNode");
            Quaternion desired = lean.rotation * Quaternion.Euler(0f, 90f, 0f);
            model.transform.rotation = desired * Quaternion.Inverse(sceneRoot.rotation) * model.transform.rotation;

            Transform front = Bone("BONE_F_VIS_WHEEL_40");
            Transform rear = Bone("BONE_B_VIS_WHEEL_25");
            Vector3 mid = lean.InverseTransformPoint((front.position + rear.position) * 0.5f);
            model.transform.position -= lean.TransformVector(new Vector3(mid.x, 0f, mid.z));
            float contactZ = lean.InverseTransformPoint(front.position).z;

            // Livrée noire (on garde les détails de la texture, assombris)
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.StartsWith("mat_livery"))
                        mats[i] = DarkCopy(mats[i], "M_R6_Livery_Black", new Color(0.055f, 0.055f, 0.06f, 1f));
                    else if (mats[i].name.StartsWith("mat_mirrorview")) // verre de rétro : reflet sombre et froid
                        mats[i] = DarkCopy(mats[i], "M_R6_Mirror_Dark", new Color(0.09f, 0.11f, 0.14f, 1f));
                    else continue;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }

            // Gants et avant-bras accrochés aux poignées
            var gripL = Bone("BONE_L_GRIP_43");
            var gripR = Bone("BONE_R_GRIP_45");
            Arm(lean, gripL, -1f, m);
            Arm(lean, gripR, 1f, m);

            Vector3 local(Transform t) => lean.InverseTransformPoint(t.position);
            Vector3 gripMid = (local(gripL) + local(gripR)) * 0.5f;

            return new BodyRig
            {
                Steering = Bone("BONE_HANDLE_47"),
                Front = front,
                Rear = rear,
                Needle = Bone("BONE_RPM_NEEDLE_49"),
                SteerAxis = Vector3.up,
                SpinAxis = front.InverseTransformDirection(lean.right).normalized,
                ContactZ = contactZ,
                HeadlightPos = new Vector3(0f, 0.8f, contactZ + 0.22f),
                TailPos = new Vector3(0f, 0.9f, -contactZ - 0.25f),
                RiderEyes = new Vector3(0f, gripMid.y + 0.56f, gripMid.z - 0.52f),
                DashPos = new Vector3(0.07f, gripMid.y + 0.075f, gripMid.z + 0.17f),
                DashTilt = 50f,
                DashScale = 0.45f,
                DashBacking = false,
                Highlight = model.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.sharedMaterials.Any(x => x != null && (x.name.StartsWith("M_R6_Livery") || x.name.StartsWith("mat_rim"))))
                    .ToArray(),
            };
        }

        private static void Arm(Transform lean, Transform grip, float side, M m)
        {
            Vector3 g = grip.position;
            Vector3 elbow = lean.TransformPoint(new Vector3(side * 0.3f, lean.InverseTransformPoint(g).y + 0.17f, lean.InverseTransformPoint(g).z - 0.36f));
            var glove = Part(grip, side < 0 ? "Glove_L" : "Glove_R", PrimitiveType.Cube, Vector3.zero, Vector3.one, Vector3.zero, m.Glove);
            glove.transform.SetPositionAndRotation(g + lean.up * 0.01f, lean.rotation * Quaternion.Euler(12f, -side * 10f, 0f));
            glove.transform.localScale = Vector3.one;
            SetWorldScale(glove.transform, new Vector3(0.085f, 0.065f, 0.11f));
            var forearm = Part(grip, side < 0 ? "Forearm_L" : "Forearm_R", PrimitiveType.Cube, Vector3.zero, Vector3.one, Vector3.zero, m.Jacket);
            Vector3 dir = elbow - g;
            forearm.transform.SetPositionAndRotation(g + dir * 0.55f, Quaternion.LookRotation(dir, lean.up));
            SetWorldScale(forearm.transform, new Vector3(0.1f, 0.1f, dir.magnitude * 0.95f));
        }

        private static void SetWorldScale(Transform t, Vector3 world)
        {
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / p.x, world.y / p.y, world.z / p.z);
        }

        private static Vector3 Round(Vector3 v) => new Vector3(Mathf.Round(v.x), Mathf.Round(v.y), Mathf.Round(v.z));

        private static Material DarkCopy(Material source, string name, Color tint)
        {
            string path = $"{Root}/Art/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(source);
            mat.shader = source.shader;
            for (int i = 0; i < mat.shader.GetPropertyCount(); i++)
            {
                string prop = mat.shader.GetPropertyName(i);
                if (mat.shader.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color &&
                    (prop == "baseColorFactor" || prop == "_BaseColor" || prop == "baseColor"))
                    mat.SetColor(prop, tint);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void Wheel(Transform pivot, M m, float halfWidth)
        {
            Part(pivot, "Tire", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.62f, halfWidth, 0.62f), new Vector3(0, 0, 90), m.Tire);
            Part(pivot, "Rim", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.44f, halfWidth + 0.004f, 0.44f), new Vector3(0, 0, 90), m.Black);
            Part(pivot, "Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.1f, halfWidth + 0.01f, 0.1f), new Vector3(0, 0, 90), m.Chrome);
            // Rayons : rendent la rotation lisible
            for (int i = 0; i < 3; i++)
                Part(pivot, $"Spoke_{i}", PrimitiveType.Cube, Vector3.zero, new Vector3(halfWidth * 2.1f, 0.4f, 0.03f), new Vector3(i * 60f, 0, 0), m.Frame);
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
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

        private static void BuildDashboard(Transform dash, GameObject bikeRoot)
        {
            var canvasGo = new GameObject("TFT", typeof(RectTransform));
            canvasGo.transform.SetParent(dash, false);
            var rect = (RectTransform)canvasGo.transform;
            rect.sizeDelta = new Vector2(170, 95);
            rect.localScale = Vector3.one * 0.001f;
            rect.localPosition = Vector3.zero;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            Image Img(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax, Color c, string sprite = "UI/Skin/UISprite.psd")
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var r = (RectTransform)go.transform;
                r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.offsetMin = offMin; r.offsetMax = offMax;
                var img = go.AddComponent<Image>();
                img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(sprite);
                img.color = c;
                img.raycastTarget = false;
                return img;
            }

            TMP_Text Txt(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string text, float size, TextAlignmentOptions align, Color c)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var r = (RectTransform)go.transform;
                r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.offsetMin = r.offsetMax = Vector2.zero;
                var t = go.AddComponent<TextMeshProUGUI>();
                t.text = text; t.fontSize = size; t.alignment = align; t.color = c; t.raycastTarget = false;
                t.fontStyle = FontStyles.Bold;
                return t;
            }

            Color ink = new Color(0.85f, 0.92f, 1f);
            Img("Background", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 1f));
            Img("RpmBack", canvasGo.transform, new Vector2(0.06f, 0.72f), new Vector2(0.82f, 0.88f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.08f));
            var fill = Img("RpmFill", canvasGo.transform, new Vector2(0.06f, 0.72f), new Vector2(0.82f, 0.88f), Vector2.zero, Vector2.zero, Color.white);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.2f;
            var shift = Img("ShiftLight", canvasGo.transform, new Vector2(0.86f, 0.7f), new Vector2(0.95f, 0.9f), Vector2.zero, Vector2.zero, new Color(1f, 0.15f, 0.1f, 0.06f), "UI/Skin/Knob.psd");
            var speed = Txt("Speed", canvasGo.transform, new Vector2(0.04f, 0.12f), new Vector2(0.62f, 0.68f), "0", 46, TextAlignmentOptions.BottomRight, ink);
            Txt("Unit", canvasGo.transform, new Vector2(0.63f, 0.12f), new Vector2(0.78f, 0.34f), "km/h", 9, TextAlignmentOptions.BottomLeft, new Color(ink.r, ink.g, ink.b, 0.6f));
            var gear = Txt("Gear", canvasGo.transform, new Vector2(0.78f, 0.1f), new Vector2(0.97f, 0.66f), "N", 36, TextAlignmentOptions.Center, new Color(0.45f, 0.75f, 1f));
            Txt("Brand", canvasGo.transform, new Vector2(0.06f, 0.9f), new Vector2(0.6f, 1f), "R7", 7, TextAlignmentOptions.Left, new Color(ink.r, ink.g, ink.b, 0.35f));

            var dashboard = canvasGo.AddComponent<BikeDashboard>();
            B.Set(dashboard, "speedText", speed);
            B.Set(dashboard, "gearText", gear);
            B.Set(dashboard, "rpmFill", fill);
            B.Set(dashboard, "shiftLight", shift);

            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.35f, 0.65f, 1f), 0f), new GradientColorKey(new Color(0.9f, 0.95f, 1f), 0.7f), new GradientColorKey(new Color(1f, 0.25f, 0.15f), 0.92f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            var so = new SerializedObject(dashboard);
            so.FindProperty("rpmColors").gradientValue = gradient;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ParticleSystem BuildSparks(Transform parent)
        {
            var go = B.Child(parent, "Sparks", new Vector3(0, 0.5f, 0)).gameObject;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(4f, 2.2f, 0.6f), new Color(3f, 1f, 0.2f));
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.05f;
            go.transform.localRotation = Quaternion.Euler(-60f, 180f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1f;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            return ps;
        }

        // ------------------------------------------------------------------ Autres prefabs

        private static GameObject BuildFaderPrefab()
        {
            var root = new GameObject("ScreenFader", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(root.transform, false);
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            img.color = Color.black;
            img.raycastTarget = false;
            var fader = root.AddComponent<ScreenFader>();
            B.Set(fader, "group", group);
            return B.SavePrefab(root, PrefabDir + "/UI/ScreenFader.prefab");
        }

        private static GameObject BuildPinePrefab(M m)
        {
            Mesh cone = ConeMesh();
            var root = new GameObject("Pine");
            Part(root.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0, 1.2f, 0), new Vector3(0.28f, 1.2f, 0.28f), Vector3.zero, m.Bark);
            float[] y = { 1.4f, 2.7f, 3.9f };
            float[] s = { 2.4f, 1.85f, 1.25f };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"Foliage_{i}");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0, y[i], 0);
                go.transform.localScale = new Vector3(s[i], s[i] * 1.05f, s[i]);
                go.transform.localRotation = Quaternion.Euler(0, i * 25f, 0);
                go.AddComponent<MeshFilter>().sharedMesh = cone;
                go.AddComponent<MeshRenderer>().sharedMaterial = m.Needles;
            }
            return B.SavePrefab(root, PrefabDir + "/World/Pine.prefab");
        }

        private static Mesh ConeMesh()
        {
            string path = GeneratedDir + "/Mesh_PineCone.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh { name = "PineCone" };
            mesh.Clear();
            const int sides = 7;
            const float h = 1.8f;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector3 tip = new Vector3(0, h, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                int k = v.Count;
                v.Add(p0); v.Add(tip); v.Add(p1);
                t.AddRange(new[] { k, k + 1, k + 2 });
                k = v.Count;
                v.Add(p0); v.Add(p1); v.Add(Vector3.zero);
                t.AddRange(new[] { k, k + 1, k + 2 });
            }
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static GameObject BuildLampPrefab(M m)
        {
            var root = new GameObject("StreetLamp");
            Part(root.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0, 3.5f, 0), new Vector3(0.14f, 3.5f, 0.14f), Vector3.zero, m.Pole);
            Part(root.transform, "Arm", PrimitiveType.Cube, new Vector3(0, 6.95f, 0.8f), new Vector3(0.08f, 0.08f, 1.6f), Vector3.zero, m.Pole);
            Part(root.transform, "Head", PrimitiveType.Cube, new Vector3(0, 6.88f, 1.55f), new Vector3(0.32f, 0.1f, 0.55f), Vector3.zero, m.Pole);
            Part(root.transform, "Bulb", PrimitiveType.Cube, new Vector3(0, 6.82f, 1.55f), new Vector3(0.22f, 0.03f, 0.4f), Vector3.zero, m.Sodium);
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 3.5f, 0); col.height = 7f; col.radius = 0.12f;
            var lightGo = B.Child(root.transform, "Light", new Vector3(0, 6.7f, 1.55f)).gameObject;
            lightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = B.Hex("FF9A3C");
            l.intensity = 5f;
            l.range = 16f;
            l.spotAngle = 115f;
            l.innerSpotAngle = 60f;
            l.shadows = LightShadows.None;
            return B.SavePrefab(root, PrefabDir + "/World/StreetLamp.prefab");
        }

        // ------------------------------------------------------------------ Scène RoadTest

        private static void BuildRoadScene(GameObject bikePrefab, GameObject faderPrefab, GameObject pinePrefab, GameObject lampPrefab, M m, BikeAudio audio)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.028f, 0.036f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = B.NightTeal;
            RenderSettings.fogDensity = 0.024f;

            var env = new GameObject("--- ENVIRONNEMENT ---").transform;
            var lighting = new GameObject("--- LUMIÈRES ---").transform;
            var gameplay = new GameObject("--- GAMEPLAY ---").transform;

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(lighting);
            moonGo.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.9f);
            moon.intensity = 0.24f;
            moon.shadows = LightShadows.Soft;

            var volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(lighting);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = B.BuildVolumeProfile();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(env);
            ground.transform.position = new Vector3(100f, -0.9f, 40f);
            ground.transform.localScale = new Vector3(1200f, 1f, 1200f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = m.Grass;
            ground.isStatic = true;

            // Route : un circuit de campagne vallonné d'environ 1 km
            var roadGo = new GameObject("Road_CountryLoop");
            roadGo.transform.SetParent(env);
            var road = roadGo.AddComponent<RoadPath>();
            road.SetPoints(new[]
            {
                new Vector3(0, 0, 0), new Vector3(0, 1, 80), new Vector3(20, 2.5f, 150), new Vector3(70, 3.5f, 190),
                new Vector3(140, 2.5f, 200), new Vector3(200, 1, 170), new Vector3(230, 0, 110), new Vector3(205, 0.5f, 40),
                new Vector3(240, 2, -30), new Vector3(200, 3, -100), new Vector3(130, 2, -125), new Vector3(60, 1, -95),
                new Vector3(15, 0, -50),
            });
            B.Set(road, "asphaltMaterial", m.Asphalt);
            B.Set(road, "lineMaterial", m.Line);
            B.Set(road, "shoulderMaterial", m.Gravel);
            B.Set(road, "vergeMaterial", m.Grass);
            B.Set(road, "railMaterial", m.Rail);
            road.Rebuild();

            // Arbres le long de la route
            var trees = new GameObject("Trees").transform;
            trees.SetParent(env);
            var rng = new Random(77);
            var samplePositions = Enumerable.Range(0, road.SampleCount).Select(i => road.GetSample(i, out _)).ToArray();
            int placed = 0;
            for (int attempt = 0; attempt < 6000 && placed < 520; attempt++)
            {
                int si = rng.Next(samplePositions.Length);
                Vector3 basePos = road.GetSample(si, out Vector3 fwd);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float dist = 12f + (float)Math.Pow(rng.NextDouble(), 1.5) * 45f;
                Vector3 p = basePos + right * side * dist + fwd * (float)(rng.NextDouble() * 4 - 2);
                float minD = samplePositions.Min(s => (new Vector2(s.x, s.z) - new Vector2(p.x, p.z)).sqrMagnitude);
                if (minD < 11f * 11f) continue;
                p.y = -0.4f;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(pinePrefab, scene);
                tree.transform.SetParent(trees);
                tree.transform.SetPositionAndRotation(p, Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0));
                float sc = 0.8f + (float)rng.NextDouble() * 0.9f;
                tree.transform.localScale = new Vector3(sc, sc * (0.9f + (float)rng.NextDouble() * 0.3f), sc);
                tree.isStatic = true;
                placed++;
            }

            // Lampadaires
            var lamps = new GameObject("StreetLamps").transform;
            lamps.SetParent(env);
            for (int i = 20; i < road.SampleCount; i += 70)
            {
                Vector3 p = road.GetSample(i, out Vector3 fwd);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, scene);
                lamp.transform.SetParent(lamps);
                lamp.transform.SetPositionAndRotation(p + right * (road.RoadWidth * 0.5f + 2.2f), Quaternion.LookRotation(-right));
            }

            // Gameplay
            var faderGo = (GameObject)PrefabUtility.InstantiatePrefab(faderPrefab, scene);
            faderGo.transform.SetParent(gameplay);

            road.GetClosest(Vector3.zero, out Vector3 start, out Vector3 startFwd);
            var bike = (GameObject)PrefabUtility.InstantiatePrefab(bikePrefab, scene);
            bike.transform.SetParent(gameplay);
            bike.transform.SetPositionAndRotation(start, Quaternion.LookRotation(startFwd));
            var crash = bike.GetComponent<BikeCrashHandler>();
            B.Set(crash, "fader", faderGo.GetComponent<ScreenFader>());
            B.Set(crash, "road", road);

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Player/Player.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetParent(gameplay);
            Vector3 bikeRight = Vector3.Cross(Vector3.up, startFwd).normalized;
            Vector3 playerPos = start - bikeRight * 2.2f - startFwd * 1.2f;
            player.transform.SetPositionAndRotation(playerPos, Quaternion.LookRotation(start + Vector3.up * 0.6f - (playerPos + Vector3.up * 1.6f)));
            player.transform.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);

            var amb = new GameObject("Ambience_Night");
            amb.transform.SetParent(gameplay);
            var ambSrc = amb.AddComponent<AudioSource>();
            ambSrc.clip = audio.Crickets; ambSrc.loop = true; ambSrc.playOnAwake = true; ambSrc.volume = 0.25f; ambSrc.spatialBlend = 0f;

            EditorSceneManager.SaveScene(scene, RoadScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != RoadScenePath).ToList();
            scenes.Add(new EditorBuildSettingsScene(RoadScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
