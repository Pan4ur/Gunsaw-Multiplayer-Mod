internal readonly struct HeadlampPacket : IGamePacket
{
    internal const int PayloadSize = sizeof(ushort) + 1 + sizeof(uint);
    internal readonly ushort OwnerId;
    internal readonly bool Enabled;
    internal readonly uint Sequence;
    internal readonly int OwnerSession;

    internal HeadlampPacket(ushort ownerId, bool enabled, uint sequence, int ownerSession = 0)
    {
        OwnerId = ownerId;
        Enabled = enabled;
        Sequence = sequence;
        OwnerSession = ownerSession;
    }

    public PacketType Type => PacketType.Headlamp;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16(OwnerId);
        writer.WriteBoolean(Enabled);
        writer.WriteUInt32(Sequence);
        if (OwnerSession != 0) writer.WriteInt32(OwnerSession);
    }

    internal static HeadlampPacket Read(ref PacketReader reader)
    {
        var owner = reader.ReadUInt16();
        var enabled = reader.ReadBoolean();
        var sequence = reader.ReadUInt32();
        return new HeadlampPacket(owner, enabled, sequence, reader.Remaining == sizeof(int) ? reader.ReadInt32() : 0);
    }
}
