internal readonly struct PeerNamePacket : IGamePacket
{
    internal readonly ushort PeerId;
    internal readonly string Name;
    internal readonly int HelloSequence;

    internal PeerNamePacket(ushort peerId, string name, int helloSequence = 0)
    {
        PeerId = peerId;
        Name = name ?? "";
        HelloSequence = helloSequence;
    }

    public PacketType Type => PacketType.PeerName;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16(PeerId);
        writer.WriteBinaryString(Name);
        if (HelloSequence != 0) writer.WriteInt32(HelloSequence);
    }

    internal static PeerNamePacket Read(ref PacketReader reader)
    {
        var peerId = reader.ReadUInt16();
        var name = reader.ReadBinaryString();
        return new PeerNamePacket(peerId, name, reader.Remaining >= sizeof(int) ? reader.ReadInt32() : 0);
    }
}