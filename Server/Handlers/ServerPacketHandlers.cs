using GameShared;
using GameProto;
using Google.Protobuf;

namespace GameServer.Handlers
{
    /// <summary>
    /// Server-side packet handler registration.
    /// Registers all C2S (Client->Server) packet handlers with the PacketRouter.
    ///
    /// When adding a new C2S packet:
    ///   1. Add a message to Proto/game.proto
    ///   2. Run generate.sh (PacketType auto-updated)
    ///   3. Add a handler method in this file + register in RegisterAll
    /// </summary>
    public static class ServerPacketHandlers
    {
        /// <summary>
        /// Registers all server-side packet handlers with the router.
        /// </summary>
        public static void RegisterAll(PacketRouter<ClientSession> router)
        {
            router.Register(PacketType.C2S_Join, HandleJoin);
            router.Register(PacketType.C2S_MoveInput, HandleMoveInput);
        }

        /// <summary>
        /// Handles game join request.
        /// Delegates join processing to the GameRoom event loop.
        /// </summary>
        private static void HandleJoin(ClientSession session, byte[] buffer, int offset, int length)
        {
            // Game logic is processed single-threaded in the event loop (lock-free)
            session.Room.Enqueue(() => session.Room.ProcessJoin(session));
        }

        /// <summary>
        /// Handles move input.
        /// Parses the target coordinates sent by the client and forwards them to GameRoom.
        /// Protobuf parsing is performed immediately on the receive thread (must complete before buffer reuse).
        /// </summary>
        private static void HandleMoveInput(ClientSession session, byte[] buffer, int offset, int length)
        {
            // Parse immediately since the receive buffer will be reused for the next receive
            var input = C2S_MoveInput.Parser.ParseFrom(new CodedInputStream(buffer, offset, length));
            float targetX = input.Target.X;
            float targetY = input.Target.Y;
            int playerId = session.PlayerId;

            // Delegate the parsed values to the event loop
            session.Room.Enqueue(() => session.Room.UpdatePlayerTarget(playerId, targetX, targetY));
        }
    }
}
