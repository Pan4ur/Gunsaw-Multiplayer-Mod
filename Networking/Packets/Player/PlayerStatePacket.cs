using UnityEngine;

internal readonly struct PlayerMotionSample(Vector2 position, Vector2 velocity, float rotation, float angularVelocity)
{
    internal readonly Vector2 Position = position;
    internal readonly Vector2 Velocity = velocity;
    internal readonly float Rotation = rotation;
    internal readonly float AngularVelocity = angularVelocity;

    internal void Write(ref PacketWriter writer)
    {
        writer.WriteSingle(Position.x);
        writer.WriteSingle(Position.y);
        writer.WriteSingle(Velocity.x);
        writer.WriteSingle(Velocity.y);
        writer.WriteSingle(Rotation);
        writer.WriteSingle(AngularVelocity);
    }

    internal static PlayerMotionSample? Read(ref PacketReader reader)
    {
        var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var velocity = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var rotation = reader.ReadSingle();
        var angularVelocity = reader.ReadSingle();
        return Math.Abs(position.x) <= 1000000 && Math.Abs(position.y) <= 1000000
            && Math.Abs(velocity.x) <= 100000 && Math.Abs(velocity.y) <= 100000
            && Math.Abs(rotation) <= 360000 && Math.Abs(angularVelocity) <= 100000
            ? new PlayerMotionSample(position, velocity, rotation, angularVelocity) : null;
    }
}

