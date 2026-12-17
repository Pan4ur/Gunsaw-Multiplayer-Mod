using UnityEngine;

internal static class MapNpcUid
{
    internal static readonly Dictionary<string, BodyScript?> Bodies = new(StringComparer.OrdinalIgnoreCase);

    internal static bool IsNpc(LevelPart part) => part.path?.StartsWith("Enemies/", StringComparison.Ordinal) == true;

    internal static void Register(GameObject spawned, LevelPart part)
    {
        if (MapPartUid.Read(part) is { } uid && spawned.GetComponentInChildren<BodyScript>(true) is { } body)
            Bodies[uid] = Bodies.ContainsKey(uid) ? null : body;
    }
}