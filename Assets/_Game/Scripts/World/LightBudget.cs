using System.Collections.Generic;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Budget d'ombres : seules les quelques lampes les plus proches de la caméra gardent leurs ombres
    /// temps réel (une lampe ponctuelle ombrée coûte 6 rendus de la scène par image).
    /// Les autres éclairent toujours, sans ombre. Le phare de la moto et la lune ne sont pas concernés.
    /// </summary>
    public class LightBudget : MonoBehaviour
    {
        [Tooltip("Nombre de lampes ombrées en même temps.")]
        [SerializeField] private int maxShadowed = 3;
        [Tooltip("Au-delà de cette distance (m), une lampe n'a jamais d'ombre.")]
        [SerializeField] private float shadowRange = 14f;
        [Tooltip("Intervalle entre deux mises à jour (s).")]
        [SerializeField] private float interval = 0.2f;
        [Tooltip("Lampes à ignorer (phare, lampe torche...) : leurs ombres ne sont jamais touchées.")]
        [SerializeField] private Light[] ignore;

        private readonly List<(Light light, LightShadows shadows)> managed = new();
        private readonly List<(float dist, int index)> order = new();
        private float timer;

        private void Start()
        {
            var skip = new HashSet<Light>(ignore ?? new Light[0]);
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type == LightType.Directional || l.shadows == LightShadows.None || skip.Contains(l)) continue;
                managed.Add((l, l.shadows));
                l.shadows = LightShadows.None;
            }
            Refresh();
        }

        private void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f) Refresh();
        }

        private void Refresh()
        {
            timer = interval;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;

            order.Clear();
            for (int i = 0; i < managed.Count; i++)
            {
                var l = managed[i].light;
                if (l == null || !l.isActiveAndEnabled) continue;
                float d = Vector3.Distance(eye, l.transform.position);
                if (d < shadowRange + l.range * 0.5f) order.Add((d, i));
            }
            order.Sort((a, b) => a.dist.CompareTo(b.dist));

            for (int i = 0; i < managed.Count; i++)
                if (managed[i].light != null) managed[i].light.shadows = LightShadows.None;
            for (int k = 0; k < order.Count && k < maxShadowed; k++)
            {
                var (light, shadows) = managed[order[k].index];
                light.shadows = shadows;
            }
        }
    }
}
