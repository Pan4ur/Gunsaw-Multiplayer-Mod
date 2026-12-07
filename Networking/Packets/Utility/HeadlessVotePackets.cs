using GunsawMultiplayer;

internal readonly struct HeadlessVoteStatus(int revision, int id, ushort milliseconds, ushort yes, ushort no, ushort needed, string proposal) : INetworkPacket
{
    internal readonly int Revision = revision;
    internal readonly int Id = id;
    internal readonly ushort Milliseconds = milliseconds;
    internal readonly ushort Yes = yes, No = no, Needed = needed;
    internal readonly string Proposal = proposal;

    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Revision);
        writer.WriteInt32(Id);
        writer.WriteUInt16(Milliseconds);
        writer.WriteUInt16(Yes);
        writer.WriteUInt16(No);
        writer.WriteUInt16(Needed);
        writer.WriteBinaryString(Proposal);
    }

    internal static HeadlessVoteStatus Read(ref PacketReader reader)
    {
        var status = new HeadlessVoteStatus(reader.ReadInt32(), reader.ReadInt32(), reader.ReadUInt16(),
            reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadBinaryString());
        if (status.Milliseconds > HeadlessVote.DurationSeconds * 1000 || status.Proposal.Length > 512)
            throw new InvalidDataException("Invalid vote status.");
        return status;
    }
}

internal readonly struct HeadlessVoteChoice(int id, bool yes) : INetworkPacket
{
    internal readonly int Id = id;
    internal readonly bool Yes = yes;

    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Id);
        writer.WriteBoolean(Yes);
    }

    internal static HeadlessVoteChoice Read(ref PacketReader reader)
    {
        var id = reader.ReadInt32();
        var choice = reader.ReadByte();
        if (choice > 1) throw new InvalidDataException("Invalid vote choice.");
        return new HeadlessVoteChoice(id, choice == 1);
    }
}