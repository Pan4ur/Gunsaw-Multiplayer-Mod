internal readonly struct NpcDamagePacket : IGamePacket
{
    internal readonly ulong NpcId;
    internal readonly float Amount;
    internal readonly bool Critical;
    internal readonly bool IsRozaShot;
    internal readonly string? Weapon;
    internal readonly int Epoch;

    internal NpcDamagePacket(ulong npcId, float amount, bool critical, bool isRozaShot = false, string? weapon = null, int epoch = 0)
    {
        NpcId = npcId;
        Amount = amount;
        Critical = critical;
        IsRozaShot = isRozaShot;
        Weapon = weapon;
        Epoch = epoch;
    }

    public PacketType Type => PacketType.NpcDamage;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt64(NpcId);
        writer.WriteSingle(Amount);
        writer.WriteBoolean(Critical);
        if (IsRozaShot || Weapon != null) writer.WriteBoolean(IsRozaShot);
        if (Weapon != null)
        {
            writer.WriteInt32(Epoch);
            writer.WriteBinaryString(Weapon);
        }
    }

    internal static NpcDamagePacket Read(ref PacketReader reader)
    {
        var id = reader.ReadUInt64();
        var amount = reader.ReadSingle();
        var critical = reader.ReadBoolean();
        var roza = reader.Remaining > 0 && reader.ReadBoolean();
        if (reader.Remaining == 0) return new NpcDamagePacket(id, amount, critical, roza);
        if (reader.Remaining > 4 + 2 + AdvancedPlayerActionPacket.MaxWeaponNameLength * 4)
            throw new InvalidDataException("Invalid NPC damage weapon data.");
        var epoch = reader.ReadInt32();
        var weapon = reader.ReadBinaryString();
        if (!AdvancedPlayerActionPacket.IsShortName(weapon) || reader.Remaining != 0)
            throw new InvalidDataException("Invalid NPC damage weapon data.");
        return new NpcDamagePacket(id, amount, critical, roza, weapon, epoch);
    }
}
