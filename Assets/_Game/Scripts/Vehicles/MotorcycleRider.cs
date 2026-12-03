using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>Gère la montée/descente : bascule entre le joueur à pied et la caméra pilote.</summary>
    public class MotorcycleRider : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private BikeInput input;
        [SerializeField] private EngineAudio engine;
        [Tooltip("Rig caméra pilote (désactivé quand personne n'est dessus).")]
        [SerializeField] private GameObject riderRig;
        [SerializeField] private Transform dismountPoint;
        [SerializeField] private float maxDismountSpeed = 1.5f;

        [Header("Option")]
        [Tooltip("Si assigné, ce joueur est sur la moto au lancement de la scène.")]
        [SerializeField] private GameObject startMountedPlayer;

        public bool IsMounted { get; private set; }

        private GameObject player;
        private float cooldown;

        private void Start()
        {
            if (riderRig != null) riderRig.SetActive(false);
            if (startMountedPlayer != null) Mount(startMountedPlayer);
        }

        public void Mount(GameObject playerObject)
        {
            if (IsMounted || playerObject == null) return;
            player = playerObject;
            player.SetActive(false);
            if (riderRig != null) riderRig.SetActive(true);
            bike.Mounted = true;
            if (engine != null) engine.StartEngine();
            IsMounted = true;
            cooldown = 0.6f;
        }

        public void Dismount()
        {
            if (!IsMounted) return;
            IsMounted = false;
            bike.Mounted = false;
            if (engine != null) engine.StopEngine();
            if (riderRig != null) riderRig.SetActive(false);

            player.SetActive(true);
            Transform p = dismountPoint != null ? dismountPoint : transform;
            float yaw = transform.eulerAngles.y;
            var controller = player.GetComponent<FirstPersonController>();
            if (controller != null) controller.Teleport(p.position, Quaternion.Euler(0f, yaw, 0f));
            var look = player.GetComponent<FirstPersonLook>();
            if (look != null) look.SetRotation(yaw, 10f);
        }

        private void Update()
        {
            if (!IsMounted) return;
            if (cooldown > 0f) { cooldown -= Time.deltaTime; return; }
            if (input.DismountPressed && bike.Speed < maxDismountSpeed) Dismount();
        }
    }
}
