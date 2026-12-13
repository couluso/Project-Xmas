using System;
using System.Collections;
using Mowtow.Feel;
using Mowtow.Interaction;
using Mowtow.Player;
using TMPro;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Ascenseur à deux niveaux. Chaque étage a sa propre cabine (identique) : pendant le trajet portes fermées,
    /// la joueuse passe d'une cabine à l'autre sans s'en apercevoir. Boutons : <see cref="ElevatorButton"/>.
    /// L'ascenseur « sait » où se trouve sa cabine : appelé depuis l'autre étage, il met un moment à arriver
    /// (afficheur qui clignote), puis ding et ouverture. Les portes se referment seules au bout d'un moment.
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
            [Tooltip("Source posée aux portes de cet étage (ding, portes).")]
            public AudioSource sound;
            [Tooltip("Musique d'ascenseur, dans la cabine.")]
            public AudioSource music;
            [Tooltip("Afficheur au-dessus des portes, côté palier.")]
            public TMP_Text landingDisplay;
            [Tooltip("Afficheur dans la cabine.")]
            public TMP_Text cabinDisplay;
        }

        [SerializeField] private Stop[] stops;
        [SerializeField] private float doorTravel = 0.6f;
        [SerializeField] private float doorTime = 1.1f;
        [SerializeField] private float rideTime = 4.5f;
        [Tooltip("Temps pour que la cabine vienne de l'autre étage quand on l'appelle.")]
        [SerializeField] private float travelTime = 3.5f;
        [Tooltip("Les portes se referment seules après ce délai si personne n'est dans la cabine.")]
        [SerializeField] private float autoCloseDelay = 9f;
        [Tooltip("Demi-taille de la cabine (pour savoir qui est dedans).")]
        [SerializeField] private Vector3 cabinHalfSize = new Vector3(1f, 1.3f, 1.1f);

        [Header("Sons")]
        [SerializeField] private AudioSource hum;
        [SerializeField] private AudioClip dingClip;
        [SerializeField] private AudioClip doorsClip;

        public bool Busy { get; private set; }
        /// <summary>Bloqué par la mise en scène (porte du lit 7 restée ouverte...) : les boutons ne répondent plus.</summary>
        public bool Blocked { get; set; }
        /// <summary>Étage où se trouve la cabine.</summary>
        public int At { get; private set; }
        /// <summary>Étage vers lequel la cabine se dirige (-1 : immobile).</summary>
        public int Heading { get; private set; } = -1;

        private float[] open;
        private float[] openTarget;
        private float[] openedAt;
        private Vector3[] leftHome, rightHome;
        private Transform player;

        private void Awake()
        {
            int n = stops.Length;
            open = new float[n];
            openTarget = new float[n];
            openedAt = new float[n];
            leftHome = new Vector3[n];
            rightHome = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                leftHome[i] = stops[i].doorLeft.localPosition;
                rightHome[i] = stops[i].doorRight.localPosition;
            }
        }

        private void Update()
        {
            if (player == null)
            {
                var fp = FindAnyObjectByType<FirstPersonController>();
                if (fp != null) player = fp.transform;
            }

            for (int i = 0; i < stops.Length; i++)
            {
                open[i] = Mathf.MoveTowards(open[i], openTarget[i], Time.deltaTime / doorTime);
                float e = Mathf.SmoothStep(0f, 1f, open[i]);
                stops[i].doorLeft.localPosition = leftHome[i] + Vector3.left * (doorTravel * e);
                stops[i].doorRight.localPosition = rightHome[i] + Vector3.right * (doorTravel * e);

                // Personne dedans depuis un moment : les portes se referment
                if (!Busy && IsOpen(i) && Time.time - openedAt[i] > autoCloseDelay && !(player != null && Inside(stops[i], player.position)))
                    SetDoors(i, false);

                UpdateDisplay(stops[i], i);
            }
        }

        private void UpdateDisplay(Stop s, int index)
        {
            string text;
            if (Heading >= 0)
            {
                // Flèche qui clignote vers la destination
                bool blink = Mathf.Repeat(Time.time, 0.7f) < 0.45f;
                string arrow = Heading > At ? "▲" : "▼";
                text = (blink ? arrow : "  ") + " " + stops[At].label;
            }
            else text = stops[At].label;
            if (s.landingDisplay != null) s.landingDisplay.text = text;
            if (s.cabinDisplay != null) s.cabinDisplay.text = text;
        }

        public bool IsOpen(int stop) => openTarget[stop] > 0.5f;
        /// <summary>La cabine est en route vers cet étage (ou y attend portes ouvertes).</summary>
        public bool IsComing(int stop) => Heading == stop;

        /// <summary>Bouton d'appel du palier : la cabine vient (si besoin), ding, les portes s'ouvrent.</summary>
        public void Call(int stop)
        {
            if (Busy || Blocked || IsOpen(stop)) return;
            StartCoroutine(CallRoutine(stop));
        }

        /// <summary>Bouton de la cabine : direction l'autre étage.</summary>
        public void Ride(int from, PlayerInteractor who)
        {
            if (Busy || Blocked) return;
            StartCoroutine(RideRoutine(from, (from + 1) % stops.Length, who));
        }

        private IEnumerator CallRoutine(int stop)
        {
            Busy = true;
            if (At != stop)
            {
                if (IsOpen(At)) { SetDoors(At, false); yield return new WaitForSeconds(doorTime); }
                Heading = stop;
                yield return new WaitForSeconds(travelTime);
                At = stop;
            }
            else yield return new WaitForSeconds(0.4f);
            yield return Arrive(stop);
        }

        private IEnumerator RideRoutine(int from, int to, PlayerInteractor who)
        {
            Busy = true;
            SetDoors(from, false);
            yield return new WaitForSeconds(doorTime + 0.2f);

            Heading = to;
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

            // Passage dans la cabine de l'autre étage (la musique continue au même endroit du morceau)
            var body = who != null ? who.GetComponentInParent<FirstPersonController>() : null;
            if (body != null && Inside(stops[from], body.transform.position))
            {
                var cc = body.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                Transform a = stops[from].cabin, b = stops[to].cabin;
                body.transform.position = b.TransformPoint(a.InverseTransformPoint(body.transform.position));
                if (cc != null) cc.enabled = true;
            }
            if (stops[from].music != null && stops[to].music != null && stops[from].music.clip != null)
                stops[to].music.timeSamples = stops[from].music.timeSamples;
            if (hum != null) { hum.transform.position = stops[to].cabin.position + Vector3.up; hum.Stop(); }
            At = to;
            CameraShaker.ShakeAll(0.1f);
            yield return Arrive(to);
        }

        private IEnumerator Arrive(int stop)
        {
            Heading = stop;
            PlayAt(stops[stop], dingClip, 0.8f);
            yield return new WaitForSeconds(0.45f);
            SetDoors(stop, true);
            yield return new WaitForSeconds(doorTime);
            Heading = -1;
            Busy = false;
        }

        /// <summary>Mise en scène : la cabine est à cet étage, portes ouvertes (sans ding).</summary>
        public void OpenAt(int stop)
        {
            At = stop;
            Heading = -1;
            SetDoors(stop, true);
        }

        /// <summary>Mise en scène : les portes de cet étage se referment.</summary>
        public void CloseAt(int stop) => SetDoors(stop, false);

        /// <summary>La position est-elle dans la cabine de cet étage ?</summary>
        public bool IsInside(int stop, Vector3 worldPos) => Inside(stops[stop], worldPos);

        private void SetDoors(int stop, bool value)
        {
            if (IsOpen(stop) == value) return;
            openTarget[stop] = value ? 1f : 0f;
            if (value) openedAt[stop] = Time.time;
            PlayAt(stops[stop], doorsClip, 0.7f);
        }

        private bool Inside(Stop s, Vector3 worldPos)
        {
            Vector3 p = s.cabin.InverseTransformPoint(worldPos);
            return Mathf.Abs(p.x) < cabinHalfSize.x && p.y > -0.5f && p.y < cabinHalfSize.y * 2f && Mathf.Abs(p.z) < cabinHalfSize.z;
        }

        private static void PlayAt(Stop s, AudioClip clip, float volume)
        {
            if (s.sound == null || clip == null) return;
            s.sound.PlayOneShot(clip, volume);
        }
    }
}
