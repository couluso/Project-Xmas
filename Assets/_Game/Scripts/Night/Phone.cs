using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mowtow.Care;
using Mowtow.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Mowtow.Night
{
    /// <summary>
    /// Le téléphone de l'infirmière, qui sert aussi de menu pause. TAB le sort (sur les messages s'il y en a de non lus,
    /// sinon sur les patientes), Échap sur les réglages ; la barre du bas change d'appli. C'est un objet 3D
    /// (<see cref="device"/>, rattaché à la caméra du joueur) dont l'écran est un canvas « world space » : il monte
    /// du bas du champ de vision, le décor derrière devient flou, le jeu est figé tant qu'il est sorti et le son baisse.
    /// Messages : fils de discussion éditables dans l'Inspector, et <see cref="Receive"/> (ou <see cref="PhoneMessageEvent"/>)
    /// pour en faire arriver pendant la partie : le téléphone vibre et une notification s'affiche.
    /// </summary>
    public class Phone : MonoBehaviour
    {
        [Serializable]
        public class App
        {
            public string title;
            public Button button;
            public Image icon;
            public GameObject page;
        }

        [Serializable]
        public class Message
        {
            public bool fromMe;
            public string time = "23:00";
            [TextArea] public string text;
        }

        [Serializable]
        public class Thread
        {
            public string contact;
            public Color color = new Color(0.4f, 0.5f, 0.7f);
            public List<Message> messages = new List<Message>();
            [Tooltip("Messages pas encore lus.")]
            public int unread;
        }

        public static bool IsOpen { get; private set; }
        public static Phone Current { get; private set; }

        [Tooltip("Groupe de l'écran du téléphone (fondu et clics).")]
        [SerializeField] private CanvasGroup group;

        [Header("Objet 3D")]
        [Tooltip("Le combiné 3D (coque + écran) : rattaché à la caméra du joueur au lancement.")]
        [SerializeField] private Transform device;
        [Tooltip("Canvas world space de l'écran (sa caméra d'événements = celle du joueur).")]
        [SerializeField] private Canvas screenCanvas;
        [Tooltip("Taille de la face avant (m) : sert à exclure l'écran de l'effet VHS.")]
        [SerializeField] private Vector2 deviceSize = new Vector2(0.0715f, 0.143f);
        [Tooltip("Pose du téléphone sorti, dans le repère de la caméra (mètres / degrés).")]
        [SerializeField] private Vector3 shownPosition = new Vector3(0.074f, -0.01f, 0.205f);
        [SerializeField] private Vector3 shownEuler = new Vector3(4f, 9f, -3f);
        [Tooltip("Pose du téléphone rangé (sous le champ de vision).")]
        [SerializeField] private Vector3 hiddenPosition = new Vector3(0.12f, -0.25f, 0.24f);
        [SerializeField] private Vector3 hiddenEuler = new Vector3(45f, 25f, -20f);
        [Tooltip("Lueur de l'écran sur les mains et le décor proche.")]
        [SerializeField] private Light screenLight;
        [Tooltip("Volume de flou (profondeur de champ) dont le poids suit l'ouverture.")]
        [SerializeField] private Volume focusVolume;
        [Tooltip("0 Patients, 1 Nuit, 2 Messages, 3 Réglages")]
        [SerializeField] private App[] apps;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text clockText;
        [SerializeField] private TMP_Text patientsText;
        [SerializeField] private TMP_Text nightText;
        [Tooltip("Les dossiers des patients n'apparaissent qu'une fois arrivée à la clinique (RevealPatients).")]
        [SerializeField] private bool patientsVisible;

        [Header("Messages")]
        [SerializeField] private List<Thread> threads = new List<Thread>();
        [SerializeField] private GameObject listView;
        [SerializeField] private RectTransform listContent;
        [SerializeField] private Button contactTemplate;
        [SerializeField] private GameObject threadView;
        [SerializeField] private Button backButton;
        [SerializeField] private ScrollRect threadScroll;
        [SerializeField] private RectTransform bubbleTemplate;
        [SerializeField] private TMP_Text stampTemplate;
        [SerializeField] private GameObject badge;
        [SerializeField] private TMP_Text badgeText;
        [SerializeField] private Color myBubble = new Color(0.04f, 0.52f, 1f);
        [SerializeField] private Color theirBubble = new Color(0.15f, 0.15f, 0.16f);
        [SerializeField] private float bubbleMaxWidth = 250f;

        [Header("Notification")]
        [SerializeField] private CanvasGroup toast;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private float toastTime = 4.5f;

        [Header("Réglages")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button menuButton;

        [Header("Horloge")]
        [Tooltip("Heure affichée au début de la garde, puis elle avance avec les soins faits.")]
        [SerializeField] private string shiftStart = "23:12";
        [SerializeField] private string shiftEnd = "06:05";

        [Header("Animation")]
        [SerializeField] private float openTime = 0.35f;
        [Tooltip("Volume général pendant que le téléphone est sorti.")]
        [SerializeField, Range(0f, 1f)] private float duckVolume = 0.55f;

        [Header("Sons")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip tapClip;
        [SerializeField] private AudioClip buzzClip;

        private const int PatientsApp = 0, NightApp = 1, MessagesApp = 2, SettingsApp = 3;

        private bool open;
        private int current = -1;
        private Thread shown;
        private float anim, toastLeft;
        private float savedScale = 1f;
        private float lightIntensity;
        private float savedVolume = 1f;
        private PlayerInputHandler input;
        private readonly List<GameObject> spawned = new List<GameObject>();

        public IReadOnlyList<Thread> Threads => threads;
        public int UnreadCount => threads.Sum(t => t.unread);

        private void Awake()
        {
            Current = this;
            PlayerInputHandler.MenuHandlesEscape = true;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            if (toast != null) toast.alpha = 0f;
            if (screenLight != null) lightIntensity = screenLight.intensity;
            AttachToCamera();
            for (int i = 0; i < apps.Length; i++)
            {
                int k = i;
                apps[i].button.onClick.AddListener(() => Show(k));
            }
            if (backButton != null) backButton.onClick.AddListener(() => { OpenThread(null); Play(tapClip, 0.5f); });
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (restartButton != null) restartButton.onClick.AddListener(Restart);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (menuButton != null) menuButton.onClick.AddListener(() => { Resume(); NightState.LoadMenu(); });
            foreach (var a in apps) a.page.SetActive(false);
            contactTemplate.gameObject.SetActive(false);
            bubbleTemplate.gameObject.SetActive(false);
            stampTemplate.gameObject.SetActive(false);
            RefreshBadge();
        }

        /// <summary>Le combiné suit la tête : on le range sous la caméra du joueur.</summary>
        private void AttachToCamera()
        {
            var cam = Camera.main;
            if (device == null) return;
            if (cam != null)
            {
                device.SetParent(cam.transform, false);
                if (screenCanvas != null) screenCanvas.worldCamera = cam;
            }
            ApplyPose(0f);
            device.gameObject.SetActive(false);
        }

        private static readonly int PhoneA = Shader.PropertyToID("_MowtowPhoneA");
        private static readonly int PhoneB = Shader.PropertyToID("_MowtowPhoneB");
        private static readonly int PhoneMask = Shader.PropertyToID("_MowtowPhoneMask");

        /// <summary>Coins de la face avant à l'écran : le shader RetroScreen laisse le téléphone net.</summary>
        private void UpdateRetroMask()
        {
            var cam = Camera.main;
            bool on = device != null && device.gameObject.activeInHierarchy && cam != null;
            Shader.SetGlobalFloat(PhoneMask, on ? 1f : 0f);
            if (!on) return;
            Vector2 h = deviceSize * 0.5f + Vector2.one * 0.004f; // marge : la tranche se voit de biais
            Vector3 P(float x, float y) => cam.WorldToViewportPoint(device.TransformPoint(new Vector3(x, y, 0f)));
            Vector3 a = P(-h.x, -h.y), b = P(h.x, -h.y), c = P(h.x, h.y), d = P(-h.x, h.y);
            Shader.SetGlobalVector(PhoneA, new Vector4(a.x, a.y, b.x, b.y));
            Shader.SetGlobalVector(PhoneB, new Vector4(c.x, c.y, d.x, d.y));
        }

        private void LateUpdate() => UpdateRetroMask();

        private void ApplyPose(float e)
        {
            if (device == null) return;
            device.localPosition = Vector3.LerpUnclamped(hiddenPosition, shownPosition, e);
            device.localRotation = Quaternion.SlerpUnclamped(Quaternion.Euler(hiddenEuler), Quaternion.Euler(shownEuler), e);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Shader.SetGlobalFloat(PhoneMask, 0f);
            PlayerInputHandler.MenuHandlesEscape = false;
            if (open) Resume();
            if (anim > 0f) AudioListener.volume = savedVolume;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !UI.GameOverScreen.IsShown)
            {
                bool tab = kb.tabKey.wasPressedThisFrame, esc = kb.escapeKey.wasPressedThisFrame;
                if (!open)
                {
                    // Pas pendant un geste de soin : Échap y sert à quitter le poste
                    if (CareStation.ActiveSessions == 0 && (tab || esc))
                        Open(esc ? SettingsApp : UnreadCount > 0 ? MessagesApp : PatientsApp);
                }
                else if (esc || (tab && current != SettingsApp)) Close();
                else if (tab) Show(PatientsApp);
            }

            // Le téléphone monte du bas en se redressant (léger dépassement) ; le décor se floute, le son baisse
            bool moving = anim > 0f || open;
            anim = Mathf.MoveTowards(anim, open ? 1f : 0f, Time.unscaledDeltaTime / openTime);
            float x = anim - 1f;
            float e = open ? 1f + 2.4f * x * x * x + 1.4f * x * x : 1f - Mathf.Pow(1f - anim, 3f);
            if (device != null)
            {
                if (device.gameObject.activeSelf != anim > 0f) device.gameObject.SetActive(anim > 0f);
                ApplyPose(e);
            }
            group.alpha = Mathf.Clamp01(anim * 2f);
            if (screenLight != null) screenLight.intensity = lightIntensity * Mathf.Clamp01(anim * 2f);
            if (focusVolume != null) focusVolume.weight = Mathf.Clamp01(e);
            if (moving) AudioListener.volume = Mathf.Lerp(savedVolume, savedVolume * duckVolume, Mathf.Clamp01(e));
            if (clockText != null && Time.frameCount % 20 == 0) clockText.text = Clock;
            if (open && current == PatientsApp && Time.frameCount % 15 == 0) Refresh();

            // Notification : petite secousse quand elle arrive, puis elle s'efface
            if (toast != null)
            {
                toastLeft = open ? 0f : Mathf.Max(0f, toastLeft - Time.unscaledDeltaTime);
                float target = toastLeft > 0f ? 1f : 0f;
                toast.alpha = Mathf.MoveTowards(toast.alpha, target, Time.unscaledDeltaTime * 4f);
                float shake = Mathf.Max(0f, toastLeft - (toastTime - 0.8f)) * 6f;
                toast.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 70f) * shake);
            }
        }

        // ------------------------------------------------------------------ Ouverture

        public void Open(int app)
        {
            if (open) { Show(app); return; }
            open = IsOpen = true;
            savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            if (anim <= 0f) savedVolume = AudioListener.volume;
            if (device != null && device.parent == transform) AttachToCamera();
            input = FindAnyObjectByType<PlayerInputHandler>();
            if (input != null)
            {
                input.InputEnabled = false;
                input.CursorFree = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            group.blocksRaycasts = true;
            if (clockText != null) clockText.text = Clock;
            current = -1;
            // Un message non lu : on ouvre directement sa conversation
            shown = app == MessagesApp ? threads.FirstOrDefault(t => t.unread > 0) : null;
            Show(app, false);
            Play(openClip, 0.7f);
        }

        public void Close()
        {
            if (!open) return;
            Play(openClip, 0.5f, 0.85f);
            Resume();
        }

        private void Resume()
        {
            open = IsOpen = false;
            Time.timeScale = savedScale;
            group.blocksRaycasts = false;
            if (input != null)
            {
                input.InputEnabled = true;
                input.CursorFree = false;
                input.SetCursorLocked(true);
            }
            else Cursor.lockState = CursorLockMode.Locked;
        }

        public void Show(int app) => Show(app, true);

        private void Show(int app, bool sound)
        {
            if (app == current) { if (app == MessagesApp && shown != null) OpenThread(null); return; }
            current = app;
            for (int i = 0; i < apps.Length; i++)
            {
                apps[i].page.SetActive(i == app);
                if (apps[i].icon != null) apps[i].icon.color = apps[i].icon.color.WithAlpha(i == app ? 1f : 0.45f);
            }
            if (app == MessagesApp) OpenThread(shown);
            else if (titleText != null) titleText.text = apps[app].title;
            Refresh();
            if (sound) Play(tapClip, 0.5f);
        }

        /// <summary>Arrivée à la clinique : l'appli Patients affiche les dossiers de la nuit.</summary>
        public void RevealPatients() => patientsVisible = true;

        private void Refresh()
        {
            if (patientsText != null) patientsText.text = patientsVisible ? PatientsPage()
                : "<color=#8E8E93>Garde de nuit à la clinique des Pains, 23 h – 6 h.\n\nLes dossiers de la nuit s'afficheront à ton arrivée.</color>";
            if (nightText != null) nightText.text = NightPage();
        }

        // ------------------------------------------------------------------ Messages

        /// <summary>Fait arriver un message (ou en envoie un, <paramref name="fromMe"/>) dans la conversation du contact.</summary>
        public void Receive(string contact, string text, bool fromMe = false, bool notify = true)
        {
            var thread = threads.FirstOrDefault(t => t.contact == contact);
            if (thread == null) thread = new Thread { contact = contact, color = ContactColor(contact) };
            else threads.Remove(thread);
            threads.Insert(0, thread);
            thread.messages.Add(new Message { fromMe = fromMe, time = Clock, text = text });
            bool reading = open && current == MessagesApp && shown == thread;
            if (!fromMe && !reading) thread.unread++;
            if (open && current == MessagesApp) OpenThread(shown);
            RefreshBadge();
            if (fromMe || !notify) return;
            Play(buzzClip, 0.9f);
            if (!open && toastText != null)
            {
                string preview = text.Length > 42 ? text.Substring(0, 40) + "…" : text;
                toastText.text = $"<b>{contact}</b>\n<size=80%>{preview}</size>\n<size=65%><color=#8E8E93>TAB pour lire</color></size>";
                toastLeft = toastTime;
            }
        }

        private void OpenThread(Thread thread)
        {
            shown = thread;
            Clear();
            listView.SetActive(thread == null);
            threadView.SetActive(thread != null);
            if (titleText != null) titleText.text = thread != null ? thread.contact : apps[MessagesApp].title;
            if (thread == null) BuildList();
            else
            {
                thread.unread = 0;
                RefreshBadge();
                BuildThread(thread);
            }
        }

        private void BuildList()
        {
            float y = 0f, h = ((RectTransform)contactTemplate.transform).sizeDelta.y;
            foreach (var t in threads)
            {
                var row = Instantiate(contactTemplate, listContent);
                row.gameObject.SetActive(true);
                spawned.Add(row.gameObject);
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = new Vector2(0f, y);
                y -= h;
                var last = t.messages.Count > 0 ? t.messages[t.messages.Count - 1] : null;
                Set(rt, "Avatar", t.color);
                Set(rt, "Avatar/Initiale", t.contact.Length > 0 ? t.contact.Substring(0, 1).ToUpperInvariant() : "?");
                Set(rt, "Nom", t.unread > 0 ? $"<b>{t.contact}</b>" : t.contact);
                Set(rt, "Heure", last != null ? last.time : "");
                string preview = last == null ? "" : (last.fromMe ? "Vous : " : "") + last.text.Replace('\n', ' ');
                Set(rt, "Apercu", preview.Length > 38 ? preview.Substring(0, 36) + "…" : preview);
                var dot = rt.Find("Pastille");
                if (dot != null) dot.gameObject.SetActive(t.unread > 0);
                var thread = t;
                row.onClick.AddListener(() => { OpenThread(thread); Play(tapClip, 0.5f); });
            }
            listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, -y);
        }

        private void BuildThread(Thread thread)
        {
            var content = threadScroll.content;
            const float pad = 12f, gap = 6f, margin = 12f;
            float y = -pad;
            string lastTime = null;
            foreach (var m in thread.messages)
            {
                if (m.time != lastTime)
                {
                    var stamp = Instantiate(stampTemplate, content);
                    stamp.gameObject.SetActive(true);
                    spawned.Add(stamp.gameObject);
                    stamp.text = m.time;
                    stamp.rectTransform.anchoredPosition = new Vector2(0f, y);
                    y -= stamp.rectTransform.sizeDelta.y;
                    lastTime = m.time;
                }
                var bubble = Instantiate(bubbleTemplate, content);
                bubble.gameObject.SetActive(true);
                spawned.Add(bubble.gameObject);
                var label = bubble.GetComponentInChildren<TMP_Text>();
                var inner = label.rectTransform;
                // Marges du texte dans la bulle (texte étiré, décalé de chaque bord)
                float padX = inner.offsetMin.x - inner.offsetMax.x, padY = inner.offsetMin.y - inner.offsetMax.y;
                label.text = m.text;
                Vector2 pref = label.GetPreferredValues(m.text, bubbleMaxWidth, 0f);
                float w = Mathf.Min(pref.x, bubbleMaxWidth);
                float textH = label.GetPreferredValues(m.text, w + 1f, 0f).y;
                float side = m.fromMe ? 1f : 0f;
                bubble.anchorMin = bubble.anchorMax = bubble.pivot = new Vector2(side, 1f);
                bubble.anchoredPosition = new Vector2(m.fromMe ? -margin : margin, y);
                bubble.sizeDelta = new Vector2(w + Mathf.Abs(padX), textH + Mathf.Abs(padY));
                bubble.GetComponent<Image>().color = m.fromMe ? myBubble : theirBubble;
                y -= bubble.sizeDelta.y + gap;
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, -y + pad);
            Canvas.ForceUpdateCanvases();
            threadScroll.verticalNormalizedPosition = 0f;
        }

        private void Clear()
        {
            foreach (var g in spawned) if (g != null) Destroy(g);
            spawned.Clear();
        }

        private void RefreshBadge()
        {
            int n = UnreadCount;
            if (badge != null) badge.SetActive(n > 0);
            if (badgeText != null) badgeText.text = n.ToString();
        }

        private static void Set(Transform root, string path, string text)
        {
            var t = root.Find(path);
            if (t != null && t.TryGetComponent<TMP_Text>(out var label)) label.text = text;
        }

        private static void Set(Transform root, string path, Color color)
        {
            var t = root.Find(path);
            if (t != null && t.TryGetComponent<Image>(out var img)) img.color = color;
        }

        private static Color ContactColor(string contact)
        {
            int h = contact.Aggregate(17, (acc, c) => acc * 31 + c);
            return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.45f, 0.75f);
        }

        // ------------------------------------------------------------------ Horloge

        /// <summary>Heure du téléphone : elle avance avec la garde (soins faits / à faire).</summary>
        public string Clock
        {
            get
            {
                int a = Minutes(shiftStart), b = Minutes(shiftEnd);
                if (b < a) b += 24 * 60;
                var tracker = FindAnyObjectByType<ShiftTracker>();
                float progress = tracker != null && tracker.Total > 0 ? tracker.Done / (float)tracker.Total : 0f;
                int m = Mathf.RoundToInt(Mathf.Lerp(a, b, progress)) % (24 * 60);
                return $"{m / 60:00}:{m % 60:00}";
            }
        }

        private static int Minutes(string hhmm)
        {
            var parts = hhmm.Split(':');
            return parts.Length == 2 && int.TryParse(parts[0], out int h) && int.TryParse(parts[1], out int m) ? h * 60 + m : 0;
        }

        // ------------------------------------------------------------------ Pages

        private static string PatientsPage()
        {
            var roster = NightRoster.Current;
            var sb = new StringBuilder();
            var tracker = FindAnyObjectByType<ShiftTracker>();
            if (tracker != null) sb.Append($"<size=85%><color=#8E8E93>Garde : {tracker.Done} / {tracker.Total} soins</color></size>\n\n");
            if (roster == null || roster.Patients.Count == 0) return sb.Append("Personne ce soir.").ToString();

            // Seules les patientes admises (ou déjà couchées) ont leur fiche ; les entrées attendent à l'accueil
            int waiting = roster.WaitingCount;
            if (waiting > 0)
                sb.Append($"<color=#FF453A>{waiting} {(waiting > 1 ? "entrées attendent" : "entrée attend")} à l'accueil.</color>\n\n");
            foreach (var p in roster.Patients)
            {
                if (p.State == NightRoster.State.Waiting) continue;
                sb.Append($"<b>{p.Room}</b> — {p.FullName}");
                if (!p.Slot.alwaysInBed) sb.Append($", {p.Age} ans");
                sb.Append($"\n<size=80%><color=#8E8E93>{p.Reason}  ·  allergie : {p.Allergies}</color></size>\n");
                switch (p.State)
                {
                    case NightRoster.State.Admitted:
                        sb.Append($"<color=#FFD60A>Admis{p.E} — {(p.Male ? "il" : "elle")} rejoint sa chambre</color>");
                        break;
                    default:
                        var bed = p.Bed;
                        if (bed.AllDone) sb.Append("<color=#30D158>Soins terminés</color>");
                        else sb.Append($"Soins {bed.DoneCount} / {bed.Count}  —  prochain : <b>{bed.NextCareName}</b>");
                        break;
                }
                sb.Append("\n\n");
            }
            return sb.ToString();
        }

        private static string NightPage()
        {
            var sb = new StringBuilder();
            sb.Append($"<b>Nuit {NightState.Number}</b>\n<size=80%><color=#8E8E93>Clinique des Pains — garde de 23 h à 6 h</color></size>\n\n");
            var hud = ObjectiveHUD.Current;
            string now = hud != null ? hud.Text : "";
            sb.Append("<b>À faire</b>\n");
            sb.Append(string.IsNullOrEmpty(now) ? "<color=#8E8E93>—</color>\n" : $"–  {now}\n");
            if (hud != null && hud.History.Count > 0)
            {
                sb.Append("\n<b>Fait</b>\n<color=#8E8E93>");
                foreach (var h in hud.History) sb.Append($"<s>{h}</s>\n");
                sb.Append("</color>");
            }
            sb.Append("\n\n<size=75%><color=#636366>TAB : téléphone   ·   Échap : réglages</color></size>");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Réglages

        private void Restart()
        {
            Resume();
            NightState.RestartNight();
        }

        private void Quit()
        {
            Resume();
            NightState.QuitGame();
        }

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (source == null || clip == null) return;
            source.pitch = pitch * UnityEngine.Random.Range(0.95f, 1.05f);
            source.PlayOneShot(clip, volume);
        }
    }

    internal static class ColorExt
    {
        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
