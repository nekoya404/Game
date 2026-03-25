namespace GameShared
{
    /// <summary>
    /// Constants shared between server and client.
    /// Values that must be consistent on both sides are managed in one place.
    ///
    /// Server-only constants -> GameServer.Constants
    /// Client-only constants -> GameConstants
    /// </summary>
    public static class SharedConstants
    {
        /// <summary>Server port number</summary>
        public const int PORT = 7777;

        /// <summary>
        /// Player move speed (units/sec).
        /// Server simulation and client prediction must operate at the same speed.
        /// </summary>
        public const float MOVE_SPEED = 5f;

        /// <summary>
        /// Time between server ticks (seconds).
        /// 20Hz (50ms) interval. Unit time for server simulation.
        /// </summary>
        public const float TICK_DELTA = 0.05f;

        /// <summary>
        /// Server tick interval (milliseconds).
        /// Dota2 Source Engine model: corresponds to 20Hz snapshot broadcast.
        /// cl_updaterate=20, cl_interp_ratio=2 -> 100ms interpolation buffer
        /// </summary>
        public const int TICK_INTERVAL_MS = 50;

        /// <summary>Receive buffer size</summary>
        public const int BUFFER_SIZE = 4096;
    }
}
