using GameShared;
using GameProto;
using Google.Protobuf;

/// <summary>
/// Client-side packet handler registration
/// Registers all S2C (Server→Client) packet handlers with the PacketRouter.
///
/// When adding a new S2C packet:
///   1. Add a message to Proto/game.proto
///   2. Run generate.sh (PacketType auto-updated)
///   3. Add a handler method in this file + register in RegisterAll
///   4. Add event + Invoke method in NetworkManager (if needed)
/// </summary>
public static class ClientPacketHandlers
{
    /// <summary>
    /// Registers all client-side packet handlers with the router.
    /// </summary>
    public static void RegisterAll(PacketRouter<NetworkManager> router)
    {
        router.Register(PacketType.S2C_JoinResult, HandleJoinResult);
        router.Register(PacketType.S2C_GameState, HandleGameState);
        router.Register(PacketType.S2C_PlayerLeft, HandlePlayerLeft);
    }

    /// <summary>
    /// Handles the join result.
    /// Stores the player ID assigned by the server and delivers the result to the main thread.
    /// </summary>
    private static void HandleJoinResult(NetworkManager nm, byte[] buffer, int offset, int length)
    {
        var msg = S2C_JoinResult.Parser.ParseFrom(new CodedInputStream(buffer, offset, length));
        nm.SetPlayerId(msg.PlayerId);
        nm.EnqueueMainThread(() => nm.InvokeJoinResult(msg.PlayerId, msg.Success, msg.Message));
    }

    /// <summary>
    /// Handles the game state snapshot.
    /// Parses the full player state from the server and delivers it to the main thread.
    /// </summary>
    private static void HandleGameState(NetworkManager nm, byte[] buffer, int offset, int length)
    {
        var msg = S2C_GameState.Parser.ParseFrom(new CodedInputStream(buffer, offset, length));
        nm.EnqueueMainThread(() => nm.InvokeGameState(msg));
    }

    /// <summary>
    /// Handles the player left notification.
    /// Delivers the disconnected player's ID to the main thread.
    /// </summary>
    private static void HandlePlayerLeft(NetworkManager nm, byte[] buffer, int offset, int length)
    {
        var msg = S2C_PlayerLeft.Parser.ParseFrom(new CodedInputStream(buffer, offset, length));
        nm.EnqueueMainThread(() => nm.InvokePlayerLeft(msg.PlayerId));
    }
}
