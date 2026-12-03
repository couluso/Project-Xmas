using System.Collections;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>Une porte qui bouge toute seule : claque, se ferme lentement, s'ouvre, se verrouille.</summary>
    public class DoorEvent : HorrorEvent
    {
        public enum Action { Slam, SlowClose, Open, Lock, Unlock }

        [SerializeField] private Door door;
        [SerializeField] private Action action = Action.Slam;
        [Tooltip("Verrouiller la porte après l'avoir fermée.")]
        [SerializeField] private bool lockAfter;

        protected override IEnumerator Perform()
        {
            if (door == null) yield break;
            switch (action)
            {
                case Action.Slam: door.Slam(); break;
                case Action.SlowClose: door.Close(); break;
                case Action.Open: door.Unlock(); door.Open(); break;
                case Action.Lock: door.Lock(); break;
                case Action.Unlock: door.Unlock(); break;
            }
            if (lockAfter && (action == Action.Slam || action == Action.SlowClose)) door.Lock();
            yield return new WaitForSeconds(0.5f);
        }
    }
}
