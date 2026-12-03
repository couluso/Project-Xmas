using System.Collections;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>Un son posé dans le monde (coups contre un mur, pas dans le couloir...), éventuellement répété.</summary>
    public class SoundEvent : HorrorEvent
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private int repeat = 1;
        [SerializeField] private Vector2 interval = new Vector2(0.4f, 0.7f);
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        protected override IEnumerator Perform()
        {
            if (source == null || clips == null || clips.Length == 0) yield break;
            for (int i = 0; i < Mathf.Max(1, repeat); i++)
            {
                source.pitch = Random.Range(0.93f, 1.05f);
                source.PlayOneShot(clips[Random.Range(0, clips.Length)], volume);
                if (i < repeat - 1) yield return new WaitForSeconds(Random.Range(interval.x, interval.y));
            }
        }
    }
}
