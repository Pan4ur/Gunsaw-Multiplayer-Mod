internal readonly struct TeamPacket : IGamePacket
{
    internal readonly ushort PlayerId;
    internal readonly string Team;
    internal readonly int Revision;

    internal TeamPacket(ushort playerId, string team, int revision = 0)
    {
        PlayerId = playerId;
        Team = team ?? "";
        Revision = revision;
    }

    public PacketType Type => PacketType.Team;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16(PlayerId);
        writer.WriteBinaryString(Team);
        writer.WriteInt32(Revision);
    }

    internal static TeamPacket Read(ref PacketReader reader)
    {
        var playerId = reader.ReadUInt16();
        var team = reader.ReadBinaryString();
        return new TeamPacket(playerId, team, reader.Remaining >= sizeof(int) ? reader.ReadInt32() : 0); // TODO remove on 0.5.5 release
    }
}