using System.Collections;
using Mowtow.Horror;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>Change l'objectif affiché (vide = l'efface).</summary>
    public class ObjectiveEvent : HorrorEvent
    {
        [SerializeField, TextArea] private string text = "";

        protected override IEnumerator Perform()
        {
            if (ObjectiveHUD.Current != null) ObjectiveHUD.Current.Set(text);
            yield break;
        }
    }
}
