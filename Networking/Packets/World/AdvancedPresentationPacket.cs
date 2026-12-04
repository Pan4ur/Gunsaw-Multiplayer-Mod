using UnityEngine;

internal enum AdvancedPresentationKind : byte { Ready, Camera, Shake, Sound, Effect, Message }

internal readonly struct AdvancedPresentationPacket : IGamePacket
{
    internal const int Length = 39;
    internal const int MaxLength = Length + 800;
    internal const byte Active = 1;
    internal const byte Follow = 2;
    internal const byte Zoom = 4;
    private const byte SmoothPosition = 8;
    private const byte SmoothZoom = 16;
    internal const byte Spatial = 2;
    internal const byte Loop = 4;
    internal const uint SoundPath = 1u << 28;

    internal readonly int Epoch;
    internal readonly int Session;
    internal readonly AdvancedPresentationKind Kind;
    internal readonly int Id;
    internal readonly uint Revision;
    internal readonly uint Generation;
    internal readonly byte Flags;
    internal readonly uint AssetId;
    internal readonly Vector2 Position;
    internal readonly float A;
    internal readonly float B;
    internal readonly string? Text;
    internal readonly CameraTransition PositionTransition;
    internal readonly CameraTransition ZoomTransition;

    internal AdvancedPresentationPacket(int epoch, int session, AdvancedPresentationKind kind, int id = 0,
        uint revision = 0, uint generation = 0, byte flags = 0, uint assetId = 0, Vector2 position = default,
        float a = 0, float b = 0, string? text = null,
        CameraTransition positionTransition = default, CameraTransition zoomTransition = default)
    {
        Epoch = epoch;
        Session = session;
        Kind = kind;
        Id = id;
        Revision = revision;
        Generation = generation;
        Flags = kind == AdvancedPresentationKind.Camera
            ? (byte)(flags | (positionTransition.Revision != 0 ? SmoothPosition : 0) | (zoomTransition.Revision != 0 ? SmoothZoom : 0))
            : flags;
        AssetId = assetId;
        Position = position;
        A = a;
        B = b;
        Text = text;
        PositionTransition = positionTransition;
        ZoomTransition = zoomTransition;
    }

    public PacketType Type => PacketType.AdvancedPresentation;
    public DeliverySettings Settings => DeliverySettings.Lossless;
    internal bool IsActive => (Flags & Active) != 0;

    private static bool HasResource(AdvancedPresentationKind kind, byte flags) =>
        (kind is AdvancedPresentationKind.Sound or AdvancedPresentationKind.Effect) && (flags & Active) != 0;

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
        if (HasResource(Kind, Flags)) writer.WriteUInt32(AssetId);
        else writer.WriteByte(0);
        writer.WriteSingle(Position.x);
        writer.WriteSingle(Position.y);
        writer.WriteSingle(A);
        writer.WriteSingle(B);
        if (Kind == AdvancedPresentationKind.Message) writer.WriteBinaryString(Text ?? "");
        if (Kind == AdvancedPresentationKind.Camera)
        {
            if ((Flags & SmoothPosition) != 0) PositionTransition.Write(ref writer);
            if ((Flags & SmoothZoom) != 0) ZoomTransition.Write(ref writer);
        }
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
        var hasResource = HasResource(kind, flags);
        var assetId = hasResource ? reader.ReadUInt32() : 0;
        if (!hasResource && reader.ReadByte() != 0) throw new InvalidDataException("Invalid presentation resource.");
        var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var a = reader.ReadSingle();
        var b = reader.ReadSingle();
        var text = kind == AdvancedPresentationKind.Message ? reader.ReadBinaryString() : null;
        var positionTransition = kind == AdvancedPresentationKind.Camera && (flags & SmoothPosition) != 0
            ? CameraTransition.Read(ref reader) : default;
        var zoomTransition = kind == AdvancedPresentationKind.Camera && (flags & SmoothZoom) != 0
            ? CameraTransition.Read(ref reader) : default;
        var packet = new AdvancedPresentationPacket(epoch, session, kind, id, revision, generation, flags, assetId, position, a, b, text,
            positionTransition, zoomTransition);
        if (!packet.Valid || reader.Remaining != 0) throw new InvalidDataException("Invalid presentation state.");
        return packet;
    }

    internal static bool ValidPosition(Vector2 position) => position.x is >= -100000 and <= 100000
        && position.y is >= -100000 and <= 100000;

    private bool Valid => Revision != 0 && Id >= 0 && ValidPosition(Position) && (Kind switch
    {
        AdvancedPresentationKind.Camera => Id == 0 && (Flags & ~(Active | Follow | Zoom | SmoothPosition | SmoothZoom)) == 0
            && ((Flags & Follow) == 0 || IsActive && (Flags & SmoothPosition) == 0)
            && ((Flags & SmoothPosition) == 0 || PositionTransition.IsValid && PositionTransition.Revision <= Revision)
            && ((Flags & SmoothZoom) == 0 || ZoomTransition.IsValid && ZoomTransition.Revision <= Revision)
            && ((Flags & Zoom) == 0 ? A == 0 : A is >= 2 and <= 30) && B == 0,
        AdvancedPresentationKind.Shake => Id == 0 && Flags == 0 && A is >= 0 and <= 1.5f && B is >= 0.05f and <= 3,
        AdvancedPresentationKind.Sound => Flags == 0 ? A == 0 && B == 0
            : IsActive && (Flags & ~7) == 0 && AssetId <= (SoundPath | NetworkWireId.ResourceIdMask)
                && A is >= 0 and <= 1 && B is >= 0.25f and <= 3,
        AdvancedPresentationKind.Effect => Flags == 0 ? A == 0 && B == 0
            : Flags == Active && AssetId <= NetworkWireId.ResourceIdMask && A is > 0 and <= 30 && B == 0,
        AdvancedPresentationKind.Message => Id == 0 && Flags == 0 && A is >= 0.25f and <= 30 && B == 0
            && Text is { Length: > 0 and <= 192 },
        _ => false
    });
}
