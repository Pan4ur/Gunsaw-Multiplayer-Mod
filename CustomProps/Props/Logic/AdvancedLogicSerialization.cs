using DiscordIPC.Internal;

internal static class AdvancedLogicSerialization
{
    private static readonly AdvancedLogicData defaults = new();

    internal static string Write(AdvancedLogicData data, (string Name, Func<object, object?> Read)[] fields)
    {
        var values = new Dictionary<string, object?> { [nameof(AdvancedLogicData.version)] = data.version };
        foreach (var (name, read) in fields)
        {
            var value = read(data);
            if (value is "" && name is nameof(AdvancedLogicData.cameraDuration) or nameof(AdvancedLogicData.cameraCurve))
                continue;
            if (!Equals(value, read(defaults)))
                values.Add(name, value);
        }

        return MiniJson.Serialize(values);
    }
}
