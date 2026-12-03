using UnityEngine;

internal enum AdvancedPresentationKind : byte { Ready, Camera, Shake, Sound, Effect, Message, PlayerModel }

internal readonly struct AdvancedPresentationPacket : IGamePacket
{
    internal const int Length = 39;
    internal const int MaxLength = Length + 800;
    internal const byte Active = 1;
    internal const byte Follow = 2;
    internal const byte Zoom = 4;
    internal const byte Spatial = 2;
    internal const byte Loop = 4;
    internal static readonly string[] SoundNames = ["buttonClick", "Teleport", "wepPickup", "wingFlap"];
    internal static readonly string[] EffectNames = ["Spark", "SparkBig", "BreathMist", "Bubbles"];

    internal readonly int Epoch;
    internal readonly int Session;
    internal readonly AdvancedPresentationKind Kind;
    internal readonly int Id;
    internal readonly uint Revision;
    internal readonly uint Generation;
    internal readonly byte Flags;
    internal readonly byte Asset;
    internal readonly Vector2 Position;
    internal readonly float A;
    internal readonly float B;
    internal readonly string? Text;

    internal AdvancedPresentationPacket(int epoch, int session, AdvancedPresentationKind kind, int id = 0,
        uint revision = 0, uint generation = 0, byte flags = 0, byte asset = 0, Vector2 position = default,
        float a = 0, float b = 0, string? text = null)
    {
        Epoch = epoch;
        Session = session;
        Kind = kind;
        Id = id;
        Revision = revision;
        Generation = generation;
        Flags = flags;
        Asset = asset;
        Position = position;
        A = a;
        B = b;
        Text = text;
    }

    public PacketType Type => PacketType.AdvancedPresentation;
    public DeliverySettings Settings => DeliverySettings.Lossless;
    internal bool IsActive => (Flags & Active) != 0;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(Session);
        writer.WriteByte((byte)Kind);
        if (Kind == AdvancedPresentationKind.Ready) return;
        writer.WriteInt32(Id);
        writer.WriteUInt32(Revision);
        writer.WriteUInt32(Generation);
        writer.WriteByte(Flags);
        writer.WriteByte(Asset);
        writer.WriteSingle(Position.x);
        writer.WriteSingle(Position.y);
        writer.WriteSingle(A);
        writer.WriteSingle(B);
        if (Kind is AdvancedPresentationKind.Message or AdvancedPresentationKind.PlayerModel) writer.WriteBinaryString(Text ?? "");
    }

    internal static AdvancedPresentationPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var kind = (AdvancedPresentationKind)reader.ReadByte();
        if (kind == AdvancedPresentationKind.Ready && reader.Remaining == 0)
            return new AdvancedPresentationPacket(epoch, session, kind);
        if (reader.Remaining < Length - 9 || reader.Remaining > MaxLength - 9)
            throw new InvalidDataException("Invalid presentation packet length.");
        var id = reader.ReadInt32();
        var revision = reader.ReadUInt32();
        var generation = reader.ReadUInt32();
        var flags = reader.ReadByte();
        var asset = reader.ReadByte();
        var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var a = reader.ReadSingle();
        var b = reader.ReadSingle();
        var text = kind is AdvancedPresentationKind.Message or AdvancedPresentationKind.PlayerModel ? reader.ReadBinaryString() : null;
        var packet = new AdvancedPresentationPacket(epoch, session, kind, id, revision, generation, flags, asset, position, a, b, text);
        if (!packet.Valid || reader.Remaining != 0) throw new InvalidDataException("Invalid presentation state.");
        return packet;
    }

    internal static bool ValidPosition(Vector2 position) => position.x is >= -100000 and <= 100000
        && position.y is >= -100000 and <= 100000;

    private bool Valid => Revision != 0 && Id >= 0 && ValidPosition(Position) && (Kind switch
    {
        AdvancedPresentationKind.Camera => Id == 0 && Asset == 0 && (Flags & ~7) == 0
            && ((Flags & Follow) == 0 || IsActive) && ((Flags & Zoom) == 0 ? A == 0 : A is >= 2 and <= 30) && B == 0,
        AdvancedPresentationKind.Shake => Id == 0 && Asset == 0 && Flags == 0 && A is >= 0 and <= 1.5f && B is >= 0.05f and <= 3,
        AdvancedPresentationKind.Sound => Flags == 0 ? Asset == 0 && A == 0 && B == 0
            : IsActive && (Flags & ~7) == 0 && Asset > 0 && Asset <= SoundNames.Length && A is >= 0 and <= 1 && B is >= 0.25f and <= 3,
        AdvancedPresentationKind.Effect => Flags == 0 ? Asset == 0 && A == 0 && B == 0
            : Flags == Active && Asset > 0 && Asset <= EffectNames.Length && A is > 0 and <= 30 && B == 0,
        AdvancedPresentationKind.Message => Id == 0 && Flags == 0 && Asset == 0 && A is >= 0.25f and <= 30 && B == 0
            && Text is { Length: > 0 and <= 192 },
        AdvancedPresentationKind.PlayerModel => Id is > 0 and <= ushort.MaxValue && Asset == 0 && A == 0 && B == 0
            && (Flags == 0 && Text == "" || Flags == Active && Text is { Length: > 0 and <= 96 } && !Text.Any(char.IsControl)),
        _ => false
    });
}
