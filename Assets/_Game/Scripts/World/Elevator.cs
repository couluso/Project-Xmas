using System;
using System.Collections;
using Mowtow.Feel;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Ascenseur à deux niveaux. Chaque étage a sa propre cabine (identique) : pendant le trajet portes fermées,
    /// la joueuse passe d'une cabine à l'autre sans s'en apercevoir. Boutons : <see cref="ElevatorButton"/>.
    /// </summary>
    public class Elevator : MonoBehaviour
    {
        [Serializable]
        public class Stop
        {
            public string label = "RDC";
            [Tooltip("Repère de la cabine à cet étage (centre du sol).")]
            public Transform cabin;
            public Transform doorLeft, doorRight;
            [Tooltip("Lumière de la cabine (vacille pendant le trajet).")]
            public Light cabinLight;
        }

        [SerializeField] private Stop[] stops;
        [SerializeField] private float doorTravel = 0.52f;
        [SerializeField] private float doorTime = 1.1f;
        [SerializeField] private float rideTime = 4.5f;
        [Tooltip("Demi-taille de la cabine (pour savoir qui est dedans).")]
        [SerializeField] private Vector3 cabinHalfSize = new Vector3(1f, 1.3f, 1.1f);

        [Header("Sons")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioSource hum;
        [SerializeField] private AudioClip dingClip;
        [SerializeField] private AudioClip doorsClip;

        public bool Busy { get; private set; }

        private float[] open;
        private float[] openTarget;
        private Vector3[] leftHome, rightHome;

        private void Awake()
        {
            open = new float[stops.Length];
            openTarget = new float[stops.Length];
            leftHome = new Vector3[stops.Length];
            rightHome = new Vector3[stops.Length];
            for (int i = 0; i < stops.Length; i++)
            {
                leftHome[i] = stops[i].doorLeft.localPosition;
                rightHome[i] = stops[i].doorRight.localPosition;
            }
        }

        private void Update()
        {
            for (int i = 0; i < stops.Length; i++)
            {
                open[i] = Mathf.MoveTowards(open[i], openTarget[i], Time.deltaTime / doorTime);
                float e = Mathf.SmoothStep(0f, 1f, open[i]);
                stops[i].doorLeft.localPosition = leftHome[i] + Vector3.left * (doorTravel * e);
                stops[i].doorRight.localPosition = rightHome[i] + Vector3.right * (doorTravel * e);
            }
        }

        public bool IsOpen(int stop) => openTarget[stop] > 0.5f;

        /// <summary>Bouton d'appel du palier : la cabine est là, les portes s'ouvrent.</summary>
        public void Call(int stop)
        {
            if (Busy || IsOpen(stop)) return;
            StartCoroutine(OpenAt(stop, 0.6f));
        }

        /// <summary>Bouton de la cabine : direction l'autre étage.</summary>
        public void Ride(int from, PlayerInteractor who)
        {
            if (Busy) return;
            StartCoroutine(RideRoutine(from, (from + 1) % stops.Length, who));
        }

        private IEnumerator OpenAt(int stop, float wait)
        {
            Busy = true;
            yield return new WaitForSeconds(wait);
            PlayAt(stops[stop], dingClip, 0.8f);
            yield return new WaitForSeconds(0.25f);
            PlayAt(stops[stop], doorsClip, 0.7f);
            openTarget[stop] = 1f;
            yield return new WaitForSeconds(doorTime);
            Busy = false;
        }

        private IEnumerator RideRoutine(int from, int to, PlayerInteractor who)
        {
            Busy = true;
            PlayAt(stops[from], doorsClip, 0.7f);
            openTarget[from] = 0f;
            yield return new WaitForSeconds(doorTime + 0.2f);

            if (hum != null) { hum.transform.position = stops[from].cabin.position + Vector3.up; hum.Play(); }
            CameraShaker.ShakeAll(0.06f);
            float t = 0f;
            Light l = stops[from].cabinLight;
            float baseIntensity = l != null ? l.intensity : 0f;
            while (t < rideTime)
            {
                t += Time.deltaTime;
                // Un léger vacillement à mi-course
                if (l != null) l.intensity = baseIntensity * (Mathf.Abs(t - rideTime * 0.55f) < 0.25f && Mathf.PerlinNoise(t * 30f, 0f) > 0.5f ? 0.25f : 1f);
                yield return null;
            }
            if (l != null) l.intensity = baseIntensity;

            // Passage dans la cabine de l'autre étage
            var body = who != null ? who.GetComponentInParent<FirstPersonController>() : null;
            if (body != null && Inside(stops[from], body.transform.position))
            {
                var cc = body.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                Transform a = stops[from].cabin, b = stops[to].cabin;
                body.transform.position = b.TransformPoint(a.InverseTransformPoint(body.transform.position));
                if (cc != null) cc.enabled = true;
            }
            if (hum != null) { hum.transform.position = stops[to].cabin.position + Vector3.up; hum.Stop(); }
            CameraShaker.ShakeAll(0.1f);
            yield return OpenAt(to, 0.3f);
        }

        private bool Inside(Stop s, Vector3 worldPos)
        {
            Vector3 p = s.cabin.InverseTransformPoint(worldPos);
            return Mathf.Abs(p.x) < cabinHalfSize.x && p.y > -0.5f && p.y < cabinHalfSize.y * 2f && Mathf.Abs(p.z) < cabinHalfSize.z;
        }

        private void PlayAt(Stop s, AudioClip clip, float volume)
        {
            if (source == null || clip == null) return;
            source.transform.position = s.cabin.position + Vector3.up * 2f;
            source.PlayOneShot(clip, volume);
        }
    }
}
