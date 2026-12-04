using System.Text;

internal static class NetworkWireId
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;
    private static readonly Dictionary<string, ulong> Cache = new();

    internal const uint ResourceIdMask = 0x0fffffffu;

    internal static uint FromResourceName(string name)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in name) hash = (hash ^ char.ToLowerInvariant(character)) * 16777619u;
            return hash & ResourceIdMask;
        }
    }

    internal static ulong FromString(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0UL;
        ulong id;
        if (Cache.TryGetValue(value, out id)) return id;
        id = OffsetBasis;
        var bytes = Encoding.UTF8.GetBytes(value);
        for (var index = 0; index < bytes.Length; index++)
        {
            id ^= bytes[index];
            id *= Prime;
        }
        Cache[value] = id;
        return id;
    }
}
