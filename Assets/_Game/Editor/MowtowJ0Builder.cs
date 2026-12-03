using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mowtow.Audio;
using Mowtow.Feel;
using Mowtow.Interaction;
using Mowtow.Player;
using Mowtow.UI;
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

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Outil d'éditeur du jalon J0 : génère UNE FOIS les assets (matériaux, sons placeholder, prefabs,
    /// post-process) et la scène Sandbox. Le résultat est un ensemble de prefabs et de GameObjects
    /// normaux, modifiables à la main ensuite. Rien n'est instancié au runtime.
    /// </summary>
    public static class MowtowJ0Builder
    {
        private const string Root = "Assets/_Game";
        private const string AudioDir = Root + "/Audio/Placeholder";
        private const string MatDir = Root + "/Art/Materials";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const string SettingsDir = Root + "/Settings";
        private const string DataDir = Root + "/Data";
        private const string SandboxPath = SceneDir + "/Sandbox.unity";

        // Art bible — palette
        public static readonly Color NightTeal = Hex("0E1A24");
        public static readonly Color ClinicNeon = Hex("B8D8C0");
        public static readonly Color DirtyWhite = Hex("D9D4C7");
        public static readonly Color DarkBlood = Hex("7A1414");
        public static readonly Color HeadlightWarm = Hex("FFD27A");
        public static readonly Color YamahaBlue = Hex("1E3FAF");

        [MenuItem("Mowtow/Builders/J0 - Construire assets + Sandbox")]
        public static void BuildFromMenu()
        {
            bool overwrite = !File.Exists(SandboxPath) ||
                EditorUtility.DisplayDialog("Mowtow J0", "La scène Sandbox existe déjà. La reconstruire (écrase la scène) ?", "Reconstruire", "Assets seulement");
            Build(overwrite);
        }

        public static void Build(bool rebuildScene)
        {
            EnsureFolders();
            var audio = BuildAudio();
            var surface = BuildSurface(audio);
            var mats = BuildMaterials();
            BuildRetroScreen();
            var profile = BuildVolumeProfile();

            GameObject player = BuildPlayerPrefab(surface);
            GameObject neon = BuildNeonPrefab(mats, audio);
            GameObject lightSwitch = BuildLightSwitchPrefab(mats, audio);
            GameObject medkit = BuildMedKitPrefab(mats, audio);

            AssetDatabase.SaveAssets();

            if (rebuildScene)
                BuildSandboxScene(player, neon, lightSwitch, medkit, mats, profile, surface, audio);

            Debug.Log("[Mowtow] J0 construit.");
        }

        // ------------------------------------------------------------------ Dossiers

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                AudioDir, MatDir, Root + "/Art/Shaders", Root + "/Art/Models", Root + "/Art/Textures",
                PrefabDir + "/Player", PrefabDir + "/Interactables", PrefabDir + "/World",
                SceneDir, SettingsDir, DataDir + "/Surfaces", Root + "/Audio/Music", Root + "/Audio/SFX",
            };
            foreach (string d in dirs) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ Audio

        private class AudioSet
        {
            public AudioClip[] Footsteps;
            public AudioClip Landing;
            public AudioClip Click;
            public AudioClip SoftInteract;
            public AudioClip NeonBuzz;
            public AudioClip RoomTone;
        }

        private static AudioSet BuildAudio()
        {
            var paths = new List<string>();
            for (int i = 0; i < 5; i++)
                paths.Add(Wav($"sfx_footstep_concrete_{i + 1:00}", MowtowAudioSynth.Footstep(100 + i)));
            string land = Wav("sfx_land_concrete_01", MowtowAudioSynth.Landing(7));
            string click = Wav("sfx_switch_click", MowtowAudioSynth.SwitchClick(3));
            string soft = Wav("sfx_interact_soft", MowtowAudioSynth.SoftInteract(11));
            string buzz = Wav("amb_neon_buzz_loop", MowtowAudioSynth.NeonBuzz(5));
            string room = Wav("amb_room_tone_loop", MowtowAudioSynth.RoomTone(9));
            AssetDatabase.Refresh();

            foreach (string p in paths.Concat(new[] { land, click, soft })) ConfigureClip(p, false);
            ConfigureClip(buzz, true);
            ConfigureClip(room, true);

            return new AudioSet
            {
                Footsteps = paths.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray(),
                Landing = AssetDatabase.LoadAssetAtPath<AudioClip>(land),
                Click = AssetDatabase.LoadAssetAtPath<AudioClip>(click),
                SoftInteract = AssetDatabase.LoadAssetAtPath<AudioClip>(soft),
                NeonBuzz = AssetDatabase.LoadAssetAtPath<AudioClip>(buzz),
                RoomTone = AssetDatabase.LoadAssetAtPath<AudioClip>(room),
            };
        }

        private static string Wav(string name, float[] samples)
        {
            string path = $"{AudioDir}/{name}.wav";
            MowtowAudioSynth.WriteWav(path, samples);
            return path;
        }

        internal static void ConfigureClip(string path, bool loop)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static SurfaceData BuildSurface(AudioSet audio)
        {
            string path = DataDir + "/Surfaces/Surface_Concrete.asset";
            var data = AssetDatabase.LoadAssetAtPath<SurfaceData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<SurfaceData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.footstepClips = audio.Footsteps;
            data.landingClips = new[] { audio.Landing };
            data.volume = 0.55f;
            data.pitchRange = new Vector2(0.9f, 1.08f);
            EditorUtility.SetDirty(data);
            return data;
        }

        // ------------------------------------------------------------------ Matériaux

        private class Mats
        {
            public Material Concrete, Wall, Metal, Wood, MedRed, White, Neon, Dark, Yamaha;
        }

        private static Mats BuildMaterials()
        {
            return new Mats
            {
                Concrete = Mat("M_Concrete", Hex("4A4F52"), 0.12f),
                Wall = Mat("M_WallPaint", DirtyWhite * 0.85f, 0.2f),
                Metal = Mat("M_Metal", Hex("8A9096"), 0.45f, 0.6f),
                Wood = Mat("M_Wood", Hex("5A3E2B"), 0.15f),
                MedRed = Mat("M_MedRed", DarkBlood * 1.3f, 0.3f),
                White = Mat("M_White", DirtyWhite, 0.25f),
                Dark = Mat("M_Dark", Hex("1C1F22"), 0.2f),
                Yamaha = Mat("M_YamahaBlue", YamahaBlue, 0.6f, 0.3f),
                Neon = Mat("M_NeonTube", ClinicNeon, 0.5f, 0f, ClinicNeon * 2.5f),
            };
        }

        internal static Material Mat(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Rendu

        private static void BuildRetroScreen()
        {
            string matPath = MatDir + "/M_RetroScreen.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Mowtow/RetroScreen"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            foreach (string rendererPath in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                if (data == null || data.rendererFeatures.Any(f => f != null && f.name == "RetroScreen")) continue;

                var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "RetroScreen";
                feature.passMaterial = mat;
                feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                feature.fetchColorBuffer = true;
                feature.requirements = ScriptableRenderPassInput.None;

                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(data);
            }
        }

        internal static VolumeProfile BuildVolumeProfile()
        {
            string path = SettingsDir + "/VP_Mowtow_Default.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tonemap = Add<Tonemapping>(profile);
            tonemap.mode.value = TonemappingMode.ACES;

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.value = 0.35f;
            color.contrast.value = 14f;
            color.saturation.value = -22f;
            color.colorFilter.value = new Color(0.93f, 1f, 1f);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.value = 0.85f;
            bloom.intensity.value = 0.55f;
            bloom.scatter.value = 0.65f;

            var vignette = Add<Vignette>(profile);
            vignette.intensity.value = 0.38f;
            vignette.smoothness.value = 0.45f;

            var grain = Add<FilmGrain>(profile);
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = 0.12f;
            grain.response.value = 0.8f;

            var chroma = Add<ChromaticAberration>(profile);
            chroma.intensity.value = 0.12f;

            var lens = Add<LensDistortion>(profile);
            lens.intensity.value = 0f;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ------------------------------------------------------------------ Prefab Player

        private static GameObject BuildPlayerPrefab(SurfaceData surface)
        {
            var root = new GameObject("Player");
            root.tag = "Player";
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.04f;

            var input = root.AddComponent<PlayerInputHandler>();
            var controller = root.AddComponent<FirstPersonController>();
            var look = root.AddComponent<FirstPersonLook>();
            var footSource = root.AddComponent<AudioSource>();
            footSource.playOnAwake = false; footSource.spatialBlend = 0f;
            var footsteps = root.AddComponent<FootstepAudio>();

            var cameraRoot = Child(root.transform, "CameraRoot", new Vector3(0, 1.65f, 0));
            var bob = Child(cameraRoot, "CameraBob", Vector3.zero);
            var sway = Child(bob, "CameraSway", Vector3.zero);
            var shake = Child(sway, "CameraShake", Vector3.zero);
            var camGo = Child(shake, "Main Camera", Vector3.zero).gameObject;
            camGo.tag = "MainCamera";

            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 120f; cam.fieldOfView = 68f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = NightTeal;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();
            var fov = camGo.AddComponent<FovKick>();
            var interactor = camGo.AddComponent<PlayerInteractor>();

            var headBob = bob.gameObject.AddComponent<HeadBob>();
            var camSway = sway.gameObject.AddComponent<CameraSway>();
            shake.gameObject.AddComponent<CameraShaker>();

            // Inputs
            var refs = AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions").OfType<InputActionReference>().ToArray();
            InputActionReference Ref(string action) => refs.FirstOrDefault(r => r.action != null && r.action.actionMap.name == "Player" && r.action.name == action);
            Set(input, "moveAction", Ref("Move"));
            Set(input, "lookAction", Ref("Look"));
            Set(input, "sprintAction", Ref("Sprint"));
            Set(input, "crouchAction", Ref("Crouch"));
            Set(input, "jumpAction", Ref("Jump"));
            Set(input, "interactAction", Ref("Interact"));
            Set(input, "useAction", Ref("Attack"));

            Set(controller, "input", input);
            Set(controller, "cameraRoot", cameraRoot);
            Set(look, "input", input);
            Set(look, "pitchTarget", cameraRoot);
            Set(footsteps, "controller", controller);
            Set(footsteps, "defaultSurface", surface);
            Set(headBob, "controller", controller);
            Set(camSway, "input", input);
            Set(camSway, "look", look);
            Set(fov, "controller", controller);
            Set(interactor, "input", input);

            BuildHud(root.transform, interactor);

            return SavePrefab(root, PrefabDir + "/Player/Player.prefab");
        }

        private static void BuildHud(Transform parent, PlayerInteractor interactor)
        {
            var hudGo = new GameObject("HUD", typeof(RectTransform));
            hudGo.transform.SetParent(parent, false);
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            var crossGo = new GameObject("Crosshair", typeof(RectTransform));
            crossGo.transform.SetParent(hudGo.transform, false);
            var crossRect = (RectTransform)crossGo.transform;
            crossRect.anchorMin = crossRect.anchorMax = new Vector2(0.5f, 0.5f);
            crossRect.sizeDelta = new Vector2(5, 5);
            var crossImg = crossGo.AddComponent<Image>();
            crossImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            crossImg.color = new Color(1f, 1f, 1f, 0.5f);
            crossImg.raycastTarget = false;

            var promptGo = new GameObject("Prompt", typeof(RectTransform));
            promptGo.transform.SetParent(hudGo.transform, false);
            var promptRect = (RectTransform)promptGo.transform;
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.anchoredPosition = new Vector2(0, -70);
            promptRect.sizeDelta = new Vector2(800, 60);
            var group = promptGo.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            var label = promptGo.AddComponent<TextMeshProUGUI>();
            label.text = "[E]  Interagir";
            label.fontSize = 30;
            label.alignment = TextAlignmentOptions.Center;
            label.color = DirtyWhite;
            label.characterSpacing = 4f;
            label.raycastTarget = false;
            var shadow = promptGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            shadow.effectDistance = new Vector2(2, -2);

            var hud = hudGo.AddComponent<InteractionHUD>();
            Set(hud, "interactor", interactor);
            Set(hud, "crosshair", crossRect);
            Set(hud, "crosshairImage", crossImg);
            Set(hud, "promptLabel", label);
            Set(hud, "promptGroup", group);
        }

        // ------------------------------------------------------------------ Prefabs monde

        private static GameObject BuildNeonPrefab(Mats mats, AudioSet audio)
        {
            var root = new GameObject("NeonTube");
            var housing = Box(root.transform, "Housing", new Vector3(0, 0, 0), new Vector3(0.22f, 0.06f, 1.3f), mats.Metal, false);
            var tube = Box(root.transform, "Tube", new Vector3(0, -0.045f, 0), new Vector3(0.07f, 0.035f, 1.2f), mats.Neon, false);
            tube.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            _ = housing;

            var lightGo = Child(root.transform, "Light", new Vector3(0, -0.2f, 0)).gameObject;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = ClinicNeon;
            light.intensity = 2.2f;
            light.range = 7f;
            light.shadows = LightShadows.Soft;

            var buzz = root.AddComponent<AudioSource>();
            buzz.clip = audio.NeonBuzz; buzz.loop = true; buzz.playOnAwake = true;
            buzz.volume = 0.18f; buzz.spatialBlend = 1f; buzz.rolloffMode = AudioRolloffMode.Linear;
            buzz.minDistance = 0.5f; buzz.maxDistance = 7f;

            var neon = root.AddComponent<NeonLight>();
            Set(neon, "lightSource", light);
            SetArray(neon, "emissiveRenderers", new Object[] { tube.GetComponent<Renderer>() });
            Set(neon, "buzzSource", buzz);

            return SavePrefab(root, PrefabDir + "/World/NeonTube.prefab");
        }

        private static GameObject BuildLightSwitchPrefab(Mats mats, AudioSet audio)
        {
            var root = new GameObject("LightSwitch");
            var visual = Child(root.transform, "Visual", Vector3.zero);
            Box(visual, "Plate", Vector3.zero, new Vector3(0.09f, 0.14f, 0.015f), mats.White, false);
            var leverPivot = Child(visual, "LeverPivot", new Vector3(0, 0, -0.01f));
            Box(leverPivot, "Lever", new Vector3(0, 0, -0.012f), new Vector3(0.025f, 0.045f, 0.025f), mats.Dark, false);

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.14f, 0.2f, 0.06f);
            col.center = new Vector3(0, 0, -0.02f);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 0.5f; src.maxDistance = 8f;

            var punch = root.AddComponent<PunchScale>();
            Set(punch, "target", visual);

            var sw = root.AddComponent<LightSwitch>();
            Set(sw, "lever", leverPivot);
            Set(sw, "audioSource", src);
            Set(sw, "clickClip", audio.Click);
            Set(sw, "punch", punch);
            root.AddComponent<InteractableHighlight>();

            return SavePrefab(root, PrefabDir + "/Interactables/LightSwitch.prefab");
        }

        private static GameObject BuildMedKitPrefab(Mats mats, AudioSet audio)
        {
            var root = new GameObject("MedKit");
            var visual = Child(root.transform, "Visual", Vector3.zero);
            Box(visual, "Case", new Vector3(0, 0.11f, 0), new Vector3(0.42f, 0.22f, 0.28f), mats.MedRed, false);
            Box(visual, "Handle", new Vector3(0, 0.245f, 0), new Vector3(0.14f, 0.03f, 0.03f), mats.Dark, false);
            Box(visual, "CrossH", new Vector3(0, 0.11f, -0.141f), new Vector3(0.12f, 0.035f, 0.004f), mats.White, false);
            Box(visual, "CrossV", new Vector3(0, 0.11f, -0.141f), new Vector3(0.035f, 0.12f, 0.004f), mats.White, false);

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.42f, 0.26f, 0.28f);
            col.center = new Vector3(0, 0.13f, 0);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 0.5f; src.maxDistance = 8f;

            var punch = root.AddComponent<PunchScale>();
            Set(punch, "target", visual);

            var interactable = root.AddComponent<SimpleInteractable>();
            Set(interactable, "promptText", "Ouvrir la trousse");
            Set(interactable, "audioSource", src);
            SetArray(interactable, "sounds", new Object[] { audio.SoftInteract });
            Set(interactable, "punch", punch);
            root.AddComponent<InteractableHighlight>();

            return SavePrefab(root, PrefabDir + "/Interactables/MedKit.prefab");
        }

        // ------------------------------------------------------------------ Scène Sandbox

        private static void BuildSandboxScene(GameObject playerPrefab, GameObject neonPrefab, GameObject switchPrefab,
            GameObject medkitPrefab, Mats mats, VolumeProfile profile, SurfaceData surface, AudioSet audio)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Ambiance globale
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.04f, 0.055f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = NightTeal;
            RenderSettings.fogDensity = 0.065f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var env = new GameObject("--- ENVIRONNEMENT ---").transform;
            var lighting = new GameObject("--- LUMIÈRES ---").transform;
            var gameplay = new GameObject("--- GAMEPLAY ---").transform;

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(lighting);
            moonGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.9f);
            moon.intensity = 0.12f;
            moon.shadows = LightShadows.Soft;

            var volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(lighting);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            // Géométrie
            var floor = Box(env, "Floor", new Vector3(0, -0.1f, 4f), new Vector3(26f, 0.2f, 30f), mats.Concrete, true);
            floor.AddComponent<SurfaceIdentifier>();
            Set(floor.GetComponent<SurfaceIdentifier>(), "surface", surface);

            var corridor = new GameObject("Corridor").transform;
            corridor.SetParent(env);
            Box(corridor, "Wall_L", new Vector3(-1.3f, 1.5f, 8f), new Vector3(0.2f, 3f, 12f), mats.Wall, true);
            Box(corridor, "Wall_R", new Vector3(1.3f, 1.5f, 8f), new Vector3(0.2f, 3f, 12f), mats.Wall, true);
            Box(corridor, "Ceiling", new Vector3(0f, 3.1f, 8f), new Vector3(2.8f, 0.2f, 12f), mats.Wall, true);
            Box(corridor, "Wainscot_L", new Vector3(-1.19f, 0.5f, 8f), new Vector3(0.02f, 1f, 12f), mats.Dark, false);
            Box(corridor, "Wainscot_R", new Vector3(1.19f, 0.5f, 8f), new Vector3(0.02f, 1f, 12f), mats.Dark, false);
            Box(corridor, "EndWall", new Vector3(0f, 1.5f, 14.1f), new Vector3(2.8f, 3f, 0.2f), mats.Wall, true);

            var stairs = new GameObject("Stairs").transform;
            stairs.SetParent(env);
            for (int i = 0; i < 7; i++)
            {
                float h = 0.18f * (i + 1);
                Box(stairs, $"Step_{i:00}", new Vector3(-6f, h * 0.5f, 1f + i * 0.32f), new Vector3(2f, h, 0.32f), mats.Concrete, true);
            }
            Box(stairs, "Landing", new Vector3(-6f, 0.63f, 4.6f), new Vector3(2f, 1.26f, 1.6f), mats.Concrete, true);

            var ramp = Box(env, "Ramp", new Vector3(6f, 0.6f, 4f), new Vector3(2f, 0.2f, 5f), mats.Concrete, true);
            ramp.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);

            var tunnel = new GameObject("CrouchTunnel").transform;
            tunnel.SetParent(env);
            Box(tunnel, "Side_L", new Vector3(-7.1f, 0.65f, 9f), new Vector3(0.2f, 1.3f, 3f), mats.Metal, true);
            Box(tunnel, "Side_R", new Vector3(-4.9f, 0.65f, 9f), new Vector3(0.2f, 1.3f, 3f), mats.Metal, true);
            Box(tunnel, "Roof", new Vector3(-6f, 1.4f, 9f), new Vector3(2.4f, 0.2f, 3f), mats.Metal, true);

            var crates = new GameObject("Crates").transform;
            crates.SetParent(env);
            Box(crates, "Crate_A", new Vector3(5f, 0.45f, 10f), new Vector3(0.9f, 0.9f, 0.9f), mats.Wood, true);
            Box(crates, "Crate_B", new Vector3(5.9f, 0.45f, 10.2f), new Vector3(0.9f, 0.9f, 0.9f), mats.Wood, true);
            Box(crates, "Crate_C", new Vector3(5.45f, 1.35f, 10.1f), new Vector3(0.9f, 0.9f, 0.9f), mats.Wood, true);

            var table = Box(env, "Table", new Vector3(3f, 0.4f, 0f), new Vector3(1.4f, 0.8f, 0.7f), mats.Wood, true);
            _ = table;

            // Lumières
            var lamp = new GameObject("Lamp_Warm");
            lamp.transform.SetParent(lighting);
            lamp.transform.position = new Vector3(3f, 2.1f, 0f);
            var lampLight = lamp.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.color = HeadlightWarm;
            lampLight.intensity = 1.4f;
            lampLight.range = 6f;
            lampLight.shadows = LightShadows.Soft;

            var neons = new List<NeonLight>();
            float[] neonZ = { 4f, 8f, 12f };
            for (int i = 0; i < neonZ.Length; i++)
            {
                var n = (GameObject)PrefabUtility.InstantiatePrefab(neonPrefab, scene);
                n.name = $"NeonTube_{i + 1:00}";
                n.transform.SetParent(corridor);
                n.transform.position = new Vector3(0f, 2.97f, neonZ[i]);
                neons.Add(n.GetComponent<NeonLight>());
            }
            var dying = neons[2];
            var dyingSo = new SerializedObject(dying);
            dyingSo.FindProperty("flickerAmount").floatValue = 0.6f;
            dyingSo.ApplyModifiedPropertiesWithoutUndo();

            // Gameplay
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetParent(gameplay);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, -4f), Quaternion.identity);

            var sw = (GameObject)PrefabUtility.InstantiatePrefab(switchPrefab, scene);
            sw.transform.SetParent(gameplay);
            sw.transform.SetPositionAndRotation(new Vector3(-1.19f, 1.3f, 3f), Quaternion.Euler(0f, -90f, 0f));
            SetArray(sw.GetComponent<LightSwitch>(), "targets", neons.Cast<Object>().ToArray());

            var kit = (GameObject)PrefabUtility.InstantiatePrefab(medkitPrefab, scene);
            kit.transform.SetParent(gameplay);
            kit.transform.SetPositionAndRotation(new Vector3(3f, 0.8f, 0f), Quaternion.Euler(0f, -15f, 0f));

            // Ambiance sonore
            var amb = new GameObject("Ambience_RoomTone");
            amb.transform.SetParent(gameplay);
            var ambSrc = amb.AddComponent<AudioSource>();
            ambSrc.clip = audio.RoomTone; ambSrc.loop = true; ambSrc.playOnAwake = true;
            ambSrc.volume = 0.35f; ambSrc.spatialBlend = 0f;

            EditorSceneManager.SaveScene(scene, SandboxPath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != SandboxPath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(SandboxPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Helpers

        internal static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = collider;
            return go;
        }

        internal static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        internal static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[Mowtow] Champ introuvable : {target.GetType().Name}.{field}"); return; }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void Set(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[Mowtow] Champ introuvable : {target.GetType().Name}.{field}"); return; }
            prop.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[Mowtow] Champ introuvable : {target.GetType().Name}.{field}"); return; }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }
}
