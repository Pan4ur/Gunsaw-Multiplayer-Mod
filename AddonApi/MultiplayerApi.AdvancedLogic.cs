namespace GunsawMultiplayer;

public sealed class AddonLogicEvent
{
    private readonly AddonLogicOperation operation;
    internal AddonLogicEvent(AddonLogicOperation operation) => this.operation = operation;
    public string Id => operation.Id;

    public bool Publish(params object?[] values)
    {
        MultiplayerApi.RequireLogicThread();
        return LogicTickService.PublishAddonEvent(operation, values);
    }
}

public static partial class MultiplayerApi
{
    public static string RegisterLogicOperation(string pluginGuid, string name, ushort version, AddonLogicKind kind,
        AddonLogicType result, AddonLogicType[] arguments, Func<IReadOnlyList<object?>, object?> callback)
    {
        RequireLogicThread();
        if (kind == AddonLogicKind.Event) throw new ArgumentException("Use RegisterLogicEvent for events.", nameof(kind));
        return AddonLogicRegistry.Register(pluginGuid, name, version, kind, result, arguments, callback).Id;
    }

    public static AddonLogicEvent RegisterLogicEvent(string pluginGuid, string name, ushort version, params AddonLogicType[] arguments)
    {
        RequireLogicThread();
        return new AddonLogicEvent(AddonLogicRegistry.Register(pluginGuid, name, version,
            AddonLogicKind.Event, AddonLogicType.Null, arguments, null));
    }

    internal static void RequireLogicThread()
    {
        if (GunsawMultiplayerPlugin.Instance?.UnityThreadId != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Use the Advanced Logic addon API on the Unity thread after Gunsaw Multiplayer loads.");
    }
}
