using System.Collections.Generic;

namespace GameShared
{
    /// <summary>
    /// Packet Router — Dictionary-based automatic dispatch.
    /// Uses Register() instead of switch-case to register/execute handlers per packet type.
    ///
    /// When adding a new packet, simply register a handler with Register()
    /// without modifying any switch statements for automatic routing.
    ///
    /// TContext is the context type passed to handlers.
    /// (Server: ClientSession, Client: NetworkManager)
    /// </summary>
    public class PacketRouter<TContext>
    {
        /// <summary>Packet handler delegate</summary>
        /// <param name="context">Handler execution context (session or network manager)</param>
        /// <param name="buffer">Receive buffer (packet payload region)</param>
        /// <param name="offset">Payload start offset</param>
        /// <param name="length">Payload length</param>
        public delegate void PacketHandler(TContext context, byte[] buffer, int offset, int length);

        private readonly Dictionary<PacketType, PacketHandler> _handlers = new Dictionary<PacketType, PacketHandler>();

        /// <summary>
        /// Registers a handler for a packet type.
        /// If the same type is registered multiple times, the last handler overwrites previous ones.
        /// </summary>
        public void Register(PacketType type, PacketHandler handler)
        {
            _handlers[type] = handler;
        }

        /// <summary>
        /// Dispatches a received packet to the registered handler.
        /// </summary>
        /// <returns>true if a handler exists and processed the packet</returns>
        public bool Dispatch(PacketType type, TContext context, byte[] buffer, int offset, int length)
        {
            if (_handlers.TryGetValue(type, out var handler))
            {
                handler(context, buffer, offset, length);
                return true;
            }
            return false;
        }
    }
}
