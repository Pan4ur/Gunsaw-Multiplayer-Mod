using System.Globalization;
using System.Text;
using UnityEngine;

internal enum AdvancedLogicType { Null, Integer, Float, Boolean, String, Vector2, Color, ExecutionRef, Array, Dictionary, PlayerRef, EntityRef, NpcRef, PropRef }

internal readonly struct AdvancedLogicValue : IEquatable<AdvancedLogicValue>
{
    internal const int MaxString = 4096;
    internal const string Types = "Null, Integer, Float, Boolean, String, Vector2, Color, ExecutionRef, Array, Dictionary, PlayerRef, EntityRef, NpcRef, PropRef";
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private readonly object? data;

    internal AdvancedLogicType Type { get; }
    internal AdvancedLogicValue(int value) : this(AdvancedLogicType.Integer, value) { }
    internal AdvancedLogicValue(bool value) : this(AdvancedLogicType.Boolean, value) { }
    internal AdvancedLogicValue(long execution) : this(AdvancedLogicType.ExecutionRef, execution) { }
    internal AdvancedLogicValue(double value) : this(AdvancedLogicType.Float, Finite(value)) { }
    internal AdvancedLogicValue(string value) : this(AdvancedLogicType.String, value.Length <= MaxString
        ? value : throw new InvalidOperationException("String exceeds 4096 characters.")) { }
    internal AdvancedLogicValue(AdvancedLogicCollection value) : this(value.IsArray ? AdvancedLogicType.Array : AdvancedLogicType.Dictionary, value) { }
    internal AdvancedLogicValue(Vector2 value) : this(AdvancedLogicType.Vector2, value) { }
    internal AdvancedLogicValue(Color value) : this(AdvancedLogicType.Color, value) { }
    internal AdvancedLogicValue(AdvancedLogicPlayerRef value) : this(AdvancedLogicType.PlayerRef, value) { }
    internal AdvancedLogicValue(AdvancedLogicEntityRef value) : this(AdvancedLogicType.EntityRef, value) { }
    internal static AdvancedLogicValue Npc(AdvancedLogicEntityRef value) => new(AdvancedLogicType.NpcRef, value);
    internal static AdvancedLogicValue Prop(AdvancedLogicEntityRef value) => new(AdvancedLogicType.PropRef, value);
    internal AdvancedLogicValue(AdvancedLogicRayHit hit) : this(AdvancedLogicType.Null, hit) { }

    private AdvancedLogicValue(AdvancedLogicType type, object? value)
    {
        Type = type;
        data = value;
    }

    internal int Integer => Require<int>(AdvancedLogicType.Integer);
    internal bool Boolean => Require<bool>(AdvancedLogicType.Boolean);
    internal long Execution => Require<long>(AdvancedLogicType.ExecutionRef);
    internal string String => Require<string>(AdvancedLogicType.String);
    internal int StringCharacters => data is string text ? text.Length : 0;
    internal double Number => Type == AdvancedLogicType.Integer ? Integer : Require<double>(AdvancedLogicType.Float);
    internal Vector2 Vector => Require<Vector2>(AdvancedLogicType.Vector2);
    internal Color Color => Require<Color>(AdvancedLogicType.Color);
    internal AdvancedLogicRayHit RayHit => data is AdvancedLogicRayHit hit ? hit : throw new InvalidOperationException("Raycast has not executed.");
    internal AdvancedLogicPlayerRef? Player => data is AdvancedLogicPlayerRef player ? player : null;
    internal AdvancedLogicEntityRef? Entity => Type == AdvancedLogicType.EntityRef && data is AdvancedLogicEntityRef entity ? entity : null;
    internal AdvancedLogicEntityRef? BodyReference => data is AdvancedLogicEntityRef entity ? entity : null;
    internal AdvancedLogicCollection? CollectionOrNull => data as AdvancedLogicCollection;
    internal AdvancedLogicCollection Collection => CollectionOrNull
        ?? throw new InvalidOperationException($"Expected an initialized Array or Dictionary, got {Type}.");

    private T Require<T>(AdvancedLogicType type) => Type == type
        ? (T)data! : throw new InvalidOperationException($"Expected {type}, got {Type}.");

    internal bool IsNumeric => Type is AdvancedLogicType.Integer or AdvancedLogicType.Float;
    public bool Equals(AdvancedLogicValue other) => Type == other.Type && Equals(data, other.data);
    public override bool Equals(object? other) => other is AdvancedLogicValue value && Equals(value);
    public override int GetHashCode() => (int)Type * 397 ^ (data?.GetHashCode() ?? 0);
    private static double Finite(double value) => double.IsNaN(value) || double.IsInfinity(value)
        ? throw new InvalidOperationException("Numeric result is not finite.") : value;

    internal static AdvancedLogicValue ParseLiteral(string text)
    {
        if (text == "null") return default;
        if (bool.TryParse(text, out var boolean)) return new AdvancedLogicValue(boolean);
        if (int.TryParse(text, NumberStyles.Integer, Culture, out var integer)) return new AdvancedLogicValue(integer);
        if (text.IndexOfAny(['.', 'e', 'E']) >= 0 && double.TryParse(text, NumberStyles.Float, Culture, out var number))
            return new AdvancedLogicValue(number);
        if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            return new AdvancedLogicValue(Unquote(text));
        throw new InvalidOperationException($"Invalid value literal: {text}");
    }

    private static string Unquote(string text)
    {
        var result = new StringBuilder(text.Length - 2);
        for (var index = 1; index < text.Length - 1; index++)
        {
            var value = text[index];
            if (value == '"' || (value == '\\' && ++index >= text.Length - 1))
                throw new InvalidOperationException("Invalid quoted string.");
            result.Append(value != '\\' ? value : text[index] switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                '\\' => '\\',
                '"' => '"',
                _ => throw new InvalidOperationException("Unsupported string escape.")
            });
        }
        return result.ToString();
    }

    internal static AdvancedLogicType ParseType(string text) => Enum.TryParse<AdvancedLogicType>(text, true, out var type) &&
        Enum.IsDefined(typeof(AdvancedLogicType), type) && string.Equals(type.ToString(), text, StringComparison.OrdinalIgnoreCase)
        ? type : throw new InvalidOperationException("Unknown value type: " + text);

    internal AdvancedLogicValue ConvertTo(AdvancedLogicType type)
    {
        if (Type == type) return this;
        return type switch
        {
            AdvancedLogicType.ExecutionRef when Type == AdvancedLogicType.Null => new AdvancedLogicValue(0L),
            AdvancedLogicType.Array or AdvancedLogicType.Dictionary or AdvancedLogicType.PlayerRef or AdvancedLogicType.EntityRef or AdvancedLogicType.NpcRef or AdvancedLogicType.PropRef
                when Type == AdvancedLogicType.Null => new AdvancedLogicValue(type, null),
            AdvancedLogicType.EntityRef when Type is AdvancedLogicType.NpcRef or AdvancedLogicType.PropRef => new AdvancedLogicValue(type, data),
            AdvancedLogicType.String => new AdvancedLogicValue(ToString()),
            AdvancedLogicType.Integer when IsNumeric => new AdvancedLogicValue(checked((int)Number)),
            AdvancedLogicType.Integer when Type == AdvancedLogicType.String &&
                int.TryParse(String, NumberStyles.Integer, Culture, out var integer) => new AdvancedLogicValue(integer),
            AdvancedLogicType.Float when IsNumeric => new AdvancedLogicValue(Number),
            AdvancedLogicType.Float when Type == AdvancedLogicType.String &&
                double.TryParse(String, NumberStyles.Float, Culture, out var number) => new AdvancedLogicValue(number),
            AdvancedLogicType.Boolean when Type == AdvancedLogicType.String &&
                bool.TryParse(String, out var boolean) => new AdvancedLogicValue(boolean),
            AdvancedLogicType.Vector2 when Type == AdvancedLogicType.String => ParseComponents(false),
            AdvancedLogicType.Color when Type == AdvancedLogicType.String => ParseComponents(true),
            _ => throw new InvalidOperationException($"Cannot convert {Type} to {type}.")
        };
    }

    private AdvancedLogicValue ParseComponents(bool color)
    {
        var parts = String.Split(',');
        if (parts.Length != (color ? 4 : 2))
            throw new InvalidOperationException("Use comma-separated X,Y or R,G,B,A components.");
        var components = new float[parts.Length];
        for (var index = 0; index < components.Length; index++)
        {
            if (!float.TryParse(parts[index], NumberStyles.Float, Culture, out var component)
                || float.IsNaN(component) || float.IsInfinity(component))
                throw new InvalidOperationException("Invalid component.");
            components[index] = component;
        }
        return color
            ? new AdvancedLogicValue(AdvancedLogicType.Color, new Color(components[0], components[1], components[2], components[3]))
            : new AdvancedLogicValue(AdvancedLogicType.Vector2, new Vector2(components[0], components[1]));
    }

    public override string ToString() => data switch
    {
        null => "null",
        bool boolean => boolean ? "true" : "false",
        long execution => execution == 0 ? "execution:none" : FormattableString.Invariant($"execution:{execution}"),
        AdvancedLogicCollection collection => FormattableString.Invariant($"{Type}({collection.Count})"),
        AdvancedLogicPlayerRef player => FormattableString.Invariant($"player:{player.Peer}"),
        AdvancedLogicEntityRef entity => FormattableString.Invariant($"{(Type == AdvancedLogicType.NpcRef ? "npc" : Type == AdvancedLogicType.PropRef ? "prop" : "entity")}:{entity.Id}"),
        Vector2 vector => FormattableString.Invariant($"{vector.x:R},{vector.y:R}"),
        Color color => FormattableString.Invariant($"{color.r:R},{color.g:R},{color.b:R},{color.a:R}"),
        IFormattable formatted => formatted.ToString(null, Culture),
        _ => data.ToString() ?? ""
    };
}

