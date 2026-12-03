internal readonly struct PlayerKillPacket : IGamePacket
{
    internal readonly ushort KillerId;
    internal readonly int? Epoch;
    internal readonly string Weapon;
    internal readonly PlayerDeathCause Cause;

    internal PlayerKillPacket(ushort killerId, int? epoch = null, string weapon = "", PlayerDeathCause cause = PlayerDeathCause.Unknown)
    {
        KillerId = killerId;
        Epoch = epoch;
        Weapon = weapon;
        Cause = cause;
    }

    public PacketType Type => PacketType.PlayerKill;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16(KillerId);
        if (Epoch is not int epoch) return;
        writer.WriteInt32(epoch);
        writer.WriteByte((byte)Cause);
        writer.WriteBinaryString(AdvancedPlayerActionPacket.IsShortName(Weapon) ? Weapon : "");
    }

    internal static PlayerKillPacket Read(ref PacketReader reader)
    {
        var killer = reader.ReadUInt16();
        if (reader.Remaining == 0) return new PlayerKillPacket(killer);
        if (reader.Remaining > 7 + AdvancedPlayerActionPacket.MaxWeaponNameLength * 4)
            throw new InvalidDataException("Invalid kill event metadata.");
        var epoch = reader.ReadInt32();
        var cause = (PlayerDeathCause)reader.ReadByte();
        var weapon = reader.ReadBinaryString();
        if (!Enum.IsDefined(typeof(PlayerDeathCause), cause) || reader.Remaining != 0
            || weapon.Length != 0 && !AdvancedPlayerActionPacket.IsShortName(weapon))
            throw new InvalidDataException("Invalid kill event metadata.");
        return new PlayerKillPacket(killer, epoch, weapon, cause);
    }
}
