using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mowtow.Night
{
    /// <summary>
    /// Numéro de la nuit jouée dans cette scène (une scène par nuit : Night01 à Night06) et progression sauvegardée :
    /// atteindre une nuit l'enregistre, le menu principal propose de la reprendre.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class NightState : MonoBehaviour
    {
        public const int LastNight = 6;
        public const string MenuScene = "Menu";
        private const string SaveKey = "mowtow.nuit";

        [SerializeField, Range(1, LastNight)] private int night = 1;

        public static NightState Current { get; private set; }
        /// <summary>Nuit en cours (1 hors des scènes de nuit).</summary>
        public static int Number => Current != null ? Current.night : 1;

        /// <summary>Dernière nuit atteinte (1 = nouvelle partie).</summary>
        public static int Reached => Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 1), 1, LastNight);

        public static string SceneOf(int n) => $"Night{n:00}";

        public static void Save(int n)
        {
            PlayerPrefs.SetInt(SaveKey, Mathf.Clamp(n, 1, LastNight));
            PlayerPrefs.Save();
        }

        private void Awake()
        {
            Current = this;
            if (night > Reached) Save(night);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>
        /// Charge une scène en arrière-plan sans l'activer : l'activer plus tard (quand l'écran est noir) ne prend
        /// alors qu'un instant, pas d'écran de chargement.
        /// </summary>
        public static AsyncOperation Preload(string scene)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene)) return null;
            var op = SceneManager.LoadSceneAsync(scene);
            op.allowSceneActivation = false;
            return op;
        }

        /// <summary>Attend que le préchargement soit prêt puis bascule sur la scène.</summary>
        public static IEnumerator Activate(AsyncOperation op)
        {
            if (op == null) yield break;
            while (op.progress < 0.9f) yield return null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            op.allowSceneActivation = true;
        }

        public static void LoadNight(int n)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneOf(Mathf.Clamp(n, 1, LastNight)));
        }

        public static void LoadMenu()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (Application.CanStreamedLevelBeLoaded(MenuScene)) SceneManager.LoadScene(MenuScene);
        }

        public static void RestartNight() => LoadNight(Number);

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
