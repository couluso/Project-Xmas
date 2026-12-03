using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// Fait monter le stress tant que le joueur est proche (lit 7, couloir noir...).
    /// Plus on est près, plus ça monte ; on peut exiger qu'il regarde la source.
    /// </summary>
    public class StressSource : MonoBehaviour
    {
        [SerializeField] private float radius = 3f;
        [Tooltip("Stress ajouté par seconde, au plus près.")]
        [SerializeField] private float stressPerSecond = 0.06f;
        [SerializeField] private bool requireLook;
        [SerializeField] private float lookAngle = 35f;
        [Tooltip("Ne compte que si ce néon est éteint (vide = toujours).")]
        [SerializeField] private World.NeonLight onlyWhenDark;

        private Transform viewer;

        private void Update()
        {
            var sm = StressManager.Current;
            if (sm == null) return;
            if (viewer == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                viewer = cam.transform;
            }
            if (onlyWhenDark != null && onlyWhenDark.IsOn) return;

            Vector3 to = transform.position - viewer.position;
            float d = to.magnitude;
            if (d > radius) return;
            if (requireLook && Vector3.Angle(viewer.forward, to) > lookAngle) return;

            float k = 1f - d / radius;
            sm.Add(stressPerSecond * k * k * Time.deltaTime);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.1f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
