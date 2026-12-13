using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mowtow.Care;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using Mowtow.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Object = UnityEngine.Object;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Jalon J3 : l'horreur. Sons, profil de post-process « stress », prefabs (StressManager, Porte,
    /// Moniteur cardiaque, TriggerZone, carton titre) et la scène HorrorTest : la salle de CareTest,
    /// avec un couloir, une porte et un petit scénario d'événements câblés dans l'Inspector.
    /// </summary>
    public static class MowtowJ3Builder
    {
        private const string Root = "Assets/_Game";
        private const string AudioDir = Root + "/Audio/Placeholder/Horror";
        private const string PrefabDir = Root + "/Prefabs/Horror";
        private const string SourceScene = Root + "/Scenes/CareTest.unity";
        private const string ScenePath = Root + "/Scenes/HorrorTest.unity";

        // Porte de la salle, dans le mur sud (z = -5.1)
        private static readonly Vector3 DoorPos = new Vector3(0.95f, 0f, -5.1f);
        private const float DoorHalf = 0.57f;

        [MenuItem("Mowtow/Builders/J3 - Construire horreur + HorrorTest")]
        public static void BuildFromMenu()
        {
            bool overwrite = !File.Exists(ScenePath) ||
                EditorUtility.DisplayDialog("Mowtow J3", "La scène HorrorTest existe déjà. La reconstruire ?", "Reconstruire", "Assets seulement");
            Build(overwrite);
        }

        public static void Build(bool rebuildScene)
        {
            Directory.CreateDirectory(AudioDir);
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();

            var a = BuildAudio();
            var profile = BuildStressProfile();
            var stress = BuildStressManagerPrefab(a, profile);
            var door = BuildDoorPrefab(a);
            var monitor = BuildMonitorPrefab(a);
            var zone = BuildTriggerZonePrefab();
            var card = BuildTitleCardPrefab();
            AssetDatabase.SaveAssets();

            if (rebuildScene) BuildScene(a, stress, door, monitor, zone, card);
            Debug.Log("[Mowtow] J3 construit.");
        }

        // ------------------------------------------------------------------ Audio

        private class A
        {
            public AudioClip Tinnitus, Breath, Heart, Creak, Close, Slam, Locked, NeonPop, Beep, Flatline, Stinger, Knock;
        }

        private static A BuildAudio()
        {
            var loops = new HashSet<string> { "loop_tinnitus", "loop_breath_panic", "loop_heartbeat_inner", "loop_monitor_flatline" };
            var defs = new (string name, float[] data)[]
            {
                ("loop_tinnitus", MowtowHorrorSynth.TinnitusLoop()),
                ("loop_breath_panic", MowtowHorrorSynth.BreathLoop(41)),
                ("loop_heartbeat_inner", MowtowHorrorSynth.HeartbeatLoop()),
                ("sfx_door_creak", MowtowHorrorSynth.DoorCreak(42)),
                ("sfx_door_close", MowtowHorrorSynth.DoorClose(43)),
                ("sfx_door_slam", MowtowHorrorSynth.DoorSlam(44)),
                ("sfx_door_locked", MowtowHorrorSynth.DoorLocked(45)),
                ("sfx_neon_pop", MowtowHorrorSynth.NeonPop(46)),
                ("sfx_monitor_beep", MowtowHorrorSynth.MonitorBeep()),
                ("loop_monitor_flatline", MowtowHorrorSynth.FlatlineLoop()),
                ("sfx_stinger_low", MowtowHorrorSynth.Stinger(47)),
                ("sfx_knock_wall", MowtowHorrorSynth.Knock(48)),
            };
            foreach (var d in defs) MowtowAudioSynth.WriteWav($"{AudioDir}/{d.name}.wav", d.data);
            AssetDatabase.Refresh();
            foreach (var d in defs) B.ConfigureClip($"{AudioDir}/{d.name}.wav", loops.Contains(d.name));

            AudioClip L(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{n}.wav");
            return new A
            {
                Tinnitus = L("loop_tinnitus"), Breath = L("loop_breath_panic"), Heart = L("loop_heartbeat_inner"),
                Creak = L("sfx_door_creak"), Close = L("sfx_door_close"), Slam = L("sfx_door_slam"), Locked = L("sfx_door_locked"),
                NeonPop = L("sfx_neon_pop"), Beep = L("sfx_monitor_beep"), Flatline = L("loop_monitor_flatline"),
                Stinger = L("sfx_stinger_low"), Knock = L("sfx_knock_wall"),
            };
        }

        // ------------------------------------------------------------------ Post-process du stress

        /// <summary>Profil appliqué par-dessus le profil par défaut, avec un poids = stress.</summary>
        private static VolumeProfile BuildStressProfile()
        {
            string path = Root + "/Settings/VP_Mowtow_Stress.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            // Reconstruit à chaque passage pour que les réglages du builder fassent foi
            foreach (var c in profile.components.ToArray())
            {
                profile.components.Remove(c);
                Object.DestroyImmediate(c, true);
            }

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.75f);
            vignette.color.Override(B.Hex("1A0506"));

            var chroma = Add<ChromaticAberration>(profile);
            chroma.intensity.Override(1f);

            var grain = Add<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium4);
            grain.intensity.Override(0.45f);
            grain.response.Override(0.5f);

            var lens = Add<LensDistortion>(profile);
            lens.intensity.Override(-0.32f);
            lens.scale.Override(1.06f);

            var color = Add<ColorAdjustments>(profile);
            color.saturation.Override(-65f);
            color.contrast.Override(18f);
            color.postExposure.Override(0.1f);
            color.colorFilter.Override(new Color(1f, 0.9f, 0.9f));

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T c = profile.Add<T>();
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ------------------------------------------------------------------ Prefabs

        private static GameObject BuildStressManagerPrefab(A a, VolumeProfile profile)
        {
            var root = new GameObject("StressManager");
            var volGo = B.Child(root.transform, "StressVolume", Vector3.zero).gameObject;
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 0f;
            vol.sharedProfile = profile;

            AudioSource Loop(string name, AudioClip clip)
            {
                var src = B.Child(root.transform, name, Vector3.zero).gameObject.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.playOnAwake = true; src.volume = 0f; src.spatialBlend = 0f;
                return src;
            }
            var tinnitus = Loop("Tinnitus", a.Tinnitus);
            // Respiration de panique retirée (trop présente) : la source reste pour pouvoir y remettre un son
            var breath = Loop("Breathing", null);
            var heart = Loop("Heartbeat", a.Heart);
            var shots = B.Child(root.transform, "OneShots", Vector3.zero).gameObject.AddComponent<AudioSource>();
            shots.playOnAwake = false; shots.spatialBlend = 0f;

            var sm = root.AddComponent<StressManager>();
            B.Set(sm, "stressVolume", vol);
            B.Set(sm, "tinnitus", tinnitus);
            B.Set(sm, "breathing", breath);
            B.Set(sm, "heartbeat", heart);
            B.Set(sm, "oneShots", shots);
            B.Set(sm, "spikeThump", AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/Care/sfx_bp_heartbeat.wav"));
            // Bruits imaginaires : source 3D que le StressManager déplace autour de la joueuse
            var hallu = B.Child(root.transform, "Hallucinations", Vector3.zero).gameObject.AddComponent<AudioSource>();
            hallu.playOnAwake = false; hallu.spatialBlend = 1f; hallu.minDistance = 1.5f; hallu.maxDistance = 14f;
            hallu.rolloffMode = AudioRolloffMode.Linear;
            B.Set(sm, "hallucinationSource", hallu);
            B.SetArray(sm, "hallucinations", new Object[] { a.Knock, a.Creak, a.Knock, a.NeonPop, a.Close });
            return B.SavePrefab(root, PrefabDir + "/StressManager.prefab");
        }

        private static GameObject BuildDoorPrefab(A a)
        {
            var wood = B.Mat("M_DoorPanel", B.Hex("7C948A"), 0.3f);
            var frameMat = B.Mat("M_DoorFrame", B.Hex("8C9496"), 0.55f, 0.6f);
            var chrome = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Chrome.mat");
            var dark = B.Mat("M_DoorWindow", B.Hex("0B1114"), 0.95f);
            var plate = B.Mat("M_KickPlate", B.Hex("9AA0A6"), 0.7f, 0.9f);

            var root = new GameObject("Door");
            // Huisserie
            B.Box(root.transform, "Jamb_L", new Vector3(-DoorHalf + 0.035f, 1.07f, 0f), new Vector3(0.07f, 2.14f, 0.26f), frameMat, true);
            B.Box(root.transform, "Jamb_R", new Vector3(DoorHalf - 0.035f, 1.07f, 0f), new Vector3(0.07f, 2.14f, 0.26f), frameMat, true);
            B.Box(root.transform, "Head", new Vector3(0f, 2.17f, 0f), new Vector3(DoorHalf * 2f, 0.07f, 0.26f), frameMat, true);

            // Battant sur charnière (côté gauche) ; il s'ouvre vers -Z
            var hinge = B.Child(root.transform, "Hinge", new Vector3(-DoorHalf + 0.075f, 0f, 0f));
            var leaf = B.Box(hinge, "Leaf", new Vector3(0.495f, 1.065f, 0f), new Vector3(0.99f, 2.09f, 0.045f), wood, true);
            leaf.isStatic = false;
            B.Box(hinge, "Window", new Vector3(0.495f, 1.55f, 0f), new Vector3(0.28f, 0.42f, 0.05f), dark, false);
            B.Box(hinge, "KickPlate_A", new Vector3(0.495f, 0.15f, 0.024f), new Vector3(0.95f, 0.26f, 0.004f), plate, false);
            B.Box(hinge, "KickPlate_B", new Vector3(0.495f, 0.15f, -0.024f), new Vector3(0.95f, 0.26f, 0.004f), plate, false);
            foreach (float z in new[] { 0.045f, -0.045f })
            {
                B.Box(hinge, "Handle", new Vector3(0.88f, 1.02f, z), new Vector3(0.14f, 0.022f, 0.022f), chrome, false);
                B.Box(hinge, "Rose", new Vector3(0.93f, 1.02f, z * 0.7f), new Vector3(0.05f, 0.07f, 0.012f), chrome, false);
            }
            for (int i = 0; i < 3; i++)
                B.Box(hinge, "Knuckle", new Vector3(-0.005f, 0.3f + i * 0.75f, 0f), new Vector3(0.02f, 0.1f, 0.02f), chrome, false);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1.5f; src.maxDistance = 25f;

            var door = root.AddComponent<Door>();
            B.Set(door, "promptText", "Porte");
            B.Set(door, "hinge", hinge);
            B.Set(door, "source", src);
            B.Set(door, "openClip", a.Creak);
            B.Set(door, "closeClip", a.Close);
            B.Set(door, "slamClip", a.Slam);
            B.Set(door, "lockedClip", a.Locked);
            var hl = root.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", new Object[] { leaf.GetComponent<Renderer>() });
            return B.SavePrefab(root, PrefabDir + "/Door.prefab");
        }

        private static GameObject BuildMonitorPrefab(A a)
        {
            var body = B.Mat("M_MonitorBody", B.Hex("2A2E32"), 0.4f);
            var chrome = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Chrome.mat");
            var screenMat = B.Mat("M_MonitorScreen", B.Hex("06100B"), 0.9f, 0f, B.Hex("2E8A4A") * 0.3f);
            var traceMat = B.Mat("M_MonitorTrace", B.Hex("2E8A4A"), 0.5f, 0f, B.Hex("5BE08A") * 1.5f);

            var root = new GameObject("HeartMonitor");
            // Pied roulant
            B.Box(root.transform, "Base", new Vector3(0, 0.04f, 0), new Vector3(0.45f, 0.04f, 0.45f), chrome, false);
            P(root.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0, 0.56f, 0), new Vector3(0.03f, 0.52f, 0.03f), chrome);
            var head = B.Child(root.transform, "Head", new Vector3(0, 1.2f, 0));
            B.Box(head, "Case", Vector3.zero, new Vector3(0.36f, 0.27f, 0.13f), body, true).isStatic = false;
            var screen = B.Box(head, "Screen", new Vector3(-0.02f, 0.01f, -0.066f), new Vector3(0.26f, 0.19f, 0.004f), screenMat, false);
            screen.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Tracé figé de l'ECG + le spot qui saute
            B.Box(head, "Baseline", new Vector3(-0.02f, -0.01f, -0.069f), new Vector3(0.22f, 0.003f, 0.001f), traceMat, false);
            var blip = B.Box(head, "Blip", new Vector3(0.07f, -0.01f, -0.0695f), new Vector3(0.008f, 0.008f, 0.001f), traceMat, false).transform;
            for (int i = 0; i < 3; i++)
                B.Box(head, "Spike", new Vector3(-0.1f + i * 0.07f, 0.008f, -0.069f), new Vector3(0.003f, 0.04f, 0.001f), traceMat, false);

            var readGo = new GameObject("Readout", typeof(RectTransform));
            readGo.transform.SetParent(head, false);
            readGo.transform.localPosition = new Vector3(0.14f, 0.05f, -0.07f);
            var read = readGo.AddComponent<TextMeshPro>();
            ((RectTransform)readGo.transform).sizeDelta = new Vector2(0.07f, 0.05f);
            read.text = "72"; read.fontSize = 0.45f; read.color = new Color(0.45f, 0.95f, 0.6f); read.alignment = TextAlignmentOptions.Center;
            var tagGo = new GameObject("Label", typeof(RectTransform));
            tagGo.transform.SetParent(head, false);
            tagGo.transform.localPosition = new Vector3(0.14f, 0.095f, -0.07f);
            var tag = tagGo.AddComponent<TextMeshPro>();
            ((RectTransform)tagGo.transform).sizeDelta = new Vector2(0.07f, 0.02f);
            tag.text = "FC  bpm"; tag.fontSize = 0.12f; tag.color = new Color(0.45f, 0.95f, 0.6f, 0.7f); tag.alignment = TextAlignmentOptions.Center;

            var src = head.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1f; src.maxDistance = 14f; src.volume = 0.5f;
            var flat = B.Child(head, "Flatline", Vector3.zero).gameObject.AddComponent<AudioSource>();
            flat.clip = a.Flatline; flat.loop = true; flat.playOnAwake = true; flat.volume = 0f;
            flat.spatialBlend = 1f; flat.minDistance = 1f; flat.maxDistance = 16f;

            var mon = root.AddComponent<HeartMonitor>();
            B.Set(mon, "source", src);
            B.Set(mon, "beepClip", a.Beep);
            B.Set(mon, "flatlineSource", flat);
            B.Set(mon, "screen", screen.GetComponent<Renderer>());
            B.Set(mon, "readout", read);
            B.Set(mon, "blip", blip);
            return B.SavePrefab(root, PrefabDir + "/HeartMonitor.prefab");
        }

        private static GameObject BuildTriggerZonePrefab()
        {
            var root = new GameObject("TriggerZone") { layer = 2 };
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f, 2f, 1f);
            box.center = new Vector3(0f, 1f, 0f);
            root.AddComponent<TriggerZone>();
            return B.SavePrefab(root, PrefabDir + "/TriggerZone.prefab");
        }

        private static GameObject BuildTitleCardPrefab()
        {
            var root = new GameObject("TitleCard", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            var bg = Stretch(root.transform, "Background");
            var bgGroup = bg.gameObject.AddComponent<CanvasGroup>();
            bgGroup.blocksRaycasts = false; bgGroup.alpha = 0f;
            var img = bg.gameObject.AddComponent<Image>();
            img.color = Color.black; img.raycastTarget = false;

            var txt = Stretch(root.transform, "Text");
            var txtGroup = txt.gameObject.AddComponent<CanvasGroup>();
            txtGroup.blocksRaycasts = false; txtGroup.alpha = 0f;
            var title = Text(txt, "Title", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 10), new Vector2(0, 110), 64, B.DirtyWhite);
            title.characterSpacing = 24f;
            var subtitle = Text(txt, "Subtitle", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -60), new Vector2(0, 0), 28, B.ClinicNeon);
            subtitle.characterSpacing = 10f;

            var card = root.AddComponent<TitleCard>();
            B.Set(card, "background", bgGroup);
            B.Set(card, "textGroup", txtGroup);
            B.Set(card, "title", title);
            B.Set(card, "subtitle", subtitle);
            return B.SavePrefab(root, Root + "/Prefabs/UI/TitleCard.prefab");
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        private static TMP_Text Text(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, float size, Color c)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = offMin; r.offsetMax = offMax;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            return t;
        }

        // ------------------------------------------------------------------ Scène HorrorTest

        private static void BuildScene(A a, GameObject stressPrefab, GameObject doorPrefab, GameObject monitorPrefab, GameObject zonePrefab, GameObject cardPrefab)
        {
            if (!File.Exists(SourceScene)) { Debug.LogError("[Mowtow] J3 : CareTest introuvable, lance d'abord le builder J2."); return; }
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.CopyAsset(SourceScene, ScenePath);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var env = Find("--- ENVIRONNEMENT ---").transform;
            var lighting = Find("--- LUMIÈRES ---").transform;
            var gameplay = Find("--- GAMEPLAY ---").transform;
            var horror = new GameObject("--- HORREUR ---").transform;
            var wall = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_ClinicWall.mat");
            var floor = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_ClinicLino.mat");
            var ceiling = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_ClinicCeiling.mat");
            var curtain = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_Curtain.mat");

            // --- Mur sud percé d'une porte, et couloir derrière
            Object.DestroyImmediate(FindChild(env, "Wall_S"));
            foreach (Transform t in env.Cast<Transform>().ToArray())
                if (t.name == "Wainscot" && t.position.z < 0f) Object.DestroyImmediate(t.gameObject);
            float x0 = DoorPos.x - DoorHalf, x1 = DoorPos.x + DoorHalf;
            Span(env, "Wall_S_West", -5.2f, x0, 0f, 3f, -5.1f, 0.2f, wall, true);
            Span(env, "Wall_S_East", x1, 5.2f, 0f, 3f, -5.1f, 0.2f, wall, true);
            Span(env, "Wall_S_Lintel", x0, x1, 2.2f, 3f, -5.1f, 0.2f, wall, true);
            Span(env, "Wainscot_West", -5f, x0, 0f, 0.9f, -4.99f, 0.02f, curtain, false);
            Span(env, "Wainscot_East", x1, 5f, 0f, 0.9f, -4.99f, 0.02f, curtain, false);

            var corridor = new GameObject("Corridor").transform;
            corridor.SetParent(env);
            float cx = DoorPos.x;
            B.Box(corridor, "Floor", new Vector3(cx, -0.1f, -7.65f), new Vector3(2.2f, 0.2f, 5.1f), floor, true);
            B.Box(corridor, "Ceiling", new Vector3(cx, 3.1f, -7.65f), new Vector3(2.2f, 0.2f, 5.1f), ceiling, true);
            B.Box(corridor, "Wall_W", new Vector3(cx - 1f, 1.5f, -7.65f), new Vector3(0.2f, 3f, 5.1f), wall, true);
            B.Box(corridor, "Wall_E", new Vector3(cx + 1f, 1.5f, -7.65f), new Vector3(0.2f, 3f, 5.1f), wall, true);
            B.Box(corridor, "Wall_End", new Vector3(cx, 1.5f, -10.1f), new Vector3(2.2f, 3f, 0.2f), wall, true);
            B.Box(corridor, "Wainscot_W", new Vector3(cx - 0.89f, 0.45f, -7.65f), new Vector3(0.02f, 0.9f, 4.9f), curtain, false);
            B.Box(corridor, "Wainscot_E", new Vector3(cx + 0.89f, 0.45f, -7.65f), new Vector3(0.02f, 0.9f, 4.9f), curtain, false);

            var door = Instance(doorPrefab, scene, env, DoorPos, Quaternion.identity).GetComponent<Door>();
            SetB(door, "startOpen", true);

            var neonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/World/NeonTube.prefab");
            var corridorNeon = Instance(neonPrefab, scene, lighting, new Vector3(cx, 2.97f, -7.4f), Quaternion.identity).GetComponent<NeonLight>();
            corridorNeon.name = "NeonTube_Couloir";
            SetF(corridorNeon, "flickerAmount", 0.35f);

            // --- Moniteur cardiaque scripté, au chevet du lit 1
            Object.DestroyImmediate(Find("HeartMonitor"));
            var monitor = Instance(monitorPrefab, scene, gameplay, new Vector3(-1.25f, 0f, 3.75f), Quaternion.Euler(0f, 35f, 0f)).GetComponent<HeartMonitor>();

            // --- Joueur, stress, carton
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            player.transform.SetPositionAndRotation(new Vector3(cx, 0f, -9.3f), Quaternion.identity);
            var cam = player.GetComponentInChildren<Camera>();
            var interactor = player.GetComponentInChildren<PlayerInteractor>();

            var stress = Instance(stressPrefab, scene, horror, Vector3.zero, Quaternion.identity).GetComponent<StressManager>();
            B.Set(stress, "shaker", player.GetComponentInChildren<CameraShaker>());
            B.Set(stress, "fovKick", player.GetComponentInChildren<FovKick>());
            B.Set(stress, "sway", player.GetComponentInChildren<CameraSway>());
            SetF(stress, "baseline", 0.12f);
            var card = Instance(cardPrefab, scene, gameplay, Vector3.zero, Quaternion.identity).GetComponent<TitleCard>();

            // --- Ce qu'il y a dans la salle
            var neons = lighting.GetComponentsInChildren<NeonLight>().Where(n => n != corridorNeon).ToArray();
            NeonLight centerNeon = neons.OrderBy(n => n.transform.position.sqrMagnitude).First();
            var bed1 = Find("Care_Vitals");
            var patient = bed1.GetComponentInChildren<PatientBreathing>();
            var head = FindDeep(bed1.transform, "HeadPivot");
            var roomTone = Find("Ambience_RoomTone").GetComponent<AudioSource>();

            var knockGo = B.Child(horror, "Son_FondCouloir", new Vector3(cx, 1.3f, -9.95f)).gameObject;
            var knockSrc = knockGo.AddComponent<AudioSource>();
            knockSrc.playOnAwake = false; knockSrc.spatialBlend = 1f; knockSrc.minDistance = 1f; knockSrc.maxDistance = 20f;

            var stressSrc = B.Child(head, "StressSource", Vector3.zero).gameObject.AddComponent<StressSource>();
            SetF(stressSrc, "radius", 2.4f);
            SetF(stressSrc, "stressPerSecond", 0.05f);

            // --- Événements (un GameObject par événement, réglables dans l'Inspector)
            var events = new GameObject("Evenements").transform;
            events.SetParent(horror);

            var knock = Ev<SoundEvent>(events, "Coups_FondCouloir", 0.12f, null, 0f, 0.4f);
            B.Set(knock, "source", knockSrc);
            B.SetArray(knock, "clips", new Object[] { a.Knock });

            // Aucun « boom » (stinger) sur les événements : le claquement de la porte suffit
            var slam = Ev<DoorEvent>(events, "Porte_Claque", 0.25f, null, 0f);
            B.Set(slam, "door", door);
            var reopen = Ev<DoorEvent>(events, "Porte_Rouvre", -0.05f, null, 0f);
            B.Set(reopen, "door", door);
            SetI(reopen, "action", (int)DoorEvent.Action.Open);

            var desync = Ev<MonitorEvent>(events, "Moniteur_Arythmie", 0.12f, null, 0f, 1.2f);
            B.Set(desync, "monitor", monitor);
            SetF(desync, "duration", 9f);
            var flat = Ev<MonitorEvent>(events, "Moniteur_Asystolie", 0.3f, null, 0f);
            B.Set(flat, "monitor", monitor);
            SetI(flat, "mode", (int)HeartMonitor.Mode.Flatline);
            SetF(flat, "duration", 4f);

            var stare = Ev<PatientEvent>(events, "Patiente_Regard", 0.3f, null, 0f);
            B.Set(stare, "patient", patient);
            SetI(stare, "action", (int)PatientEvent.Action.Stare);
            SetF(stare, "hold", 5f);
            var panic = Ev<PatientEvent>(events, "Patiente_Panique", 0.2f, null, 0f);
            B.Set(panic, "patient", patient);
            SetI(panic, "action", (int)PatientEvent.Action.Panic);
            SetF(panic, "blendIn", 1.5f);
            SetF(panic, "hold", 6f);
            var freeze = Ev<PatientEvent>(events, "Patiente_Immobile", 0.15f, null, 0f);
            B.Set(freeze, "patient", patient);
            SetF(freeze, "blendIn", 0.8f);
            SetF(freeze, "hold", 6f);

            var neonDie = Ev<NeonEvent>(events, "Neon_Agonie", 0.2f, null, 0f);
            B.SetArray(neonDie, "neons", new Object[] { centerNeon });
            SetI(neonDie, "action", (int)NeonEvent.Action.Die);
            B.Set(neonDie, "popClip", a.NeonPop);
            var neonRevive = Ev<NeonEvent>(events, "Neon_Rallumage", -0.05f, null, 0f, 7f);
            B.SetArray(neonRevive, "neons", new Object[] { centerNeon });
            SetI(neonRevive, "action", (int)NeonEvent.Action.Revive);
            Hook(neonDie, "onFinished", neonRevive);

            var crisis = Ev<NeonEvent>(events, "Neons_Crise", 0.35f, null, 0f);
            B.SetArray(crisis, "neons", neons.Concat(new[] { corridorNeon }).Cast<Object>().ToArray());
            SetF(crisis, "duration", 2.2f);
            SetF(crisis, "stagger", 0.06f);

            var silence = Ev<SilenceEvent>(events, "Silence", 0f, null, 0f);
            B.SetArray(silence, "sources", new Object[] { roomTone, monitor.GetComponentInChildren<AudioSource>() }
                .Concat(neons.Concat(new[] { corridorNeon }).Select(n => (Object)n.GetComponent<AudioSource>())).ToArray());
            Hook(crisis, "onFinished", silence);

            var shiftEnd = Ev<ShiftEndEvent>(events, "FinDeGarde", 0f, null, 0f, 1f);
            B.Set(shiftEnd, "card", card);
            B.Set(shiftEnd, "lastScare", crisis);
            B.Set(shiftEnd, "player", player);
            B.Set(shiftEnd, "interactor", interactor);
            var tracker = Object.FindAnyObjectByType<ShiftTracker>();
            Hook(tracker, "onShiftComplete", shiftEnd);

            // --- Zones de déclenchement
            var zones = new GameObject("Zones").transform;
            zones.SetParent(horror);
            Zone(zonePrefab, scene, zones, "Zone_Couloir", new Vector3(cx, 0f, -7.4f), new Vector3(1.8f, 2f, 0.8f),
                TriggerZone.LookCondition.LookingAway, knockGo.transform, knock);
            Zone(zonePrefab, scene, zones, "Zone_EntreeSalle", new Vector3(cx, 0f, -3.9f), new Vector3(3.2f, 2f, 1.4f),
                TriggerZone.LookCondition.LookingAway, door.transform, slam);
            Zone(zonePrefab, scene, zones, "Zone_Lit1", new Vector3(-2.5f, 0f, 1.5f), new Vector3(3f, 2f, 1.8f),
                TriggerZone.LookCondition.LookingAway, head, stare);
            Zone(zonePrefab, scene, zones, "Zone_CentreSalle", new Vector3(0.3f, 0f, 0f), new Vector3(2.2f, 2f, 2.2f),
                TriggerZone.LookCondition.None, null, neonDie, desync);

            // --- Touches de test
            var debug = B.Child(horror, "HorrorDebugKeys", Vector3.zero).gameObject.AddComponent<HorrorDebugKeys>();
            var binds = new (Key key, HorrorEvent e)[]
            {
                (Key.F1, slam), (Key.F2, reopen), (Key.F3, desync), (Key.F4, flat), (Key.F5, stare), (Key.F6, panic),
                (Key.F7, freeze), (Key.F8, neonDie), (Key.F9, crisis), (Key.F10, knock), (Key.F11, silence), (Key.F12, shiftEnd),
            };
            var so = new SerializedObject(debug);
            var arr = so.FindProperty("bindings");
            arr.arraySize = binds.Length;
            for (int i = 0; i < binds.Length; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("key").intValue = (int)binds[i].key;
                el.FindPropertyRelative("horrorEvent").objectReferenceValue = binds[i].e;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Helpers de scène

        private static T Ev<T>(Transform parent, string name, float stress, AudioClip stinger, float shake, float delay = 0f) where T : HorrorEvent
        {
            var e = new GameObject(name).AddComponent<T>();
            e.transform.SetParent(parent, false);
            SetF(e, "stress", stress);
            SetF(e, "shake", shake);
            SetF(e, "delay", delay);
            if (stinger != null) B.Set(e, "stinger", stinger);
            return e;
        }

        private static void Zone(GameObject prefab, Scene scene, Transform parent, string name, Vector3 pos, Vector3 size,
            TriggerZone.LookCondition look, Transform lookTarget, params HorrorEvent[] events)
        {
            var go = Instance(prefab, scene, parent, pos, Quaternion.identity);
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

        /// <summary>Pan de mur entre deux X (mur orienté selon X).</summary>
        private static void Span(Transform parent, string name, float xa, float xb, float ya, float yb, float z, float depth, Material mat, bool collider)
        {
            B.Box(parent, name, new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, z), new Vector3(xb - xa, yb - ya, depth), mat, collider);
        }

        private static GameObject Find(string name)
        {
            var go = GameObject.Find(name);
            if (go == null) throw new InvalidOperationException($"[Mowtow] J3 : objet « {name} » introuvable dans CareTest.");
            return go;
        }

        private static GameObject FindChild(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t == null) throw new InvalidOperationException($"[Mowtow] J3 : « {parent.name}/{name} » introuvable.");
            return t.gameObject;
        }

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static GameObject P(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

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
