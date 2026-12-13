using System.Collections;
using Mowtow.Care;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Player;
using Mowtow.World;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// La patiente du lit 7, nuits 3 à 5.
    /// Nuit 3 : elle se réveille d'un coup au premier soin et suit la joueuse du regard ; en partant vers l'ascenseur,
    /// la porte de sa chambre se rouvre (fermée par la joueuse) : la refermer, l'ascenseur est bloqué d'ici là.
    /// Si la porte a été laissée ouverte, elle ne « se rouvre » pas : il faut juste aller la fermer.
    /// Nuit 4 : regard forcé au début du soin ; elle attend debout derrière la porte ; puis la porte se rouvre sans cesse
    /// (« ne te retourne pas ») : y revenir fait monter un grondement, le rouge et les clignotements ; 5e fermeture = mort.
    /// Près de l'ascenseur la porte claque plusieurs fois ; dans la cabine, elle est au bout du couloir, en sang.
    /// Nuit 5 : comme la 4, mais après la fermeture elle est dans l'ascenseur, en sang ; les portes se referment sur elle.
    /// </summary>
    public class Room7Sequence : HorrorEvent
    {
        [SerializeField, Range(3, 5)] private int night = 3;

        [Header("Patiente")]
        [SerializeField] private PatientCare bed;
        [SerializeField] private PatientBreathing breathing;
        [Tooltip("Visage de la patiente couchée (regard forcé).")]
        [SerializeField] private Transform face;
        [Tooltip("Patiente debout, en sang (pivot aux pieds, face +Z).")]
        [SerializeField] private Transform figure;
        [SerializeField] private Transform figureFace;
        [Tooltip("Debout derrière la porte, dans la chambre (nuit 4).")]
        [SerializeField] private Transform behindDoor;
        [Tooltip("Au bout du couloir, vue depuis l'ascenseur (nuit 4).")]
        [SerializeField] private Transform corridorEnd;
        [Tooltip("Dans la cabine de l'étage (nuit 5).")]
        [SerializeField] private Transform inElevator;

        [Header("Lieux")]
        [SerializeField] private Door door;
        [SerializeField] private Elevator elevator;
        [Tooltip("Repère de la clinique : Z = le long du couloir, vers l'ascenseur.")]
        [SerializeField] private Transform clinic;
        [SerializeField] private float upperFloorY = 2.5f;
        [Tooltip("Z (repère clinique) où la porte se rouvre : la porte juste avant l'ascenseur.")]
        [SerializeField] private float leaveZ = 18.6f;
        [Tooltip("Z à partir duquel on est « près de l'ascenseur ».")]
        [SerializeField] private float elevatorZ = 22.4f;
        [Tooltip("Niveau de l'ascenseur à l'étage.")]
        [SerializeField] private int upperStop = 1;

        [Header("Couloir")]
        [SerializeField] private NeonLight[] neons;
        [SerializeField] private Color dreadColor = new Color(1f, 0.12f, 0.08f);
        [SerializeField] private AudioSource rumble;
        [SerializeField] private int deadlyCloses = 5;

        [Header("Sons")]
        [SerializeField] private AudioClip gaspClip;
        [SerializeField] private AudioClip creakClip;
        [SerializeField] private AudioClip violinClip;
        [SerializeField] private AudioClip stingerClip;

        private FirstPersonController player;
        private float dread;
        private float[] baseFlicker;
        private string savedObjective, questText;

        private Vector3 Local(Vector3 world) => clinic != null ? clinic.InverseTransformPoint(world) : world;
        private Vector3 PlayerLocal => player != null ? Local(player.transform.position) : Vector3.zero;
        private bool Upstairs => PlayerLocal.y > upperFloorY;
        private float DoorDistance => player != null && door != null ? Vector3.Distance(Flat(player.transform.position), Flat(door.transform.position)) : 99f;

        private void Awake()
        {
            if (figure != null) figure.gameObject.SetActive(false);
            if (neons != null)
            {
                baseFlicker = new float[neons.Length];
                for (int i = 0; i < neons.Length; i++) if (neons[i] != null) baseFlicker[i] = neons[i].FlickerAmount;
            }
        }

        protected override IEnumerator Perform()
        {
            player = FindAnyObjectByType<FirstPersonController>();
            if (bed == null || door == null) yield break;

            // 1. Premier soin : elle se réveille (nuit 3) ou fixe la joueuse (nuits 4-5)
            while (!(bed.Present && bed.AnyInSession)) yield return null;
            yield return new WaitForSeconds(0.6f); // la caméra arrive sur le soin
            StartCoroutine(Gaze());

            // 2. Soins finis, en partant vers l'ascenseur
            while (!(bed.AllDone && !bed.AnyInSession)) yield return null;
            while (!(Upstairs && PlayerLocal.z >= leaveZ)) yield return null;
            if (!door.IsOpen)
            {
                door.OpenWith(creakClip, 1f);
                StressManager.SpikeStress(0.15f);
            }
            Quest("Fermer la porte de la chambre 7");
            if (elevator != null) elevator.Blocked = true;

            switch (night)
            {
                case 3:
                    while (door.IsOpen) yield return null;
                    break;
                case 4:
                    yield return NightFour();
                    yield break;
                default:
                    yield return NightFive();
                    break;
            }
            if (elevator != null) elevator.Blocked = false;
            EndQuest();
        }

        // ------------------------------------------------------------------ Regard

        private IEnumerator Gaze()
        {
            var cam = Camera.main;
            if (breathing != null) breathing.LookTarget = cam != null ? cam.transform : null;
            if (night == 3)
            {
                // Réveil brutal : la tête se tourne d'un coup, une inspiration rauque
                if (gaspClip != null) AudioSource.PlayClipAtPoint(gaspClip, face != null ? face.position : transform.position, 1f);
                StressManager.SpikeStress(0.3f);
                CameraShaker.ShakeAll(0.25f);
                yield return Blend(0f, 1f, 0.15f);
            }
            else
            {
                if (stingerClip != null) PlayStinger(stingerClip, 0.5f);
                StressManager.SpikeStress(0.2f);
                StartCoroutine(Blend(0f, 1f, 0.3f));
                if (GazeLock.Current != null && face != null) yield return GazeLock.Current.Hold(face, 0.25f, 0.8f, 0.45f);
            }
            while (!(bed.AllDone && !bed.AnyInSession)) yield return null;
            yield return Blend(1f, 0f, 2.5f);
        }

        private IEnumerator Blend(float a, float b, float time)
        {
            if (breathing == null) yield break;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / time));
                breathing.LookWeight = k;
                breathing.Stillness = k * 0.85f;
                yield return null;
            }
            breathing.LookWeight = b;
            breathing.Stillness = b * 0.85f;
        }

        // ------------------------------------------------------------------ Nuit 4

        private IEnumerator NightFour()
        {
            // Elle n'est plus dans son lit : debout derrière la porte, quand on arrive
            bool seen = false;
            while (door.IsOpen)
            {
                if (!seen && DoorDistance < 3.4f)
                {
                    seen = true;
                    bed.SetPresent(false);
                    Show(behindDoor);
                    if (stingerClip != null) PlayStinger(stingerClip, 0.8f);
                    StressManager.SpikeStress(0.3f);
                }
                yield return null;
            }
            if (!seen) bed.SetPresent(false);
            Hide();
            if (elevator != null) elevator.Blocked = false;
            EndQuest();
            int closes = 1;

            while (true)
            {
                // On s'éloigne : elle rouvre
                while (DoorDistance < 4.5f) { Dread(0f); yield return null; }
                door.OpenWith(creakClip, 1f);
                StressManager.SpikeStress(0.12f);
                Quest("Ignore-la. Ne te retourne pas.");
                while (door.IsOpen)
                {
                    if (Upstairs && PlayerLocal.z >= elevatorZ)
                    {
                        yield return Finale();
                        yield break;
                    }
                    // Revenir vers la porte : grondement, rouge, clignotements
                    Dread(Mathf.InverseLerp(9f, 1.6f, DoorDistance));
                    yield return null;
                }
                if (++closes >= deadlyCloses)
                {
                    Screamer.Play("Il ne fallait pas te retourner.");
                    yield break;
                }
            }
        }

        private void Dread(float target)
        {
            dread = Mathf.MoveTowards(dread, target, Time.deltaTime * (target > dread ? 0.6f : 0.35f));
            if (rumble != null)
            {
                if (dread > 0.01f && !rumble.isPlaying) rumble.Play();
                rumble.volume = dread;
                rumble.pitch = 0.8f + dread * 0.3f;
            }
            if (neons != null)
                for (int i = 0; i < neons.Length; i++)
                {
                    if (neons[i] == null) continue;
                    neons[i].Tint = Color.Lerp(Color.white, dreadColor, dread);
                    neons[i].FlickerAmount = Mathf.Lerp(baseFlicker[i], 1f, dread * dread);
                }
            if (dread > 0f) StressManager.AddStress(dread * 0.3f * Time.deltaTime);
        }

        private IEnumerator Finale()
        {
            // La porte claque, se rouvre, claque... grincements et violons
            if (violinClip != null) PlayStinger(violinClip, 0.85f);
            StressManager.SpikeStress(0.25f);
            float[] gaps = { 0.6f, 0.5f, 0.45f, 0.4f, 0.55f };
            for (int i = 0; i < gaps.Length; i++)
            {
                if (door.IsOpen) door.Slam(); else door.OpenWith(creakClip, 0.9f);
                float t = 0f;
                while (t < gaps[i]) { t += Time.deltaTime; Dread(0f); yield return null; }
            }
            if (!door.IsOpen) door.OpenWith(creakClip, 1f);
            EndQuest();
            while (dread > 0.01f) { Dread(0f); yield return null; }
            Dread(0f);

            // Dans la cabine, en se retournant : elle est au bout du couloir
            while (!(elevator != null && player != null && elevator.IsInside(upperStop, player.transform.position))) yield return null;
            Show(corridorEnd);
            yield return WaitLookedAt(figureFace != null ? figureFace : figure, 0.8f, 30f);
            if (stingerClip != null) PlayStinger(stingerClip, 1f);
            StressManager.SpikeStress(0.35f);
            CameraShaker.ShakeAll(0.2f);
            while (Upstairs) yield return null;
            Hide();
        }

        // ------------------------------------------------------------------ Nuit 5

        private IEnumerator NightFive()
        {
            while (door.IsOpen) yield return null;
            bed.SetPresent(false);
            // Derrière nous, l'ascenseur s'est ouvert : elle est dedans
            if (elevator != null) elevator.OpenAt(upperStop);
            Show(inElevator);
            yield return WaitLookedAt(figureFace != null ? figureFace : figure, 0.75f, 40f);
            if (stingerClip != null) PlayStinger(stingerClip, 1f);
            StressManager.SpikeStress(0.35f);
            CameraShaker.ShakeAll(0.2f);
            yield return new WaitForSeconds(1.6f);
            if (elevator != null) elevator.CloseAt(upperStop);
            yield return new WaitForSeconds(1.3f);
            Hide();
        }

        // ------------------------------------------------------------------ Outils

        private IEnumerator WaitLookedAt(Transform target, float dot, float timeout)
        {
            var cam = Camera.main;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                if (cam == null || target == null) yield break;
                Vector3 to = (target.position - cam.transform.position).normalized;
                if (Vector3.Dot(cam.transform.forward, to) > dot) yield break;
                yield return null;
            }
        }

        private void Show(Transform anchor)
        {
            if (figure == null || anchor == null) return;
            figure.SetPositionAndRotation(anchor.position, anchor.rotation);
            figure.gameObject.SetActive(true);
        }

        private void Hide()
        {
            if (figure != null) figure.gameObject.SetActive(false);
        }

        private void Quest(string text)
        {
            var hud = ObjectiveHUD.Current;
            if (hud == null) return;
            if (questText == null) savedObjective = hud.Text;
            questText = text;
            hud.Set(text);
        }

        /// <summary>Rend l'objectif d'avant (sauf si la nuit en a affiché un autre entre-temps).</summary>
        private void EndQuest()
        {
            var hud = ObjectiveHUD.Current;
            if (hud != null && questText != null && hud.Text == questText) hud.Set(savedObjective ?? "");
            savedObjective = questText = null;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
