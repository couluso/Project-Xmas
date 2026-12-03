using System.Collections;
using Mowtow.Horror;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Quelque chose traverse (le cerf dans le phare) : l'objet apparaît, suit les points de passage en trottant,
    /// puis disparaît. Les pattes balancent au rythme de la course.
    /// </summary>
    public class CrossingEvent : HorrorEvent
    {
        [SerializeField] private Transform subject;
        [SerializeField] private Transform[] path;
        [SerializeField] private float speed = 6f;
        [Tooltip("Pause au milieu du trajet (le cerf s'arrête et regarde).")]
        [SerializeField] private float pauseAt = 0.5f;
        [SerializeField] private float pauseTime = 1.2f;
        [Tooltip("Tête qui se tourne vers la caméra pendant la pause.")]
        [SerializeField] private Transform head;

        [Header("Pattes")]
        [SerializeField] private Transform[] legs;
        [SerializeField] private float stride = 2.2f;
        [SerializeField] private float swing = 28f;
        [SerializeField] private float bob = 0.05f;

        [Header("Son")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] steps;

        private void Awake()
        {
            if (subject != null) subject.gameObject.SetActive(false);
        }

        protected override IEnumerator Perform()
        {
            if (subject == null || path == null || path.Length < 2) yield break;
            subject.gameObject.SetActive(true);

            float total = 0f;
            for (int i = 1; i < path.Length; i++) total += Vector3.Distance(path[i - 1].position, path[i].position);
            bool paused = pauseTime <= 0f;
            float d = 0f, phase = 0f, nextStep = 0f;
            Quaternion headRest = head != null ? head.localRotation : Quaternion.identity;

            while (d < total)
            {
                if (!paused && d >= total * pauseAt)
                {
                    paused = true;
                    yield return LookAtCamera(headRest);
                }
                d += speed * Time.deltaTime;
                phase += speed * Time.deltaTime / stride * Mathf.PI * 2f;
                Place(Mathf.Min(d, total), phase);
                if (source != null && steps != null && steps.Length > 0 && phase >= nextStep)
                {
                    nextStep = phase + Mathf.PI;
                    source.PlayOneShot(steps[Random.Range(0, steps.Length)], 0.6f);
                }
                yield return null;
            }
            subject.gameObject.SetActive(false);
        }

        private IEnumerator LookAtCamera(Quaternion rest)
        {
            var cam = Camera.main;
            for (int i = 0; i < legs.Length; i++) if (legs[i] != null) legs[i].localRotation = Quaternion.identity;
            if (head == null || cam == null) { yield return new WaitForSeconds(pauseTime); yield break; }
            for (float t = 0f; t < pauseTime; t += Time.deltaTime)
            {
                Vector3 to = cam.transform.position - head.position;
                Quaternion look = Quaternion.LookRotation(to, Vector3.up);
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, pauseTime - t) / 0.35f);
                head.rotation = Quaternion.Slerp(head.parent.rotation * rest, look, w * 0.8f);
                yield return null;
            }
            head.localRotation = rest;
        }

        private void Place(float d, float phase)
        {
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 a = path[i - 1].position, b = path[i].position;
                float len = Vector3.Distance(a, b);
                if (d > len && i < path.Length - 1) { d -= len; continue; }
                Vector3 dir = (b - a).normalized;
                subject.SetPositionAndRotation(a + dir * Mathf.Min(d, len) + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * bob),
                    Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)));
                break;
            }
            for (int i = 0; i < legs.Length; i++)
                if (legs[i] != null) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase + (i % 2 == 0 ? 0f : Mathf.PI) + (i < 2 ? 0f : 0.6f)) * swing, 0f, 0f);
        }
    }
}
