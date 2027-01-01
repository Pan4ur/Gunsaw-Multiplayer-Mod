internal readonly struct AmmoSharePacket(int id, int epoch, byte column, int amount, bool response) : IGamePacket
{
    internal const int Length = 14;
    internal readonly int Id = id, Epoch = epoch, Amount = amount;
    internal readonly byte Column = column;
    internal readonly bool Response = response;

    public PacketType Type => PacketType.AmmoShare;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Id);
        writer.WriteInt32(Epoch);
        writer.WriteByte(Column);
        writer.WriteInt32(Amount);
        writer.WriteBoolean(Response);
    }

    internal static AmmoSharePacket Read(ref PacketReader reader)
    {
        var packet = new AmmoSharePacket(reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte(), reader.ReadInt32(), reader.ReadBoolean());
        if (reader.Remaining != 0 || packet.Id <= 0 || packet.Column >= 4 || packet.Amount < (packet.Response ? 0 : 1) || packet.Amount > 60)
            throw new InvalidDataException("Invalid ammo share.");
        return packet;
    }
}