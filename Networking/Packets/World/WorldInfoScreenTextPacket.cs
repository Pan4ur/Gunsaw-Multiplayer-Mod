internal readonly struct WorldInfoScreenTextPacket(int epoch, WorldInfoScreenTextPacket.Change[] changes) : IGamePacket
{
    internal readonly struct Change(int index, ulong revision, string text)
    {
        internal readonly int Index = index;
        internal readonly ulong Revision = revision;
        internal readonly string Text = text;
    }

    internal const int BatchSize = 8;
    internal const int MaxLength = sizeof(int) + sizeof(byte) + BatchSize * (sizeof(int) + sizeof(ulong) + 2 + 3 * AdvancedLogicValue.MaxString);

    internal readonly int Epoch = epoch;
    internal readonly Change[] Changes = changes;

    public PacketType Type => PacketType.WorldInfoScreenText;
    public DeliverySettings Settings => new(true, false, false, compress: true);

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteByte((byte)Changes.Length);
        foreach (var change in Changes)
        {
            writer.WriteInt32(change.Index);
            writer.WriteUInt64(change.Revision);
            writer.WriteBinaryString(change.Text);
        }
    }

    internal static WorldInfoScreenTextPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var count = reader.ReadByte();
        if (count is 0 or > BatchSize) throw new InvalidDataException("Invalid Info Screen change count.");
        var changes = new Change[count];
        for (var index = 0; index < count; index++)
        {
            var screen = reader.ReadInt32();
            var revision = reader.ReadUInt64();
            var text = reader.ReadBinaryString();
            if (screen < 0 || revision == 0 || text.Length > AdvancedLogicValue.MaxString)
                throw new InvalidDataException("Invalid Info Screen text change.");
            changes[index] = new Change(screen, revision, text);
        }
        if (reader.Remaining != 0) throw new InvalidDataException("Trailing Info Screen text data.");
        return new WorldInfoScreenTextPacket(epoch, changes);
    }
}