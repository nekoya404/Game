using System;
using System.Buffers;
using System.IO;
using Google.Protobuf;

namespace GameShared
{
    /// <summary>
    /// Packet serialization/deserialization utility.
    /// Minimizes GC pressure with ArrayPool-based buffer pooling.
    ///
    /// Packet framing structure:
    /// [4 bytes: payload length (int32 LE)] [2 bytes: packet type (ushort LE)] [N bytes: protobuf data]
    /// </summary>
    public static class PacketSerializer
    {
        /// <summary>Length header size (4 bytes, int32 little-endian)</summary>
        public const int HEADER_SIZE = 4;

        /// <summary>Packet type size (2 bytes, ushort little-endian)</summary>
        public const int TYPE_SIZE = 2;

        /// <summary>
        /// Serializes a protobuf message into a transmittable frame.
        /// Uses a buffer rented from ArrayPool, so Return() must be called after transmission.
        /// </summary>
        /// <param name="type">Packet type</param>
        /// <param name="message">Protobuf message to serialize</param>
        /// <returns>(pooled buffer, actual used length) tuple</returns>
        public static (byte[] buffer, int totalLength) Serialize(PacketType type, IMessage message)
        {
            int payloadSize = message.CalculateSize();
            int contentLength = TYPE_SIZE + payloadSize;
            int frameSize = HEADER_SIZE + contentLength;

            byte[] buffer = ArrayPool<byte>.Shared.Rent(frameSize);

            // Length header (little-endian) — packet type + payload length
            WriteInt32LittleEndian(buffer, 0, contentLength);

            // Packet type (little-endian)
            WriteUInt16LittleEndian(buffer, HEADER_SIZE, (ushort)type);

            // Protobuf payload — write directly to pooled buffer (no additional allocation)
            if (payloadSize > 0)
            {
                using var stream = new MemoryStream(buffer, HEADER_SIZE + TYPE_SIZE, payloadSize);
                message.WriteTo(stream);
            }

            return (buffer, frameSize);
        }

        /// <summary>
        /// Returns the buffer rented by Serialize() back to the pool.
        /// Must be called after transmission is complete.
        /// </summary>
        public static void Return(byte[] buffer)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        /// <summary>Reads the packet length from the buffer (little-endian int32)</summary>
        public static int ReadLength(byte[] buffer, int offset)
        {
            return buffer[offset]
                 | (buffer[offset + 1] << 8)
                 | (buffer[offset + 2] << 16)
                 | (buffer[offset + 3] << 24);
        }

        /// <summary>Reads the packet type from the buffer (little-endian ushort)</summary>
        public static PacketType ReadPacketType(byte[] buffer, int offset)
        {
            ushort value = (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
            return (PacketType)value;
        }

        // ── Internal helpers ──────────────────────────────────────────────────────────

        private static void WriteInt32LittleEndian(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        private static void WriteUInt16LittleEndian(byte[] buffer, int offset, ushort value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
        }
    }
}
