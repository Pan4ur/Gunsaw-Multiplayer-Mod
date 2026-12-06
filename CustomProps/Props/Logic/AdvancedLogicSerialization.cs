using System.Runtime.Serialization.Json;
using System.Text;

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

        using var stream = new MemoryStream();
        var serializer = new DataContractJsonSerializer(typeof(Dictionary<string, object>),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
        serializer.WriteObject(stream, values);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
