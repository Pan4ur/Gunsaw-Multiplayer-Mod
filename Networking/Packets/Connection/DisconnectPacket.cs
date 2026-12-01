internal enum DisconnectReason : byte
{
    PeerLeft = 0,
    ClientClosed = 1
}

internal readonly struct DisconnectPacket : IGamePacket
{
    internal readonly DisconnectReason Reason;
    internal readonly ushort PeerId;
    internal readonly int HelloSequence;

    private DisconnectPacket(DisconnectReason reason, ushort peerId, int helloSequence)
    {
        Reason = reason;
        PeerId = peerId;
        HelloSequence = helloSequence;
    }

    internal static DisconnectPacket ClientClosed(int helloSequence = 0) => new DisconnectPacket(DisconnectReason.ClientClosed, 0, helloSequence);
    internal static DisconnectPacket PeerLeft(ushort peerId, int helloSequence = 0) => new DisconnectPacket(DisconnectReason.PeerLeft, peerId, helloSequence);

    public PacketType Type => PacketType.Disconnect;
    public DeliverySettings Settings => DeliverySettings.Default;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteByte((byte)Reason);
        if (Reason == DisconnectReason.PeerLeft) writer.WriteUInt16(PeerId);
        if (HelloSequence != 0) writer.WriteInt32(HelloSequence);
    }

    internal static DisconnectPacket Read(ref PacketReader reader)
    {
        var reason = (DisconnectReason)reader.ReadByte();
        var peerId = reason == DisconnectReason.PeerLeft ? reader.ReadUInt16() : (ushort)0;
        var helloSequence = reader.Remaining >= sizeof(int) ? reader.ReadInt32() : 0;
        return reason == DisconnectReason.PeerLeft ? PeerLeft(peerId, helloSequence) : ClientClosed(helloSequence);
    }
}