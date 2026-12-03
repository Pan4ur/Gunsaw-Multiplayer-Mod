internal enum AdvancedWeaponActivity : byte { Reloaded, PickedUp, Dropped, Hit }

internal readonly struct ReloadEffectPacket : IGamePacket
{
    internal readonly bool Mag;
    internal readonly string? ActivityWeapon;
    internal readonly AdvancedWeaponActivity Activity;
    internal readonly ushort Attacker;
    internal readonly int Epoch;

    internal ReloadEffectPacket(bool val) => Mag = val;
    internal ReloadEffectPacket(string weapon, AdvancedWeaponActivity activity, ushort attacker = 0, int epoch = 0)
    {
        ActivityWeapon = weapon;
        Activity = activity;
        Attacker = attacker;
        Epoch = epoch;
    }

    internal static string Operation(AdvancedWeaponActivity activity) => activity switch
    {
        AdvancedWeaponActivity.PickedUp => "WEAPONPICKEDUP",
        AdvancedWeaponActivity.Dropped => "WEAPONDROPPED",
        AdvancedWeaponActivity.Hit => "WEAPONHIT",
        _ => "WEAPONRELOADED"
    };

    public PacketType Type => PacketType.ReloadEffect;
    
    public DeliverySettings Settings => DeliverySettings.Default;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteBoolean(Mag);
        if (ActivityWeapon == null) return;
        writer.WriteBinaryString(ActivityWeapon);
        if (Activity != AdvancedWeaponActivity.Reloaded) writer.WriteByte((byte)Activity);
        if (Activity == AdvancedWeaponActivity.Hit)
        {
            writer.WriteUInt16(Attacker);
            writer.WriteInt32(Epoch);
        }
    }

    internal static ReloadEffectPacket Read(ref PacketReader reader)
    {
        var mag = reader.ReadBoolean();
        if (reader.Remaining == 0) return new ReloadEffectPacket(mag);
        var name = reader.ReadBinaryString();
        var activity = reader.Remaining == 0 ? AdvancedWeaponActivity.Reloaded : (AdvancedWeaponActivity)reader.ReadByte();
        var attacker = activity == AdvancedWeaponActivity.Hit ? reader.ReadUInt16() : (ushort)0;
        var epoch = activity == AdvancedWeaponActivity.Hit ? reader.ReadInt32() : 0;
        if (mag || reader.Remaining != 0 || !AdvancedPlayerActionPacket.IsShortName(name) || activity > AdvancedWeaponActivity.Hit
            || activity == AdvancedWeaponActivity.Hit && attacker == 0)
            throw new InvalidDataException("Invalid weapon activity packet.");
        return new ReloadEffectPacket(name, activity, attacker, epoch);
    }
}
