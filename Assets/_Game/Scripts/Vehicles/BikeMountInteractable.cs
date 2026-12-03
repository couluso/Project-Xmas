using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>Permet de monter sur la moto en la regardant.</summary>
    public class BikeMountInteractable : Interactable
    {
        [SerializeField] private MotorcycleRider rider;

        public override bool CanInteract(PlayerInteractor interactor) => base.CanInteract(interactor) && !rider.IsMounted;

        protected override void OnInteract(PlayerInteractor interactor)
        {
            var controller = interactor.GetComponentInParent<FirstPersonController>();
            if (controller != null) rider.Mount(controller.gameObject);
        }
    }
}
