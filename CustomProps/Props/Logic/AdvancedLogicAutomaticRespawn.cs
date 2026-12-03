using UnityEngine;

internal static class AdvancedLogicAutomaticRespawn
{
    internal static void PumpNetwork()
    {
        for (var index = 0; index < 32 && MultiplayerSession.TryTakeAutoRespawn(out var peer, out var packet); index++)
        {
            if (MultiplayerSession.IsHost) Decide(peer, packet);
            else if (peer == MultiplayerSession.HostPeerId && packet.Decision != AutoRespawnDecision.Request &&
                packet.Session == MultiplayerSession.LocalSessionSequence)
                LocalPlayerReplication.Instance?.ReceiveAutoRespawn(packet);
        }
    }

    private static void Decide(ushort peer, AutoRespawnPacket packet)
    {
        if (packet.Decision != AutoRespawnDecision.Request || !LogicTickService.NeedsRespawnControl ||
            !MultiplayerSession.CanReceivePeerState(peer, packet.Session)) return;
        var body = NetworkAvatarManager.RemoteBodyForPeer(peer);
        if (body == null || body.isAlive || !LogicTickService.IsLoadedMapEpoch(packet.Epoch, body.gameObject.scene.handle)) return;
        var replica = NetworkAvatarManager.ReplicaForBody(body);
        if (replica == null || replica.AutoRespawnDeathTime < 0 ||
            Time.unscaledTime + 0.25f < replica.AutoRespawnDeathTime + MultiplayerSession.RespawnTimeSeconds) return;

        if (replica.AutoRespawnReply is AutoRespawnPacket previous && previous.Epoch == packet.Epoch && previous.Session == packet.Session)
        {
            if (previous.Request == packet.Request) Send(peer, previous);
            return;
        }
        if (packet.Request <= replica.LastAutoRespawnRequest) return;
        var position = new Vector2(packet.X, packet.Y);
        var allowed = MultiplayerSession.AllowRespawn && replica.LivesRemaining != 0 &&
            LogicTickService.AdjustAutomaticRespawn(peer, body, ref position);
        var reply = new AutoRespawnPacket(packet.Epoch, packet.Session, packet.Request,
            allowed ? AutoRespawnDecision.Allowed : AutoRespawnDecision.Cancelled, position.x, position.y);
        replica.AutoRespawnReply = reply;
        replica.LastAutoRespawnRequest = packet.Request;
        Send(peer, reply);
    }

    private static void Send(ushort peer, AutoRespawnPacket reply)
    {
        try { MultiplayerSession.Send(reply, peer, targetSession: reply.Session); }
        catch (IOException) { }
    }
}
