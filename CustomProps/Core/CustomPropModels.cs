using System;
using UnityEngine;

[Serializable]
internal sealed class CustomPropPayload
{
    internal const int CurrentVersion = 1;
    public int version = CurrentVersion;
    public string uid;
    public string type;
    public string data;
    public string? name;
    public string? note;
}

internal sealed class CustomPropInstance
{
    internal static readonly Vector2 DefaultSize = new Vector2(2f, 2f);

    internal string Uid;
    internal string TypeId;
    internal object Data;
    internal int PayloadVersion = CustomPropPayload.CurrentVersion;
    internal bool UnsupportedConfiguration;
    internal string Name = "";
    internal string Note = "";
    internal Vector2 Position;
    internal float Rotation;
    internal Vector2 Size = DefaultSize;

    internal static Vector2 NormalizeSize(Vector2 size) =>
        new Vector2(NormalizeExtent(size.x, DefaultSize.x), NormalizeExtent(size.y, DefaultSize.y));

    private static float NormalizeExtent(float value, float fallback) =>
        float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? fallback : value;
}

internal sealed class CustomPropMarker : MonoBehaviour
{
    internal CustomPropInstance Instance;
    internal ICustomPropDefinition Definition;
}