internal readonly struct AdvancedLogicInput
{
    internal readonly int? Reference;
    internal readonly string? Variable;
    internal readonly AdvancedLogicValue Literal;

    private AdvancedLogicInput(int? reference, string? variable, AdvancedLogicValue literal)
    {
        Reference = reference;
        Variable = variable;
        Literal = literal;
    }

    internal static AdvancedLogicInput Parse(string? source)
    {
        if (source == null || source.Length > 2 * AdvancedLogicValue.MaxString + 2)
            throw new InvalidOperationException("Invalid value input length.");
        var input = source.Trim();
        if (input.StartsWith("@", StringComparison.Ordinal))
            return new AdvancedLogicInput(ParseId(input.Substring(1)), null, default);
        if (input.StartsWith("$", StringComparison.Ordinal))
            return new AdvancedLogicInput(null, Name(input.Substring(1)), default);
        return new AdvancedLogicInput(null, null, AdvancedLogicValue.ParseLiteral(input));
    }

    internal static int ParseId(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
        ? id : throw new InvalidOperationException("Invalid ID: " + text);

    internal static string Name(string? name)
    {
        if (name == null || string.IsNullOrWhiteSpace(name) || name.Length > 128 || name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_'))
            throw new InvalidOperationException("Variable names must contain 1–128 letters, digits or underscores.");
        return name;
    }
}
