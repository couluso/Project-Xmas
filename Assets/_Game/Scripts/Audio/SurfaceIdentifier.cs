using UnityEngine;

namespace Mowtow.Audio
{
    /// <summary>À poser sur un sol (ou son parent) pour définir le son des pas dessus.</summary>
    public class SurfaceIdentifier : MonoBehaviour
    {
        [SerializeField] private SurfaceData surface;
        public SurfaceData Surface => surface;
    }
}
