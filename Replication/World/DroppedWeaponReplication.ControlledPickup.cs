using UnityEngine;

public partial class DroppedWeaponReplication
{
    private const float PickupTimeout = 2f;
    private const float PickupDistance = 2.25f;
    private readonly Dictionary<ulong, PickupReservation> pickupReservations = new();
    private readonly List<ulong> expiredPickups = new();
    private PendingPickup? pendingPickup;
    private static int nextPickupRequest;

    private sealed class PendingPickup(BodyScript body, DroppedWeapon drop, ulong target, int epoch, int request)
    {
        internal readonly BodyScript Body = body;
        internal readonly DroppedWeapon Drop = drop;
        internal readonly WeaponPreset Preset = drop.stats;
        internal readonly ulong Target = target;
        internal readonly int Epoch = epoch;
        internal readonly int Request = request;
        internal readonly float Deadline = Time.unscaledTime + PickupTimeout;
        internal bool Approved;
    }

    private readonly struct PickupReservation(ushort peer, int session, DroppedWeapon drop, int epoch, int request)
    {
        internal readonly ushort Peer = peer;
        internal readonly int Session = session;
        internal readonly DroppedWeapon Drop = drop;
        internal readonly WeaponPreset Preset = drop.stats;
        internal readonly int Epoch = epoch;
        internal readonly int Request = request;
        internal readonly float Deadline = Time.unscaledTime + PickupTimeout;
    }

    internal static bool PickupEnabled => !MultiplayerSession.IsActive ||
        MultiplayerSession.WeaponPickupEnabled && !MultiplayerSession.GunGameEnabled && !MultiplayerSession.PropHuntEnabled;

