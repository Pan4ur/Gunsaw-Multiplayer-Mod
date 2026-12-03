internal enum AdvancedInputMode : byte { Pressed, Released, Held, Axis, HudClick }

internal readonly struct AdvancedInputPacket : IGamePacket
{
    internal const int Length = 18;
    internal readonly int Epoch;
    internal readonly int Session;
    internal readonly int Action;
    internal readonly uint Sequence;
    internal readonly AdvancedInputMode Mode;
    internal readonly int Value;

    internal AdvancedInputPacket(int epoch, int session, int action, uint sequence, AdvancedInputMode mode, int value)
    {
        Epoch = epoch;
        Session = session;
        Action = action;
        Sequence = sequence;
        Mode = mode;
        Value = value;
    }

    public PacketType Type => PacketType.AdvancedInput;
    public DeliverySettings Settings => Mode == AdvancedInputMode.Held ? DeliverySettings.Default : DeliverySettings.Lossless;

    internal string Event => Mode switch
    {
        AdvancedInputMode.Pressed => "PRESSED",
        AdvancedInputMode.Released => "RELEASED",
        AdvancedInputMode.Held => "HELD",
        AdvancedInputMode.Axis => "AXIS",
        _ => "CLICK"
    };

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(Session);
        writer.WriteInt32(Action);
        writer.WriteUInt32(Sequence);
        writer.WriteByte((byte)Mode);
        writer.WriteByte((byte)(Value + 1));
    }

    internal static AdvancedInputPacket Read(ref PacketReader reader)
    {
        if (reader.Remaining != Length) throw new InvalidDataException("Invalid input packet length.");
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var action = reader.ReadInt32();
        var sequence = reader.ReadUInt32();
        var mode = (AdvancedInputMode)reader.ReadByte();
        var value = reader.ReadByte() - 1;
        if (action < 0 || sequence == 0 || mode > AdvancedInputMode.HudClick || value > 1
            || mode != AdvancedInputMode.Axis && value != (mode == AdvancedInputMode.Released ? 0 : 1))
            throw new InvalidDataException("Invalid input action or value.");
        return new AdvancedInputPacket(epoch, session, action, sequence, mode, value);
    }
}
