using UnityEngine;

internal readonly struct AdvancedHudPacket : IGamePacket
{
    internal const int MaxTextLength = 256;
    internal const int MaxLength = 64 + MaxTextLength * 4;
    internal readonly int Epoch;
    internal readonly int Session;
    internal readonly int Element;
    internal readonly uint Revision;
    internal readonly string? Text;
    internal readonly float Progress;
    internal readonly AdvancedLogicHudStyle Style;
    internal bool IsRequest => Element == -1;
    internal bool IsVisible => Text != null;

    internal AdvancedHudPacket(int epoch, int session, int element = -1, uint revision = 0, string? text = null,
        float progress = 0, AdvancedLogicHudStyle style = default)
    {
        Epoch = epoch;
        Session = session;
        Element = element;
        Revision = revision;
        Text = text;
        Progress = progress;
        Style = style;
    }

    public PacketType Type => PacketType.AdvancedHud;
    public DeliverySettings Settings => DeliverySettings.Lossless;

    public void Write(ref PacketWriter writer)
    {
        writer.WriteInt32(Epoch);
        writer.WriteInt32(Session);
        writer.WriteInt32(Element);
        if (IsRequest) return;
        writer.WriteUInt32(Revision);
        writer.WriteByte(IsVisible ? (byte)1 : (byte)0);
        if (!IsVisible) return;
        writer.WriteByte((byte)Style.Kind);
        writer.WriteByte((byte)Style.Anchor);
        writer.WriteSingle(Style.Position.x);
        writer.WriteSingle(Style.Position.y);
        writer.WriteSingle(Style.Size.x);
        writer.WriteSingle(Style.Size.y);
        writer.WriteByte(Style.Color.r);
        writer.WriteByte(Style.Color.g);
        writer.WriteByte(Style.Color.b);
        writer.WriteByte(Style.Color.a);
        writer.WriteByte((byte)Style.FontSize);
        writer.WriteSingle(Progress);
        writer.WriteBinaryString(Text!);
    }

    internal static AdvancedHudPacket Read(ref PacketReader reader)
    {
        var epoch = reader.ReadInt32();
        var session = reader.ReadInt32();
        var id = reader.ReadInt32();
        if (id == -1 && reader.Remaining == 0) return new AdvancedHudPacket(epoch, session);
        var revision = reader.ReadUInt32();
        var visible = reader.ReadByte();
        if (id < 0 || revision == 0 || visible > 1) throw new InvalidDataException("Invalid HUD state header.");
        if (visible == 0 && reader.Remaining == 0) return new AdvancedHudPacket(epoch, session, id, revision);
        var kind = (AdvancedHudKind)reader.ReadByte();
        var anchor = (AdvancedHudAnchor)reader.ReadByte();
        var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var size = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
        var style = new AdvancedLogicHudStyle(kind, anchor, position, size, color, reader.ReadByte());
        var progress = reader.ReadSingle();
        var text = reader.ReadBinaryString();
        if (visible != 1 || !style.IsValid || !(progress >= 0 && progress <= 1)
            || text.Length > MaxTextLength || reader.Remaining != 0)
            throw new InvalidDataException("Invalid HUD element.");
        return new AdvancedHudPacket(epoch, session, id, revision, text, progress, style);
    }
}
