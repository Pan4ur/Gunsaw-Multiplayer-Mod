using System.Net.Sockets;
using System.Text;

internal static partial class MultiplayerSession
{
    private static void Receive(UdpClient receiveSocket)
    {
        try
        {
            while (receiveSocket == socket && relayConnected)
            {
                var packet = ReadPacket(receiveSocket, out var senderId, out var sessionSequence, out var viaRelay);
            if (packet.Array == null) return;
            var decodedPacket = default(PayloadPacket);
            try
            {
            if (packet.Count < PacketHeader.Size || !PacketHeader.TryRead(packet.Array, packet.Offset, out var header)) continue;
            lock (statusLock)
            {
                if (receiveSocket != socket) return;
                if (!AcceptPeerPacket(packet, senderId, sessionSequence, viaRelay)) continue;
                if (header.Type is PacketType.Reliable or PacketType.ReliableAck &&
                    !ProcessReliablePacket(ref packet, senderId, sessionSequence)) continue;
            }
            if (!PacketCodec.TryDecode(packet, out decodedPacket)) continue;
            if (decodedPacket.Type is PacketType.AddonManifest or PacketType.AddonMessage)
            {
                ReceiveAddonPacket(receiveSocket, senderId, decodedPacket);
                continue;
            }
            if (IsEditorPacket(decodedPacket.Type))
                ReceiveEditorPacket(senderId, decodedPacket);
            else if (decodedPacket.Type == PacketType.Hello && isHost)
            {
                string connectedName;
                bool joined;
                lock (statusLock)
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    connectedName = NormalizePlayerName(HelloPacket.Read(ref reader).PlayerName);
                    joined = !peers.Contains(senderId);
                    TouchPeerLocked(senderId, connectedName);
                }
                var acceptedPacket = new AcceptedPacket(localPlayerName);
                SendPacket(acceptedPacket, senderId);
                string customLevel;
                lock (statusLock) customLevel = hostCustomLevel;
                if (!string.IsNullOrEmpty(customLevel)) QueueCustomLevelTransfer(customLevel, senderId);
                Send(CreateHostScenePacket(hostScene, hostSceneEpoch), senderId, false);
                Send(CreateSettingsPacket(), senderId);
                SendPeerNames(senderId);
                Send(new PeerNamePacket(senderId, connectedName, PeerHelloSequence(senderId)));
                GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() => TeamSystem.SendAll(senderId));
                ObserverSystem.SendCurrentState(senderId);
                SetStatus(connectedName + " connected. Sent scene " + hostScene + ".");
                if (joined) BroadcastSystemChat(connectedName + " joined the game.", true);
            }
            else if (decodedPacket.Type == PacketType.Accepted && !isHost && senderId == hostPeerId)
            {
                lock (statusLock)
                {
                    hostPeerId = senderId;
                    var reader = new PacketReader(decodedPacket.Payload);
                    TouchPeerLocked(senderId, NormalizePlayerName(AcceptedPacket.Read(ref reader).PlayerName));
                }
                SetStatus("Connected to host. Receiving match scene...");
            }
            else if (!isHost && decodedPacket.Type == PacketType.PeerName && senderId == hostPeerId)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var peer = PeerNamePacket.Read(ref reader);
                if (peer.PeerId == 0 || string.IsNullOrWhiteSpace(peer.Name)) continue;
                lock (statusLock)
                {
                    if (receiveSocket != socket) return;
                    if (peer.HelloSequence != 0)
                    {
                        var known = peerHelloSequences.TryGetValue(peer.PeerId, out var previousSequence);
                        if (known && previousSequence == peer.HelloSequence)
                        {
                            if (!IsPeerPresentOrTimedOut(peer.PeerId)) continue;
                        }
                        else
                        {
                            if (!RememberPeerHello(peer.PeerId, peer.HelloSequence)) continue;
                            if (known || peers.TryGet(peer.PeerId, out var discovered) &&
                                discovered.ObservedSession is int observed && observed != peer.HelloSequence)
                            {
                                DropPeer(peer.PeerId, false, PlayerName(peer.PeerId) + " left the lobby.");
                                if (connectionMode != ConnectionMode.Relay) SendControlToRelay(UdpP2PEnable);
                            }
                        }
                    }
                    TouchPeerLocked(peer.PeerId, NormalizePlayerName(peer.Name));
                    ReleasePendingHeadlamp(peer.PeerId, peer.HelloSequence);
                }
            }
            else if (decodedPacket.Type == PacketType.Disconnect)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var disconnect = DisconnectPacket.Read(ref reader);
                if (disconnect.Reason == DisconnectReason.PeerLeft)
                {
                    if (isHost || senderId != hostPeerId) continue;
                    var departedPeerId = disconnect.PeerId;
                    if (departedPeerId != 0 && departedPeerId != localPeerId && departedPeerId != senderId)
                    {
                        lock (statusLock)
                        {
                            pendingHeadlamps.Remove((departedPeerId, disconnect.HelloSequence));
                            if (disconnect.HelloSequence != 0)
                            {
                                if (peerHelloSequences.TryGetValue(departedPeerId, out var sequence))
                                {
                                    if (sequence != disconnect.HelloSequence)
                                    {
                                        RememberHelloSequence(departedPeerId, disconnect.HelloSequence);
                                        continue;
                                    }
                                }
                                else RememberPeerHello(departedPeerId, disconnect.HelloSequence);
                            }
                            DropPeer(departedPeerId, false, PlayerName(departedPeerId) + " left the lobby.");
                        }
                    }
                    continue;
                }
                if (isHost)
                {
                    lock (statusLock)
                    {
                        var sequence = PeerHelloSequence(senderId);
                        if (disconnect.HelloSequence != sequence && (disconnect.HelloSequence != 0 || reusedPeers.Contains(senderId))) continue;
                        if (senderId != localPeerId) Send(DisconnectPacket.PeerLeft(senderId, sequence));
                        DropPeer(senderId, false, PlayerName(senderId) + " left the lobby.");
                    }
                }
                else if (senderId == hostPeerId)
                {
                    if (disconnect.HelloSequence != 0 && disconnect.HelloSequence != Volatile.Read(ref localHelloSequence)) continue;
                    DropPeer(senderId, true, "Host closed the lobby.");
                }
                else
                {
                    lock (statusLock)
                    {
                        pendingHeadlamps.Remove((senderId, sessionSequence));
                        DropPeer(senderId, false, PlayerName(senderId) + " left the lobby.");
                    }
                }
                continue;
            }
            else if (!isHost && decodedPacket.Type == PacketType.CustomLevel && senderId == hostPeerId)
            {
                if (decodedPacket.Payload.Count < 12) continue;
                var reader = new PacketReader(decodedPacket.Payload);
                ReceiveCustomLevelChunk(receiveSocket, CustomLevelPacket.Read(ref reader));
            }
            else if (isHost && decodedPacket.Type == PacketType.CustomLevelSuggestion)
            {
                if (decodedPacket.Payload.Count > 512 * 1024) continue;
                var reader = new PacketReader(decodedPacket.Payload);
                var suggestion = CustomLevelSuggestionPacket.Read(ref reader);
                if (string.IsNullOrWhiteSpace(suggestion.LevelCode) || suggestion.LevelCode.Length > 512 * 1024) continue;
                suggestion = new CustomLevelSuggestionPacket(suggestion.LevelCode, Math.Max(0, Math.Min(8192, suggestion.SizeKiB)));
                EnqueueCustomLevelSuggestion(senderId, suggestion);
            }
            else if (!isHost && decodedPacket.Type == PacketType.Scene && senderId == hostPeerId)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var payload = ScenePacket.Read(ref reader).Scene;
                if (!string.IsNullOrEmpty(payload))
                {
                    lock (statusLock)
                    {
                        if (receiveSocket != socket) return;
                        if (payload == lastReceivedHostScene) continue;
                        var scene = payload;
                        var reload = false;
                        var customLevelTransferId = 0;
                        var customLevelHash = "";
                        var split = payload.IndexOf('\n');
                        if (split > 0)
                        {
                            scene = payload.Substring(0, split);
                            var rest = payload.Substring(split + 1);
                            var fields = rest.Split('\n');
                            var hasEpoch = int.TryParse(fields[0], out var epoch);
                            if (hasEpoch && epoch < expectedSceneEpoch) continue;
                            var hashField = fields.Skip(1).FirstOrDefault(value => value.StartsWith("H", StringComparison.Ordinal));
                            if (hashField != null)
                            {
                                customLevelHash = hashField.Substring(1).ToLowerInvariant();
                                if (customLevelHash.Length != 64 || customLevelHash.Any(value => !Uri.IsHexDigit(value))) continue;
                            }
                            for (var index = 1; index < fields.Length; index++)
                            {
                                if (fields[index] == "R") reload = true;
                                else if (fields[index] == "A")
                                {
                                    reload = true;
                                    ScoreboardSystem.PreserveForNextScene();
                                }
                                else if (fields[index].StartsWith("C", StringComparison.Ordinal))
                                    int.TryParse(fields[index].Substring(1), out customLevelTransferId);
                            }

                            if (hasEpoch && epoch != expectedSceneEpoch)
                            {
                                pendingSceneAdvanced = expectedSceneEpoch >= 0;
                                expectedSceneEpoch = epoch;
                            }
                        }
                        lastReceivedHostScene = payload;
                        pendingScene = scene;
                        pendingSceneReload = reload;
                        pendingSceneCustomLevelTransferId = customLevelTransferId;
                        pendingSceneCustomLevelHash = customLevelHash;
                    }
                }
            }
            else if (decodedPacket.Type == PacketType.Identity)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var identityPacket = IdentityPacket.Read(ref reader);
                var identity = identityPacket.Name + "\n" + identityPacket.Prefab;
                lock (statusLock)
                {
                    if (receiveSocket != socket) return;
                    var name = NormalizePlayerName(identityPacket.Name);
                    var peer = TouchPeerLocked(senderId, name);
                    if (peer != null)
                    {
                        peer.CharacterPrefab = identityPacket.Prefab;
                        if (!isHost && senderId != hostPeerId) peer.ObservedSession = sessionSequence;
                    }
                    identities.Enqueue(new PeerIdentity { PeerId = senderId, Identity = identity });
                    while (identities.Count > MaxPendingIdentities) identities.Dequeue();
                }
            }
            else if (decodedPacket.Type == PacketType.PlayerSnapshot)
            {
                if (decodedPacket.Payload.Count < sizeof(int)) continue;
                var reader = new PacketReader(decodedPacket.Payload);
                var snapshot = PlayerSnapshotPacket.Read(ref reader);
                var sequence = snapshot.Sequence;
                lock (statusLock)
                {
                    TouchPeerLocked(senderId, null);
                    if (receivedSnapshotSequences.TryGetValue(senderId, out var previous) && sequence <= previous)
                        continue;
                    
                    if (previous > 0 && sequence > previous + 1)
                        Interlocked.Add(ref lostSnapshotPackets, sequence - previous - 1);
                    else if (previous == 0 && sequence > 1)
                        Interlocked.Add(ref lostSnapshotPackets, sequence - 1);
                    receivedSnapshotSequences[senderId] = sequence;
                    Interlocked.Increment(ref receivedSnapshotPackets);
                    snapshots[senderId] = snapshot;
                }
            }
            else if (decodedPacket.Type == PacketType.PlayerState)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var state = PlayerStatePacket.Read(ref reader);
                lock (statusLock)
                {
                    TouchPeerLocked(senderId, null);
                    playerStates[senderId] = state;
                }
            }
            else if (decodedPacket.Type == PacketType.PlayerSpecialLines)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var lines = PlayerSpecialLinesPacket.Read(ref reader);
                lock (statusLock)
                {
                    TouchPeerLocked(senderId, null);
                    playerSpecialLines[senderId] = lines;
                }
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldSnapshot && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var snapshot = WorldSnapshotPacket.Read(ref reader);
                    if (!IsSnapshotEpochCurrent(snapshot.SceneEpoch)) continue;
                    if (reader.Remaining != 0) throw new InvalidDataException("Trailing world snapshot data.");
                    EnqueueLatestPayload(worldSnapshots, senderId, decodedPacket.Payload.ToArray());
                }
                catch (Exception exception) when (exception is IOException || exception is InvalidDataException)
                { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldEnvironment && senderId == hostPeerId)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                EnqueueLatestWorldEnvironment(senderId, WorldEnvironmentPacket.Read(ref reader));
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldInfoScreenText && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueInfoScreenChanges(WorldInfoScreenTextPacket.Read(ref reader));
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException)
                { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.DoorState && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var doorPacket = DoorStatePacket.Read(ref reader);
                    if ((isHost && doorPacket.OpCode == DoorStateOpCode.RequestSnapshot) || (!isHost && doorPacket.OpCode == DoorStateOpCode.States))
                        EnqueueEvent(doorStates, senderId, doorPacket);
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldFire && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueEvent(worldFires, senderId, WorldFirePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldExplosion && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueEvent(worldExplosions, senderId, WorldExplosionPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.WorldInput)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueLatestWorldInput(senderId, WorldInputPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.WorldDamage)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueWorldDamage(senderId, WorldDamagePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.NpcSnapshot && senderId == hostPeerId)
            {
                if (decodedPacket.Payload.Count < 12) continue;
                var reader = new PacketReader(decodedPacket.Payload);
                ReceiveNpcChunk(senderId, NpcSnapshotPacket.Read(ref reader));
            }
            else if (!isHost && decodedPacket.Type == PacketType.NpcSpeech && senderId == hostPeerId)
            {
                try { var reader = new PacketReader(decodedPacket.Payload); EnqueueEvent(npcSpeech, senderId, NpcSpeechPacket.Read(ref reader)); }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.NpcDamage)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueNpcDamage(senderId, NpcDamagePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.WorldInteraction)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var interaction = WorldInteractionPacket.Read(ref reader);
                    if (interaction.InteractionType is InteractionType.LogicInteractionUse or InteractionType.WeaponPickupRequest
                        || interaction.InteractionType == InteractionType.WeaponPickup && interaction.PickupRequestId > 0)
                    {
                        lock (statusLock)
                        {
                            if (receiveSocket != socket || interaction.SceneEpoch != hostSceneEpoch
                                || !peers.TryGet(senderId, out var peer) || PeerHelloSequence(senderId) != sessionSequence)
                                continue;
                            var now = System.Diagnostics.Stopwatch.GetTimestamp();
                            if (interaction.InteractionType != InteractionType.WeaponPickup)
                            {
                                ref var next = ref (interaction.InteractionType == InteractionType.WeaponPickupRequest
                                    ? ref peer.NextWeaponPickupRequest : ref peer.NextLogicInteraction);
                                if (now < next) continue;
                                next = now + System.Diagnostics.Stopwatch.Frequency / 10;
                            }
                            EnqueueWorldInteraction(senderId, interaction);
                        }
                    }
                    else EnqueueWorldInteraction(senderId, interaction);
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.PlayerDamage && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueuePlayerDamage(senderId, PlayerDamagePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.DuneEat)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueEvent(duneEats, senderId, DuneEatPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.PvpDamage)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueuePvpDamage(senderId, PlayerDamagePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.Settings && senderId == hostPeerId)
            {
                if (decodedPacket.Payload.Count < 11) continue;
                SettingsPacket settings;
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    settings = SettingsPacket.Read(ref reader);
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); continue; }
                ApplyReceivedSettings(receiveSocket, settings);
            }
            else if (decodedPacket.Type == PacketType.PropHunt)
            {
                if (decodedPacket.Payload.Count > 16384 || decodedPacket.Payload.Count < 18) continue;
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var state = PropHuntPacket.Read(ref reader);
                    var peer = GetPeer(senderId);
                    GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
                    {
                        if (peer != null && ReferenceEquals(peer, GetPeer(senderId))) PropHuntSystem.Receive(senderId, state);
                    });
                }
                catch (InvalidDataException exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Team)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var team = TeamPacket.Read(ref reader);
                    var peer = GetPeer(senderId);
                    GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
                    {
                        if (peer != null && ReferenceEquals(peer, GetPeer(senderId))) TeamSystem.Receive(senderId, team);
                    });
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.AmmoShare)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var share = AmmoSharePacket.Read(ref reader);
                    var peer = GetPeer(senderId);
                    var localSession = LocalSessionSequence;
                    GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
                    {
                        if (localSession == LocalSessionSequence && peer != null && ReferenceEquals(peer, GetPeer(senderId)))
                            AmmoShareMenu.Receive(senderId, peer, share);
                    });
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.TeamScores)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var scores = TeamScoresPacket.Read(ref reader);
                    var peer = GetPeer(senderId);
                    GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
                    {
                        if (peer != null && ReferenceEquals(peer, GetPeer(senderId))) ScoreboardSystem.ReceiveTeamScores(senderId, scores);
                    });
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Observer)
            {
                if (!AllowObserver) continue;
                if (isHost && senderId != localPeerId) Send(new ObserverEventPacket());
                ObserverSystem.QueueActivation();
            }
            else if (!isHost && decodedPacket.Type == PacketType.ObserverKill && senderId == hostPeerId)
            {
                ObserverSystem.QueueDeath();
            }
            else if (!isHost && decodedPacket.Type == PacketType.KillScreenEffect && senderId == hostPeerId)
            {
                GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
                {
                    GunGameRule.RecordKill();
                    NetworkAvatarManager.PlayKillScreenEffect();
                });
            }
            else if (!isHost && decodedPacket.Type == PacketType.ObserverState && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    ObserverSystem.QueueState(ObserverStatePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.ShotVisual)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueShotVisual(senderId, ShotVisualPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.ReloadEffect)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueReloadEffect(senderId, ReloadEffectPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.PlayerSound)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var sound = PlayerSoundPacket.Read(ref reader);
                    if (sound.SoundId == 0 || (float.IsNaN(sound.PositionX) || float.IsInfinity(sound.PositionX)) || (float.IsNaN(sound.PositionY) || float.IsInfinity(sound.PositionY))) continue;
                    EnqueuePlayerSound(senderId, sound);
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.ProjectileImpact)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueProjectileImpact(senderId, ProjectileImpactPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.VelvetWeb)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueVelvetWeb(senderId, VelvetWebPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.PlayerTeleport && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueuePlayerTeleport(senderId, PlayerTeleportPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.AdvancedPlayerAction && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var action = AdvancedPlayerActionPacket.Read(ref reader);
                    if (action.IsResult ? isHost && action.TargetSession == sessionSequence
                        : !isHost && action.TargetSession == LocalSessionSequence)
                        EnqueueEvent(advancedPlayerActions, senderId, action);
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.ControlledHit && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var hit = ControlledHitPacket.Read(ref reader);
                    if (hit.Epoch != CurrentSceneEpoch || (isHost ? hit.HitId != 0 :
                        hit.Target != localPeerId || hit.TargetSession != LocalSessionSequence))
                        continue;
                    EnqueueEvent(controlledHits, senderId, hit);
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.AutoRespawn && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var respawn = AutoRespawnPacket.Read(ref reader);
                    if (respawn.Epoch != CurrentSceneEpoch || (isHost
                        ? respawn.Decision != AutoRespawnDecision.Request || respawn.Session != sessionSequence
                        : respawn.Decision == AutoRespawnDecision.Request || respawn.Session != LocalSessionSequence))
                        continue;
                    EnqueueEvent(autoRespawns, senderId, respawn);
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.ControlledDeath && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var death = ControlledDeathPacket.Read(ref reader);
                    if (death.Epoch != CurrentSceneEpoch || (isHost
                        ? death.Decision != ControlledDeathDecision.Request || death.Session != sessionSequence
                        : death.Decision == ControlledDeathDecision.Request || death.Session != LocalSessionSequence))
                        continue;
                    EnqueueEvent(controlledDeaths, senderId, death);
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.AdvancedInput)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var input = AdvancedInputPacket.Read(ref reader);
                    lock (statusLock)
                    {
                        if (receiveSocket != socket || !isHost || input.Epoch != hostSceneEpoch || input.Session != sessionSequence
                            || !peers.TryGet(senderId, out var peer) || PeerHelloSequence(senderId) != sessionSequence) continue;
                        var now = System.Diagnostics.Stopwatch.GetTimestamp();
                        var elapsed = (now - peer.AdvancedInputUpdated) / (double)System.Diagnostics.Stopwatch.Frequency;
                        peer.AdvancedInputBudget = Math.Min(32, peer.AdvancedInputBudget + elapsed * 96);
                        peer.AdvancedInputUpdated = now;
                        if (peer.AdvancedInputBudget < 1) continue;
                        peer.AdvancedInputBudget--;
                        EnqueueEvent(advancedInputs, senderId, input);
                    }
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.AdvancedHud && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var hud = AdvancedHudPacket.Read(ref reader);
                    lock (statusLock)
                    {
                        if (receiveSocket != socket) continue;
                        if (isHost)
                        {
                            if (!hud.IsRequest || hud.Epoch != hostSceneEpoch || hud.Session != sessionSequence
                                || !peers.TryGet(senderId, out var peer) || PeerHelloSequence(senderId) != sessionSequence) continue;
                            var now = System.Diagnostics.Stopwatch.GetTimestamp();
                            if (now < peer.NextHudRequest && peer.HudRequestEpoch == hud.Epoch) continue;
                            peer.NextHudRequest = now + System.Diagnostics.Stopwatch.Frequency;
                            peer.HudRequestEpoch = hud.Epoch;
                        }
                        else if (senderId != hostPeerId || hud.IsRequest || hud.Session != LocalSessionSequence) continue;
                        EnqueueEvent(advancedHudStates, senderId, hud);
                    }
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.AdvancedPresentation && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var state = AdvancedPresentationPacket.Read(ref reader);
                    lock (statusLock)
                    {
                        if (receiveSocket != socket) continue;
                        if (isHost)
                        {
                            if (state.Kind != AdvancedPresentationKind.Ready || state.Epoch != hostSceneEpoch || state.Session != sessionSequence
                                || !peers.TryGet(senderId, out var peer) || PeerHelloSequence(senderId) != sessionSequence) continue;
                            var now = System.Diagnostics.Stopwatch.GetTimestamp();
                            if (now < peer.NextPresentationRequest && peer.PresentationRequestEpoch == state.Epoch) continue;
                            peer.NextPresentationRequest = now + System.Diagnostics.Stopwatch.Frequency;
                            peer.PresentationRequestEpoch = state.Epoch;
                        }
                        else if (senderId != hostPeerId || state.Kind == AdvancedPresentationKind.Ready || state.Session != LocalSessionSequence) continue;
                        EnqueueEvent(advancedPresentationStates, senderId, state);
                    }
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.VehicleEject && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueVehicleEject(senderId, VehicleEjectPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.VehicleImpact && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueVehicleImpact(senderId, VehicleImpactPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.HalfControl && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var effect = HalfControlPacket.Read(ref reader);
                    if (!float.IsNaN(effect.Duration) && !float.IsInfinity(effect.Duration))
                        EnqueueEvent(halfControlEvents, senderId, effect);
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.MissionFinished && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueMissionFinished(senderId, MissionFinishedPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.PlayerPerformance && (isHost || senderId == hostPeerId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueuePlayerPerformance(senderId, PlayerPerformancePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.PlayerKill)
            {
                try { var reader = new PacketReader(decodedPacket.Payload); EnqueuePlayerKill(senderId, PlayerKillPacket.Read(ref reader)); }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.PlayerCarry && (isHost || senderId == hostPeerId))
            {
                try { var reader = new PacketReader(decodedPacket.Payload); EnqueuePlayerCarry(senderId, PlayerCarryPacket.Read(ref reader)); }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.HostFps && senderId == hostPeerId)
            {
                try { var reader = new PacketReader(decodedPacket.Payload); EnqueueHostFps(senderId, HostFpsPacket.Read(ref reader)); }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.WorldInteraction && senderId == hostPeerId)
            {
                try { var reader = new PacketReader(decodedPacket.Payload); EnqueueWorldInteraction(senderId, WorldInteractionPacket.Read(ref reader)); }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (!isHost && decodedPacket.Type == PacketType.HostPing && senderId == hostPeerId)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    var hostPing = HostPingPacket.Read(ref reader);
                    ApplyHostPing(hostPing);
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.TeleportRequest)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueTeleportRequest(senderId, TeleportRequestPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.PlayerGrab)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueuePlayerGrab(senderId, PlayerGrabPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.NpcImpulse)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueEvent(npcImpulses, senderId, NpcImpulsePacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (isHost && decodedPacket.Type == PacketType.NpcGrab)
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    EnqueueNpcGrab(senderId, NpcGrabPacket.Read(ref reader));
                }
                catch (System.Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Chat && decodedPacket.Payload.Count > sizeof(int) + 1)
            {
                var reader = new PacketReader(decodedPacket.Payload);
                var chat = ChatPacket.Read(ref reader);
                var chatKey = ((long)senderId << 32) | (uint)chat.MessageId;
                var system = chat.IsSystem && senderId == hostPeerId;
                var text = chat.Text.Trim();
                var limit = system ? 4096 : 256;
                if (text.Length > limit) text = text.Substring(0, limit);
                lock (statusLock)
                {
                    if (!string.IsNullOrEmpty(text) && receivedChatIds.Add(chatKey))
                    {
                        var connection = TouchPeerLocked(senderId, null);
                        if (connection != null)
                            chatMessages.Enqueue(new ChatMessage { PeerId = senderId, Connection = connection, Message = text, System = system });
                        receivedChatOrder.Enqueue(chatKey);
                        while (receivedChatOrder.Count > 128)
                            receivedChatIds.Remove(receivedChatOrder.Dequeue());
                    }
                }
            }
            else if (decodedPacket.Type == PacketType.Headlamp &&
                     (decodedPacket.Payload.Count == HeadlampPacket.PayloadSize ||
                      decodedPacket.Payload.Count == HeadlampPacket.PayloadSize + sizeof(int)))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    ReceiveHeadlamp(receiveSocket, senderId, sessionSequence, HeadlampPacket.Read(ref reader));
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Graffiti &&
                     decodedPacket.Payload.Count >= GraffitiPacket.MetadataBytes + GraffitiSystem.MinImageBytes &&
                     decodedPacket.Payload.Count <= GraffitiSystem.MaxPacketPayloadBytes &&
                     GraffitiSystem.TryBeginReceive(senderId))
            {
                try
                {
                    var reader = new PacketReader(decodedPacket.Payload);
                    GraffitiSystem.Receive(senderId, GraffitiPacket.Read(ref reader));
                }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Ping && decodedPacket.Payload.Count == sizeof(long))
            {
                try { Send(new PongPacket(new PacketReader(decodedPacket.Payload).ReadInt64()), senderId); }
                catch (Exception exception) { LogPacketDrop(decodedPacket.Type, senderId, decodedPacket.Payload.Count, exception); }
            }
            else if (decodedPacket.Type == PacketType.Pong && decodedPacket.Payload.Count == sizeof(long))
            {
                var sent = new PacketReader(decodedPacket.Payload).ReadInt64();
                var now = DateTime.UtcNow.Ticks;
                var ping = -1;
                lock (statusLock)
                {
                    if (sent == pendingPingTicks && now >= sent && now - sent <= TimeSpan.TicksPerSecond * 30)
                    {
                        var sample = (int)Math.Min(9999, (now - sent) / TimeSpan.TicksPerMillisecond);
                        PeerState peer;
                        if (peers.TryGet(senderId, out peer))
                        {
                            peer.PingMs = peer.PingMs < 0 ? sample : (peer.PingMs * 3 + sample) / 4;
                            ping = peer.PingMs;
                        }
                    }
                }
                if (isHost && ping >= 0)
                    Send(new HostPingPacket(senderId, (ushort)ping));
            }
            lock (statusLock)
            {
                if (receiveSocket != socket) return;
                TouchPeerLocked(senderId, null);
            }
            }
            catch (Exception exception) when (exception is InvalidDataException || exception is EndOfStreamException ||
                exception is ArgumentException || exception is FormatException || exception is OverflowException ||
                exception is IndexOutOfRangeException)
            {
                LogPacketDrop(decodedPacket.Type, senderId, packet.Count, exception);
            }
            }
        }
        catch (ObjectDisposedException) { }
        catch (IOException) { DropRelay(receiveSocket, !isHost, "Relay connection closed."); }
        catch (SocketException) { DropRelay(receiveSocket, !isHost, "UDP relay connection closed."); }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            if (receiveSocket != socket) return;
            GunsawMultiplayerPlugin.LogInfo("UDP receiver stopped after an unexpected error: " + exception.GetType().Name + ": " + exception.Message);
            DropRelay(receiveSocket, !isHost, "Network protocol error; see multiplayer log.");
        }
    }

    private static bool IsEditorPacket(PacketType type) => type is PacketType.EditorCursor or PacketType.EditorSnapshotRequest or
        PacketType.EditorSnapshot or PacketType.EditorEdit or PacketType.EditorCommit or PacketType.EditorChecksum or
        PacketType.EditorClose or PacketType.EditorCloseReady;

    private static bool CanReceiveEditorPacket(ushort peer, PacketType type, out PeerState peerState)
    {
        lock (statusLock)
        {
            if (!peers.TryGet(peer, out peerState) || peer == localPeerId)
                return false;

            if (isHost)
                return type is PacketType.EditorCursor or PacketType.EditorSnapshotRequest or PacketType.EditorEdit or PacketType.EditorCloseReady;

            return peer == hostPeerId && (type is PacketType.EditorCursor or PacketType.EditorSnapshot or PacketType.EditorCommit or PacketType.EditorChecksum or PacketType.EditorClose);
        }
    }

    private static void ReceiveEditorPacket(ushort peer, PayloadPacket payload)
    {
        if (!CanReceiveEditorPacket(peer, payload.Type, out var peerState))
            return;

        try
        {
            var reader = new PacketReader(payload.Payload);
            IGamePacket packet = payload.Type switch
            {
                PacketType.EditorCursor => EditorCursorPacket.Read(ref reader),
                PacketType.EditorSnapshotRequest => EditorSnapshotRequestPacket.Read(ref reader),
                PacketType.EditorSnapshot => EditorSnapshotPacket.Read(ref reader),
                PacketType.EditorEdit => EditorEditPacket.Read(ref reader),
                PacketType.EditorCommit => EditorCommitPacket.Read(ref reader),
                PacketType.EditorChecksum => EditorChecksumPacket.Read(ref reader),
                PacketType.EditorClose => EditorClosePacket.Read(ref reader),
                PacketType.EditorCloseReady => EditorCloseReadyPacket.Read(ref reader),
                _ => throw new InvalidDataException("Unexpected editor packet.")
            };

            if (reader.Remaining != 0)
                throw new InvalidDataException("Trailing editor packet data.");

            LevelEditorReplication.Enqueue(peer, peerState, packet, payload.Payload.Count);
        }
        catch (Exception exception)
        {
            GunsawMultiplayerPlugin.LogInfo("Rejected editor packet: " + exception.Message);
        }
    }

    private static void SetStatus(string value)
    {
        lock (statusLock) status = value;
    }

    private static void LogPacketDrop(PacketType type, ushort senderId, int payloadLength, Exception e)
    {
        GunsawMultiplayerPlugin.LogInfo("Dropped " + type + " packet from peer " + senderId + " (" + payloadLength + " bytes): " + e.GetType().Name + ": " + e.Message);
    }

    private static void ResetPing()
    {
        lock (statusLock)
        {
            nextPingTicks = 0;
            pendingPingTicks = 0;
            foreach (var peer in peers.All) peer.PingMs = -1;
        }
    }

    private static void ApplyHostPing(HostPingPacket packet)
    {
        if (packet.PeerId == 0 || packet.PeerId == localPeerId) return;
        lock (statusLock)
        {
            if (peers.TryGet(packet.PeerId, out var peer))
            {
                peer.LastPacketTicks = DateTime.UtcNow.Ticks;
                peer.PingMs = packet.PingMs;
            }
        }
    }

    private static void ResetNetworkStats(int initialReliableSequence = 0)
    {
        PacketSequences.Reset();
        Interlocked.Exchange(ref transportMessageSequence, 0);
        Volatile.Write(ref localHelloSequence, initialReliableSequence);
        reliableChannel.Reset(initialReliableSequence);
        Interlocked.Exchange(ref receivedSnapshotPackets, 0);
        Interlocked.Exchange(ref lostSnapshotPackets, 0);
        Interlocked.Exchange(ref receivedBytes, 0);
        Interlocked.Exchange(ref sentBytes, 0);
        Interlocked.Exchange(ref receivedPackets, 0);
        Interlocked.Exchange(ref sentPackets, 0);
        Interlocked.Exchange(ref sentNpcBytes, 0);
        Interlocked.Exchange(ref sentWorldBytes, 0);
        Interlocked.Exchange(ref sentAvatarBytes, 0);
        Interlocked.Exchange(ref sentOtherBytes, 0);
        lock (networkStatsLock)
        {
            statsSampleTicks = 0;
            sampledReceivedBytes = 0;
            sampledSentBytes = 0;
            sampledSentNpcBytes = 0;
            sampledSentWorldBytes = 0;
            sampledSentAvatarBytes = 0;
            sampledSentOtherBytes = 0;
            receivedBytesPerSecond = 0;
            sentBytesPerSecond = 0;
            sentNpcBytesPerSecond = 0;
            sentWorldBytesPerSecond = 0;
            sentAvatarBytesPerSecond = 0;
            sentOtherBytesPerSecond = 0;
        }
    }

    private static bool AcceptPeerPacket(ArraySegment<byte> packet, ushort senderId, int sessionSequence, bool viaRelay)
    {
        lock (statusLock)
        {
            if (senderId == 0 || senderId == localPeerId || (sessionSequence == 0) != (senderId == hostPeerId) ||
                blockedPeers.Contains(senderId)) return false;

            var known = peerHelloSequences.TryGetValue(senderId, out var previousSequence);
            var active = peers.Contains(senderId);
            var current = !known || active && previousSequence == sessionSequence;
            if (!isHost)
            {
                if (known) return previousSequence == sessionSequence && IsPeerPresentOrTimedOut(senderId);
                return !peers.TryGet(senderId, out var peer) || peer.ObservedSession is not int observed || observed == sessionSequence;
            }

            if (packet.Count < ReliablePacket.HeaderSize + PacketHeader.Size ||
                !PacketHeader.TryRead(packet.Array, packet.Offset, out var envelope) || envelope.Type != PacketType.Reliable || envelope.Compressed ||
                !PacketHeader.TryRead(packet.Array, packet.Offset + ReliablePacket.HeaderSize, out var hello) || hello.Type != PacketType.Hello || hello.Compressed)
                return current;

            var sequence = BitConverter.ToInt32(packet.Array, packet.Offset + PacketHeader.Size);
            if (sequence != sessionSequence) return false;
            if (known)
            {
                if (sequence == previousSequence) return active;
                if (!viaRelay || !RememberPeerHello(senderId, sequence)) return false;
                if (active)
                {
                    Send(DisconnectPacket.PeerLeft(senderId, previousSequence));
                    DropPeer(senderId, false, PlayerName(senderId) + " left the lobby.", false);
                    if (connectionMode != ConnectionMode.Relay) SendControlToRelay(UdpP2PEnable);
                }
                return true;
            }
            return RememberPeerHello(senderId, sequence);
        }
    }

    internal static bool TryGetPeerSession(ushort peerId, out PeerState connection, out int sessionSequence)
    {
        lock (statusLock)
        {
            sessionSequence = 0;
            return peers.TryGet(peerId, out connection) &&
                (peerId == hostPeerId || peerHelloSequences.TryGetValue(peerId, out sessionSequence));
        }
    }

    private static bool IsPeerPresentOrTimedOut(ushort peerId) => peers.Contains(peerId) || timedOutPeers.Contains(peerId);

    internal static bool CanReceivePeerState(ushort peerId, int sessionSequence) =>
        TryGetPeerSession(peerId, out _, out var current) && current == sessionSequence;

    private static void ReceiveHeadlamp(UdpClient receiveSocket, ushort senderId, int senderSession, HeadlampPacket packet)
    {
        if (packet.OwnerId == 0) return;
        if (packet.OwnerId == senderId)
        {
            if (packet.OwnerSession != 0) return;
            packet = new HeadlampPacket(packet.OwnerId, packet.Enabled, packet.Sequence, senderSession);
        }
        else if (isHost || senderId != hostPeerId || packet.OwnerSession == 0) return;

        lock (statusLock)
        {
            if (socket != receiveSocket || !relayConnected || packet.OwnerId == localPeerId) return;
            if (CanReceivePeerState(packet.OwnerId, packet.OwnerSession))
            {
                BlackoutRule.EnqueueHeadlamp(packet);
                return;
            }
            if (isHost) return;
            var key = (packet.OwnerId, packet.OwnerSession);
            if (pendingHeadlamps.TryGetValue(key, out var pending))
            {
                if (pending.Sequence >= packet.Sequence) return;
            }
            else
            {
                var hello = ((long)packet.OwnerId << 32) | (uint)packet.OwnerSession;
                if (knownHellos.Contains(hello) &&
                    (!timedOutPeers.Contains(packet.OwnerId) || PeerHelloSequence(packet.OwnerId) != packet.OwnerSession))
                    return;
                if (pendingHeadlamps.Count >= 128) pendingHeadlamps.Remove(pendingHeadlamps.Keys.First());
            }
            pendingHeadlamps[key] = packet;
        }
    }

    private static void ReleasePendingHeadlamp(ushort peerId, int sessionSequence)
    {
        var key = (peerId, sessionSequence);
        if (pendingHeadlamps.TryGetValue(key, out var packet))
        {
            pendingHeadlamps.Remove(key);
            BlackoutRule.EnqueueHeadlamp(packet);
        }
    }

    private static int PeerHelloSequence(ushort peerId)
    {
        lock (statusLock) return peerHelloSequences.TryGetValue(peerId, out var sequence) ? sequence : 0;
    }

    private static bool RememberHelloSequence(ushort peerId, int sequence)
    {
        var key = ((long)peerId << 32) | (uint)sequence;
        if (!knownHellos.Add(key)) return false;
        knownHelloOrder.Enqueue(key);
        if (knownHelloOrder.Count > 512) knownHellos.Remove(knownHelloOrder.Dequeue());
        return true;
    }

    private static bool RememberPeerHello(ushort peerId, int sequence)
    {
        if (!RememberHelloSequence(peerId, sequence)) return false;
        if (peerHelloSequences.ContainsKey(peerId)) reusedPeers.Add(peerId);
        peerHelloSequences[peerId] = sequence;
        return true;
    }

    private static void DropPeer(ushort peerId, bool hostLeft, string message, bool removeFromDirectory = true, long? timedOutAt = null)
    {
        string departedName = "";
        var announceDeparture = false;
        UdpClient? closingSocket = null;
        lock (statusLock)
        {
            var localTimeout = timedOutAt.HasValue && !isHost && !hostLeft;
            if (timedOutAt.HasValue)
            {
                if (!peers.TryGet(peerId, out var peer) || peer.LastPacketTicks >= timedOutAt.Value) return;
                if (isHost && peerId != localPeerId) Send(DisconnectPacket.PeerLeft(peerId, PeerHelloSequence(peerId)));
            }
            var wasTimedOut = !localTimeout && timedOutPeers.Remove(peerId);
            if (localTimeout)
            {
                timedOutPeers.Add(peerId);
                if (addonPeers.TryGetValue(peerId, out var addonPeer)) addonPeer.ManifestSent = false;
            }
            else
            {
                if (wasTimedOut || peers.Contains(peerId)) p2pPeers.Remove(peerId);
                addonPeers.Remove(peerId);
            }
            for (var index = playerCarries.Count; index > 0; index--)
            {
                var carry = playerCarries.Dequeue();
                var packet = carry.Packet.Packet;
                if (packet.CarrierId != peerId && packet.TargetId != peerId)
                    playerCarries.Enqueue(carry);
            }
            departedName = PlayerName(peerId);
            if (!peers.TryGet(peerId, out var departedPeer))
            {
                if (wasTimedOut) QueuePeerCleanup(peerId, null, false);
                return;
            }
            peers.Remove(peerId);
            peerListRevision++;
            snapshots.Remove(peerId);
            playerStates.Remove(peerId);
            playerSpecialLines.Remove(peerId);
            receivedSnapshotSequences.Remove(peerId);
            for (var index = identities.Count; index > 0; index--)
            {
                var identity = identities.Dequeue();
                if (identity.PeerId != peerId) identities.Enqueue(identity);
            }
            for (var index = receivedChatOrder.Count; index > 0; index--)
            {
                var key = receivedChatOrder.Dequeue();
                if ((ushort)(key >> 32) == peerId) receivedChatIds.Remove(key);
                else receivedChatOrder.Enqueue(key);
            }
            if (isHost && !hostLeft)
            {
                if (removeFromDirectory)
                {
                    blockedPeers.Add(peerId);
                    disconnectedPeers.Enqueue(peerId);
                }
                announceDeparture = true;
            }
            status = message;
            if (hostLeft)
            {
                closingSocket = socket;
                peers.Clear();
                ClearPeerQueuesLocked();
                hostDisconnectPending = true;
                PvpEnabled = false;
                CanGrabPlayers = false;
                GrabOnlyUnconscious = false;
                AllowRespawn = false;
                RespawnTimeSeconds = 0;
                NumberOfLives = 0;
                RespawnAtStart = false;
            }
            else
            {
                customLevelSender.RemovePeer(peerId);
                reliableChannel.RemovePeer(peerId);
                fragmentReassembler.RemovePeer(peerId);
                editorFragmentReassembler.RemovePeer(peerId);
                sendQueue.RemovePeer(peerId);
                QueuePeerCleanup(peerId, departedPeer, localTimeout);
            }
            nextPingTicks = 0;
            pendingPingTicks = 0;
        }
        if (closingSocket != null) CloseSocket(closingSocket);
        if (announceDeparture) BroadcastSystemChat(departedName + " left the game.", true);
    }

    private static void QueuePeerCleanup(ushort peerId, PeerState? departedPeer, bool localTimeout)
    {
        var currentSocket = socket;
        GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
        {
            if (socket != currentSocket) return;
            if (!localTimeout) TeamSystem.ForgetPeer(peerId);
            if (departedPeer == null) return;
            ScoreboardSystem.ForgetPeer(peerId);
            PropHuntSystem.ForgetPeer(peerId);
            LevelEditorReplication.ForgetPeer(peerId, departedPeer);
        });
    }

    public static void BroadcastSystemChat(string message, bool yellow = false, bool richText = false)
    {
        foreach (var text in richText ? FormatColorSystemChat(message) : FormatSystemChat(message))
        {
            var formatted = yellow ? "<color=#D4AF37>" + text + "</color>" : text;
            GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() => MultiplayerHud.AddSystemMessage(formatted));
            if (IsInLobby && ChatService.TryCreate(formatted, true, out var packet)) Send(packet);
        }
    }

    internal static IEnumerable<string> FormatColorSystemChat(string message)
    {
        var colors = new List<string>();
        var chunk = new StringBuilder();
        var color = string.Empty;
        var hasText = false;
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                     message, @"<color=(?:#[0-9a-f]{3,8}|[a-z]{1,20})>|</color>|[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S]",
                     System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            var token = match.Value;
            if (token.StartsWith("<color=", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(token, "</color>", StringComparison.OrdinalIgnoreCase))
            {
                if (token[1] != '/') colors.Add(token);
                else if (colors.Count > 0) colors.RemoveAt(colors.Count - 1);
                var nextColor = colors.Count > 0 ? colors[colors.Count - 1] : string.Empty;
                if (nextColor == color) continue;
                var transition = (color.Length > 0 ? "</color>" : string.Empty) + nextColor;
                if (hasText && chunk.Length + transition.Length + (nextColor.Length > 0 ? 8 : 0) > 230)
                {
                    yield return chunk + (color.Length > 0 ? "</color>" : string.Empty);
                    chunk.Clear();
                    hasText = false;
                }
                if (hasText) chunk.Append(transition);
                else
                {
                    chunk.Clear();
                    chunk.Append(nextColor);
                }
                color = nextColor;
                continue;
            }

            var escaped = EscapeRichText(token);
            if (chunk.Length + escaped.Length + (color.Length > 0 ? 8 : 0) > 230)
            {
                yield return chunk + (color.Length > 0 ? "</color>" : string.Empty);
                chunk.Clear();
                chunk.Append(color);
                hasText = false;
            }
            chunk.Append(escaped);
            hasText = true;
        }

        if (hasText)
            yield return chunk + (color.Length > 0 ? "</color>" : string.Empty);
    }

    internal static IEnumerable<string> FormatSystemChat(string message)
    {
        var chunk = new StringBuilder();
        foreach (var character in message)
        {
            var escaped = EscapeRichText(character.ToString());
            if (chunk.Length + escaped.Length > 230 && !char.IsLowSurrogate(character))
            {
                yield return chunk.ToString();
                chunk.Clear();
            }
            chunk.Append(escaped);
        }
        
        if (chunk.Length > 0)
            yield return chunk.ToString();
    }

    private static void SendPeerNames(ushort targetPeerId)
    {
        Send(new PeerNamePacket(localPeerId, localPlayerName), targetPeerId);
        foreach (var peerId in PeerIds()) Send(new PeerNamePacket(peerId, PlayerName(peerId), PeerHelloSequence(peerId)), targetPeerId);
    }

    private static string EscapeRichText(string value)
    {
        return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private static void DropRelay(UdpClient current, bool hostLeft, string message)
    {
        CloseSocket(current, () =>
        {
            peers.Clear();
            ClearPeerQueuesLocked();
            status = message;
            if (hostLeft)
            {
                hostDisconnectPending = true;
                PvpEnabled = false;
                CanGrabPlayers = false;
                GrabOnlyUnconscious = false;
                AllowRespawn = false;
                RespawnTimeSeconds = 0;
                NumberOfLives = 0;
                RespawnAtStart = false;
            }
            nextPingTicks = 0;
            pendingPingTicks = 0;
        });
    }

    private static void ClearPeerQueuesLocked()
    {
        pendingSceneCustomLevelHash = "";
        receivedCustomLevelTransferId = 0;
        receivedCustomLevelComplete = false;
        blockedPeers.Clear();
        timedOutPeers.Clear();
        pendingHeadlamps.Clear();
        BlackoutRule.ResetHeadlampState();
        peerHelloSequences.Clear();
        reusedPeers.Clear();
        knownHellos.Clear();
        knownHelloOrder.Clear();
        disconnectedPeers.Clear();
        identities.Clear();
        snapshots.Clear();
        playerStates.Clear();
        playerSpecialLines.Clear();
        receivedSnapshotSequences.Clear();
        worldSnapshots.Clear();
        worldEnvironments.Clear();
        infoScreenChanges.Clear();
        infoScreenEpoch = null;
        infoScreenCount = 0;
        doorStates.Clear();
        worldFires.Clear();
        worldExplosions.Clear();
        worldInputs.Clear();
        worldDamage.Clear();
        npcSnapshots.Clear();
        npcTransfers.Clear();
        npcDamage.Clear();
        duneEats.Clear();
        npcSpeech.Clear();
        worldInteractions.Clear();
        playerDamage.Clear();
        pvpDamage.Clear();
        shotVisuals.Clear();
        reloadEffects.Clear();
        playerSounds.Clear();
        projectileImpacts.Clear();
        velvetWebs.Clear();
        playerTeleports.Clear();
        advancedPlayerActions.Clear();
        controlledHits.Clear();
        autoRespawns.Clear();
        controlledDeaths.Clear();
        advancedInputs.Clear();
        advancedHudStates.Clear();
        advancedPresentationStates.Clear();
        vehicleEjects.Clear();
        vehicleImpacts.Clear();
        halfControlEvents.Clear();
        teleportRequests.Clear();
        playerGrabs.Clear();
        npcGrabs.Clear();
        npcImpulses.Clear();
        missionFinished.Clear();
        playerPerformance.Clear();
        playerKills.Clear();
        hostFpsPackets.Clear();
        chatMessages.Clear();
        customLevelSuggestions.Clear();
        receivedChatIds.Clear();
        receivedChatOrder.Clear();
    }

    private static void EnqueueWorldInteraction(ushort peerId, WorldInteractionPacket packet)
        => EnqueueEvent(worldInteractions, peerId, packet);

    private static void EnqueuePvpDamage(ushort peerId, PlayerDamagePacket packet)
        => EnqueueEvent(pvpDamage, peerId, packet);

    private static void EnqueueWorldDamage(ushort peerId, WorldDamagePacket packet)
        => EnqueueEvent(worldDamage, peerId, packet);

    private static void EnqueueLatestWorldInput(ushort peerId, WorldInputPacket packet)
    {
        lock (statusLock)
        {
            var connection = TouchPeerLocked(peerId, null);
            if (connection == null) return;
            var retained = new Queue<PeerPacket<WorldInputPacket>>(worldInputs.Count + 1);
            while (worldInputs.Count > 0)
            {
                var item = worldInputs.Dequeue();
                if (item.PeerId != peerId) retained.Enqueue(item);
            }
            while (retained.Count > 0) worldInputs.Enqueue(retained.Dequeue());
            worldInputs.Enqueue(new PeerPacket<WorldInputPacket> { PeerId = peerId, Connection = connection, Packet = packet });
        }
    }

    private static void EnqueuePlayerDamage(ushort peerId, PlayerDamagePacket packet)
        => EnqueueEvent(playerDamage, peerId, packet);

    private static void EnqueueShotVisual(ushort peerId, ShotVisualPacket packet)
        => EnqueueEvent(shotVisuals, peerId, packet);

    private static void EnqueueReloadEffect(ushort peerId, ReloadEffectPacket packet)
        => EnqueueEvent(reloadEffects, peerId, packet);

    private static void EnqueuePlayerSound(ushort peerId, PlayerSoundPacket packet)
        => EnqueueEvent(playerSounds, peerId, packet);

    private static void EnqueueNpcDamage(ushort peerId, NpcDamagePacket packet)
        => EnqueueEvent(npcDamage, peerId, packet);

    private static void EnqueueProjectileImpact(ushort peerId, ProjectileImpactPacket packet)
        => EnqueueEvent(projectileImpacts, peerId, packet);

    private static void EnqueueVelvetWeb(ushort peerId, VelvetWebPacket packet)
        => EnqueueEvent(velvetWebs, peerId, packet);

    private static void EnqueuePlayerTeleport(ushort peerId, PlayerTeleportPacket packet)
        => EnqueueEvent(playerTeleports, peerId, packet);

    private static void EnqueueVehicleEject(ushort peerId, VehicleEjectPacket packet)
        => EnqueueEvent(vehicleEjects, peerId, packet);

    private static void EnqueueVehicleImpact(ushort peerId, VehicleImpactPacket packet)
        => EnqueueEvent(vehicleImpacts, peerId, packet);

    private static void EnqueueTeleportRequest(ushort peerId, TeleportRequestPacket packet)
        => EnqueueEvent(teleportRequests, peerId, packet);

    private static void EnqueuePlayerGrab(ushort peerId, PlayerGrabPacket packet)
        => EnqueueEvent(playerGrabs, peerId, packet);

    private static void EnqueueMissionFinished(ushort peerId, MissionFinishedPacket packet)
        => EnqueueEvent(missionFinished, peerId, packet);

    private static void EnqueuePlayerPerformance(ushort peerId, PlayerPerformancePacket packet)
        => EnqueueEvent(playerPerformance, peerId, packet);

    private static void EnqueuePlayerKill(ushort peerId, PlayerKillPacket packet)
    {
        lock (statusLock)
        {
            peers.TryGet(packet.KillerId, out var killer);
            if (killer == null && packet.KillerId != localPeerId && (packet.KillerId != 0 || packet.KillerName == null)) return;
            EnqueueEvent(playerKills, peerId, (packet, killer));
        }
    }

    private static void EnqueuePlayerCarry(ushort peerId, PlayerCarryPacket packet)
    {
        lock (statusLock)
        {
            peers.TryGet(packet.CarrierId, out var carrier);
            peers.TryGet(packet.TargetId, out var target);
            var waitForCarrier = carrier == null && packet.CarrierId != localPeerId;
            var waitForTarget = target == null && packet.TargetId != localPeerId;
            if (packet.CarrierId == 0 || packet.TargetId == 0 || packet.CarrierId == packet.TargetId) return;
            if ((waitForCarrier || waitForTarget) &&
                (isHost || peerId != hostPeerId ||
                 waitForCarrier && IsConfirmedDeparture(packet.CarrierId) ||
                 waitForTarget && IsConfirmedDeparture(packet.TargetId))) return;
            var expiresAt = waitForCarrier || waitForTarget ? DateTime.UtcNow.Ticks + PeerTimeoutTicks : 0;
            EnqueueEvent(playerCarries, peerId, (packet, carrier, target, expiresAt));
        }
    }

    private static bool IsConfirmedDeparture(ushort peerId) =>
        peerHelloSequences.ContainsKey(peerId) && !IsPeerPresentOrTimedOut(peerId);

    private static void EnqueueHostFps(ushort peerId, HostFpsPacket packet)
        => EnqueueEvent(hostFpsPackets, peerId, packet);

    private static void EnqueueNpcGrab(ushort peerId, NpcGrabPacket packet)
        => EnqueueEvent(npcGrabs, peerId, packet);

    private static void EnqueueCustomLevelSuggestion(ushort peerId, CustomLevelSuggestionPacket packet)
        => EnqueueEvent(customLevelSuggestions, peerId, packet);

    private static void EnqueueEvent<TPacket>(Queue<PeerPacket<TPacket>> queue, ushort peerId, TPacket packet)
    {
        lock (statusLock)
        {
            var connection = TouchPeerLocked(peerId, null);
            if (connection == null) return;
            while (queue.Count >= MaxPendingEventPackets) queue.Dequeue();
            queue.Enqueue(new PeerPacket<TPacket> { PeerId = peerId, Connection = connection, Packet = packet });
        }
    }

    private static void EnqueueLatestPayload(Queue<PeerPacket<byte[]>> queue, ushort peerId, byte[] data)
    {
        lock (statusLock)
        {
            var connection = TouchPeerLocked(peerId, null);
            if (connection == null) return;
            if (ReferenceEquals(queue, worldSnapshots))
            {
                try
                {
                    foreach (var pending in queue)
                    {
                        if (!ReferenceEquals(pending.Connection, connection)) continue;
                        var merged = WorldSnapshotPacket.Merge(new ArraySegment<byte>(pending.Packet), new ArraySegment<byte>(data));
                        var writer = new PacketWriter(128);
                        merged.Write(ref writer);
                        data = writer.ToArray();
                    }
                }
                catch (Exception exception) when (exception is IOException || exception is InvalidDataException)
                {
                    LogPacketDrop(PacketType.WorldSnapshot, peerId, data.Length, exception);
                    return;
                }
            }
            if (queue.Count > 0)
            {
                var retained = new Queue<PeerPacket<byte[]>>(queue.Count + 1);
                while (queue.Count > 0)
                {
                    var item = queue.Dequeue();
                    if (item.PeerId != peerId) retained.Enqueue(item);
                }
                while (retained.Count > 0) queue.Enqueue(retained.Dequeue());
            }
            queue.Enqueue(new PeerPacket<byte[]> { PeerId = peerId, Connection = connection, Packet = data });
        }
    }

    private static void EnqueueLatestWorldEnvironment(ushort peerId, WorldEnvironmentPacket packet)
    {
        lock (statusLock)
        {
            var connection = TouchPeerLocked(peerId, null);
            if (connection == null) return;
            if (worldEnvironments.Count > 0)
            {
                var retained = new Queue<PeerPacket<WorldEnvironmentPacket>>(worldEnvironments.Count + 1);
                while (worldEnvironments.Count > 0)
                {
                    var item = worldEnvironments.Dequeue();
                    if (item.PeerId != peerId) retained.Enqueue(item);
                }
                while (retained.Count > 0) worldEnvironments.Enqueue(retained.Dequeue());
            }
            worldEnvironments.Enqueue(new PeerPacket<WorldEnvironmentPacket> { PeerId = peerId, Connection = connection, Packet = packet });
        }
    }

    private static PeerState? TouchPeerLocked(ushort peerId, string name)
    {
        if (peerId == 0 || peerId == localPeerId || blockedPeers.Contains(peerId)) return null;
        var existed = peers.Contains(peerId);
        PeerState peer;
        peer = peers.Touch(peerId, DateTime.UtcNow.Ticks);
        if (!existed)
        {
            timedOutPeers.Remove(peerId);
            peerListRevision++;
            if (peerId == hostPeerId) ReleasePendingHeadlamp(peerId, 0);
            else if (peerHelloSequences.TryGetValue(peerId, out var session)) ReleasePendingHeadlamp(peerId, session);
        }
        if (!string.IsNullOrEmpty(name)) peer.Name = NormalizePlayerName(name);
        return peer;
    }

    private static void ReceiveNpcChunk(ushort senderId, NpcSnapshotPacket packet)
    {
        var transferId = packet.TransferId;
        var chunkIndex = packet.ChunkIndex;
        var chunkCount = packet.ChunkCount;
        var totalLength = packet.TotalLength;
        var chunkLength = packet.Data.Length;
        if (chunkCount < 1 || chunkIndex >= chunkCount || totalLength < 0 || totalLength > 4 * 1024 * 1024) return;

        lock (statusLock)
        {
            if (!npcTransfers.TryGetValue(transferId, out var transfer) || transfer.TotalLength != totalLength || transfer.Chunks.Length != chunkCount)
            {
                transfer = new NpcTransfer(totalLength, chunkCount);
                npcTransfers[transferId] = transfer;
            }
            if (transfer.Chunks[chunkIndex] == null)
            {
                transfer.Chunks[chunkIndex] = packet.Data;
                transfer.Received++;
            }
            if (transfer.Received == transfer.Chunks.Length)
            {
                var data = new byte[transfer.TotalLength];
                var destination = 0;
                foreach (var chunk in transfer.Chunks)
                {
                    if (destination + chunk.Length > data.Length) { npcTransfers.Remove(transferId); return; }
                    Buffer.BlockCopy(chunk, 0, data, destination, chunk.Length);
                    destination += chunk.Length;
                }
                if (destination == data.Length)
                    EnqueueLatestPayload(npcSnapshots, senderId, data);
                npcTransfers.Remove(transferId);
            }
            if (npcTransfers.Count > 8)
            {
                var oldest = int.MaxValue;
                foreach (var id in npcTransfers.Keys) if (id < oldest) oldest = id;
                if (oldest != int.MaxValue) npcTransfers.Remove(oldest);
            }
        }
    }

    private static void ApplyReceivedSettings(UdpClient receiveSocket, SettingsPacket settings)
    {
        lock (statusLock)
        {
            if (receiveSocket != socket) return;
            if (!LobbySettingsReceived) receivedSettingsRevision = 0;
            if (settings.Revision < receivedSettingsRevision) return;
            receivedSettingsRevision = settings.Revision;
            PvpEnabled = settings.PvpEnabled;
            CanGrabPlayers = settings.CanGrabPlayers;
            GrabOnlyUnconscious = CanGrabPlayers && settings.GrabOnlyUnconscious;
            AllowRespawn = settings.AllowRespawn;
            RespawnAtStart = settings.RespawnAtStart;
            RespawnTimeSeconds = settings.RespawnTimeSeconds;
            NumberOfLives = settings.NumberOfLives;
            AutoRestart = settings.AutoRestart;
            PlayerCollisions = settings.PlayerCollisions;
            CheatsEnabled = settings.CheatsEnabled;
            AllowSwap = settings.AllowSwap;
            AllowScaleChanging = settings.AllowScaleChanging;
            InitialScale = settings.InitialScale;
            BrutalModeEnabled = settings.BrutalModeEnabled;
            AllowObserver = settings.AllowObserver;
            TeamsEnabled = settings.Teams;
            RacewarEnabled = settings.Teams && settings.Racewar;
            TeamsCfg = settings.TeamsCfg;
            StartingWeapon = settings.StartingWeapon;
            RespawnWeapon = settings.RespawnWeapon;
            PropHuntLocator = settings.PropHuntLocator;
            PropHuntLocatorCooldown = settings.PropHuntLocatorCooldown;
            PropHuntEnabled = settings.PropHunt;
            PropHuntTime = settings.PropHuntTime;
            PropHuntHunters = settings.PropHuntHunters;
            PropHuntShotPenalty = settings.PropHuntShotPenalty;
            PropHuntShotHealing = settings.PropHuntShotHealing;
            PropHuntTelekinesisPenalty = settings.PropHuntTelekinesisPenalty;
            PropHuntTelekinesisInterval = settings.PropHuntTelekinesisInterval;
            PropHuntStunCooldown = settings.PropHuntStunCooldown;
            PropHuntChangeCooldown = settings.PropHuntChangeCooldown;
            GunGameEnabled = settings.GunGame;
            GGSequence = settings.GGSequence;
            GGOnDeath = settings.GGOnDeath;
            StartingAmmo = settings.StartingAmmo;
            RespawnAmmo = settings.RespawnAmmo;
            UniformHP = settings.UniformHP;
            UHPValue = settings.UHPValue;
            HealthFactor = settings.HealthFactor;
            RegenFactor = settings.RegenFactor;
            NoNpcs = settings.NoNpcs;
            BlackoutEnabled = settings.BlackoutEnabled;
            TurnOffLamps = settings.TurnOffLamps;
            WeaponPickupEnabled = settings.WeaponPickupEnabled;
            FriendlyFire = settings.FriendlyFire;
            DefaultScoring = settings.DefaultScoring;
            DefaultWinConditions = settings.DefaultWinConditions;
            RestrictLightEnabled = settings.RestrictLightEnabled;
            HeadlampRadius = settings.HeadlampRadius;
            HeadlampAngle = settings.HeadlampAngle;
            maxPlayers = Math.Max(2, Math.Min(64, (int)settings.MaxPlayers));
            status = "Lobby settings updated.";
            LobbySettingsReceived = true;
        }

        GunsawMultiplayerPlugin.Instance?.RunOnMainThread(() =>
        {
            if (socket != receiveSocket || isHost) return;
            TeamSystem.Configure(settings.Teams, settings.TeamsCfg, settings.Racewar);
            if (TeamSystem.Racewar) Send(new TeamPacket(localPeerId, ""), hostPeerId);
            try { SawTuner.Receive(settings.SawTunerRevision, settings.SawTuner, settings.SawTunerPlayers, settings.SawTunerNpcs); }
            catch (ArgumentException exception) { GunsawMultiplayerPlugin.LogInfo("Rejected SawTuner settings: " + exception.Message); }
        });
    }

    private static void ReceiveCustomLevelChunk(UdpClient receiveSocket, CustomLevelPacket packet)
    {
        var transferId = packet.TransferId;
        var chunkIndex = packet.ChunkIndex;
        var chunkCount = packet.ChunkCount;
        var totalLength = packet.TotalLength;
        var chunkLength = packet.Data.Length;
        if (chunkCount < 1 || chunkIndex >= chunkCount || totalLength < 2 || totalLength > 8 * 1024 * 1024) return;

        lock (statusLock)
        {
            if (receiveSocket != socket) return;
            if (receivedCustomLevelTransferId == transferId && receivedCustomLevelComplete)
                return;
                
            if (receivedCustomLevelTransferId != 0 && transferId != receivedCustomLevelTransferId &&unchecked(transferId - receivedCustomLevelTransferId) < 0)
                return;
                
            if (receivedCustomLevelTransferId != transferId)
            {
                receivedCustomLevelTransferId = transferId;
                receivedCustomLevelComplete = false;
            }
            
            if (customLevelTransfer == null || customLevelTransfer.TransferId != transferId ||
                customLevelTransfer.TotalLength != totalLength || customLevelTransfer.Chunks.Length != chunkCount)
                customLevelTransfer = new CustomLevelTransfer(transferId, totalLength, chunkCount);
           
            if (customLevelTransfer.Chunks[chunkIndex] == null)
            {
                customLevelTransfer.Chunks[chunkIndex] = packet.Data;
                customLevelTransfer.Received++;
            }
            
            if (customLevelTransfer.Received != customLevelTransfer.Chunks.Length)
                return;

            var data = new byte[customLevelTransfer.TotalLength];
            var destination = 0;
            
            foreach (var chunk in customLevelTransfer.Chunks)
            {
                if (destination + chunk.Length > data.Length)
                { 
                    customLevelTransfer = null;
                    return;
                }
                Buffer.BlockCopy(chunk, 0, data, destination, chunk.Length);
                destination += chunk.Length;
            }
            
            if (destination == data.Length)
            {
                pendingCustomLevel = Encoding.UTF8.GetString(data);
                pendingCustomLevelTransferId = transferId;
                receivedCustomLevelComplete = true;
            }
            
            customLevelTransfer = null;
        }
    }
}
