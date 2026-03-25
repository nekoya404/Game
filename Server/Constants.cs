using GameShared;

namespace GameServer
{
    /// <summary>
    /// Server-specific configuration constants.
    /// Shared constants reference SharedConstants to ensure synchronization.
    /// </summary>
    public static class Constants
    {
        /// <summary>Server port number (references SharedConstants)</summary>
        public const int PORT = SharedConstants.PORT;

        /// <summary>Maximum number of players (server-only)</summary>
        public const int MAX_PLAYERS = 2;

        /// <summary>Server tick interval in milliseconds (references SharedConstants)</summary>
        public const int SYNC_INTERVAL_MS = SharedConstants.TICK_INTERVAL_MS;

        /// <summary>Time between server ticks in seconds (references SharedConstants)</summary>
        public const float TICK_DELTA = SharedConstants.TICK_DELTA;

        /// <summary>Move speed in units/sec (references SharedConstants)</summary>
        public const float MOVE_SPEED = SharedConstants.MOVE_SPEED;

        /// <summary>Receive buffer size (references SharedConstants)</summary>
        public const int BUFFER_SIZE = SharedConstants.BUFFER_SIZE;
    }
}
