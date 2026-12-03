internal enum ControlledDeathDecision : byte
{
    Request,
    Allowed,
    Cancelled
}

internal readonly struct ControlledDeathPacket(int epoch, int session, long hitId, ControlledDeathDecision decision) : IGamePacket
{
    internal readonly int Epoch = epoch;
    internal readonly int Session = session;
    internal readonly long HitId = hitId;
    internal readonly ControlledDeathDecision Decision = decision;
    public PacketType Type => PacketType.ControlledDeath;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(Session);
        writer.WriteInt64(HitId);
        writer.WriteByte((byte)Decision);
    }

    internal static ControlledDeathPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var hitId = reader.ReadInt64();
        var decision = (ControlledDeathDecision)reader.ReadByte();
        if (hitId <= 0 || decision > ControlledDeathDecision.Cancelled || reader.Remaining != 0)
            throw new InvalidDataException("Invalid controlled death packet.");
        return new ControlledDeathPacket(epoch, session, hitId, decision);
    }
}
