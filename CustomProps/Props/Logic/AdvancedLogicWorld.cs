using UnityEngine;

internal readonly struct AdvancedLogicPlayerRef : IEquatable<AdvancedLogicPlayerRef>
{
    internal readonly long Map;
    internal readonly ushort Peer;
    internal readonly int Session;

    internal AdvancedLogicPlayerRef(long map, ushort peer, int session)
    {
        Map = map;
        Peer = peer;
        Session = session;
    }

    public bool Equals(AdvancedLogicPlayerRef other) => Map == other.Map && Peer == other.Peer && Session == other.Session;
    public override bool Equals(object? other) => other is AdvancedLogicPlayerRef player && Equals(player);
    public override int GetHashCode() => (Map, Peer, Session).GetHashCode();
}

internal readonly struct AdvancedLogicEntityRef : IEquatable<AdvancedLogicEntityRef>
{
    internal readonly long Map;
    internal readonly long Id;

    internal AdvancedLogicEntityRef(long map, long id)
    {
        Map = map;
        Id = id;
    }

    public bool Equals(AdvancedLogicEntityRef other) => Map == other.Map && Id == other.Id;
    public override bool Equals(object? other) => other is AdvancedLogicEntityRef entity && Equals(entity);
    public override int GetHashCode() => (Map, Id).GetHashCode();
}

internal interface IAdvancedLogicWorld
{
    int RoundDuration { get; }
    bool IsValid(AdvancedLogicValue target);
    AdvancedLogicValue GetProperty(string property, AdvancedLogicValue target);
    AdvancedPlayerActionTicket? SetProperty(string property, AdvancedLogicValue target, AdvancedLogicValue value);
    IEnumerable<AdvancedLogicValue> QueryPlayers(string query, string? team);
    IEnumerable<AdvancedLogicValue> QueryNpcs();
    IEnumerable<AdvancedLogicValue> QueryEntities(string operation, AdvancedLogicValue filter, AdvancedLogicValue area);
    IEnumerable<AdvancedLogicValue> FilterTargets(string operation, AdvancedLogicCollection source, AdvancedLogicValue filter, AdvancedLogicValue area);
    IEnumerable<AdvancedLogicValue> QueryInventory(AdvancedLogicValue target);
    IEnumerable<AdvancedLogicValue> QueryTags(AdvancedLogicValue target);
    AdvancedLogicRayHit Raycast(Vector2 origin, Vector2 direction, float distance, int layers);
    IEnumerable<AdvancedLogicValue> Overlap(Vector2 center, AdvancedLogicValue size, int layers);
    void ApplyPhysics(string operation, AdvancedLogicValue target, AdvancedLogicValue argument);
    void ApplyNpc(string operation, AdvancedLogicValue target, AdvancedLogicValue argument, Func<AdvancedLogicValue>? follow,
        (float Duration, CameraCurve Curve) transition);
    AdvancedLogicValue Spawn(AdvancedLogicNode template, Vector2 position);
    AdvancedLogicValue Clone(AdvancedLogicValue target, Vector2 position);
    void DestroySpawned(AdvancedLogicValue target);
    void SetEntityTag(AdvancedLogicValue target, string tag, bool add);
    double ChangeEntityHealth(AdvancedLogicValue target, double amount, bool heal);
    void ApplyProp(string operation, AdvancedLogicValue target, AdvancedLogicValue argument);
    void ApplyHud(AdvancedLogicNode node, AdvancedLogicValue recipient, AdvancedLogicValue value);
    void ApplyPresentation(AdvancedLogicNode node, AdvancedLogicValue first, AdvancedLogicValue second, AdvancedLogicValue third);
    void ResetPresentationCamera();
    void ApplyGameAction(string operation, AdvancedLogicValue target, AdvancedLogicValue score);
    AdvancedPlayerActionTicket Teleport(AdvancedLogicValue target, Vector2 position, bool resetVelocity);
    AdvancedPlayerActionTicket StartPlayerAction(AdvancedPlayerOperation operation, AdvancedLogicValue player,
        AdvancedLogicValue argument, AdvancedLogicValue amount);
    void Prune();
}

internal readonly struct AdvancedLogicRayHit
{
    internal readonly AdvancedLogicValue Entity;
    internal readonly Vector2 Point;
    internal readonly Vector2 Normal;
    internal readonly float Distance;
    internal readonly bool Hit;

    internal AdvancedLogicRayHit(AdvancedLogicValue entity, Vector2 point, Vector2 normal, float distance)
    {
        Entity = entity;
        Point = point;
        Normal = normal;
        Distance = distance;
        Hit = true;
    }

    internal AdvancedLogicValue Field(int index) => index switch
    {
        0 => new AdvancedLogicValue(Hit),
        1 => Entity.ConvertTo(AdvancedLogicType.EntityRef),
        2 => new AdvancedLogicValue(Point),
        3 => new AdvancedLogicValue(Normal),
        4 => new AdvancedLogicValue((double)Distance),
        _ => throw new InvalidOperationException("Unknown raycast output.")
    };
}

internal sealed class AdvancedPlayerActionTicket
{
    internal AdvancedPlayerActionStatus Status;

    internal AdvancedPlayerActionTicket(AdvancedPlayerActionStatus status = AdvancedPlayerActionStatus.Pending) => Status = status;
}
