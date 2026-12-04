using System.Net;
using System.Text;

internal static class UnityResourcePaths
{
    private const int ResourceManagerClassId = 147;
    private const int MonoBehaviourClassId = 114;

    internal static string[] Read(Stream stream, string prefix)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        stream.Position = 8;
        var version = IPAddress.NetworkToHostOrder(reader.ReadInt32());
        long dataOffset = IPAddress.NetworkToHostOrder(reader.ReadInt32());
        if (version is < 17 or > 22 || reader.ReadByte() != 0)
            throw new InvalidDataException("Unsupported Unity resource index.");
        stream.Position = 20;
        if (version >= 22)
        {
            stream.Position = 32;
            dataOffset = IPAddress.NetworkToHostOrder(reader.ReadInt64());
            stream.Position = 48;
        }
        if (dataOffset <= stream.Position || dataOffset > stream.Length)
            throw new InvalidDataException("Invalid Unity resource data offset.");

        while (stream.Position < dataOffset && reader.ReadByte() != 0) { }
        Skip(reader, 4, dataOffset);
        var hasTypeTree = reader.ReadBoolean();
        var classes = new int[ReadCount(reader, dataOffset, 23)];
        for (var index = 0; index < classes.Length; index++)
        {
            var classId = classes[index] = reader.ReadInt32();
            Skip(reader, classId == MonoBehaviourClassId ? 35 : 19, dataOffset);
            if (!hasTypeTree) continue;
            var nodes = ReadCount(reader, dataOffset, version >= 19 ? 32 : 24);
            var strings = ReadCount(reader, dataOffset, 1);
            Skip(reader, (long)nodes * (version >= 19 ? 32 : 24) + strings, dataOffset);
            if (version >= 21) Skip(reader, 4L * ReadCount(reader, dataOffset, 4), dataOffset);
        }

        var objects = ReadCount(reader, dataOffset, version >= 22 ? 24 : 20);
        for (var index = 0; index < objects; index++)
        {
            Align(reader, dataOffset);
            Skip(reader, 8, dataOffset);
            var offset = version >= 22 ? reader.ReadInt64() : reader.ReadUInt32();
            var size = reader.ReadUInt32();
            var type = reader.ReadInt32();
            if (stream.Position > dataOffset || type < 0 || type >= classes.Length)
                throw new InvalidDataException("Invalid Unity resource object.");
            if (classes[type] != ResourceManagerClassId) continue;
            if (offset < 0 || offset > stream.Length - dataOffset || size > stream.Length - dataOffset - offset)
                throw new InvalidDataException("Invalid Unity resource manager.");
            stream.Position = dataOffset + offset;
            return ReadContainer(reader, stream.Position + size, prefix);
        }

        throw new InvalidDataException("Unity resource manager was not found.");
    }

    private static string[] ReadContainer(BinaryReader reader, long end, string prefix)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var count = ReadCount(reader, end, 16);
        for (var index = 0; index < count; index++)
        {
            var length = ReadCount(reader, end, 1);
            var path = Encoding.UTF8.GetString(reader.ReadBytes(length));
            Align(reader, end);
            Skip(reader, 12, end);
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) paths.Add(path);
        }
        return paths.ToArray();
    }

    private static int ReadCount(BinaryReader reader, long end, int entrySize)
    {
        if (end - reader.BaseStream.Position < 4)
            throw new InvalidDataException("Truncated Unity resource index.");
        var count = reader.ReadInt32();
        if (count < 0 || count > (end - reader.BaseStream.Position) / entrySize)
            throw new InvalidDataException("Invalid Unity resource entry count.");
        return count;
    }

    private static void Align(BinaryReader reader, long end) =>
        Skip(reader, -reader.BaseStream.Position & 3, end);

    private static void Skip(BinaryReader reader, long bytes, long end)
    {
        if (bytes < 0 || bytes > end - reader.BaseStream.Position)
            throw new InvalidDataException("Truncated Unity resource index.");
        reader.BaseStream.Position += bytes;
    }
}