using System;
using System.IO;
using System.Text;

namespace Flock.SharedCrusades;

// Independent of Unity so the decoder and ordering rules can be exercised outside the game.
internal enum Kind : byte { Scene = 1, Room, Ready, Frame, Control, Abort, Revive }

internal static class Wire
{
    internal const int Magic = 0x31435346; // FSC1
    internal const byte Version = 1;
    internal const int MaxPacket = 900000;
    internal const int MaxBlob = 800000;
    internal const int MaxEntities = 512;

    internal static byte[] Pack(Kind kind, uint epoch, Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write((byte)kind);
            writer.Write(epoch);
            write(writer);
        }
        if (stream.Length > MaxPacket) throw new InvalidDataException("Shared-crusade packet is too large.");
        return stream.ToArray();
    }

    internal static BinaryReader Open(byte[] bytes, out Kind kind, out uint epoch)
    {
        if (bytes.Length < 10 || bytes.Length > MaxPacket) throw new InvalidDataException("Invalid packet size.");
        var reader = new BinaryReader(new MemoryStream(bytes, false), Encoding.UTF8);
        if (reader.ReadInt32() != Magic || reader.ReadByte() != Version)
        {
            reader.Dispose();
            throw new InvalidDataException("Incompatible shared-crusade protocol.");
        }
        kind = (Kind)reader.ReadByte();
        epoch = reader.ReadUInt32();
        if (!Enum.IsDefined(typeof(Kind), kind))
        {
            reader.Dispose();
            throw new InvalidDataException("Unknown message.");
        }
        return reader;
    }

    internal static string Text(BinaryReader reader, int max = 4096)
    {
        // Read the BinaryWriter-compatible seven-bit length before allocating.
        uint size = 0;
        for (int shift = 0; shift < 35; shift += 7)
        {
            byte next = reader.ReadByte();
            if (shift == 28 && (next & 0xf0) != 0) throw new InvalidDataException("Invalid text length.");
            size |= (uint)(next & 0x7f) << shift;
            if ((next & 0x80) == 0)
            {
                if (size > max || size > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new InvalidDataException("Text exceeds its limit.");
                return new UTF8Encoding(false, true).GetString(reader.ReadBytes((int)size));
            }
        }
        throw new InvalidDataException("Invalid text length.");
    }

    internal static byte[] Blob(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxBlob || count > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("Invalid world snapshot size.");
        return reader.ReadBytes(count);
    }

    internal static float Number(BinaryReader reader)
    {
        float value = reader.ReadSingle();
        if (float.IsNaN(value) || float.IsInfinity(value) || Math.Abs(value) > 10000000)
            throw new InvalidDataException("Invalid numeric state.");
        return value;
    }

    internal static void End(BinaryReader reader)
    {
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Unexpected trailing data.");
    }

    internal static bool Newer(uint next, uint previous) => unchecked((int)(next - previous)) > 0;
}
