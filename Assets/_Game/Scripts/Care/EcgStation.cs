using System.Collections;
using Mowtow.Horror;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// ECG : le drap rabattu, prendre chaque électrode sur sa carte et la coller sur le repère de sa couleur
    /// (rouge, jaune, vert, noir) ; une électrode posée au mauvais endroit se décolle. Une fois les quatre
    /// en place, clic maintenu sur le moniteur pour enregistrer le tracé. Parfois, le tracé devient plat...
    /// </summary>
    public class EcgStation : CareStation
    {
        private enum Phase { Pick, Carry, Record, Busy }

        [Header("Objets")]
        [Tooltip("Électrodes (pivot sous l'adhésif, +Y = côté pression), dans l'ordre des couleurs.")]
        [SerializeField] private Transform[] electrodes;
        [SerializeField] private Collider[] electrodeColliders;
        [Tooltip("Repères sur le torse, même ordre que les électrodes.")]
        [SerializeField] private Transform[] targets;
        [SerializeField] private Renderer[] markers;
        [SerializeField] private LineRenderer[] wires;
        [Tooltip("Prise du moniteur où arrivent les fils.")]
        [SerializeField] private Transform jack;
        [SerializeField] private Collider monitorCollider;
        [Tooltip("Tracé sur l'écran du moniteur (positions locales, X = temps, Y = tension).")]
        [SerializeField] private LineRenderer trace;
        [SerializeField] private Vector2 traceSize = new Vector2(0.18f, 0.05f);
        [SerializeField] private TMP_Text readout;
        [SerializeField] private SheetFold sheetFold;
        [Tooltip("Carte des électrodes : posée sur le drap rabattu, visible seulement pendant le soin.")]
        [SerializeField] private Transform card;

        [Header("Relief du torse")]
        [SerializeField] private float[] heights;
        [SerializeField] private int res;
        [SerializeField] private Vector3 gridOrigin;
        [SerializeField] private Vector2 gridSize;

        [Header("Réglages")]
        [SerializeField] private float radius = 0.025f;
        [SerializeField] private float recordTime = 3f;
        [SerializeField, Range(0f, 1f)] private float flatlineChance = 0.3f;

        [Header("Sons")]
        [SerializeField] private AudioClip snapClip;
        [SerializeField] private AudioClip beepClip;

        private static readonly string[] ColorNames = { "rouge", "jaune", "verte", "noire" };

        private Phase phase;
        private int carried = -1;
        private bool[] placed;
        private Vector3[] restPos;
        private Quaternion[] restRot;
        private float record, sweep, bpm, beatTimer, flatTimer;
        private bool flatDone, flat;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            int n = electrodes.Length;
            placed = new bool[n];
            restPos = new Vector3[n];
            restRot = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                restPos[i] = electrodes[i].localPosition;
                restRot[i] = electrodes[i].localRotation;
            }
            SetMarkers(false);
            ShowKit(false);
            UpdateWires();
            DrawTrace(0f, true);
        }

        /// <summary>Carte, électrodes et fils : sortis seulement pendant le soin.</summary>
        private void ShowKit(bool show)
        {
            if (card != null) card.gameObject.SetActive(show);
            foreach (var e in electrodes) e.gameObject.SetActive(show);
            if (wires != null) foreach (var w in wires) if (w != null) w.enabled = show;
        }

        private IEnumerator TakeOutKit()
        {
            phase = Phase.Busy;
            Instruction("On rabat le drap...");
            yield return new WaitForSeconds(0.65f);
            ShowKit(true);
            Play(snapClip, 0.3f, 0.8f);
            ToPick();
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            for (int i = 0; i < electrodes.Length; i++)
            {
                placed[i] = false;
                electrodes[i].SetLocalPositionAndRotation(restPos[i], restRot[i]);
            }
            carried = -1;
            record = 0f;
            bpm = Random.Range(64f, 86f);
            flatDone = false;
            flat = false;
            if (sheetFold != null) sheetFold.SetFolded(true);
            SetMarkers(true);
            if (readout != null) readout.text = "";
            ShowKit(false);
            StartCoroutine(TakeOutKit());
        }

        protected override void OnEnd(bool success)
        {
            StopAllCoroutines();
            SetMarkers(false);
            if (sheetFold != null) sheetFold.SetFolded(false);
            // Électrodes retirées (soin fini ou abandonné)
            for (int i = 0; i < electrodes.Length; i++)
            {
                placed[i] = false;
                electrodes[i].SetLocalPositionAndRotation(restPos[i], restRot[i]);
            }
            ShowKit(false);
            UpdateWires();
            DrawTrace(0f, true);
        }

        private int PlacedCount { get { int c = 0; foreach (var p in placed) if (p) c++; return c; } }

        private void ToPick()
        {
            phase = Phase.Pick;
            carried = -1;
            var free = new System.Collections.Generic.List<Collider>();
            for (int i = 0; i < electrodes.Length; i++) if (!placed[i]) free.Add(electrodeColliders[i]);
            SetHover(free.ToArray());
            Step(1 + PlacedCount, electrodes.Length + 1);
            Instruction(PlacedCount == 0 ? "Prenez une électrode sur la carte" : "Électrode suivante");
            Progress(PlacedCount / (float)electrodes.Length);
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.Pick:
                    for (int i = 0; i < electrodes.Length; i++)
                        if (!placed[i] && Clicked && MouseOver(electrodeColliders[i]))
                        {
                            carried = i;
                            phase = Phase.Carry;
                            SetHover();
                            Play(snapClip, 0.4f, 1.3f);
                            Instruction($"Collez l'électrode {ColorNames[i]} sur le repère {ColorNames[i]}");
                            break;
                        }
                    break;
                case Phase.Carry:
                    Carry(dt);
                    break;
                case Phase.Record:
                    Record(dt);
                    break;
            }
            UpdateWires();
            if (phase != Phase.Record && phase != Phase.Busy) DrawTrace(dt, PlacedCount < electrodes.Length);
            PulseMarkers();
        }

        private Vector3[] markerScale;

        // Le repère de l'électrode tenue bat pour qu'on le trouve tout de suite
        private void PulseMarkers()
        {
            if (markers == null) return;
            if (markerScale == null)
            {
                markerScale = new Vector3[markers.Length];
                for (int i = 0; i < markers.Length; i++) if (markers[i] != null) markerScale[i] = markers[i].transform.localScale;
            }
            float k = 1f + 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * 7f));
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] == null) continue;
                var s = markerScale[i];
                markers[i].transform.localScale = phase == Phase.Carry && i == carried ? new Vector3(s.x * k, s.y, s.z * k) : s;
            }
        }

        private void Carry(float dt)
        {
            var e = electrodes[carried];
            if (MouseOnPlane(targets[carried].position, transform.up, out Vector3 world))
            {
                Vector3 local = transform.InverseTransformPoint(world);
                local.x = Mathf.Clamp(local.x, gridOrigin.x - 0.05f, gridOrigin.x + gridSize.x + 0.05f);
                local.z = Mathf.Clamp(local.z, gridOrigin.z - 0.05f, gridOrigin.z + gridSize.y + 0.05f);
                local.y = SurfaceY(local.x, local.z) + 0.015f;
                Vector3 goal = transform.TransformPoint(local);
                e.SetPositionAndRotation(Vector3.Lerp(e.position, goal, 1f - Mathf.Exp(-18f * dt)), transform.rotation);
            }
            if (!Clicked) return;

            // Repère le plus proche du curseur
            Vector3 here = transform.InverseTransformPoint(e.position);
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < targets.Length; i++)
            {
                Vector3 p = transform.InverseTransformPoint(targets[i].position);
                float d = new Vector2(here.x - p.x, here.z - p.z).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (bestD > radius * 1.6f) return; // clic dans le vide : on continue de la tenir
            if (best != carried || placed[best])
            {
                Fail($"Pas là : l'électrode {ColorNames[carried]} va sur le repère {ColorNames[carried]}");
                StartCoroutine(Return(carried));
                return;
            }
            placed[carried] = true;
            e.SetPositionAndRotation(targets[carried].position, transform.rotation);
            Play(snapClip, 0.8f, 1f);
            SetMarkers(true);
            if (PlacedCount >= electrodes.Length)
            {
                phase = Phase.Record;
                Step(electrodes.Length + 1, electrodes.Length + 1);
                SetHover(monitorCollider);
                Progress(0f);
            }
            else ToPick();
        }

        private IEnumerator Return(int i)
        {
            phase = Phase.Busy;
            yield return Fly(electrodes[i], transform.TransformPoint(restPos[i]), transform.rotation * restRot[i], 0.35f, 0.04f);
            ToPick();
        }

        private void Record(float dt)
        {
            bool hold = Held && MouseOver(monitorCollider);
            // Parfois, à mi-enregistrement, plus rien : un trait plat et un bip continu... puis ça repart
            if (hold && !flatDone && record > recordTime * 0.5f && Random.value < flatlineChance) { flatDone = true; StartCoroutine(Flatline()); return; }
            if (hold && !flatDone && record > recordTime * 0.5f) flatDone = true;
            record = hold ? record + dt : Mathf.Max(0f, record - dt);
            Progress(record / recordTime);
            Instruction(hold ? "Enregistrement... ne lâchez pas" : "Maintenez le clic sur le moniteur pour enregistrer le tracé");
            DrawTrace(dt, false);
            if (record >= recordTime)
            {
                phase = Phase.Busy;
                StartCoroutine(Finish());
            }
        }

        private IEnumerator Flatline()
        {
            phase = Phase.Busy;
            LockExit(true);
            flat = true;
            Instruction("...");
            for (float t = 0f; t < 2.4f; t += Time.deltaTime)
            {
                DrawTrace(Time.deltaTime, false);
                flatTimer -= Time.deltaTime;
                if (flatTimer <= 0f) { flatTimer = 0.09f; Play(beepClip, 0.5f, 1.9f, 0f); }
                yield return null;
            }
            flat = false;
            StressManager.SpikeStress(0.15f);
            LockExit(false);
            phase = Phase.Record;
        }

        private IEnumerator Finish()
        {
            if (readout != null) readout.text = $"<b>{Mathf.RoundToInt(bpm)}</b> <size=60%>bpm  ·  sinusal</size>";
            Instruction("Rythme sinusal régulier.");
            Play(beepClip, 0.7f, 1.3f, 0f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { DrawTrace(Time.deltaTime, false); yield return null; }
            Complete();
        }

        // ------------------------------------------------------------------ Tracé

        private void DrawTrace(float dt, bool idle)
        {
            if (trace == null) return;
            int n = trace.positionCount;
            sweep += dt * 1.6f;
            beatTimer -= dt;
            if (!idle && !flat && beatTimer <= 0f)
            {
                beatTimer = 60f / bpm;
                Play(beepClip, 0.18f, 2f, 0f);
            }
            float period = 60f / bpm * 1.6f;
            for (int i = 0; i < n; i++)
            {
                float x = i / (n - 1f);
                float y = 0f;
                if (!idle && !flat)
                {
                    float ph = Mathf.Repeat(sweep - x * 1.6f * 2.2f, period) / period; // phase du battement
                    y = Pqrst(ph);
                }
                else if (idle) y = (Mathf.PerlinNoise(x * 30f, Time.time * 4f) - 0.5f) * 0.15f;
                trace.SetPosition(i, new Vector3((x - 0.5f) * traceSize.x, y * traceSize.y * 0.5f, 0f));
            }
        }

        // Forme d'un battement : onde P, complexe QRS, onde T
        private static float Pqrst(float t)
        {
            float G(float c, float w, float a) => a * Mathf.Exp(-(t - c) * (t - c) / (2f * w * w));
            return G(0.18f, 0.025f, 0.15f) + G(0.3f, 0.008f, -0.2f) + G(0.32f, 0.01f, 1f) + G(0.345f, 0.01f, -0.35f) + G(0.55f, 0.04f, 0.3f);
        }

        private void UpdateWires()
        {
            if (wires == null || jack == null) return;
            for (int i = 0; i < wires.Length && i < electrodes.Length; i++)
            {
                var w = wires[i];
                if (w == null) continue;
                Vector3 a = electrodes[i].position + electrodes[i].up * 0.004f, c = jack.position;
                Vector3 b = (a + c) * 0.5f + Vector3.down * 0.1f;
                int n = w.positionCount;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (n - 1f);
                    w.SetPosition(k, (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c);
                }
            }
        }

        private void SetMarkers(bool visible)
        {
            if (markers == null) return;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] == null) continue;
                markers[i].gameObject.SetActive(visible && !placed[i]);
            }
        }

        protected override bool CanGlow(Renderer r) => markers == null || System.Array.IndexOf(markers, r) < 0;

        private float SurfaceY(float x, float z)
        {
            if (heights == null || res < 2 || heights.Length < res * res) return gridOrigin.y;
            float u = Mathf.Clamp01((x - gridOrigin.x) / gridSize.x) * (res - 1);
            float v = Mathf.Clamp01((z - gridOrigin.z) / gridSize.y) * (res - 1);
            int i = Mathf.Min((int)u, res - 2), j = Mathf.Min((int)v, res - 2);
            float fu = u - i, fv = v - j;
            float a = Mathf.Lerp(heights[j * res + i], heights[j * res + i + 1], fu);
            float b = Mathf.Lerp(heights[(j + 1) * res + i], heights[(j + 1) * res + i + 1], fu);
            return Mathf.Lerp(a, b, fv);
        }
    }
}
