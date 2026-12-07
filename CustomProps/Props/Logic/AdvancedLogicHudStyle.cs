using UnityEngine;

internal enum AdvancedHudKind : byte { Text, Image, ProgressBar, Panel, Button, InputCapture }
internal enum AdvancedHudAudience { All, Player, Team }
internal enum AdvancedHudAnchor : byte { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }

internal readonly struct AdvancedLogicHudStyle
{
    internal static readonly AdvancedLogicHudStyle InputCapture =
        new(AdvancedHudKind.InputCapture, AdvancedHudAnchor.Center, Vector2.zero, Vector2.one, default, 8);

    internal readonly AdvancedHudKind Kind;
    internal readonly AdvancedHudAnchor Anchor;
    internal readonly Vector2 Position;
    internal readonly Vector2 Size;
    internal readonly Color32 Color;
    internal readonly int FontSize;

    internal AdvancedLogicHudStyle(AdvancedHudKind kind, AdvancedHudAnchor anchor, Vector2 position,
        Vector2 size, Color32 color, int fontSize)
    {
        Kind = kind;
        Anchor = anchor;
        Position = position;
        Size = size;
        Color = color;
        FontSize = fontSize;
    }

    internal bool IsValid => Kind <= AdvancedHudKind.InputCapture && Anchor <= AdvancedHudAnchor.BottomRight && FontSize is >= 8 and <= 72
        && Position.x is >= -4096 and <= 4096 && Position.y is >= -4096 and <= 4096
        && Size.x is > 0 and <= 4096 && Size.y is > 0 and <= 4096;

    internal static AdvancedLogicHudStyle Parse(AdvancedLogicData data)
    {
        if (!Enum.TryParse<AdvancedHudKind>(data.hudKind?.Trim().Replace(" ", ""), true, out var kind) || kind > AdvancedHudKind.Button
            || !Enum.TryParse<AdvancedHudAnchor>(data.hudAnchor?.Trim().Replace(" ", ""), true, out var anchor))
            throw new InvalidOperationException("Choose a valid HUD element type and anchor.");
        var position = new AdvancedLogicValue(data.hudPosition ?? "").ConvertTo(AdvancedLogicType.Vector2).Vector;
        var size = new AdvancedLogicValue(data.hudSize ?? "").ConvertTo(AdvancedLogicType.Vector2).Vector;
        var color = ColorUtility.TryParseHtmlString(data.hudColor ?? "", out var parsed) ? parsed
            : throw new InvalidOperationException("Use an HTML color such as #FFFFFF.");
        if (!float.TryParse(data.hudOpacity, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var opacity) || !(opacity >= 0 && opacity <= 1))
            throw new InvalidOperationException("HUD opacity must be between 0 and 1.");
        color.a *= opacity;
        var style = new AdvancedLogicHudStyle(kind, anchor, position, size, color, data.hudFontSize);
        if (!style.IsValid) throw new InvalidOperationException("HUD position, size or font size is out of range.");
        return style;
    }
}
