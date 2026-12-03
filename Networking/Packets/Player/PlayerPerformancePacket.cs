internal readonly struct PlayerPerformancePacket : IGamePacket
{
    internal readonly ushort PlayerId;
    internal readonly int HitShots, MissedShots, HeadShots, Kills, Deaths;
    internal readonly float DamageDealt, DamageReceived;
    internal readonly int? MapScore;
    internal readonly int MapEpoch;
    internal readonly int ScoreRevision;

    internal PlayerPerformancePacket(ushort playerId, int hitShots, int missedShots, int headShots, float damageDealt,
        float damageReceived, int kills, int deaths, int? mapScore = null, int mapEpoch = 0, int scoreRevision = 0)
    { PlayerId = playerId; HitShots = hitShots; MissedShots = missedShots; HeadShots = headShots; DamageDealt = damageDealt; DamageReceived = damageReceived; Kills = kills; Deaths = deaths; MapScore = mapScore; MapEpoch = mapEpoch; ScoreRevision = scoreRevision; }
    public PacketType Type => PacketType.PlayerPerformance;
    public DeliverySettings Settings => DeliverySettings.Default;
    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16(PlayerId); writer.WriteInt32(HitShots); writer.WriteInt32(MissedShots);
        writer.WriteInt32(HeadShots); writer.WriteSingle(DamageDealt); writer.WriteSingle(DamageReceived);
        writer.WriteInt32(Kills); writer.WriteInt32(Deaths);
        if (MapScore is not int score) return;
        writer.WriteInt32(score); writer.WriteInt32(MapEpoch); writer.WriteInt32(ScoreRevision);
    }

    internal static PlayerPerformancePacket Read(ref PacketReader reader)
    {
        var id = reader.ReadUInt16();
        var hits = reader.ReadInt32();
        var misses = reader.ReadInt32();
        var heads = reader.ReadInt32();
        var dealt = reader.ReadSingle();
        var received = reader.ReadSingle();
        var kills = reader.ReadInt32();
        var deaths = reader.ReadInt32();
        if (reader.Remaining == 0) return new(id, hits, misses, heads, dealt, received, kills, deaths);
        if (reader.Remaining != 3 * sizeof(int)) throw new InvalidDataException("Invalid map score payload length.");
        return new(id, hits, misses, heads, dealt, received, kills, deaths, reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
    }
}
