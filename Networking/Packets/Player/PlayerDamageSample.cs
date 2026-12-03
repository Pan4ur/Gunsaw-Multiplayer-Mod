internal readonly struct PlayerDamageSample
{
    internal const int Limit = 8;
    internal readonly uint Sequence;
    internal readonly float Before;
    internal readonly float After;
    internal readonly ushort Attacker;
    internal readonly int AttackerSession;
    internal readonly string AttackerName;
    internal readonly string Weapon;
    internal readonly short Limb;

    internal PlayerDamageSample(uint sequence, float before, float after, ushort attacker, string attackerName, string weapon, short limb, int attackerSession = 0)
    {
        Sequence = sequence;
        Before = before;
        After = after;
        Attacker = attacker;
        AttackerSession = attackerSession;
        AttackerName = attackerName;
        Weapon = weapon;
        Limb = limb;
    }

    internal void Write(ref PacketWriter writer)
    {
        writer.WriteUInt32(Sequence);
        writer.WriteSingle(Before);
        writer.WriteSingle(After);
        writer.WriteUInt16(Attacker);
        writer.WriteInt32(AttackerSession);
        writer.WriteBinaryString(AttackerName);
        writer.WriteBinaryString(Weapon);
        writer.WriteInt16(Limb);
    }

    internal static PlayerDamageSample Read(ref PacketReader reader)
    {
        var sequence = reader.ReadUInt32();
        var before = reader.ReadSingle();
        var after = reader.ReadSingle();
        var attacker = reader.ReadUInt16();
        var attackerSession = reader.ReadInt32();
        var name = reader.ReadBinaryString();
        var weapon = reader.ReadBinaryString();
        var limb = reader.ReadInt16();
        if (!(before > after) || Math.Abs(before) > 1000000f || Math.Abs(after) > 1000000f ||
            name.Length > 128 || weapon.Length > 128 || limb < -1)
            throw new InvalidDataException("Invalid player damage sample.");
        return new PlayerDamageSample(sequence, before, after, attacker, name, weapon, limb, attackerSession);
    }
}