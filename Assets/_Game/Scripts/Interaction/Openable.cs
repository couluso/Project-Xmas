using Mowtow.Feel;
using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>
    /// Meuble qui s'ouvre : porte sur charnière (frigo, placard, micro-ondes, casier) ou tiroir qui coulisse.
    /// Le pivot (<see cref="moving"/>) tourne autour de son axe local ou glisse le long d'un décalage local.
    /// Une lumière intérieure peut s'allumer à l'ouverture (frigo).
    /// </summary>
    public class Openable : Interactable
    {
        public enum Kind { Hinge, Slide }

        [SerializeField] private string objectName = "le placard";
        [SerializeField] private Kind kind = Kind.Hinge;
        [Tooltip("Pivot (charnière) ou tiroir à déplacer.")]
        [SerializeField] private Transform moving;
        [SerializeField] private Vector3 hingeAxis = Vector3.up;
        [SerializeField] private float openAngle = 100f;
        [Tooltip("Décalage local du tiroir ouvert.")]
        [SerializeField] private Vector3 slideOffset = new Vector3(0f, 0f, -0.35f);
        [SerializeField] private float openTime = 0.45f;
        [SerializeField] private bool startOpen;

        [Header("Intérieur")]
        [SerializeField] private Light innerLight;
        [Tooltip("Objets visibles seulement porte ouverte (intérieur éclairé...).")]
        [SerializeField] private GameObject[] showWhenOpen;

        [Header("Son")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;

        public bool IsOpen { get; private set; }

        public override string Prompt => (IsOpen ? "Fermer " : "Ouvrir ") + objectName;

        private Quaternion closedRot;
        private Vector3 closedPos;
        private float t;
        private float lightIntensity;

        private void Awake()
        {
            if (moving == null) moving = transform;
            closedRot = moving.localRotation;
            closedPos = moving.localPosition;
            if (innerLight != null) lightIntensity = innerLight.intensity;
            IsOpen = startOpen;
            t = startOpen ? 1f : 0f;
            Apply();
        }

        /// <summary>Revient instantanément à l'état de départ (sans son).</summary>
        public void ResetState()
        {
            IsOpen = startOpen;
            t = startOpen ? 1f : 0f;
            Apply();
        }

        protected override void OnInteract(PlayerInteractor interactor)
        {
            IsOpen = !IsOpen;
            if (source != null)
            {
                var clip = IsOpen ? openClip : closeClip;
                source.pitch = Random.Range(0.93f, 1.07f);
                if (clip != null) source.PlayOneShot(clip, 0.7f);
            }
            CameraShaker.ShakeAll(0.015f);
        }

        private void Update()
        {
            float goal = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(t, goal)) return;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / openTime);
            Apply();
        }

        private void Apply()
        {
            // Ouverture franche puis léger ralenti en fin de course
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (kind == Kind.Hinge) moving.localRotation = closedRot * Quaternion.AngleAxis(openAngle * e, hingeAxis);
            else moving.localPosition = closedPos + slideOffset * e;

            if (innerLight != null)
            {
                innerLight.enabled = t > 0.02f;
                innerLight.intensity = lightIntensity * Mathf.Clamp01(t * 3f);
            }
            if (showWhenOpen != null) foreach (var g in showWhenOpen) if (g != null) g.SetActive(t > 0.02f);
        }
    }
}
