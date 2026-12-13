using System.Collections;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Regard forcé : la joueuse est figée et sa caméra est tournée vers une cible (visage) pendant un instant,
    /// à pied comme pendant un soin. Au relâchement, le regard reste là où il a été amené (pas de saut).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class GazeLock : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private FirstPersonLook look;
        [SerializeField] private PlayerInteractor interactor;

        public static GazeLock Current { get; private set; }
        public bool Active => weight > 0f;

        private Transform target;
        private float weight;
        private Transform cam;
        private Quaternion camLocal;

        private void Awake() => Current = this;

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Fige la joueuse et tourne son regard vers la cible : entrée, maintien, sortie (secondes).</summary>
        public IEnumerator Hold(Transform lookAt, float blendIn, float hold, float blendOut)
        {
            if (lookAt == null) yield break;
            var c = Camera.main;
            if (c == null) yield break;
            cam = c.transform;
            camLocal = cam.localRotation;
            target = lookAt;
            Lock(true);
            for (float t = 0f; t < blendIn; t += Time.deltaTime) { weight = Mathf.SmoothStep(0f, 1f, t / blendIn); yield return null; }
            weight = 1f;
            yield return new WaitForSeconds(hold);
            // Le regard reste où il est : on y ramène la caméra du joueur, puis on rend la main
            Vector3 f = cam.forward;
            if (look != null && CareStationIdle())
            {
                look.SetRotation(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg);
                Lock(false);
                yield return null; // le regard du joueur s'applique, la caméra garde la pose forcée cette frame-là
                weight = 0f;
                cam.localRotation = camLocal;
            }
            else
            {
                for (float t = 0f; t < blendOut; t += Time.deltaTime) { weight = 1f - Mathf.SmoothStep(0f, 1f, t / blendOut); yield return null; }
                weight = 0f;
            }
            target = null;
            Lock(false);
        }

        // Pendant un soin, c'est le poste qui tient la caméra : on relâche en douceur au lieu de recaler le regard
        private static bool CareStationIdle() => Care.CareStation.ActiveSessions == 0;

        private void Lock(bool value)
        {
            if (player != null) player.MovementLocked = value;
            if (look != null) look.LookLocked = value;
            if (interactor != null) interactor.Locked = value;
        }

        private void LateUpdate()
        {
            if (weight <= 0f || target == null || cam == null) return;
            Quaternion want = Quaternion.LookRotation(target.position - cam.position, Vector3.up);
            cam.rotation = Quaternion.Slerp(cam.rotation, want, weight);
        }
    }
}
