using System.Collections;
using Mowtow.Horror;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>Un message arrive sur le téléphone (vibration + notification), ou la joueuse en envoie un.</summary>
    public class PhoneMessageEvent : HorrorEvent
    {
        [SerializeField] private string contact = "Inconnu";
        [SerializeField, TextArea] private string text;
        [Tooltip("Message envoyé par la joueuse (bulle à droite, pas de vibration).")]
        [SerializeField] private bool fromMe;
        [SerializeField] private bool notify = true;

        protected override IEnumerator Perform()
        {
            if (Phone.Current != null) Phone.Current.Receive(contact, text, fromMe, notify);
            yield break;
        }
    }
}
