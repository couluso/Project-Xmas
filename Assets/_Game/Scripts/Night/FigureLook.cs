using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Silhouette debout (patiente, femme de la route) : la tête suit la caméra, dans la limite d'un cou humain.
    /// Les os sont tournés autour de leur pose de repos, jamais à sa place.
    /// </summary>
    public class FigureLook : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField, Range(0f, 1f)] private float weight = 1f;
        [SerializeField] private float maxAngle = 75f;
        [SerializeField] private float speed = 6f;
        [Tooltip("Penche la tête sur le côté (degrés) : un peu dérangeant.")]
        [SerializeField] private float tilt = 8f;

        public float Weight { get => weight; set => weight = Mathf.Clamp01(value); }

        private Quaternion rest;

        private void Awake()
        {
            if (head != null) rest = head.localRotation;
        }

        private void OnEnable()
        {
            if (head != null) head.localRotation = rest;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (head == null || cam == null) return;
            Quaternion restWorld = head.parent.rotation * rest;
            Vector3 to = cam.transform.position - head.position;
            Quaternion turn = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(transform.forward, Vector3.up));
            float angle = Quaternion.Angle(Quaternion.identity, turn);
            if (angle > maxAngle) turn = Quaternion.Slerp(Quaternion.identity, turn, maxAngle / angle);
            turn = Quaternion.AngleAxis(tilt, to.normalized) * turn;
            Quaternion want = Quaternion.Slerp(restWorld, turn * restWorld, weight);
            head.rotation = Quaternion.Slerp(head.rotation, want, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }
    }
}
