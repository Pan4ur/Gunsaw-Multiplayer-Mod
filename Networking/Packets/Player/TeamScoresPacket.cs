internal readonly struct TeamScoresPacket : IGamePacket
{
    internal readonly int Revision;
    internal readonly Dictionary<string, int> Scores;

    internal TeamScoresPacket(int revision, Dictionary<string, int> scores)
    {
        Revision = revision;
        Scores = scores;
    }

    public PacketType Type => PacketType.TeamScores;
    public DeliverySettings Settings => DeliverySettings.Default;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Revision);
        writer.WriteInt32(Scores.Count);
        foreach (var score in Scores)
        {
            writer.WriteBinaryString(score.Key);
            writer.WriteInt32(score.Value);
        }
    }

    internal static TeamScoresPacket Read(ref PacketReader reader)
    {
        var revision = reader.ReadInt32();
        var count = reader.ReadInt32();
        if (revision <= 0 || count < 0 || count > 4096) 
            throw new InvalidDataException("Invalid team score snapshot.");
       
        var scores = new Dictionary<string, int>();
       
        for (var i = 0; i < count; i++)
        {
            var name = reader.ReadBinaryString();
            var value = reader.ReadInt32();
            if (string.IsNullOrEmpty(name) || name.Length > 4096 || value < 0 || scores.ContainsKey(name))
                throw new InvalidDataException("Invalid team score.");
            scores.Add(name, value);
        }
        
        if (reader.Remaining != 0) 
            throw new InvalidDataException("Invalid team score snapshot length.");
      
        return new TeamScoresPacket(revision, scores);
    }
}