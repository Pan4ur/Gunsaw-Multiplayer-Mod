internal readonly struct PvpDamagePacket : IGamePacket
{
    internal readonly float Amount;
    internal readonly bool Critical;
    internal readonly string Weapon;
    internal readonly short LimbIndex;

    internal PvpDamagePacket(float amount, bool critical, string weapon = "", short limbIndex = -1)
    {
        Amount = amount;
        Critical = critical;
        Weapon = AdvancedPlayerActionPacket.IsShortName(weapon) ? weapon : "";
        LimbIndex = limbIndex;
    }

    public PacketType Type => PacketType.PvpDamage;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        if (!string.IsNullOrEmpty(Weapon) || LimbIndex >= 0)
        {
            PlayerDamagePacket.Damage(Amount, Critical, sourceWeapon: Weapon, limbIndex: LimbIndex).Write(ref writer);
            return;
        }
        writer.WriteSingle(Amount);
        writer.WriteBoolean(Critical);
    }

    internal static PvpDamagePacket Read(ref PacketReader reader)
    {
        var packet = PlayerDamagePacket.Read(ref reader);
        return new PvpDamagePacket(packet.Amount, packet.Critical, packet.SourceWeapon, packet.LimbIndex);
    }
}
