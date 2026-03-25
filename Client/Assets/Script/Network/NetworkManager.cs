using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Google.Protobuf;
using GameShared;
using GameProto;

/// <summary>
/// Network Manager (Singleton)
/// Manages TCP socket connections and dispatches packets to handlers via PacketRouter.
///
/// Packet framing structure:
/// [4 bytes: payload length (int32 LE)] [2 bytes: packet type (ushort LE)] [N bytes: protobuf data]
/// </summary>
public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; }

    private TcpClient _tcpClient;
    private NetworkStream _stream;
    private CancellationTokenSource _cts;
    private readonly byte[] _buffer = new byte[SharedConstants.BUFFER_SIZE];
    private readonly object _writeLock = new object();
    private readonly PacketRouter<NetworkManager> _router;

    public int MyPlayerId { get; private set; } = -1;
    public bool IsConnected { get; private set; }

    // Events: invoked on the main thread
    public event Action<int, bool, string> OnJoinResult;
    public event Action<S2C_GameState> OnGameStateReceived;
    public event Action<int> OnPlayerLeft;

    private readonly Queue<Action> _mainThreadActions = new Queue<Action>();

    #region Construction
    public NetworkManager()
    {
        // Initialize packet router — register handlers
        _router = new PacketRouter<NetworkManager>();
        ClientPacketHandlers.RegisterAll(_router);
    }
    #endregion

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        lock (_mainThreadActions)
        {
            while (_mainThreadActions.Count > 0)
            {
                _mainThreadActions.Dequeue()?.Invoke();
            }
        }
    }

    /// <summary>
    /// Connects to the server and sends a join request.
    /// </summary>
    public async void Connect()
    {
        try
        {
            _tcpClient = new TcpClient();
            _tcpClient.NoDelay = true; // Disable Nagle's algorithm (reduces latency)
            await _tcpClient.ConnectAsync(GameConstants.SERVER_IP, GameConstants.SERVER_PORT);
            _stream = _tcpClient.GetStream();
            IsConnected = true;
            _cts = new CancellationTokenSource();

            SendPacket(PacketType.C2S_Join, new C2S_Join());

            _ = Task.Run(() => ReceiveLoop(_cts.Token));
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Network] Connection failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Packet receive loop.
    /// Reads packets according to the framing protocol and dispatches them to the router.
    /// Passes the buffer directly without byte array copying to reduce GC pressure.
    /// </summary>
    private async Task ReceiveLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _tcpClient.Connected)
            {
                // Read packet length (4-byte header)
                if (!await ReadExactAsync(_buffer, 0, PacketSerializer.HEADER_SIZE, ct)) break;
                int length = PacketSerializer.ReadLength(_buffer, 0);

                if (length <= 0 || length > _buffer.Length) break;

                // Read packet type + payload
                if (!await ReadExactAsync(_buffer, 0, length, ct)) break;

                // Dispatch to router — passes buffer directly without byte array copying
                var packetType = PacketSerializer.ReadPacketType(_buffer, 0);
                _router.Dispatch(
                    packetType, this,
                    _buffer, PacketSerializer.TYPE_SIZE, length - PacketSerializer.TYPE_SIZE
                );
            }
        }
        catch (Exception)
        {
            // Connection closed or network error
        }
        finally
        {
            EnqueueMainThread(() => IsConnected = false);
        }
    }

    /// <summary>
    /// Sends the move target coordinates to the server.
    /// Transmits the mouse click position (world coordinates),
    /// and the server simulates the movement to that position.
    /// </summary>
    public void SendMoveTarget(float targetX, float targetY)
    {
        if (!IsConnected) return;

        var inputMsg = new C2S_MoveInput
        {
            Target = new Vec2 { X = targetX, Y = targetY }
        };
        SendPacket(PacketType.C2S_MoveInput, inputMsg);
    }

    /// <summary>
    /// Sends a protobuf message to the server.
    /// Uses ArrayPool-based buffers to avoid new byte[] allocation on every send.
    /// </summary>
    public void SendPacket(PacketType type, IMessage message)
    {
        var (buffer, totalLength) = PacketSerializer.Serialize(type, message);
        try
        {
            lock (_writeLock)
            {
                _stream.Write(buffer, 0, totalLength);
                _stream.Flush();
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Network] Send error: {ex.Message}");
        }
        finally
        {
            // Return ArrayPool buffer (must be called)
            PacketSerializer.Return(buffer);
        }
    }

    // ── Methods called by handlers ──────────────────────────────────────────

    /// <summary>Sets the player ID (handler use only)</summary>
    public void SetPlayerId(int id) => MyPlayerId = id;

    /// <summary>Adds a task to the main thread execution queue.</summary>
    public void EnqueueMainThread(Action action)
    {
        lock (_mainThreadActions)
        {
            _mainThreadActions.Enqueue(action);
        }
    }

    /// <summary>Fires the join result event (called on main thread).</summary>
    public void InvokeJoinResult(int playerId, bool success, string message)
        => OnJoinResult?.Invoke(playerId, success, message);

    /// <summary>Fires the game state received event (called on main thread).</summary>
    public void InvokeGameState(S2C_GameState gameState)
        => OnGameStateReceived?.Invoke(gameState);

    /// <summary>Fires the player left event (called on main thread).</summary>
    public void InvokePlayerLeft(int playerId)
        => OnPlayerLeft?.Invoke(playerId);

    // ── Internal utilities ───────────────────────────────────────────────────────────

    private async Task<bool> ReadExactAsync(byte[] buffer, int offset, int count, CancellationToken ct)
    {
        int totalRead = 0;
        while (totalRead < count)
        {
            int read = await _stream.ReadAsync(buffer, offset + totalRead, count - totalRead, ct);
            if (read == 0) return false; // Connection closed
            totalRead += read;
        }
        return true;
    }

    public void Disconnect()
    {
        _cts?.Cancel();
        _stream?.Close();
        _tcpClient?.Close();
        IsConnected = false;
    }

    private void OnDestroy()
    {
        Disconnect();
    }

    private void OnApplicationQuit()
    {
        Disconnect();
    }
}
