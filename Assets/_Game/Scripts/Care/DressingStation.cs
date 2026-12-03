using System.Collections;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Pansement : frotter la plaie avec la compresse antiseptique (mousse), poser le pansement, puis le lisser
    /// en glissant la souris dessus pour aplatir chaque pli.
    /// </summary>
    public class DressingStation : CareStation
    {
        private enum Phase { PickSwab, Rub, PickBandage, Smooth, Done }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Plaie")]
        [SerializeField] private Collider woundCollider;
        [SerializeField] private Renderer woundRenderer;
        [SerializeField] private Color dirtyColor = new Color(0.28f, 0.1f, 0.06f);
        [SerializeField] private Color cleanColor = new Color(0.72f, 0.24f, 0.22f);
        [SerializeField] private float rubAmount = 2600f;

        [Header("Compresse")]
        [SerializeField] private Transform swab;
        [SerializeField] private Collider swabCollider;
        [SerializeField] private ParticleSystem foam;
        [SerializeField] private AudioSource rubLoop;

        [Header("Pansement")]
        [SerializeField] private Transform bandage;
        [SerializeField] private Collider bandageCollider;
        [SerializeField] private Transform bandageTarget;
        [SerializeField] private Transform[] creases;
        [SerializeField] private float creaseAngle = 28f;

        [Header("Sons")]
        [SerializeField] private AudioClip ripClip;
        [SerializeField] private AudioClip pressClip;

        private Phase phase;
        private float clean;
        private MaterialPropertyBlock block;
        private Vector3 swabPos, bandagePos;
        private Quaternion swabRot, bandageRot;
        private bool[] flat;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            swabPos = swab.localPosition; swabRot = swab.localRotation;
            bandagePos = bandage.localPosition; bandageRot = bandage.localRotation;
            flat = new bool[creases.Length];
        }

        protected override void OnBegin()
        {
            StopAllCoroutines();
            swab.localPosition = swabPos; swab.localRotation = swabRot;
            bandage.localPosition = bandagePos; bandage.localRotation = bandageRot;
            swabCollider.enabled = true;
            bandageCollider.enabled = true;
            woundCollider.enabled = true;
            clean = 0f;
            SetWoundColor();
            for (int i = 0; i < creases.Length; i++)
            {
                flat[i] = false;
                creases[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * creaseAngle * Random.Range(0.7f, 1.1f));
            }
            phase = Phase.PickSwab;
            Step(1, 4);
            Instruction("Prenez la compresse antiseptique");
            SetHover(swabCollider);
        }

        protected override void OnEnd(bool success)
        {
            if (rubLoop != null) rubLoop.volume = 0f;
            if (foam != null) foam.Stop();
            if (!success) StopAllCoroutines();
        }

        protected override void Tick(float dt)
        {
            switch (phase)
            {
                case Phase.PickSwab:
                    if (Clicked && MouseOver(swabCollider))
                    {
                        swabCollider.enabled = false;
                        phase = Phase.Rub;
                        Step(2, 4);
                        Instruction("Frottez la plaie : maintenez le clic et bougez");
                        SetHover(woundCollider);
                    }
                    break;

                case Phase.Rub:
                    Rub(dt);
                    break;

                case Phase.PickBandage:
                    if (Clicked && MouseOver(bandageCollider)) StartCoroutine(PlaceBandage());
                    break;

                case Phase.Smooth:
                    SmoothBandage(dt);
                    break;
            }
        }

        private void Rub(float dt)
        {
            bool onWound = false;
            if (MouseRay(out RaycastHit hit))
            {
                onWound = hit.collider == woundCollider;
                float k = 1f - Mathf.Exp(-25f * dt);
                Quaternion rot = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Time.time * 40f);
                swab.SetPositionAndRotation(Vector3.Lerp(swab.position, hit.point + hit.normal * (Held ? 0.004f : 0.02f), k), Quaternion.Slerp(swab.rotation, rot, k));
            }

            float speed = MouseDelta.magnitude;
            bool rubbing = Held && onWound && speed > 0.5f;
            if (rubbing) clean = Mathf.Min(1f, clean + speed / rubAmount);
            SetWoundColor();
            Progress(clean);

            if (foam != null)
            {
                foam.transform.position = swab.position;
                var em = foam.emission;
                em.rateOverTime = rubbing ? Mathf.Min(80f, speed * 3f) : 0f;
                if (!foam.isPlaying) foam.Play();
            }
            if (rubLoop != null)
                rubLoop.volume = Mathf.Lerp(rubLoop.volume, rubbing ? Mathf.Clamp01(speed / 25f) * 0.7f : 0f, 1f - Mathf.Exp(-15f * dt));

            if (clean >= 1f)
            {
                if (rubLoop != null) rubLoop.volume = 0f;
                StartCoroutine(Fly(swab, swab.parent.TransformPoint(swabPos), swab.parent.rotation * swabRot, 0.4f, 0.08f));
                phase = Phase.PickBandage;
                Step(3, 4);
                Progress(-1f);
                Instruction("Propre. Prenez le pansement");
                SetHover(bandageCollider);
            }
        }

        private IEnumerator PlaceBandage()
        {
            phase = Phase.Done;
            SetHover();
            Play(ripClip, 0.9f);
            woundCollider.enabled = false; // sinon la plaie capte le rayon à la place du pansement
            yield return Fly(bandage, bandageTarget.position, bandageTarget.rotation, 0.4f, 0.06f);
            Play(pressClip, 0.6f);
            phase = Phase.Smooth;
            Step(4, 4);
            Instruction("Lissez le pansement : maintenez et glissez dessus");
            SetHover(bandageCollider);
        }

        private void SmoothBandage(float dt)
        {
            int done = 0;
            RaycastHit hit = default;
            bool pressing = Held && MouseOver(bandageCollider, out hit);
            for (int i = 0; i < creases.Length; i++)
            {
                if (!flat[i] && pressing)
                {
                    float d = Mathf.Abs(bandage.InverseTransformPoint(hit.point).x - creases[i].localPosition.x);
                    if (d < 0.022f)
                    {
                        creases[i].localRotation = Quaternion.RotateTowards(creases[i].localRotation, Quaternion.identity, 260f * dt);
                        if (Quaternion.Angle(creases[i].localRotation, Quaternion.identity) < 1f)
                        {
                            creases[i].localRotation = Quaternion.identity;
                            flat[i] = true;
                            Play(pressClip, 0.7f, 0.9f + i * 0.06f);
                        }
                    }
                }
                if (flat[i]) done++;
            }
            Progress(done / (float)creases.Length);
            if (done == creases.Length)
            {
                phase = Phase.Done;
                Complete();
            }
        }

        protected override bool CanGlow(Renderer r) => r != woundRenderer;

        private void SetWoundColor()
        {
            if (woundRenderer == null) return;
            woundRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(dirtyColor, cleanColor, clean));
            woundRenderer.SetPropertyBlock(block);
        }
    }
}
