using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MayhemVR
{
    /// <summary>Persistent scene shuttle. Apache Strike is its own scene so it never disturbs the lobby's
    /// networking objects, but the lobby game is kept dormant and restored when the pilot returns.</summary>
    public sealed class ApacheStrikeLauncher : MonoBehaviour
    {
        public const string ApacheScenePath = "Assets/Scenes/ApacheStrike.unity";
        static ApacheStrikeLauncher instance;
        MayhemGame game;

        public static void Launch(MayhemGame lobbyGame)
        {
            if (instance != null) return;
            var go = new GameObject("Apache Strike scene loader");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ApacheStrikeLauncher>();
            instance.game = lobbyGame;
            instance.StartCoroutine(instance.LoadApache());
        }

        public static void ReturnToLobby()
        {
            if (instance == null)
            {
                var go = new GameObject("Apache Strike scene loader");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ApacheStrikeLauncher>();
            }
            instance.StartCoroutine(instance.LoadLobby());
        }

        IEnumerator LoadApache()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (game != null) game.gameObject.SetActive(false);
            var operation = SceneManager.LoadSceneAsync(ApacheScenePath, LoadSceneMode.Single);
            if (operation == null)
            {
                Debug.LogError("Apache Strike: scene missing from Build Settings: " + ApacheScenePath);
                if (game != null) game.gameObject.SetActive(true);
                Destroy(gameObject);
                instance = null;
                yield break;
            }
            yield return operation;
        }

        IEnumerator LoadLobby()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            var operation = SceneManager.LoadSceneAsync(MayhemGame.LobbyScenePath, LoadSceneMode.Single);
            if (operation != null) yield return operation;
            var lobby = game;
            if (lobby == null) lobby = Object.FindAnyObjectByType<MayhemGame>(FindObjectsInactive.Include);
            bool created = false;
            if (lobby == null)
            {
                var go = new GameObject("Alien Missions");
                lobby = go.AddComponent<MayhemGame>();
                created = true;
            }
            if (!lobby.gameObject.activeSelf) lobby.gameObject.SetActive(true);
            if (created) yield return null;
            lobby.ReturnFromApache();
            Destroy(gameObject);
            instance = null;
        }
    }
}
