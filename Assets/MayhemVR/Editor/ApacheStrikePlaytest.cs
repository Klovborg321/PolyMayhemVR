#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MayhemVR.EditorTools
{
    /// <summary>Batch-mode entry point. The game itself runs a short self test when Unity is launched
    /// with -apacheSelfTest and exits the editor when it has finished.</summary>
    public static class ApacheStrikePlaytest
    {
        public static void Run()
        {
            Debug.Log("APACHE-PLAYTEST: opening scene and entering play mode");
            EditorSceneManager.OpenScene("Assets/Scenes/ApacheStrike.unity");
            EditorApplication.isPlaying = true;
        }

        public static void RunLobby()
        {
            Debug.Log("APACHE-LOBBYTEST: opening lobby and entering play mode");
            EditorSceneManager.OpenScene(MayhemGame.LobbyScenePath);
            EditorApplication.isPlaying = true;
        }
    }
}
#endif
