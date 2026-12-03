internal readonly struct PlayerTeleportPacket : IGamePacket
{
    internal readonly float PositionX;
    internal readonly float PositionY;
    internal readonly bool ResetVelocity;
    internal readonly int? SceneEpoch;

    internal PlayerTeleportPacket(float positionX, float positionY, bool resetVelocity = false, int? sceneEpoch = null)
    {
        PositionX = positionX;
        PositionY = positionY;
        ResetVelocity = resetVelocity;
        SceneEpoch = sceneEpoch;
    }

    public PacketType Type => PacketType.PlayerTeleport;
    
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteSingle(PositionX);
        writer.WriteSingle(PositionY);
        writer.WriteBoolean(ResetVelocity);
        if (SceneEpoch is int epoch) writer.WriteInt32(epoch);
    }

    internal static PlayerTeleportPacket Read(ref PacketReader reader)
    {
        var x = reader.ReadSingle();
        var y = reader.ReadSingle();
        var reset = reader.ReadBoolean();
        int? epoch = reader.Remaining switch
        {
            0 => null,
            sizeof(int) => reader.ReadInt32(),
            _ => throw new InvalidDataException("Invalid teleport packet size.")
        };
        return new PlayerTeleportPacket(x, y, reset, epoch);
    }
}
