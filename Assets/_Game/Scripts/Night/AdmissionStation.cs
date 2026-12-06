using System;
using System.Collections;
using System.Linq;
using Mowtow.Care;
using Mowtow.Interaction;
using TMPro;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Admission à l'accueil : comparer le dossier d'entrée à la carte d'identité (cliquer l'erreur s'il y en a une,
    /// sinon tamponner CONFORME), tamponner ADMIS, puis se retourner pour noter l'entrée au tableau blanc.
    /// La patiente part ensuite seule dans sa chambre.
    /// Le poste resservira tant qu'il reste quelqu'un en salle d'attente.
    /// </summary>
    public class AdmissionStation : CareStation
    {
        protected override string SuccessWord => "ADMISE";

        [Serializable]
        public class Field
        {
            public TMP_Text text;
            public Collider collider;
        }

        [SerializeField] private NightRoster roster;

        [Header("Dossier (0 nom, 1 naissance, 2 motif, 3 allergies)")]
        [SerializeField] private Field[] fields;
        [SerializeField] private TMP_Text roomText;
        [SerializeField] private TMP_Text cardName;
        [SerializeField] private TMP_Text cardBirth;
        [Tooltip("Probabilité qu'une erreur se soit glissée dans le dossier.")]
        [SerializeField, Range(0f, 1f)] private float errorChance = 0.55f;

        [Header("Tampons")]
        [SerializeField] private Transform conformStamp;
        [SerializeField] private Transform admitStamp;
        [SerializeField] private GameObject conformMark;
        [SerializeField] private GameObject admitMark;

        [Header("Tableau blanc (derrière le bureau)")]
        [SerializeField] private Transform boardView;
        [SerializeField] private TMP_Text boardText;
        [SerializeField] private Collider boardCollider;
        [Tooltip("Feutre qui suit l'écriture.")]
        [SerializeField] private Transform marker;
        [SerializeField] private AudioSource markerLoop;
        [Tooltip("Lettres écrites par seconde.")]
        [SerializeField] private float writeSpeed = 16f;

        [Header("Sons")]
        [SerializeField] private AudioClip stampClip;
        [SerializeField] private AudioClip paperClip;

        private NightRoster.Patient current;
        private int wrongField;
        private int step;
        private bool busy;
        private static AdmissionStation facing;

        /// <summary>La joueuse est retournée vers le tableau blanc (dos à la salle d'attente).</summary>
        public static bool FacingBoard => facing != null && facing.InSession && facing.step == 2;
        private Vector3 conformHome, admitHome;
        private Quaternion conformRot, admitRot;
        private Collider conformCol, admitCol;
        private Transform deskView;
        private Vector3 markerHome;
        private Quaternion markerRot;

        private const string Check = "Compare le dossier à la carte d'identité.\n<size=75%>Clique l'erreur pour la corriger — ou tamponne CONFORME si tout correspond.</size>";
        private const string Admit = "Tamponne ADMIS : la patiente rejoindra sa chambre.";
        private const string Board = "Retourne-toi : note l'entrée au tableau blanc.\n<size=75%>Clique le tableau pour écrire.</size>";

        public override string Prompt => roster != null && roster.NextWaiting != null ? $"Admettre {roster.NextWaiting.FullName}" : "Accueil";

        public override bool CanInteract(PlayerInteractor who) => roster != null && roster.WaitingCount > 0 && base.CanInteract(who);

        public override string Hint(PlayerInteractor who) => roster != null && roster.WaitingCount == 0 && !InSession ? "Accueil : personne en attente" : null;

        private void Awake()
        {
            conformHome = conformStamp.localPosition; conformRot = conformStamp.localRotation;
            admitHome = admitStamp.localPosition; admitRot = admitStamp.localRotation;
            conformCol = conformStamp.GetComponentInChildren<Collider>();
            admitCol = admitStamp.GetComponentInChildren<Collider>();
            deskView = viewPoint;
            if (marker != null) { markerHome = marker.localPosition; markerRot = marker.localRotation; }
            Clear();
        }

        private void Clear()
        {
            foreach (var f in fields) f.text.text = "";
            roomText.text = cardName.text = cardBirth.text = "";
            conformMark.SetActive(false);
            admitMark.SetActive(false);
        }

        protected override void OnBegin()
        {
            current = roster.NextWaiting;
            busy = false;
            step = 0;
            viewPoint = deskView;
            conformMark.SetActive(false);
            admitMark.SetActive(false);

            // Une erreur de saisie possible, sur le nom ou la date de naissance
            wrongField = UnityEngine.Random.value < errorChance ? UnityEngine.Random.Range(0, 2) : -1;
            fields[0].text.text = wrongField == 0 ? Misspell(current.FullName) : current.FullName;
            fields[1].text.text = wrongField == 1 ? WrongDate(current.Birth) : current.Birth;
            fields[2].text.text = current.Reason;
            fields[3].text.text = current.Allergies;
            roomText.text = "—";
            cardName.text = current.FullName.ToUpperInvariant();
            cardBirth.text = current.Birth;

            Step(1, 3);
            Instruction(Check);
            Progress(0f);
            SetHover(fields.Select(f => f.collider).Append(conformCol).ToArray());
            Play(paperClip, 0.7f);
        }

        protected override void OnEnd(bool success)
        {
            conformStamp.SetLocalPositionAndRotation(conformHome, conformRot);
            admitStamp.SetLocalPositionAndRotation(admitHome, admitRot);
            if (markerLoop != null) markerLoop.Stop();
            if (marker != null) marker.SetLocalPositionAndRotation(markerHome, markerRot);
            if (boardText != null) boardText.maxVisibleCharacters = 99999;
            if (success) ResetDone(); // prête pour la suivante
            if (roster.WaitingCount == 0) Clear();
        }

        protected override void Tick(float dt)
        {
            if (busy || !Clicked || !MouseRay(out RaycastHit hit)) return;
            int index = Array.FindIndex(fields, f => f.collider == hit.collider);

            if (step == 0)
            {
                if (index >= 0)
                {
                    if (index != wrongField) { Fail("Ce champ correspond à la carte."); return; }
                    var f = fields[index];
                    f.text.text = $"<s><color=#55555A>{f.text.text}</color></s>  <color=#A01818>{(index == 0 ? current.FullName : current.Birth)}</color>";
                    Play(paperClip, 0.9f, 1.15f);
                    ToAdmit();
                }
                else if (hit.collider == conformCol)
                {
                    if (wrongField >= 0) { Fail("Le dossier ne correspond pas à la carte d'identité."); return; }
                    StartCoroutine(Stamp(conformStamp, conformHome, conformRot, conformMark, ToAdmit));
                }
            }
            else if (step == 1 && hit.collider == admitCol)
            {
                StartCoroutine(Stamp(admitStamp, admitHome, admitRot, admitMark, ToBoard));
            }
            else if (step == 2 && hit.collider == boardCollider)
            {
                StartCoroutine(WriteOnBoard());
            }
        }

        private void ToBoard()
        {
            step = 2;
            facing = this;
            Step(3, 3);
            Progress(0.75f);
            Instruction(Board);
            if (boardView != null) MoveView(boardView);
            SetHover(boardCollider);
        }

        /// <summary>Le feutre écrit la nouvelle ligne du tableau lettre par lettre, avec son crissement.</summary>
        private IEnumerator WriteOnBoard()
        {
            busy = true;
            LockExit(true);
            SetHover();
            int before = Visible();
            roster.Admit(current); // réécrit le tableau : la nouvelle entrée est ajoutée à la fin
            int after = Visible();
            if (boardText != null && after > before)
            {
                boardText.maxVisibleCharacters = before;
                if (markerLoop != null) { markerLoop.pitch = 1f; markerLoop.Play(); }
                float shown = before;
                while (shown < after)
                {
                    shown += writeSpeed * Time.deltaTime;
                    int n = Mathf.Min(after, Mathf.FloorToInt(shown));
                    boardText.maxVisibleCharacters = n;
                    var info = boardText.textInfo.characterInfo[Mathf.Clamp(n - 1, 0, boardText.textInfo.characterCount - 1)];
                    if (marker != null)
                    {
                        Vector3 tip = boardText.transform.TransformPoint((info.bottomRight + info.topRight) * 0.5f);
                        float wobble = Mathf.Sin(Time.time * 40f) * 0.004f;
                        marker.position = Vector3.Lerp(marker.position, tip + boardText.transform.up * wobble - boardText.transform.forward * 0.02f, 1f - Mathf.Exp(-25f * Time.deltaTime));
                        marker.rotation = boardText.transform.rotation * Quaternion.Euler(-70f, 0f, 20f);
                    }
                    // Le feutre crisse sur les lettres, se tait sur les espaces
                    if (markerLoop != null)
                    {
                        markerLoop.volume = info.character == ' ' ? 0.05f : 0.55f;
                        markerLoop.pitch = 0.9f + Mathf.PerlinNoise(Time.time * 7f, 0f) * 0.3f;
                    }
                    yield return null;
                }
                boardText.maxVisibleCharacters = 99999;
                if (markerLoop != null) markerLoop.Stop();
            }
            if (marker != null) yield return Fly(marker, marker.parent.TransformPoint(markerHome), marker.parent.rotation * markerRot, 0.3f, 0.03f);
            LockExit(false);
            busy = false;
            Progress(1f);
            Complete();
        }

        private int Visible()
        {
            if (boardText == null) return 0;
            boardText.maxVisibleCharacters = 99999;
            boardText.ForceMeshUpdate();
            return boardText.textInfo.characterCount;
        }

        private void ToAdmit()
        {
            step = 1;
            roomText.text = current.Room;
            Step(2, 3);
            Progress(0.4f);
            Instruction(Admit + $"\n<size=75%>{current.FullName} → {current.Room}</size>");
            SetHover(admitCol);
        }

        /// <summary>Le tampon se lève, s'abat sur la marque, puis revient à sa place.</summary>
        private IEnumerator Stamp(Transform stamp, Vector3 home, Quaternion homeRot, GameObject mark, Action then)
        {
            busy = true;
            LockExit(true);
            Vector3 above = mark.transform.position + Vector3.up * 0.09f;
            Quaternion upright = stamp.parent.rotation * homeRot;
            yield return Fly(stamp, above, upright, 0.22f, 0.05f);
            yield return Fly(stamp, mark.transform.position + Vector3.up * 0.012f, upright, 0.07f, 0f);
            Play(stampClip, 1f, 1f, 0.08f);
            mark.SetActive(true);
            Mowtow.Feel.CameraShaker.ShakeAll(0.05f);
            yield return new WaitForSeconds(0.12f);
            yield return Fly(stamp, stamp.parent.TransformPoint(home), upright, 0.25f, 0.04f);
            LockExit(false);
            busy = false;
            then?.Invoke();
        }

        private static string Misspell(string name)
        {
            var c = name.ToCharArray();
            int i = Mathf.Clamp(name.IndexOf(' ') + 2, 1, c.Length - 2); // dans le nom de famille
            (c[i], c[i + 1]) = (c[i + 1], c[i]);
            string s = new string(c);
            return s == name ? name + "e" : s;
        }

        private static string WrongDate(string date)
        {
            // jj/mm/aaaa : on inverse deux chiffres de l'année ou on décale le jour
            var c = date.ToCharArray();
            if (c[8] != c[9]) (c[8], c[9]) = (c[9], c[8]);
            else c[1] = c[1] == '1' ? '7' : '1';
            return new string(c);
        }
    }
}
