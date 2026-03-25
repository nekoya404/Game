using UnityEngine;

/// <summary>
/// Scene initialization script
/// Attach this script to an empty GameObject in the scene
/// to automatically create the NetworkManager and GameManager.
///
/// [Usage]
/// 1. Open the scene in Unity Editor.
/// 2. Create an empty GameObject (GameObject > Create Empty).
/// 3. Attach this script to that GameObject.
/// 4. Start the server first, then press the Unity Play button.
/// </summary>
public class SceneSetup : MonoBehaviour
{
    private void Awake()
    {
        // Keep the game loop running even when the window loses focus (maintains background network sync)
        Application.runInBackground = true;

        if (NetworkManager.Instance == null)
        {
            var networkObj = new GameObject("NetworkManager");
            networkObj.AddComponent<NetworkManager>();
        }

        if (FindAnyObjectByType<GameManager>() == null)
        {
            var gameManagerObj = new GameObject("GameManager");
            gameManagerObj.AddComponent<GameManager>();
        }

        if (Camera.main != null)
        {
            Camera.main.backgroundColor = new Color(0.15f, 0.15f, 0.2f);
            Camera.main.orthographic = true;
            Camera.main.orthographicSize = 8f;
        }
    }
}
