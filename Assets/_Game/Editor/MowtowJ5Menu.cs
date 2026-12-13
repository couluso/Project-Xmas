using System.Linq;
using Mowtow.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Object = UnityEngine.Object;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Jalon J5a : menu principal (scène Menu) et écran de mort (Prefabs/UI/GameOver.prefab).
    /// Menu : la moto garée sous un lampadaire, dans le brouillard ; la caméra dérive lentement.
    /// </summary>
    public static partial class MowtowJ4Builder
    {
        private static string MenuPath => $"{Root}/Scenes/{Night.NightState.MenuScene}.unity";

        [MenuItem("Mowtow/Builders/J5 - Construire le menu principal")]
        public static void BuildMenuFromMenu()
        {
            BuildMenu(BuildAudio(), BuildMaterials());
            RegisterScenes();
        }

        // ------------------------------------------------------------------ Petits outils UI (canvas plein écran)

        private static GameObject OverlayCanvas(string name, int order)
        {
            var root = new GameObject(name, typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            return root;
        }

        private static RectTransform UiRect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        private static RectTransform UiStretch(Transform parent, string name)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        private static TextMeshProUGUI UiText(RectTransform r, string text, float size, Color c, TextAlignmentOptions align, float spacing = 0f)
        {
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = c; t.alignment = align; t.characterSpacing = spacing;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Bouton texte : gris au repos, blanc au survol.</summary>
        private static Button UiTextButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, float size, TextAlignmentOptions align, out TextMeshProUGUI text)
        {
            var r = UiRect(parent, name, anchor, pos, new Vector2(520f, size * 1.6f));
            var hit = r.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            text = UiText(UiStretch(r, "Texte"), label, size, Color.white, align, 6f);
            var btn = r.gameObject.AddComponent<Button>();
            btn.targetGraphic = text;
            var cols = btn.colors;
            cols.normalColor = B.Hex("8C8A84");
            cols.highlightedColor = B.DirtyWhite;
            cols.selectedColor = B.Hex("8C8A84");
            cols.pressedColor = B.Hex("C04040");
            cols.fadeDuration = 0.12f;
            btn.colors = cols;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            return btn;
        }

        // ------------------------------------------------------------------ Écran de mort

        private static GameObject BuildGameOver(A a)
        {
            var root = OverlayCanvas("GameOver", 200);
            var group = root.AddComponent<CanvasGroup>();
            UiStretch(root.transform, "Noir").gameObject.AddComponent<Image>().color = Color.black;

            var title = UiText(UiRect(root.transform, "Titre", new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1400f, 140f)),
                "TU ES MORTE", 96f, B.Hex("B02020"), TextAlignmentOptions.Center, 28f);
            var message = UiText(UiRect(root.transform, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 60f)),
                "", 28f, B.DirtyWhite, TextAlignmentOptions.Center, 4f);
            message.fontStyle = FontStyles.Italic;

            var buttons = UiRect(root.transform, "Boutons", new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(600f, 260f));
            var bGroup = buttons.gameObject.AddComponent<CanvasGroup>();
            var center = new Vector2(0.5f, 1f);
            var retry = UiTextButton(buttons, "Bouton_Recommencer", "Recommencer la nuit", center, new Vector2(0f, 0f), 34f, TextAlignmentOptions.Center, out _);
            var menu = UiTextButton(buttons, "Bouton_Menu", "Menu principal", center, new Vector2(0f, -80f), 34f, TextAlignmentOptions.Center, out _);
            var quit = UiTextButton(buttons, "Bouton_Quitter", "Quitter", center, new Vector2(0f, -160f), 34f, TextAlignmentOptions.Center, out _);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f; src.ignoreListenerPause = true;

            var go = root.AddComponent<GameOverScreen>();
            B.Set(go, "group", group);
            B.Set(go, "buttonsGroup", bGroup);
            B.Set(go, "titleLabel", title);
            B.Set(go, "messageLabel", message);
            B.Set(go, "retryButton", retry);
            B.Set(go, "menuButton", menu);
            B.Set(go, "quitButton", quit);
            B.Set(go, "source", src);
            B.Set(go, "hitClip", Load<AudioClip>(Root + "/Audio/Placeholder/Horror/sfx_stinger_low.wav"));
            return B.SavePrefab(root, PrefabDir + "/UI/GameOver.prefab");
        }

        // ------------------------------------------------------------------ Menu principal

        private static void BuildMenu(A a, Mt m)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.025f, 0.03f, 0.04f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = B.NightTeal;
            RenderSettings.fogDensity = 0.07f;

            var env = new GameObject("--- DÉCOR ---").transform;
            var lighting = new GameObject("--- LUMIÈRES ---").transform;
            var ui = new GameObject("--- MENU ---").transform;

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(lighting);
            moonGo.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional; moon.color = new Color(0.55f, 0.65f, 0.9f); moon.intensity = 0.22f; moon.shadows = LightShadows.Soft;
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.transform.SetParent(lighting);
            volume.isGlobal = true;
            volume.sharedProfile = B.BuildVolumeProfile();

            // Bord de route : asphalte, ligne, herbe, un lampadaire
            B.Box(env, "Herbe", new Vector3(0f, -0.52f, 0f), new Vector3(200f, 1f, 200f), m.Grass, true);
            B.Box(env, "Route", new Vector3(0f, -0.015f, 0f), new Vector3(7f, 0.01f, 200f), m.Asphalt, false);
            for (int i = -12; i <= 12; i++)
                B.Box(env, "Ligne", new Vector3(0f, -0.004f, i * 6f), new Vector3(0.12f, 0.01f, 3f), m.Line, false);
            var pole = P(env, "Lampadaire_Mat", PrimitiveType.Cylinder, new Vector3(-4.3f, 2.6f, 1.2f), new Vector3(0.12f, 2.6f, 0.12f), Vector3.zero, m.Rail);
            P(pole.transform.parent, "Lampadaire_Bras", PrimitiveType.Cube, new Vector3(-3.6f, 5.15f, 1.2f), new Vector3(1.5f, 0.08f, 0.12f), Vector3.zero, m.Rail);
            var head = P(pole.transform.parent, "Lampadaire_Tete", PrimitiveType.Cube, new Vector3(-2.9f, 5.08f, 1.2f), new Vector3(0.5f, 0.1f, 0.25f), Vector3.zero,
                B.Mat("M_Lampadaire_Ampoule", B.HeadlightWarm, 0.5f, 0f, B.HeadlightWarm * 3f));
            var lamp = new GameObject("Lampadaire_Lumiere").AddComponent<Light>();
            lamp.transform.SetParent(lighting);
            lamp.transform.SetPositionAndRotation(new Vector3(-2.9f, 5f, 1.2f), Quaternion.Euler(90f, 0f, 0f));
            lamp.type = LightType.Spot; lamp.spotAngle = 95f; lamp.innerSpotAngle = 40f; lamp.range = 18f; lamp.intensity = 55f;
            lamp.color = B.HeadlightWarm; lamp.shadows = LightShadows.Soft;
            var flicker = lamp.gameObject.AddComponent<World.NeonLight>();
            SetF(flicker, "flickerAmount", 0.15f);
            B.Set(flicker, "lightSource", lamp);
            B.SetArray(flicker, "emissiveRenderers", new Object[] { head.GetComponent<Renderer>() });
            var emi = new SerializedObject(flicker);
            emi.FindProperty("emissionColor").colorValue = B.HeadlightWarm * 3f;
            emi.ApplyModifiedPropertiesWithoutUndo();

            // La moto, garée sur la béquille, sans aucun comportement (simple décor)
            var bike = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabDir + "/Vehicles/YamahaR7.prefab"), scene);
            PrefabUtility.UnpackPrefabInstance(bike, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            bike.name = "Moto_Decor";
            bike.transform.SetParent(env);
            bike.transform.SetPositionAndRotation(new Vector3(-2.2f, 0f, 1.6f), Quaternion.Euler(0f, 160f, 0f));
            StripToVisuals(bike);
            var lean = bike.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Lean");
            if (lean != null) lean.localRotation = Quaternion.Euler(0f, 0f, 7f); // sur la béquille

            // Caméra : pivot un peu à gauche de la moto (elle reste dans le tiers droit, le titre à gauche)
            var target = B.Child(env, "Cible_Camera", new Vector3(-3.1f, 0.8f, 0.7f));
            var rig = B.Child(env, "Pivot_Camera", target.position);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rig, false);
            camGo.transform.localPosition = new Vector3(3.9f, 0.45f, -3.9f);
            camGo.transform.LookAt(target);
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 42f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = B.NightTeal;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var crickets = B.Child(env, "Grillons", new Vector3(0f, 1f, 0f)).gameObject.AddComponent<AudioSource>();
            crickets.clip = a.Crickets; crickets.loop = true; crickets.playOnAwake = true; crickets.volume = 0.35f; crickets.spatialBlend = 0f;
            var buzz = lamp.gameObject.AddComponent<AudioSource>();
            buzz.clip = a.Buzz; buzz.loop = true; buzz.playOnAwake = true; buzz.volume = 0.12f; buzz.spatialBlend = 1f; buzz.maxDistance = 12f;
            B.Set(flicker, "buzzSource", buzz);

            // --- Interface : titre à gauche, boutons dessous
            var canvas = OverlayCanvas("Menu_Principal", 10);
            canvas.transform.SetParent(ui);
            var menuGroup = UiStretch(canvas.transform, "Contenu").gameObject.AddComponent<CanvasGroup>();
            var left = new Vector2(0f, 0.5f);
            UiText(UiRect(menuGroup.transform, "Titre", left, new Vector2(140f, 190f), new Vector2(1700f, 140f)),
                "MOWTOW TICOUN", 96f, B.DirtyWhite, TextAlignmentOptions.Left, 16f).textWrappingMode = TextWrappingModes.NoWrap;
            UiText(UiRect(menuGroup.transform, "Sous_Titre", left, new Vector2(146f, 110f), new Vector2(1200f, 50f)),
                "Garde de nuit — Clinique des Pains", 28f, B.Hex("8C8A84"), TextAlignmentOptions.Left, 6f).fontStyle = FontStyles.Italic;
            var cont = UiTextButton(menuGroup.transform, "Bouton_Continuer", "Continuer", left, new Vector2(146f, -10f), 40f, TextAlignmentOptions.Left, out var contLabel);
            var fresh = UiTextButton(menuGroup.transform, "Bouton_Nouvelle_Partie", "Nouvelle partie", left, new Vector2(146f, -90f), 40f, TextAlignmentOptions.Left, out _);
            var quit = UiTextButton(menuGroup.transform, "Bouton_Quitter", "Quitter", left, new Vector2(146f, -170f), 40f, TextAlignmentOptions.Left, out _);
            UiText(UiRect(menuGroup.transform, "Credits", new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(900f, 40f)),
                "Joyeux Noël  ♥", 22f, B.Hex("5E5C58"), TextAlignmentOptions.Right, 4f);
            var fadeRect = UiStretch(canvas.transform, "Fondu");
            fadeRect.gameObject.AddComponent<Image>().color = Color.black;
            var fade = fadeRect.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 1f;

            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(ui);

            var uiSrc = canvas.AddComponent<AudioSource>();
            uiSrc.playOnAwake = false; uiSrc.spatialBlend = 0f;
            var menu = canvas.AddComponent<MainMenu>();
            B.Set(menu, "continueButton", cont);
            B.Set(menu, "continueLabel", contLabel);
            B.Set(menu, "newGameButton", fresh);
            B.Set(menu, "quitButton", quit);
            B.Set(menu, "fade", fade);
            B.Set(menu, "menuGroup", menuGroup);
            B.Set(menu, "cameraRig", rig);
            B.Set(menu, "lookTarget", target);
            B.Set(menu, "uiSource", uiSrc);
            B.Set(menu, "clickClip", a.Click);

            EditorSceneManager.SaveScene(scene, MenuPath);
            Debug.Log("[Mowtow] J5 : menu principal construit.");
        }

        /// <summary>Ne garde que le visuel d'un prefab (scripts, physique, sons, caméras retirés).</summary>
        private static void StripToVisuals(GameObject go)
        {
            // Scripts d'abord, puis physique et sons ; en ordre inverse : un composant requis part après celui qui le requiert
            foreach (bool scripts in new[] { true, false })
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    foreach (var c in t.GetComponents<Component>().Reverse())
                    {
                        if (c == null || c is Transform || c is MeshFilter || c is Renderer || c is CanvasRenderer || c is Canvas || c is Graphic) continue;
                        if (c is Light l) { l.enabled = false; continue; }
                        if (scripts == c is MonoBehaviour) Object.DestroyImmediate(c);
                    }
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("Rider") || t.name.Contains("Bras") || t.name.Contains("Arms")).ToArray())
                if (t != null && t != go.transform) t.gameObject.SetActive(false);
        }
    }
}
