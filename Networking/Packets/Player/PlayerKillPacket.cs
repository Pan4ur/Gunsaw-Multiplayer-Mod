internal readonly struct PlayerKillPacket : IGamePacket
{
    internal readonly ushort KillerId;
    internal readonly int? Epoch;
    internal readonly string Weapon;
    internal readonly PlayerDeathCause Cause;
    internal readonly string? KillerName;

    internal PlayerKillPacket(ushort killerId, int? epoch = null, string weapon = "", PlayerDeathCause cause = PlayerDeathCause.Unknown, string? killerName = null)
    {
        KillerId = killerId;
        Epoch = epoch;
        Weapon = weapon;
        Cause = cause;
        KillerName = killerName;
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
        if (KillerName != null)
            writer.WriteBinaryString(AdvancedPlayerActionPacket.IsShortName(KillerName) ? KillerName : "");
    }

    internal static PlayerKillPacket Read(ref PacketReader reader)
    {
        var killer = reader.ReadUInt16();
        if (reader.Remaining == 0) return new PlayerKillPacket(killer);
        if (reader.Remaining > 9 + AdvancedPlayerActionPacket.MaxWeaponNameLength * 8)
            throw new InvalidDataException("Invalid kill event metadata.");
        var epoch = reader.ReadInt32();
        var cause = (PlayerDeathCause)reader.ReadByte();
        var weapon = reader.ReadBinaryString();
        var killerName = reader.Remaining == 0 ? null : reader.ReadBinaryString();
        if (!Enum.IsDefined(typeof(PlayerDeathCause), cause) || reader.Remaining != 0
            || weapon.Length != 0 && !AdvancedPlayerActionPacket.IsShortName(weapon)
            || !string.IsNullOrEmpty(killerName) && !AdvancedPlayerActionPacket.IsShortName(killerName))
            throw new InvalidDataException("Invalid kill event metadata.");
        return new PlayerKillPacket(killer, epoch, weapon, cause, killerName);
    }
}
