using System.Collections;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Constantes : enfiler le brassard, gonfler à la poire jusqu'à la zone verte, puis dégonfler lentement
    /// à la valve en écoutant les battements (Korotkoff). Affiche la tension "12/8".
    /// </summary>
    public class VitalsStation : CareStation
    {
        private enum Phase { PlaceCuff, Pump, Deflate, Done }

        [Header("Objets")]
        [SerializeField] private Transform cuff;
        [SerializeField] private Collider cuffCollider;
        [SerializeField] private Transform cuffOnArm;
        [SerializeField] private Transform bulb;
        [SerializeField] private Collider bulbCollider;
        [SerializeField] private Transform valve;
        [SerializeField] private Collider valveCollider;
        [SerializeField] private Transform needle;
        [SerializeField] private TMP_Text resultLabel;

        [Header("Réglages (mmHg)")]
        [SerializeField] private float pumpStep = 24f;
        [SerializeField] private float leak = 2.5f;
        [SerializeField] private float zoneMin = 160f;
        [SerializeField] private float zoneMax = 200f;
        [SerializeField] private float burst = 250f;
        [SerializeField] private float deflateRate = 17f;
        [SerializeField] private float gaugeMax = 300f;
        [SerializeField] private float gaugeStartAngle = 135f;
        [SerializeField] private float gaugeSweep = 270f;

        [Header("Sons")]
        [SerializeField] private AudioClip squeezeClip;
        [SerializeField] private AudioClip velcroClip;
        [SerializeField] private AudioClip heartClip;
        [SerializeField] private AudioSource hissLoop;

        private Phase phase;
        private float pressure;
        private float shown;
        private float bulbSquash;
        private float beatTimer;
        private float needleKick;
        private int systolic, diastolic, bpm;
        private Vector3 cuffPos;
        private Quaternion cuffRot;
        private Vector3 bulbScale;
        private Quaternion valveRot;

        private void Awake()
        {
            cuffPos = cuff.localPosition;
            cuffRot = cuff.localRotation;
            bulbScale = bulb.localScale;
            valveRot = valve.localRotation;
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            cuff.localPosition = cuffPos;
            cuff.localRotation = cuffRot;
            pressure = 0f;
            systolic = Random.Range(116, 134);
            diastolic = Random.Range(74, 86);
            bpm = Random.Range(66, 82);
            if (resultLabel != null) resultLabel.text = "";
            phase = Phase.PlaceCuff;
            Step(1, 3);
            Instruction("Cliquez sur le brassard pour l'enfiler au bras");
            SetHover(cuffCollider);
        }

        protected override void OnEnd(bool success)
        {
            if (hissLoop != null) hissLoop.volume = 0f;
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.PlaceCuff:
                    if (Clicked && MouseOver(cuffCollider)) StartCoroutine(PlaceCuff());
                    break;

                case Phase.Pump:
                    if (Clicked && MouseOver(bulbCollider))
                    {
                        pressure += pumpStep * Random.Range(0.85f, 1.15f);
                        bulbSquash = 1f;
                        needleKick = 6f;
                        Play(squeezeClip, 0.9f, 0.9f + pressure / 600f);
                    }
                    pressure = Mathf.Max(0f, pressure - leak * dt);
                    if (pressure > burst)
                    {
                        Fail("Trop serré ! Elle grimace...");
                        StartCoroutine(Dump());
                    }
                    else if (pressure >= zoneMin)
                    {
                        phase = Phase.Deflate;
                        Step(3, 3);
                        Instruction("Maintenez la valve pour dégonfler lentement... écoutez le cœur");
                        SetHover(valveCollider, bulbCollider);
                    }
                    else Instruction("Pompez sur la poire jusqu'à la zone verte");
                    Progress(-1f);
                    Gauge(pressure / gaugeMax, new Vector2(zoneMin, zoneMax) / gaugeMax, burst / gaugeMax, "Pression du brassard");
                    break;

                case Phase.Deflate:
                    bool opening = Held && MouseOver(valveCollider);
                    if (Clicked && MouseOver(bulbCollider))
                    {
                        pressure += pumpStep;
                        bulbSquash = 1f;
                        Play(squeezeClip, 0.9f, 0.9f + pressure / 600f);
                    }
                    if (pressure > burst) { Fail("Trop serré ! Elle grimace..."); StartCoroutine(Dump()); break; }

                    pressure = Mathf.Max(0f, pressure - (opening ? deflateRate : leak * 0.5f) * dt);
                    if (hissLoop != null) hissLoop.volume = Mathf.Lerp(hissLoop.volume, opening ? 0.55f : 0f, 1f - Mathf.Exp(-12f * dt));
                    if (valve != null) valve.localRotation = valveRot * Quaternion.Euler(0f, opening ? 70f : 0f, 0f);
                    Instruction(pressure > zoneMax ? "Un peu haut... maintenez la valve pour dégonfler" : "Maintenez la valve pour dégonfler lentement... écoutez le cœur");

                    // Battements audibles entre systolique et diastolique
                    if (pressure <= systolic && pressure >= diastolic)
                    {
                        beatTimer -= dt;
                        if (beatTimer <= 0f)
                        {
                            beatTimer = 60f / bpm;
                            needleKick = 4f;
                            Play(heartClip, 0.9f, 1f, 0.02f);
                        }
                    }
                    Progress(Mathf.InverseLerp(zoneMin, diastolic - 8f, pressure));
                    Gauge(pressure / gaugeMax, new Vector2(diastolic - 8f, systolic + 6f) / gaugeMax, burst / gaugeMax, "Descendez lentement : le cœur s'entend dans la zone verte");
                    if (pressure < diastolic - 8f) Finish();
                    break;
            }

            // Visuels
            bulbSquash = Mathf.MoveTowards(bulbSquash, 0f, dt * 6f);
            bulb.localScale = Vector3.Scale(bulbScale, new Vector3(1f + 0.25f * bulbSquash, 1f - 0.35f * bulbSquash, 1f + 0.25f * bulbSquash));
            needleKick = Mathf.Lerp(needleKick, 0f, 1f - Mathf.Exp(-10f * dt));
            shown = Mathf.Lerp(shown, pressure, 1f - Mathf.Exp(-12f * dt));
            float tremble = (Mathf.PerlinNoise(Time.time * 18f, 0.3f) - 0.5f) * (1.5f + shown / 60f);
            float angle = gaugeStartAngle - (shown + tremble + needleKick) / gaugeMax * gaugeSweep;
            needle.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private IEnumerator PlaceCuff()
        {
            phase = Phase.Done;
            SetHover();
            Play(velcroClip, 0.8f);
            yield return Fly(cuff, cuffOnArm.position, cuffOnArm.rotation, 0.45f, 0.06f);
            Play(velcroClip, 1f, 1.15f);
            phase = Phase.Pump;
            Step(2, 3);
            SetHover(bulbCollider);
        }

        private IEnumerator Dump(bool resume = true)
        {
            phase = Phase.Done;
            SetHover();
            if (hissLoop != null) hissLoop.volume = 0.8f;
            while (pressure > 0f)
            {
                pressure = Mathf.Max(0f, pressure - 160f * Time.deltaTime);
                yield return null;
            }
            if (hissLoop != null) hissLoop.volume = 0f;
            if (!resume) yield break;
            phase = Phase.Pump;
            Step(2, 3);
            SetHover(bulbCollider);
        }

        private void Finish()
        {
            phase = Phase.Done;
            if (hissLoop != null) hissLoop.volume = 0f;
            HideGauge();
            if (resultLabel != null)
                resultLabel.text = $"TA  <b>{Mathf.RoundToInt(systolic / 10f)}/{Mathf.RoundToInt(diastolic / 10f)}</b>\nFC  <b>{bpm}</b>";
            StartCoroutine(Dump(false));
            Complete();
        }
    }
}
