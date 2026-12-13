using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Drap qu'on rabat vers les pieds pour dégager le torse (auscultation, ECG), puis qu'on remonte.
    /// Le drap est tassé vers le pied de lit : la partie posée sur le corps suit son os racine (mis à l'échelle),
    /// celle qui respire suit l'os de poitrine (déplacé d'autant).
    /// </summary>
    public class SheetFold : MonoBehaviour
    {
        [Tooltip("Os de poitrine du drap (il se soulève à la respiration).")]
        [SerializeField] private Transform chest;
        [Tooltip("Abscisse du pied du drap, dans le repère du parent (elle ne bouge pas).")]
        [SerializeField] private float pivotX = -0.985f;
        [Tooltip("Longueur restante une fois rabattu (1 = drap en place).")]
        [SerializeField, Range(0.3f, 1f)] private float foldedScale = 0.8f;
        [SerializeField] private float duration = 0.6f;

        private Vector3 basePos, baseScale, chestPos;
        private float t, target;
        private bool ready;

        public bool Folded => target > 0.5f;

        private void Awake() => Init();

        private void Init()
        {
            if (ready) return;
            ready = true;
            basePos = transform.localPosition;
            baseScale = transform.localScale;
            if (chest != null) chestPos = chest.localPosition;
        }

        public void SetFolded(bool folded)
        {
            Init();
            target = folded ? 1f : 0f;
            enabled = true;
        }

        private void Update()
        {
            t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.01f, duration));
            float e = t * t * (3f - 2f * t);
            float k = Mathf.Lerp(1f, foldedScale, e);
            var p = basePos;
            p.x = pivotX + (basePos.x - pivotX) * k;
            p.y = basePos.y + 0.01f * e; // il se tasse un peu en épaisseur
            transform.localPosition = p;
            transform.localScale = new Vector3(baseScale.x * k, baseScale.y, baseScale.z);
            if (chest != null)
            {
                var c = chestPos;
                c.x = pivotX + (chestPos.x - pivotX) * k;
                chest.localPosition = c;
            }
            if (Mathf.Approximately(t, target)) enabled = false;
        }
    }
}
