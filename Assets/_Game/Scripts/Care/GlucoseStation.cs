using System.Collections;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Glycémie capillaire : piquer le bout du doigt à l'autopiqueur, presser le doigt (clic maintenu, par à-coups
    /// si on veut) pour former une goutte dont la taille s'affiche sur une jauge à zone verte, puis y poser la
    /// bandelette du lecteur. Goutte trop petite : le lecteur affiche « E-3 », on essuie et on repique.
    /// Trop pressé : la goutte coule, on essuie et on repique. À chaque raté la patiente grimace.
    /// </summary>
    public class GlucoseStation : CareStation
    {
        private enum Phase { Prick, Squeeze, Busy }

        [Header("Objets")]
        [SerializeField] private Transform lancet;
        [SerializeField] private Collider lancetCollider;
        [Tooltip("Pose de l'autopiqueur contre le doigt (+Z vers la peau).")]
        [SerializeField] private Transform lancetOnFinger;
        [SerializeField] private Collider fingerCollider;
        [Tooltip("Goutte de sang (sphère) au bout du doigt : sa taille suit la pression.")]
        [SerializeField] private Transform drop;
        [Tooltip("Filet de sang quand la goutte coule.")]
        [SerializeField] private Transform drip;
        [SerializeField] private Transform meter;
        [SerializeField] private Collider meterCollider;
        [Tooltip("Pose du lecteur, bandelette dans la goutte.")]
        [SerializeField] private Transform meterOnDrop;
        [SerializeField] private TMP_Text screen;

        [Header("Réglages")]
        [Tooltip("Taille de la goutte par seconde de pression (1 = goutte parfaite).")]
        [SerializeField] private float growRate = 0.55f;
        [Tooltip("Fenêtre de la bonne goutte (taille relative).")]
        [SerializeField] private Vector2 goodRange = new Vector2(0.75f, 1.15f);
        [Tooltip("Au-delà, la goutte coule.")]
        [SerializeField] private float overflow = 1.4f;
        [SerializeField] private float dropDiameter = 0.007f;

        [Header("Sons")]
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private AudioClip beepClip;
        [SerializeField] private AudioClip pressClip;

        [Tooltip("Stress ajouté à chaque raté (la patiente grimace).")]
        [SerializeField] private float failStress = 0.05f;

        private Phase phase;
        private float size;
        private bool pressing;
        private int attempts;
        private Vector3 lancetPos, meterPos;
        private Quaternion lancetRot, meterRot;

        private void Awake()
        {
            lancetPos = lancet.localPosition;
            lancetRot = lancet.localRotation;
            meterPos = meter.localPosition;
            meterRot = meter.localRotation;
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            lancet.SetLocalPositionAndRotation(lancetPos, lancetRot);
            meter.SetLocalPositionAndRotation(meterPos, meterRot);
            size = 0f;
            attempts = 0;
            ShowDrop(false);
            if (screen != null) screen.text = "";
            ToPrick("Cliquez sur l'autopiqueur pour piquer le bout du doigt");
        }

        private void ToPrick(string text)
        {
            phase = Phase.Prick;
            pressing = false;
            HideGauge();
            Progress(-1f);
            Step(1, 3);
            Instruction(text);
            SetHover(lancetCollider);
        }

        // Jauge : 0 → débordement ; zone verte = bonne goutte ; zone rouge = elle va couler
        private void ShowGauge() => Gauge(size / overflow, new Vector2(goodRange.x, goodRange.y) / overflow, (goodRange.y + (overflow - goodRange.y) * 0.4f) / overflow, "Taille de la goutte");

        protected override void OnEnd(bool success)
        {
            StopAllCoroutines();
            if (success) return;
            lancet.SetLocalPositionAndRotation(lancetPos, lancetRot);
            meter.SetLocalPositionAndRotation(meterPos, meterRot);
            ShowDrop(false);
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.Prick:
                    if (Clicked && MouseOver(lancetCollider)) StartCoroutine(Prick());
                    break;

                case Phase.Squeeze:
                    // On presse le doigt (clic maintenu dessus), on relâche quand on veut, puis on pose le lecteur
                    if (!pressing && Clicked && MouseOver(meterCollider)) { StartCoroutine(Read()); break; }
                    bool wasPressing = pressing;
                    pressing = Held && (pressing || MouseOver(fingerCollider));
                    if (pressing && !wasPressing) Play(pressClip, 0.5f, 0.8f);
                    if (pressing)
                    {
                        // La goutte perle vite au début, puis plus lentement
                        size += growRate * dt * Mathf.Lerp(1.3f, 0.7f, size);
                        if (size > overflow) { StartCoroutine(Overflow()); break; }
                    }
                    Step(size >= goodRange.x ? 3 : 2, 3);
                    Instruction(pressing
                        ? (size < goodRange.x ? "Pressez... la goutte grossit" : size <= goodRange.y ? "Zone verte : relâchez !" : "Trop ! Relâchez vite...")
                        : size < goodRange.x ? "Maintenez le clic sur le doigt pour faire perler la goutte jusqu'à la zone verte"
                        : size <= goodRange.y ? "Belle goutte. Cliquez sur le lecteur pour y poser la bandelette"
                        : "Grosse goutte... posez vite le lecteur avant qu'elle coule");
                    ShowGauge();
                    ShowDrop(size > 0.02f);
                    break;
            }

            // La goutte tremble un peu (pouls)
            if (drop != null && drop.gameObject.activeSelf)
            {
                float pulse = 1f + Mathf.Max(0f, Mathf.Sin(Time.time * 7.5f)) * 0.04f;
                float d = dropDiameter * Mathf.Clamp(size, 0.15f, overflow) * pulse;
                drop.localScale = new Vector3(d, d * 0.8f, d);
            }
        }

        private void ShowDrop(bool show)
        {
            if (drop != null) drop.gameObject.SetActive(show);
            if (drip != null) drip.gameObject.SetActive(false);
        }

        private IEnumerator Prick()
        {
            phase = Phase.Busy;
            SetHover();
            yield return Fly(lancet, lancetOnFinger.position, lancetOnFinger.rotation, 0.45f, 0.05f);
            Play(clickClip, 1f, 1.1f);
            Shake(0.1f);
            yield return new WaitForSeconds(0.35f);
            yield return Fly(lancet, transform.TransformPoint(lancetPos), transform.rotation * lancetRot, 0.4f, 0.05f);
            size = 0.15f;
            ShowDrop(true);
            phase = Phase.Squeeze;
            Step(2, 3);
            SetHover(fingerCollider, meterCollider);
        }

        /// <summary>Raté : la patiente grimace, on essuie le doigt et il faut repiquer.</summary>
        private IEnumerator Missed(string message, bool dripping)
        {
            phase = Phase.Busy;
            pressing = false;
            SetHover();
            attempts++;
            Fail(message);
            Horror.StressManager.SpikeStress(failStress);
            if (dripping && drip != null) drip.gameObject.SetActive(true);
            yield return new WaitForSeconds(1.4f);
            size = 0f;
            ShowDrop(false);
            if (screen != null) screen.text = "";
            ToPrick(attempts >= 2 ? $"Essai {attempts + 1}. Repiquez, et surveillez la jauge : relâchez dans le vert"
                : "Doigt essuyé. Repiquez avec l'autopiqueur");
        }

        private IEnumerator Overflow() => Missed("La goutte a coulé sur le drap... il faut repiquer", true);

        private IEnumerator Read()
        {
            phase = Phase.Busy;
            SetHover();
            HideGauge();
            bool enough = size >= goodRange.x;
            yield return Fly(meter, meterOnDrop.position, meterOnDrop.rotation, 0.45f, 0.05f);
            if (!enough)
            {
                // Pas assez de sang : le lecteur refuse la mesure
                if (screen != null) screen.text = "<size=140%><b>E-3</b></size>\n<size=60%>échantillon\ninsuffisant</size>";
                Play(beepClip, 0.8f, 0.7f);
                yield return new WaitForSeconds(0.25f);
                Play(beepClip, 0.8f, 0.7f);
                yield return new WaitForSeconds(0.6f);
                yield return Fly(meter, transform.TransformPoint(meterPos), transform.rotation * meterRot, 0.4f, 0.05f);
                yield return Missed("Goutte trop petite : le lecteur affiche une erreur", false);
                yield break;
            }
            // La bandelette aspire la goutte
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                size = Mathf.Lerp(size, 0f, t);
                yield return null;
            }
            ShowDrop(false);
            if (screen != null) screen.text = "- - -";
            Play(beepClip, 0.7f, 1.3f);
            yield return new WaitForSeconds(1.1f);
            float g = Random.Range(0.82f, 1.38f);
            if (screen != null) screen.text = $"<size=140%><b>{g:0.00}</b></size>\n<size=70%>g/L</size>";
            Play(beepClip, 0.8f, 1.6f);
            yield return Fly(meter, transform.TransformPoint(meterPos), transform.rotation * meterRot, 0.4f, 0.05f);
            Complete();
        }

        private static void Shake(float amount) => Feel.CameraShaker.ShakeAll(amount);
    }
}
