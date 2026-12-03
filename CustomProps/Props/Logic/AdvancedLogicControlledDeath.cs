using UnityEngine;

internal static class AdvancedLogicControlledDeath
{
    private const float DecisionTimeout = 5f;
    private const int HitQueueLimit = 64;
    private static readonly Queue<ControlledHitPacket> hits = new();
    private static BodyScript? currentBody;
    private static int currentEpoch;
    private static int currentSession;
    private static float deadline;
    private static ControlledDeathDecision decision;
    private static long nextHitId;

    internal static long Issue(NetworkAvatarReplication replica, int epoch)
    {
        var id = Interlocked.Increment(ref nextHitId);
        replica.AddControlledDeathHit(epoch, id);
        return id;
    }

    internal static void ReceiveHit(BodyScript body, ControlledHitPacket hit)
    {
        SyncBody(body);
        if (hits.Count < HitQueueLimit) hits.Enqueue(hit);
    }

    private static void SyncBody(BodyScript? body)
    {
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        var session = MultiplayerSession.LocalSessionSequence;
        if (currentBody == body && currentEpoch == epoch && currentSession == session && MultiplayerSession.IsConnected) return;
        hits.Clear();
        deadline = 0;
        decision = ControlledDeathDecision.Request;
        currentBody = body;
        currentEpoch = epoch;
        currentSession = session;
    }

    internal static void Pump()
    {
        var body = PlayerScript.player?.bodyScript;
        SyncBody(body);
        for (var index = 0; index < 64 && MultiplayerSession.TryTakeControlledDeath(out var peer, out var packet); index++)
        {
            if (MultiplayerSession.IsHost) Decide(peer, packet);
            else if (peer == MultiplayerSession.HostPeerId && packet.Epoch == currentEpoch && packet.Session == currentSession &&
                packet.Decision != ControlledDeathDecision.Request && deadline != 0 && hits.Count > 0 && hits.Peek().HitId == packet.HitId)
                decision = packet.Decision;
        }
        if (body == null || !body.isAlive)
        {
            hits.Clear();
            deadline = 0;
            decision = ControlledDeathDecision.Request;
            return;
        }
        for (var index = 0; index < HitQueueLimit && hits.Count > 0; index++)
        {
            var hit = hits.Peek();
            var lethal = NetworkAvatarManager.WouldControlledHitKill(body, hit.Damage);
            if (lethal && decision == ControlledDeathDecision.Request && hit.HitId > 0)
            {
                if (deadline == 0)
                {
                    deadline = Time.unscaledTime + DecisionTimeout;
                    Send(MultiplayerSession.HostPeerId, new ControlledDeathPacket(hit.Epoch, hit.TargetSession, hit.HitId,
                        ControlledDeathDecision.Request));
                }
                if (Time.unscaledTime < deadline) return;
            }
            hits.Dequeue();
            if (!lethal || decision == ControlledDeathDecision.Allowed)
                NetworkAvatarManager.ApplyControlledDamage(body, hit.Damage, hit.Wound);
            decision = ControlledDeathDecision.Request;
            deadline = 0;
            if (!body.isAlive) break;
        }
    }

    private static void Decide(ushort peer, ControlledDeathPacket packet)
    {
        if (!LogicTickService.NeedsDeathControl || packet.Decision != ControlledDeathDecision.Request ||
            !MultiplayerSession.CanReceivePeerState(peer, packet.Session)) return;
        var body = NetworkAvatarManager.RemoteBodyForPeer(peer);
        if (body == null || !body.isAlive || !LogicTickService.IsLoadedMapEpoch(packet.Epoch, body.gameObject.scene.handle)) return;
        if (NetworkAvatarManager.ReplicaForBody(body) is not NetworkAvatarReplication replica ||
            !replica.TryDecideControlledDeath(packet.Epoch, packet.HitId, () => LogicTickService.AllowGameplayDeath(peer, body), out var result))
            return;
        Send(peer, new ControlledDeathPacket(packet.Epoch, packet.Session, packet.HitId, result));
    }

    private static void Send(ushort peer, ControlledDeathPacket packet)
    {
        try { MultiplayerSession.Send(packet, peer, targetSession: MultiplayerSession.IsHost ? packet.Session : (int?)null); }
        catch (IOException) { }
    }
}
