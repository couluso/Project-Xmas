using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mowtow.Care
{
    /// <summary>
    /// Interface des soins : consigne, barre de progression, curseur, tampon "SOIN VALIDÉ",
    /// message d'erreur et compteur de garde. Un seul par scène.
    /// </summary>
    public class CareHUD : MonoBehaviour
    {
        [Header("Panneau")]
        [SerializeField] private CanvasGroup panelGroup;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text instructionLabel;
        [SerializeField] private CanvasGroup progressGroup;
        [SerializeField] private Image progressFill;
        [Header("Jauge à zones (pression, taille de goutte, débit...)")]
        [SerializeField] private CanvasGroup gaugeGroup;
        [SerializeField] private RectTransform gaugeGood;
        [SerializeField] private RectTransform gaugeDanger;
        [SerializeField] private RectTransform gaugeMarker;
        [SerializeField] private Image gaugeMarkerImage;
        [SerializeField] private TMP_Text gaugeLabel;
        [SerializeField] private Color gaugeIdle = new Color(0.95f, 0.95f, 0.92f);
        [SerializeField] private Color gaugeOk = new Color(0.4f, 0.95f, 0.5f);
        [SerializeField] private Color gaugeBad = new Color(1f, 0.35f, 0.3f);

        [Header("Curseur")]
        [SerializeField] private RectTransform cursor;
        [SerializeField] private Image cursorImage;
        [SerializeField] private float cursorIdle = 22f;
        [SerializeField] private float cursorHover = 40f;

        [Header("Retours")]
        [SerializeField] private RectTransform stamp;
        [SerializeField] private CanvasGroup stampGroup;
        [SerializeField] private TMP_Text failLabel;
        [SerializeField] private CanvasGroup failGroup;
        [SerializeField] private Image flash;
        [SerializeField] private TMP_Text shiftLabel;

        private bool open;
        private string title = "";
        private float cursorPunch;
        private Color? cursorAccent;
        private float panelAlpha;
        private float progressTarget = -1f;
        private float progressShown;
        private bool gaugeOn;
        private bool panelHidden;
        private float gaugeValue, gaugeShown, dangerFrom = 2f;
        private Vector2 goodZone;
        private float instructionPunch;
        private float cursorSize;
        private bool hover;
        private float stampTime = -1f;
        private TMPro.TMP_Text stampText;
        private float failTime = -1f;
        private float flashAlpha;
        private float shiftPunch;
        private Vector2 panelBase;
        private Color cursorTint = Color.white;
        private RectTransform canvasRect;

        private void Awake()
        {
            panelBase = panel != null ? panel.anchoredPosition : Vector2.zero;
            canvasRect = (RectTransform)transform;
            cursorSize = cursorIdle;
            if (cursorImage != null) cursorTint = cursorImage.color;
            if (panelGroup != null) panelGroup.alpha = 0f;
            if (stampGroup != null) stampGroup.alpha = 0f;
            if (failGroup != null) failGroup.alpha = 0f;
            if (gaugeGroup != null) gaugeGroup.alpha = 0f;
            if (cursor != null) cursor.gameObject.SetActive(false);
            if (flash != null) flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, 0f);
        }

        public void Open(string title)
        {
            open = true;
            this.title = title.ToUpperInvariant();
            if (titleLabel != null) titleLabel.text = this.title;
            cursorAccent = null;
            SetInstruction("");
            SetProgress(-1f);
            HideGauge();
            if (cursor != null) cursor.gameObject.SetActive(true);
        }

        /// <summary>Masque le panneau (consigne, barre, jauge) pendant ce soin : tout se lit dans la scène.</summary>
        public void SetPanelHidden(bool hidden) => panelHidden = hidden;

        public void Close()
        {
            open = false;
            panelHidden = false;
            HideGauge();
            if (cursor != null) cursor.gameObject.SetActive(false);
        }

        /// <summary>"CONSTANTES   2 / 3" dans le titre du panneau.</summary>
        public void SetStep(int index, int count)
        {
            if (titleLabel == null) return;
            titleLabel.text = count > 1 ? $"{title}   <color=#FFFFFF77>ÉTAPE {index} / {count}</color>" : title;
        }

        public void PunchCursor() => cursorPunch = 1f;

        /// <summary>Teinte du curseur (ex : vert sur la veine). null = normal.</summary>
        public void SetCursorAccent(Color? color) => cursorAccent = color;

        public void SetInstruction(string text)
        {
            if (instructionLabel == null || instructionLabel.text == text) return;
            instructionLabel.text = text;
            instructionPunch = 1f;
        }

        /// <summary>Valeur 0..1 ; négatif = cache la barre.</summary>
        public void SetProgress(float value) => progressTarget = value;

        /// <summary>
        /// Jauge au-dessus du panneau : curseur à <paramref name="value"/> (0..1), zone verte <paramref name="good"/>,
        /// zone rouge à partir de <paramref name="danger"/> (au-delà de 1 = pas de zone rouge).
        /// </summary>
        public void SetGauge(float value, Vector2 good, float danger = 2f, string label = null)
        {
            if (!gaugeOn) gaugeShown = Mathf.Clamp01(value);
            gaugeOn = true;
            gaugeValue = Mathf.Clamp01(value);
            goodZone = good;
            dangerFrom = danger;
            if (gaugeGood != null)
            {
                // Toujours assez large pour être vue, même pour une valeur exacte
                float mid = (good.x + good.y) * 0.5f, half = Mathf.Max((good.y - good.x) * 0.5f, 0.008f);
                gaugeGood.anchorMin = new Vector2(Mathf.Clamp01(mid - half), 0f);
                gaugeGood.anchorMax = new Vector2(Mathf.Clamp01(mid + half), 1f);
            }
            if (gaugeDanger != null)
            {
                gaugeDanger.gameObject.SetActive(danger < 1f);
                gaugeDanger.anchorMin = new Vector2(Mathf.Clamp01(danger), 0f);
                gaugeDanger.anchorMax = Vector2.one;
            }
            if (gaugeLabel != null) gaugeLabel.text = label ?? "";
        }

        public void HideGauge() => gaugeOn = false;

        /// <summary>Le curseur de la jauge est-il dans la zone verte ?</summary>
        private bool GaugeInGood => gaugeValue >= goodZone.x - 0.008f && gaugeValue <= goodZone.y + 0.008f;

        public void SetCursor(Vector2 screenPos, bool isHover)
        {
            if (cursor == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 local);
            cursor.anchoredPosition = local;
            hover = isHover;
        }

        public void Success(string word = null)
        {
            if (stampText == null && stamp != null) stampText = stamp.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (stampText != null) stampText.text = string.IsNullOrEmpty(word) ? "SOIN VALIDÉ" : word;
            stampTime = 0f;
            flashAlpha = 0.35f;
        }

        public void Fail(string message)
        {
            if (failLabel != null) failLabel.text = message;
            failTime = 0f;
        }

        public void SetShift(int done, int total)
        {
            if (shiftLabel == null) return;
            shiftLabel.text = $"GARDE   <b>{done}</b> / {total}";
            shiftPunch = 1f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-10f * dt);

            panelAlpha = Mathf.Lerp(panelAlpha, open && !panelHidden ? 1f : 0f, k);
            if (panelGroup != null) panelGroup.alpha = panelAlpha;
            if (panel != null) panel.anchoredPosition = panelBase + Vector2.down * (1f - panelAlpha) * 30f;

            instructionPunch = Mathf.MoveTowards(instructionPunch, 0f, dt * 4f);
            if (instructionLabel != null)
            {
                instructionLabel.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(instructionPunch * Mathf.PI));
                instructionLabel.alpha = 1f - instructionPunch * 0.6f;
            }

            if (progressGroup != null)
            {
                progressGroup.alpha = Mathf.Lerp(progressGroup.alpha, progressTarget >= 0f && open ? 1f : 0f, k);
                if (progressTarget >= 0f) progressShown = Mathf.Lerp(progressShown, progressTarget, 1f - Mathf.Exp(-14f * dt));
                if (progressFill != null) progressFill.fillAmount = progressShown;
            }

            if (gaugeGroup != null)
            {
                gaugeGroup.alpha = Mathf.Lerp(gaugeGroup.alpha, gaugeOn && open && !panelHidden ? 1f : 0f, k);
                gaugeShown = Mathf.Lerp(gaugeShown, gaugeValue, 1f - Mathf.Exp(-16f * dt));
                if (gaugeMarker != null)
                {
                    gaugeMarker.anchorMin = new Vector2(gaugeShown, 0f);
                    gaugeMarker.anchorMax = new Vector2(gaugeShown, 1f);
                }
                if (gaugeMarkerImage != null)
                {
                    bool bad = gaugeValue >= dangerFrom;
                    Color c = bad ? gaugeBad : GaugeInGood ? gaugeOk : gaugeIdle;
                    // Le curseur clignote dans le rouge
                    if (bad) c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f));
                    gaugeMarkerImage.color = Color.Lerp(gaugeMarkerImage.color, c, 1f - Mathf.Exp(-20f * dt));
                    gaugeMarker.localScale = new Vector3(GaugeInGood ? 1.6f : 1f, 1f, 1f);
                }
            }

            if (cursor != null)
            {
                cursorSize = Mathf.Lerp(cursorSize, hover ? cursorHover : cursorIdle, 1f - Mathf.Exp(-18f * dt));
                float pulse = hover ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 9f) : 1f;
                cursorPunch = Mathf.MoveTowards(cursorPunch, 0f, dt * 6f);
                cursor.sizeDelta = Vector2.one * cursorSize * pulse * (1f - 0.35f * cursorPunch);
                if (cursorImage != null)
                {
                    Color baseC = cursorAccent ?? cursorTint;
                    baseC.a = hover || cursorAccent.HasValue ? 0.95f : 0.6f;
                    cursorImage.color = Color.Lerp(cursorImage.color, baseC, 1f - Mathf.Exp(-20f * dt));
                }
            }

            if (stampTime >= 0f)
            {
                stampTime += dt;
                float t = stampTime;
                // Tampon : arrive gros, s'écrase, puis s'efface
                float s = t < 0.12f ? Mathf.Lerp(2.4f, 0.92f, t / 0.12f) : Mathf.Lerp(0.92f, 1f, Mathf.Clamp01((t - 0.12f) / 0.15f));
                if (stamp != null) stamp.localScale = Vector3.one * s;
                if (stampGroup != null) stampGroup.alpha = t < 0.12f ? t / 0.12f : Mathf.Clamp01(1f - (t - 1.3f) / 0.4f);
                if (t > 1.8f) stampTime = -1f;
            }

            if (failTime >= 0f)
            {
                failTime += dt;
                if (failGroup != null) failGroup.alpha = Mathf.Clamp01(1f - (failTime - 1.4f) / 0.4f);
                if (failLabel != null)
                    failLabel.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(failTime * 70f) * 9f * Mathf.Exp(-failTime * 7f), failLabel.rectTransform.anchoredPosition.y);
                if (failTime > 1.8f) failTime = -1f;
            }

            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 0.8f);
            if (flash != null) flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, flashAlpha);

            shiftPunch = Mathf.MoveTowards(shiftPunch, 0f, dt * 2.5f);
            if (shiftLabel != null) shiftLabel.rectTransform.localScale = Vector3.one * (1f + 0.25f * shiftPunch * shiftPunch);
        }
    }
}
