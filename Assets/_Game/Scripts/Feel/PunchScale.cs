using UnityEngine;

namespace Mowtow.Feel
{
    /// <summary>Petit "pop" d'échelle à ressort, pour donner du retour à un objet qu'on touche.</summary>
    public class PunchScale : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float stiffness = 260f;
        [SerializeField] private float damping = 14f;
        [SerializeField] private float defaultAmount = 0.15f;

        private Vector3 baseScale;
        private float pos;
        private float vel;

        private void Awake()
        {
            if (target == null) target = transform;
            baseScale = target.localScale;
        }

        public void Punch() => Punch(defaultAmount);
        public void Punch(float amount) => vel += amount * 20f;

        private void Update()
        {
            if (Mathf.Abs(pos) < 0.0001f && Mathf.Abs(vel) < 0.0001f) return;
            float dt = Time.deltaTime;
            float accel = -stiffness * pos - damping * vel;
            vel += accel * dt;
            pos += vel * dt;
            target.localScale = baseScale * (1f + pos);
        }
    }
}
