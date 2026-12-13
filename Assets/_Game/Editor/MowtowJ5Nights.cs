using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mowtow.Care;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Night;
using Mowtow.Player;
using Mowtow.Vehicles;
using Mowtow.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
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
    /// Jalon J5 : les événements propres à chaque nuit (ordre du jeu, voir Docs/GDD.md).
    /// Nuit 2 : l'accident sur la route (AccidentEvent). Nuits 2-6 : la patiente du lit 7 couverte de coups.
    /// Nuits 3-5 : la chambre 7 et sa porte (Room7Sequence). Nuit 5 : la poursuite à la sortie (ChaseEvent).
    /// </summary>
    public static partial class MowtowJ4Builder
    {
        private const string StoryAudioDir = Root + "/Audio/Placeholder/Story";
        private const string StoryPrefabDir = PrefabDir + "/Story";

        private class StoryAssets
        {
            public AudioClip Impact, Ring, Hangup, Rumble, Scream, Gasp, Tinnitus, Heartbeat, Stinger, Creak, Paper;
            public AudioClip[] Steps;
            public GameObject Woman, Bloody, Lying, Wallet, Subtitles;
            public Material Battered, Blood;
        }

        private class Story
        {
            public Scene Scene;
            public Transform Events, Zones;
            public Clinic Clinic;
            public RoadPath Road;
            public MotorcycleController Bike;
            public MotorcycleRider Rider;
            public FirstPersonController Player;
            public FirstPersonLook Look;
            public PlayerInteractor Interactor;
            public TitleCard Card;
            public ShiftTracker Tracker;
            public GameObject ZonePrefab;
            public A A;
        }

        private static StoryAssets storyAssets;

        // ------------------------------------------------------------------ Assets partagés par les nuits

        private static StoryAssets BuildStoryAssets(Mt m)
        {
            System.IO.Directory.CreateDirectory(StoryAudioDir);
            System.IO.Directory.CreateDirectory(StoryPrefabDir);
            var clips = new Dictionary<string, (float[] data, bool loop)>
            {
                ["sfx_impact_moto"] = (Impact(71), false),
                ["sfx_tonalite_appel"] = (Tone(425f, 1.5f, 0.35f), false),
                ["sfx_fin_appel"] = (Beeps(425f, 3, 0.18f, 0.12f), false),
                ["amb_grondement_loop"] = (Rumble(73), true),
                ["sfx_cri_screamer"] = (Scream(79), false),
                ["sfx_reveil_inspiration"] = (Gasp(83), false),
            };
            foreach (var kv in clips) MowtowAudioSynth.WriteWav($"{StoryAudioDir}/{kv.Key}.wav", kv.Value.data);
            AssetDatabase.Refresh();
            foreach (var kv in clips) B.ConfigureClip($"{StoryAudioDir}/{kv.Key}.wav", kv.Value.loop);
            AudioClip S(string n) => Load<AudioClip>($"{StoryAudioDir}/{n}.wav");
            AudioClip H(string n) => Load<AudioClip>($"{Root}/Audio/Placeholder/Horror/{n}.wav");

            var s = new StoryAssets
            {
                Impact = S("sfx_impact_moto"), Ring = S("sfx_tonalite_appel"), Hangup = S("sfx_fin_appel"), Rumble = S("amb_grondement_loop"),
                Scream = S("sfx_cri_screamer"), Gasp = S("sfx_reveil_inspiration"),
                Tinnitus = H("loop_tinnitus"), Heartbeat = H("loop_heartbeat_inner"), Stinger = H("sfx_stinger_low"), Creak = H("sfx_door_creak"),
                Paper = Load<AudioClip>(Root + "/Audio/Placeholder/Care/sfx_iv_bag_crinkle.wav"),
                Steps = Enumerable.Range(1, 5).Select(i => Load<AudioClip>($"{Root}/Audio/Placeholder/sfx_footstep_concrete_0{i}.wav")).Where(c => c != null).ToArray(),
                Battered = MowtowPatientBuilder.LoadBattered("Claudia"),
                Blood = B.Mat("M_Flaque_Sang", B.Hex("3A0404"), 0.92f),
            };
            var healthy = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Patient_Claudia.mat");
            s.Woman = StandingFigure("Femme_Route", healthy, false, s.Blood);
            s.Bloody = StandingFigure("Patiente_Ensanglantee", s.Battered, true, s.Blood);
            s.Lying = LyingFigure("Femme_Au_Sol", s.Battered);
            s.Wallet = BuildWallet(m);
            s.Subtitles = BuildSubtitles();
            return s;
        }

        /// <summary>Patiente debout (pivot aux pieds, face +Z), bras ballants, la tête suit la caméra ; en sang : gouttes et flaque.</summary>
        private static GameObject StandingFigure(string name, Material mat, bool bloody, Material bloodMat)
        {
            var root = new GameObject(name);
            var body = B.Child(root.transform, "Corps", Vector3.zero);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Source/Patients/Claudia.glb");
            var inst = (GameObject)Object.Instantiate(model, body);
            inst.name = "Modele";
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = inst.GetComponentsInChildren<Transform>()
                .GroupBy(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"_\d+$", ""))
                .ToDictionary(g => g.Key, g => g.First());
            Transform Bone(string n) => bones[n];

            float height = Bone("head_end").position.y - Mathf.Min(Bone("foot_end_l").position.y, Bone("ball_l").position.y);
            inst.transform.localScale *= 1.68f / height;
            Vector3 up = (Bone("head").position - Bone("hip").position).normalized;
            Vector3 left = Vector3.ProjectOnPlane(Bone("upperarm_l").position - Bone("upperarm_r").position, up).normalized;
            Quaternion current = Quaternion.LookRotation(Vector3.Cross(up, left), up);
            inst.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(current) * inst.transform.rotation;
            foreach (var (arm, side) in new[] { ("l", 1f), ("r", -1f) })
            {
                var upper = Bone("upperarm_" + arm);
                Vector3 dir = Bone("lowerarm_" + arm).position - upper.position;
                upper.rotation = Quaternion.FromToRotation(dir, new Vector3(-side * 0.08f, -1f, 0.05f).normalized) * upper.rotation;
                var lower = Bone("lowerarm_" + arm);
                Vector3 dir2 = Bone("hand_" + arm).position - lower.position;
                lower.rotation = Quaternion.FromToRotation(dir2, new Vector3(-side * 0.03f, -1f, 0.08f).normalized) * lower.rotation;
            }
            // Tête un peu baissée : elle regarde par en dessous
            Bone("head").rotation = Quaternion.AngleAxis(12f, Vector3.right) * Bone("head").rotation;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            float minY = baked.vertices.Min(v => smr.transform.TransformPoint(v).y);
            inst.transform.position += Vector3.up * (root.transform.position.y - minY);
            Object.DestroyImmediate(baked);
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = true;

            var face = new GameObject("Visage").transform;
            face.SetParent(Bone("head"), false);
            face.position = (Bone("eye_l").position + Bone("eye_r").position) * 0.5f;
            var look = root.AddComponent<FigureLook>();
            B.Set(look, "head", Bone("head"));

            if (bloody)
            {
                foreach (var drip in new[] { Bone("jaw_end").position + Vector3.forward * 0.02f, Bone("middle_end_r").position, Bone("middle_end_l").position })
                    Drips(root.transform, drip);
                var pool = P(root.transform, "Flaque", PrimitiveType.Cylinder, new Vector3(0.05f, 0.004f, 0.12f), new Vector3(0.9f, 0.002f, 0.75f), Vector3.zero, bloodMat);
                Object.DestroyImmediate(pool.GetComponent<Collider>());
                pool.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (int i = 0; i < 5; i++)
                {
                    var rng = new Random(i * 31 + 7);
                    var drop = P(root.transform, "Goutte", PrimitiveType.Cylinder, new Vector3((float)rng.NextDouble() - 0.5f, 0.003f, 0.5f + (float)rng.NextDouble() * 0.6f),
                        Vector3.one * 0.08f * (0.5f + (float)rng.NextDouble()) + Vector3.down * 0.078f, Vector3.zero, bloodMat);
                    Object.DestroyImmediate(drop.GetComponent<Collider>());
                }
            }
            return B.SavePrefab(root, $"{StoryPrefabDir}/{name}.prefab");
        }

        /// <summary>Gouttes de sang qui tombent en continu d'un point (menton, doigts).</summary>
        private static void Drips(Transform root, Vector3 at)
        {
            var go = new GameObject("Gouttes");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 0.7f; main.startSpeed = 0f; main.startSize = 0.012f; main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 30; main.startColor = new Color(0.35f, 0.02f, 0.02f);
            var em = ps.emission; em.rateOverTime = 3.5f;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.collision; col.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            string matPath = Root + "/Art/Materials/M_Goutte_Sang.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                mat.SetColor("_BaseColor", new Color(0.35f, 0.02f, 0.02f));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
        }

        /// <summary>Corps couché (pose du lit), pivot au sol, collider pour la fouille.</summary>
        private static GameObject LyingFigure(string name, Material mat)
        {
            var root = new GameObject(name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(MowtowPatientBuilder.Load("Claudia"));
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.SetParent(root.transform, false);
            StripToVisuals(inst);
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = true;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var pts = baked.vertices.Select(v => root.transform.InverseTransformPoint(smr.transform.TransformPoint(v))).ToArray();
            Object.DestroyImmediate(baked);
            float minY = pts.Min(p => p.y);
            inst.transform.localPosition += Vector3.down * minY;
            var bounds = new Bounds(pts[0] + Vector3.down * minY, Vector3.zero);
            foreach (var p in pts) bounds.Encapsulate(p + Vector3.down * minY);
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size + new Vector3(0.1f, 0.1f, 0.1f);
            B.Child(root.transform, "Point_Fouille", bounds.center + Vector3.up * 0.05f);
            var head = inst.GetComponentsInChildren<Transform>().First(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"_\d+$", "") == "head");
            B.Child(root.transform, "Point_Tete", root.transform.InverseTransformPoint(head.position));
            return B.SavePrefab(root, $"{StoryPrefabDir}/{name}.prefab");
        }

        /// <summary>Portefeuille en cuir, rabat à gauche ; carte d'identité dedans (texte 3D rempli au moment de la fouille).</summary>
        private static GameObject BuildWallet(Mt m)
        {
            var root = new GameObject("Portefeuille");
            var leather = B.Mat("M_Portefeuille_Cuir", B.Hex("1E120E"), 0.35f);
            var cardMat = B.Mat("M_Carte_Identite", B.Hex("C9D6DE"), 0.4f);
            P(root.transform, "Dos", PrimitiveType.Cube, new Vector3(0f, 0f, 0.004f), new Vector3(0.11f, 0.08f, 0.008f), Vector3.zero, leather);
            var card = P(root.transform, "Carte", PrimitiveType.Cube, new Vector3(0.002f, 0f, -0.0005f), new Vector3(0.088f, 0.056f, 0.0015f), Vector3.zero, cardMat);
            P(card.transform.parent, "Photo", PrimitiveType.Cube, new Vector3(-0.028f, -0.004f, -0.0015f), new Vector3(0.022f, 0.028f, 0.0005f), Vector3.zero, B.Mat("M_Carte_Photo", B.Hex("4A4440"), 0.3f));
            var text = Text3D(root.transform, "Identite", new Vector3(0.016f, 0f, -0.0016f), Quaternion.identity, "", 0.11f, B.Hex("1A2A3A"), new Vector2(0.052f, 0.05f));
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true; text.fontSizeMin = 0.02f; text.fontSizeMax = 0.11f;
            var hinge = B.Child(root.transform, "Charniere_Rabat", new Vector3(-0.055f, 0f, -0.002f));
            P(hinge, "Rabat", PrimitiveType.Cube, new Vector3(0.055f, 0f, -0.003f), new Vector3(0.11f, 0.08f, 0.005f), Vector3.zero, leather);
            foreach (var c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            // Lumière douce de « lampe de téléphone » sur le portefeuille, sinon il est noir dans la nuit
            var lamp = B.Child(root.transform, "Lumiere", new Vector3(0.02f, 0.06f, -0.18f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 0.6f; lamp.intensity = 0.18f; lamp.color = B.Hex("FFF1DC"); lamp.shadows = LightShadows.None;
            return B.SavePrefab(root, $"{StoryPrefabDir}/Portefeuille.prefab");
        }

        private static GameObject BuildSubtitles()
        {
            var root = OverlayCanvas("SousTitres", 40);
            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var r = UiRect(root.transform, "Texte", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1500f, 120f));
            var label = UiText(r, "", 32f, B.DirtyWhite, TextAlignmentOptions.Bottom, 1f);
            label.textWrappingMode = TextWrappingModes.Normal;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(2f, -2f);
            var sub = root.AddComponent<Subtitles>();
            B.Set(sub, "group", group);
            B.Set(sub, "label", label);
            return B.SavePrefab(root, $"{StoryPrefabDir}/SousTitres.prefab");
        }

        // ------------------------------------------------------------------ Mise en scène de chaque nuit

        private static void BuildStory(Story s)
        {
            var st = storyAssets;
            Instance(st.Subtitles, s.Scene, s.Events, Vector3.zero, Quaternion.identity);
            var gaze = new GameObject("Regard_Force").AddComponent<GazeLock>();
            gaze.transform.SetParent(s.Events, false);
            B.Set(gaze, "player", s.Player);
            B.Set(gaze, "look", s.Look);
            B.Set(gaze, "interactor", s.Interactor);

            var bed7 = s.Clinic.BedByRoom["Chambre 7"];
            if (night >= 2) B.Set(bed7, "overrideMaterial", st.Battered);

            if (night == 2) BuildAccident(s);
            if (night >= 3 && night <= 5) BuildRoom7(s, bed7);
            if (night == 5) BuildChase(s);
        }

        /// <summary>Flaque de sang irrégulière : quelques disques aplatis qui se chevauchent.</summary>
        private static GameObject BloodPool(Transform parent, string name, Vector3 pos, Material mat, float scale, int seed)
        {
            var root = B.Child(parent, name, pos);
            var rng = new Random(seed);
            for (int i = 0; i < 6; i++)
            {
                float r = (i == 0 ? 0.7f : 0.2f + 0.3f * (float)rng.NextDouble()) * scale;
                var off = i == 0 ? Vector3.zero : new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.8f * scale;
                var d = P(root, "Tache", PrimitiveType.Cylinder, pos + off + Vector3.up * (0.001f * i), new Vector3(r, 0.002f, r * (0.6f + 0.4f * (float)rng.NextDouble())),
                    new Vector3(0f, (float)rng.NextDouble() * 180f, 0f), mat);
                Object.DestroyImmediate(d.GetComponent<Collider>());
                d.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            return root.gameObject;
        }

        private static AudioSource Source2D(Transform parent, string name, AudioClip clip = null, bool loop = false)
        {
            var src = B.Child(parent, name, Vector3.zero).gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f; src.clip = clip; src.loop = loop;
            return src;
        }

        private static void BuildAccident(Story s)
        {
            var st = storyAssets;
            var root = B.Child(s.Events, "Accident_Route", Vector3.zero);
            int sample = (int)(s.Road.SampleCount * 0.36f);
            Vector3 p = s.Road.GetSample(sample, out Vector3 fwd);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            var woman = Instance(st.Woman, s.Scene, root, p + right * (s.Road.RoadWidth * 0.5f + 1.6f), Quaternion.LookRotation(-right));
            woman.SetActive(false);
            var lying = Instance(st.Lying, s.Scene, root, p, Quaternion.identity);
            var pool = BloodPool(root, "Flaque_Route", p, st.Blood, 1f, 17);
            var wallet = Instance(st.Wallet, s.Scene, root, p, Quaternion.identity);

            // Corps : on le fouille en le regardant (E)
            var search = lying.AddComponent<SimpleInteractable>();
            B.Set(search, "promptText", "Fouiller");
            var focus = B.Child(root, "Flou_Gros_Plan", Vector3.zero).gameObject.AddComponent<Volume>();
            focus.isGlobal = true; focus.priority = 50f; focus.weight = 0f; focus.sharedProfile = PhoneFocusProfile();

            var ev = root.gameObject.AddComponent<AccidentEvent>();
            UnityEventTools.AddPersistentListener(Field(search, "onInteract"), ev.BeginSearch);
            B.Set(ev, "woman", woman.transform);
            B.Set(ev, "womanFace", FindDeep(woman.transform, "Visage"));
            B.Set(ev, "lyingBody", lying);
            B.Set(ev, "bloodPool", pool);
            B.Set(ev, "searchLookPoint", FindDeep(lying.transform, "Point_Fouille"));
            B.Set(ev, "bike", s.Bike);
            B.Set(ev, "rider", s.Rider);
            B.Set(ev, "road", s.Road);
            B.Set(ev, "player", s.Player);
            B.Set(ev, "look", s.Look);
            B.Set(ev, "interactor", s.Interactor);
            B.Set(ev, "card", s.Card);
            B.Set(ev, "wallet", wallet.transform);
            B.Set(ev, "walletFlap", FindDeep(wallet.transform, "Charniere_Rabat"));
            SetF(ev, "flapAngle", 165f);
            B.Set(ev, "idText", FindDeep(wallet.transform, "Identite").GetComponent<TMP_Text>());
            B.Set(ev, "focusVolume", focus);
            B.Set(ev, "fullName", Lit7Name);
            B.Set(ev, "source", Source2D(root, "Son_Accident"));
            B.Set(ev, "screech", s.A.Screech);
            B.Set(ev, "impactClip", st.Impact);
            B.Set(ev, "ringClip", st.Ring);
            B.Set(ev, "hangupClip", st.Hangup);
            B.Set(ev, "paperClip", st.Paper);
            B.Set(ev, "stingerClip", st.Stinger);
            B.Set(ev, "tinnitus", Source2D(root, "Acouphene", st.Tinnitus, true));
            var beam = B.Child(root, "Phare_Moto_Au_Sol", p).gameObject.AddComponent<Light>();
            beam.type = LightType.Spot; beam.spotAngle = 70f; beam.innerSpotAngle = 30f; beam.range = 18f; beam.intensity = 70f;
            beam.color = B.HeadlightWarm; beam.shadows = LightShadows.Soft;
            B.Set(ev, "accidentLight", beam);
            SetF(ev, "stress", 0f);
            SetB(ev, "playOnStart", true);
        }

        private static void BuildRoom7(Story s, PatientCare bed7)
        {
            var st = storyAssets;
            var root = B.Child(s.Events, "Chambre7_Sequence", Vector3.zero);
            var clinic = B.Child(root, "Repere_Clinique", ClinicOrigin);
            Vector3 C(float x, float y, float z) => ClinicOrigin + new Vector3(x, y, z);

            var figure = Instance(st.Bloody, s.Scene, root, C(0f, FloorH, 9f), Quaternion.identity);
            figure.SetActive(false);
            var behind = B.Child(root, "Debout_Derriere_Porte", C(-2.3f, FloorH, 10.45f));
            behind.rotation = Quaternion.LookRotation(Vector3.right);
            var end = B.Child(root, "Bout_Du_Couloir", C(0f, FloorH, 8.75f));
            end.rotation = Quaternion.LookRotation(Vector3.forward);

            var elevator = Object.FindObjectsByType<Elevator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(e => Vector3.Distance(e.transform.position, ClinicOrigin)).First();
            var stops = new SerializedObject(elevator).FindProperty("stops");
            var cabin = (Transform)stops.GetArrayElementAtIndex(1).FindPropertyRelative("cabin").objectReferenceValue;
            var inLift = B.Child(root, "Dans_Ascenseur", cabin.position + Vector3.forward * 0.2f);
            inLift.rotation = Quaternion.LookRotation(Vector3.back);

            var neons = Object.FindObjectsByType<NeonLight>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(n => { var l = n.transform.position - ClinicOrigin; return Mathf.Abs(l.x) < 0.3f && l.y > FloorH && l.z > 8f && l.z < 25f; }).ToArray();

            var ev = root.gameObject.AddComponent<Room7Sequence>();
            SetI(ev, "night", night);
            B.Set(ev, "bed", bed7);
            B.Set(ev, "breathing", bed7.GetComponentInChildren<PatientBreathing>(true));
            B.Set(ev, "face", FindDeep(bed7.transform, "HeadPivot"));
            B.Set(ev, "figure", figure.transform);
            B.Set(ev, "figureFace", FindDeep(figure.transform, "Visage"));
            B.Set(ev, "behindDoor", behind);
            B.Set(ev, "corridorEnd", end);
            B.Set(ev, "inElevator", inLift);
            B.Set(ev, "door", s.Clinic.Doors["Chambre 7"]);
            B.Set(ev, "elevator", elevator);
            B.Set(ev, "clinic", clinic);
            B.SetArray(ev, "neons", neons.Cast<Object>().ToArray());
            var rumble = Source2D(root, "Grondement", st.Rumble, true);
            rumble.volume = 0f;
            B.Set(ev, "rumble", rumble);
            B.Set(ev, "gaspClip", st.Gasp);
            B.Set(ev, "creakClip", st.Creak);
            B.Set(ev, "violinClip", s.A.Screech);
            B.Set(ev, "stingerClip", st.Stinger);
            SetF(ev, "stress", 0f);
            SetB(ev, "playOnStart", true);

            if (night >= 4) BuildScreamer(s);
        }

        private static void BuildScreamer(Story s)
        {
            var st = storyAssets;
            var root = B.Child(s.Events, "Screamer", Vector3.zero);
            var figure = Instance(st.Bloody, s.Scene, root, Vector3.zero, Quaternion.identity);
            figure.name = "Patiente_Screamer";
            var sc = root.gameObject.AddComponent<Screamer>();
            B.Set(sc, "figure", figure.transform);
            var src = Source2D(root, "Cri");
            src.ignoreListenerPause = true;
            B.Set(sc, "source", src);
            B.Set(sc, "screamClip", st.Scream);
            B.Set(sc, "stingerClip", st.Stinger);
        }

        private static void BuildChase(Story s)
        {
            var st = storyAssets;
            var root = B.Child(s.Events, "Poursuite_Sortie", Vector3.zero);
            var spawn = B.Child(root, "Apparition_Gauche", ClinicOrigin + new Vector3(5.5f, 0f, -3.8f));
            var figure = Instance(st.Bloody, s.Scene, root, spawn.position, Quaternion.identity);
            figure.name = "Patiente_Parking";
            figure.SetActive(false);
            Transform Bone(string n) => figure.GetComponentsInChildren<Transform>(true).First(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"_\d+$", "") == n);

            var ev = root.gameObject.AddComponent<ChaseEvent>();
            B.Set(ev, "figure", figure.transform);
            B.Set(ev, "figureFace", FindDeep(figure.transform, "Visage"));
            B.Set(ev, "spawn", spawn);
            B.SetArray(ev, "legs", new Object[] { Bone("upperleg_l"), Bone("upperleg_r") });
            B.SetArray(ev, "arms", new Object[] { Bone("upperarm_l"), Bone("upperarm_r") });
            B.Set(ev, "rider", s.Rider);
            var steps = figure.AddComponent<AudioSource>();
            steps.playOnAwake = false; steps.spatialBlend = 1f; steps.minDistance = 4f; steps.maxDistance = 40f;
            B.Set(ev, "steps", steps);
            B.SetArray(ev, "stepClips", st.Steps.Cast<Object>().ToArray());
            B.Set(ev, "chaseLoop", Source2D(root, "Battements_Poursuite", st.Heartbeat, true));
            B.Set(ev, "violinClip", s.A.Screech);
            SetF(ev, "stress", 0f);

            // Armée en fin de service : la zone devant l'entrée ne s'active qu'à ce moment-là
            Zone(s.ZonePrefab, s.Scene, s.Zones, "Zone_Sortie_Poursuite", ClinicOrigin + new Vector3(0f, 0f, -2.4f), Quaternion.identity, new Vector3(6f, 3f, 1.6f),
                TriggerZone.LookCondition.None, null, ev);
            var zone = s.Zones.Find("Zone_Sortie_Poursuite").gameObject;
            zone.SetActive(false);
            UnityEventTools.AddBoolPersistentListener(Field(s.Tracker, "onShiftComplete"), zone.SetActive, true);
            if (FindScreamer(s) == null) BuildScreamer(s);
        }

        private static Screamer FindScreamer(Story s) => s.Events.GetComponentInChildren<Screamer>(true);

        private static UnityEvent Field(Object owner, string name)
        {
            var f = owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            for (var t = owner.GetType(); f == null && t != null; t = t.BaseType) f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            var e = (UnityEvent)f.GetValue(owner);
            if (e == null) { e = new UnityEvent(); f.SetValue(owner, e); }
            return e;
        }

        // ------------------------------------------------------------------ Sons synthétisés

        private static float[] Impact(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * 1.6f);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float thump = Mathf.Sin(2f * Mathf.PI * (48f - 18f * t) * t) * Mathf.Exp(-t * 5f);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.25f * (noise - lp);
                float crunch = lp * Mathf.Exp(-t * 9f) * (t < 0.35f ? 1f : 0.3f);
                float rattle = (rng.NextDouble() < 0.002 * Mathf.Exp(-t * 2f) ? 1f : 0f) * noise;
                s[i] = Mathf.Clamp(thump * 1.1f + crunch * 0.9f + rattle * 0.5f, -1f, 1f);
            }
            return s;
        }

        private static float[] Tone(float freq, float duration, float gain)
        {
            int rate = MowtowAudioSynth.Rate, n = (int)(rate * duration);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t / 0.02f) * Mathf.Min(1f, (duration - t) / 0.02f);
                s[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * gain;
            }
            return s;
        }

        private static float[] Beeps(float freq, int count, float on, float off)
        {
            var all = new List<float>();
            for (int k = 0; k < count; k++)
            {
                all.AddRange(Tone(freq, on, 0.35f));
                all.AddRange(new float[(int)(MowtowAudioSynth.Rate * off)]);
            }
            return all.ToArray();
        }

        private static float[] Rumble(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate, n = rate * 6;
            var s = new float[n];
            float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                a += 0.004f * (noise - a);
                b += 0.02f * (noise - b);
                float drone = Mathf.Sin(2f * Mathf.PI * 38f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 57f * t) * 0.15f;
                // Boucle sans couture : modulation entière sur 6 s, fondu aux bords
                float mod = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / 3f);
                float edge = Mathf.Min(1f, Mathf.Min(t, 6f - t) / 0.05f);
                s[i] = (a * 6f + b * 1.5f + drone) * mod * 0.6f * edge;
            }
            return s;
        }

        private static float[] Scream(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate;
            float dur = 1.3f;
            int n = (int)(rate * dur);
            var s = new float[n];
            float ph1 = 0f, ph2 = 0f, ph3 = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // Hurlement : fondamentale qui monte puis se casse, harmoniques désaccordées, souffle rauque
                float f = 520f + 380f * Mathf.Sin(Mathf.Min(1f, t / 0.25f) * Mathf.PI * 0.5f) - 160f * Mathf.Max(0f, t - 0.8f) + 25f * Mathf.Sin(t * 47f);
                ph1 += f / rate; ph2 += f * 1.51f / rate; ph3 += f * 2.03f / rate;
                float saw = (ph1 % 1f) * 2f - 1f;
                float tone = saw * 0.5f + Mathf.Sin(2f * Mathf.PI * ph2) * 0.3f + Mathf.Sin(2f * Mathf.PI * ph3) * 0.25f;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (noise - lp);
                float env = Mathf.Min(1f, t / 0.02f) * Mathf.Clamp01((dur - t) / 0.35f);
                float x = (tone * 0.8f + lp * 0.6f) * env * 1.8f;
                s[i] = (float)System.Math.Tanh(x) * 0.95f;
            }
            return s;
        }

        private static float[] Gasp(int seed)
        {
            var rng = new Random(seed);
            int rate = MowtowAudioSynth.Rate;
            float dur = 0.75f;
            int n = (int)(rate * dur);
            var s = new float[n];
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float k = 0.12f + 0.25f * Mathf.Clamp01(t / 0.3f); // le souffle s'éclaircit en montant
                lp += k * (noise - lp);
                hp = 0.92f * (hp + lp - prev); prev = lp;
                float env = Mathf.Pow(Mathf.Clamp01(t / 0.08f), 0.5f) * Mathf.Clamp01((dur - t) / 0.3f);
                float rasp = 1f + 0.6f * Mathf.Sin(2f * Mathf.PI * 95f * t);
                s[i] = hp * env * rasp * 1.6f;
            }
            return s;
        }
    }
}
