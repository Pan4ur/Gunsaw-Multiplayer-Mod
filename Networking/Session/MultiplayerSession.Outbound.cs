internal static partial class MultiplayerSession
{
    private static bool SendPacket(IGamePacket packet, ushort targetId = 0, bool? priority = null, int? targetSession = null)
    {
        if (packet == null)
            return false;
        var accepted = TrySendPacket(packet, targetId, priority, targetSession);
        if (!accepted && packet.Settings.Reliable)
            SetStatus("Reliable send window and backlog are full; packet was not accepted.");
        
        return accepted;
    }

    private static bool TrySendPacket(IGamePacket packet, ushort targetId = 0, bool? priority = null, int? targetSession = null)
    {
        if (!targetSession.HasValue)
        {
            if (!TryResolveTargetSession(targetId, out var resolved)) return false;
            targetSession = resolved;
        }

        var generation = 0;
        var slot = 0;
        if (packet is NpcSnapshotPacket snapshot)
        {
            generation = snapshot.TransferId;
            slot = snapshot.ChunkIndex;
        }
        return TrySendSerialized(packet.Type, packet.Settings, PacketCodec.Encode(packet), targetId, priority, generation, slot, targetSession);
    }

    private static bool TryResolveTargetSession(ushort targetId, out int targetSession)
    {
        lock (statusLock)
        {
            if (targetId == 0)
            {
                targetSession = 0;
                return true;
            }
            if (targetId == hostPeerId)
            {
                targetSession = 0;
                return true;
            }
            if (peerHelloSequences.TryGetValue(targetId, out targetSession)) return true;
            if (peers.TryGet(targetId, out var peer) && peer.ObservedSession is int observed)
            {
                targetSession = observed;
                return true;
            }
            if (!p2pPeers.TryGetValue(targetId, out var path) || !path.SessionSequence.HasValue) return false;
            targetSession = path.SessionSequence.Value;
            return true;
        }
    }

    private static bool TrySendSerialized(PacketType type, DeliverySettings policy, byte[] data, ushort targetId, bool? priority = null, int generation = 0, int slot = 0, int? targetSession = null)
    {
        if (socket == null || !relayConnected) throw new IOException("Relay connection is closed.");
        if (!targetSession.HasValue)
        {
            if (!TryResolveTargetSession(targetId, out var resolved)) return false;
            targetSession = resolved;
        }
        if (targetId == 0 && (connectionMode != ConnectionMode.Relay || (policy.Reliable && isHost)))
        {
            var targets = new List<(ushort Id, int Session)>();
            lock (statusLock)
            {
                var targetSet = new HashSet<ushort>(peers.Ids());
                if (connectionMode != ConnectionMode.Relay)
                    foreach (var peerId in p2pPeers.Keys)
                        if (peerId != 0 && peerId != localPeerId) targetSet.Add(peerId);
                foreach (var peerId in targetSet)
                    if (TryResolveTargetSession(peerId, out var resolved)) targets.Add((peerId, resolved));
            }
            if (targets.Count > 0)
            {
                var accepted = true;
                foreach (var target in targets)
                    accepted &= TrySendSerialized(type, policy, data, target.Id, priority, generation, slot, target.Session);
                return accepted;
            }
        }
        var id = type == PacketType.Hello ? Volatile.Read(ref localHelloSequence) : policy.Reliable ? reliableChannel.NextSequenceId() : 0;
        var outbound = new OutboundPacket(type, policy, targetId, data, priority, policy.Reliable, id, generation, slot, targetSession.Value);
        if (outbound.Reliable)
        {
            if (!reliableChannel.Track(outbound, out var waiting)) return false;
            if (waiting)
            {
                sendSignal.Set();
                return true;
            }
        }
        
        if (!sendQueue.TryEnqueue(outbound))
        {
            if (outbound.Reliable)
            {
                reliableChannel.ScheduleInitialSend(outbound.SequenceId);
                sendSignal.Set();
                return true;
            }
            SetStatus("Network send queue is overloaded; dropping a packet.");
            return false;
        }
        sendSignal.Set();
        return true;
    }
}
