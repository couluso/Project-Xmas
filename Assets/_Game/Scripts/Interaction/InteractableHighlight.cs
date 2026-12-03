using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>Fait "respirer" la couleur des renderers quand l'objet est regardé.</summary>
    [RequireComponent(typeof(Interactable))]
    public class InteractableHighlight : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer[] renderers;
        [SerializeField] private float brighten = 0.35f;
        [SerializeField] private float pulseSpeed = 4f;
        [SerializeField] private float fadeSpeed = 10f;

        private Interactable interactable;
        private static readonly int GltfColorId = Shader.PropertyToID("baseColorFactor");

        private Color[] baseColors;
        private int[] colorIds;
        private MaterialPropertyBlock block;
        private float amount;

        private void Awake()
        {
            interactable = GetComponent<Interactable>();
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            baseColors = new Color[renderers.Length];
            colorIds = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;
                // Matériaux URP (_BaseColor) ou glTF (baseColorFactor)
                colorIds[i] = m != null && !m.HasProperty(BaseColorId) && m.HasProperty(GltfColorId) ? GltfColorId : BaseColorId;
                baseColors[i] = m != null && m.HasProperty(colorIds[i]) ? m.GetColor(colorIds[i]) : Color.white;
            }
        }

        private void Update()
        {
            float target = interactable.IsFocused ? 1f : 0f;
            if (Mathf.Approximately(amount, target) && target == 0f) return;
            amount = Mathf.MoveTowards(amount, target, fadeSpeed * Time.deltaTime);

            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * pulseSpeed);
            float k = 1f + brighten * amount * pulse;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].GetPropertyBlock(block);
                Color c = baseColors[i] * k;
                c.a = baseColors[i].a;
                block.SetColor(colorIds[i], c);
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
