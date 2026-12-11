using UnityEngine;

namespace MayhemVR
{
    public sealed partial class MayhemGame
    {
        /// <summary>Called after the Apache Strike scene hands control back to the persistent lobby game.</summary>
        public void ReturnFromApache()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            networkClient = false;
            returnMenuRequested = false;
            stageLoading = false;
            loadingPath = "";
            ++prepareVersion;
            phase = Phase.Menu;
            if (player != null)
            {
                player.gameObject.SetActive(true);
                player.ResetPose();
                player.InputBlocked = false;
                player.MovementEnabled = InLobbyScene;
                player.ShootingEnabled = false;
                player.SetSelectorMode(false);
                player.SetPaddleMode(false);
                if (InLobbyScene)
                {
                    var board = FindAnyObjectByType<MayhemLobbyBillboard>();
                    if (board != null && board.playerSpawn != null)
                        player.Teleport(board.playerSpawn.position, board.playerSpawn.eulerAngles.y);
                }
            }
            if (multiplayer != null)
            {
                multiplayer.SetResultsPointer(false);
                multiplayer.ShowMenu();
            }
            SetSound(true);
        }
    }
}
