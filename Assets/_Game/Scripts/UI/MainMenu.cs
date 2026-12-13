using System.Collections;
using Mowtow.Night;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mowtow.UI
{
    /// <summary>
    /// Menu principal : Continuer (nuit atteinte), Nouvelle partie, Quitter. La caméra dérive lentement autour de la
    /// moto ; lancer une nuit fond au noir avant de charger.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueLabel;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private CanvasGroup fade;
        [SerializeField] private CanvasGroup menuGroup;

        [Header("Caméra")]
        [SerializeField] private Transform cameraRig;
        [SerializeField] private Transform lookTarget;
        [Tooltip("Amplitude de la dérive (degrés de lacet).")]
        [SerializeField] private float driftAngle = 6f;
        [SerializeField] private float driftSpeed = 0.07f;

        [Header("Sons")]
        [SerializeField] private AudioSource uiSource;
        [SerializeField] private AudioClip clickClip;

        private bool leaving;
        private Quaternion rigBase;

        private void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (cameraRig != null) rigBase = cameraRig.rotation;

            int reached = NightState.Reached;
            bool canContinue = reached > 1;
            continueButton.gameObject.SetActive(canContinue);
            if (!canContinue)
            {
                // Pas de partie en cours : les autres boutons remontent à sa place
                float step = ((RectTransform)newGameButton.transform).anchoredPosition.y - ((RectTransform)continueButton.transform).anchoredPosition.y;
                foreach (var b in new[] { newGameButton, quitButton }) ((RectTransform)b.transform).anchoredPosition -= new Vector2(0f, step);
            }
            if (continueLabel != null) continueLabel.text = $"Continuer  <size=70%><color=#8E8E93>Nuit {reached}</color></size>";
            continueButton.onClick.AddListener(() => Launch(reached));
            newGameButton.onClick.AddListener(() => { NightState.Save(1); Launch(1); });
            quitButton.onClick.AddListener(() => { Click(); NightState.QuitGame(); });
            StartCoroutine(FadeIn());
        }

        private void Update()
        {
            if (cameraRig == null) return;
            float t = Time.time * driftSpeed;
            cameraRig.rotation = rigBase * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 0.8f, Mathf.Sin(t) * driftAngle, 0f);
            if (lookTarget != null)
            {
                var cam = cameraRig.GetComponentInChildren<Camera>();
                if (cam != null) cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(lookTarget.position - cam.transform.position), Time.deltaTime * 2f);
            }
        }

        private IEnumerator FadeIn()
        {
            menuGroup.alpha = 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 2.5f)
            {
                fade.alpha = 1f - t;
                menuGroup.alpha = Mathf.Clamp01(t * 1.5f - 0.5f);
                yield return null;
            }
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            menuGroup.alpha = 1f;
        }

        private void Launch(int night)
        {
            if (leaving) return;
            leaving = true;
            Click();
            StartCoroutine(LaunchRoutine(night));
        }

        private IEnumerator LaunchRoutine(int night)
        {
            var load = NightState.Preload(NightState.SceneOf(night));
            menuGroup.interactable = false;
            fade.blocksRaycasts = true;
            float startVolume = AudioListener.volume;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.5f)
            {
                fade.alpha = t;
                AudioListener.volume = startVolume * (1f - t);
                yield return null;
            }
            fade.alpha = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            AudioListener.volume = startVolume;
            if (load != null) yield return NightState.Activate(load);
            else NightState.LoadNight(night);
        }

        private void Click()
        {
            if (uiSource != null && clickClip != null) uiSource.PlayOneShot(clickClip, 0.6f);
        }
    }
}
