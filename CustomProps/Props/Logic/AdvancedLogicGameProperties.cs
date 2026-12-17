internal static class AdvancedLogicGameProperties
{
    [Flags]
    internal enum Target { Player = 1, Body = 2, Entity = 4, Prop = 8 }
    internal enum WriteMode { ReadOnly, HostPhysics, WorldPhysics, Offline, LegacyProp, OwnerCommand, Health, Enabled, InfoScreen }

    internal readonly struct Property(string name, AdvancedLogicType type, Target target,
        WriteMode write = WriteMode.ReadOnly, Target? writeTarget = null)
    {
        internal readonly string Name = name;
        internal readonly AdvancedLogicType Type = type;
        internal readonly Target Target = target;
        internal readonly WriteMode Write = write;
        internal readonly Target WriteTarget = writeTarget ?? target;
        internal bool CanAwaitOwner => Write is WriteMode.HostPhysics or WriteMode.Health;
    }

    private const Target Any = Target.Player | Target.Body | Target.Entity | Target.Prop;
    private const Target Character = Target.Player | Target.Body;
    private const Target Physical = Target.Body | Target.Entity;
    internal static readonly Property[] Definitions =
    [
        new("Health", AdvancedLogicType.Float, Character | Target.Entity, WriteMode.Health),
        new("MaxHealth", AdvancedLogicType.Float, Character),
        new("IsAlive", AdvancedLogicType.Boolean, Character),
        new("IsConscious", AdvancedLogicType.Boolean, Character),
        new("IsObserver", AdvancedLogicType.Boolean, Target.Player),
        new("Position", AdvancedLogicType.Vector2, Any, WriteMode.HostPhysics, Physical | Target.Player),
        new("Velocity", AdvancedLogicType.Vector2, Physical | Target.Player, WriteMode.HostPhysics),
        new("Rotation", AdvancedLogicType.Float, Any, WriteMode.HostPhysics, Physical | Target.Player),
        new("AngularVelocity", AdvancedLogicType.Float, Physical | Target.Player, WriteMode.HostPhysics),
        new("Mass", AdvancedLogicType.Float, Physical | Target.Player, WriteMode.WorldPhysics),
        new("GravityScale", AdvancedLogicType.Float, Physical | Target.Player, WriteMode.WorldPhysics),
        new("Friction", AdvancedLogicType.Float, Physical | Target.Player, WriteMode.WorldPhysics),
        new("Bounciness", AdvancedLogicType.Float, Physical | Target.Player, WriteMode.WorldPhysics),
        new("PhysicsEnabled", AdvancedLogicType.Boolean, Physical | Target.Player, WriteMode.WorldPhysics),
        new("IsGrounded", AdvancedLogicType.Boolean, Character),
        new("IsInVehicle", AdvancedLogicType.Boolean, Character),
        new("CurrentVehicle", AdvancedLogicType.EntityRef, Character),
        new("Team", AdvancedLogicType.String, Character),
        new("Name", AdvancedLogicType.String, Any),
        new("Species", AdvancedLogicType.String, Character),
        new("FacingDirection", AdvancedLogicType.Float, Character),
        new("AimPosition", AdvancedLogicType.Vector2, Character),
        new("AimDirection", AdvancedLogicType.Vector2, Character),
        new("CurrentWeapon", AdvancedLogicType.String, Character),
        new("MagazineAmmo", AdvancedLogicType.Integer, Character),
        new("Inventory", AdvancedLogicType.Array, Target.Player),
        new("Tags", AdvancedLogicType.Array, Any),
        new("IsGrabbed", AdvancedLogicType.Boolean, Target.Player),
        new("GrabbedBy", AdvancedLogicType.EntityRef, Target.Player),
        new("IsCarried", AdvancedLogicType.Boolean, Target.Player),
        new("Carrier", AdvancedLogicType.PlayerRef, Target.Player),
        new("Kills", AdvancedLogicType.Integer, Target.Player),
        new("Deaths", AdvancedLogicType.Integer, Target.Player),
        new("Headshots", AdvancedLogicType.Integer, Target.Player),
        new("LivesRemaining", AdvancedLogicType.Integer, Target.Player),
        new("SpeedMultiplier", AdvancedLogicType.Float, Target.Player, WriteMode.OwnerCommand),
        new("JumpMultiplier", AdvancedLogicType.Float, Target.Player, WriteMode.OwnerCommand),
        new("GravityMultiplier", AdvancedLogicType.Float, Target.Player, WriteMode.OwnerCommand),
        new("DamageMultiplier", AdvancedLogicType.Float, Target.Player, WriteMode.OwnerCommand),
        new("DamageReceivedMultiplier", AdvancedLogicType.Float, Target.Player, WriteMode.OwnerCommand),
        new("InputEnabled", AdvancedLogicType.Boolean, Target.Player, WriteMode.OwnerCommand),
        new("Invulnerable", AdvancedLogicType.Boolean, Target.Player, WriteMode.OwnerCommand),
        new("Scale", AdvancedLogicType.Float, Any, WriteMode.WorldPhysics),
        new("Color", AdvancedLogicType.Color, Any, WriteMode.WorldPhysics),
        new("Opacity", AdvancedLogicType.Float, Any, WriteMode.WorldPhysics),
        new("Visible", AdvancedLogicType.Boolean, Any, WriteMode.WorldPhysics),
        new("CollisionEnabled", AdvancedLogicType.Boolean, Physical | Target.Player, WriteMode.WorldPhysics),
        new("Enabled", AdvancedLogicType.Boolean, Any, WriteMode.Enabled, Physical | Target.Prop),
        new("ObjectType", AdvancedLogicType.String, Any),
        new("UID", AdvancedLogicType.String, Target.Prop),
        new("MessageText", AdvancedLogicType.String, Target.Prop, WriteMode.LegacyProp),
        new("InfoScreenText", AdvancedLogicType.String, Target.Prop, WriteMode.InfoScreen)
    ];

    private static readonly Dictionary<string, Property> byName =
        Definitions.ToDictionary(property => property.Name, StringComparer.OrdinalIgnoreCase);

    internal static bool TryGet(string? name, bool write, out Property property) =>
        byName.TryGetValue(name?.Trim() ?? "", out property) && (!write || property.Write != WriteMode.ReadOnly);

    internal static Property Require(string name, bool write)
    {
        if (!TryGet(name, write, out var property))
            throw new InvalidOperationException("Unknown or unavailable game property: " + name);
        return property;
    }
}

internal enum AdvancedPlayerModifier
{
    SpeedMultiplier, JumpMultiplier, GravityMultiplier, DamageMultiplier, DamageReceivedMultiplier, InputEnabled, Invulnerable
}

internal static class AdvancedPlayerModifiers
{
    internal static bool TryParse(string name, out AdvancedPlayerModifier modifier) =>
        Enum.TryParse(name, ignoreCase: true, out modifier)
        && string.Equals(modifier.ToString(), name, StringComparison.OrdinalIgnoreCase);

    internal static bool IsBoolean(AdvancedPlayerModifier modifier) =>
        modifier is AdvancedPlayerModifier.InputEnabled or AdvancedPlayerModifier.Invulnerable;

    internal static float Initial(AdvancedPlayerModifier modifier) => modifier == AdvancedPlayerModifier.Invulnerable ? 0f : 1f;

    internal static bool Valid(AdvancedPlayerModifier modifier, float value) =>
        IsBoolean(modifier) ? value is 0 or 1 : value is >= 0 and <= 10;

    internal static AdvancedLogicValue Value(AdvancedPlayerModifier modifier, float number) =>
        IsBoolean(modifier) ? new AdvancedLogicValue(number != 0) : new AdvancedLogicValue((double)number);
}
