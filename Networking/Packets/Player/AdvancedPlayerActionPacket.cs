internal enum AdvancedPlayerOperation : byte
{
    None, Damage, Heal, Kill, GiveWeapon, RemoveWeapon, ClearInventory, EquipWeapon, SetAmmo, SetLoadout,
    SetHealth, ApplyImpulse, ExitVehicle, ChangeSpecies, Respawn, ChangeTeam,
    GiveItem, RemoveItem, SetConsciousness, ForceRelease, SetLives, SetModifier, DamageBodyPart, RestoreBody, SetObserver, Teleport,
    SetVelocity, SetRotation, SetAngularVelocity
}

internal enum AdvancedPlayerActionStatus : byte
{
    Pending, Applied, InvalidTarget, InvalidArgument, WeaponUnavailable, Blocked, Stale, TimedOut
}

internal readonly struct AdvancedPlayerActionPacket : IGamePacket
{
    internal const int MaxWeaponNameLength = 96;
    internal const int MaxWeapons = 3;
    internal const int MaxTextLength = MaxWeapons * MaxWeaponNameLength + MaxWeapons - 1;
    internal const int MaxPacketLength = 26 + MaxTextLength * 4;
    internal const float MaxHealthAmount = 10000;
    internal const int MaxAmmoAmount = 10000;
    internal static bool IsShortName(string name) =>
        name.Length is > 0 and <= MaxWeaponNameLength && name.IndexOfAny(['\n', '\r', '\0']) < 0;
    internal readonly int Epoch;
    internal readonly int TargetSession;
    internal readonly long Id;
    internal readonly AdvancedPlayerOperation Operation;
    internal readonly AdvancedPlayerActionStatus Status;
    internal readonly float Number;
    internal readonly string Text;
    internal readonly ushort SourcePeer;
    internal readonly int SourceSession;
    internal bool IsResult => Operation == AdvancedPlayerOperation.None;

    internal AdvancedPlayerActionPacket(int epoch, int targetSession, long id, AdvancedPlayerOperation operation,
        float number, string text, AdvancedPlayerActionStatus status = AdvancedPlayerActionStatus.Pending,
        ushort sourcePeer = 0, int sourceSession = 0)
    {
        Epoch = epoch;
        TargetSession = targetSession;
        Id = id;
        Operation = operation;
        Status = status;
        Number = number;
        Text = text;
        SourcePeer = sourcePeer;
        SourceSession = sourceSession;
    }

    internal AdvancedPlayerActionPacket Reply(AdvancedPlayerActionStatus status) =>
        new(Epoch, TargetSession, Id, AdvancedPlayerOperation.None, 0, "", status);

    public PacketType Type => PacketType.AdvancedPlayerAction;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(TargetSession);
        writer.WriteInt64(Id);
        writer.WriteByte((byte)Operation);
        if (IsResult) writer.WriteByte((byte)Status);
        else
        {
            writer.WriteSingle(Number);
            writer.WriteBinaryString(Text);
            if (SourcePeer != 0)
            {
                writer.WriteUInt16(SourcePeer);
                writer.WriteInt32(SourceSession);
            }
        }
    }

    internal static AdvancedPlayerActionPacket Read(ref PacketReader reader)
    {
        if (reader.Remaining > MaxPacketLength) throw new InvalidDataException("Player action is too large.");
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var id = reader.ReadInt64();
        var operation = (AdvancedPlayerOperation)reader.ReadByte();
        if (id <= 0 || operation > AdvancedPlayerOperation.SetAngularVelocity)
            throw new InvalidDataException("Invalid player action header.");
        if (operation == AdvancedPlayerOperation.None)
        {
            var status = (AdvancedPlayerActionStatus)reader.ReadByte();
            if (status is <= AdvancedPlayerActionStatus.Pending or > AdvancedPlayerActionStatus.TimedOut || reader.Remaining != 0)
                throw new InvalidDataException("Invalid player action result.");
            return new AdvancedPlayerActionPacket(epoch, session, id, operation, 0, "", status);
        }
        var number = reader.ReadSingle();
        var payload = reader.ReadBinaryString();
        ushort sourcePeer = 0;
        var sourceSession = 0;
        if (reader.Remaining == sizeof(ushort) + sizeof(int)
            && operation is AdvancedPlayerOperation.Kill or AdvancedPlayerOperation.Damage)
        {
            sourcePeer = reader.ReadUInt16();
            sourceSession = reader.ReadInt32();
            if (sourcePeer == 0) throw new InvalidDataException("Invalid action source.");
        }
        if (float.IsNaN(number) || float.IsInfinity(number) || payload.Length > MaxTextLength || reader.Remaining != 0)
            throw new InvalidDataException("Invalid player action arguments.");
        return new AdvancedPlayerActionPacket(epoch, session, id, operation, number, payload, sourcePeer: sourcePeer, sourceSession: sourceSession);
    }
}
