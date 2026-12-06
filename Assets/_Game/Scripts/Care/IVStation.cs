using System.Collections;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Perfusion : accrocher la poche au pied, puis régler le débit à la molette (ou en glissant sur la roulette)
    /// jusqu'à la prescription, et le tenir quelques secondes. Les gouttes tombent au rythme réel.
    /// </summary>
    public class IVStation : CareStation
    {
        private enum Phase { Hang, Adjust, Done }

        [Header("Objets")]
        [SerializeField] private Transform bag;
        [SerializeField] private Collider bagCollider;
        [SerializeField] private Transform bagHook;
        [SerializeField] private GameObject tubing;
        [SerializeField] private Transform roller;
        [SerializeField] private Collider rollerCollider;
        [SerializeField] private Transform drop;
        [SerializeField] private Transform dropFrom;
        [SerializeField] private Transform dropTo;
        [SerializeField] private TMP_Text display;
        [Tooltip("Fiche de prescription posée sur la table (affiche le débit tiré).")]
        [SerializeField] private TMP_Text prescription;

        [Header("Débit (gouttes/min)")]
        [SerializeField] private float targetRate = 30f;
        [Tooltip("Débit prescrit tiré au hasard pour la nuit, entre ces bornes (x = y : débit fixe).")]
        [SerializeField] private Vector2Int randomRate = new Vector2Int(18, 45);
        [Tooltip("Écart toléré (0 = pile la valeur prescrite).")]
        [SerializeField] private float tolerance = 0f;
        [SerializeField] private float holdTime = 2.5f;
        [SerializeField] private float maxRate = 90f;
        [Tooltip("Gouttes/min par cran de molette.")]
        [SerializeField] private float scrollStep = 1f;

        [Header("Sons")]
        [SerializeField] private AudioClip hangClip;
        [SerializeField] private AudioClip dripClip;
        [SerializeField] private AudioClip tickClip;

        private Phase phase;
        private float rate;      // valeur continue (glisser sur la roulette)
        private int shown;       // valeur réglée, entière
        private float inRange;
        private float dropTimer;
        private float dropAnim = -1f;
        private float lastTick;
        private Vector3 bagPos;
        private Quaternion bagRot;
        private Vector3 tubingScale;

        private void Awake()
        {
            bagPos = bag.localPosition;
            bagRot = bag.localRotation;
            if (tubing != null) tubingScale = tubing.transform.localScale;
            if (drop != null) drop.gameObject.SetActive(false);
            if (randomRate.y > randomRate.x) targetRate = Random.Range(randomRate.x, randomRate.y + 1);
            if (prescription != null) prescription.text = $"<b>PRESCRIPTION</b>\nNaCl 0,9 %\n<b>{targetRate:0} gouttes/min</b>";
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            bag.localPosition = bagPos;
            bag.localRotation = bagRot;
            if (tubing != null) tubing.SetActive(false);
            rate = 0f;
            shown = 0;
            inRange = 0f;
            UpdateDisplay();
            phase = Phase.Hang;
            Step(1, 2);
            Instruction("Accrochez la poche au pied à perfusion");
            SetHover(bagCollider);
        }

        protected override void OnEnd(bool success)
        {
            if (!success) StopAllCoroutines();
        }

        protected override void Tick(float dt)
        {
            if (phase == Phase.Hang)
            {
                if (Clicked && MouseOver(bagCollider)) StartCoroutine(Hang());
            }
            else if (phase == Phase.Adjust)
            {
                int before = shown;
                float scroll = Scroll;
                if (scroll != 0f) rate = Mathf.Round(rate) + scroll * scrollStep; // la molette tombe sur des valeurs rondes
                if (Held && MouseOver(rollerCollider)) rate += MouseDelta.y * 0.08f;
                rate = Mathf.Clamp(rate, 0f, maxRate);
                shown = Mathf.RoundToInt(rate);
                if (shown != before)
                {
                    lastTick = shown;
                    Play(tickClip, 0.45f, shown > before ? 1.1f : 0.9f);
                }
                roller.localRotation = Quaternion.Euler(rate * -6f, 0f, 0f);

                bool ok = OnTarget;
                inRange = ok ? inRange + dt : Mathf.Max(0f, inRange - dt * 2f);
                Progress(inRange / holdTime);
                Instruction(ok ? "Parfait... laissez couler" : $"Réglez le débit à {targetRate:0} gouttes/min (molette)");
                UpdateDisplay();
                if (inRange >= holdTime)
                {
                    phase = Phase.Done;
                    Complete();
                }
            }

            UpdateDrops(dt);
        }

        private void UpdateDrops(float dt)
        {
            if (drop == null || phase == Phase.Hang) return;
            if (shown > 0)
            {
                dropTimer += dt * shown / 60f;
                if (dropTimer >= 1f)
                {
                    dropTimer -= 1f;
                    dropAnim = 0f;
                    drop.gameObject.SetActive(true);
                }
            }
            if (dropAnim >= 0f)
            {
                dropAnim += dt / 0.22f;
                float t = dropAnim * dropAnim;
                drop.position = Vector3.Lerp(dropFrom.position, dropTo.position, t);
                drop.localScale = Vector3.one * 0.006f * (1f + 0.4f * (1f - dropAnim));
                if (dropAnim >= 1f)
                {
                    dropAnim = -1f;
                    drop.gameObject.SetActive(false);
                    Play(dripClip, 0.35f, 1f, 0.12f);
                }
            }
        }

        private bool OnTarget => Mathf.Abs(shown - targetRate) <= tolerance + 0.01f;

        private void UpdateDisplay()
        {
            if (display == null) return;
            display.text = $"<size=60%>DÉBIT</size>\n<color={(OnTarget ? "#9CF0A8" : "#F0E6C8")}>{shown:00}</color> <size=50%>gt/min</size>";
        }

        private IEnumerator Hang()
        {
            phase = Phase.Done;
            SetHover();
            Play(hangClip, 0.8f);
            yield return Fly(bag, bagHook.position, bagHook.rotation, 0.55f, 0.15f);
            Play(hangClip, 1f, 1.2f);
            if (tubing != null)
            {
                tubing.SetActive(true);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
                {
                    tubing.transform.localScale = new Vector3(tubingScale.x, tubingScale.y * t, tubingScale.z);
                    yield return null;
                }
                tubing.transform.localScale = tubingScale;
            }
            phase = Phase.Adjust;
            SetHover(rollerCollider);
            Step(2, 2);
        }
    }
}
