using System.Net;
using System.Net.Sockets;
using GameShared;
using GameServer.Handlers;

namespace GameServer
{
    /// <summary>
    /// TCP socket server.
    /// Accepts client connections and runs the game tick loop.
    ///
    /// Game loop structure:
    ///   AcceptLoop (separate thread) — accepts new client TCP connections
    ///   GameLoop (separate thread) — calls GameRoom.Tick() every 50ms
    ///   Each ClientSession (separate thread) — receives packets -> router dispatch
    /// </summary>
    public class NetworkServer
    {
        private TcpListener? _listener;
        private readonly GameRoom _room;
        private readonly PacketRouter<ClientSession> _router;
        private CancellationTokenSource? _cts;

        #region Construction
        public NetworkServer()
        {
            _room = new GameRoom();

            // Initialize packet router — register handlers
            _router = new PacketRouter<ClientSession>();
            ServerPacketHandlers.RegisterAll(_router);
        }
        #endregion

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, Constants.PORT);
            _listener.Start();

            Console.WriteLine($"[Server] Listening on port {Constants.PORT}...");

            _ = Task.Run(() => GameLoop(_cts.Token));

            _ = Task.Run(() => AcceptLoop(_cts.Token));
        }

        /// <summary>
        /// Client connection accept loop.
        /// </summary>
        private async Task AcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var tcpClient = await _listener!.AcceptTcpClientAsync(ct);
                    tcpClient.NoDelay = true; // Disable Nagle — essential for real-time games

                    Console.WriteLine($"[Server] Client connected: {tcpClient.Client.RemoteEndPoint}");
                    var session = new ClientSession(tcpClient, _room, _router);
                    _ = Task.Run(() => session.StartAsync(ct), ct);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Server] Accept error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Game tick loop (single thread).
        /// Calls GameRoom.Tick() every tick to:
        ///   1. Process queued tasks from ConcurrentQueue (join, leave, input)
        ///   2. Movement simulation
        ///   3. Broadcast full state snapshot
        /// </summary>
        private async Task GameLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(Constants.SYNC_INTERVAL_MS, ct);
                    _room.Tick();
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Server] Tick processing error: {ex.Message}");
                }
            }
        }

        public void Stop()
        {
            _cts?.Cancel();
            _listener?.Stop();
            Console.WriteLine("[Server] Server has been shut down.");
        }
    }
}
