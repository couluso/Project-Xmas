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
    /// sinon tamponner CONFORME), puis tamponner ADMIS. La patiente part ensuite seule dans sa chambre.
    /// Le poste resservira tant qu'il reste quelqu'un en salle d'attente.
    /// </summary>
    public class AdmissionStation : CareStation
    {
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

        [Header("Sons")]
        [SerializeField] private AudioClip stampClip;
        [SerializeField] private AudioClip paperClip;

        private NightRoster.Patient current;
        private int wrongField;
        private int step;
        private bool busy;
        private Vector3 conformHome, admitHome;
        private Quaternion conformRot, admitRot;
        private Collider conformCol, admitCol;

        private const string Check = "Compare le dossier à la carte d'identité.\n<size=75%>Clique l'erreur pour la corriger — ou tamponne CONFORME si tout correspond.</size>";
        private const string Admit = "Tamponne ADMIS : la patiente rejoindra sa chambre.";

        public override string Prompt => roster != null && roster.NextWaiting != null ? $"Admettre {roster.NextWaiting.FullName}" : "Accueil";

        public override bool CanInteract(PlayerInteractor who) => roster != null && roster.WaitingCount > 0 && base.CanInteract(who);

        private void Awake()
        {
            conformHome = conformStamp.localPosition; conformRot = conformStamp.localRotation;
            admitHome = admitStamp.localPosition; admitRot = admitStamp.localRotation;
            conformCol = conformStamp.GetComponentInChildren<Collider>();
            admitCol = admitStamp.GetComponentInChildren<Collider>();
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

            Step(1, 2);
            Instruction(Check);
            Progress(0f);
            SetHover(fields.Select(f => f.collider).Append(conformCol).ToArray());
            Play(paperClip, 0.7f);
        }

        protected override void OnEnd(bool success)
        {
            conformStamp.SetLocalPositionAndRotation(conformHome, conformRot);
            admitStamp.SetLocalPositionAndRotation(admitHome, admitRot);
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
                StartCoroutine(Stamp(admitStamp, admitHome, admitRot, admitMark, () =>
                {
                    Progress(1f);
                    roster.Admit(current);
                    Complete();
                }));
            }
        }

        private void ToAdmit()
        {
            step = 1;
            roomText.text = current.Room;
            Step(2, 2);
            Progress(0.5f);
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
