using System.Collections;
using Mowtow.Horror;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Auscultation : prendre le stéthoscope, le promener sur la poitrine (il suit le relief du corps) et,
    /// clic maintenu, l'immobiliser sur chacun des foyers marqués jusqu'à bien entendre le cœur.
    /// Plus le pavillon est proche du foyer, plus les battements sont nets. La main tremble avec le stress.
    /// Parfois, sur le dernier foyer, le cœur s'arrête... puis repart d'un coup.
    /// </summary>
    public class AuscultationStation : CareStation
    {
        private enum Phase { Pick, Listen, Busy }

        [Header("Objets")]
        [Tooltip("Pavillon du stéthoscope (pivot au contact, +Y = normale à la peau).")]
        [SerializeField] private Transform chestPiece;
        [SerializeField] private Collider chestPieceCollider;
        [Tooltip("Foyers d'auscultation, dans l'ordre (repères posés sur la poitrine).")]
        [SerializeField] private Transform[] points;
        [Tooltip("Pastilles affichées sur les foyers (même ordre).")]
        [SerializeField] private Renderer[] markers;
        [SerializeField] private Color markerIdle = new Color(0.5f, 0.85f, 1f, 0.45f);
        [SerializeField] private Color markerActive = new Color(0.4f, 0.85f, 1f, 0.8f);
        [SerializeField] private Color markerDone = new Color(0.35f, 0.9f, 0.45f, 0.7f);
        [SerializeField] private LineRenderer tube;
        [Tooltip("Où le tuyau remonte (vers les oreilles de la soignante).")]
        [SerializeField] private Transform tubeAnchor;
        [Tooltip("Drap rabattu vers les pieds pendant le soin (torse dégagé), remonté après.")]
        [SerializeField] private SheetFold sheetFold;

        [Header("Relief de la poitrine")]
        [Tooltip("Hauteurs de la peau (grille res × res, en local) mesurées au build.")]
        [SerializeField] private float[] heights;
        [SerializeField] private int res;
        [SerializeField] private Vector3 gridOrigin;
        [SerializeField] private Vector2 gridSize;

        [Header("Réglages")]
        [SerializeField] private float radius = 0.022f;
        [Tooltip("Rayon où l'on commence à entendre le cœur.")]
        [SerializeField] private float hearRadius = 0.12f;
        [SerializeField] private float holdTime = 2f;
        [Tooltip("Tremblement de la main à stress max (mètres).")]
        [SerializeField] private float stressTremor = 0.012f;
        [SerializeField, Range(0f, 1f)] private float eerieChance = 0.35f;

        [Header("Sons")]
        [SerializeField] private AudioClip heartClip;
        [SerializeField] private AudioClip touchClip;

        private Phase phase;
        private int current;
        private float hold, beatTimer, bpm;
        private bool eerie, eerieDone;
        private Vector3 restPos;
        private Quaternion restRot;
        private Vector3 smoothed;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            restPos = chestPiece.localPosition;
            restRot = chestPiece.localRotation;
            UpdateTube();
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            chestPiece.SetLocalPositionAndRotation(restPos, restRot);
            current = 0;
            hold = 0f;
            bpm = Random.Range(62f, 84f);
            eerie = Random.value < eerieChance;
            eerieDone = false;
            phase = Phase.Pick;
            if (sheetFold != null) sheetFold.SetFolded(true);
            Step(1, points.Length + 1);
            Instruction("Cliquez sur le stéthoscope pour le prendre");
            SetHover(chestPieceCollider);
            RefreshMarkers();
            UpdateTube();
        }

        protected override void OnEnd(bool success)
        {
            StopAllCoroutines();
            if (!success) chestPiece.SetLocalPositionAndRotation(restPos, restRot);
            if (sheetFold != null) sheetFold.SetFolded(false);
            UpdateTube();
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.Pick:
                    if (Clicked && MouseOver(chestPieceCollider)) StartCoroutine(Pick());
                    break;

                case Phase.Listen:
                    Listen(dt);
                    break;
            }
            UpdateTube();
        }

        private void Listen(float dt)
        {
            // Le pavillon suit la souris sur la poitrine, avec le tremblement du stress
            Vector3 center = points[current].position;
            if (MouseOnPlane(center, transform.up, out Vector3 world))
            {
                Vector3 local = transform.InverseTransformPoint(world);
                float stress = StressManager.Current != null ? StressManager.Current.Value : 0f;
                float t = Time.time;
                local += new Vector3(Mathf.PerlinNoise(t * 3f, 0.1f) - 0.5f, 0f, Mathf.PerlinNoise(0.7f, t * 3f) - 0.5f) * (2f * stressTremor * stress);
                local.x = Mathf.Clamp(local.x, gridOrigin.x, gridOrigin.x + gridSize.x);
                local.z = Mathf.Clamp(local.z, gridOrigin.z, gridOrigin.z + gridSize.y);
                bool press = Held;
                local.y = SurfaceY(local.x, local.z) + (press ? 0.002f : 0.015f);
                smoothed = smoothed == Vector3.zero ? local : Vector3.Lerp(smoothed, local, 1f - Mathf.Exp(-18f * dt));
                chestPiece.localPosition = smoothed;
                chestPiece.localRotation = Quaternion.identity;
            }

            Vector3 here = transform.InverseTransformPoint(chestPiece.position);
            Vector3 target = transform.InverseTransformPoint(points[current].position);
            float d = new Vector2(here.x - target.x, here.z - target.z).magnitude;
            float clarity = Held ? Mathf.Clamp01(1f - (d - radius) / (hearRadius - radius)) : 0f;
            if (Held && M.leftButton.wasPressedThisFrame) Play(touchClip, 0.25f, 1.4f);

            // Battements : de plus en plus nets en approchant du foyer
            bool silent = eerie && !eerieDone && current == points.Length - 1 && hold > holdTime * 0.45f;
            beatTimer -= dt;
            if (beatTimer <= 0f)
            {
                beatTimer = 60f / bpm;
                if (clarity > 0.02f && !silent) Play(heartClip, Mathf.Lerp(0.05f, 1f, clarity * clarity), Mathf.Lerp(0.7f, 1f, clarity), 0.01f);
            }

            bool onPoint = Held && d <= radius;
            if (silent && onPoint) { StartCoroutine(Eerie()); return; }
            hold = onPoint ? hold + dt : Mathf.Max(0f, hold - dt * 1.5f);
            Progress(hold / holdTime);
            Instruction(!Held ? $"Posez le stéthoscope (clic maintenu) sur le foyer {current + 1} / {points.Length}"
                : onPoint ? "Ne bougez plus... écoutez"
                : clarity > 0.5f ? "Presque... plus près du foyer"
                : "Cherchez le foyer en écoutant");

            if (hold >= holdTime)
            {
                hold = 0f;
                current++;
                Play(touchClip, 0.6f, 1.1f);
                RefreshMarkers();
                if (current >= points.Length)
                {
                    phase = Phase.Busy;
                    StartCoroutine(Finish());
                }
                else Step(current + 1, points.Length + 1);
            }
        }

        private IEnumerator Pick()
        {
            phase = Phase.Busy;
            SetHover();
            Vector3 p = points[0].position + transform.up * 0.015f;
            yield return Fly(chestPiece, p, transform.rotation, 0.4f, 0.06f);
            smoothed = transform.InverseTransformPoint(p);
            phase = Phase.Listen;
            Step(2, points.Length + 1);
        }

        // Le cœur se tait sous le pavillon... puis repart, trop fort
        private IEnumerator Eerie()
        {
            phase = Phase.Busy;
            eerieDone = true;
            LockExit(true);
            Instruction("...");
            Progress(0f);
            yield return new WaitForSeconds(2.6f);
            for (int i = 0; i < 3; i++)
            {
                Play(heartClip, 1f, 0.75f, 0f);
                yield return new WaitForSeconds(0.28f);
            }
            StressManager.SpikeStress(0.14f);
            LockExit(false);
            phase = Phase.Listen;
        }

        private IEnumerator Finish()
        {
            Instruction("Rythme régulier.");
            yield return Fly(chestPiece, transform.TransformPoint(restPos), transform.rotation * restRot, 0.45f, 0.06f);
            Complete();
        }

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

        private void RefreshMarkers()
        {
            if (markers == null) return;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] == null) continue;
                markers[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", i < current ? markerDone : i == current ? markerActive : markerIdle);
                markers[i].SetPropertyBlock(block);
            }
        }

        protected override bool CanGlow(Renderer r) => markers == null || System.Array.IndexOf(markers, r) < 0;

        private void UpdateTube()
        {
            if (tube == null || tubeAnchor == null) return;
            // Tuyau souple : courbe de Bézier qui pend entre le pavillon et l'ancrage
            Vector3 a = chestPiece.position + chestPiece.up * 0.012f, c = tubeAnchor.position;
            Vector3 b = (a + c) * 0.5f + Vector3.down * 0.12f;
            int n = tube.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                tube.SetPosition(i, (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c);
            }
        }
    }
}
