internal static partial class MultiplayerSession
{
    internal static bool Send(IGamePacket packet, ushort targetPeerId = 0, bool? priority = null, int? targetSession = null)
    {
        return SendPacket(packet, targetPeerId, priority, targetSession);
    }

    internal static bool HasPendingReliablePacket(ushort peer, PacketType type) =>
        TryResolveTargetSession(peer, out var session) && reliableChannel.HasPending(peer, session, type);

    internal static void UpdatePing()
    {
        if (!IsActive) return;
        var now = DateTime.UtcNow.Ticks;
        ushort[] targets;
        lock (statusLock)
        {
            if (now < nextPingTicks) return;
            nextPingTicks = now + TimeSpan.TicksPerSecond;
            pendingPingTicks = now;
            targets = isHost ? peers.Ids() : (hostPeerId == 0 ? [] : [hostPeerId]);
        }
        var packet = new PingPacket(now);
        foreach (var target in targets)
        {
            try { SendPacket(packet, target); }
            catch (IOException) { return; }
        }
    }

    internal static bool TryTakeIdentity(out ushort peerId, out string identity)
    {
        lock (statusLock)
        {
            var item = identities.Count == 0 ? null : identities.Dequeue();
            peerId = item == null ? (ushort)0 : item.PeerId;
            identity = item == null ? "" : item.Identity;
            return item != null && !string.IsNullOrEmpty(identity);
        }
    }

    internal static void SuggestCustomLevel(string levelCode, int sizeKiB)
    {
        if (IsHosting || !IsConnected || string.IsNullOrWhiteSpace(levelCode)) return;
        Send(new CustomLevelSuggestionPacket(levelCode, sizeKiB), hostPeerId, true);
    }

    internal static bool TryTakeCustomLevelSuggestion(out ushort peerId, out CustomLevelSuggestionPacket suggestion) => 
        TryTakePacket(customLevelSuggestions, out peerId, out suggestion);

    internal static bool TryTakeSnapshot(out ushort peerId, out PlayerSnapshotPacket packet)
    {
        lock (statusLock)
        {
            peerId = 0;
            packet = default;
            foreach (var pair in snapshots)
            {
                peerId = pair.Key;
                packet = pair.Value;
                break;
            }
            if (peerId == 0) return false;
            snapshots.Remove(peerId);
            return true;
        }
    }

    internal static bool TryTakeWorldSnapshot(out byte[] data) => TryTakePacket(worldSnapshots, out _, out data);
    
    internal static bool TryTakeWorldEnvironment(out WorldEnvironmentPacket packet) => TryTakePacket(worldEnvironments, out _, out packet);

    internal static bool TryTakeDoorState(out ushort peerId, out DoorStatePacket packet) => TryTakePacket(doorStates, out peerId, out packet);

    internal static bool TryTakeWorldInput(out ushort peerId, out WorldInputPacket packet)
        => TryTakePacket(worldInputs, out peerId, out packet);

    internal static bool TryTakeWorldDamage(out WorldDamagePacket packet)
        => TryTakePacket(worldDamage, out _, out packet);

    internal static bool TryTakeNpcSnapshot(out byte[] data) => TryTakePacket(npcSnapshots, out _, out data);

    internal static bool TryTakeNpcDamage(out ushort peerId, out NpcDamagePacket packet) => TryTakePacket(npcDamage, out peerId, out packet);

    internal static bool TryTakeDuneEat(out ushort peerId, out DuneEatPacket packet) => TryTakePacket(duneEats, out peerId, out packet);

    internal static bool TryTakeNpcSpeech(out ushort peerId, out NpcSpeechPacket packet) => TryTakePacket(npcSpeech, out peerId, out packet);

    internal static bool TryTakeWorldInteraction(out ushort peerId, out WorldInteractionPacket packet) => TryTakePacket(worldInteractions, out peerId, out packet);

    internal static bool TryTakePlayerDamage(out ushort peerId, out PlayerDamagePacket packet)
        => TryTakePacket(playerDamage, out peerId, out packet);

    internal static bool TryTakePvpDamage(out ushort peerId, out PlayerDamagePacket packet)
        => TryTakePacket(pvpDamage, out peerId, out packet);

