using System.Collections;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using Mowtow.Vehicles;
using Mowtow.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Mowtow.Night
{
    /// <summary>
    /// Nuit 2, à l'aller : une femme attend au bord de la route et se jette sous les roues. Noir à la collision.
    /// On se relève près d'elle : appeler les secours (téléphone), la fouiller pour trouver son identité (portefeuille
    /// en gros plan, décor flou), la donner. En reposant le portefeuille, le corps a disparu. On reprend la moto.
    /// </summary>
    public class AccidentEvent : HorrorEvent
    {
        private enum State { Waiting, Call, Search, Searching, Done }

        [Header("La femme")]
        [Tooltip("Debout au bord de la route, tournée vers la chaussée.")]
        [SerializeField] private Transform woman;
        [SerializeField] private Transform womanFace;
        [Tooltip("Son corps au sol après le choc (pivot au niveau du sol, tête vers +X).")]
        [SerializeField] private GameObject lyingBody;
        [Tooltip("Flaque de sang laissée sur la route (reste après la disparition).")]
        [SerializeField] private GameObject bloodPool;
        [Tooltip("Ce qu'on regarde en la fouillant.")]
        [SerializeField] private Transform searchLookPoint;

        [Header("Moto")]
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private MotorcycleRider rider;
        [SerializeField] private RoadPath road;
        [Tooltip("Elle s'élance quand la moto arrive à cette durée d'elle (s), au moins à minDistance.")]
        [SerializeField] private float leadTime = 1.25f;
        [SerializeField] private float minDistance = 14f;
        [SerializeField] private float dashSpeed = 5.5f;
        [SerializeField, Range(0.05f, 1f)] private float slowMotion = 0.35f;

        [Header("Joueuse")]
        [SerializeField] private FirstPersonController player;
        [SerializeField] private FirstPersonLook look;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private TitleCard card;

        [Header("Fouille")]
        [Tooltip("Portefeuille 3D (rattaché à la caméra pendant la fouille).")]
        [SerializeField] private Transform wallet;
        [SerializeField] private Transform walletFlap;
        [SerializeField] private float flapAngle = 165f;
        [SerializeField] private TMP_Text idText;
        [Tooltip("Flou du décor pendant le gros plan.")]
        [SerializeField] private Volume focusVolume;

        [Header("Identité")]
        [SerializeField] private string fullName = "Claire Moreau";
        [SerializeField] private string birth = "14 mars 1998";

        [Header("Sons")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip screech;
        [SerializeField] private AudioClip impactClip;
        [SerializeField] private AudioClip ringClip;
        [SerializeField] private AudioClip hangupClip;
        [SerializeField] private AudioClip paperClip;
        [SerializeField] private AudioClip stingerClip;
        [SerializeField] private AudioSource tinnitus;

        [Header("Lumière")]
        [Tooltip("Phare de la moto renversée, braqué sur elle après le choc.")]
        [SerializeField] private Light accidentLight;

        private State state;
        private BikeCamera bikeCam;
        private bool confirmed;

        /// <summary>Valide l'étape du gros plan en cours (comme E ou un clic).</summary>
        public void Confirm() => confirmed = true;

        private void Awake()
        {
            if (lyingBody != null) lyingBody.SetActive(false);
            if (bloodPool != null) bloodPool.SetActive(false);
            if (wallet != null) wallet.gameObject.SetActive(false);
            if (accidentLight != null) accidentLight.enabled = false;
            if (focusVolume != null) focusVolume.weight = 0f;
        }

        protected override IEnumerator Perform()
        {
            if (woman == null || bike == null) yield break;
            state = State.Waiting;
            woman.gameObject.SetActive(true);
            while (!Ready()) yield return null;
            yield return Collision();
            yield return Aftermath();
            state = State.Call;
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set("Appeler les secours (TAB : téléphone)");
            while (!Phone.IsOpen) yield return null;
            yield return new WaitForSecondsRealtime(0.7f);
            if (Phone.Current != null) Phone.Current.Close();
            yield return Call();
            state = State.Search;
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set("Fouiller la femme pour trouver son identité");
            while (state != State.Done) yield return null;
        }

        // ------------------------------------------------------------------ 1. Elle se jette sous les roues

        private bool Ready()
        {
            if (!bike.Mounted || road == null) return false;
            road.GetClosest(bike.transform.position, out _, out Vector3 roadFwd);
            if (Vector3.Dot(bike.transform.forward, roadFwd) < 0.3f) return false; // uniquement à l'aller
            float ahead = Vector3.Dot(Flat(woman.position - bike.transform.position), Flat(bike.transform.forward).normalized);
            return ahead > 0f && ahead < Mathf.Max(minDistance, bike.Speed * leadTime);
        }

        private IEnumerator Collision()
        {
            bikeCam = bike.GetComponentInChildren<BikeCamera>(true);
            if (screech != null) PlayStinger(screech, 0.9f);
            StressManager.SpikeStress(0.3f);
            if (bikeCam != null) { bikeCam.ForcedTarget = womanFace != null ? womanFace : woman; }
            float real = 0f;
            while (real < 2.2f)
            {
                real += Time.unscaledDeltaTime;
                SetScale(Mathf.Lerp(1f, slowMotion, Mathf.SmoothStep(0f, 1f, real / 0.2f)));
                if (bikeCam != null) bikeCam.ForcedWeight = Mathf.SmoothStep(0f, 1f, real / 0.25f);
                // Elle coupe la trajectoire de la moto
                Vector3 fwd = Flat(bike.transform.forward).normalized;
                Vector3 lane = bike.transform.position + fwd * Vector3.Dot(Flat(woman.position - bike.transform.position), fwd);
                lane.y = woman.position.y;
                woman.position = Vector3.MoveTowards(woman.position, lane, dashSpeed * Time.deltaTime);
                Vector3 dir = Flat(lane - woman.position);
                if (dir.sqrMagnitude > 0.01f) woman.rotation = Quaternion.Slerp(woman.rotation, Quaternion.LookRotation(-fwd), 1f - Mathf.Exp(-8f * Time.deltaTime));
                float ahead = Vector3.Dot(Flat(woman.position - bike.transform.position), fwd);
                if (ahead < 2.4f) break;
                yield return null;
            }
            // Le choc : noir immédiat
            if (card != null) card.StartCoroutine(card.FadeBlack(0.01f));
            SetScale(1f);
            if (bikeCam != null) { bikeCam.ForcedWeight = 0f; bikeCam.ForcedTarget = null; }
            Play2D(impactClip, 1f);
            CameraShaker.ShakeAll(0.9f);
            if (tinnitus != null) { tinnitus.volume = 0.5f; tinnitus.Play(); }
        }

        private IEnumerator Aftermath()
        {
            yield return new WaitForSeconds(0.05f);
            Vector3 fwd = Flat(bike.transform.forward).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 hit = bike.transform.position;
            road.GetClosest(hit, out Vector3 center, out _);

            // La moto s'est arrêtée un peu plus loin, sur le bas-côté ; elle est étendue sur la chaussée
            rider.Dismount();
            bike.ResetTo(center + fwd * 3f + right * 2.6f, fwd);
            woman.gameObject.SetActive(false);
            Vector3 bodyPos = center + fwd * 7.5f + right * 0.4f;
            bodyPos.y = center.y;
            if (lyingBody != null)
            {
                lyingBody.transform.SetPositionAndRotation(bodyPos, Quaternion.LookRotation(right) * Quaternion.Euler(0f, -100f, 0f));
                lyingBody.SetActive(true);
            }
            if (bloodPool != null)
            {
                // La flaque sous la tête
                var head = lyingBody != null ? lyingBody.transform.Find("Point_Tete") : null;
                Vector3 at = head != null ? head.position : bodyPos;
                // Posée sur la chaussée réelle (le maillage de route est légèrement au-dessus du terrain)
                float y = bodyPos.y;
                foreach (var h in Physics.RaycastAll(new Vector3(at.x, at.y + 2f, at.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                    if (lyingBody == null || !h.transform.IsChildOf(lyingBody.transform)) y = Mathf.Max(y, h.point.y);
                bloodPool.transform.position = new Vector3(at.x, y + 0.012f, at.z);
                bloodPool.SetActive(true);
            }
            if (accidentLight != null)
            {
                Vector3 lamp = center + fwd * 3f + right * 2.6f + Vector3.up * 0.8f;
                accidentLight.transform.SetPositionAndRotation(lamp, Quaternion.LookRotation(bodyPos - lamp));
                accidentLight.enabled = true;
            }
            // La joueuse, sonnée, à quelques pas
            Vector3 me = center + fwd * 4.6f - right * 0.6f;
            if (player != null)
            {
                player.Teleport(me, Quaternion.LookRotation(Flat(bodyPos - me)));
                if (look != null) look.SetRotation(Quaternion.LookRotation(Flat(bodyPos - me)).eulerAngles.y, 28f);
            }

            yield return new WaitForSeconds(2.6f);
            if (tinnitus != null) StartCoroutine(FadeSource(tinnitus, 0.25f, 4f));
            if (card != null) yield return card.FadeClear(3.5f);
        }

        // ------------------------------------------------------------------ 2. L'appel

        private IEnumerator Call()
        {
            for (int i = 0; i < 2; i++)
            {
                Play2D(ringClip, 0.5f);
                yield return new WaitForSecondsRealtime(ringClip != null ? ringClip.length + 0.4f : 1.5f);
            }
            yield return Subtitles.Line("Opératrice", "SAMU, j'écoute.");
            yield return Subtitles.Line("Moi", "Une femme... elle s'est jetée sous ma moto. Sur la route de la clinique.");
            yield return Subtitles.Line("Opératrice", "Elle respire ? Vous savez qui c'est ?");
            yield return Subtitles.Line("Moi", "Je... je ne sais pas. Elle ne bouge plus.");
            yield return Subtitles.Line("Opératrice", "Regardez si elle a des papiers sur elle. Il nous faut son identité.");
        }

        // ------------------------------------------------------------------ 3. La fouille

        /// <summary>Interaction sur le corps (branchée sur son <see cref="SimpleInteractable"/>).</summary>
        public void BeginSearch()
        {
            if (state != State.Search) return;
            state = State.Searching;
            StartCoroutine(Search());
        }

        private IEnumerator Search()
        {
            if (GazeLock.Current != null && searchLookPoint != null) yield return GazeLock.Current.Hold(searchLookPoint, 0.5f, 0.1f, 0f);
            Lock(true);
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set("");
            if (idText != null)
                idText.text = $"<size=55%>CARTE NATIONALE D'IDENTITÉ</size>\n<b>{fullName.ToUpper()}</b>\n<size=65%>Née le {birth}</size>";

            // Le portefeuille monte devant les yeux, le décor se floute
            Vector3 low = new Vector3(0.02f, -0.3f, 0.25f), high = new Vector3(0f, -0.015f, 0.25f);
            Quaternion rot = Quaternion.Euler(-15f, 0f, 0f);
            if (wallet != null && cam != null)
            {
                wallet.SetParent(cam, false);
                wallet.localRotation = rot;
                wallet.gameObject.SetActive(true);
                if (walletFlap != null) walletFlap.localRotation = Quaternion.identity;
            }
            Play2D(paperClip, 0.6f);
            yield return Move(low, high, 0.7f, true);
            yield return new WaitForSeconds(0.35f);
            Play2D(paperClip, 0.7f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                if (walletFlap != null) walletFlap.localRotation = Quaternion.Euler(0f, flapAngle * Mathf.SmoothStep(0f, 1f, t), 0f);
                yield return null;
            }
            yield return Subtitles.Line("Moi", $"{fullName}... née le {birth}.");
            yield return WaitKey("E / clic : donner son identité aux secours");
            yield return Subtitles.Line("Moi", $"Elle s'appelle {fullName}. Née le {birth}.");
            yield return Subtitles.Line("Opératrice", $"{fullName}... Bien. Une équipe est en route. Restez près d'elle.");
            yield return WaitKey("E / clic : reposer le portefeuille");

            // Pendant qu'on repose le portefeuille, derrière le flou : elle n'est plus là
            if (lyingBody != null) lyingBody.SetActive(false);
            Play2D(paperClip, 0.5f);
            yield return Move(high, low, 0.55f, false);
            if (wallet != null) wallet.gameObject.SetActive(false);
            Lock(false);
            yield return new WaitForSeconds(0.7f);
            Play2D(stingerClip, 0.9f);
            StressManager.SpikeStress(0.35f);
            CameraShaker.ShakeAll(0.15f);
            yield return new WaitForSeconds(1.2f);
            yield return Subtitles.Line("Opératrice", "Madame ? Vous êtes toujours là ?");
            yield return Subtitles.Line("Moi", "Elle... elle n'est plus là.");
            yield return Subtitles.Line("Opératrice", "Comment ça, plus là ? Madame, restez où v—");
            Play2D(hangupClip, 0.6f);
            yield return new WaitForSeconds(1.2f);
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set("Reprendre la moto jusqu'à la clinique");
            state = State.Done;
        }

        private IEnumerator Move(Vector3 from, Vector3 to, float time, bool blurIn)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / time)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                if (wallet != null) wallet.localPosition = Vector3.Lerp(from, to, e);
                if (focusVolume != null) focusVolume.weight = blurIn ? e : 1f - e;
                yield return null;
            }
            if (wallet != null) wallet.localPosition = to;
            if (focusVolume != null) focusVolume.weight = blurIn ? 1f : 0f;
        }

        private IEnumerator WaitKey(string prompt)
        {
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set(prompt);
            yield return null;
            confirmed = false;
            while (!confirmed && !(Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                && !(Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) yield return null;
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set("");
        }

        private void Lock(bool value)
        {
            if (player != null) player.MovementLocked = value;
            if (look != null) look.LookLocked = value;
            if (interactor != null) interactor.Locked = value;
        }

        private void Play2D(AudioClip clip, float volume)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }

        private static IEnumerator FadeSource(AudioSource s, float from, float time)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / time) { s.volume = from * (1f - t); yield return null; }
            s.Stop();
        }

        private static void SetScale(float scale)
        {
            if (Time.timeScale == 0f) return;
            Time.timeScale = scale;
            Time.fixedDeltaTime = 0.02f * scale;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void OnDisable()
        {
            if (bikeCam != null) { bikeCam.ForcedWeight = 0f; bikeCam.ForcedTarget = null; }
            if (Time.timeScale > 0f && Time.timeScale < 1f) SetScale(1f);
        }
    }
}
