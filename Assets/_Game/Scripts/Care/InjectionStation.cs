using System.Collections;
using Mowtow.Feel;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Injection : prendre la seringue, viser la veine au pli du coude (zoom), piquer (léger ralenti),
    /// puis maintenir le clic pour pousser le piston. À côté de la veine = hématome et on recommence.
    /// La seringue a son pivot à la pointe de l'aiguille et regarde vers +Z.
    /// </summary>
    public class InjectionStation : CareStation
    {
        private enum Phase { Pick, Aim, Push, Done }

        [Header("Objets")]
        [SerializeField] private Transform syringe;
        [SerializeField] private Collider syringeCollider;
        [SerializeField] private Transform plunger;
        [SerializeField] private Vector3 plungerPushed;
        [SerializeField] private Transform liquid;
        [SerializeField] private GameObject flashback;
        [SerializeField] private Collider armCollider;
        [SerializeField] private Transform veinStart;
        [SerializeField] private Transform veinEnd;
        [SerializeField] private float veinTolerance = 0.02f;
        [SerializeField] private Transform bruise;
        [SerializeField] private GameObject cotton;

        [Header("Réglages")]
        [SerializeField] private float insertAngle = 25f;
        [SerializeField] private float pushTime = 2.4f;
        [SerializeField] private float aimZoom = -16f;

        [Header("Sons")]
        [SerializeField] private AudioClip insertClip;
        [SerializeField] private AudioClip plungerClip;

        private Phase phase;
        private float push;
        private Vector3 restPos, plungerRest, liquidScale;
        private Quaternion restRot;
        private Vector3 insertDir;
        private bool wasHeld;

        private void Awake()
        {
            restPos = syringe.localPosition;
            restRot = syringe.localRotation;
            plungerRest = plunger.localPosition;
            liquidScale = liquid.localScale;
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            syringe.localPosition = restPos;
            syringe.localRotation = restRot;
            plunger.localPosition = plungerRest;
            liquid.localScale = liquidScale;
            if (flashback != null) flashback.SetActive(false);
            if (cotton != null) cotton.SetActive(false);
            if (bruise != null) bruise.gameObject.SetActive(false);
            syringeCollider.enabled = true;
            push = 0f;
            phase = Phase.Pick;
            Step(1, 3);
            Instruction("Prenez la seringue");
            SetHover(syringeCollider);
        }

        protected override void OnEnd(bool success)
        {
            Time.timeScale = 1f;
            if (!success)
            {
                StopAllCoroutines();
                syringe.localPosition = restPos;
                syringe.localRotation = restRot;
            }
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.Pick:
                    if (Clicked && MouseOver(syringeCollider))
                    {
                        phase = Phase.Aim;
                        Step(2, 3);
                        syringeCollider.enabled = false; // sinon la seringue masque le bras au rayon souris
                        Play(plungerClip, 0.4f, 1.4f);
                        Instruction("Visez la veine au pli du coude, puis cliquez pour piquer");
                        SetHover(armCollider);
                    }
                    break;

                case Phase.Aim:
                    Aim(dt);
                    break;

                case Phase.Push:
                    bool held = Held;
                    if (held && !wasHeld) Play(plungerClip, 0.8f);
                    wasHeld = held;
                    if (held)
                    {
                        push = Mathf.Min(1f, push + dt / pushTime);
                        CameraShaker.ShakeAll(0.004f);
                    }
                    plunger.localPosition = Vector3.Lerp(plungerRest, plungerPushed, push);
                    liquid.localScale = new Vector3(liquidScale.x, liquidScale.y, Mathf.Lerp(liquidScale.z, liquidScale.z * 0.04f, push));
                    Progress(push);
                    if (push >= 1f) StartCoroutine(Withdraw());
                    break;
            }
        }

        private void Aim(float dt)
        {
            Vector3 along = (veinEnd.position - veinStart.position).normalized;
            if (MouseOver(armCollider, out RaycastHit hit))
            {
                Vector3 n = hit.normal;
                Vector3 a = Vector3.ProjectOnPlane(along, n).normalized;
                insertDir = (a * Mathf.Cos(insertAngle * Mathf.Deg2Rad) - n * Mathf.Sin(insertAngle * Mathf.Deg2Rad)).normalized;
                Vector3 pos = hit.point + n * 0.004f;
                float k = 1f - Mathf.Exp(-20f * dt);
                syringe.SetPositionAndRotation(Vector3.Lerp(syringe.position, pos, k), Quaternion.Slerp(syringe.rotation, Quaternion.LookRotation(insertDir, n), k));
                if (Fov != null) Fov.ExternalOffset = Mathf.Lerp(Fov.ExternalOffset, aimZoom, k * 0.3f);
                bool onVein = DistanceToVein(hit.point) <= veinTolerance;
                if (hud != null) hud.SetCursorAccent(onVein ? new Color(0.55f, 0.95f, 0.6f) : (Color?)null);

                if (Clicked)
                {
                    if (DistanceToVein(hit.point) <= veinTolerance) StartCoroutine(Insert());
                    else
                    {
                        if (bruise != null)
                        {
                            bruise.gameObject.SetActive(true);
                            bruise.SetPositionAndRotation(hit.point + n * 0.002f, Quaternion.LookRotation(n) * Quaternion.Euler(90f, 0f, 0f));
                        }
                        Play(insertClip, 0.6f, 0.7f);
                        Fail("Raté... à côté de la veine.");
                    }
                }
            }
            else if (MouseOnPlane(armCollider.bounds.center + Vector3.up * 0.08f, Vector3.up, out Vector3 p))
            {
                float k = 1f - Mathf.Exp(-14f * dt);
                syringe.SetPositionAndRotation(Vector3.Lerp(syringe.position, p, k),
                    Quaternion.Slerp(syringe.rotation, Quaternion.LookRotation(along, Vector3.up), k));
                if (Fov != null) Fov.ExternalOffset = Mathf.Lerp(Fov.ExternalOffset, 0f, k * 0.3f);
                if (hud != null) hud.SetCursorAccent(null);
            }
        }

        private float DistanceToVein(Vector3 p)
        {
            Vector3 a = veinStart.position, b = veinEnd.position;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        private IEnumerator Insert()
        {
            phase = Phase.Done;
            LockExit(true);
            SetHover();
            Play(insertClip, 1f);
            if (Fov != null) Fov.Punch(-10f);
            CameraShaker.ShakeAll(0.06f);
            Time.timeScale = 0.3f;
            Vector3 p0 = syringe.position;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                syringe.position = p0 + insertDir * (0.014f * Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            Time.timeScale = 1f;
            if (flashback != null) flashback.SetActive(true);
            phase = Phase.Push;
            wasHeld = false;
            Step(3, 3);
            if (hud != null) hud.SetCursorAccent(null);
            Instruction("Maintenez le clic pour pousser le piston, doucement");
        }

        private IEnumerator Withdraw()
        {
            phase = Phase.Done;
            Vector3 p0 = syringe.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
            {
                syringe.position = p0 - insertDir * (0.03f * t);
                yield return null;
            }
            if (cotton != null)
            {
                cotton.SetActive(true);
                cotton.transform.position = p0 - insertDir * 0.012f + Vector3.up * 0.01f;
            }
            if (Fov != null) Fov.ExternalOffset = 0f;
            LockExit(false);
            Complete();
            yield return Fly(syringe, syringe.parent.TransformPoint(restPos), syringe.parent.rotation * restRot, 0.5f, 0.1f);
        }
    }
}
