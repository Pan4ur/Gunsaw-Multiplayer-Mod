internal sealed class WorldBodyProperties
{
    internal float? Mass, Friction, Bounciness, Scale, CrateHealth, GravityScale;
    internal (float R, float G, float B, float A)? Color;
    internal bool? Visible, CollisionEnabled, PhysicsEnabled, Enabled;

    internal WorldBodyProperties Copy() => (WorldBodyProperties)MemberwiseClone();

    internal bool ContentEquals(WorldBodyProperties? other) => other != null
        && Mass == other.Mass && Friction == other.Friction && Bounciness == other.Bounciness
        && Scale == other.Scale && Color == other.Color && Visible == other.Visible
        && CollisionEnabled == other.CollisionEnabled && CrateHealth == other.CrateHealth
        && GravityScale == other.GravityScale && PhysicsEnabled == other.PhysicsEnabled && Enabled == other.Enabled;

    internal void Write(ref PacketWriter writer)
    {
        writer.WriteUInt16((ushort)((Mass.HasValue ? 1 : 0) | (Friction.HasValue ? 2 : 0)
            | (Bounciness.HasValue ? 4 : 0) | (Scale.HasValue ? 8 : 0) | (Color.HasValue ? 16 : 0)
            | (Visible.HasValue ? 32 : 0) | (CollisionEnabled.HasValue ? 64 : 0) | (CrateHealth.HasValue ? 128 : 0)
            | (GravityScale.HasValue ? 256 : 0) | (PhysicsEnabled.HasValue ? 512 : 0) | (Enabled.HasValue ? 1024 : 0)));
        if (Mass is float mass) writer.WriteSingle(mass);
        if (Friction is float friction) writer.WriteSingle(friction);
        if (Bounciness is float bounce) writer.WriteSingle(bounce);
        if (Scale is float scale) writer.WriteSingle(scale);
        if (Color is { } color)
        {
            writer.WriteSingle(color.R);
            writer.WriteSingle(color.G);
            writer.WriteSingle(color.B);
            writer.WriteSingle(color.A);
        }
        if (Visible is bool visible) writer.WriteBoolean(visible);
        if (CollisionEnabled is bool collision) writer.WriteBoolean(collision);
        if (CrateHealth is float health) writer.WriteSingle(health);
        if (GravityScale is float gravity) writer.WriteSingle(gravity);
        if (PhysicsEnabled is bool physics) writer.WriteBoolean(physics);
        if (Enabled is bool enabled) writer.WriteBoolean(enabled);
    }

    internal static WorldBodyProperties Read(ref PacketReader reader)
    {
        var fields = reader.ReadUInt16();
        if (fields == 0 || (fields & ~2047) != 0) throw new InvalidDataException("Invalid world body properties.");
        return new WorldBodyProperties
        {
            Mass = (fields & 1) != 0 ? ReadBounded(ref reader, 0.001f, 10000) : null,
            Friction = (fields & 2) != 0 ? ReadBounded(ref reader, 0, 1) : null,
            Bounciness = (fields & 4) != 0 ? ReadBounded(ref reader, 0, 1) : null,
            Scale = (fields & 8) != 0 ? ReadBounded(ref reader, 0.1f, 10) : null,
            Color = (fields & 16) != 0 ? (ReadBounded(ref reader, 0, 1), ReadBounded(ref reader, 0, 1),
                ReadBounded(ref reader, 0, 1), ReadBounded(ref reader, 0, 1)) : null,
            Visible = (fields & 32) != 0 ? reader.ReadBoolean() : null,
            CollisionEnabled = (fields & 64) != 0 ? reader.ReadBoolean() : null,
            CrateHealth = (fields & 128) != 0 ? ReadBounded(ref reader, 0, AdvancedPlayerActionPacket.MaxHealthAmount) : null,
            GravityScale = (fields & 256) != 0 ? ReadBounded(ref reader, -100, 100) : null,
            PhysicsEnabled = (fields & 512) != 0 ? reader.ReadBoolean() : null,
            Enabled = (fields & 1024) != 0 ? reader.ReadBoolean() : null
        };
    }

    private static float ReadBounded(ref PacketReader reader, float min, float max)
    {
        var value = reader.ReadSingle();
        return value >= min && value <= max ? value : throw new InvalidDataException("Invalid world body property value.");
    }
}