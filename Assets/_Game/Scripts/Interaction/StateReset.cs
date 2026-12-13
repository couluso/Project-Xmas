using Mowtow.Horror;
using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>
    /// Remet dans leur état de départ toutes les portes, placards, tiroirs et interrupteurs sous cet objet
    /// (ex. l'appartement au retour de la clinique). Appelé par un événement (<see cref="ResetAll"/>), dans le noir.
    /// </summary>
    public class StateReset : MonoBehaviour
    {
        public void ResetAll()
        {
            foreach (var o in GetComponentsInChildren<Openable>(true)) o.ResetState();
            foreach (var d in GetComponentsInChildren<Door>(true)) d.ResetState();
            foreach (var s in GetComponentsInChildren<LightSwitch>(true)) s.ResetState();
        }
    }
}
