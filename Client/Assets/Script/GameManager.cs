using System.Collections.Generic;
using UnityEngine;
using GameProto;

/// <summary>
/// Game Manager
/// Handles network events and creates/manages player objects.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Player color settings by ID (index 0 = Player 1, index 1 = Player 2, ...)")]
    [SerializeField]
    private Color[] playerColors = new Color[]
    {
        new Color(1f, 0.3f, 0.3f),   // Player 1: Red
        new Color(0.2f, 0.6f, 1f),   // Player 2: Blue
    };

    [Header("UI")]
    [SerializeField] private bool showConnectionUI = true;

    private GameObject _localPlayer;
    private readonly Dictionary<int, GameObject> _remotePlayers = new Dictionary<int, GameObject>();
    private bool _isJoined = false;

    private void Start()
    {
        NetworkManager.Instance.OnJoinResult += HandleJoinResult;
        NetworkManager.Instance.OnGameStateReceived += HandleGameState;
        NetworkManager.Instance.OnPlayerLeft += HandlePlayerLeft;

        NetworkManager.Instance.Connect();
    }

    private void HandleJoinResult(int playerId, bool success, string message)
    {
        Debug.Log($"[Game] Join result: ID={playerId}, Success={success}, Message={message}");

        if (success)
        {
            _isJoined = true;

            // Create local player (apply color based on player ID)
            _localPlayer = CreatePlayerObject(playerId, GetPlayerColor(playerId));
            _localPlayer.AddComponent<PlayerController>();

            Debug.Log($"[Game] Joined the game as Player {playerId}!");
        }
        else
        {
            Debug.LogError($"[Game] Join failed: {message}");
        }
    }

    private void HandleGameState(S2C_GameState gameState)
    {
        foreach (var player in gameState.Players)
        {
            // ── Local player: correct to server-authoritative position ──────────────────────
            if (player.PlayerId == NetworkManager.Instance.MyPlayerId)
            {
                if (_localPlayer != null)
                {
                    var controller = _localPlayer.GetComponent<PlayerController>();
                    controller.ApplyServerState(player.Position.X, player.Position.Y);
                }
                continue;
            }

            if (!_remotePlayers.TryGetValue(player.PlayerId, out var remoteObj))
            {
                remoteObj = CreatePlayerObject(player.PlayerId, GetPlayerColor(player.PlayerId));
                remoteObj.AddComponent<RemotePlayerController>();
                _remotePlayers[player.PlayerId] = remoteObj;
            }

            // Add remote player position snapshot (snapshot interpolation buffer)
            var remoteController = remoteObj.GetComponent<RemotePlayerController>();
            remoteController.AddSnapshot(player.Position.X, player.Position.Y);
        }
    }

    private void HandlePlayerLeft(int playerId)
    {
        Debug.Log($"[Game] Player {playerId} has left.");

        if (_remotePlayers.TryGetValue(playerId, out var obj))
        {
            Destroy(obj);
            _remotePlayers.Remove(playerId);
        }
    }

    /// <summary>
    /// Returns a fixed color corresponding to the given player ID.
    /// </summary>
    private Color GetPlayerColor(int playerId)
    {
        // Player IDs start from 1, so adjust index
        int index = playerId - 1;
        if (index >= 0 && index < playerColors.Length)
            return playerColors[index];

        // Generate a consistent hash-based color if no predefined color exists
        Random.State prevState = Random.state;
        Random.InitState(playerId);
        Color color = new Color(Random.value, Random.value, Random.value);
        Random.state = prevState;
        return color;
    }

    /// <summary>
    /// Creates a solid-colored square player object.
    /// </summary>
    private GameObject CreatePlayerObject(int playerId, Color color)
    {
        var obj = new GameObject($"Player_{playerId}");
        obj.transform.position = Vector3.zero;

        var sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = color;
        // Lower IDs render on top (Player 1 always on top)
        sr.sortingOrder = 100 - playerId;
        obj.transform.localScale = new Vector3(0.8f, 0.8f, 1f);

        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(obj.transform);
        labelObj.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        var textMesh = labelObj.AddComponent<TextMesh>();
        textMesh.text = $"P{playerId}";
        textMesh.characterSize = 0.15f;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.alignment = TextAlignment.Center;
        textMesh.fontSize = 48;
        textMesh.color = Color.white;

        return obj;
    }

    /// <summary>
    /// Dynamically creates a 1x1 white square sprite.
    /// </summary>
    private Sprite CreateSquareSprite()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] colors = new Color[16];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = Color.white;
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }

    private void OnGUI()
    {
        if (!showConnectionUI) return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 16;
        style.fontStyle = FontStyle.Bold;

        if (!NetworkManager.Instance.IsConnected)
        {
            style.normal.textColor = Color.red;
            GUI.Label(new Rect(10, 10, 400, 30), "Not connected to server", style);
        }
        else if (!_isJoined)
        {
            style.normal.textColor = Color.yellow;
            GUI.Label(new Rect(10, 10, 400, 30), "Connecting to server...", style);
        }
        else
        {
            style.normal.textColor = Color.green;
            GUI.Label(new Rect(10, 10, 400, 30),
                $"Connected - Player ID: {NetworkManager.Instance.MyPlayerId}", style);
        }

        // Controls guide
        GUIStyle helpStyle = new GUIStyle(GUI.skin.label);
        helpStyle.fontSize = 14;
        helpStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(10, 35, 400, 25), "Move: Left mouse click", helpStyle);
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnJoinResult -= HandleJoinResult;
            NetworkManager.Instance.OnGameStateReceived -= HandleGameState;
            NetworkManager.Instance.OnPlayerLeft -= HandlePlayerLeft;
        }
    }
}
