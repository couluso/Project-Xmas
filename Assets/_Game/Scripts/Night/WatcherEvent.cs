using System.Collections;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Vehicles;
using Mowtow.World;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Une silhouette humaine au bord de la route, qui regarde passer la moto. Quand la moto arrive devant elle,
    /// le temps ralentit, la caméra est happée vers elle et des violons stridents éclatent ; dès qu'elle s'enfuit
    /// dans les arbres, le temps reprend son cours et le regard se relâche. La joueuse garde la moto en main.
    /// Se joue une fois, seulement en allant vers la clinique.
    /// </summary>
    public class WatcherEvent : HorrorEvent
    {
        [Header("Silhouette")]
        [SerializeField] private Transform figure;
        [SerializeField] private Transform head;
        [Tooltip("Point que la caméra regarde (visage).")]
        [SerializeField] private Transform lookPoint;
        [SerializeField] private Transform[] legs;
        [SerializeField] private Transform[] arms;
        [Tooltip("Chemin de fuite, du bord de route vers les arbres.")]
        [SerializeField] private Transform[] fleePath;
        [SerializeField] private float fleeSpeed = 11f;
        [SerializeField] private float stride = 1.8f;

        [Header("Moto")]
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private RoadPath road;
        [Tooltip("Distance (devant la moto, le long de la route) à laquelle elle est remarquée.")]
        [SerializeField] private float noticeDistance = 9f;

        [Header("Ralenti")]
        [Tooltip("Vitesse du temps pendant le regard (1 = normal).")]
        [SerializeField, Range(0.05f, 1f)] private float slowMotion = 0.15f;
        [Tooltip("Temps réel (s) pour entrer dans le ralenti.")]
        [SerializeField] private float slowIn = 0.12f;
        [Tooltip("Temps réel (s) passé à la fixer avant qu'elle ne s'enfuie.")]
        [SerializeField] private float stareTime = 0.3f;
        [Tooltip("Temps réel (s) pour revenir au temps normal une fois qu'elle s'enfuit.")]
        [SerializeField] private float slowOut = 0.35f;
        [Tooltip("Temps réel (s) pour relâcher le regard.")]
        [SerializeField] private float releaseTime = 0.5f;
        [Tooltip("Temps réel (s) où le regard la suit encore quand elle détale.")]
        [SerializeField] private float followTime = 0.1f;

        [Header("Impact")]
        [SerializeField, Range(0f, 1f)] private float stressAmount = 0.22f;
        [SerializeField] private AudioClip screech;
        [SerializeField, Range(0f, 1f)] private float screechVolume = 0.9f;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] steps;

        private BikeCamera bikeCam;
        private bool slowed;
        // Pose de repos des os (le modèle est un vrai squelette : on tourne autour de la pose, pas à la place)
        private Quaternion headRest;
        private Quaternion[] legRest, armRest;
        private Vector3[] legAxis, armAxis;

        private void Awake()
        {
            if (head != null) headRest = head.localRotation;
            Cache(legs, out legRest, out legAxis);
            Cache(arms, out armRest, out armAxis);
        }

        private void Cache(Transform[] bones, out Quaternion[] rest, out Vector3[] axis)
        {
            int n = bones != null ? bones.Length : 0;
            rest = new Quaternion[n];
            axis = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (bones[i] == null) continue;
                rest[i] = bones[i].localRotation;
                // Axe de balancier : la droite de la silhouette, exprimée dans le repère de l'os
                axis[i] = Quaternion.Inverse(bones[i].rotation) * figure.right;
            }
        }

        protected override IEnumerator Perform()
        {
            if (figure == null || bike == null) yield break;
            figure.gameObject.SetActive(true);

            // 1. Elle attend au bord de la route, la tête suit la moto
            while (!Noticed())
            {
                TrackHead(1f);
                yield return null;
            }

            // 2. Remarquée : le temps ralentit, le regard est happé, violons stridents
            bikeCam = bike.GetComponentInChildren<BikeCamera>(true);
            StressManager.AddStress(stressAmount);
            if (screech != null) PlayStinger(screech, screechVolume);
            CameraShaker.ShakeAll(0.3f);
            if (bikeCam != null) bikeCam.ForcedTarget = lookPoint != null ? lookPoint : head;
            slowed = true;
            for (float t = 0f; t < stareTime; t += Time.unscaledDeltaTime)
            {
                SetScale(Mathf.Lerp(1f, slowMotion, Mathf.SmoothStep(0f, 1f, t / slowIn)));
                SetWeight(Mathf.SmoothStep(0f, 1f, t / 0.25f));
                TrackHead(1f);
                yield return null;
            }

            // 3. Elle s'enfuit : le temps reprend, le regard la suit un instant puis se relâche
            yield return Flee();

            Restore();
            figure.gameObject.SetActive(false);
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (slowed) { SetScale(1f); slowed = false; }
            if (bikeCam != null) { bikeCam.ForcedWeight = 0f; bikeCam.ForcedTarget = null; }
        }

        private static void SetScale(float scale)
        {
            if (Time.timeScale == 0f) return; // téléphone sorti : il rendra lui-même la main
            Time.timeScale = scale;
            Time.fixedDeltaTime = 0.02f * scale;
        }

        private bool Noticed()
        {
            if (!bike.Mounted || road == null) return false;
            road.GetClosest(bike.transform.position, out _, out Vector3 roadFwd);
            if (Vector3.Dot(bike.transform.forward, roadFwd) < 0.3f) return false; // trajet retour : rien
            float ahead = Ahead();
            return ahead > -1f && ahead < noticeDistance;
        }

        /// <summary>Distance de la silhouette devant la moto (négative si dépassée).</summary>
        private float Ahead()
        {
            Vector3 to = figure.position - bike.transform.position;
            Vector3 fwd = Vector3.ProjectOnPlane(bike.transform.forward, Vector3.up).normalized;
            return Vector3.Dot(Vector3.ProjectOnPlane(to, Vector3.up), fwd);
        }

        private void SetWeight(float w)
        {
            if (bikeCam != null) bikeCam.ForcedWeight = w;
        }

        private void TrackHead(float weight)
        {
            var cam = Camera.main;
            if (head == null || cam == null) return;
            Vector3 to = cam.transform.position - head.position;
            if (to.sqrMagnitude > 90f * 90f) return;
            // Rotation qui amène l'avant du corps vers la caméra, appliquée à la tête au repos
            Quaternion turn = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(figure.forward, Vector3.up));
            // La tête ne tourne pas au-delà de ce qu'un cou permet
            float angle = Quaternion.Angle(Quaternion.identity, turn);
            if (angle > 80f) turn = Quaternion.Slerp(Quaternion.identity, turn, 80f / angle);
            Quaternion rest = head.parent.rotation * headRest;
            head.rotation = Quaternion.Slerp(head.rotation, Quaternion.Slerp(rest, turn * rest, weight), 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        }

        private IEnumerator Flee()
        {
            float phase = 0f, nextStep = 0f, speed = 0f, real = 0f;
            Vector3 from = figure.position;
            var path = fleePath ?? new Transform[0];
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 to = path[i].position;
                Vector3 dir = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
                while (Vector3.Distance(Flat(figure.position), Flat(to)) > 0.2f)
                {
                    float dt = Time.deltaTime;
                    real += Time.unscaledDeltaTime;
                    Release(real);
                    speed = Mathf.MoveTowards(speed, fleeSpeed, 40f * dt); // elle détale d'un coup
                    figure.position = Vector3.MoveTowards(figure.position, to, speed * dt);
                    figure.rotation = Quaternion.Slerp(figure.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-14f * dt));
                    if (head != null) head.localRotation = Quaternion.Slerp(head.localRotation, headRest, 1f - Mathf.Exp(-8f * dt));
                    phase += speed * dt / stride * Mathf.PI * 2f;
                    Swing(phase);
                    if (source != null && steps != null && steps.Length > 0 && phase >= nextStep)
                    {
                        nextStep = phase + Mathf.PI;
                        source.pitch = Random.Range(0.9f, 1.1f);
                        source.PlayOneShot(steps[Random.Range(0, steps.Length)], 1f);
                    }
                    yield return null;
                }
                from = to;
            }
            // Si elle a disparu avant la fin du relâchement, on le termine
            while (real < Mathf.Max(slowOut, followTime + releaseTime))
            {
                real += Time.unscaledDeltaTime;
                Release(real);
                yield return null;
            }
        }

        /// <summary>Retour au temps normal et relâchement du regard, en temps réel depuis le début de la fuite.</summary>
        private void Release(float real)
        {
            if (slowed) SetScale(Mathf.Lerp(slowMotion, 1f, Mathf.SmoothStep(0f, 1f, real / slowOut)));
            SetWeight(real < followTime ? 1f : Mathf.Clamp01(1f - (real - followTime) / releaseTime));
        }

        private void Swing(float phase)
        {
            for (int i = 0; i < legs.Length; i++)
                if (legs[i] != null) legs[i].localRotation = legRest[i] * Quaternion.AngleAxis(Mathf.Sin(phase + i * Mathf.PI) * 40f, legAxis[i]);
            for (int i = 0; i < arms.Length; i++)
                if (arms[i] != null) arms[i].localRotation = armRest[i] * Quaternion.AngleAxis(Mathf.Sin(phase + (i + 1) * Mathf.PI) * 45f, armAxis[i]);
            figure.GetChild(0).localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.06f);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
