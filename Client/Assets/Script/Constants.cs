using GameShared;

/// <summary>
/// Client-specific constant definitions
/// Shared constants reference SharedConstants to ensure synchronization.
/// </summary>
public static class GameConstants
{
    /// <summary>Server IP address</summary>
    public const string SERVER_IP = "127.0.0.1";

    /// <summary>Server port (references SharedConstants)</summary>
    public const int SERVER_PORT = SharedConstants.PORT;

    /// <summary>Player move speed (references SharedConstants)</summary>
    public const float MOVE_SPEED = SharedConstants.MOVE_SPEED;

    /// <summary>
    /// Snapshot interpolation buffer delay (seconds)
    /// Corresponds to cl_interp in the Dota2 Source Engine model.
    /// cl_interp_ratio=2, cl_updaterate=20Hz:
    ///   cl_interp = cl_interp_ratio / cl_updaterate = 2 / 20 = 0.1s (100ms)
    /// </summary>
    public const float BUFFER_DELAY = 0.1f;

    /// <summary>
    /// Server reconciliation snap threshold distance.
    /// If the difference between local prediction and server position exceeds this value, teleport immediately.
    /// </summary>
    public const float SNAP_THRESHOLD = 3f;

    /// <summary>
    /// Server reconciliation interpolation speed.
    /// The speed at which local prediction is smoothly corrected toward the server state.
    /// </summary>
    public const float RECONCILIATION_SPEED = 15f;
}
