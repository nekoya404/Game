using System.Net.Sockets;
using Google.Protobuf;
using GameShared;

namespace GameServer
{
    /// <summary>
    /// Individual client session.
    /// Manages a TCP connection and dispatches packets to handlers via PacketRouter.
    ///
    /// The receive loop runs on a dedicated thread and passes packet payloads
    /// directly to the router without byte copying to reduce GC pressure.
    /// </summary>
    public class ClientSession
    {
        private readonly TcpClient _tcpClient;
        private readonly NetworkStream _stream;
        private readonly GameRoom _room;
        private readonly PacketRouter<ClientSession> _router;
        private readonly byte[] _buffer = new byte[SharedConstants.BUFFER_SIZE];
        private readonly object _writeLock = new();
        private int _playerId = -1;

        public int PlayerId => _playerId;

        /// <summary>GameRoom accessor — used by handlers to delegate tasks to the event loop</summary>
        public GameRoom Room => _room;

        #region Construction
        public ClientSession(TcpClient tcpClient, GameRoom room, PacketRouter<ClientSession> router)
        {
            _tcpClient = tcpClient;
            _stream = tcpClient.GetStream();
            _room = room;
            _router = router;
        }
        #endregion

        /// <summary>
        /// Sets the player ID.
        /// Called from GameRoom.ProcessJoin().
        /// </summary>
        public void SetPlayerId(int id) => _playerId = id;

        /// <summary>
        /// Starts the receive loop.
        /// Receives packets and dispatches them to the router while the connection is alive.
        /// </summary>
        public async Task StartAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _tcpClient.Connected)
                {
                    // Read packet length (4-byte header)
                    if (!await ReadExactAsync(_buffer, 0, PacketSerializer.HEADER_SIZE, ct)) break;
                    int length = PacketSerializer.ReadLength(_buffer, 0);

                    if (length <= 0 || length > SharedConstants.BUFFER_SIZE) break;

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
                // Remove player from game room (delegated to event loop)
                _room.Enqueue(() => _room.ProcessLeave(this));
                _tcpClient.Close();
            }
        }

        /// <summary>
        /// Sends a protobuf message to the client.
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
            catch (Exception)
            {
                // Send failure ignored — connection close is handled by the receive loop
            }
            finally
            {
                // Return ArrayPool buffer (must be called)
                PacketSerializer.Return(buffer);
            }
        }

        /// <summary>
        /// Reads exactly count bytes from the stream.
        /// TCP streams may return fewer bytes than requested, so this loops to guarantee the full read.
        /// </summary>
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
    }
}
