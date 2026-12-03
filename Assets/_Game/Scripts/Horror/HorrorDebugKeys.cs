using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mowtow.Horror
{
    /// <summary>
    /// Outil de test : touches F1…F8 qui jouent des événements, et +/- pour le stress.
    /// À ne poser que dans les scènes de test. Affiche le stress en haut à gauche.
    /// </summary>
    public class HorrorDebugKeys : MonoBehaviour
    {
        [Serializable]
        private struct Binding
        {
            public Key key;
            public HorrorEvent horrorEvent;
        }

        [SerializeField] private Binding[] bindings;
        [SerializeField] private bool showOverlay = true;

        private GUIStyle style;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (bindings != null)
                foreach (var b in bindings)
                    if (b.horrorEvent != null && kb[b.key].wasPressedThisFrame)
                    {
                        b.horrorEvent.ResetEvent();
                        b.horrorEvent.Play();
                    }

            var sm = StressManager.Current;
            if (sm == null) return;
            if (kb[Key.NumpadPlus].wasPressedThisFrame || kb[Key.Equals].wasPressedThisFrame) sm.Add(0.2f);
            if (kb[Key.NumpadMinus].wasPressedThisFrame || kb[Key.Minus].wasPressedThisFrame) sm.Add(-0.2f);
        }

        private void OnGUI()
        {
            if (!showOverlay) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 11, normal = { textColor = new Color(1f, 1f, 1f, 0.55f) } };
            var sm = StressManager.Current;
            string text = sm != null ? $"STRESS  {sm.Value:0.00}  (cible {sm.Target:0.00}, base {sm.Baseline:0.00})   [+/-]" : "Pas de StressManager";
            if (bindings != null)
                foreach (var b in bindings)
                    if (b.horrorEvent != null) text += $"\n[{b.key}]  {b.horrorEvent.name}";
            GUI.Label(new Rect(12, 10, 700, 400), text, style);
        }
    }
}
