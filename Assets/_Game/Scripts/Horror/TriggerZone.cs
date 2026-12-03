using Mowtow.Vehicles;
using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Horror
{
    /// <summary>
    /// Zone (BoxCollider en trigger) qui déclenche des <see cref="HorrorEvent"/> quand le joueur y entre.
    /// Option « regard » : n'attendre que le joueur regarde (ou NE regarde PAS) un point précis,
    /// pour qu'un événement arrive dans son dos ou juste sous ses yeux.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class TriggerZone : MonoBehaviour
    {
        public enum LookCondition { None, LookingAt, LookingAway }

        [SerializeField] private string playerTag = "Player";
        [Tooltip("Se déclenche aussi quand la joueuse passe à moto.")]
        [SerializeField] private bool detectBike = true;
        [SerializeField] private bool once = true;

        [Header("Condition de regard (facultatif)")]
        [SerializeField] private LookCondition look = LookCondition.None;
        [SerializeField] private Transform lookTarget;
        [Tooltip("Demi-angle du cône de regard (degrés).")]
        [SerializeField] private float lookAngle = 25f;

        [Header("Effets")]
        [SerializeField] private HorrorEvent[] events;
        [SerializeField] private UnityEvent onTriggered;

        public bool HasFired { get; private set; }

        private Transform viewer;

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            // Invisible pour le regard du joueur (sinon la zone masquerait les objets interactifs)
            gameObject.layer = IgnoreRaycastLayer;
        }

        private const int IgnoreRaycastLayer = 2;

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;
            var cam = other.GetComponentInChildren<Camera>();
            viewer = cam != null ? cam.transform : other.transform;
            TryFire();
        }

        private void OnTriggerStay(Collider other)
        {
            if (look != LookCondition.None && viewer != null && IsPlayer(other)) TryFire();
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other)) viewer = null;
        }

        private bool IsPlayer(Collider other)
        {
            if (other.CompareTag(playerTag)) return true;
            if (!detectBike || other.attachedRigidbody == null) return false;
            var rider = other.attachedRigidbody.GetComponent<MotorcycleRider>();
            return rider != null && rider.IsMounted;
        }

        private void TryFire()
        {
            if (once && HasFired) return;
            if (!LookSatisfied()) return;
            Fire();
        }

        [ContextMenu("Déclencher")]
        public void Fire()
        {
            HasFired = true;
            if (events != null)
                foreach (var e in events)
                    if (e != null) e.Play();
            onTriggered?.Invoke();
            // Non répétable : on attend une nouvelle entrée pour rejouer
            if (!once) viewer = null;
        }

        public void ResetZone() => HasFired = false;

        private bool LookSatisfied()
        {
            if (look == LookCondition.None || lookTarget == null || viewer == null) return true;
            Vector3 to = lookTarget.position - viewer.position;
            bool looking = Vector3.Angle(viewer.forward, to) < lookAngle;
            return look == LookCondition.LookingAt ? looking : !looking;
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = HasFired ? new Color(0.4f, 0.4f, 0.4f, 0.15f) : new Color(0.8f, 0.1f, 0.1f, 0.18f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
            if (lookTarget != null && look != LookCondition.None)
            {
                Gizmos.color = look == LookCondition.LookingAt ? Color.yellow : Color.magenta;
                Gizmos.DrawLine(transform.position, lookTarget.position);
            }
        }
    }
}
