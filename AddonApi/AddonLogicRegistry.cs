using UnityEngine;

namespace GunsawMultiplayer;

public enum AddonLogicKind { Property, Action, Query, Event }
public enum AddonLogicType { Null, Integer, Float, Boolean, String, Vector2, Color, Array, PlayerRef }

internal sealed class AddonLogicOperation(string id, AddonLogicKind kind, AdvancedLogicType result,
    AdvancedLogicType[] arguments, Func<IReadOnlyList<object?>, object?>? callback)
{
    internal readonly string Id = id;
    internal readonly AddonLogicKind Kind = kind;
    internal readonly AdvancedLogicType Result = result;
    internal readonly AdvancedLogicType[] Arguments = arguments;
    internal readonly Func<IReadOnlyList<object?>, object?>? Callback = callback;
}

internal static class AddonLogicRegistry
{
    private static readonly Dictionary<string, AddonLogicOperation> operations = new(StringComparer.OrdinalIgnoreCase);

    internal static string Id(string pluginGuid, string name, ushort version)
    {
        static bool Valid(string? key, int limit) => key is { Length: > 0 } && key.Length <= limit
            && key.All(ch => ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.');
        if (!Valid(pluginGuid, 96) || !Valid(name, 48) || version == 0)
            throw new ArgumentException("Use a plugin GUID, an operation name and a positive version.");
        return FormattableString.Invariant($"{pluginGuid}/{name}@{version}");
    }

    internal static AddonLogicOperation Register(string pluginGuid, string name, ushort version, AddonLogicKind kind,
        AddonLogicType result, AddonLogicType[] arguments, Func<IReadOnlyList<object?>, object?>? callback)
    {
        var id = Id(pluginGuid, name, version);
        if (kind is < AddonLogicKind.Property or > AddonLogicKind.Event
            || (kind == AddonLogicKind.Event ? callback != null : callback == null)
            || ((kind is AddonLogicKind.Action or AddonLogicKind.Event) != (result == AddonLogicType.Null))
            || result == AddonLogicType.PlayerRef || kind == AddonLogicKind.Property && result == AddonLogicType.Array
            || arguments == null || arguments.Length > 3
            || arguments.Any(type => type == AddonLogicType.Array || kind == AddonLogicKind.Event && type == AddonLogicType.PlayerRef))
            throw new ArgumentException("Invalid Advanced Logic addon signature.");
        if (operations.ContainsKey(id)) throw new InvalidOperationException($"Advanced Logic addon ID '{id}' is already registered.");
        var operation = new AddonLogicOperation(id, kind, Type(result), Array.ConvertAll(arguments, Type), callback);
        operations.Add(id, operation);
        return operation;
    }

    internal static AddonLogicOperation Require(string? id, AddonLogicKind kind)
    {
        if (id == null || string.IsNullOrWhiteSpace(id) || id.Length > 155 || id.Any(char.IsControl))
            throw new InvalidOperationException("Set an addon ID in the form plugin.guid/name@version.");
        if (!operations.TryGetValue(id.Trim(), out var operation) || operation.Kind != kind)
            throw new InvalidOperationException($"No installed {kind} matches addon ID '{id}'.");
        return operation;
    }

    private static AdvancedLogicType Type(AddonLogicType type) => type switch
    {
        AddonLogicType.Null => AdvancedLogicType.Null,
        AddonLogicType.Integer => AdvancedLogicType.Integer,
        AddonLogicType.Float => AdvancedLogicType.Float,
        AddonLogicType.Boolean => AdvancedLogicType.Boolean,
        AddonLogicType.String => AdvancedLogicType.String,
        AddonLogicType.Vector2 => AdvancedLogicType.Vector2,
        AddonLogicType.Color => AdvancedLogicType.Color,
        AddonLogicType.Array => AdvancedLogicType.Array,
        AddonLogicType.PlayerRef => AdvancedLogicType.PlayerRef,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    internal static AdvancedLogicValue Scalar(object? value) => value switch
    {
        null => default,
        int integer => new(integer),
        float single => new((double)single),
        double number => new(number),
        bool boolean => new(boolean),
        string text => new(text),
        Vector2 vector when Finite(vector.x) && Finite(vector.y) => new(vector),
        Color color when Finite(color.r) && Finite(color.g) && Finite(color.b) && Finite(color.a) => new(color),
        _ => throw new InvalidOperationException("The addon value must be a supported scalar.")
    };

    internal static AdvancedLogicValue RequireType(AdvancedLogicValue value, AdvancedLogicType type)
    {
        if (value.Type == type) return value;
        if (type == AdvancedLogicType.Float && value.Type == AdvancedLogicType.Integer) return new AdvancedLogicValue(value.Number);
        throw new InvalidOperationException($"Addon argument expects {type}, got {value.Type}.");
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