    internal static bool TryTakeWorldFire(out WorldFirePacket packet)
        => TryTakePacket(worldFires, out _, out packet);

    internal static bool TryTakeWorldExplosion(out WorldExplosionPacket packet)
        => TryTakePacket(worldExplosions, out _, out packet);

    internal static bool TryTakeShotVisual(out ushort peerId, out ShotVisualPacket packet)
        => TryTakePacket(shotVisuals, out peerId, out packet);

    internal static bool TryTakePlayerState(out ushort peerId, out PlayerStatePacket packet)
    {
        lock (statusLock)
        {
            peerId = 0;
            packet = default;
            foreach (var pair in playerStates)
            {
                peerId = pair.Key;
                packet = pair.Value;
                break;
            }
            if (peerId == 0) return false;
            playerStates.Remove(peerId);
            return true;
        }
    }

    internal static bool TryTakePlayerSpecialLines(out ushort peerId, out PlayerSpecialLinesPacket packet)
    {
        lock (statusLock)
        {
            peerId = 0;
            packet = default;
            foreach (var pair in playerSpecialLines) { peerId = pair.Key; packet = pair.Value; break; }
            if (peerId == 0) return false;
            playerSpecialLines.Remove(peerId);
            return true;
        }
    }

    internal static bool TryTakeReloadEffect(out ushort peerId, out ReloadEffectPacket packet)
        => TryTakePacket(reloadEffects, out peerId, out packet);

    internal static bool TryTakePlayerSound(out ushort peerId, out PlayerSoundPacket packet)
        => TryTakePacket(playerSounds, out peerId, out packet);

    internal static bool TryTakeProjectileImpact(out ushort peerId, out ProjectileImpactPacket packet)
        => TryTakePacket(projectileImpacts, out peerId, out packet);

    internal static bool TryTakeVelvetWeb(out ushort peerId, out VelvetWebPacket packet)
        => TryTakePacket(velvetWebs, out peerId, out packet);

    internal static bool TryTakePlayerTeleport(out ushort peerId, out PlayerTeleportPacket packet)
        => TryTakePacket(playerTeleports, out peerId, out packet);

    internal static bool TryTakeAdvancedPlayerAction(out ushort peerId, out AdvancedPlayerActionPacket packet)
        => TryTakePacket(advancedPlayerActions, out peerId, out packet);

    internal static bool TryTakeControlledHit(out ushort peerId, out ControlledHitPacket packet)
        => TryTakePacket(controlledHits, out peerId, out packet);

    internal static bool TryTakeAutoRespawn(out ushort peerId, out AutoRespawnPacket packet)
        => TryTakePacket(autoRespawns, out peerId, out packet);

    internal static bool TryTakeControlledDeath(out ushort peerId, out ControlledDeathPacket packet)
        => TryTakePacket(controlledDeaths, out peerId, out packet);

    internal static bool TryTakeAdvancedInput(out ushort peerId, out AdvancedInputPacket packet)
        => TryTakePacket(advancedInputs, out peerId, out packet);

    internal static bool TryTakeAdvancedHud(out ushort peerId, out AdvancedHudPacket packet)
        => TryTakePacket(advancedHudStates, out peerId, out packet);

    internal static bool TryTakeAdvancedPresentation(out ushort peerId, out AdvancedPresentationPacket packet)
        => TryTakePacket(advancedPresentationStates, out peerId, out packet);

    internal static bool TryTakeVehicleEject(out ushort peerId, out VehicleEjectPacket packet)
        => TryTakePacket(vehicleEjects, out peerId, out packet);

    internal static bool TryTakeVehicleImpact(out ushort peerId, out VehicleImpactPacket packet)
        => TryTakePacket(vehicleImpacts, out peerId, out packet);

    internal static bool TryTakeHalfControl(out ushort peerId, out HalfControlPacket packet)
        => TryTakePacket(halfControlEvents, out peerId, out packet);

    internal static bool TryTakeTeleportRequest(out ushort peerId, out TeleportRequestPacket packet)
        => TryTakePacket(teleportRequests, out peerId, out packet);

