internal enum InteractionType : byte
{
    WeaponPickup = 1,
    WeaponAmmoGet = 2,
    ButtonActivate = 3,
    DoorActivate = 4,
    ZoneActivate = 5,
    VehicleDamage = 7,
    DroneDamage = 8,
    WeaponDrop = 9,
    LampBreak = 10,
    WorldHistoryRequest = 11,
    StationUse = 12,
    StationUsed = 13,
    LogicInteractionUse = 14,
    LogicInteractionUsed = 15,
    WeaponPickupRequest = 16,
    WeaponPickupDecision = 17
}

internal readonly struct VehicleCollisionContact(float pointX, float pointY, float impulseX, float impulseY)
{
    internal readonly float PointX = pointX;
    internal readonly float PointY = pointY;
    internal readonly float ImpulseX = impulseX;
    internal readonly float ImpulseY = impulseY;
}

internal readonly struct WorldInteractionPacket : IGamePacket
{
    internal readonly InteractionType InteractionType;
    internal readonly ulong TargetId;
    internal readonly int WeaponSlot;
    internal readonly ulong PreviousWeaponId;
    internal readonly int PreviousAmmo;
    internal readonly bool ClientOwnsWeapon;
    internal readonly float PositionX;
    internal readonly float PositionY;
    internal readonly float PositionZ;
    internal readonly float Damage;
    internal readonly bool Manual;
    internal readonly bool Collision;
    internal readonly int? SceneEpoch;
    internal readonly int PickupRequestId;
    internal readonly VehicleCollisionContact? VehicleContact;

    public WorldInteractionPacket(InteractionType type, ulong targetId, int weaponSlot = 0, ulong previousWeaponId = 0, int previousAmmo = 0,
        bool clientOwnsWeapon = false, float positionX = 0f, float positionY = 0f, float positionZ = 0f, float damage = 0f,
        bool manual = false, bool collision = false, int? sceneEpoch = null, int pickupRequestId = 0,
        VehicleCollisionContact? vehicleContact = null)
    {
        InteractionType = type;
        TargetId = targetId;
        WeaponSlot = weaponSlot;
        PreviousWeaponId = previousWeaponId;
        PreviousAmmo = previousAmmo;
        ClientOwnsWeapon = clientOwnsWeapon;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        Damage = damage;
        Manual = manual;
        Collision = collision;
        SceneEpoch = sceneEpoch;
        PickupRequestId = pickupRequestId;
        VehicleContact = vehicleContact;
    }

    public PacketType Type => PacketType.WorldInteraction;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteByte((byte)InteractionType);
        writer.WriteUInt64(TargetId);
        switch (InteractionType)
        {
            case InteractionType.StationUse:
            case InteractionType.ButtonActivate:
            case InteractionType.DoorActivate:
                return;
            case InteractionType.LogicInteractionUse:
                writer.WriteInt32(SceneEpoch ?? throw new InvalidOperationException("Interaction requires a scene epoch."));
                return;
            case InteractionType.WeaponPickupRequest:
            case InteractionType.WeaponPickupDecision:
                WritePickupIdentity(ref writer);
                if (InteractionType == InteractionType.WeaponPickupDecision) writer.WriteBoolean(Manual);
                return;
            case InteractionType.LogicInteractionUsed:
                writer.WriteInt32(SceneEpoch ?? throw new InvalidOperationException("Interaction requires a scene epoch."));
                goto case InteractionType.StationUsed;
            case InteractionType.StationUsed:
                writer.WriteUInt16((ushort)WeaponSlot);
                writer.WriteBoolean(Manual);
                writer.WriteInt32(PreviousAmmo);
                writer.WriteSingle(Damage);
                return;
            case InteractionType.ZoneActivate:
                writer.WriteBoolean(Manual);
                return;
            case InteractionType.VehicleDamage:
                writer.WriteSingle(Damage);
                writer.WriteBoolean(Collision);
                if (Collision && VehicleContact is { } contact)
                {
                    writer.WriteSingle(contact.PointX);
                    writer.WriteSingle(contact.PointY);
                    writer.WriteSingle(contact.ImpulseX);
                    writer.WriteSingle(contact.ImpulseY);
                }
                return;
            case InteractionType.DroneDamage:
                writer.WriteSingle(Damage);
                return;
            case InteractionType.LampBreak:
                writer.WriteSingle(PositionX); 
                writer.WriteSingle(PositionY);
                return;
            case InteractionType.WorldHistoryRequest:
                return;
            default:
                writer.WriteInt32(WeaponSlot);
                writer.WriteUInt64(PreviousWeaponId);
                writer.WriteInt32(PreviousAmmo);
                writer.WriteBoolean(ClientOwnsWeapon);
                writer.WriteSingle(PositionX);
                writer.WriteSingle(PositionY);
                if (InteractionType == InteractionType.WeaponPickup && PickupRequestId > 0) WritePickupIdentity(ref writer);
                return;
        }
    }

    private void WritePickupIdentity(ref PacketWriter writer)
    {
        writer.WriteInt32(SceneEpoch ?? throw new InvalidOperationException("Pickup requires a scene epoch."));
        writer.WriteInt32(PickupRequestId);
    }

    internal static WorldInteractionPacket Read(ref PacketReader reader)
    {
        var operation = (InteractionType)reader.ReadByte();
        var targetId = reader.ReadUInt64();
        switch (operation)
        {
            case InteractionType.StationUse: return new WorldInteractionPacket(operation, targetId);
            case InteractionType.LogicInteractionUse:
                if (reader.Remaining != sizeof(int)) throw new InvalidDataException("Invalid interaction request length.");
                return new WorldInteractionPacket(operation, targetId, sceneEpoch: reader.ReadInt32());
            case InteractionType.WeaponPickupRequest:
            case InteractionType.WeaponPickupDecision:
                if (targetId == 0 || reader.Remaining != (operation == InteractionType.WeaponPickupRequest ? 8 : 9))
                    throw new InvalidDataException("Invalid pickup request.");
                var pickupEpoch = reader.ReadInt32();
                var request = reader.ReadInt32();
                if (request <= 0) throw new InvalidDataException("Invalid pickup request ID.");
                return new WorldInteractionPacket(operation, targetId,
                    manual: operation == InteractionType.WeaponPickupDecision && reader.ReadBoolean(),
                    sceneEpoch: pickupEpoch, pickupRequestId: request);
            case InteractionType.LogicInteractionUsed:
                if (reader.Remaining != 15) throw new InvalidDataException("Invalid interaction state length.");
                var epoch = reader.ReadInt32();
                return new WorldInteractionPacket(operation, targetId, weaponSlot: reader.ReadUInt16(), manual: reader.ReadBoolean(),
                    previousAmmo: reader.ReadInt32(), damage: reader.ReadSingle(), sceneEpoch: epoch);
            case InteractionType.StationUsed: return new WorldInteractionPacket(operation, targetId, weaponSlot: reader.ReadUInt16(), manual: reader.ReadBoolean(), previousAmmo: reader.ReadInt32(), damage: reader.ReadSingle());
            case InteractionType.ButtonActivate: return new WorldInteractionPacket(InteractionType.ButtonActivate, targetId);
            case InteractionType.DoorActivate: return new WorldInteractionPacket(InteractionType.DoorActivate, targetId);
            case InteractionType.ZoneActivate: return new WorldInteractionPacket(InteractionType.ZoneActivate,targetId, manual: reader.ReadBoolean());
            case InteractionType.VehicleDamage:
                var damage = reader.ReadSingle();
                var collision = reader.ReadBoolean();
                VehicleCollisionContact? contact = null;
                if (reader.Remaining != 0)
                {
                    if (!collision || reader.Remaining != 4 * sizeof(float))
                        throw new InvalidDataException("Invalid vehicle collision contact length.");
                    contact = new VehicleCollisionContact(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }
                return new WorldInteractionPacket(operation, targetId, damage: damage, collision: collision, vehicleContact: contact);
            case InteractionType.DroneDamage: return new WorldInteractionPacket(InteractionType.DroneDamage, targetId, damage: reader.ReadSingle());
            case InteractionType.LampBreak: return new WorldInteractionPacket(InteractionType.LampBreak, targetId, positionX: reader.ReadSingle(), positionY: reader.ReadSingle());
            case InteractionType.WorldHistoryRequest: return new WorldInteractionPacket(operation, targetId);
            case InteractionType.WeaponPickup:
                var slot = reader.ReadInt32();
                var previousWeapon = reader.ReadUInt64();
                var previousAmmo = reader.ReadInt32();
                var ownsWeapon = reader.ReadBoolean();
                var x = reader.ReadSingle();
                var y = reader.ReadSingle();
                if (reader.Remaining == 0)
                    return new WorldInteractionPacket(operation, targetId, slot, previousWeapon, previousAmmo, ownsWeapon, x, y);
                if (reader.Remaining != 8) throw new InvalidDataException("Invalid weapon pickup length.");
                var controlledEpoch = reader.ReadInt32();
                var controlledRequest = reader.ReadInt32();
                if (controlledRequest <= 0) throw new InvalidDataException("Invalid pickup request ID.");
                return new WorldInteractionPacket(operation, targetId, slot, previousWeapon, previousAmmo, ownsWeapon, x, y,
                    sceneEpoch: controlledEpoch, pickupRequestId: controlledRequest);
            case InteractionType.WeaponAmmoGet: return new WorldInteractionPacket(InteractionType.WeaponAmmoGet, targetId, reader.ReadInt32(), reader.ReadUInt64(), reader.ReadInt32(), reader.ReadBoolean(), reader.ReadSingle(), reader.ReadSingle());
            case InteractionType.WeaponDrop: return new WorldInteractionPacket(InteractionType.WeaponDrop, 0UL, reader.ReadInt32(), reader.ReadUInt64(), reader.ReadInt32(), reader.ReadBoolean() ? false : false, reader.ReadSingle(), reader.ReadSingle());
            
            default: throw new InvalidDataException("Unknown world interaction operation.");
        }
    }
}
