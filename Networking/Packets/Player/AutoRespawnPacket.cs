internal enum AutoRespawnDecision : byte
{
    Request,
    Allowed,
    Cancelled
}

internal readonly struct AutoRespawnPacket(int epoch, int session, long request, AutoRespawnDecision decision, float x, float y) : IGamePacket
{
    internal readonly int Epoch = epoch;
    internal readonly int Session = session;
    internal readonly long Request = request;
    internal readonly AutoRespawnDecision Decision = decision;
    internal readonly float X = x;
    internal readonly float Y = y;

    public PacketType Type => PacketType.AutoRespawn;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(Session);
        writer.WriteInt64(Request);
        writer.WriteByte((byte)Decision);
        writer.WriteSingle(X);
        writer.WriteSingle(Y);
    }

    internal static AutoRespawnPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var request = reader.ReadInt64();
        var decision = (AutoRespawnDecision)reader.ReadByte();
        var x = reader.ReadSingle();
        var y = reader.ReadSingle();
        if (request <= 0 || decision > AutoRespawnDecision.Cancelled || !(Math.Abs(x) <= 100000 && Math.Abs(y) <= 100000) ||
            reader.Remaining != 0)
            throw new InvalidDataException("Invalid automatic respawn packet.");
        return new AutoRespawnPacket(epoch, session, request, decision, x, y);
    }
}