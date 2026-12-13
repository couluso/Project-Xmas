using System.Collections;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Player;
using Mowtow.Vehicles;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Nuit 5, en sortant de la clinique : la patiente est là, à gauche, en sang. Regard forcé, puis « PARS ! » :
    /// elle court vers la joueuse. Monter sur la moto la sème ; si elle la rattrape, c'est la mort.
    /// </summary>
    public class ChaseEvent : HorrorEvent
    {
        [Header("Elle")]
        [Tooltip("Patiente debout, en sang (pivot aux pieds, face +Z).")]
        [SerializeField] private Transform figure;
        [SerializeField] private Transform figureFace;
        [SerializeField] private Transform spawn;
        [SerializeField] private Transform[] legs;
        [SerializeField] private Transform[] arms;
        [Tooltip("Un peu moins vite que la joueuse qui sprinte (4,4 m/s).")]
        [SerializeField] private float runSpeed = 3.9f;
        [SerializeField] private float stride = 1.5f;
        [SerializeField] private float catchDistance = 1.1f;

        [Header("Fuite")]
        [SerializeField] private MotorcycleRider rider;
        [SerializeField] private string objective = "PARS !";
        [SerializeField] private string afterObjective = "Rentrer à la maison";

        [Header("Sons")]
        [SerializeField] private AudioSource steps;
        [SerializeField] private AudioClip[] stepClips;
        [SerializeField] private AudioSource chaseLoop;
        [SerializeField] private AudioClip violinClip;

        private Quaternion[] legRest, armRest;
        private Vector3[] legAxis, armAxis;

        private void Awake()
        {
            if (figure != null) figure.gameObject.SetActive(false);
        }

        protected override IEnumerator Perform()
        {
            var player = FindAnyObjectByType<FirstPersonController>();
            if (figure == null || player == null) yield break;
            figure.SetPositionAndRotation(spawn.position, Quaternion.LookRotation(Flat(player.transform.position - spawn.position)));
            figure.gameObject.SetActive(true);
            Cache();

            if (violinClip != null) PlayStinger(violinClip, 0.8f);
            StressManager.SpikeStress(0.35f);
            if (GazeLock.Current != null) yield return GazeLock.Current.Hold(figureFace != null ? figureFace : figure, 0.3f, 0.9f, 0.2f);
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set(objective);
            if (chaseLoop != null) { chaseLoop.volume = 0f; chaseLoop.Play(); }

            float speed = 0f, phase = 0f, nextStep = 0f;
            while (true)
            {
                if (rider != null && rider.IsMounted) break;
                Vector3 to = Flat(player.transform.position - figure.position);
                if (to.magnitude < catchDistance)
                {
                    if (chaseLoop != null) chaseLoop.Stop();
                    Screamer.Play("Elle t'a rattrapée.");
                    yield break;
                }
                speed = Mathf.MoveTowards(speed, runSpeed, runSpeed * 1.6f * Time.deltaTime);
                figure.position += to.normalized * (speed * Time.deltaTime);
                figure.rotation = Quaternion.Slerp(figure.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-10f * Time.deltaTime));
                phase += speed * Time.deltaTime / stride * Mathf.PI * 2f;
                Swing(phase);
                if (steps != null && stepClips != null && stepClips.Length > 0 && phase >= nextStep)
                {
                    nextStep = phase + Mathf.PI;
                    steps.pitch = Random.Range(0.85f, 1.05f);
                    steps.PlayOneShot(stepClips[Random.Range(0, stepClips.Length)], 1f);
                }
                if (chaseLoop != null) chaseLoop.volume = Mathf.MoveTowards(chaseLoop.volume, Mathf.InverseLerp(25f, 3f, to.magnitude) * 0.9f + 0.1f, Time.deltaTime);
                StressManager.AddStress(0.15f * Time.deltaTime);
                yield return null;
            }

            // Sur la moto : elle s'arrête net et reste là, à regarder partir
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set(afterObjective);
            Swing(0f);
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                if (chaseLoop != null) chaseLoop.volume = Mathf.MoveTowards(chaseLoop.volume, 0f, Time.deltaTime * 0.4f);
                yield return null;
            }
            if (chaseLoop != null) chaseLoop.Stop();
            yield return new WaitForSeconds(4f);
            figure.gameObject.SetActive(false);
        }

        private void Cache()
        {
            legRest = new Quaternion[legs.Length]; legAxis = new Vector3[legs.Length];
            armRest = new Quaternion[arms.Length]; armAxis = new Vector3[arms.Length];
            for (int i = 0; i < legs.Length; i++) { legRest[i] = legs[i].localRotation; legAxis[i] = Quaternion.Inverse(legs[i].rotation) * figure.right; }
            for (int i = 0; i < arms.Length; i++) { armRest[i] = arms[i].localRotation; armAxis[i] = Quaternion.Inverse(arms[i].rotation) * figure.right; }
        }

        private void Swing(float phase)
        {
            for (int i = 0; i < legs.Length; i++) legs[i].localRotation = legRest[i] * Quaternion.AngleAxis(Mathf.Sin(phase + i * Mathf.PI) * 38f, legAxis[i]);
            for (int i = 0; i < arms.Length; i++) arms[i].localRotation = armRest[i] * Quaternion.AngleAxis(Mathf.Sin(phase + (i + 1) * Mathf.PI) * 30f, armAxis[i]);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
