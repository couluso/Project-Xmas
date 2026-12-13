using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mowtow.Care;
using Mowtow.Interaction;
using Mowtow.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Object = UnityEngine.Object;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Jalon J2 : les 5 soins (Constantes, Injection, Perfusion, Pansement, Médicaments) en prefabs,
    /// le HUD de soin, et la salle de test CareTest. Chaque poste est un prefab autonome posé dans la scène.
    /// Convention des postes : racine au sol, le joueur arrive par -Z, lit le long de X (tête en +X).
    /// </summary>
    public static class MowtowJ2Builder
    {
        private const string Root = "Assets/_Game";
        private const string AudioDir = Root + "/Audio/Placeholder/Care";
        private const string PrefabDir = Root + "/Prefabs/Care";
        private const string ScenePath = Root + "/Scenes/CareTest.unity";

        private static readonly Vector3 BedView = new Vector3(-0.2f, 1.28f, -0.42f);
        private static readonly Vector3 BedLook = new Vector3(-0.2f, 0.7f, 0.12f);
        // Bras de soin de la patiente : mesuré sur le corps posé (MowtowPatientBuilder) au début du build
        private const string PatientName = "Claudia";
        private static GameObject patientBody;
        private static MowtowPatientBuilder.ArmProbe arm;
        private static float ArmZ = 0.17f;
        private static float ArmTopAt(float x) => arm.Slice(x).top;
        /// <summary>Point sur l'axe du bras de soin (centre de la coupe) à l'abscisse x.</summary>
        private static Vector3 ArmPoint(float x) => new Vector3(x, arm.Slice(x).center, arm.ZAt(x));

        [MenuItem("Mowtow/Builders/J2 - Construire soins + CareTest")]
        public static void BuildFromMenu()
        {
            bool overwrite = !File.Exists(ScenePath) ||
                EditorUtility.DisplayDialog("Mowtow J2", "La scène CareTest existe déjà. La reconstruire ?", "Reconstruire", "Assets seulement");
            Build(overwrite);
        }

        public static void Build(bool rebuildScene)
        {
            Directory.CreateDirectory(AudioDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(Root + "/Prefabs/UI");
            AssetDatabase.Refresh();

            patientBody = MowtowPatientBuilder.Load(PatientName);
            arm = new MowtowPatientBuilder.ArmProbe(patientBody);
            ArmZ = arm.Z;

            var a = BuildAudio();
            var m = BuildMaterials();

            var hud = BuildHudPrefab();
            var prefabs = new[]
            {
                BuildVitals(m, a),
                BuildInjection(m, a),
                BuildIV(m, a),
                BuildDressing(m, a),
                BuildPills(m, a),
                BuildGlucose(m, a),
                BuildAuscultation(m, a),
                BuildThermometer(m, a),
                BuildEcg(m, a),
            };
            AssetDatabase.SaveAssets();

            if (rebuildScene) BuildScene(prefabs, hud, m, a);
            Debug.Log("[Mowtow] J2 construit.");
        }

        // ------------------------------------------------------------------ Audio

        private class A
        {
            public AudioClip Success, Fail, Pickup, Squeeze, Velcro, Heart, Hiss, Needle, Plunger, Crinkle, Drip, Tick,
                Rub, Rip, Press, Clink, Rattle, Monitor, RoomTone, NeonBuzz;
        }

        private static A BuildAudio()
        {
            var loops = new HashSet<string> { "loop_valve_hiss", "loop_swab_rub", "amb_heart_monitor_loop" };
            var defs = new (string name, float[] data)[]
            {
                ("sfx_care_success", MowtowCareSynth.Success()),
                ("sfx_care_fail", MowtowCareSynth.Fail()),
                ("sfx_bp_squeeze", MowtowCareSynth.Squeeze(21)),
                ("sfx_bp_velcro", MowtowCareSynth.Velcro(22)),
                ("sfx_bp_heartbeat", MowtowCareSynth.Heart()),
                ("loop_valve_hiss", MowtowCareSynth.HissLoop(23)),
                ("sfx_needle_insert", MowtowCareSynth.NeedleClick(24)),
                ("sfx_syringe_plunger", MowtowCareSynth.Plunger(25)),
                ("sfx_iv_bag_crinkle", MowtowCareSynth.Crinkle(26)),
                ("sfx_iv_drip", MowtowCareSynth.Drip(27)),
                ("sfx_iv_roller_tick", MowtowCareSynth.Tick(28)),
                ("loop_swab_rub", MowtowCareSynth.RubLoop(29)),
                ("sfx_tape_rip", MowtowCareSynth.TapeRip(30)),
                ("sfx_tape_press", MowtowCareSynth.Press(31)),
                ("sfx_pill_clink", MowtowCareSynth.Clink(32)),
                ("sfx_pill_rattle", MowtowCareSynth.Rattle(33)),
                ("amb_heart_monitor_loop", MowtowCareSynth.MonitorLoop()),
            };
            foreach (var d in defs) MowtowAudioSynth.WriteWav($"{AudioDir}/{d.name}.wav", d.data);
            AssetDatabase.Refresh();
            foreach (var d in defs) B.ConfigureClip($"{AudioDir}/{d.name}.wav", loops.Contains(d.name));

            AudioClip L(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{n}.wav");
            AudioClip J0(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/Placeholder/{n}.wav");
            return new A
            {
                Success = L("sfx_care_success"), Fail = L("sfx_care_fail"), Pickup = J0("sfx_interact_soft"),
                Squeeze = L("sfx_bp_squeeze"), Velcro = L("sfx_bp_velcro"), Heart = L("sfx_bp_heartbeat"), Hiss = L("loop_valve_hiss"),
                Needle = L("sfx_needle_insert"), Plunger = L("sfx_syringe_plunger"),
                Crinkle = L("sfx_iv_bag_crinkle"), Drip = L("sfx_iv_drip"), Tick = L("sfx_iv_roller_tick"),
                Rub = L("loop_swab_rub"), Rip = L("sfx_tape_rip"), Press = L("sfx_tape_press"),
                Clink = L("sfx_pill_clink"), Rattle = L("sfx_pill_rattle"),
                Monitor = L("amb_heart_monitor_loop"), RoomTone = J0("amb_room_tone_loop"), NeonBuzz = J0("amb_neon_buzz_loop"),
            };
        }

        // ------------------------------------------------------------------ Matériaux

        private class Mt
        {
            public Material Skin, Hair, Sheet, Mattress, BedFrame, Steel, Tray, Chrome, Rubber, Cuff, GaugeFace, NeedleRed, Zone,
                Vein, Tourniquet, Bruise, Cotton, Glass, Liquid, Bag, Tube, PlasticWhite, Display, Wound, Bandage, Betadine,
                PillWhite, PillRed, PillYellow, PillBlue, PillGreen, PillOrange, Organizer, Paper, Wood, Floor, Wall, Ceiling, Curtain, Dark;
        }

        private static Mt BuildMaterials()
        {
            return new Mt
            {
                Skin = B.Mat("M_Skin", B.Hex("C9A48C"), 0.35f),
                Hair = B.Mat("M_Hair", B.Hex("1C1512"), 0.25f),
                Sheet = DoubleSided(B.Mat("M_BedSheet", B.Hex("CFCBBE"), 0.15f)), // le dessous du drap se voit dans les plis
                Mattress = B.Mat("M_Mattress", B.Hex("6F8A8C"), 0.3f),
                BedFrame = B.Mat("M_BedFrame", B.Hex("8C9496"), 0.55f, 0.6f),
                Steel = B.Mat("M_SteelTable", B.Hex("7F878A"), 0.6f, 0.8f),
                Tray = B.Mat("M_SteelTray", B.Hex("A9B0B2"), 0.75f, 0.9f),
                Chrome = B.Mat("M_Chrome", B.Hex("9AA0A6"), 0.7f, 0.9f),
                Rubber = B.Mat("M_RubberBlack", B.Hex("17171A"), 0.35f),
                Cuff = B.Mat("M_BPCuff", B.Hex("27344A"), 0.2f),
                GaugeFace = B.Mat("M_GaugeFace", B.Hex("E6E2D6"), 0.6f),
                NeedleRed = B.Mat("M_GaugeNeedle", B.Hex("B01818"), 0.5f, 0f, B.Hex("B01818") * 0.6f),
                Zone = B.Mat("M_GaugeZone", B.Hex("3FA45A"), 0.4f, 0f, B.Hex("3FA45A") * 0.5f),
                Vein = B.Mat("M_Vein", B.Hex("4A5878"), 0.4f),
                Tourniquet = B.Mat("M_Tourniquet", B.Hex("3D6FB5"), 0.45f),
                Bruise = B.Mat("M_Bruise", B.Hex("4A2A44"), 0.3f),
                Cotton = B.Mat("M_Cotton", B.Hex("F2F0EA"), 0.05f),
                Glass = Transparent("M_SyringeBarrel", new Color(0.85f, 0.9f, 0.95f, 0.28f), 0.9f),
                Liquid = B.Mat("M_Liquid", B.Hex("D8E2C8"), 0.9f, 0f, B.Hex("D8E2C8") * 0.15f),
                Bag = Transparent("M_IVBag", new Color(0.9f, 0.94f, 0.96f, 0.35f), 0.85f),
                Tube = Transparent("M_IVTube", new Color(0.85f, 0.9f, 0.92f, 0.5f), 0.8f),
                PlasticWhite = B.Mat("M_PlasticWhite", B.Hex("E4E2DA"), 0.5f),
                Display = B.Mat("M_PumpBody", B.Hex("2A2E32"), 0.4f),
                Wound = B.Mat("M_Wound", B.Hex("471A10"), 0.75f),
                Bandage = B.Mat("M_Bandage", B.Hex("D9B896"), 0.2f),
                Betadine = B.Mat("M_Betadine", B.Hex("6B2E10"), 0.7f),
                // Couleurs franches et un peu de lueur propre : on les distingue même sous la lampe chaude
                PillWhite = B.Mat("M_PillWhite", B.Hex("F4F4F0"), 0.4f, 0f, B.Hex("F4F4F0") * 0.12f),
                PillRed = B.Mat("M_PillRed", B.Hex("C41E24"), 0.7f, 0f, B.Hex("C41E24") * 0.25f),
                PillYellow = B.Mat("M_PillYellow", B.Hex("F2D12A"), 0.5f, 0f, B.Hex("F2D12A") * 0.2f),
                PillBlue = B.Mat("M_PillBlue", B.Hex("2F6BE0"), 0.6f, 0f, B.Hex("2F6BE0") * 0.3f),
                PillGreen = B.Mat("M_PillGreen", B.Hex("2FA84A"), 0.5f, 0f, B.Hex("2FA84A") * 0.25f),
                PillOrange = B.Mat("M_PillOrange", B.Hex("F07818"), 0.6f, 0f, B.Hex("F07818") * 0.25f),
                Organizer = B.Mat("M_PillOrganizer", B.Hex("7FA6BA"), 0.6f),
                Paper = B.Mat("M_Paper", B.Hex("E8E2D0"), 0.05f),
                Wood = B.Mat("M_DeskWood", B.Hex("5A4636"), 0.3f),
                Floor = B.Mat("M_ClinicLino", B.Hex("4F5B55"), 0.45f),
                Wall = B.Mat("M_ClinicWall", B.Hex("B7BBAE"), 0.15f),
                Ceiling = B.Mat("M_ClinicCeiling", B.Hex("8E9189"), 0.1f),
                Curtain = B.Mat("M_Curtain", B.Hex("6E8C86"), 0.1f),
                Dark = B.Mat("M_Dark", B.Hex("15181A"), 0.2f),
            };
        }

        private static Material DoubleSided(Material m)
        {
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Transparent(string name, Color c, float smooth)
        {
            var mat = B.Mat(name, c, smooth);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ HUD

        private static GameObject BuildHudPrefab()
        {
            var root = new GameObject("CareHUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            var flash = Img(root.transform, "Flash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 1f, 0.9f, 0f), null);

            // Panneau de consigne
            var panel = Rect(root.transform, "Panel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(980, 150));
            var panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.blocksRaycasts = false;
            Img(panel, "Back", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.05f, 0.62f), "UI/Skin/UISprite.psd");
            Img(panel, "Accent", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), Vector2.zero, B.ClinicNeon * new Color(1, 1, 1, 0.8f), null);
            var title = Txt(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -46), new Vector2(-24, -10), "SOIN", 22, TextAlignmentOptions.Left, B.ClinicNeon);
            title.characterSpacing = 12f;
            var hint = Txt(panel, "Hint", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -46), new Vector2(-24, -10), "[Clic droit]  Quitter", 22, TextAlignmentOptions.Right, new Color(1, 1, 1, 0.45f));
            _ = hint;
            var instruction = Txt(panel, "Instruction", new Vector2(0, 0), new Vector2(1, 1), new Vector2(24, 34), new Vector2(-24, -46), "", 30, TextAlignmentOptions.Center, B.DirtyWhite);
            var progress = Rect(panel, "Progress", new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 14), new Vector2(-24, 24));
            var progressGroup = progress.gameObject.AddComponent<CanvasGroup>();
            Img(progress, "Back", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0.1f), "UI/Skin/UISprite.psd");
            var fill = Img(progress, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, B.ClinicNeon, "UI/Skin/UISprite.psd");
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;

            // Jauge à zones (pression, goutte, débit) : zone verte, zone rouge, curseur qui change de couleur
            var gauge = Rect(root.transform, "Gauge", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 226), new Vector2(640, 20));
            var gaugeGroup = gauge.gameObject.AddComponent<CanvasGroup>();
            gaugeGroup.blocksRaycasts = false;
            Img(gauge, "Back", Vector2.zero, Vector2.one, new Vector2(-3, -3), new Vector2(3, 3), new Color(0.02f, 0.04f, 0.05f, 0.7f), "UI/Skin/UISprite.psd");
            Img(gauge, "Rail", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.1f), null);
            var gaugeGood = Img(gauge, "Zone_Verte", new Vector2(0.4f, 0f), new Vector2(0.6f, 1f), Vector2.zero, Vector2.zero, new Color(0.3f, 0.9f, 0.45f, 0.6f), null);
            var gaugeDanger = Img(gauge, "Zone_Rouge", new Vector2(0.85f, 0f), Vector2.one, Vector2.zero, Vector2.zero, new Color(0.95f, 0.25f, 0.2f, 0.55f), null);
            var gaugeMarker = Img(gauge, "Curseur", Vector2.zero, new Vector2(0f, 1f), new Vector2(-3, -9), new Vector2(3, 9), Color.white, null);
            var gaugeLabel = Txt(gauge, "Libelle", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 6), new Vector2(0, 34), "", 20, TextAlignmentOptions.Center, B.DirtyWhite);

            // Curseur
            var cursor = Rect(root.transform, "Cursor", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
            var cursorImg = cursor.gameObject.AddComponent<Image>();
            cursorImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            cursorImg.color = new Color(B.ClinicNeon.r, B.ClinicNeon.g, B.ClinicNeon.b, 0.6f);
            cursorImg.raycastTarget = false;
            var dot = Img(cursor, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3, -3), new Vector2(3, 3), new Color(0.02f, 0.04f, 0.05f, 0.9f), "UI/Skin/Knob.psd");
            _ = dot;

            // Tampon de validation
            var stamp = Rect(root.transform, "Stamp", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(820, 150));
            stamp.localRotation = Quaternion.Euler(0, 0, 7f);
            var stampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
            stampGroup.blocksRaycasts = false;
            Color stampColor = new Color(0.55f, 0.92f, 0.62f, 0.95f);
            Img(stamp, "LineTop", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), Vector2.zero, stampColor, null);
            Img(stamp, "LineBottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 8), stampColor, null);
            var stampText = Txt(stamp, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, "SOIN VALIDÉ", 66, TextAlignmentOptions.Center, stampColor);
            stampText.fontStyle = FontStyles.Bold;
            stampText.characterSpacing = 10f;

            // Erreur
            var failRect = Rect(root.transform, "Fail", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1200, 70));
            var failGroup = failRect.gameObject.AddComponent<CanvasGroup>();
            failGroup.blocksRaycasts = false;
            var failLabel = Txt(failRect, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, "", 40, TextAlignmentOptions.Center, new Color(0.95f, 0.35f, 0.3f));
            failLabel.fontStyle = FontStyles.Bold;

            // Compteur de garde
            var shift = Txt(root.transform, "Shift", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-420, -80), new Vector2(-40, -30), "GARDE   0 / 5", 26, TextAlignmentOptions.Right, B.ClinicNeon);
            shift.characterSpacing = 8f;

            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.7f);
                sh.effectDistance = new Vector2(2, -2);
            }

            var hud = root.AddComponent<CareHUD>();
            B.Set(hud, "panelGroup", panelGroup);
            B.Set(hud, "panel", panel);
            B.Set(hud, "titleLabel", title);
            B.Set(hud, "instructionLabel", instruction);
            B.Set(hud, "progressGroup", progressGroup);
            B.Set(hud, "progressFill", fill);
            B.Set(hud, "gaugeGroup", gaugeGroup);
            B.Set(hud, "gaugeGood", gaugeGood.rectTransform);
            B.Set(hud, "gaugeDanger", gaugeDanger.rectTransform);
            B.Set(hud, "gaugeMarker", gaugeMarker.rectTransform);
            B.Set(hud, "gaugeMarkerImage", gaugeMarker);
            B.Set(hud, "gaugeLabel", gaugeLabel);
            B.Set(hud, "cursor", cursor);
            B.Set(hud, "cursorImage", cursorImg);
            B.Set(hud, "stamp", stamp);
            B.Set(hud, "stampGroup", stampGroup);
            B.Set(hud, "failLabel", failLabel);
            B.Set(hud, "failGroup", failGroup);
            B.Set(hud, "flash", flash);
            B.Set(hud, "shiftLabel", shift);
            return B.SavePrefab(root, Root + "/Prefabs/UI/CareHUD.prefab");
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = aMin; r.anchorMax = aMax;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        private static Image Img(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color c, string sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = offMin; r.offsetMax = offMax;
            var img = go.AddComponent<Image>();
            if (sprite != null) img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(sprite);
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text Txt(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, string text, float size, TextAlignmentOptions align, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = offMin; r.offsetMax = offMax;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.alignment = align; t.color = c; t.raycastTarget = false;
            return t;
        }

        // ------------------------------------------------------------------ Socle commun : lit + patiente + desserte

        private class Bed
        {
            public Collider Arm;
            public Transform Body;
            public Renderer Sheet, Head;
        }

        private static Bed BuildBed(Transform root, Mt m, GameObject bodyPrefab = null)
        {
            var bed = B.Child(root, "Bed", Vector3.zero);
            P(bed, "Frame", PrimitiveType.Cube, new Vector3(0, 0.42f, 0.55f), new Vector3(2f, 0.08f, 0.95f), Vector3.zero, m.BedFrame, true);
            foreach (var c in new[] { new Vector2(-0.92f, 0.14f), new Vector2(0.92f, 0.14f), new Vector2(-0.92f, 0.96f), new Vector2(0.92f, 0.96f) })
            {
                P(bed, "Leg", PrimitiveType.Cylinder, new Vector3(c.x, 0.2f, c.y), new Vector3(0.04f, 0.2f, 0.04f), Vector3.zero, m.BedFrame);
                P(bed, "Wheel", PrimitiveType.Cylinder, new Vector3(c.x, 0.04f, c.y), new Vector3(0.07f, 0.015f, 0.07f), new Vector3(90, 0, 0), m.Rubber);
            }
            P(bed, "Mattress", PrimitiveType.Cube, new Vector3(0, 0.53f, 0.55f), new Vector3(1.95f, 0.14f, 0.92f), Vector3.zero, m.Mattress, true);
            P(bed, "Headboard", PrimitiveType.Cube, new Vector3(0.985f, 0.75f, 0.55f), new Vector3(0.04f, 0.6f, 0.95f), Vector3.zero, m.BedFrame, true);
            P(bed, "Footboard", PrimitiveType.Cube, new Vector3(-0.985f, 0.65f, 0.55f), new Vector3(0.04f, 0.4f, 0.95f), Vector3.zero, m.BedFrame, true);
            P(bed, "Rail", PrimitiveType.Cylinder, new Vector3(0.25f, 0.5f, 0.06f), new Vector3(0.025f, 0.45f, 0.025f), new Vector3(0, 0, 90), m.Chrome);

            var patient = B.Child(bed, "Patient", Vector3.zero);
            P(patient, "Pillow", PrimitiveType.Cube, new Vector3(0.66f, 0.635f, 0.42f), new Vector3(0.36f, 0.07f, 0.55f), new Vector3(0, 0, 10), m.Sheet);
            // Poitrine : os du drap qui se soulève à la respiration (placé sur le vrai thorax plus bas)
            var chest = B.Child(patient, "Chest", new Vector3(-0.08f, 0.7f, 0.425f));

            // Corps réaliste (prefab imbriqué) : tête et main ont des pivots alignés sur le lit
            var body = (GameObject)PrefabUtility.InstantiatePrefab(bodyPrefab != null ? bodyPrefab : patientBody, patient);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            var headPivot = body.GetComponentsInChildren<Transform>().First(t => t.name == "HeadPivot");
            var handPivot = body.GetComponentsInChildren<Transform>().First(t => t.name == "HandPivot");
            var head = body.GetComponentInChildren<SkinnedMeshRenderer>();

            // Drap drapé qui épouse le corps : il s'arrête sous les bras, le bras de soin reste dehors
            var spine = body.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("spine_03"));
            chest.position = spine.position;
            var sheet = MowtowSheetBuilder.Build(patient, body, chest, m.Sheet);

            // Collider qui épouse le vrai bras (fourni par le prefab du corps)
            var armCol = body.transform.Find("ArmCollider");

            var breathing = patient.gameObject.AddComponent<PatientBreathing>();
            B.Set(breathing, "chest", chest);
            B.Set(breathing, "head", headPivot);
            B.Set(breathing, "hand", handPivot);

            // Desserte à instruments
            var table = B.Child(root, "InstrumentTable", Vector3.zero);
            P(table, "Top", PrimitiveType.Cube, new Vector3(-0.62f, 0.74f, -0.02f), new Vector3(0.5f, 0.03f, 0.38f), Vector3.zero, m.Steel, true);
            P(table, "Leg", PrimitiveType.Cylinder, new Vector3(-0.62f, 0.37f, -0.02f), new Vector3(0.03f, 0.37f, 0.03f), Vector3.zero, m.Chrome);
            P(table, "Base", PrimitiveType.Cube, new Vector3(-0.62f, 0.03f, -0.02f), new Vector3(0.4f, 0.03f, 0.3f), Vector3.zero, m.Steel);
            P(table, "Tray", PrimitiveType.Cube, new Vector3(-0.62f, 0.762f, -0.02f), new Vector3(0.38f, 0.012f, 0.28f), Vector3.zero, m.Tray);

            // Lampe d'examen : cercle chaud sur la zone de soin
            var lamp = B.Child(root, "ExamLight", new Vector3(-0.25f, 1.55f, 0.05f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(-0.1f, 0.7f, 0.12f) - lamp.transform.position);
            lamp.spotAngle = 70f;
            lamp.innerSpotAngle = 35f;
            lamp.color = B.HeadlightWarm;
            lamp.intensity = 1.6f;
            lamp.range = 2.5f;
            lamp.shadows = LightShadows.Soft;

            return new Bed { Arm = armCol.GetComponent<Collider>(), Sheet = sheet.GetComponent<Renderer>(), Head = head, Body = body.transform };
        }

        private static T Station<T>(GameObject root, string careName, Vector3 viewPos, Vector3 lookAt, A a, params Renderer[] highlight) where T : CareStation
        {
            var view = B.Child(root.transform, "ViewPoint", viewPos);
            // Repère local du poste : il peut être tourné dans le lit (bureau des médicaments)
            view.localRotation = Quaternion.LookRotation(lookAt - viewPos);
            var sfx = root.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0.3f;
            var st = root.AddComponent<T>();
            B.Set(st, "careName", careName);
            B.Set(st, "promptText", careName);
            B.Set(st, "viewPoint", view);
            B.Set(st, "sfx", sfx);
            B.Set(st, "successClip", a.Success);
            B.Set(st, "failClip", a.Fail);
            B.Set(st, "pickupClip", a.Pickup);
            var hl = root.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", highlight.Cast<Object>().ToArray());
            return st;
        }

        private static AudioSource LoopSource(Transform parent, string name, Vector3 pos, AudioClip clip)
        {
            var go = B.Child(parent, name, pos).gameObject;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.playOnAwake = true; src.volume = 0f; src.spatialBlend = 0.4f;
            return src;
        }

        // ------------------------------------------------------------------ 1. Constantes

        private static GameObject BuildVitals(Mt m, A a)
        {
            var root = new GameObject("Care_Vitals");
            VitalsOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Vitals.prefab");
        }

        private static VitalsStation VitalsOn(GameObject root, Bed bed, Mt m, A a)
        {

            var cuff = P(root.transform, "Cuff", PrimitiveType.Cylinder, new Vector3(-0.72f, 0.8f, -0.06f), new Vector3(0.1f, 0.065f, 0.1f), new Vector3(0, 20, 90), m.Cuff, true);
            P(cuff.transform, "Velcro", PrimitiveType.Cube, new Vector3(0, 0, -0.45f), new Vector3(0.6f, 0.8f, 0.15f), Vector3.zero, m.Rubber);
            // Brassard à la taille du bras (il l'enserre sans le traverser)
            var cuffAt = arm.Section(0.22f);
            float cuffD = (cuffAt.radius + 0.007f) * 2f;
            cuff.transform.localScale = new Vector3(cuffD, 0.065f, cuffD);
            var onArm = B.Child(root.transform, "CuffOnArm", cuffAt.center);
            onArm.localRotation = Quaternion.FromToRotation(Vector3.up, arm.DirAt(0.22f));

            var bulb = P(root.transform, "Bulb", PrimitiveType.Sphere, new Vector3(-0.5f, 0.805f, -0.12f), new Vector3(0.05f, 0.07f, 0.05f), Vector3.zero, m.Rubber, true);
            var valve = B.Child(root.transform, "Valve", new Vector3(-0.44f, 0.812f, -0.12f));
            valve.localRotation = Quaternion.Euler(0, 0, -90);
            P(root.transform, "ValveNeck", PrimitiveType.Cylinder, new Vector3(-0.465f, 0.81f, -0.12f), new Vector3(0.012f, 0.015f, 0.012f), new Vector3(0, 0, 90), m.Chrome);
            P(valve, "Screw", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.02f, 0.009f, 0.02f), Vector3.zero, m.Chrome);
            P(valve, "Key", PrimitiveType.Cube, new Vector3(0, 0.01f, 0), new Vector3(0.028f, 0.006f, 0.006f), Vector3.zero, m.Chrome);
            var valveCol = valve.gameObject.AddComponent<BoxCollider>();
            valveCol.size = new Vector3(0.032f, 0.026f, 0.032f);
            P(root.transform, "Hose", PrimitiveType.Cylinder, new Vector3(-0.6f, 0.772f, -0.09f), new Vector3(0.006f, 0.1f, 0.006f), new Vector3(0, 30, 90), m.Rubber);

            // Manomètre face caméra
            var gaugePos = new Vector3(-0.48f, 0.87f, 0.1f);
            var gauge = B.Child(root.transform, "Manometer", gaugePos);
            gauge.rotation = Quaternion.LookRotation(gaugePos - BedView);
            P(root.transform, "ManometerStand", PrimitiveType.Cylinder, new Vector3(gaugePos.x, 0.8f, gaugePos.z), new Vector3(0.015f, 0.035f, 0.015f), Vector3.zero, m.Chrome);
            P(gauge, "Rim", PrimitiveType.Cylinder, new Vector3(0, 0, 0.006f), new Vector3(0.14f, 0.006f, 0.14f), new Vector3(90, 0, 0), m.Chrome);
            P(gauge, "Face", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.125f, 0.002f, 0.125f), new Vector3(90, 0, 0), m.GaugeFace);
            const float start = 135f, sweep = 270f, max = 300f;
            for (int p = 0; p <= 300; p += 20)
            {
                float ang = start - p / max * sweep;
                var tick = B.Child(gauge, $"Tick_{p}", new Vector3(0, 0, -0.0025f));
                tick.localRotation = Quaternion.Euler(0, 0, ang);
                P(tick, "Mark", PrimitiveType.Cube, new Vector3(0, 0.052f, 0), new Vector3(p % 100 == 0 ? 0.003f : 0.0018f, p % 100 == 0 ? 0.012f : 0.007f, 0.001f), Vector3.zero, m.Rubber);
            }
            // Arc vert de la zone de gonflage, arc rouge au-delà de 250 mmHg (trop serré)
            var danger = B.Mat("M_GaugeDanger", B.Hex("C62E26"), 0.4f, 0f, B.Hex("C62E26") * 0.5f);
            for (float p = 160f; p <= 300f; p += 2.5f)
            {
                if (p > 200f && p < 250f) continue;
                var z = B.Child(gauge, $"Zone_{p:0.0}", new Vector3(0, 0, -0.0026f));
                z.localRotation = Quaternion.Euler(0, 0, start - p / max * sweep);
                P(z, "Arc", PrimitiveType.Cube, new Vector3(0, 0.041f, 0), new Vector3(0.0032f, 0.01f, 0.001f), Vector3.zero, p <= 200f ? m.Zone : danger);
            }
            var needle = B.Child(gauge, "NeedlePivot", new Vector3(0, 0, -0.004f));
            needle.localRotation = Quaternion.Euler(0, 0, start);
            P(needle, "Needle", PrimitiveType.Cube, new Vector3(0, 0.022f, 0), new Vector3(0.0025f, 0.05f, 0.001f), Vector3.zero, m.NeedleRed);
            P(gauge, "Cap", PrimitiveType.Cylinder, new Vector3(0, 0, -0.005f), new Vector3(0.01f, 0.002f, 0.01f), new Vector3(90, 0, 0), m.Rubber);
            Label(gauge, "Unit", new Vector3(0, -0.025f, -0.003f), Quaternion.identity, "mmHg", 0.08f, new Color(0.2f, 0.2f, 0.2f), new Vector2(0.06f, 0.02f));

            P(root.transform, "Card", PrimitiveType.Cube, new Vector3(-0.74f, 0.771f, 0.08f), new Vector3(0.1f, 0.002f, 0.07f), new Vector3(0, -6, 0), m.Paper);
            var result = Label(root.transform, "Result", new Vector3(-0.74f, 0.7735f, 0.08f), Quaternion.Euler(90, -6, 0), "", 0.16f, new Color(0.12f, 0.12f, 0.16f), new Vector2(0.1f, 0.06f));

            var hiss = LoopSource(root.transform, "HissLoop", bulb.transform.localPosition, a.Hiss);

            var st = Station<VitalsStation>(root, "Constantes", BedView, BedLook, a, bed.Sheet, cuff.GetComponent<Renderer>());
            B.Set(st, "cuff", cuff.transform);
            B.Set(st, "cuffCollider", cuff.GetComponent<Collider>());
            B.Set(st, "cuffOnArm", onArm);
            B.Set(st, "bulb", bulb.transform);
            B.Set(st, "bulbCollider", bulb.GetComponent<Collider>());
            B.Set(st, "valve", valve);
            B.Set(st, "valveCollider", valveCol);
            B.Set(st, "needle", needle);
            B.Set(st, "resultLabel", result);
            B.Set(st, "squeezeClip", a.Squeeze);
            B.Set(st, "velcroClip", a.Velcro);
            B.Set(st, "heartClip", a.Heart);
            B.Set(st, "hissLoop", hiss);
            return st;
        }

        // ------------------------------------------------------------------ 2. Injection

        private static GameObject BuildInjection(Mt m, A a)
        {
            var root = new GameObject("Care_Injection");
            InjectionOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Injection.prefab");
        }

        private static InjectionStation InjectionOn(GameObject root, Bed bed, Mt m, A a)
        {

            // Veine qui suit la pente de l'avant-bras, à fleur de peau
            // Garrot ajusté sur la coupe réelle du bras, au-dessus du coude (la veine est celle de la texture)
            var tq = arm.Section(0.18f);
            float tqD = (tq.radius + 0.004f) * 2f;
            P(root.transform, "Tourniquet", PrimitiveType.Cylinder, tq.center, new Vector3(tqD, 0.013f, tqD), Quaternion.FromToRotation(Vector3.up, arm.DirAt(0.18f)).eulerAngles, m.Tourniquet);
            var vs = B.Child(root.transform, "VeinTargetStart", new Vector3(0.03f, ArmTopAt(0.03f), ArmZ));
            var ve = B.Child(root.transform, "VeinTargetEnd", new Vector3(0.15f, ArmTopAt(0.15f), arm.ZAt(0.15f)));

            // Seringue : pivot à la pointe, regarde vers +Z
            var syringe = new GameObject("Syringe").transform;
            syringe.SetParent(root.transform, false);
            P(syringe, "Needle", PrimitiveType.Cylinder, new Vector3(0, 0, -0.016f), new Vector3(0.0014f, 0.016f, 0.0014f), new Vector3(90, 0, 0), m.Chrome);
            P(syringe, "Hub", PrimitiveType.Cylinder, new Vector3(0, 0, -0.036f), new Vector3(0.007f, 0.005f, 0.007f), new Vector3(90, 0, 0), m.Tourniquet);
            var flash = P(syringe, "Flashback", PrimitiveType.Sphere, new Vector3(0, 0, -0.036f), Vector3.one * 0.006f, Vector3.zero, B.Mat("M_Blood", B.DarkBlood, 0.8f));
            flash.SetActive(false);
            P(syringe, "Barrel", PrimitiveType.Cylinder, new Vector3(0, 0, -0.077f), new Vector3(0.016f, 0.036f, 0.016f), new Vector3(90, 0, 0), m.Glass);
            var liquid = B.Child(syringe, "LiquidPivot", new Vector3(0, 0, -0.043f));
            P(liquid, "Liquid", PrimitiveType.Cylinder, new Vector3(0, 0, -0.03f), new Vector3(0.013f, 0.03f, 0.013f), new Vector3(90, 0, 0), m.Liquid);
            P(syringe, "Flange", PrimitiveType.Cube, new Vector3(0, 0, -0.112f), new Vector3(0.034f, 0.006f, 0.003f), Vector3.zero, m.PlasticWhite);
            var plunger = B.Child(syringe, "Plunger", new Vector3(0, 0, -0.118f));
            P(plunger, "Seal", PrimitiveType.Cylinder, new Vector3(0, 0, 0.044f), new Vector3(0.014f, 0.003f, 0.014f), new Vector3(90, 0, 0), m.Rubber);
            P(plunger, "Rod", PrimitiveType.Cube, new Vector3(0, 0, 0.012f), new Vector3(0.005f, 0.005f, 0.064f), Vector3.zero, m.PlasticWhite);
            P(plunger, "Thumb", PrimitiveType.Cylinder, new Vector3(0, 0, -0.022f), new Vector3(0.018f, 0.002f, 0.018f), new Vector3(90, 0, 0), m.PlasticWhite);
            var sCol = syringe.gameObject.AddComponent<BoxCollider>();
            sCol.center = new Vector3(0, 0, -0.07f);
            sCol.size = new Vector3(0.035f, 0.035f, 0.16f);
            syringe.SetPositionAndRotation(new Vector3(-0.64f, 0.785f, -0.06f), Quaternion.LookRotation(Vector3.right, Vector3.up));

            // Point de ponction au pli du coude (laisse la place au pansement de l'avant-bras)
            const float punctureX = 0.03f;
            var bruise = P(root.transform, "Bruise", PrimitiveType.Cylinder, new Vector3(punctureX, ArmTopAt(punctureX), arm.ZAt(punctureX)), new Vector3(0.024f, 0.0008f, 0.02f), Vector3.zero, m.Bruise);
            bruise.SetActive(false);
            var cotton = P(root.transform, "Cotton", PrimitiveType.Sphere, new Vector3(punctureX, ArmTopAt(punctureX) + 0.006f, arm.ZAt(punctureX)), new Vector3(0.022f, 0.012f, 0.02f), Vector3.zero, m.Cotton);
            cotton.SetActive(false);
            P(root.transform, "Ampoule", PrimitiveType.Capsule, new Vector3(-0.52f, 0.79f, 0.08f), new Vector3(0.014f, 0.02f, 0.014f), Vector3.zero, m.Glass);
            P(root.transform, "SharpsBox", PrimitiveType.Cube, new Vector3(-0.8f, 0.83f, 0.12f), new Vector3(0.1f, 0.12f, 0.08f), Vector3.zero, B.Mat("M_SharpsYellow", B.Hex("D9B021"), 0.4f));

            var st = Station<InjectionStation>(root, "Injection", BedView, BedLook, a, bed.Sheet);
            B.Set(st, "syringe", syringe);
            B.Set(st, "syringeCollider", sCol);
            B.Set(st, "plunger", plunger);
            SetV(st, "plungerPushed", plunger.localPosition + new Vector3(0, 0, 0.06f));
            B.Set(st, "liquid", liquid);
            B.Set(st, "flashback", flash);
            B.Set(st, "armCollider", bed.Arm);
            B.Set(st, "veinStart", vs);
            B.Set(st, "veinEnd", ve);
            B.Set(st, "bruise", bruise.transform);
            B.Set(st, "cotton", cotton);
            B.Set(st, "insertClip", a.Needle);
            B.Set(st, "plungerClip", a.Plunger);
            return st;
        }

        // ------------------------------------------------------------------ 3. Perfusion

        private static GameObject BuildIV(Mt m, A a)
        {
            var root = new GameObject("Care_IV");
            IVOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_IV.prefab");
        }

        private static IVStation IVOn(GameObject root, Bed bed, Mt m, A a)
        {
            var view = new Vector3(-0.3f, 1.42f, -0.82f);
            var look = new Vector3(-0.3f, 1.06f, 0.14f);

            // Pied à perfusion
            var pole = B.Child(root.transform, "IVPole", Vector3.zero);
            P(pole, "Pole", PrimitiveType.Cylinder, new Vector3(-0.5f, 0.76f, 0.12f), new Vector3(0.022f, 0.74f, 0.022f), Vector3.zero, m.Chrome);
            P(pole, "BaseA", PrimitiveType.Cube, new Vector3(-0.5f, 0.034f, 0.12f), new Vector3(0.5f, 0.03f, 0.04f), new Vector3(0, 45, 0), m.Chrome);
            P(pole, "BaseB", PrimitiveType.Cube, new Vector3(-0.5f, 0.0345f, 0.12f), new Vector3(0.5f, 0.03f, 0.04f), new Vector3(0, -45, 0), m.Chrome);
            P(pole, "Arm", PrimitiveType.Cylinder, new Vector3(-0.5f, 1.49f, 0.12f), new Vector3(0.01f, 0.07f, 0.01f), new Vector3(0, 0, 90), m.Chrome);
            P(pole, "Hook", PrimitiveType.Cube, new Vector3(-0.5f, 1.475f, 0.12f), new Vector3(0.006f, 0.03f, 0.006f), Vector3.zero, m.Chrome);
            var hook = B.Child(root.transform, "BagHook", new Vector3(-0.5f, 1.46f, 0.12f));

            // Poche (pivot en haut)
            var bag = new GameObject("IVBag").transform;
            bag.SetParent(root.transform, false);
            P(bag, "Body", PrimitiveType.Cube, new Vector3(0, -0.085f, 0), new Vector3(0.1f, 0.16f, 0.025f), Vector3.zero, m.Bag);
            P(bag, "Fluid", PrimitiveType.Cube, new Vector3(0, -0.1f, 0), new Vector3(0.085f, 0.12f, 0.016f), Vector3.zero, m.Liquid);
            P(bag, "Tab", PrimitiveType.Cube, new Vector3(0, -0.003f, 0), new Vector3(0.03f, 0.012f, 0.004f), Vector3.zero, m.PlasticWhite);
            Label(bag, "Label", new Vector3(0, -0.07f, -0.0135f), Quaternion.identity, "NaCl 0,9 %\n500 mL", 0.09f, new Color(0.1f, 0.25f, 0.5f), new Vector2(0.08f, 0.04f));
            P(bag, "Port", PrimitiveType.Cylinder, new Vector3(0, -0.172f, 0), new Vector3(0.01f, 0.008f, 0.01f), Vector3.zero, m.PlasticWhite);
            P(bag, "Chamber", PrimitiveType.Cylinder, new Vector3(0, -0.2f, 0), new Vector3(0.022f, 0.022f, 0.022f), Vector3.zero, m.Glass);
            P(bag, "ChamberFluid", PrimitiveType.Cylinder, new Vector3(0, -0.215f, 0), new Vector3(0.018f, 0.006f, 0.018f), Vector3.zero, m.Liquid);
            var dropFrom = B.Child(bag, "DropFrom", new Vector3(0, -0.182f, 0));
            var dropTo = B.Child(bag, "DropTo", new Vector3(0, -0.21f, 0));
            var bagCol = bag.gameObject.AddComponent<BoxCollider>();
            bagCol.center = new Vector3(0, -0.1f, 0);
            bagCol.size = new Vector3(0.11f, 0.22f, 0.04f);

            // Tubulure calculée en position accrochée
            Vector3 chamberBottom = hook.position + new Vector3(0, -0.222f, 0);
            // Cathéter près du poignet, après le pansement de l'avant-bras
            const float siteX = -0.106f;
            Vector3 site = new Vector3(siteX, ArmTopAt(siteX) + 0.004f, arm.ZAt(siteX));
            Vector3 dir = site - chamberBottom;
            var tubing = B.Child(bag, "Tubing", new Vector3(0, -0.222f, 0));
            tubing.localRotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            P(tubing, "Line", PrimitiveType.Cylinder, new Vector3(0, -dir.magnitude * 0.5f, 0), new Vector3(0.005f, dir.magnitude * 0.5f, 0.005f), Vector3.zero, m.Tube);
            var clamp = B.Child(tubing, "RollerClamp", new Vector3(0, -0.17f, 0));
            clamp.rotation = Quaternion.LookRotation(view - (hook.position + Vector3.down * 0.38f)) * Quaternion.Euler(0, 180, 0);
            P(clamp, "Body", PrimitiveType.Cube, Vector3.zero, new Vector3(0.024f, 0.055f, 0.016f), Vector3.zero, m.PlasticWhite);
            var wheel = B.Child(clamp, "Wheel", new Vector3(0, 0.005f, -0.01f));
            P(wheel, "Disc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.02f, 0.004f, 0.02f), new Vector3(0, 0, 90), m.Tourniquet);
            P(wheel, "Notch", PrimitiveType.Cube, new Vector3(0, 0.009f, 0), new Vector3(0.009f, 0.003f, 0.003f), Vector3.zero, m.PlasticWhite);
            var clampCol = clamp.gameObject.AddComponent<BoxCollider>();
            clampCol.size = new Vector3(0.05f, 0.08f, 0.04f);
            P(root.transform, "IVSiteTape", PrimitiveType.Cube, site + new Vector3(0, -0.002f, 0), new Vector3(0.035f, 0.004f, 0.03f), Vector3.zero, m.PlasticWhite);

            bag.SetPositionAndRotation(new Vector3(-0.66f, 0.785f, 0.1f), Quaternion.Euler(90, 0, 0));

            var drop = P(root.transform, "Drop", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.006f, Vector3.zero, m.Liquid);
            drop.SetActive(false);

            // Afficheur de débit sur le pied
            var dispPos = new Vector3(-0.5f, 1.02f, 0.08f);
            var disp = B.Child(root.transform, "FlowDisplay", dispPos);
            disp.rotation = Quaternion.LookRotation(dispPos - view);
            P(disp, "Box", PrimitiveType.Cube, new Vector3(0, 0, 0.02f), new Vector3(0.13f, 0.1f, 0.04f), Vector3.zero, m.Display);
            P(disp, "Screen", PrimitiveType.Cube, new Vector3(0, 0.005f, -0.002f), new Vector3(0.115f, 0.075f, 0.001f), Vector3.zero, B.Mat("M_PumpScreen", B.Hex("07100C"), 0.9f, 0f, B.Hex("0A2014")));
            // Devant la vitre (face avant de l'écran à z = -0,0025)
            var display = Label(disp, "Readout", new Vector3(0, 0.005f, -0.004f), Quaternion.identity, "", 0.42f, new Color(0.94f, 0.9f, 0.78f), new Vector2(0.11f, 0.075f));

            P(root.transform, "Card", PrimitiveType.Cube, new Vector3(-0.74f, 0.771f, -0.1f), new Vector3(0.11f, 0.002f, 0.07f), new Vector3(0, 8, 0), m.Paper);
            var prescription = Label(root.transform, "Prescription", new Vector3(-0.74f, 0.7735f, -0.1f), Quaternion.Euler(90, 8, 0),
                "<b>PRESCRIPTION</b>\nNaCl 0,9 %\n<b>30 gouttes/min</b>", 0.1f, new Color(0.12f, 0.12f, 0.16f), new Vector2(0.1f, 0.06f));

            var st = Station<IVStation>(root, "Perfusion", view, look, a, bed.Sheet, bag.GetComponentInChildren<Renderer>());
            B.Set(st, "bag", bag);
            B.Set(st, "bagCollider", bagCol);
            B.Set(st, "prescription", prescription);
            B.Set(st, "bagHook", hook);
            B.Set(st, "tubing", tubing.gameObject);
            B.Set(st, "roller", wheel);
            B.Set(st, "rollerCollider", clampCol);
            B.Set(st, "drop", drop.transform);
            B.Set(st, "dropFrom", dropFrom);
            B.Set(st, "dropTo", dropTo);
            B.Set(st, "display", display);
            B.Set(st, "hangClip", a.Crinkle);
            B.Set(st, "dripClip", a.Drip);
            B.Set(st, "tickClip", a.Tick);
            return st;
        }

        // ------------------------------------------------------------------ 4. Pansement

        private static GameObject BuildDressing(Mt m, A a)
        {
            var root = new GameObject("Care_Dressing");
            // Variante blessée : l'éraflure est peinte sur le bras, la saleté est une fine couche qui épouse la peau
            DressingOn(root, BuildBed(root.transform, m, MowtowPatientBuilder.LoadWounded(PatientName)), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Dressing.prefab");
        }

        private static DressingStation DressingOn(GameObject root, Bed bed, Mt m, A a)
        {
            var woundCenter = bed.Body.Find("WoundCenter");
            var woundPos = woundCenter.position;
            var woundCol = new GameObject("WoundCollider").AddComponent<BoxCollider>();
            woundCol.transform.SetParent(root.transform, false);
            woundCol.transform.SetPositionAndRotation(woundPos, woundCenter.rotation);
            woundCol.size = new Vector3(0.07f, 0.02f, 0.045f);
            var dirt = bed.Body.Find("WoundDirt").GetComponent<Renderer>();

            // Compresse sur pince : pivot au contact, +Z vers la peau
            var swab = new GameObject("Swab").transform;
            swab.SetParent(root.transform, false);
            P(swab, "Pad", PrimitiveType.Cube, new Vector3(0, 0, 0.004f), new Vector3(0.03f, 0.03f, 0.01f), Vector3.zero, B.Mat("M_SwabSoaked", B.Hex("B0703A"), 0.5f));
            P(swab, "Forceps", PrimitiveType.Cylinder, new Vector3(0, 0, -0.05f), new Vector3(0.006f, 0.045f, 0.006f), new Vector3(90, 0, 0), m.Chrome);
            P(swab, "Ring", PrimitiveType.Cylinder, new Vector3(0, 0, -0.1f), new Vector3(0.02f, 0.003f, 0.02f), Vector3.zero, m.Chrome);
            var swabCol = swab.gameObject.AddComponent<BoxCollider>();
            swabCol.center = new Vector3(0, 0, -0.04f);
            swabCol.size = new Vector3(0.04f, 0.04f, 0.11f);
            swab.SetPositionAndRotation(new Vector3(-0.7f, 0.79f, -0.08f), Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 0, 30));

            P(root.transform, "Betadine", PrimitiveType.Cylinder, new Vector3(-0.5f, 0.82f, 0.08f), new Vector3(0.04f, 0.05f, 0.04f), Vector3.zero, m.Betadine);
            P(root.transform, "BetadineCap", PrimitiveType.Cylinder, new Vector3(-0.5f, 0.875f, 0.08f), new Vector3(0.022f, 0.008f, 0.022f), Vector3.zero, m.PlasticWhite);

            // Pansement plissé : 5 bandes qui s'aplatissent
            var bandage = new GameObject("Bandage").transform;
            bandage.SetParent(root.transform, false);
            var creases = new List<Transform>();
            for (int i = 0; i < 5; i++)
            {
                var c = B.Child(bandage, $"Crease_{i}", new Vector3(-0.04f + i * 0.02f, 0.002f + (i % 2) * 0.0005f, 0));
                P(c, "Strip", PrimitiveType.Cube, Vector3.zero, new Vector3(0.0205f, 0.003f, 0.038f), Vector3.zero, m.Bandage);
                if (i >= 1 && i <= 3) P(c, "Gauze", PrimitiveType.Cube, new Vector3(0, -0.0012f, 0), new Vector3(0.019f, 0.002f, 0.024f), Vector3.zero, m.Cotton);
                creases.Add(c);
            }
            var bandCol = bandage.gameObject.AddComponent<BoxCollider>();
            bandCol.size = new Vector3(0.11f, 0.016f, 0.048f);
            bandage.SetPositionAndRotation(new Vector3(-0.58f, 0.772f, 0.06f), Quaternion.Euler(0, -12, 0));
            // Posé à plat sur la peau, aligné sur l'avant-bras (repère de la plaie : X le long du bras, Y = normale)
            var target = B.Child(root.transform, "BandageTarget", woundPos + woundCenter.up * 0.0022f);
            target.rotation = woundCenter.rotation;

            var foam = BuildFoam(root.transform);
            var rub = LoopSource(root.transform, "RubLoop", woundPos, a.Rub);

            var st = Station<DressingStation>(root, "Pansement", BedView, BedLook, a, bed.Sheet);
            B.Set(st, "woundCollider", woundCol);
            B.Set(st, "woundRenderer", dirt);
            // Saleté brune opaque → transparente une fois la plaie nettoyée
            var so = new SerializedObject(st);
            so.FindProperty("dirtyColor").colorValue = new Color(0.3f, 0.16f, 0.07f, 0.95f);
            so.FindProperty("cleanColor").colorValue = new Color(0.3f, 0.16f, 0.07f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            B.Set(st, "swab", swab);
            B.Set(st, "swabCollider", swabCol);
            B.Set(st, "foam", foam);
            B.Set(st, "rubLoop", rub);
            B.Set(st, "bandage", bandage);
            B.Set(st, "bandageCollider", bandCol);
            B.Set(st, "bandageTarget", target);
            B.SetArray(st, "creases", creases.Cast<Object>().ToArray());
            B.Set(st, "ripClip", a.Rip);
            B.Set(st, "pressClip", a.Press);
            return st;
        }

        private static ParticleSystem BuildFoam(Transform parent)
        {
            var go = B.Child(parent, "Foam", Vector3.zero).gameObject;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.005f, 0.03f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.011f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.9f, 0.9f), new Color(0.95f, 0.85f, 0.7f, 0.7f));
            main.gravityModifier = 0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            return ps;
        }

        // ------------------------------------------------------------------ 5. Médicaments

        private static GameObject BuildPills(Mt m, A a)
        {
            var root = new GameObject("Care_Pills");
            PillsOn(root, m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Pills.prefab");
        }

        private static PillStation PillsOn(GameObject root, Mt m, A a)
        {
            var view = new Vector3(-0.04f, 1.08f, -0.24f);
            var look = new Vector3(-0.04f, 0.75f, 0.1f);

            var desk = B.Child(root.transform, "Desk", Vector3.zero);
            var top = P(desk, "Top", PrimitiveType.Cube, new Vector3(0, 0.73f, 0.12f), new Vector3(1.2f, 0.04f, 0.6f), Vector3.zero, m.Wood, true);
            foreach (var c in new[] { new Vector2(-0.56f, -0.14f), new Vector2(0.56f, -0.14f), new Vector2(-0.56f, 0.38f), new Vector2(0.56f, 0.38f) })
                P(desk, "Leg", PrimitiveType.Cube, new Vector3(c.x, 0.355f, c.y), new Vector3(0.04f, 0.71f, 0.04f), Vector3.zero, m.Wood);
            P(desk, "Back", PrimitiveType.Cube, new Vector3(0, 1.0f, 0.43f), new Vector3(1.2f, 0.5f, 0.02f), Vector3.zero, m.Wood, true);
            P(desk, "Shelf", PrimitiveType.Cube, new Vector3(0, 1.1f, 0.35f), new Vector3(1.18f, 0.02f, 0.14f), Vector3.zero, m.Wood);
            for (int i = 0; i < 6; i++)
                P(desk, $"Box_{i}", PrimitiveType.Cube, new Vector3(-0.45f + i * 0.17f, 1.16f, 0.36f), new Vector3(0.12f, 0.1f, 0.08f), Vector3.zero, i % 2 == 0 ? m.PlasticWhite : m.Organizer);

            // Pilulier
            var org = B.Child(root.transform, "PillOrganizer", Vector3.zero);
            P(org, "Base", PrimitiveType.Cube, new Vector3(0.2f, 0.756f, 0.12f), new Vector3(0.32f, 0.012f, 0.11f), Vector3.zero, m.Organizer);
            for (int i = 0; i <= 3; i++)
                P(org, $"Wall_{i}", PrimitiveType.Cube, new Vector3(0.04f + i * 0.106f, 0.772f, 0.12f), new Vector3(0.004f, 0.022f, 0.11f), Vector3.zero, m.Organizer);
            P(org, "Front", PrimitiveType.Cube, new Vector3(0.2f, 0.772f, 0.066f), new Vector3(0.32f, 0.022f, 0.004f), Vector3.zero, m.Organizer);
            P(org, "Back", PrimitiveType.Cube, new Vector3(0.2f, 0.772f, 0.174f), new Vector3(0.32f, 0.022f, 0.004f), Vector3.zero, m.Organizer);
            string[] names = { "MATIN", "MIDI", "SOIR" };
            var comps = new List<Collider>();
            var anchors = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                float x = 0.093f + i * 0.106f;
                var cGo = B.Child(org, $"Compartment_{names[i]}", new Vector3(x, 0.775f, 0.12f));
                var bc = cGo.gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.1f, 0.03f, 0.1f);
                comps.Add(bc);
                anchors.Add(B.Child(org, $"Anchor_{names[i]}", new Vector3(x, 0.768f, 0.12f)));
                Label(org, $"Label_{names[i]}", new Vector3(x, 0.7515f, 0.05f), Quaternion.Euler(90, 0, 0), "<b>" + names[i] + "</b>", 0.2f, B.DirtyWhite, new Vector2(0.1f, 0.025f));
            }

            // Coupelles de comprimés, deux rangées : formes, tailles et couleurs bien distinctes
            var pills = new List<Pill>();
            var kinds = new (string name, string label, Material mat)[]
            {
                ("White", "BLANC", m.PillWhite), ("Red", "ROUGE", m.PillRed), ("Yellow", "JAUNE", m.PillYellow),
                ("Blue", "BLEU", m.PillBlue), ("Green", "VERT", m.PillGreen), ("Orange", "ORANGE", m.PillOrange),
            };
            for (int k = 0; k < kinds.Length; k++)
            {
                var dishPos = new Vector3(-0.42f + (k % 3) * 0.13f, 0.756f, k < 3 ? 0.27f : 0.13f);
                P(root.transform, $"Dish_{k}", PrimitiveType.Cylinder, dishPos, new Vector3(0.1f, 0.006f, 0.1f), Vector3.zero, m.PlasticWhite);
                Label(root.transform, $"Dish_Label_{k}", dishPos + new Vector3(0f, -0.0015f, -0.058f), Quaternion.Euler(90, 0, 0), "<b>" + kinds[k].label + "</b>", 0.13f, new Color(0.12f, 0.12f, 0.16f), new Vector2(0.1f, 0.016f));
                for (int i = 0; i < 4; i++)
                {
                    var off = new Vector3((i % 2 == 0 ? -1 : 1) * 0.018f, 0.009f, (i < 2 ? -1 : 1) * 0.017f);
                    string n = $"Pill_{kinds[k].name}_{i}";
                    Material mat = kinds[k].mat;
                    GameObject g = k switch
                    {
                        0 => P(root.transform, n, PrimitiveType.Cylinder, dishPos + off, new Vector3(0.016f, 0.003f, 0.016f), Vector3.zero, mat),          // petit comprimé plat
                        1 => P(root.transform, n, PrimitiveType.Capsule, dishPos + off, new Vector3(0.009f, 0.011f, 0.009f), new Vector3(0, 30 * i, 90), mat), // gélule
                        2 => P(root.transform, n, PrimitiveType.Sphere, dishPos + off, Vector3.one * 0.01f, Vector3.zero, mat),                              // bille
                        3 => P(root.transform, n, PrimitiveType.Cylinder, dishPos + off, new Vector3(0.026f, 0.005f, 0.018f), new Vector3(0, 25 * i, 0), mat),  // gros ovale
                        4 => P(root.transform, n, PrimitiveType.Cube, dishPos + off, new Vector3(0.013f, 0.005f, 0.013f), new Vector3(0, 45, 0), mat),        // losange
                        _ => P(root.transform, n, PrimitiveType.Capsule, dishPos + off, new Vector3(0.008f, 0.016f, 0.008f), new Vector3(0, -30 * i, 90), mat), // longue gélule
                    };
                    var col = g.AddComponent<BoxCollider>();
                    Vector3 s = g.transform.localScale;
                    col.size = new Vector3(0.026f / s.x, 0.026f / s.y, 0.026f / s.z);
                    var pill = g.AddComponent<Pill>();
                    var so = new SerializedObject(pill);
                    so.FindProperty("kind").intValue = k;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    pills.Add(pill);
                }
            }

            P(root.transform, "Prescription", PrimitiveType.Cube, new Vector3(-0.23f, 0.752f, -0.08f), new Vector3(0.3f, 0.002f, 0.15f), new Vector3(0, 3, 0), m.Paper);
            var prescription = Label(root.transform, "PrescriptionText", new Vector3(-0.23f, 0.7535f, -0.08f), Quaternion.Euler(90, 3, 0),
                "<b>ORDONNANCE</b>", 0.15f, new Color(0.1f, 0.1f, 0.16f), new Vector2(0.28f, 0.14f));
            prescription.alignment = TextAlignmentOptions.TopLeft;

            // Lampe à lumière neutre (une lumière trop chaude confond le blanc et le jaune)
            var lampGo = B.Child(root.transform, "DeskLamp", new Vector3(0.48f, 1.0f, 0.3f));
            P(lampGo, "Shade", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.12f, 0.04f, 0.12f), new Vector3(20, 0, 0), m.Dark);
            P(root.transform, "LampPole", PrimitiveType.Cylinder, new Vector3(0.48f, 0.86f, 0.32f), new Vector3(0.015f, 0.12f, 0.015f), Vector3.zero, m.Chrome);
            var light = B.Child(lampGo, "Light", new Vector3(0, -0.05f, 0)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.intensity = 0.8f;
            light.range = 1.6f;
            light.shadows = LightShadows.Soft;

            var st = Station<PillStation>(root, "Médicaments", view, look, a, top.GetComponent<Renderer>());
            { var hso = new SerializedObject(st); hso.FindProperty("hideHudPanel").boolValue = true; hso.ApplyModifiedPropertiesWithoutUndo(); }
            B.SetArray(st, "pills", pills.Cast<Object>().ToArray());
            B.SetArray(st, "compartments", comps.Cast<Object>().ToArray());
            B.SetArray(st, "compartmentAnchors", anchors.Cast<Object>().ToArray());
            B.Set(st, "clinkClip", a.Clink);
            B.Set(st, "rattleClip", a.Rattle);
            B.Set(st, "prescriptionText", prescription);
            return st;
        }

        // ------------------------------------------------------------------ 6. Glycémie capillaire

        private static GameObject BuildGlucose(Mt m, A a)
        {
            var root = new GameObject("Care_Glucose");
            GlucoseOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Glucose.prefab");
        }

        private static GlucoseStation GlucoseOn(GameObject root, Bed bed, Mt m, A a)
        {
            var bones = bed.Body.GetComponentsInChildren<Transform>();
            var tip = bones.First(t => t.name.StartsWith("index_end_l")).position;
            var mid = bones.First(t => t.name.StartsWith("index_03_l")).position;
            var blood = B.Mat("M_Sang", B.Hex("5A0608"), 0.92f, 0f, B.Hex("3A0204") * 0.3f);

            // Doigt : zone cliquable autour des deux dernières phalanges
            var fingerCol = new GameObject("FingerCollider").AddComponent<BoxCollider>();
            fingerCol.transform.SetParent(root.transform, false);
            fingerCol.transform.position = (tip + mid) * 0.5f;
            fingerCol.size = new Vector3(0.045f, 0.03f, 0.035f);

            // Goutte sur la pulpe, côté joueuse ; filet quand elle coule
            var dropPos = tip + new Vector3(-0.002f, 0.009f, -0.004f);
            var drop = P(root.transform, "Drop", PrimitiveType.Sphere, dropPos, Vector3.one * 0.006f, Vector3.zero, blood);
            var drip = P(root.transform, "Drip", PrimitiveType.Cylinder, dropPos + new Vector3(0f, -0.01f, -0.006f), new Vector3(0.003f, 0.01f, 0.003f), new Vector3(25f, 0f, 0f), blood);

            // Autopiqueur : stylo, pivot à la pointe, +Z vers la peau
            var lancet = new GameObject("Lancet").transform;
            lancet.SetParent(root.transform, false);
            P(lancet, "Body", PrimitiveType.Cylinder, new Vector3(0, 0, -0.045f), new Vector3(0.016f, 0.04f, 0.016f), new Vector3(90, 0, 0), B.Mat("M_Autopiqueur", B.Hex("2E6FB8"), 0.55f));
            P(lancet, "Tip", PrimitiveType.Cylinder, new Vector3(0, 0, -0.003f), new Vector3(0.011f, 0.004f, 0.011f), new Vector3(90, 0, 0), m.PlasticWhite);
            P(lancet, "Button", PrimitiveType.Cylinder, new Vector3(0, 0, -0.088f), new Vector3(0.01f, 0.004f, 0.01f), new Vector3(90, 0, 0), m.Rubber);
            var lancetCol = lancet.gameObject.AddComponent<BoxCollider>();
            lancetCol.center = new Vector3(0, 0, -0.045f);
            lancetCol.size = new Vector3(0.03f, 0.03f, 0.1f);
            lancet.SetLocalPositionAndRotation(new Vector3(-0.68f, 0.778f, -0.1f), Quaternion.LookRotation(new Vector3(1f, 0f, 0.3f)));
            var lancetOn = B.Child(root.transform, "LancetOnFinger", tip + new Vector3(0f, 0.012f, -0.002f));
            lancetOn.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            // Lecteur de glycémie : pivot au bout de la bandelette, +Z = bandelette
            var meter = new GameObject("Glucometer").transform;
            meter.SetParent(root.transform, false);
            P(meter, "Body", PrimitiveType.Cube, new Vector3(0, 0, -0.065f), new Vector3(0.05f, 0.016f, 0.08f), Vector3.zero, m.Display);
            P(meter, "Screen", PrimitiveType.Cube, new Vector3(0, 0.0081f, -0.07f), new Vector3(0.038f, 0.001f, 0.032f), Vector3.zero,
                B.Mat("M_Glucometre_Ecran", B.Hex("9DB59A"), 0.8f, 0f, B.Hex("9DB59A") * 0.35f));
            P(meter, "Strip", PrimitiveType.Cube, new Vector3(0, 0, -0.012f), new Vector3(0.007f, 0.0012f, 0.026f), Vector3.zero, m.PlasticWhite);
            var screen = Label(meter, "Value", new Vector3(0, 0.0089f, -0.07f), Quaternion.Euler(90, 0, 0), "", 0.12f, new Color(0.08f, 0.12f, 0.08f), new Vector2(0.036f, 0.03f));
            var meterCol = meter.gameObject.AddComponent<BoxCollider>();
            meterCol.center = new Vector3(0, 0, -0.055f);
            meterCol.size = new Vector3(0.055f, 0.025f, 0.11f);
            meter.SetLocalPositionAndRotation(new Vector3(-0.5f, 0.778f, 0.02f), Quaternion.Euler(0, 160, 0));
            var meterOn = B.Child(root.transform, "MeterOnDrop", dropPos + new Vector3(0f, 0.002f, -0.003f));
            meterOn.rotation = Quaternion.LookRotation(new Vector3(0f, -0.35f, 1f));

            var st = Station<GlucoseStation>(root, "Glycémie", BedView, BedLook, a, bed.Sheet, lancet.GetComponentInChildren<Renderer>());
            B.Set(st, "lancet", lancet);
            B.Set(st, "lancetCollider", lancetCol);
            B.Set(st, "lancetOnFinger", lancetOn);
            B.Set(st, "fingerCollider", fingerCol);
            B.Set(st, "drop", drop.transform);
            B.Set(st, "drip", drip.transform);
            B.Set(st, "meter", meter);
            B.Set(st, "meterCollider", meterCol);
            B.Set(st, "meterOnDrop", meterOn);
            B.Set(st, "screen", screen);
            B.Set(st, "clickClip", a.Needle);
            B.Set(st, "beepClip", AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/Horror/sfx_monitor_beep.wav"));
            B.Set(st, "pressClip", a.Press);
            drop.SetActive(false);
            drip.SetActive(false);
            return st;
        }

        // ------------------------------------------------------------------ 7. Auscultation

        private static GameObject BuildAuscultation(Mt m, A a)
        {
            var root = new GameObject("Care_Auscultation");
            AuscultationOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Auscultation.prefab");
        }

        private static AuscultationStation AuscultationOn(GameObject root, Bed bed, Mt m, A a)
        {
            var bones = bed.Body.GetComponentsInChildren<Transform>();
            var spine = bones.First(t => t.name.StartsWith("spine_03")).position;

            // Relief de la poitrine : le drap est rabattu pendant le soin, seul le corps compte
            var grid = ChestSurface(bed, spine);
            const int res = ChestRes;
            var origin = grid.Origin;
            var size = grid.Size;
            var heights = grid.Heights;
            float H(Vector3 p) => grid.At(p);
            var fold = FoldFor(bed, spine);

            // Quatre foyers (la patiente a la tête vers +X, son côté gauche vers -Z)
            // Au-dessus du drap (il remonte jusque sous les bras)
            var offsets = new[] { new Vector2(0.065f, 0.035f), new Vector2(0.065f, -0.03f), new Vector2(0.03f, -0.012f), new Vector2(0.015f, -0.06f) };
            var markerMat = Transparent("M_Repere_Auscultation", new Color(0.5f, 0.85f, 1f, 0.55f), 0.4f);
            var points = new List<Object>();
            var markers = new List<Object>();
            for (int i = 0; i < offsets.Length; i++)
            {
                var p = new Vector3(spine.x + offsets[i].x, 0f, spine.z + offsets[i].y);
                p.y = H(p);
                var pt = B.Child(root.transform, $"Foyer_{i + 1}", p);
                points.Add(pt);
                var mk = P(root.transform, $"Repere_{i + 1}", PrimitiveType.Cylinder, p + Vector3.up * 0.0015f, new Vector3(0.02f, 0.0005f, 0.02f), Vector3.zero, markerMat);
                mk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                markers.Add(mk.GetComponent<Renderer>());
            }

            // Pavillon : pivot au contact, +Y = normale
            var piece = new GameObject("ChestPiece").transform;
            piece.SetParent(root.transform, false);
            P(piece, "Diaphragm", PrimitiveType.Cylinder, new Vector3(0, 0.003f, 0), new Vector3(0.036f, 0.003f, 0.036f), Vector3.zero, m.Chrome);
            P(piece, "Ring", PrimitiveType.Cylinder, new Vector3(0, 0.0015f, 0), new Vector3(0.038f, 0.0015f, 0.038f), Vector3.zero, m.Rubber);
            P(piece, "Stem", PrimitiveType.Cylinder, new Vector3(0, 0.011f, 0), new Vector3(0.008f, 0.006f, 0.008f), Vector3.zero, m.Chrome);
            var pieceCol = piece.gameObject.AddComponent<BoxCollider>();
            pieceCol.center = new Vector3(0, 0.008f, 0);
            pieceCol.size = new Vector3(0.05f, 0.03f, 0.05f);
            // Posé sur le flanc gauche de la patiente, bien dans le champ de la caméra
            var rest = new Vector3(spine.x - 0.06f, 0f, spine.z - 0.115f);
            rest.y = H(rest) + 0.002f;
            piece.localPosition = rest;

            var view = new Vector3(spine.x, 1.14f, spine.z - 0.36f);
            var look = new Vector3(spine.x + 0.04f, origin.y, spine.z - 0.02f);
            ExamLamp(root, new Vector3(spine.x - 0.25f, 1.6f, spine.z - 0.25f), new Vector3(spine.x + 0.02f, spine.y, spine.z));
            var anchor = B.Child(root.transform, "TubeAnchor", view + new Vector3(0.06f, -0.12f, 0.08f));
            var tube = B.Child(root.transform, "Tube", Vector3.zero).gameObject.AddComponent<LineRenderer>();
            tube.useWorldSpace = true;
            tube.positionCount = 14;
            tube.widthMultiplier = 0.007f;
            tube.numCapVertices = 2;
            tube.sharedMaterial = m.Rubber;
            tube.shadowCastingMode = ShadowCastingMode.Off;

            var st = Station<AuscultationStation>(root, "Auscultation", view, look, a, bed.Sheet, piece.GetComponentInChildren<Renderer>());
            B.Set(st, "chestPiece", piece);
            B.Set(st, "chestPieceCollider", pieceCol);
            B.SetArray(st, "points", points.ToArray());
            B.SetArray(st, "markers", markers.ToArray());
            B.Set(st, "tube", tube);
            B.Set(st, "tubeAnchor", anchor);
            B.Set(st, "sheetFold", fold);
            var so = new SerializedObject(st);
            var hp = so.FindProperty("heights");
            hp.arraySize = heights.Length;
            for (int i = 0; i < heights.Length; i++) hp.GetArrayElementAtIndex(i).floatValue = heights[i];
            so.FindProperty("res").intValue = res;
            so.FindProperty("gridOrigin").vector3Value = origin;
            so.FindProperty("gridSize").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
            B.Set(st, "heartClip", a.Heart);
            B.Set(st, "touchClip", a.Press);
            return st;
        }

        // ------------------------------------------------------------------ Torse : relief et drap rabattu

        private const int ChestRes = 9;

        private struct ChestGrid
        {
            public float[] Heights;
            public Vector3 Origin;
            public Vector2 Size;

            /// <summary>Hauteur de la peau au point le plus proche de la grille.</summary>
            public float At(Vector3 p)
            {
                float u = Mathf.Clamp01((p.x - Origin.x) / Size.x) * (ChestRes - 1), v = Mathf.Clamp01((p.z - Origin.z) / Size.y) * (ChestRes - 1);
                return Heights[Mathf.RoundToInt(v) * ChestRes + Mathf.RoundToInt(u)];
            }
        }

        /// <summary>Grille de hauteurs du torse (corps seul), mesurée sur le maillage posé.</summary>
        private static ChestGrid ChestSurface(Bed bed, Vector3 spine)
        {
            const int res = ChestRes;
            var origin = new Vector3(spine.x - 0.08f, 0f, spine.z - 0.13f);
            var size = new Vector2(0.18f, 0.26f);
            var verts = new List<Vector3>();
            if (bed.Head is SkinnedMeshRenderer smr)
            {
                var baked = new Mesh();
                // Cuit avec l'échelle du renderer, puis repère monde (vérifié : boîte identique à celle du renderer)
                smr.BakeMesh(baked, true);
                verts.AddRange(baked.vertices.Select(v => smr.transform.TransformPoint(v)));
                Object.DestroyImmediate(baked);
            }
            var heights = new float[res * res];
            float cell = size.x / (res - 1);
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float x = origin.x + size.x * i / (res - 1), z = origin.z + size.y * j / (res - 1);
                    float best = spine.y + 0.05f;
                    foreach (var v in verts)
                        if (Mathf.Abs(v.x - x) < cell * 0.6f + 0.006f && Mathf.Abs(v.z - z) < cell * 0.6f + 0.006f && v.y > best) best = v.y;
                    heights[j * res + i] = best;
                }
            origin.y = spine.y + 0.08f;
            return new ChestGrid { Heights = heights, Origin = origin, Size = size };
        }

        /// <summary>Repli du drap (un seul par lit, partagé par l'auscultation et l'ECG) : le haut descend sous le torse.</summary>
        private static SheetFold FoldFor(Bed bed, Vector3 spine)
        {
            var smr = (SkinnedMeshRenderer)bed.Sheet;
            var fold = smr.GetComponent<SheetFold>();
            if (fold == null) fold = smr.gameObject.AddComponent<SheetFold>();
            const float pivot = -0.985f;
            float top = smr.sharedMesh.bounds.max.x; // repère du drap = repère du lit
            float goal = spine.x - 0.2f;
            var so = new SerializedObject(fold);
            so.FindProperty("chest").objectReferenceValue = smr.bones.Length > 1 ? smr.bones[1] : null;
            so.FindProperty("pivotX").floatValue = pivot;
            so.FindProperty("foldedScale").floatValue = Mathf.Clamp((goal - pivot) / Mathf.Max(0.1f, top - pivot), 0.5f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return fold;
        }

        /// <summary>Lampe d'examen propre au poste (allumée seulement quand ce soin est le prochain).</summary>
        private static void ExamLamp(GameObject root, Vector3 pos, Vector3 target, float intensity = 1.5f)
        {
            var lamp = B.Child(root.transform, "Lampe_Examen", pos).gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.rotation = Quaternion.LookRotation(target - pos);
            lamp.spotAngle = 60f;
            lamp.innerSpotAngle = 30f;
            lamp.color = B.HeadlightWarm;
            lamp.intensity = intensity;
            lamp.range = 2.2f;
            lamp.shadows = LightShadows.Soft;
        }

        /// <summary>Point du visage le plus haut près du front (sommet du crâne vers +X, visage vers le haut).</summary>
        private static Vector3 Forehead(Bed bed, Vector3 head)
        {
            var best = head + new Vector3(0.06f, 0.09f, 0f);
            if (bed.Head is SkinnedMeshRenderer smr)
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                float top = float.NegativeInfinity;
                foreach (var lv in baked.vertices)
                {
                    var v = smr.transform.TransformPoint(lv);
                    if (Mathf.Abs(v.z - head.z) > 0.02f || v.x < head.x + 0.02f || v.x > head.x + 0.09f) continue;
                    if (v.y > top) { top = v.y; best = v; }
                }
                Object.DestroyImmediate(baked);
            }
            return best;
        }

        // ------------------------------------------------------------------ 8. Température

        private static GameObject BuildThermometer(Mt m, A a)
        {
            var root = new GameObject("Care_Temperature");
            ThermometerOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_Temperature.prefab");
        }

        private static ThermometerStation ThermometerOn(GameObject root, Bed bed, Mt m, A a)
        {
            var bones = bed.Body.GetComponentsInChildren<Transform>();
            var head = bones.First(t => t.name == "head" || t.name.StartsWith("head_")).position;
            var front = Forehead(bed, head);

            // Collider de la tête (actif seulement pendant ce soin) : sa calotte passe par le front
            var headCol = new GameObject("HeadCollider").AddComponent<SphereCollider>();
            headCol.transform.SetParent(root.transform, false);
            headCol.radius = 0.09f;
            headCol.transform.position = front + Vector3.down * 0.09f;

            var target = B.Child(root.transform, "Repere_Front", front);

            // Thermomètre frontal : pivot à la sonde, +Z vers la peau, écran sur la face +X
            var thermo = new GameObject("Thermometre").transform;
            thermo.SetParent(root.transform, false);
            var white = B.Mat("M_Thermometre", B.Hex("ECEEF0"), 0.7f);
            P(thermo, "Corps", PrimitiveType.Cube, new Vector3(0, 0, -0.06f), new Vector3(0.03f, 0.022f, 0.11f), Vector3.zero, white);
            P(thermo, "Sonde", PrimitiveType.Cylinder, new Vector3(0, 0, -0.004f), new Vector3(0.016f, 0.004f, 0.016f), new Vector3(90, 0, 0), m.Rubber);
            P(thermo, "Ecran", PrimitiveType.Cube, new Vector3(0.0152f, 0, -0.065f), new Vector3(0.001f, 0.016f, 0.034f), Vector3.zero,
                B.Mat("M_Thermometre_Ecran", B.Hex("A8C4A2"), 0.85f, 0f, B.Hex("A8C4A2") * 0.4f));
            P(thermo, "Bouton", PrimitiveType.Cube, new Vector3(0.0152f, 0, -0.098f), new Vector3(0.002f, 0.01f, 0.01f), Vector3.zero, B.Mat("M_Thermometre_Bouton", B.Hex("2E6FB8"), 0.5f));
            var screen = Label(thermo, "Valeur", new Vector3(0.0164f, 0, -0.065f), Quaternion.LookRotation(Vector3.left, Vector3.back), "", 0.12f, new Color(0.1f, 0.16f, 0.1f), new Vector2(0.034f, 0.016f));
            var thermoCol = thermo.gameObject.AddComponent<BoxCollider>();
            thermoCol.center = new Vector3(0, 0, -0.06f);
            thermoCol.size = new Vector3(0.045f, 0.035f, 0.125f);
            // Posé sur l'oreiller, côté soignante, écran vers le plafond
            thermo.localPosition = new Vector3(head.x + 0.03f, 0.668f, head.z - 0.2f);
            thermo.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);

            var view = new Vector3(head.x - 0.14f, 1.16f, head.z - 0.3f);
            var look = front + new Vector3(-0.03f, -0.04f, -0.04f);
            ExamLamp(root, new Vector3(head.x - 0.3f, 1.55f, head.z - 0.2f), front, 1.3f);
            var st = Station<ThermometerStation>(root, "Température", view, look, a, bed.Sheet, thermo.GetComponentInChildren<Renderer>());
            B.Set(st, "thermometer", thermo);
            B.Set(st, "thermometerCollider", thermoCol);
            B.Set(st, "headCollider", headCol);
            B.Set(st, "target", target);
            B.Set(st, "screen", screen);
            B.Set(st, "beepClip", AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/Horror/sfx_monitor_beep.wav"));
            B.Set(st, "touchClip", a.Press);
            return st;
        }

        // ------------------------------------------------------------------ 9. ECG

        private static GameObject BuildEcg(Mt m, A a)
        {
            var root = new GameObject("Care_ECG");
            EcgOn(root, BuildBed(root.transform, m), m, a);
            return B.SavePrefab(root, PrefabDir + "/Care_ECG.prefab");
        }

        private static EcgStation EcgOn(GameObject root, Bed bed, Mt m, A a)
        {
            var bones = bed.Body.GetComponentsInChildren<Transform>();
            var spine = bones.First(t => t.name.StartsWith("spine_03")).position;
            var head = bones.First(t => t.name == "head" || t.name.StartsWith("head_")).position;
            var grid = ChestSurface(bed, spine);
            var fold = FoldFor(bed, spine);

            // Rouge (bras droit), jaune (bras gauche), vert (jambe gauche), noir (jambe droite) ;
            // la tête est vers +X, le côté gauche de la patiente vers -Z
            Color[] colors = { B.Hex("D63A3A"), B.Hex("E8C238"), B.Hex("3FA45A"), B.Hex("26262A") };
            string[] names = { "Rouge", "Jaune", "Vert", "Noir" };
            var offsets = new[] { new Vector2(0.08f, 0.09f), new Vector2(0.08f, -0.09f), new Vector2(-0.06f, -0.08f), new Vector2(-0.06f, 0.08f) };

            // Carte d'électrodes posée sur le drap rabattu, au niveau du ventre (elle n'apparaît qu'une fois le drap replié) :
            // hauteur du drap replié = hauteur d'origine un peu plus haut sur le corps (le drap est tassé vers les pieds)
            var cardPos = new Vector3(spine.x - 0.25f, 0f, spine.z - 0.03f);
            {
                var sheetSmr = (SkinnedMeshRenderer)bed.Sheet;
                var fso = new SerializedObject(fold);
                float k = fso.FindProperty("foldedScale").floatValue, pivot = fso.FindProperty("pivotX").floatValue;
                float srcX = pivot + (cardPos.x - pivot) / k;
                float top = 0.62f;
                foreach (var v in sheetSmr.sharedMesh.vertices)
                    if (Mathf.Abs(v.x - srcX) < 0.04f && Mathf.Abs(v.z - cardPos.z) < 0.05f && v.y > top) top = v.y;
                cardPos.y = top + 0.012f;
            }
            var card = P(root.transform, "Carte_Electrodes", PrimitiveType.Cube, cardPos, new Vector3(0.1f, 0.002f, 0.075f), new Vector3(0f, -8f, 0f), m.Paper);
            var cardRot = Quaternion.Euler(0f, -8f, 0f);

            var targets = new List<Object>();
            var markers = new List<Object>();
            var electrodes = new List<Object>();
            var colliders = new List<Object>();
            var wires = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                var mat = B.Mat("M_Electrode_" + names[i], colors[i], 0.5f);
                var p = new Vector3(spine.x + offsets[i].x, 0f, spine.z + offsets[i].y);
                p.y = grid.At(p) + 0.001f;
                targets.Add(B.Child(root.transform, "Repere_" + names[i], p));
                // Pastille opaque et lumineuse de la couleur de l'électrode, cerclée de blanc
                var glowCol = colors[i] == B.Hex("26262A") ? B.Hex("3A3A44") : colors[i];
                var mk = P(root.transform, "Marqueur_" + names[i], PrimitiveType.Cylinder, p + Vector3.up * 0.003f, new Vector3(0.03f, 0.0008f, 0.03f), Vector3.zero,
                    B.Mat("M_Repere_ECG_" + names[i], glowCol, 0.3f, 0f, glowCol * 0.45f));
                mk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var ring = P(mk.transform, "Cercle", PrimitiveType.Cylinder, new Vector3(0f, -0.4f, 0f), new Vector3(1.22f, 0.8f, 1.22f), Vector3.zero,
                    B.Mat("M_Repere_ECG_Cercle", B.Hex("E8E8E0"), 0.3f, 0f, B.Hex("E8E8E0") * 0.15f));
                ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                markers.Add(mk.GetComponent<Renderer>());

                // Électrode : pastille blanche et bouton-pression coloré
                var e = new GameObject("Electrode_" + names[i]).transform;
                e.SetParent(root.transform, false);
                P(e, "Pastille", PrimitiveType.Cylinder, new Vector3(0, 0.0008f, 0), new Vector3(0.022f, 0.0008f, 0.022f), Vector3.zero, m.PlasticWhite);
                P(e, "Pression", PrimitiveType.Cylinder, new Vector3(0, 0.003f, 0), new Vector3(0.009f, 0.002f, 0.009f), Vector3.zero, mat);
                var col = e.gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.004f, 0);
                col.size = new Vector3(0.028f, 0.012f, 0.028f);
                var local = new Vector3((i % 2 == 0 ? -1f : 1f) * 0.025f, 0.0012f, (i < 2 ? 1f : -1f) * 0.018f);
                e.SetPositionAndRotation(card.transform.position + cardRot * local, cardRot);
                electrodes.Add(e);
                colliders.Add(col);

                var w = B.Child(root.transform, "Fil_" + names[i], Vector3.zero).gameObject.AddComponent<LineRenderer>();
                w.useWorldSpace = true;
                w.positionCount = 12;
                w.widthMultiplier = 0.0028f;
                w.sharedMaterial = mat;
                w.shadowCastingMode = ShadowCastingMode.Off;
                wires.Add(w);
            }

            // Moniteur sur pied, de l'autre côté du lit, face à la soignante
            var view = new Vector3(spine.x, 1.14f, spine.z - 0.36f);
            var look = new Vector3(spine.x + 0.02f, 0.86f, spine.z + 0.12f);
            ExamLamp(root, new Vector3(spine.x - 0.3f, 1.6f, spine.z - 0.25f), new Vector3(spine.x - 0.05f, spine.y, spine.z));
            var monPos = new Vector3(spine.x + 0.06f, 0.98f, 1.14f);
            P(root.transform, "Moniteur_Pied", PrimitiveType.Cylinder, new Vector3(monPos.x, 0.45f, monPos.z + 0.02f), new Vector3(0.025f, 0.45f, 0.025f), Vector3.zero, m.Chrome);
            var mon = B.Child(root.transform, "Moniteur_ECG", monPos);
            mon.rotation = Quaternion.LookRotation(monPos - view);
            P(mon, "Boitier", PrimitiveType.Cube, Vector3.zero, new Vector3(0.25f, 0.17f, 0.06f), Vector3.zero, B.Mat("M_Moniteur_ECG", B.Hex("D8DAD4"), 0.5f), true);
            P(mon, "Ecran", PrimitiveType.Cube, new Vector3(0, 0.012f, -0.0305f), new Vector3(0.21f, 0.11f, 0.002f), Vector3.zero, B.Mat("M_Moniteur_ECG_Ecran", B.Hex("04100A"), 0.9f));
            var trace = B.Child(mon, "Trace", new Vector3(0, 0.02f, -0.0325f)).gameObject.AddComponent<LineRenderer>();
            trace.useWorldSpace = false;
            trace.positionCount = 90;
            trace.widthMultiplier = 0.0022f;
            trace.sharedMaterial = B.Mat("M_ECG_Trace", B.Hex("4CFF7A"), 0.5f, 0f, B.Hex("4CFF7A") * 2f);
            trace.shadowCastingMode = ShadowCastingMode.Off;
            trace.alignment = LineAlignment.TransformZ;
            var readout = Label(mon, "Lecture", new Vector3(0.05f, -0.03f, -0.0325f), Quaternion.identity, "", 0.14f, B.Hex("4CFF7A"), new Vector2(0.1f, 0.025f));
            var jack = B.Child(mon, "Prise", new Vector3(-0.1f, -0.085f, -0.02f));
            var monCol = mon.GetComponentInChildren<Collider>();

            var st = Station<EcgStation>(root, "ECG", view, look, a, bed.Sheet, card.GetComponent<Renderer>());
            B.SetArray(st, "electrodes", electrodes.ToArray());
            B.SetArray(st, "electrodeColliders", colliders.ToArray());
            B.SetArray(st, "targets", targets.ToArray());
            B.SetArray(st, "markers", markers.ToArray());
            B.SetArray(st, "wires", wires.ToArray());
            B.Set(st, "jack", jack);
            B.Set(st, "monitorCollider", monCol);
            B.Set(st, "trace", trace);
            B.Set(st, "readout", readout);
            B.Set(st, "sheetFold", fold);
            B.Set(st, "card", card.transform);
            var so = new SerializedObject(st);
            var hp = so.FindProperty("heights");
            hp.arraySize = grid.Heights.Length;
            for (int i = 0; i < grid.Heights.Length; i++) hp.GetArrayElementAtIndex(i).floatValue = grid.Heights[i];
            so.FindProperty("res").intValue = ChestRes;
            so.FindProperty("gridOrigin").vector3Value = grid.Origin;
            so.FindProperty("gridSize").vector2Value = grid.Size;
            so.FindProperty("traceSize").vector2Value = new Vector2(0.19f, 0.07f);
            so.ApplyModifiedPropertiesWithoutUndo();
            B.Set(st, "snapClip", a.Press);
            B.Set(st, "beepClip", AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Placeholder/Horror/sfx_monitor_beep.wav"));
            return st;
        }

        // ------------------------------------------------------------------ Lit de patiente (nuits)

        /// <summary>
        /// Lit complet d'une patiente portant les 7 soins possibles (un enfant « Soin_… » par soin) et un
        /// <see cref="PatientCare"/> qui tire au hasard ceux à faire. Le corps est la variante blessée :
        /// la plaie n'apparaît que si le pansement est tiré. → Prefabs/Care/PatientBed_&lt;nom&gt;.prefab
        /// </summary>
        public static GameObject BuildPatientBed(string patientName)
        {
            Directory.CreateDirectory(PrefabDir);
            patientBody = MowtowPatientBuilder.Load(patientName);
            arm = new MowtowPatientBuilder.ArmProbe(patientBody);
            ArmZ = arm.Z;
            var a = BuildAudio();
            var m = BuildMaterials();

            var root = new GameObject("PatientBed_" + patientName);
            var bed = BuildBed(root.transform, m, MowtowPatientBuilder.LoadWounded(patientName));
            var care = root.AddComponent<PatientCare>();
            B.Set(care, "patientLabel", patientName);
            var hl = root.AddComponent<InteractableHighlight>();
            B.SetArray(hl, "renderers", new Object[] { bed.Sheet });

            GameObject Care(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                return go;
            }

            // Ordre logique d'un passage : constantes, température, auscultation, ECG, glycémie, injection, perfusion, pansement, médicaments
            var vitals = VitalsOn(Care("Soin_Constantes"), bed, m, a);
            var temperature = ThermometerOn(Care("Soin_Temperature"), bed, m, a);
            var auscultation = AuscultationOn(Care("Soin_Auscultation"), bed, m, a);
            var ecg = EcgOn(Care("Soin_ECG"), bed, m, a);
            var glucose = GlucoseOn(Care("Soin_Glycemie"), bed, m, a);
            var injection = InjectionOn(Care("Soin_Injection"), bed, m, a);
            var iv = IVOn(Care("Soin_Perfusion"), bed, m, a);
            var dressing = DressingOn(Care("Soin_Pansement"), bed, m, a);
            // Chariot à médicaments au pied du lit, tourné vers l'allée
            var pillsGo = Care("Soin_Medicaments");
            pillsGo.transform.SetLocalPositionAndRotation(new Vector3(-2.25f, 0f, -0.3f), Quaternion.Euler(0f, -90f, 0f));
            var pills = PillsOn(pillsGo, m, a);
            // Le pilulier se prépare au bureau : on lance ce soin en regardant le bureau, pas la patiente
            var pso = new SerializedObject(pills);
            pso.FindProperty("startAtStation").boolValue = true;
            pso.ApplyModifiedPropertiesWithoutUndo();
            B.Set(pills, "promptText", "Préparer le pilulier");

            // Ce qui reste sur la patiente une fois le soin fait ; le reste (outils de la desserte) est rangé
            var entries = new (CareStation st, string[] keep)[]
            {
                (vitals, new string[0]),
                (temperature, new string[0]),
                (auscultation, new string[0]),
                (ecg, new string[0]),
                (glucose, new[] { "FingerCollider" }),
                (injection, new[] { "Cotton", "Bruise" }),
                (iv, new[] { "IVPole", "BagHook", "IVBag", "Drop", "FlowDisplay", "IVSiteTape" }),
                (dressing, new[] { "Bandage", "BandageTarget", "WoundCollider" }),
                (pills, null),
            };
            var so = new SerializedObject(care);
            var list = so.FindProperty("cares");
            list.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                var (st, keep) = entries[i];
                B.Set(st, "patient", care);
                var tidy = keep == null ? new GameObject[0] : st.transform.Cast<Transform>()
                    .Where(t => !keep.Contains(t.name) && t.GetComponentInChildren<Renderer>(true) != null).Select(t => t.gameObject).ToArray();
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("station").objectReferenceValue = st;
                var tp = el.FindPropertyRelative("tidy");
                tp.arraySize = tidy.Length;
                for (int k = 0; k < tidy.Length; k++) tp.GetArrayElementAtIndex(k).objectReferenceValue = tidy[k];
            }
            so.FindProperty("dressing").objectReferenceValue = dressing;
            so.FindProperty("occupant").objectReferenceValue = bed.Body.parent.gameObject; // corps + drap bombé
            so.FindProperty("body").objectReferenceValue = bed.Head;
            so.FindProperty("healthyMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/M_Patient_{patientName}.mat");
            so.FindProperty("woundedMaterial").objectReferenceValue = bed.Head.sharedMaterial;
            var dirt = so.FindProperty("woundObjects");
            dirt.arraySize = 1;
            dirt.GetArrayElementAtIndex(0).objectReferenceValue = bed.Body.Find("WoundDirt").gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();

            return B.SavePrefab(root, $"{PrefabDir}/PatientBed_{patientName}.prefab");
        }

        // ------------------------------------------------------------------ Scène CareTest

        private static void BuildScene(GameObject[] stations, GameObject hudPrefab, Mt m, A a)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.065f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = B.NightTeal;
            RenderSettings.fogDensity = 0.045f;

            var env = new GameObject("--- ENVIRONNEMENT ---").transform;
            var lighting = new GameObject("--- LUMIÈRES ---").transform;
            var gameplay = new GameObject("--- GAMEPLAY ---").transform;

            var volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(lighting);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = B.BuildVolumeProfile();

            // Salle commune de la clinique, prolongée au nord par l'espace du lit de test
            B.Box(env, "Floor", new Vector3(0, -0.1f, 3f), new Vector3(10.4f, 0.2f, 16.4f), m.Floor, true);
            B.Box(env, "Ceiling", new Vector3(0, 3.1f, 3f), new Vector3(10.4f, 0.2f, 16.4f), m.Ceiling, true);
            B.Box(env, "Wall_N", new Vector3(0, 1.5f, 11.1f), new Vector3(10.4f, 3f, 0.2f), m.Wall, true);
            B.Box(env, "Wall_S", new Vector3(0, 1.5f, -5.1f), new Vector3(10.4f, 3f, 0.2f), m.Wall, true);
            B.Box(env, "Wall_E", new Vector3(5.1f, 1.5f, 3f), new Vector3(0.2f, 3f, 16.4f), m.Wall, true);
            B.Box(env, "Wall_W", new Vector3(-5.1f, 1.5f, 3f), new Vector3(0.2f, 3f, 16.4f), m.Wall, true);
            foreach (var z in new[] { 10.99f, -4.99f })
                B.Box(env, "Wainscot", new Vector3(0, 0.45f, z), new Vector3(10f, 0.9f, 0.02f), m.Curtain, false);
            // Rideaux entre les lits
            foreach (var x in new[] { -1f, 2f })
                B.Box(env, "Curtain", new Vector3(x, 1.25f, 3.6f), new Vector3(0.03f, 2.2f, 2.4f), m.Curtain, true);
            B.Box(env, "Curtain", new Vector3(0f, 1.25f, -3.6f), new Vector3(0.03f, 2.2f, 2.4f), m.Curtain, true);

            var neonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/World/NeonTube.prefab");
            var neons = new List<GameObject>();
            foreach (var p in new[] { new Vector3(-2.5f, 2.97f, 2.5f), new Vector3(2f, 2.97f, 2.5f), new Vector3(-2.5f, 2.97f, -2.5f), new Vector3(2.5f, 2.97f, -2.5f), new Vector3(0f, 2.97f, 0f), new Vector3(0f, 2.97f, 8.2f) })
            {
                var n = (GameObject)PrefabUtility.InstantiatePrefab(neonPrefab, scene);
                n.transform.SetParent(lighting);
                n.transform.position = p;
                neons.Add(n);
            }
            var dyingSo = new SerializedObject(neons[2].GetComponent<NeonLight>());
            var flick = dyingSo.FindProperty("flickerAmount");
            if (flick != null) { flick.floatValue = 0.55f; dyingSo.ApplyModifiedPropertiesWithoutUndo(); }

            // HUD + postes
            var hud = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, scene);
            hud.transform.SetParent(gameplay);
            var hudComp = hud.GetComponent<CareHUD>();

            var placements = new[]
            {
                (new Vector3(-2.5f, 0, 2.6f), 0f),
                (new Vector3(0.5f, 0, 2.6f), 0f),
                (new Vector3(3.5f, 0, 2.6f), 0f),
                (new Vector3(-2.5f, 0, -2.6f), 180f),
                (new Vector3(2.5f, 0, -3.2f), 180f),
                (new Vector3(-3.8f, 0, -0.4f), -90f),
                (new Vector3(3.8f, 0, -0.4f), 90f),
                (new Vector3(-3.8f, 0, 6.2f), -90f),
                (new Vector3(3.8f, 0, 6.2f), 90f),
            };
            var stationComps = new List<CareStation>();
            for (int i = 0; i < stations.Length; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(stations[i], scene);
                s.transform.SetParent(gameplay);
                s.transform.SetPositionAndRotation(placements[i].Item1, Quaternion.Euler(0, placements[i].Item2, 0));
                var comp = s.GetComponent<CareStation>();
                B.Set(comp, "hud", hudComp);
                stationComps.Add(comp);
            }

            // Lit de test : la patiente reçoit les 9 soins à la suite, dans l'ordre du jeu (pas de tirage)
            var bedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/PatientBed_{PatientName}.prefab") ?? BuildPatientBed(PatientName);
            var testBed = (GameObject)PrefabUtility.InstantiatePrefab(bedPrefab, scene);
            testBed.name = "Lit_Test_Tous_Les_Soins";
            testBed.transform.SetParent(gameplay);
            testBed.transform.SetPositionAndRotation(new Vector3(0.6f, 0f, 8.6f), Quaternion.identity);
            var bedCare = new SerializedObject(testBed.GetComponent<PatientCare>());
            bedCare.FindProperty("randomize").boolValue = false;
            bedCare.ApplyModifiedPropertiesWithoutUndo();
            foreach (var st in testBed.GetComponentsInChildren<CareStation>(true))
            {
                B.Set(st, "hud", hudComp);
                stationComps.Add(st);
            }
            Label(gameplay, "Panneau_Lit_Test", new Vector3(0.6f, 2.1f, 10.98f), Quaternion.identity,
                "<b>LIT DE TEST</b>\n<size=60%>Les 9 soins à la suite, comme en garde</size>", 1.6f, B.DirtyWhite, new Vector2(2.4f, 0.6f));

            var trackerGo = new GameObject("ShiftTracker");
            trackerGo.transform.SetParent(gameplay);
            var tracker = trackerGo.AddComponent<ShiftTracker>();
            B.SetArray(tracker, "stations", stationComps.Cast<Object>().ToArray());
            B.Set(tracker, "hud", hudComp);

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Player/Player.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetParent(gameplay);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.3f), Quaternion.identity);

            // Ambiance
            var amb = new GameObject("Ambience_RoomTone");
            amb.transform.SetParent(gameplay);
            var ambSrc = amb.AddComponent<AudioSource>();
            ambSrc.clip = a.RoomTone; ambSrc.loop = true; ambSrc.playOnAwake = true; ambSrc.volume = 0.3f; ambSrc.spatialBlend = 0f;
            var mon = new GameObject("HeartMonitor");
            mon.transform.SetParent(gameplay);
            mon.transform.position = new Vector3(-1.4f, 1.2f, 3.4f);
            var monSrc = mon.AddComponent<AudioSource>();
            monSrc.clip = a.Monitor; monSrc.loop = true; monSrc.playOnAwake = true; monSrc.volume = 0.35f;
            monSrc.spatialBlend = 1f; monSrc.minDistance = 1f; monSrc.maxDistance = 12f;
            P(mon.transform, "Screen", PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.22f, 0.1f), Vector3.zero, m.Display);
            P(mon.transform, "Glow", PrimitiveType.Cube, new Vector3(0, 0, -0.051f), new Vector3(0.26f, 0.17f, 0.002f), Vector3.zero,
                B.Mat("M_MonitorGlow", B.Hex("0A1A12"), 0.9f, 0f, B.Hex("2E8A4A") * 0.8f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Helpers

        /// <summary>Primitive positionnée dans l'espace de son parent ; collider retiré sauf si demandé.</summary>
        private static GameObject P(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>Texte 3D (TextMeshPro). Lisible depuis son côté -Z.</summary>
        private static TextMeshPro Label(Transform parent, string name, Vector3 pos, Quaternion rot, string text, float size, Color c, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var t = go.AddComponent<TextMeshPro>();
            ((RectTransform)go.transform).sizeDelta = box;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            return t;
        }

        private static void SetV(Object target, string field, Vector3 v)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).vector3Value = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
