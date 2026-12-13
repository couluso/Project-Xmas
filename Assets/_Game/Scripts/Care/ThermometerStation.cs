using System.Collections;
using Mowtow.Horror;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Température : prendre le thermomètre frontal, le poser sur le repère du front (clic maintenu) et ne plus
    /// bouger le temps de la mesure ; s'éloigner du repère fait repartir la mesure. La main tremble avec le stress.
    /// L'écran affiche la température ; parfois de la fièvre... et parfois une valeur qui n'a rien d'humain.
    /// </summary>
    public class ThermometerStation : CareStation
    {
        private enum Phase { Pick, Measure, Busy }

        [Header("Objets")]
        [Tooltip("Thermomètre (pivot à la sonde, +Z vers la peau).")]
        [SerializeField] private Transform thermometer;
        [SerializeField] private Collider thermometerCollider;
        [Tooltip("Collider de la tête : le thermomètre glisse sur sa surface.")]
        [SerializeField] private Collider headCollider;
        [Tooltip("Point de mesure au milieu du front (+Y = normale à la peau).")]
        [SerializeField] private Transform target;
        [SerializeField] private Renderer marker;
        [SerializeField] private TMP_Text screen;

        [Header("Réglages")]
        [SerializeField] private float radius = 0.035f;
        [SerializeField] private float measureTime = 2.5f;
        [Tooltip("Tremblement de la main à stress max (mètres).")]
        [SerializeField] private float stressTremor = 0.01f;
        [SerializeField, Range(0f, 1f)] private float feverChance = 0.2f;
        [SerializeField, Range(0f, 1f)] private float coldChance = 0.1f;
        [SerializeField] private Color markerIdle = new Color(0.4f, 0.85f, 1f, 0.5f);
        [SerializeField] private Color markerOn = new Color(0.35f, 0.95f, 0.45f, 0.8f);

        [Header("Sons")]
        [SerializeField] private AudioClip beepClip;
        [SerializeField] private AudioClip touchClip;

        private Phase phase;
        private float measure, tickTimer;
        private Vector3 restPos, smoothed;
        private Quaternion restRot;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            restPos = thermometer.localPosition;
            restRot = thermometer.localRotation;
            if (marker != null) marker.enabled = false;
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            thermometer.SetLocalPositionAndRotation(restPos, restRot);
            if (screen != null) screen.text = "- -";
            measure = 0f;
            phase = Phase.Pick;
            Step(1, 3);
            Instruction("Prenez le thermomètre");
            SetHover(thermometerCollider);
            SetMarker(false);
        }

        protected override void OnEnd(bool success)
        {
            StopAllCoroutines();
            if (marker != null) marker.enabled = false;
            if (!success) thermometer.SetLocalPositionAndRotation(restPos, restRot);
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.Pick:
                    if (Clicked && MouseOver(thermometerCollider)) StartCoroutine(Pick());
                    break;
                case Phase.Measure:
                    Measure(dt);
                    break;
            }
        }

        private IEnumerator Pick()
        {
            phase = Phase.Busy;
            SetHover();
            Vector3 p = target.position + target.up * 0.04f;
            yield return Fly(thermometer, p, Quaternion.LookRotation(-target.up, target.right), 0.4f, 0.05f);
            smoothed = p;
            if (marker != null) marker.enabled = true;
            phase = Phase.Measure;
            Step(2, 3);
            SetHover(headCollider);
        }

        private void Measure(float dt)
        {
            // Le thermomètre suit la souris sur le visage (ou flotte au-dessus quand on vise à côté)
            Vector3 pos, normal;
            if (MouseOver(headCollider, out RaycastHit hit)) { pos = hit.point; normal = hit.normal; }
            else if (MouseOnPlane(target.position, target.up, out pos)) normal = target.up;
            else { pos = target.position; normal = target.up; }

            float stress = StressManager.Current != null ? StressManager.Current.Value : 0f;
            float t = Time.time;
            pos += new Vector3(Mathf.PerlinNoise(t * 3f, 0.2f) - 0.5f, 0f, Mathf.PerlinNoise(0.9f, t * 3f) - 0.5f) * (2f * stressTremor * stress);
            bool press = Held;
            Vector3 goal = pos + normal * (press ? 0.003f : 0.02f);
            smoothed = Vector3.Lerp(smoothed, goal, 1f - Mathf.Exp(-16f * dt));
            thermometer.SetPositionAndRotation(smoothed, Quaternion.Slerp(thermometer.rotation, Quaternion.LookRotation(-normal, target.right), 1f - Mathf.Exp(-12f * dt)));

            float d = Vector3.Distance(Vector3.ProjectOnPlane(pos - target.position, target.up), Vector3.zero);
            bool on = press && d <= radius;
            if (press && M.leftButton.wasPressedThisFrame) Play(touchClip, 0.25f, 1.5f);
            SetMarker(d <= radius);

            if (on)
            {
                measure += dt;
                tickTimer -= dt;
                if (tickTimer <= 0f) { tickTimer = 0.5f; Play(beepClip, 0.2f, 2.2f, 0f); }
            }
            else if (measure > 0f && !press) measure = Mathf.Max(0f, measure - dt * 2f);
            else if (measure > 0f && d > radius) measure = 0f; // on a glissé : la mesure repart de zéro

            Progress(measure / measureTime);
            if (screen != null) screen.text = on ? new string('.', 1 + (int)(measure * 3f) % 3) : "- -";
            Instruction(!press ? "Posez le thermomètre au milieu du front et maintenez le clic"
                : d > radius ? "Plus au milieu du front"
                : "Ne bougez plus...");

            if (measure >= measureTime)
            {
                phase = Phase.Busy;
                StartCoroutine(Finish());
            }
        }

        private IEnumerator Finish()
        {
            Step(3, 3);
            SetHover();
            if (marker != null) marker.enabled = false;
            float roll = Random.value;
            float temp = roll < coldChance ? Random.Range(33.6f, 34.4f) : roll < coldChance + feverChance ? Random.Range(38.2f, 39.1f) : Random.Range(36.3f, 37.4f);
            string color = temp < 35f ? "#7FB8FF" : temp >= 38f ? "#FF8A3D" : "#1E2A1E";
            if (screen != null) screen.text = $"<color={color}><b>{temp:0.0}</b></color> <size=60%>°C</size>";
            Play(beepClip, 0.7f, 1.4f, 0f);
            yield return new WaitForSeconds(0.15f);
            Play(beepClip, 0.7f, 1.4f, 0f);
            if (temp < 35f)
            {
                // Elle est froide. Beaucoup trop froide.
                Instruction("... 34 degrés ?");
                StressManager.SpikeStress(0.12f);
                yield return new WaitForSeconds(1.4f);
            }
            else Instruction(temp >= 38f ? "Elle a de la fièvre. À noter." : "Température normale.");
            yield return new WaitForSeconds(0.8f);
            yield return Fly(thermometer, transform.TransformPoint(restPos), transform.rotation * restRot, 0.4f, 0.05f);
            Complete();
        }

        private void SetMarker(bool on)
        {
            if (marker == null) return;
            block ??= new MaterialPropertyBlock();
            marker.GetPropertyBlock(block);
            block.SetColor("_BaseColor", on ? markerOn : markerIdle);
            marker.SetPropertyBlock(block);
        }

        protected override bool CanGlow(Renderer r) => r != marker;
    }
}
