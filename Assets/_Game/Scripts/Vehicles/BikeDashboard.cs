using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mowtow.Vehicles
{
    /// <summary>Écran TFT de la R7 : vitesse, rapport, barre de régime, shift-light.</summary>
    public class BikeDashboard : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private TMP_Text gearText;
        [SerializeField] private Image rpmFill;
        [SerializeField] private Image shiftLight;
        [SerializeField] private Gradient rpmColors;
        [SerializeField] private float refreshRate = 12f;

        private float timer;
        private float shownRpm;

        private void Update()
        {
            float dt = Time.deltaTime;
            shownRpm = Mathf.Lerp(shownRpm, bike.Rpm, 1f - Mathf.Exp(-18f * dt));
            float n = shownRpm / bike.RedlineRpm;

            if (rpmFill != null)
            {
                rpmFill.fillAmount = n;
                if (rpmColors != null) rpmFill.color = rpmColors.Evaluate(n);
            }

            if (shiftLight != null)
            {
                bool on = bike.Rpm > bike.ShiftUpRpm - 700f && Mathf.Repeat(Time.time * 14f, 1f) > 0.5f;
                Color c = shiftLight.color;
                c.a = on ? 1f : 0.06f;
                shiftLight.color = c;
            }

            timer -= dt;
            if (timer > 0f) return;
            timer = 1f / refreshRate;
            if (speedText != null) speedText.text = Mathf.RoundToInt(bike.SpeedKmh).ToString();
            if (gearText != null) gearText.text = !bike.EngineRunning ? "-" : bike.Speed < 0.5f && bike.Throttle < 0.05f ? "N" : bike.Gear.ToString();
        }
    }
}
