using System.Globalization;
using UnityEngine;

internal static class MapPartUid
{
    private const int WordSize = 1 << 24;

    internal static string? Read(LevelPart part)
    {
        if (!MapNpcUid.IsNpc(part) && part.path != MapInfoScreens.Path) return null;
        var (x, y) = (part.force.x, part.force.y);
        if (!(x is >= -WordSize and <= -1 && y is >= -WordSize and <= -1) || x != (int)x || y != (int)y)
            return null;

        return $"{(-1 - (int)x):x6}{(-1 - (int)y):x6}";
    }

    internal static string Assign(LevelPart part, Guid? editorId)
    {
        if (Read(part) is { } existing) return existing;
        var uid = (editorId ?? Guid.NewGuid()).ToString("N").Substring(0, 12);
        part.force = new Vector2(
            -1 - int.Parse(uid.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            -1 - int.Parse(uid.Substring(6, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return uid;
    }

    internal static void ClearCopiedUids(LevelEditor editor)
    {
        var seen = new HashSet<string>();
        foreach (Transform child in editor.transform)
        {
            var component = child.GetComponent<LevelPartGame>();
            if (component != null && child.gameObject.activeSelf && component.part is { } part)
                ClearCopiedUid(part, seen);
        }
    }

    internal static void ClearCopiedUid(LevelPart part, HashSet<string> seen)
    {
        if (Read(part) is { } uid && !seen.Add(uid)) part.force = Vector2.zero;
    }
}