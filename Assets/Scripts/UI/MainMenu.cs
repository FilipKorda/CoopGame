using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>
    /// Actions of the title screen (MainMenu scene). The 3D menu (<see cref="MainMenu3D"/>) calls <see cref="QuitGame"/>;
    /// the party (invite, join, ready, new game) is the scene's own party panel (<see cref="MenuParty3D"/>) with the
    /// NetworkManager in this scene. <see cref="StartAdventure"/> / <see cref="InviteFriend"/> still open the old lobby of
    /// the Bootstrap scene (only the switched-off uGUI title screen uses them).
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Tooltip("Scene with the NetworkManager and the LobbyCanvas (must be in the Build Settings).")]
        [SerializeField] string lobbySceneName = "Bootstrap";

        /// <summary>Button "Graj we dwoje (co-op)" / "Zacznij przygodę": the lobby menu (create or join a lobby).</summary>
        public void StartAdventure() => SceneManager.LoadScene(lobbySceneName);

        /// <summary>Button "Zaproś znajomego": the lobby menu, which creates a lobby at once and shows its code to send.</summary>
        public void InviteFriend()
        {
            LobbyMenu.CreateLobbyOnStart = true;
            SceneManager.LoadScene(lobbySceneName);
        }

        /// <summary>Button "Wyjść".</summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
