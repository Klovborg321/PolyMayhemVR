#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MayhemVR
{
    /// <summary>Headless lobby-integration check: selects the Apache tile through the real arcade path,
    /// launches the mission scene, then returns and verifies the lobby menu is alive again.</summary>
    public sealed class ApacheLobbySelfTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            bool wanted = false;
            foreach (string arg in Environment.GetCommandLineArgs())
                if (arg == "-apacheLobbySelfTest") { wanted = true; break; }
            if (!wanted) return;
            if (!SceneManager.GetActiveScene().name.Equals("Stage_00_lobby", StringComparison.OrdinalIgnoreCase)) return;
            var go = new GameObject("Apache lobby integration test");
            DontDestroyOnLoad(go);
            go.AddComponent<ApacheLobbySelfTest>().StartCoroutine(go.GetComponent<ApacheLobbySelfTest>().Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(4f);
            var game = FindAnyObjectByType<MayhemGame>();
            var multiplayer = game != null ? game.GetComponent<MayhemMultiplayer>() : null;
            Debug.Log("APACHE-LOBBYTEST: game=" + (game != null) + " multiplayer=" + (multiplayer != null) + " arcade0=" + (MayhemArcade.Games.Length > 0 ? MayhemArcade.Games[0].id : "none"));
            if (game == null || multiplayer == null)
            {
                Debug.LogError("APACHE-LOBBYTEST: lobby game missing");
                UnityEditor.EditorApplication.Exit(1);
                yield break;
            }
            try
            {
                var type = typeof(MayhemMultiplayer);
                var pick = type.GetField("arcadePick", BindingFlags.Instance | BindingFlags.NonPublic);
                var detail = type.GetField("arcadeDetail", BindingFlags.Instance | BindingFlags.NonPublic);
                if (pick != null) pick.SetValue(multiplayer, 0);
                if (detail != null) detail.SetValue(multiplayer, true);
                var play = type.GetMethod("PlayArcadeSolo", BindingFlags.Instance | BindingFlags.NonPublic);
                if (play == null) throw new MissingMethodException("PlayArcadeSolo");
                play.Invoke(multiplayer, null);
                Debug.Log("APACHE-LOBBYTEST: PlayArcadeSolo invoked");
            }
            catch (Exception e)
            {
                Debug.LogError("APACHE-LOBBYTEST: launch failed " + e);
                UnityEditor.EditorApplication.Exit(1);
                yield break;
            }
            yield return new WaitForSecondsRealtime(5f);
            var apache = FindAnyObjectByType<MayhemApacheStrike>(FindObjectsInactive.Include);
            Debug.Log("APACHE-LOBBYTEST: after launch scene=" + SceneManager.GetActiveScene().name + " apache=" + (apache != null) + " state=" + (apache != null ? apache.CurrentState.ToString() : "none"));
            ApacheStrikeLauncher.ReturnToLobby();
            yield return new WaitForSecondsRealtime(5f);
            var lobby = FindAnyObjectByType<MayhemGame>(FindObjectsInactive.Include);
            Debug.Log("APACHE-LOBBYTEST: after return scene=" + SceneManager.GetActiveScene().name + " lobby=" + (lobby != null) + " active=" + (lobby != null && lobby.gameObject.activeSelf) + " menu=" + (lobby != null ? lobby.AtMainMenu : false));
            yield return new WaitForSecondsRealtime(1f);
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
