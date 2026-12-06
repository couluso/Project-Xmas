using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Variantes d'apparence d'un corps de patient(e) : blouse d'hôpital, cheveux, teint.
    /// Le tirage (NightRoster) choisit un indice ; le même indice donne la même personne couchée et assise.
    /// </summary>
    public class PatientLook : MonoBehaviour
    {
        [Tooltip("Matériau d'origine du corps (remplacé par la variante).")]
        [SerializeField] private Material baseMaterial;
        [SerializeField] private Material[] looks;
        [Tooltip("Variantes aux cheveux gris : pour les patient(e)s âgé(e)s.")]
        [SerializeField] private bool[] aged;

        public int Count => looks != null ? looks.Length : 0;
        public Material BaseMaterial => baseMaterial;

        /// <summary>Matériau de la variante (indice hors limites : celui d'origine).</summary>
        public Material Get(int index) => looks != null && index >= 0 && index < looks.Length ? looks[index] : baseMaterial;

        public bool IsAged(int index) => aged != null && index >= 0 && index < aged.Length && aged[index];

        public void Apply(int index)
        {
            if (looks == null || looks.Length == 0) return;
            var mat = index >= 0 && index < looks.Length ? looks[index] : baseMaterial;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var current = r.sharedMaterial;
                if (current == baseMaterial || System.Array.IndexOf(looks, current) >= 0) r.sharedMaterial = mat;
            }
        }
    }
}
