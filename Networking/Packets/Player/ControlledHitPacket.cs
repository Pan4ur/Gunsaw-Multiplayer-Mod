internal readonly struct ControlledHitPacket(int epoch, ushort target, int targetSession, PlayerDamagePacket damage, PlayerDamagePacket? wound = null, long hitId = 0) : IGamePacket
{
    internal readonly int Epoch = epoch;
    internal readonly ushort Target = target;
    internal readonly int TargetSession = targetSession;
    internal readonly PlayerDamagePacket Damage = damage;
    internal readonly PlayerDamagePacket? Wound = wound;
    internal readonly long HitId = hitId;

    public PacketType Type => PacketType.ControlledHit;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteUInt16(Target);
        writer.WriteInt32(TargetSession);
        writer.WriteInt64(HitId);
        writer.WriteSingle(Damage.Amount);
        writer.WriteBoolean(Damage.Critical);
        writer.WriteUInt16(Damage.SourcePeerId);
        writer.WriteBinaryString(Damage.SourceName);
        writer.WriteBinaryString(Damage.SourceWeapon);
        writer.WriteInt16(Damage.LimbIndex);
        writer.WriteBoolean(Wound.HasValue);
        if (Wound is PlayerDamagePacket wound) wound.Write(ref writer);
    }

    internal static ControlledHitPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var target = reader.ReadUInt16();
        var session = reader.ReadInt32();
        var hitId = reader.ReadInt64();
        var amount = reader.ReadSingle();
        var critical = reader.ReadBoolean();
        var source = reader.ReadUInt16();
        var name = reader.ReadBinaryString();
        var weapon = reader.ReadBinaryString();
        var limb = reader.ReadInt16();
        PlayerDamagePacket? wound = reader.ReadBoolean() ? PlayerDamagePacket.Read(ref reader) : null;
        if (target == 0 || hitId < 0 || !(amount > 0 && amount <= AdvancedPlayerActionPacket.MaxHealthAmount) || limb < -1 ||
            name.Length > 128 || weapon.Length != 0 && !AdvancedPlayerActionPacket.IsShortName(weapon) ||
            wound is PlayerDamagePacket effect && (effect.Effect != PlayerDamageEffect.Wound || effect.LimbIndex < 0 || effect.LimbIndex != limb ||
                !(effect.BaseDamage >= 0 && effect.BaseDamage <= AdvancedPlayerActionPacket.MaxHealthAmount) ||
                !(Math.Abs(effect.LocalPointX) <= 1000 && Math.Abs(effect.LocalPointY) <= 1000 &&
                  Math.Abs(effect.DirectionX) <= 10 && Math.Abs(effect.DirectionY) <= 10 &&
                  Math.Abs(effect.HitKnockbackX) <= 10000 && Math.Abs(effect.HitKnockbackY) <= 10000) ||
                effect.WeaponSprite.Length > 128 || effect.WoundSprite.Length > 128) || reader.Remaining != 0)
            throw new InvalidDataException("Invalid controlled hit.");
        return new ControlledHitPacket(epoch, target, session, PlayerDamagePacket.Damage(amount, critical, source != 0, source,
            name, weapon, limb), wound, hitId);
    }
}