using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>Un comprimé manipulable du pilulier. <see cref="kind"/> indexe les noms de <see cref="PillStation"/>.</summary>
    [RequireComponent(typeof(Collider))]
    public class Pill : MonoBehaviour
    {
        [SerializeField] private int kind;

        public int Kind => kind;
        public int Compartment { get; set; } = -1;
        public Vector3 HomePosition { get; set; }
        public Quaternion HomeRotation { get; set; }
        public Collider Collider { get; private set; }

        private void Awake()
        {
            Collider = GetComponent<Collider>();
            HomePosition = transform.localPosition;
            HomeRotation = transform.localRotation;
        }
    }
}
