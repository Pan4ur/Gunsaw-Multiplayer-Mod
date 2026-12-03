using UnityEngine;

internal sealed partial class LocalPlayerReplication
{
    private static long nextAutomaticRespawnRequest;
    private PendingAutoRespawn? pendingAutoRespawn;
    private BodyScript? cancelledAutoRespawnBody;

    private sealed class PendingAutoRespawn(BodyScript body, AutoRespawnPacket request)
    {
        internal readonly BodyScript Body = body;
        internal readonly AutoRespawnPacket Request = request;
        internal readonly float Deadline = Time.unscaledTime + 5f;
        internal float RetryAt;
        internal AutoRespawnPacket? Reply;
    }

    private void TryAutomaticRespawn(PlayerScript player, BodyScript body)
    {
        if (!LogicTickService.NeedsRespawnControl)
        {
            RespawnLocalPlayer(player, body);
            return;
        }
        
        if (cancelledAutoRespawnBody == body)
        {
            respawnAt = -1f;
            return;
        }
        
        var epoch = MultiplayerSession.CurrentSceneEpoch;
        if (!LogicTickService.IsLoadedMapEpoch(epoch, body.gameObject.scene.handle))
            return;
        
        if (LogicTickService.CanSimulate)
        {
            var position = (Vector2)ResolveRespawnPosition(body);
            if (LogicTickService.AdjustAutomaticRespawn(MultiplayerSession.LocalPeerId, body, ref position))
                RespawnLocalPlayer(player, body, position);
            else 
                CancelAutomaticRespawn(body);
            return;
        }
        
        if (pendingAutoRespawn == null || pendingAutoRespawn.Body != body || pendingAutoRespawn.Request.Epoch != epoch || pendingAutoRespawn.Request.Session != MultiplayerSession.LocalSessionSequence)
        {
            var position = ResolveRespawnPosition(body);
            pendingAutoRespawn = new PendingAutoRespawn(body, new AutoRespawnPacket(epoch, MultiplayerSession.LocalSessionSequence, Interlocked.Increment(ref nextAutomaticRespawnRequest), AutoRespawnDecision.Request, position.x, position.y));
        }
        
        var pending = pendingAutoRespawn;
        if (pending.Reply is AutoRespawnPacket reply)
        {
            pendingAutoRespawn = null;
            if (reply.Decision == AutoRespawnDecision.Allowed)
                RespawnLocalPlayer(player, body, new Vector2(reply.X, reply.Y));
            else
                CancelAutomaticRespawn(body);
            return;
        }
        
        var now = Time.unscaledTime;
        if (now >= pending.Deadline)
        {
            CancelAutomaticRespawn(body);
            return;
        }
        
        if (now < pending.RetryAt) return;
        pending.RetryAt = now + 0.6f;
        try { MultiplayerSession.Send(pending.Request, MultiplayerSession.HostPeerId); }
        catch (IOException) { }
    }

    internal void ReceiveAutoRespawn(AutoRespawnPacket packet)
    {
        if (pendingAutoRespawn is PendingAutoRespawn pending && pending.Body != null && !pending.Body.isAlive &&
            PlayerScript.player?.bodyScript == pending.Body && packet.Request == pending.Request.Request &&
            packet.Epoch == pending.Request.Epoch && packet.Session == pending.Request.Session &&
            LogicTickService.IsLoadedMapEpoch(packet.Epoch, pending.Body.gameObject.scene.handle))
            pending.Reply = packet;
    }

    private void CancelAutomaticRespawn(BodyScript body)
    {
        cancelledAutoRespawnBody = body;
        pendingAutoRespawn = null;
        respawnAt = -1f;
    }

    private void ClearAutomaticRespawn()
    {
        cancelledAutoRespawnBody = null;
        pendingAutoRespawn = null;
    }
}