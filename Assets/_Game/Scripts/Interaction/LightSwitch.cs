using Mowtow.Feel;
using Mowtow.World;
using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>Interrupteur mural qui allume/éteint des néons.</summary>
    public class LightSwitch : Interactable
    {
        [SerializeField] private NeonLight[] targets;
        [SerializeField] private bool isOn = true;
        [SerializeField] private string turnOnPrompt = "Allumer";
        [SerializeField] private string turnOffPrompt = "Éteindre";

        [Header("Feedback")]
        [SerializeField] private Transform lever;
        [SerializeField] private float leverAngle = 22f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private PunchScale punch;

        public override string Prompt => isOn ? turnOffPrompt : turnOnPrompt;

        private bool startOn;

        private void Awake() => startOn = isOn;

        private void Start() => Apply(true);

        public void ResetState()
        {
            isOn = startOn;
            Apply(true);
        }

        protected override void OnInteract(PlayerInteractor interactor)
        {
            isOn = !isOn;
            Apply(false);
            if (audioSource != null && clickClip != null)
            {
                audioSource.pitch = Random.Range(0.95f, 1.05f);
                audioSource.PlayOneShot(clickClip);
            }
            if (punch != null) punch.Punch(0.12f);
            CameraShaker.ShakeAll(0.05f);
        }

        private void Apply(bool instant)
        {
            if (lever != null) lever.localRotation = Quaternion.Euler(isOn ? -leverAngle : leverAngle, 0f, 0f);
            if (targets == null) return;
            foreach (NeonLight t in targets)
            {
                if (t == null) continue;
                if (instant) t.SetOnInstant(isOn);
                else t.SetOn(isOn);
            }
        }
    }
}