internal readonly struct PlayerStatePacket : IGamePacket
{
    internal readonly float Health, Stamina, BurnIntensity, SusnessMultiplier, CharacterScale;
    internal readonly bool IsAlive, CanBeGrabbed, HasNoLegs, IsDecapitated, InventoryChanged, IncludesVisualState;
    internal readonly byte ControlState;
    internal readonly ushort Grabber;
    internal readonly bool IsObserver;
    internal readonly int LivesRemaining;
    internal readonly Vector2? AimPosition;
    internal readonly int LogicEpoch;
    internal readonly PlayerDamageSample[] DamageSamples;
    internal readonly PlayerMotionSample? Motion;
    internal readonly PlayerDeathCause DeathCause;
    internal readonly int WeaponSlot, WeaponAmmo;
    internal readonly ulong[] InventorySpriteIds;
    internal readonly PlayerSnapshotLineState WeaponLaser;
    internal readonly PlayerSnapshotScarfState Scarf;
    internal readonly PlayerSnapshotVisualState? VisualState;
    internal readonly bool[] LimbDismembered, LimbBurning;
    internal readonly PlayerSnapshotTailState[] TailBases, Tails;

    internal PlayerStatePacket(float health, bool isAlive, float stamina, byte controlState, bool canBeGrabbed,
        float burnIntensity, bool hasNoLegs, bool isDecapitated, int weaponSlot, int weaponAmmo,
        ulong[] inventorySpriteIds, bool inventoryChanged, PlayerSnapshotLineState weaponLaser,
        PlayerSnapshotScarfState scarf, bool includesVisualState, PlayerSnapshotVisualState? visualState,
        PlayerDeathCause deathCause, float susnessMultiplier, float characterScale, PlayerSnapshotLimbState[] limbs,
        PlayerSnapshotTailState[] tailBases, PlayerSnapshotTailState[] tails, ushort grabber = 0, bool isObserver = false,
        int livesRemaining = -1, Vector2? aimPosition = null, int logicEpoch = 0,
        PlayerDamageSample[]? damageSamples = null, PlayerMotionSample? motion = null)
    {
        Health = health;
        IsAlive = isAlive;
        Stamina = stamina;
        ControlState = controlState;
        Grabber = grabber;
        IsObserver = isObserver;
        LivesRemaining = livesRemaining;
        AimPosition = aimPosition;
        LogicEpoch = logicEpoch;
        DamageSamples = damageSamples ?? [];
        Motion = motion;
        CanBeGrabbed = canBeGrabbed;
        BurnIntensity = burnIntensity;
        HasNoLegs = hasNoLegs;
        IsDecapitated = isDecapitated;
        WeaponSlot = weaponSlot;
        WeaponAmmo = weaponAmmo;
        InventorySpriteIds = inventorySpriteIds ?? [];
        InventoryChanged = inventoryChanged;
        WeaponLaser = weaponLaser;
        Scarf = scarf;
        IncludesVisualState = includesVisualState;
        VisualState = visualState;
        DeathCause = deathCause;
        SusnessMultiplier = susnessMultiplier;
        CharacterScale = characterScale;
        LimbDismembered = new bool[limbs == null ? 0 : limbs.Length];
        LimbBurning = new bool[LimbDismembered.Length];
        for (var i = 0; i < LimbDismembered.Length; i++)
        {
            LimbDismembered[i] = limbs[i].Dismembered;
            LimbBurning[i] = limbs[i].Burning;
        }

        TailBases = tailBases ?? [];
        Tails = tails ?? [];
    }

    public PacketType Type => PacketType.PlayerState;
    
    public DeliverySettings Settings => new(false, true, true);

    public void Write(ref PacketWriter writer)
    {
        writer.WriteSingle(Health);
        writer.WriteBoolean(IsAlive);
        writer.WriteSingle(Stamina);
        writer.WriteByte(ControlState);
        writer.WriteBoolean(CanBeGrabbed);
        writer.WriteSingle(BurnIntensity);
        writer.WriteBoolean(HasNoLegs);
        writer.WriteBoolean(IsDecapitated);
        writer.WriteInt32(WeaponSlot);
        writer.WriteInt32(WeaponAmmo);
        writer.WriteUInt16((ushort)InventorySpriteIds.Length);
        writer.WriteBoolean(InventoryChanged);
        if (InventoryChanged)
            foreach (var id in InventorySpriteIds)
                writer.WriteUInt64(id);
        PlayerSnapshotPacket.WriteLine(ref writer, WeaponLaser);
        PlayerSnapshotPacket.WriteScarf(ref writer, Scarf);
        writer.WriteBoolean(IncludesVisualState);
        if (IncludesVisualState) PlayerSnapshotPacket.WriteVisualState(ref writer, VisualState.Value);
        writer.WriteByte((byte)DeathCause);
        writer.WriteSingle(SusnessMultiplier);
        writer.WriteSingle(CharacterScale);
        writer.WriteUInt16((ushort)LimbDismembered.Length);
        for (var i = 0; i < LimbDismembered.Length; i++)
        {
            writer.WriteBoolean(LimbDismembered[i]);
            writer.WriteBoolean(LimbBurning[i]);
        }

        WriteTailVisuals(ref writer, TailBases);
        WriteTailVisuals(ref writer, Tails);
        if (DamageSamples.Length > 0 || Motion.HasValue)
        {
            writer.WriteByte(0xDA);
            writer.WriteUInt16(Grabber);
            writer.WriteBoolean(IsObserver);
            writer.WriteInt32(LivesRemaining);
            writer.WriteBoolean(AimPosition.HasValue);
            if (AimPosition is Vector2 extendedAim)
            {
                writer.WriteSingle(extendedAim.x);
                writer.WriteSingle(extendedAim.y);
            }
            writer.WriteInt32(LogicEpoch);
            writer.WriteBoolean(Motion.HasValue);
            if (Motion is PlayerMotionSample motion) motion.Write(ref writer);
            writer.WriteByte((byte)DamageSamples.Length);
            foreach (var sample in DamageSamples) sample.Write(ref writer);
            return;
        }
        if (Grabber != 0 || IsObserver || LivesRemaining >= 0 || AimPosition.HasValue) writer.WriteUInt16(Grabber);
        if (IsObserver || LivesRemaining >= 0 || AimPosition.HasValue) writer.WriteBoolean(IsObserver);
        if (LivesRemaining >= 0) writer.WriteUInt16((ushort)LivesRemaining);
        if (AimPosition is Vector2 aim)
        {
            writer.WriteSingle(aim.x);
            writer.WriteSingle(aim.y);
        }
    }

    internal static PlayerStatePacket Read(ref PacketReader reader)
    {
        var health = reader.ReadSingle();
        var alive = reader.ReadBoolean();
        var stamina = reader.ReadSingle();
        var control = reader.ReadByte();
        var canBeGrabbed = reader.ReadBoolean();
        var burn = reader.ReadSingle();
        var noLegs = reader.ReadBoolean();
        var decapitated = reader.ReadBoolean();
        var weaponSlot = reader.ReadInt32();
        var weaponAmmo = reader.ReadInt32();
        var inventory = new ulong[reader.ReadUInt16()];
        var inventoryChanged = reader.ReadBoolean();
        if (inventoryChanged)
            for (var i = 0; i < inventory.Length; i++)
                inventory[i] = reader.ReadUInt64();
        var laser = PlayerSnapshotPacket.ReadLine(ref reader);
        var scarf = PlayerSnapshotPacket.ReadScarf(ref reader);
        var includesVisual = reader.ReadBoolean();
        var visual = includesVisual
            ? (PlayerSnapshotVisualState?)PlayerSnapshotPacket.ReadVisualState(ref reader)
            : null;
        var deathCause = reader.Remaining > 0 ? (PlayerDeathCause)reader.ReadByte() : PlayerDeathCause.Unknown;
        var susness = reader.Remaining >= sizeof(float) ? reader.ReadSingle() : 1f;
        var scale = reader.Remaining >= sizeof(float) ? reader.ReadSingle() : 1f;
        var limbs = new PlayerSnapshotLimbState[reader.Remaining >= sizeof(ushort) ? reader.ReadUInt16() : 0];
        for (var i = 0; i < limbs.Length; i++)
            limbs[i] = new PlayerSnapshotLimbState(default(PlayerSnapshotPose), reader.ReadBoolean(),
                reader.ReadBoolean());
        var tailBases = ReadTailVisuals(ref reader);
        var tails = ReadTailVisuals(ref reader);
        var extensionLength = reader.Remaining;
        var includesLogic = extensionLength >= 14 && reader.ReadByte() == 0xDA;
        var includesAim = extensionLength is 11 or 13;
        var includesLives = extensionLength is 5 or 13;
        var grabber = includesLogic || extensionLength is 2 or 3 || includesAim || includesLives ? reader.ReadUInt16() : (ushort)0;
        var isObserver = (includesLogic || extensionLength == 3 || includesAim || includesLives) && reader.ReadBoolean();
        var livesRemaining = includesLogic ? reader.ReadInt32() : includesLives ? reader.ReadUInt16() : -1;
        Vector2? aim = null;
        if (includesAim || includesLogic && reader.ReadBoolean())
        {
            var x = reader.ReadSingle();
            var y = reader.ReadSingle();
            if (Math.Abs(x) <= 100000f && Math.Abs(y) <= 100000f) aim = new Vector2(x, y);
        }
        var logicEpoch = 0;
        PlayerMotionSample? motion = null;
        PlayerDamageSample[]? damageSamples = null;
        if (includesLogic)
        {
            logicEpoch = reader.ReadInt32();
            if (reader.ReadBoolean()) motion = PlayerMotionSample.Read(ref reader);
            var count = reader.ReadByte();
            if (count > PlayerDamageSample.Limit) throw new InvalidDataException("Invalid player damage sample count.");
            if (count > 0)
            {
                damageSamples = new PlayerDamageSample[count];
                for (var index = 0; index < count; index++)
                    damageSamples[index] = PlayerDamageSample.Read(ref reader);
            }
        }
        return new PlayerStatePacket(health, alive, stamina, control, canBeGrabbed, burn, noLegs, decapitated,
            weaponSlot, weaponAmmo, inventory, inventoryChanged, laser, scarf, includesVisual, visual,
            deathCause, susness, scale, limbs, tailBases, tails, grabber, isObserver, livesRemaining, aim, logicEpoch, damageSamples, motion);
    }

    private static void WriteTailVisuals(ref PacketWriter writer, PlayerSnapshotTailState[] tails)
    {
        writer.WriteUInt16((ushort)tails.Length);
        foreach (var tail in tails)
        {
            var colors = tail.Colors ?? [];
            writer.WriteByte((byte)colors.Length);
            foreach (var color in colors)
            {
                writer.WriteByte(color.r);
                writer.WriteByte(color.g);
                writer.WriteByte(color.b);
                writer.WriteByte(color.a);
            }
        }
    }

    private static PlayerSnapshotTailState[] ReadTailVisuals(ref PacketReader reader)
    {
        var tails = new PlayerSnapshotTailState[reader.ReadUInt16()];
        for (var i = 0; i < tails.Length; i++)
        {
            var colors = new Color32[reader.ReadByte()];
            for (var j = 0; j < colors.Length; j++)
                colors[j] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(),
                    reader.ReadByte());
            tails[i] = new PlayerSnapshotTailState(0f, 0f, 0f, false, colors);
        }

        return tails;
    }
}
