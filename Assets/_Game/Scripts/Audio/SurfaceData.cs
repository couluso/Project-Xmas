using UnityEngine;

namespace Mowtow.Audio
{
    /// <summary>Sons d'une surface (béton, carrelage, herbe...).</summary>
    [CreateAssetMenu(menuName = "Mowtow/Surface Data", fileName = "Surface_")]
    public class SurfaceData : ScriptableObject
    {
        public AudioClip[] footstepClips;
        public AudioClip[] landingClips;
        [Range(0f, 1f)] public float volume = 0.6f;
        public Vector2 pitchRange = new Vector2(0.92f, 1.08f);
    }
}