    internal static bool TryTakePlayerGrab(out ushort peerId, out PlayerGrabPacket packet)
        => TryTakePacket(playerGrabs, out peerId, out packet);

    internal static bool TryTakeNpcImpulse(out ushort peerId, out NpcImpulsePacket packet)
        => TryTakePacket(npcImpulses, out peerId, out packet);

    internal static bool TryTakeNpcGrab(out ushort peerId, out NpcGrabPacket packet)
        => TryTakePacket(npcGrabs, out peerId, out packet);

    internal static bool TryTakeMissionFinished(out ushort peerId, out MissionFinishedPacket packet)
        => TryTakePacket(missionFinished, out peerId, out packet);

    internal static bool TryTakePlayerPerformance(out ushort peerId, out PlayerPerformancePacket packet)
        => TryTakePacket(playerPerformance, out peerId, out packet);

    internal static bool TryTakePlayerKill(out ushort peerId, out PlayerKillPacket packet)
    {
        lock (statusLock)
        {
            while (TryTakePacket(playerKills, out peerId, out var kill))
            {
                peers.TryGet(kill.Packet.KillerId, out var killer);
                if (!ReferenceEquals(killer, kill.Killer)) continue;
                packet = kill.Packet;
                return true;
            }
            packet = default;
            return false;
        }
    }

    internal static bool TryTakePlayerCarry(out ushort peerId, out PlayerCarryPacket packet)
    {
        lock (statusLock)
        {
            var deferred = false;
            for (var remaining = playerCarries.Count; remaining > 0; remaining--)
            {
                var item = playerCarries.Dequeue();
                if (!peers.TryGet(item.PeerId, out var sender) || !ReferenceEquals(sender, item.Connection)) continue;
                var carry = item.Packet;
                if (carry.ExpiresAt != 0 && DateTime.UtcNow.Ticks >= carry.ExpiresAt) continue;
                peers.TryGet(carry.Packet.CarrierId, out var carrier);
                peers.TryGet(carry.Packet.TargetId, out var target);
                if (carry.Carrier != null && !ReferenceEquals(carrier, carry.Carrier) ||
                    carry.Target != null && !ReferenceEquals(target, carry.Target)) continue;
                if (carrier == null && carry.Packet.CarrierId != localPeerId ||
                    target == null && carry.Packet.TargetId != localPeerId)
                {
                    playerCarries.Enqueue(item);
                    deferred = true;
                    continue;
                }
                if (deferred)
                    for (var unprocessed = remaining - 1; unprocessed > 0; unprocessed--)
                        playerCarries.Enqueue(playerCarries.Dequeue());
                peerId = item.PeerId;
                packet = carry.Packet;
                return true;
            }
            peerId = 0;
            packet = default;
            return false;
        }
    }

    internal static bool TryTakeHostFps(out ushort peerId, out HostFpsPacket packet)
        => TryTakePacket(hostFpsPackets, out peerId, out packet);

    internal static bool TryTakeChat(out ushort peerId, out string sender, out string message, out PeerState? connection)
    {
        lock (statusLock)
        {
            while (chatMessages.Count != 0)
            {
                var chat = chatMessages.Dequeue();
                if (!peers.TryGet(chat.PeerId, out var current) || !ReferenceEquals(current, chat.Connection)) continue;
                peerId = chat.System ? (ushort)0 : chat.PeerId;
                sender = chat.System ? "SYSTEM" : current.Name;
                message = chat.Message;
                connection = chat.System ? null : current;
                return true;
            }
            peerId = 0;
            sender = "";
            message = "";
            connection = null;
            return false;
        }
    }

    private static bool TryTakePacket<TPacket>(Queue<PeerPacket<TPacket>> queue, out ushort peerId, out TPacket packet)
    {
        lock (statusLock)
        {
            while (queue.Count != 0)
            {
                var item = queue.Dequeue();
                if (!peers.TryGet(item.PeerId, out var current) || !ReferenceEquals(current, item.Connection)) continue;
                peerId = item.PeerId;
                packet = item.Packet;
                return true;
            }
            peerId = 0;
            packet = default;
            return false;
        }
    }
}