    internal bool TryControlledPickup(BodyScript body, DroppedWeapon drop, bool pressed)
    {
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        if (pendingPickup != null && (pendingPickup.Epoch != epoch || pendingPickup.Deadline <= Time.unscaledTime ||
            pendingPickup.Body != body || pendingPickup.Drop == null || pendingPickup.Drop.stats != pendingPickup.Preset))
            pendingPickup = null;
        if (body == null || drop == null || drop.stats == null || PlayerScript.player?.bodyScript != body ||
            !LogicTickService.IsLoadedMapEpoch(epoch, body.gameObject.scene.handle) || Input.GetKey(PlayerScript.player.keys["Walk"]))
            return false;
        if (pendingPickup is PendingPickup granted && granted.Approved && granted.Drop == drop)
        {
            pendingPickup = null;
            if (!TryPickupId(drop, out _, out var currentTarget) || currentTarget != granted.Target) return false;
            return SendWeaponInteraction(drop, body, InteractionType.WeaponPickup, granted.Epoch, granted.Request);
        }
        if (!pressed || pendingPickup != null || !TryPickupId(drop, out _, out var target)) return false;
        var request = Interlocked.Increment(ref nextPickupRequest);
        if (MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.WeaponPickupRequest, target,
            sceneEpoch: epoch, pickupRequestId: request), MultiplayerSession.HostPeerId))
            pendingPickup = new PendingPickup(body, drop, target, epoch, request);
        return false;
    }

    internal void ReceivePickupDecision(WorldInteractionPacket packet)
    {
        if (pendingPickup is not PendingPickup current || packet.TargetId != current.Target || packet.PickupRequestId != current.Request ||
            packet.SceneEpoch != current.Epoch || packet.SceneEpoch != MultiplayerSession.CurrentSceneEpoch) return;
        if (packet.Manual) current.Approved = true;
        else pendingPickup = null;
    }

    internal void HandlePickupRequest(WorldReplication world, ushort peer, string id, WorldInteractionPacket packet)
    {
        if (!LogicTickService.NeedsPickupControl || packet.SceneEpoch != MultiplayerSession.CurrentSceneEpoch ||
            !MultiplayerSession.TryGetPeerSession(peer, out _, out var session)) return;
        var allowed = false;
        var body = NetworkAvatarManager.RemoteBodyForPeer(peer);
        if (PickupEnabled && body != null && body.isAlive && body.IsConsc() && !body.inVehicle && body.weapon != null &&
            !body.weapon.dismembered && LogicTickService.IsLoadedMapEpoch(packet.SceneEpoch.Value, body.gameObject.scene.handle) &&
            world.bodies.bodies.TryGetValue(id, out var rigidbody) && rigidbody != null &&
            rigidbody.GetComponentInParent<DroppedWeapon>() is DroppedWeapon drop && drop != null && drop.stats != null &&
            body.weapons != null && !body.weapons.Contains(drop.stats) && WithinPickupDistance(body, drop) &&
            !IsPickupReserved(packet.TargetId) && !pickupReservations.Values.Any(reservation => reservation.Peer == peer && IsCurrent(reservation))
            && LogicTickService.AllowItemPickup(peer, body, drop))
        {
            pickupReservations[packet.TargetId] = new PickupReservation(peer, session, drop, packet.SceneEpoch.Value, packet.PickupRequestId);
            allowed = true;
        }
        if (!MultiplayerSession.Send(new WorldInteractionPacket(InteractionType.WeaponPickupDecision, packet.TargetId, manual: allowed,
            sceneEpoch: packet.SceneEpoch, pickupRequestId: packet.PickupRequestId), peer, targetSession: session) && allowed)
            pickupReservations.Remove(packet.TargetId);
    }

    internal bool ConsumePickupReservation(ushort peer, BodyScript body, DroppedWeapon drop, WorldInteractionPacket packet)
    {
        if (!LogicTickService.NeedsPickupControl) return packet.PickupRequestId == 0;
        if (!IsPickupReserved(packet.TargetId) || !pickupReservations.TryGetValue(packet.TargetId, out var reservation) ||
            reservation.Peer != peer || reservation.Request != packet.PickupRequestId || reservation.Epoch != packet.SceneEpoch ||
            reservation.Drop != drop || !body.isAlive || !WithinPickupDistance(body, drop)) return false;
        pickupReservations.Remove(packet.TargetId);
        return true;
    }

    private static bool WithinPickupDistance(BodyScript body, DroppedWeapon drop)
    {
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        var position = replica != null && replica.hasAuthoritativePosition ? replica.lastAuthoritativePosition : (Vector2)body.transform.position;
        return (position - (Vector2)drop.transform.position).sqrMagnitude <= PickupDistance * PickupDistance;
    }

    internal static DroppedWeapon PickupCandidate(BodyWepPickup pickup)
    {
        var drop = pickup.curDrop;
        var weapons = WorldReplication.Instance?.weapons;
        return weapons != null && weapons.IsPickupReserved(drop) ? null : drop;
    }

    internal bool IsPickupReserved(DroppedWeapon drop) =>
        MultiplayerSession.IsHost && LogicTickService.NeedsPickupControl && pickupReservations.Count > 0 &&
        drop != null && TryPickupId(drop, out _, out var target) && IsPickupReserved(target);

    private bool IsPickupReserved(ulong target)
    {
        if (!pickupReservations.TryGetValue(target, out var existing)) return false;
        if (IsCurrent(existing)) return true;
        pickupReservations.Remove(target);
        return false;
    }

    private static bool IsCurrent(PickupReservation existing) =>
        existing.Epoch == MultiplayerSession.CurrentSceneEpoch && existing.Deadline > Time.unscaledTime &&
        existing.Drop != null && existing.Drop.stats == existing.Preset &&
        MultiplayerSession.CanReceivePeerState(existing.Peer, existing.Session);

    internal void PrunePickupReservations()
    {
        if (pickupReservations.Count == 0) return;
        foreach (var reservation in pickupReservations)
            if (!IsCurrent(reservation.Value)) expiredPickups.Add(reservation.Key);
        foreach (var id in expiredPickups) pickupReservations.Remove(id);
        expiredPickups.Clear();
    }

    internal void ClearControlledPickups()
    {
        pendingPickup = null;
        pickupReservations.Clear();
        expiredPickups.Clear();
    }

    private static bool TryPickupId(DroppedWeapon drop, out string id, out ulong target)
    {
        id = "";
        target = 0;
        var world = WorldReplication.Instance;
        if (world == null || drop == null) return false;
        var body = drop.GetComponent<Rigidbody2D>() ?? drop.GetComponentInChildren<Rigidbody2D>(true);
        if (body == null || !WorldBodyReplication.IsWorldBody(body)) return false;
        id = world.Id(body);
        target = world.WireId(id);
        return target != 0;
    }
}
