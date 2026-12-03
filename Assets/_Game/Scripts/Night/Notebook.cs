using System;
using System.Linq;
using System.Text;
using Mowtow.Care;
using Mowtow.Interaction;
using Mowtow.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mowtow.Night
{
    /// <summary>
    /// Le calepin de l'infirmière, qui sert aussi de menu pause. TAB l'ouvre sur les patientes, Échap sur la pause ;
    /// les languettes de couleur changent d'onglet. Le jeu est figé tant qu'il est ouvert.
    /// </summary>
    public class Notebook : MonoBehaviour
    {
        [Serializable]
        public class Tab
        {
            public Button button;
            public RectTransform rect;
            public GameObject page;
        }

        public static bool IsOpen { get; private set; }

        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform book;
        [Tooltip("0 Patientes, 1 Nuit, 2 Pause")]
        [SerializeField] private Tab[] tabs;
        [SerializeField] private TMP_Text patientsText;
        [SerializeField] private TMP_Text nightText;

        [Header("Pause")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button quitButton;

        [Header("Animation")]
        [SerializeField] private float openTime = 0.28f;
        [SerializeField] private float tabOut = 26f;

        [Header("Sons")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip flipClip;

        private const int PatientsTab = 0, NightTab = 1, PauseTab = 2;

        private bool open;
        private int current = -1;
        private float anim;
        private float savedScale = 1f;
        private Vector2[] tabHome;
        private PlayerInputHandler input;

        private void Awake()
        {
            PlayerInputHandler.MenuHandlesEscape = true;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            tabHome = tabs.Select(t => t.rect.anchoredPosition).ToArray();
            for (int i = 0; i < tabs.Length; i++)
            {
                int k = i;
                tabs[i].button.onClick.AddListener(() => Show(k));
            }
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (restartButton != null) restartButton.onClick.AddListener(Restart);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            foreach (var t in tabs) t.page.SetActive(false);
        }

        private void OnDestroy()
        {
            PlayerInputHandler.MenuHandlesEscape = false;
            if (open) Resume();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool tab = kb.tabKey.wasPressedThisFrame, esc = kb.escapeKey.wasPressedThisFrame;
                if (!open)
                {
                    // Pas pendant un geste de soin : Échap y sert à quitter le poste
                    if (CareStation.ActiveSessions == 0 && (tab || esc)) Open(tab ? PatientsTab : PauseTab);
                }
                else if (esc || (tab && current != PauseTab)) Close();
                else if (tab) Show(PatientsTab);
            }

            // Le calepin monte du bas de l'écran en se redressant
            anim = Mathf.MoveTowards(anim, open ? 1f : 0f, Time.unscaledDeltaTime / openTime);
            float e = 1f - Mathf.Pow(1f - anim, 3f);
            group.alpha = Mathf.Clamp01(anim * 1.6f);
            book.anchoredPosition = new Vector2(0f, Mathf.Lerp(-1100f, 0f, e));
            book.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-9f, -1.5f, e));
            for (int i = 0; i < tabs.Length; i++)
            {
                Vector2 target = tabHome[i] + new Vector2(i == current ? tabOut : 0f, 0f);
                tabs[i].rect.anchoredPosition = Vector2.Lerp(tabs[i].rect.anchoredPosition, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            }
            if (open && current == PatientsTab && Time.frameCount % 15 == 0) Refresh();
        }

        public void Open(int tab)
        {
            if (open) { Show(tab); return; }
            open = IsOpen = true;
            savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            input = FindAnyObjectByType<PlayerInputHandler>();
            if (input != null)
            {
                input.InputEnabled = false;
                input.CursorFree = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            group.blocksRaycasts = true;
            Refresh();
            current = -1;
            Show(tab, false);
            Play(openClip, 0.8f);
        }

        public void Close()
        {
            if (!open) return;
            Play(openClip, 0.6f, 0.85f);
            Resume();
        }

        private void Resume()
        {
            open = IsOpen = false;
            Time.timeScale = savedScale;
            AudioListener.pause = false;
            group.blocksRaycasts = false;
            if (input != null)
            {
                input.InputEnabled = true;
                input.CursorFree = false;
                input.SetCursorLocked(true);
            }
            else Cursor.lockState = CursorLockMode.Locked;
        }

        public void Show(int tab) => Show(tab, true);

        private void Show(int tab, bool sound)
        {
            if (tab == current) return;
            current = tab;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].page.SetActive(i == tab);
                tabs[i].rect.SetSiblingIndex(i == tab ? tabs[i].rect.parent.childCount - 1 : 0);
            }
            Refresh();
            if (sound) Play(flipClip, 0.7f);
        }

        private void Refresh()
        {
            if (patientsText != null) patientsText.text = PatientsPage();
            if (nightText != null) nightText.text = NightPage();
        }

        private static string PatientsPage()
        {
            var roster = NightRoster.Current;
            var sb = new StringBuilder();
            var tracker = FindAnyObjectByType<ShiftTracker>();
            sb.Append("<size=120%><b>Patientes de la nuit</b></size>");
            if (tracker != null) sb.Append($"<pos=72%><size=85%>garde {tracker.Done} / {tracker.Total}</size>");
            sb.Append("\n\n");
            if (roster == null || roster.Patients.Count == 0) return sb.Append("Personne ce soir.").ToString();

            foreach (var p in roster.Patients)
            {
                sb.Append($"<b>{p.Room}</b> — {p.FullName}");
                if (!p.Slot.alwaysInBed) sb.Append($", {p.Age} ans");
                sb.Append($"\n<size=80%><color=#4A4A55>{p.Reason}   ·   allergie : {p.Allergies}</color></size>\n");
                switch (p.State)
                {
                    case NightRoster.State.Waiting:
                        sb.Append("<color=#A3261F>En salle d'attente — à admettre à l'accueil</color>");
                        break;
                    case NightRoster.State.Admitted:
                        sb.Append("<color=#8A6410>Admise — elle rejoint sa chambre</color>");
                        break;
                    default:
                        var bed = p.Bed;
                        if (bed.AllDone) sb.Append("<color=#2E6E36><s>Soins</s>  terminés</color>");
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
            sb.Append("<size=120%><b>Nuit 1</b></size>\n<size=80%><color=#4A4A55>Clinique des Pins — garde de 23 h à 6 h</color></size>\n\n");
            var hud = ObjectiveHUD.Current;
            string now = hud != null ? hud.Text : "";
            sb.Append("<b>À faire</b>\n");
            sb.Append(string.IsNullOrEmpty(now) ? "<color=#4A4A55>—</color>\n" : $"▸ {now}\n");
            if (hud != null && hud.History.Count > 0)
            {
                sb.Append("\n<b>Fait</b>\n<color=#4A4A55>");
                foreach (var h in hud.History) sb.Append($"<s>{h}</s>\n");
                sb.Append("</color>");
            }
            sb.Append("\n\n<size=75%><color=#6A6A75>TAB : calepin   ·   Échap : pause</color></size>");
            return sb.ToString();
        }

        private void Restart()
        {
            Resume();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void Quit()
        {
            Resume();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (source == null || clip == null) return;
            source.pitch = pitch * UnityEngine.Random.Range(0.95f, 1.05f);
            source.PlayOneShot(clip, volume);
        }
    }
}
