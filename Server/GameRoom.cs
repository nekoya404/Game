using System.Collections.Concurrent;
using GameShared;
using GameProto;

namespace GameServer
{
    /// <summary>
    /// Game Room (Server-authoritative movement model + single-threaded event loop)
    ///
    /// All game logic runs on a single thread within Tick().
    /// External threads (receive threads) enqueue tasks via Enqueue(),
    /// and Tick() drains the queue for processing.
    ///
    /// Advantages:
    ///   - No locks required -> eliminates deadlock risks
    ///   - All state changes are sequential -> easier debugging
    ///   - Prevents concurrency bugs at the source
    /// </summary>
    public class GameRoom
    {
        private readonly Dictionary<int, ClientSession> _players = new();
        private readonly Dictionary<int, (float x, float y)> _positions = new();
        private readonly Dictionary<int, (float targetX, float targetY)> _targets = new();

        /// <summary>External thread -> game thread task queue (ConcurrentQueue is lock-free)</summary>
        private readonly ConcurrentQueue<Action> _actionQueue = new();

        /// <summary>Server tick counter</summary>
        private uint _serverTick;

        /// <summary>Arrival detection threshold</summary>
        private const float ARRIVE_THRESHOLD = 0.05f;

        public int PlayerCount => _players.Count;

        /// <summary>
        /// Schedules a game logic task from an external thread.
        /// Executed in order during the next Tick(). Thread-safe.
        /// </summary>
        public void Enqueue(Action action)
        {
            _actionQueue.Enqueue(action);
        }

        /// <summary>
        /// Executes a game tick (single thread — called only from GameLoop).
        /// 1. Process queued tasks (join, leave, input, etc.)
        /// 2. Movement simulation
        /// 3. Broadcast full state
        /// </summary>
        public void Tick()
        {
            while (_actionQueue.TryDequeue(out var action))
            {
                action();
            }

            // Skip simulation if no players are present
            if (_players.Count == 0) return;

            SimulateTick();
            BroadcastGameState();
        }

        /// <summary>
        /// Processes player join (called within Tick — single thread).
        /// Sends the join result directly to the session.
        /// </summary>
        public void ProcessJoin(ClientSession session)
        {
            bool success = false;
            int playerId = -1;

            if (_players.Count < Constants.MAX_PLAYERS)
            {
                // Reuse the smallest available ID starting from 1
                playerId = 1;
                while (_players.ContainsKey(playerId))
                    playerId++;

                _players[playerId] = session;
                _positions[playerId] = (0f, 0f);
                _targets[playerId] = (0f, 0f);
                session.SetPlayerId(playerId);
                success = true;
            }

            var response = new S2C_JoinResult
            {
                PlayerId = playerId,
                Success = success,
                Message = success ? "Joined the game!" : "Room is full!"
            };
            session.SendPacket(PacketType.S2C_JoinResult, response);
        }

        /// <summary>
        /// Processes player leave (called within Tick — single thread).
        /// Sends a leave notification to remaining players.
        /// </summary>
        public void ProcessLeave(ClientSession session)
        {
            if (session.PlayerId < 0) return;

            _players.Remove(session.PlayerId);
            _positions.Remove(session.PlayerId);
            _targets.Remove(session.PlayerId);

            // Notify remaining players about the departure
            var leftMsg = new S2C_PlayerLeft { PlayerId = session.PlayerId };
            foreach (var kvp in _players)
            {
                kvp.Value.SendPacket(PacketType.S2C_PlayerLeft, leftMsg);
            }
        }

        /// <summary>
        /// Updates a player's move target coordinates (called within Tick — single thread).
        /// </summary>
        public void UpdatePlayerTarget(int playerId, float targetX, float targetY)
        {
            if (_targets.ContainsKey(playerId))
            {
                _targets[playerId] = (targetX, targetY);
            }
        }

        /// <summary>
        /// Server tick simulation.
        /// Moves all players toward their target coordinates by TICK_DELTA.
        /// </summary>
        private void SimulateTick()
        {
            _serverTick++;

            foreach (var kvp in _targets)
            {
                int playerId = kvp.Key;
                var (targetX, targetY) = kvp.Value;

                if (!_positions.ContainsKey(playerId)) continue;

                var (x, y) = _positions[playerId];

                float dx = targetX - x;
                float dy = targetY - y;
                float distSq = dx * dx + dy * dy;

                if (distSq <= ARRIVE_THRESHOLD * ARRIVE_THRESHOLD)
                {
                    _positions[playerId] = (targetX, targetY);
                    continue;
                }

                float dist = MathF.Sqrt(distSq);
                float dirX = dx / dist;
                float dirY = dy / dist;

                float moveAmount = Constants.MOVE_SPEED * Constants.TICK_DELTA;

                // Prevent overshoot: arrive exactly at the target if move amount exceeds remaining distance
                if (moveAmount >= dist)
                {
                    _positions[playerId] = (targetX, targetY);
                }
                else
                {
                    x += dirX * moveAmount;
                    y += dirY * moveAmount;
                    _positions[playerId] = (x, y);
                }
            }
        }

        /// <summary>
        /// Broadcasts game state to all players.
        /// </summary>
        private void BroadcastGameState()
        {
            var gameState = new S2C_GameState
            {
                ServerTick = _serverTick
            };

            foreach (var kvp in _positions)
            {
                int playerId = kvp.Key;
                var (posX, posY) = kvp.Value;
                var (targetX, targetY) = _targets.GetValueOrDefault(playerId, (posX, posY));

                // Calculate velocity vector (client interpolation hint)
                float dx = targetX - posX;
                float dy = targetY - posY;
                float distSq = dx * dx + dy * dy;

                float velX = 0f, velY = 0f;
                if (distSq > ARRIVE_THRESHOLD * ARRIVE_THRESHOLD)
                {
                    float dist = MathF.Sqrt(distSq);
                    velX = (dx / dist) * Constants.MOVE_SPEED;
                    velY = (dy / dist) * Constants.MOVE_SPEED;
                }

                gameState.Players.Add(new PlayerInfo
                {
                    PlayerId = playerId,
                    Position = new Vec2 { X = posX, Y = posY },
                    Velocity = new Vec2 { X = velX, Y = velY }
                });
            }

            foreach (var kvp in _players)
            {
                kvp.Value.SendPacket(PacketType.S2C_GameState, gameState);
            }
        }
    }
}
