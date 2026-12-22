using System.Collections;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class NpcReplication : MonoBehaviour
{
    private const byte CompressedSnapshotMarker = 0xFF;
    private const int CompressionThresholdBytes = 256;
    private const int MaxDecompressedSnapshotBytes = 1024 * 1024;
    private const float RotationToWire = ushort.MaxValue / 360f;
    private const float RotationFromWire = 360f / ushort.MaxValue;
    private const float LimbOffsetScale = 1024f;

    private const float SnapshotInterval = 0.035f; // ~25hz (- 0.005 for compensate 50fps jittering on headless) 
    private const float DiscoveryInterval = 60f;
    private const float NewBodyRegistrationDelay = 0.25f;
    private const float FullSnapshotInterval = 1f;
    private const float VisualStateInterval = 0.1f;
    private static readonly Transform[] emptyTransforms = [];
    private readonly Dictionary<BodyScript, string> hostIds = new();
    private readonly HashSet<BodyScript> registeredBodies = new();
    private readonly Dictionary<BodyScript, float> pendingBodies = new();
    private readonly Dictionary<string, BodyScript> hostNpcs = new();
    private readonly Dictionary<string, ulong> wireIds = new();
    private readonly Dictionary<ulong, string> idsByWire = new();
    private readonly Dictionary<BodyScript, HostNpcLayout> hostLayouts = new();
    private readonly Dictionary<BodyScript, GameObject> npcRoots = new();
    private readonly Dictionary<string, byte[]> lastSentStates = new();
    private readonly Dictionary<string, NpcStateScratch> stateScratch = new();
    private readonly Dictionary<string, float> lastChangedNpcAt = new();
    private readonly Dictionary<string, NpcProxy> clientNpcs = new();
    private readonly Dictionary<string, NpcIdentity> clientIdentities = new();
    private readonly Dictionary<string, NpcState> clientStateBuffers = new();
    private readonly List<NpcState> decodedStates = new();
    private readonly Dictionary<BodyScript, NpcProxy> clientBodies = new();
    private readonly HashSet<NpcProxy> clientProxies = [];
    private readonly HashSet<ulong> advancedNpcRemovals = new();
    private readonly List<ulong> pendingAdvancedNpcRemovals = new();
    private readonly Dictionary<string, float> prefabRetryAt = new();
    private float nextSnapshot;
    private float nextDiscovery;
    private float nextFullSnapshot;
    private int sendSequence;
    private int receivedSequence = -1;
    private static bool applyingRemoteSpeech;
    private bool wasConnected;
    private bool wasHost;
    private bool bodyRegistryReady;
    private int activeSceneHandle;
    private int lastStateCount;
    private int culledNpcCount;
    private float nextActivitySample;
    private int sentPacketsWindow;
    private int sentStatesWindow;
    private int receivedPacketsWindow;
    private int receivedStatesWindow;
    private int sentPacketsPerSecond;
    private int sentStatesPerSecond;
    private int receivedPacketsPerSecond;
    private int receivedStatesPerSecond;
    private int clientFullPoseWindow;
    private int clientPoseCulledWindow;
    private int clientSkippedPoseWindow;
    private int clientFullPoseCount;
    private int clientPoseCulledCount;
    private int clientSkippedPoseCount;
    private int coreBytesWindow;
    private int rigBytesWindow;
    private int limbBytesWindow;
    private int tailBytesWindow;
    private int weaponBytesWindow;
    private int effectsBytesWindow;
    private int coreBytesPerSecond;
    private int rigBytesPerSecond;
    private int limbBytesPerSecond;
    private int tailBytesPerSecond;
    private int weaponBytesPerSecond;
    private int effectsBytesPerSecond;
    internal static NpcReplication Instance;
    internal static bool ApplyingAuthoritativeDeath;
    
    internal static bool IsEvaluatingAuthoritativePose { get; private set; }

    internal static void AlertForRemoteShot(ushort peerId, Vector2 position)
    {
        var instance = Instance;
        var shooter = NetworkAvatarManager.RemoteBodyForPeer(peerId);
        if (!MultiplayerSession.IsHost || instance == null || shooter == null || !shooter.isAlive) return;
        var maxAlertDistance = GameManager.main == null ? 0f : GameManager.main.maxAlertDist;
        foreach (var body in instance.hostNpcs.Values)
        {
            if (body == null || !body.isAlive || body.team == shooter.team) continue;
            if (Vector2.Distance(body.transform.position, shooter.transform.position) > 40f) continue;
            var layout = instance.HostLayout(body);
            foreach (var ai in layout.AiControllers)
            {
                if (ai == null || ai.body != body) continue;
                ai.alerted = true;
                if (ai.targetBody == shooter) ai.lastSeen = shooter.transform.position;
                if (Vector2.Distance(body.transform.position, position) < maxAlertDistance) ai.targetX = position.x;
                ai.CustomLook(position, 5f);
            }
        }
    }

    internal int TotalNpcCount => MultiplayerSession.IsHost ? hostNpcs.Count : clientProxies.Count;

    internal int LastSnapshotNpcCount => lastStateCount;
    internal int CulledNpcCount => culledNpcCount;
    internal int SentPacketsPerSecond => sentPacketsPerSecond;
    internal int SentStatesPerSecond => sentStatesPerSecond;
    internal int ReceivedPacketsPerSecond => receivedPacketsPerSecond;
    internal int ReceivedStatesPerSecond => receivedStatesPerSecond;
    internal int ClientFullPoseCount => clientFullPoseCount;
    internal int ClientPoseCulledCount => clientPoseCulledCount;
    internal int ClientSkippedPoseCount => clientSkippedPoseCount;
    internal int CoreBytesPerSecond => coreBytesPerSecond;
    internal int RigBytesPerSecond => rigBytesPerSecond;
    internal int LimbBytesPerSecond => limbBytesPerSecond;
    internal int TailBytesPerSecond => tailBytesPerSecond;
    internal int WeaponBytesPerSecond => weaponBytesPerSecond;
    internal int EffectsBytesPerSecond => effectsBytesPerSecond;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        var performanceStarted = MultiplayerPerformance.Start();
        try
        {
            SampleActivity();
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "LevelEditor") return;
            var isHost = MultiplayerSession.IsHost;
            var sceneChanged = activeSceneHandle != scene.handle;
            var roleChanged = (wasConnected || wasHost) && wasHost != isHost;
            if (sceneChanged || roleChanged)
            {
                ResetReplication(wasConnected && !wasHost);
                activeSceneHandle = scene.handle;
                nextDiscovery = 0f;
            }

            if (!MultiplayerSession.IsConnected)
            {
                if (wasConnected && !isHost)
                    ResetReplication(true);
                wasConnected = false;
                wasHost = isHost;
                return;
            }

            if (!wasConnected)
            {
                nextDiscovery = 0f;
                nextFullSnapshot = 0f;
            }
            
            wasConnected = true;
            wasHost = isHost;

            var player = PlayerScript.player;
            if (player == null || player.bodyScript == null)
                return;
            
            var refreshDiscovery = Time.unscaledTime >= nextDiscovery;
            if (refreshDiscovery)
                nextDiscovery = Time.unscaledTime + DiscoveryInterval;
            
            if (isHost)
                UpdateHostNPCs(player, refreshDiscovery);
            else
                UpdateClientNPCs(player, refreshDiscovery);
        }
        finally
        {
            MultiplayerPerformance.AddNpc(performanceStarted);
        }
    }

    private void UpdateHostNPCs(PlayerScript? player, bool refreshDiscovery)
    {
        if (refreshDiscovery)
        {
            var discoveryStarted = MultiplayerPerformance.StartPhase();
            DiscoverBodies();
            RefreshHostNpcs(player.bodyScript);
            bodyRegistryReady = true;
            pendingBodies.Clear();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcDiscovery, discoveryStarted);
        }

        ProcessPendingBodies(player.bodyScript);
        
        while (MultiplayerSession.TryTakeNpcDamage(out var damagePeer, out var damagePacket))
            ApplyClientDamage(damagePeer, damagePacket);
        
        while (MultiplayerSession.TryTakeNpcGrab(out var grabPeer, out var grabPacket))
            ApplyClientGrab(grabPeer, grabPacket);
        
        while (MultiplayerSession.TryTakeNpcImpulse(out var impulsePeer, out var impulsePacket))
            ApplyClientImpulse(impulsePeer, impulsePacket);
        
        if (Time.unscaledTime >= nextSnapshot)
        {
            nextSnapshot = Time.unscaledTime + SnapshotInterval;
            var animationStarted = MultiplayerPerformance.StartPhase();
            AnimateHostNpcs();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcAnimation, animationStarted);
            var serializeStarted = MultiplayerPerformance.StartPhase();
            var snapshot = SerializeSnapshot();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcSerialize, serializeStarted);
            if (snapshot != null)
            {
                const int chunkSize = 60 * 1024;
                var transferId = PacketSequences.NextNpcTransfer();
                var chunkCount = Math.Max(1, (snapshot.Length + chunkSize - 1) / chunkSize);
                for (var index = 0; index < chunkCount; index++)
                {
                    var offset = index * chunkSize;
                    var length = Math.Min(chunkSize, snapshot.Length - offset);
                    var chunk = new byte[length];
                    if (length > 0)
                        Buffer.BlockCopy(snapshot, offset, chunk, 0, length);
                    MultiplayerSession.Send(new NpcSnapshotPacket(transferId, (ushort)index,
                        (ushort)chunkCount, snapshot.Length, chunk));
                }
            }
        }
    }
    
    private void UpdateClientNPCs(PlayerScript? player, bool refreshDiscovery)
    {
        if (refreshDiscovery)
        {
            var discoveryStarted = MultiplayerPerformance.StartPhase();
            DiscoverBodies();
            RefreshClientNpcs(player.bodyScript);
            bodyRegistryReady = true;
            pendingBodies.Clear();
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcDiscovery, discoveryStarted);
        }

        ProcessPendingBodies(player.bodyScript);
        byte[] packet;
        byte[] latestPacket = null;
        while (MultiplayerSession.TryTakeNpcSnapshot(out packet))
            latestPacket = packet;
        if (latestPacket != null)
        {
            var readStarted = MultiplayerPerformance.StartPhase();
            ApplySnapshot(latestPacket);
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcSnapshotRead, readStarted);
        }

        NpcSpeechPacket speechPacket;
        ushort speechPeer;
        while (MultiplayerSession.TryTakeNpcSpeech(out speechPeer, out speechPacket))
        {
            NpcProxy speechProxy;
            var speechId = ResolveWireId(speechPacket.NpcId);
            if (clientNpcs.TryGetValue(speechId, out speechProxy))
                speechProxy.PendingSpeech = speechPacket;
        }
    }

    private void LateUpdate()
    {
        if (SceneManager.GetActiveScene().name == "LevelEditor") return;
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost) return;
        foreach (var proxy in clientProxies)
        {
            if (proxy != null)
            {
                if (proxy.NetworkVisible)
                {
                    InterpolateClientNpc(proxy);
                    if (proxy.PendingSpeech.HasValue && ApplyNpcSpeech(proxy, proxy.PendingSpeech.Value))
                        proxy.PendingSpeech = null;
                }
                else
                {
                    if (proxy.Root != null && proxy.Root.activeSelf)
                        proxy.Root.SetActive(false);
                }
            }
        }
    }

    internal void ApplyDistanceCulling()
    {
        if (!MultiplayerSession.IsHost) return;
        culledNpcCount = 0;
        foreach (var body in hostNpcs.Values)
        {
            LoadDistanceSystem.ApplyNpc(body);
            if (LoadDistanceSystem.IsNpcSimulationCulled(body)) culledNpcCount++;
        }
    }

    private void RefreshHostNpcs(BodyScript localBody)
    {
        var seen = new HashSet<string>();
        var bodies = new List<BodyScript>(registeredBodies);
        foreach (var body in bodies)
        {
            string id;
            if (RegisterHostNpc(body, localBody, out id)) seen.Add(id);
        }
        var stale = new List<string>();
        foreach (var pair in hostNpcs)
            if (pair.Value == null || !seen.Contains(pair.Key)) stale.Add(pair.Key);
        foreach (var id in stale)
        {
            BodyScript body;
            if (hostNpcs.TryGetValue(id, out body)) RemoveHostLayout(body);
            hostNpcs.Remove(id);
        }
    }

    private void RefreshClientNpcs(BodyScript localBody)
    {
        var bodies = new List<BodyScript>(registeredBodies);
        foreach (var body in bodies) RegisterClientNpc(body, localBody);
    }

    internal void RegisterBody(BodyScript body)
    {
        if (body == null || !registeredBodies.Add(body)) return;
        pendingBodies[body] = Time.unscaledTime + NewBodyRegistrationDelay;
    }

    internal void RemoveAdvancedNpc(BodyScript body)
    {
        registeredBodies.Remove(body);
        pendingBodies.Remove(body);
        if (!hostIds.TryGetValue(body, out var id)) return;
        var wireId = WireId(id);
        if (advancedNpcRemovals.Add(wireId)) pendingAdvancedNpcRemovals.Add(wireId);
        RemoveHostLayout(body);
        hostIds.Remove(body);
        npcRoots.Remove(body);
        hostNpcs.Remove(id);
    }

    internal void RefreshMapProperties(BodyScript body)
    {
        if (hostIds.TryGetValue(body, out var id)) lastSentStates.Remove(id);
    }

    private void DiscoverBodies()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var body in root.GetComponentsInChildren<BodyScript>(true))
                if (body != null && (body.didWakeup || body.gameObject.activeInHierarchy ||
                    !NetworkAvatarUtilities.IsCustomCharacterPath(body.speciesName)))
                    registeredBodies.Add(body);
    }

    private void ProcessPendingBodies(BodyScript localBody)
    {
        if (!bodyRegistryReady || pendingBodies.Count == 0) return;
        var ready = new List<BodyScript>();
        foreach (var pair in pendingBodies)
            if (pair.Key == null || Time.unscaledTime >= pair.Value) ready.Add(pair.Key);
        foreach (var body in ready)
        {
            pendingBodies.Remove(body);
            if (body == null) continue;
            if (MultiplayerSession.IsHost)
                RegisterHostNpc(body, localBody, out _);
            else
                RegisterClientNpc(body, localBody);
        }
    }

    private bool RegisterHostNpc(BodyScript body, BodyScript localBody, out string id)
    {
        id = "";
        if (!IsNpc(body, localBody)) return false;
        SawTuner.Apply(body);
        id = StableId(body);
        var root = NpcRoot(body);
        var firstRegistration = !hostIds.ContainsKey(body);
        if (body.rb != null && WorldReplication.Instance?.bodies.MapPropertiesFor(body.rb)?.Enabled == false)
        {
            hostIds[body] = id;
            hostNpcs[id] = body;
            if (firstRegistration) LogicTickService.PublishNpcActivity("SPAWNED", body);
            return true;
        }
        if (!root.activeSelf) root.SetActive(true);
        var allowsAi = AdvancedLogicNpcMovement.AllowsAi(body);
        foreach (var ai in root.GetComponentsInChildren<AIScript>(true))
        {
            if (ai == null || ai.body != body) continue;
            if (!ai.gameObject.activeSelf) ai.gameObject.SetActive(true);
            ai.enabled = allowsAi;
            body.onScreen = true;
        }
        foreach (var animator in root.GetComponentsInChildren<Animator>(true))
        {
            if (animator == null) continue;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
        }
        hostIds[body] = id;
        hostNpcs[id] = body;
        if (firstRegistration) LogicTickService.PublishNpcActivity("SPAWNED", body);
        return true;
    }

    private void RegisterClientNpc(BodyScript body, BodyScript localBody)
    {
        if (!IsNpc(body, localBody) || clientBodies.ContainsKey(body)) return;
        var root = NpcRoot(body);
        foreach (var proxy in clientBodies.Values)
            if (proxy.Root == root) return;
        var id = StableId(body);
        if (clientNpcs.ContainsKey(id)) id += ":local#" + clientBodies.Count;
        var created = CreateProxy(id, body, root, false);
        clientNpcs[id] = created;
        clientBodies[body] = created;
    }

    internal static bool IsNpc(BodyScript body, BodyScript? localBody)
    {
        if (body == null || !body.gameObject.scene.isLoaded) return false;
        if (localBody != null && body.transform.root == localBody.transform.root) return false;
        if (body.isPlayer || body.GetComponentInParent<PlayerScript>() != null) return false;
        if (body.GetComponentInParent<NetworkReplica>() != null) return false;
        if (IsTailHelper(body)) return false;
        return true;
    }

    private static bool IsTailHelper(BodyScript body)
    {
        if (body == null || body.limbs == null || body.limbs.Count != 0 ||
            !string.IsNullOrEmpty(body.characterName) || body.tails == null || body.tails.Length == 0 ||
            body.rb == null || body.rb.position.sqrMagnitude > 0.0001f) return false;
        return body.GetComponentsInChildren<LimbScript>(true).Length == 0;
    }

    private void AnimateHostNpcs()
    {
        foreach (var body in hostNpcs.Values)
        {
            if (body == null || !body.gameObject.activeInHierarchy || (!LoadDistanceSystem.IsNpcNearAnyPlayer(body) && !AdvancedLogicNpcMovement.IsGuided(body)))
                continue;
            var layout = HostLayout(body);
            IsEvaluatingAuthoritativePose = true;
            try
            {
                for (var index = 0; index < layout.Limbs.Length; index++)
                {
                    var limb = layout.Limbs[index];
                    if (limb == null || !limb.gameObject.activeInHierarchy)
                        continue;
                    try
                    {
                        limb.OnWillRenderObject();
                    }
                    catch (Exception e)
                    {
                        GunsawMultiplayerPlugin.LogInfo("NPC pose animation failed for " + body.name + ": " + e.GetType().Name + ": " + e.Message);
                    }
                }
            }
            finally
            {
                IsEvaluatingAuthoritativePose = false;
            }
        }
    }

    internal static bool IsHostNpc(BodyScript body)
    {
        var instance = Instance;
        if (body == null || !MultiplayerSession.IsHost || instance == null) return false;
        string id;
        BodyScript registered;
        return instance.hostIds.TryGetValue(body, out id) && instance.hostNpcs.TryGetValue(id, out registered) &&
            registered == body;
    }

    internal static bool IsNpcRigBody(Rigidbody2D rigidbody)
    {
        var instance = Instance;
        if (instance == null || rigidbody == null) return false;
        foreach (var npc in instance.hostNpcs.Values)
            if (BelongsToNpcRoot(rigidbody, npc)) return true;
        foreach (var npc in instance.clientBodies.Keys)
            if (BelongsToNpcRoot(rigidbody, npc)) return true;
        return false;
    }

    private static bool BelongsToNpcRoot(Rigidbody2D rigidbody, BodyScript npc)
    {
        if (npc == null || rigidbody == null) return false;
        var root = NpcRoot(npc);
        return root != null && (rigidbody.transform == root.transform || rigidbody.transform.IsChildOf(root.transform));
    }

    internal static GameObject NpcRoot(BodyScript body)
    {
        if (body == null) return null;
        var currentInstance = Instance;
        GameObject cachedRoot;
        if (currentInstance != null && currentInstance.npcRoots.TryGetValue(body, out cachedRoot) && cachedRoot != null)
            return cachedRoot;
        var current = body.transform;

        body.GetComponentInParent<AIScript>().Let(it => current = it.transform);
        
        foreach (var tail in body.tails ?? emptyTransforms)
            while (tail != null && tail != current && !tail.IsChildOf(current) && current.parent != null)
                current = current.parent;
        var root = current.gameObject;
        if (currentInstance != null) currentInstance.npcRoots[body] = root;
        return root;
    }

    private byte[] SerializeSnapshot()
    {
        var fullSnapshot = Time.unscaledTime >= nextFullSnapshot;
        if (fullSnapshot) nextFullSnapshot = Time.unscaledTime + FullSnapshotInterval;
        var changed = new List<NpcSerializedState>();
        List<(ushort Index, WorldBodyProperties Properties)>? mapProperties = null;
        var liveIds = new HashSet<string>();
        var stateSerializeStarted = MultiplayerPerformance.StartPhase();
        foreach (var pair in hostNpcs)
        {
            if (pair.Value == null) continue;
            liveIds.Add(pair.Key);
            var body = pair.Value.rb;
            var properties = body == null ? null : WorldReplication.Instance?.bodies.MapPropertiesFor(body);
            if (properties == null && !LoadDistanceSystem.IsNpcNearAnyPlayer(pair.Value) &&
                !AdvancedLogicNpcMovement.IsGuided(pair.Value)) continue;
            NpcStateScratch scratch;
            if (!stateScratch.TryGetValue(pair.Key, out scratch))
            {
                scratch = new NpcStateScratch(WireId(pair.Key));
                stateScratch[pair.Key] = scratch;
            }
            scratch.Stream.Position = 0;
            scratch.Stream.SetLength(0);

            var stateBreakdown = new NpcWireBreakdown();

            WriteState(scratch.Writer, scratch.WireId, pair.Value, false, ref stateBreakdown);
            byte[] previous;
            var stateChanged = !lastSentStates.TryGetValue(pair.Key, out previous) || !StreamEquals(scratch.Stream, previous);
            if (fullSnapshot || stateChanged)
            {
                NpcSerializedState state;
                if (fullSnapshot)
                {
                    var fullBreakdown = new NpcWireBreakdown();
                    using (var fullState = new MemoryStream())
                    using (var writer = new BinaryWriter(fullState))
                    {
                        WriteState(writer, WireId(pair.Key), pair.Value, true, ref fullBreakdown);
                        state = new NpcSerializedState { Data = fullState.ToArray(), Breakdown = fullBreakdown };
                    }
                }
                else state = new NpcSerializedState { Data = scratch.Stream.ToArray(), Breakdown = stateBreakdown };
                if (properties != null)
                    (mapProperties ??= new()).Add(((ushort)changed.Count, properties));
                changed.Add(state);

                if (stateChanged)
                {
                    lastChangedNpcAt[pair.Key] = Time.unscaledTime;
                    lastSentStates[pair.Key] = fullSnapshot ? scratch.Stream.ToArray() : state.Data;
                }
            }
        }
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcSerializeStates, stateSerializeStarted);
        if (fullSnapshot)
        {
            var stale = new List<string>();
            foreach (var id in lastSentStates.Keys) if (!liveIds.Contains(id)) stale.Add(id);
            foreach (var id in stale) lastSentStates.Remove(id);
            foreach (var id in stale)
            {
                NpcStateScratch scratch;
                if (stateScratch.TryGetValue(id, out scratch)) scratch.Dispose();
                stateScratch.Remove(id);
            }
        }
        if (!fullSnapshot && changed.Count == 0 && pendingAdvancedNpcRemovals.Count == 0) return null;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(fullSnapshot);
            writer.Write(++sendSequence);
            writer.Write(MultiplayerSession.SnapshotEpoch);
            writer.Write((ushort)changed.Count);
            foreach (var state in changed)
            {
                writer.Write(state.Data);
                AddWireBreakdown(state.Breakdown);
            }
            ICollection<ulong> removals = fullSnapshot ? advancedNpcRemovals : pendingAdvancedNpcRemovals;
            if (removals.Count != 0 || mapProperties != null)
            {
                writer.Write((ushort)removals.Count);
                foreach (var id in removals) writer.Write(id);
            }
            if (mapProperties != null)
            {
                writer.Write((ushort)mapProperties.Count);
                foreach (var property in mapProperties)
                {
                    var payload = new PacketWriter(48);
                    property.Properties.Write(ref payload);
                    var bytes = payload.ToArray();
                    writer.Write(property.Index);
                    writer.Write((byte)bytes.Length);
                    writer.Write(bytes);
                }
            }
            pendingAdvancedNpcRemovals.Clear();
            var compressStarted = MultiplayerPerformance.StartPhase();
            var packet = CompressSnapshot(stream.ToArray());
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcCompress, compressStarted);
            lastStateCount = changed.Count;
            sentPacketsWindow++;
            sentStatesWindow += changed.Count;
            return packet;
        }
    }

    private static bool StreamEquals(MemoryStream stream, byte[] previous)
    {
        if (previous == null || stream.Length != previous.Length) return false;
        var buffer = stream.GetBuffer();
        for (var index = 0; index < previous.Length; index++) if (buffer[index] != previous[index]) return false;
        return true;
    }

    internal static void ReplicateNpcSpeech(Chatter chatter, string text, int priority, float duration)
    {
        var current = Instance;
        if (current == null || !MultiplayerSession.IsHost || chatter == null || string.IsNullOrEmpty(text)) return;
        var body = chatter.GetComponentInParent<BodyScript>();
        string id;
        if (body == null || !current.hostIds.TryGetValue(body, out id)) return;
        MultiplayerSession.Send(new NpcSpeechPacket(current.WireId(id), text, priority, duration), priority: true);
    }

    internal static bool AllowRemoteNpcSpeech() => applyingRemoteSpeech;

    private static byte[] CompressSnapshot(byte[] packet)
    {
        if (packet == null || packet.Length < CompressionThresholdBytes) return packet;
        using (var stream = new MemoryStream(packet.Length))
        {
            stream.WriteByte(CompressedSnapshotMarker);
            using (var compressor = new DeflateStream(stream, System.IO.Compression.CompressionLevel.Fastest, true))
                compressor.Write(packet, 0, packet.Length);
            var compressed = stream.ToArray();
            return compressed.Length < packet.Length ? compressed : packet;
        }
    }

    private static bool TryDecompressSnapshot(byte[] packet, out byte[] result)
    {
        result = packet;
        if (packet == null || packet.Length == 0) return false;
        if (packet[0] != CompressedSnapshotMarker) return true;
        try
        {
            using (var input = new MemoryStream(packet, 1, packet.Length - 1, false))
            using (var decompressor = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[4096];
                int read;
                while ((read = decompressor.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > MaxDecompressedSnapshotBytes) return false;
                    output.Write(buffer, 0, read);
                }
                result = output.ToArray();
                return result.Length > 0;
            }
        }
        catch (InvalidDataException) { return false; }
        catch (IOException) { return false; }
    }

    private static float Alertness(HostNpcLayout layout, BodyScript body)
    {
        if (layout == null || body == null) return 0f;
        foreach (var ai in layout.AiControllers)
            if (ai != null && ai.body == body) return Mathf.Clamp01(ai.susness);
        return 0f;
    }

    private void WriteState(BinaryWriter writer, ulong wireId, BodyScript body, bool includeIdentity, ref NpcWireBreakdown breakdown)
    {
        var layout = HostLayout(body);
        var sectionStarted = writer.BaseStream.Position;
        writer.Write(wireId);
        writer.Write(includeIdentity);
        if (includeIdentity)
        {
            writer.Write(CleanCloneName(layout.Root == null ? "" : layout.Root.name));
            writer.Write(body.characterName ?? "");
            writer.Write(body.speciesName ?? "");
        }

        breakdown.Core += (int)(writer.BaseStream.Position - sectionStarted);
        sectionStarted = writer.BaseStream.Position;
        writer.Write(layout.Root != null && layout.Root.activeSelf);
        writer.Write(body.isRight);
        writer.Write((int)body.CurrentState);
        writer.Write((int)body.controlState);
        BinaryWriterRaw.WriteSingle(writer, body.health);
        BinaryWriterRaw.WriteSingle(writer, body.stamina);
        writer.Write(body.isAlive);
        writer.Write(body.grounded);
        writer.Write(body.isInWater);
        writer.Write(body.noLegs);
        writer.Write(body.deHeaded);
        BinaryWriterRaw.WriteSingle(writer, body.burnIntensity);
        BinaryWriterRaw.WriteSingle(writer, Alertness(layout, body));
        var destroyOnDeath = layout.DestroyOnDeath;
        writer.Write((ushort)destroyOnDeath.Count);
        foreach (GameObject item in destroyOnDeath)
            writer.Write(item != null && item.activeSelf);
        WritePose(writer, body.rb);
        WriteTransform(writer, body.Arms);
        breakdown.Core += (int)(writer.BaseStream.Position - sectionStarted);

        sectionStarted = writer.BaseStream.Position;
        var tailFrame = new Pose();
        if (body.isAlive && body.rb != null)
        {
            tailFrame.Rotation = Mathf.DeltaAngle(body.rb.rotation, body.transform.eulerAngles.z);
            tailFrame.Position = (Vector2)body.transform.position -
                (Vector2)(Quaternion.Euler(0f, 0f, tailFrame.Rotation) * body.rb.position);
        }
        var rigBodies = layout.RigBodies;
        writer.Write((ushort)rigBodies.Length);
        for (var rigIndex = 0; rigIndex < rigBodies.Length; rigIndex++)
        {
            var rigBody = rigBodies[rigIndex];
            writer.Write(layout.RigIds[rigIndex]);
            if (layout.RigTailBodies[rigIndex])
                WriteTailPose(writer, rigBody, tailFrame);
            else WritePose(writer, rigBody);
        }

        breakdown.Rig += (int)(writer.BaseStream.Position - sectionStarted);

        sectionStarted = writer.BaseStream.Position;
        var limbs = layout.Limbs;
        var rootPosition = body.rb == null ? Vector2.zero : body.rb.position;
        var sendLimbPose = includeIdentity || LoadDistanceSystem.ShouldSendNpcLimbPose(body);
        writer.Write((ushort)(sendLimbPose ? limbs.Length : 0));
        for (var limbIndex = 0; sendLimbPose && limbIndex < limbs.Length; limbIndex++)
        {
            var limb = limbs[limbIndex];
            WriteLimbPose(writer, limb.rb == null ? Vector2.zero : limb.rb.position,
                limb.rb == null ? 0f : limb.rb.rotation, rootPosition);
            WriteLimbPose(writer, limb == null ? Vector2.zero : (Vector2)limb.transform.position,
                limb == null ? 0f : limb.transform.eulerAngles.z, rootPosition);
            var fire = limbIndex < layout.LimbFires.Length ? layout.LimbFires[limbIndex] : null;
            writer.Write((byte)((limb.dismembered ? 1 : 0) | (IsBurning(fire) ? 2 : 0)));
        }

        breakdown.Limbs += (int)(writer.BaseStream.Position - sectionStarted);

        sectionStarted = writer.BaseStream.Position;
        var tailBases = layout.TailBases;
        var sendTailPose = includeIdentity || LoadDistanceSystem.ShouldTickNpcTails(body);
        writer.Write((ushort)(sendTailPose ? tailBases.Length : 0));
        if (sendTailPose)
            foreach (Rigidbody2D tailBase in tailBases)
                WriteTailPose(writer, tailBase, tailFrame);
        WriteTransforms(writer, sendTailPose ? layout.Tails : emptyTransforms, tailFrame);
        breakdown.Tails += (int)(writer.BaseStream.Position - sectionStarted);

        sectionStarted = writer.BaseStream.Position;
        WriteTransform(writer, layout.GunTransform);
        WriteTransform(writer, layout.GunAnimationTransform);
        var weapons = layout.Weapons;
        var armed = !body.unarmed && body.weapon != null && body.currentWeapon >= 0 &&
                    body.currentWeapon < weapons.Length && weapons[body.currentWeapon] != null;
        WriteTransform(writer, armed ? body.weapon.transform : null);
        writer.Write(armed ? body.currentWeapon : -1);
        writer.Write(armed ? body.weapon.ammo : 0);
        writer.Write((ushort)weapons.Length);
        foreach (WeaponPreset preset in weapons)
            writer.Write(NetworkWireId.FromString(preset == null ? "" : preset.name));
        breakdown.Weapons += (int)(writer.BaseStream.Position - sectionStarted);

        sectionStarted = writer.BaseStream.Position;
        WriteLine(writer, layout.WeaponLaserLine);
        var visualsChanged = RefreshVisuals(layout);
        var includeVisuals = includeIdentity || visualsChanged;
        writer.Write(includeVisuals);
        if (includeVisuals)
        {
            writer.Write(layout.VisualState);
            WriteFacialExpressions(writer, layout.FacialExpressions);
        }

        breakdown.Effects += (int)(writer.BaseStream.Position - sectionStarted);
    }

    private void AddWireBreakdown(NpcWireBreakdown breakdown)
    {
        coreBytesWindow += breakdown.Core;
        rigBytesWindow += breakdown.Rig;
        limbBytesWindow += breakdown.Limbs;
        tailBytesWindow += breakdown.Tails;
        weaponBytesWindow += breakdown.Weapons;
        effectsBytesWindow += breakdown.Effects;
    }

    internal void DrawReplicationDebugOverlay()
    {
        foreach (var pair in hostNpcs)
        {
            var body = pair.Value;
            if (body == null) continue;
            float changedAt;
            MultiplayerHud.DrawReplicationMarker(body.transform.position,
                lastChangedNpcAt.TryGetValue(pair.Key, out changedAt) &&
                Time.unscaledTime - changedAt <= 1f);
        }
    }

    private ulong WireId(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0UL;
        ulong wire;
        if (wireIds.TryGetValue(id, out wire)) return wire;
        wire = NetworkWireId.FromString(id);
        wireIds[id] = wire;
        idsByWire[wire] = id;
        return wire;
    }

    private string ResolveWireId(ulong wire)
    {
        if (wire == 0UL) return "";
        string id;
        if (idsByWire.TryGetValue(wire, out id)) return id;
        foreach (var known in hostNpcs.Keys)
            if (NetworkWireId.FromString(known) == wire)
            {
                wireIds[known] = wire;
                idsByWire[wire] = known;
                return known;
            }

        foreach (var known in clientNpcs.Keys)
            if (NetworkWireId.FromString(known) == wire)
            {
                wireIds[known] = wire;
                idsByWire[wire] = known;
                return known;
            }
        id = "net/" + wire.ToString("X16");
        wireIds[id] = wire;
        idsByWire[wire] = id;
        return id;
    }

    private void ApplySnapshot(byte[] packet)
    {
        try
        {
            byte[] decoded;
            var decompressStarted = MultiplayerPerformance.StartPhase();
            if (!TryDecompressSnapshot(packet, out decoded)) return;
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcDecompress, decompressStarted);
            using (var reader = new BinaryReader(new MemoryStream(decoded)))
            {
                var fullSnapshot = reader.ReadBoolean();
                var sequence = reader.ReadInt32();
                var sceneEpoch = reader.ReadInt32();
                if (!MultiplayerSession.IsSnapshotEpochCurrent(sceneEpoch)) return;
                if (sequence <= receivedSequence) return;
                var count = reader.ReadUInt16();
                decodedStates.Clear();
                var parseStarted = MultiplayerPerformance.StartPhase();
                for (var index = 0; index < count; index++) decodedStates.Add(ReadState(reader));
                var removals = ReadAdvancedNpcRemovals(reader);
                ReadMapProperties(reader, decodedStates);
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcSnapshotParse, parseStarted);
                receivedSequence = sequence;
                lastStateCount = count;
                receivedPacketsWindow++;
                receivedStatesWindow += count;
                var applyStarted = MultiplayerPerformance.StartPhase();
                ApplyStates(decodedStates, fullSnapshot);
                foreach (var id in removals) RemoveAdvancedNpcProxy(ResolveWireId(id));
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateApply, applyStarted);
            }
        }
        catch (EndOfStreamException e) { GunsawMultiplayerPlugin.LogInfo("Dropped truncated NPC snapshot: " + e.Message); }
        catch (FormatException e) { GunsawMultiplayerPlugin.LogInfo("Dropped malformed NPC snapshot: " + e.Message); }
        catch (IOException e) { GunsawMultiplayerPlugin.LogInfo("Dropped unreadable NPC snapshot: " + e.Message); }
        catch (InvalidDataException e) { GunsawMultiplayerPlugin.LogInfo("Dropped invalid NPC properties: " + e.Message); }
    }

    private static ulong[] ReadAdvancedNpcRemovals(BinaryReader reader)
    {
        if (reader.BaseStream.Position == reader.BaseStream.Length) return [];
        var count = reader.ReadUInt16();
        if (count > AdvancedSpawnedObject.MaxPerMap || reader.BaseStream.Length - reader.BaseStream.Position < count * sizeof(ulong))
            throw new FormatException("Invalid NPC removals.");
        var removals = new ulong[count];
        for (var index = 0; index < count; index++) removals[index] = reader.ReadUInt64();
        return removals;
    }

    private static void ReadMapProperties(BinaryReader reader, List<NpcState> states)
    {
        if (reader.BaseStream.Position == reader.BaseStream.Length) return;
        var count = reader.ReadUInt16();
        if (count == 0 || count > states.Count) throw new FormatException("Invalid NPC property count.");
        var previous = -1;
        for (var index = 0; index < count; index++)
        {
            var target = reader.ReadUInt16();
            var length = reader.ReadByte();
            if (target <= previous || target >= states.Count || length is < 2 or > 48)
                throw new FormatException("Invalid NPC property entry.");
            var payload = new PacketReader(reader.ReadBytes(length));
            var properties = WorldBodyProperties.Read(ref payload);
            if (payload.Remaining != 0 || properties.CrateHealth.HasValue)
                throw new FormatException("Invalid NPC property payload.");
            states[target].MapProperties = properties;
            previous = target;
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new FormatException("Trailing NPC properties.");
    }

    private void RemoveAdvancedNpcProxy(string id)
    {
        clientIdentities.Remove(id);
        clientStateBuffers.Remove(id);
        if (!clientNpcs.TryGetValue(id, out var proxy) || !proxy.NetworkCreated) return;
        clientNpcs.Remove(id);
        clientProxies.Remove(proxy);
        if (!ReferenceEquals(proxy.Body, null)) clientBodies.Remove(proxy.Body);
        RestoreProxy(proxy);
    }

    private NpcState ReadState(BinaryReader reader)
    {
        var id = ResolveWireId(reader.ReadUInt64());
        NpcIdentity identity;
        if (reader.ReadBoolean())
        {
            identity = new NpcIdentity
            {
                RootName = reader.ReadString(), CharacterName = reader.ReadString(), SpeciesName = reader.ReadString()
            };
            clientIdentities[id] = identity;
        }
        else clientIdentities.TryGetValue(id, out identity);
        NpcState state;
        if (!clientStateBuffers.TryGetValue(id, out state))
        {
            state = new NpcState { Id = id };
            clientStateBuffers[id] = state;
        }
        state.RootName = identity == null ? "" : identity.RootName;
        state.MapProperties = null;
        state.CharacterName = identity == null ? "" : identity.CharacterName;
        state.SpeciesName = identity == null ? "" : identity.SpeciesName;
        state.Active = reader.ReadBoolean();
        state.IsRight = reader.ReadBoolean();
        state.CurrentState = reader.ReadInt32();
        state.ControlState = reader.ReadInt32();
        state.Health = reader.ReadSingle();
        state.Stamina = reader.ReadSingle();
        state.IsAlive = reader.ReadBoolean();
        state.Grounded = reader.ReadBoolean();
        state.IsInWater = reader.ReadBoolean();
        state.NoLegs = reader.ReadBoolean();
        state.DeHeaded = reader.ReadBoolean();
        state.BurnIntensity = reader.ReadSingle();
        state.Alertness = reader.ReadSingle();
        var deathObjectCount = reader.ReadUInt16();
        EnsureArray(ref state.DeathObjects, deathObjectCount);
        for (var index = 0; index < deathObjectCount; index++) state.DeathObjects[index] = reader.ReadBoolean();
        state.Body = ReadPose(reader);
        state.Arms = ReadTransform(reader);
        var rigBodyCount = reader.ReadUInt16();
        EnsureArray(ref state.RigBodies, rigBodyCount);
        for (var index = 0; index < rigBodyCount; index++)
            state.RigBodies[index] = new RigPose { Id = reader.ReadUInt64(), Pose = ReadPose(reader) };
        var limbCount = reader.ReadUInt16();
        EnsureArray(ref state.Limbs, limbCount);
        for (var index = 0; index < limbCount; index++)
        {
            var pose = ReadLimbPose(reader, state.Body.Position);
            var visual = ReadLimbPose(reader, state.Body.Position);
            var flags = reader.ReadByte();
            state.Limbs[index] = new LimbState
            {
                Pose = pose, Visual = visual, Dismembered = (flags & 1) != 0, Burning = (flags & 2) != 0
            };
        }
        var tailBaseCount = reader.ReadUInt16();
        EnsureArray(ref state.TailBases, tailBaseCount);
        for (var index = 0; index < tailBaseCount; index++) state.TailBases[index] = ReadPose(reader);
        ReadTransforms(reader, ref state.Tails);
        state.Gun = ReadTransform(reader);
        state.GunAnimation = ReadTransform(reader);
        state.Weapon = ReadTransform(reader);
        state.WeaponSlot = reader.ReadInt32();
        state.WeaponAmmo = reader.ReadInt32();
        var weaponCount = reader.ReadUInt16();
        EnsureArray(ref state.Weapons, weaponCount);
        for (var index = 0; index < weaponCount; index++) state.Weapons[index] = reader.ReadUInt64();
        state.Laser = ReadLine(reader);
        state.HasVisuals = reader.ReadBoolean();
        if (state.HasVisuals)
        {
            state.Visuals = ReadVisuals(reader, state.Visuals);
            ReadFacialExpressions(reader, ref state.FacialExpressions);
        }
        return state;
    }

    private void ApplyStates(List<NpcState> states, bool fullSnapshot)
    {
        if (fullSnapshot)
            foreach (var proxy in clientProxies)
                if (proxy != null) proxy.NetworkVisible = false;
        var claimed = new HashSet<NpcProxy>();
        foreach (var state in states)
        {
            var proxyStarted = MultiplayerPerformance.StartPhase();
            var proxy = FindOrCreateProxy(state, claimed);
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcProxyLookup, proxyStarted);
            if (proxy == null) continue;
            claimed.Add(proxy);
            proxy.NetworkBound = true;
            proxy.NetworkVisible = state.Active;
            if (proxy.Root.activeSelf != state.Active) proxy.Root.SetActive(state.Active);
            if (!state.Active)
            {
                ApplyMapProperties(proxy, state);
                clientSkippedPoseWindow++;
                continue;
            }
            if (InitializeTailJoints(proxy)) FreezeProxy(proxy);
            if (!LoadDistanceSystem.IsNpcNearLocalPlayer(state.Body.Position))
            {
                clientPoseCulledWindow++;
                ApplyDistantState(proxy, state);
                ApplyMapProperties(proxy, state);
                continue;
            }
            try
            {
                clientFullPoseWindow++;
                var poseStarted = MultiplayerPerformance.StartPhase();
                ApplyState(proxy, state);
                ApplyMapProperties(proxy, state);
                proxy.PoseCulled = false;
                MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStatePose, poseStarted);
            }
            catch (Exception e)
            {
                GunsawMultiplayerPlugin.LogInfo("Could not apply NPC state " + state.Id + ": " + e.GetType().Name + ": " + e.Message);
            }
        }

        if (fullSnapshot)
            foreach (var proxy in clientProxies)
                if (!claimed.Contains(proxy) && proxy.Root != null && proxy.Root.activeSelf) proxy.Root.SetActive(false);
    }

    private static void ApplyMapProperties(NpcProxy proxy, NpcState state)
    {
        if (state.MapProperties != null && proxy.Body.rb != null)
            WorldReplication.Instance?.bodies.ApplyMapProperties(proxy.Body.rb, state.MapProperties, activationTarget: proxy.Root);
    }

    private NpcProxy FindOrCreateProxy(NpcState state, HashSet<NpcProxy> claimed)
    {
        NpcProxy exact;
        if (clientNpcs.TryGetValue(state.Id, out exact) && exact != null &&
            (exact.Body == null || exact.Root == null))
        {
            clientNpcs.Remove(state.Id);
            exact = null;
        }
        if (clientNpcs.TryGetValue(state.Id, out exact) && exact != null && !claimed.Contains(exact))
        {
            if (!HasIdentity(state)) return exact;
            if (DescriptorScore(exact, state) >= 0f)
                return exact;
            clientNpcs.Remove(state.Id);
            exact.NetworkId = state.Id + ":unmatched#" + exact.Body.GetInstanceID();
            clientNpcs[exact.NetworkId] = exact;
        }

        if (!HasIdentity(state)) return null;

        NpcProxy best = null;
        var bestScore = float.MinValue;
        foreach (var proxy in clientProxies)
        {
            if (proxy == null || proxy.NetworkBound || proxy.Body == null || proxy.Root == null || claimed.Contains(proxy)) continue;
            var typeScore = DescriptorScore(proxy, state);
            if (typeScore < 0f) continue;
            var distance = proxy.Body.rb == null ? 1000f : Vector2.Distance(proxy.Body.rb.position, state.Body.Position);
            var score = typeScore - distance;
            if (score <= bestScore) continue;
            bestScore = score;
            best = proxy;
        }
        if (best != null)
        {
            clientNpcs.Remove(best.NetworkId);
            best.NetworkId = state.Id;
            clientNpcs[state.Id] = best;
            return best;
        }

        var retryKey = state.RootName + "\n" + state.SpeciesName;
        float retryAt;
        if (prefabRetryAt.TryGetValue(retryKey, out retryAt) && Time.unscaledTime < retryAt) return null;
        var prefab = FindNpcPrefab(state, out var prefabPath);
        if (prefab == null)
        {
            prefabRetryAt[retryKey] = Time.unscaledTime + 2f;
            return null;
        }
        var root = Instantiate(prefab, state.Body.Position, Quaternion.Euler(0f, 0f, state.Body.Rotation));
        var body = FindMatchingBody(root, state);
        if (body == null)
        {
            prefabRetryAt[retryKey] = Time.unscaledTime + 2f;
            Destroy(root);
            return null;
        }
        var created = CreateProxy(state.Id, body, root, true, prefabPath);
        clientNpcs[state.Id] = created;
        clientBodies[body] = created;
        return created;
    }

    private static float DescriptorScore(NpcProxy proxy, NpcState state)
    {
        if (proxy == null || proxy.Body == null || proxy.Root == null) return -1f;
        var score = 0f;
        if (!string.IsNullOrEmpty(state.SpeciesName))
        {
            if (proxy.SpeciesName != state.SpeciesName) return -1f;
            score += 100f;
        }
        if (!string.IsNullOrEmpty(state.RootName))
        {
            if (proxy.RootName != state.RootName) return -1f;
            score += 500f;
        }
        return score > 0f ? score : -1f;
    }

    private static bool HasIdentity(NpcState state)
    {
        return !string.IsNullOrEmpty(state.RootName) || !string.IsNullOrEmpty(state.SpeciesName) ||
            !string.IsNullOrEmpty(state.CharacterName);
    }

    private static GameObject? FindNpcPrefab(NpcState state, out string? prefabPath)
    {
        prefabPath = null;
        var path = "Enemies/" + state.RootName;
        var direct = Resources.Load<GameObject>(path);
        if (direct == null)
        {
            path = state.RootName;
            direct = Resources.Load<GameObject>(path);
        }
        if (direct == null)
        {
            path = "Spawnables/" + state.RootName;
            direct = Resources.Load<GameObject>(path);
        }
        if (direct != null && FindMatchingBody(direct, state) is { } sourceBody)
        {
            if (NetworkAvatarManager.knownCharacterPrefabs.Contains(path) &&
                CleanCloneName(direct.name) == state.RootName && direct.GetComponentInChildren<BodyScript>(true) == sourceBody)
                prefabPath = path;
            return direct;
        }

        foreach (var candidate in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (candidate == null || candidate.scene.IsValid()) continue;
            if (CleanCloneName(candidate.name) != state.RootName) continue;
            if (FindMatchingBody(candidate, state) != null) return candidate;
        }
        return null;
    }

    private static BodyScript? FindMatchingBody(GameObject root, NpcState state)
    {
        foreach (var body in root.GetComponentsInChildren<BodyScript>(true))
        {
            if (!string.IsNullOrEmpty(state.SpeciesName) && body.speciesName != state.SpeciesName) continue;
            return body;
        }
        return null;
    }

    private NpcProxy CreateProxy(string id, BodyScript body, GameObject root, bool networkCreated, string? prefabPath = null)
    {
        if (body != null && (body.limbs == null || body.limbs.Count == 0))
        {
            try { body.WakeUp(); }
            catch (Exception e)
            {
                GunsawMultiplayerPlugin.LogInfo("Could not wake NPC proxy " + id + ": " + e.GetType().Name + ": " + e.Message);
            }
        }
        SawTuner.Apply(body, prefabPath);
        InitializeSeasonalHats(root);
        ClearWeaponBackShows(body);
        var proxy = new NpcProxy
        {
            NetworkId = id,
            Body = body,
            Root = root,
            RootName = CleanCloneName(root == null ? "" : root.name),
            SpeciesName = body == null ? "" : body.speciesName,
            NetworkCreated = networkCreated,
            OriginalRootActive = root.activeSelf,
        };
        clientProxies.Add(proxy);
        CacheDismembermentVisuals(proxy);
        CacheFireVisuals(proxy);
        CacheRigBodies(proxy);
        proxy.WeaponBackShows = body == null ? Array.Empty<WeaponBackShow>() : body.GetComponentsInChildren<WeaponBackShow>(true);
        proxy.AiControllers = root == null ? Array.Empty<AIScript>() : root.GetComponentsInChildren<AIScript>(true);
        proxy.TailJoints = root.GetComponentsInChildren<CustJoint>(true);
        foreach (var joint in proxy.TailJoints)
            foreach (var transform in joint.GetComponentsInChildren<Transform>(true))
                proxy.TailJointsByTransform[transform] = joint;
        proxy.DismemberedLimbs = new bool[body == null || body.limbs == null ? 0 : body.limbs.Count];
        proxy.SpriteRenderers = GetSpriteRenderers(root);
        proxy.ReplicatedSpriteRenderers = new bool[proxy.SpriteRenderers.Length];
        for (var index = 0; index < proxy.SpriteRenderers.Length; index++)
            proxy.ReplicatedSpriteRenderers[index] = !IsCoreNpcRenderer(proxy.SpriteRenderers[index]);
        proxy.Particles = GetParticles(root);
        proxy.Lights = GetLights(root);
        proxy.FacialExpressions = root == null ? Array.Empty<FacialExpression>() : root.GetComponentsInChildren<FacialExpression>(true);
        InitializeTailJoints(proxy);
        FreezeProxy(proxy);
        return proxy;
    }

    private static void FreezeProxy(NpcProxy proxy)
    {
        if (proxy.Root == null) return;
        proxy.PhysicsInterpolated = false;
        if (proxy.Marker == null)
        {
            proxy.Marker = proxy.Root.GetComponent<NpcNetworkReplica>();
            if (proxy.Marker == null) proxy.Marker = proxy.Root.AddComponent<NpcNetworkReplica>();
        }
        foreach (var behaviour in proxy.Root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null || behaviour is NpcNetworkReplica || behaviour is ScarfPhysics || behaviour is CustJoint ||
                behaviour is SusnessShow || behaviour is Chatter) continue;
            if (!proxy.Behaviours.ContainsKey(behaviour)) proxy.Behaviours.Add(behaviour, behaviour.enabled);
            behaviour.enabled = false;
        }
        foreach (var behaviour in proxy.Root.GetComponentsInChildren<Behaviour>(true))
        {
            if (behaviour == null) continue;
            var typeName = behaviour.GetType().Name;
            if (typeName != "Animator" && typeName != "AudioSource") continue;
            if (!proxy.OtherBehaviours.ContainsKey(behaviour))
                proxy.OtherBehaviours.Add(behaviour, behaviour.enabled);
            behaviour.enabled = false;
        }
        foreach (var body in proxy.Root.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (!proxy.RigidbodySettings.ContainsKey(body))
                proxy.RigidbodySettings.Add(body, new RigidbodySettings
                {
                    BodyType = body.bodyType,
                    Simulated = body.simulated,
                    Interpolation = body.interpolation
                });
            if (body.simulated) body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.None;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
        }
    }

    private void ApplyState(NpcProxy proxy, NpcState state)
    {
        proxy.PoseDirty = true;
        var coreStarted = MultiplayerPerformance.StartPhase();
        var body = proxy.Body;
        var hostReportedDeath = proxy.ReceivedFirstState && proxy.LastHostAlive && !state.IsAlive;
        body.characterName = state.CharacterName;
        body.speciesName = state.SpeciesName;
        var lifeChanged = body.isAlive != state.IsAlive;
        ApplyLifeTransition(body, state.IsAlive);
        if (lifeChanged) FreezeProxy(proxy);
        if (body.isRight != state.IsRight) body.SwitchDir(true);
        foreach (var joint in proxy.TailJoints)
            if (joint != null && joint.scaleObj != null && joint.transform.childCount > 0)
                TailScalePatch.SetTailScale(joint.transform.GetChild(0), new Vector3(1f, joint.scaleObj.localScale.x, 1f));
        body.CurrentState = (BodyScript.EntityState)state.CurrentState;
        body.controlState = (BodyScript.RagdollState)state.ControlState;
        body.health = state.Health;
        proxy.LastHostHealth = state.Health;
        proxy.LastHostAlive = state.IsAlive;
        body.stamina = state.Stamina;
        body.isAlive = state.IsAlive;
        body.grounded = state.Grounded;
        body.isInWater = state.IsInWater;
        body.noLegs = state.NoLegs;
        body.deHeaded = state.DeHeaded;
        body.burnIntensity = state.BurnIntensity;
        foreach (var ai in proxy.AiControllers)
            if (ai != null && ai.body == body) ai.susness = state.Alertness;
        if (body.limbMat != null) body.limbMat.SetFloat("BurnIntensity", state.BurnIntensity);
        var destroyOnDeath = body.destroyOnDeath;
        for (var index = 0; index < state.DeathObjects.Length && index < destroyOnDeath.Count; index++)
        {
            var item = destroyOnDeath[index];
            if (item != null && item.activeSelf != state.DeathObjects[index]) item.SetActive(state.DeathObjects[index]);
        }
        SetTarget(proxy, body.rb, state.Body);
        SetTransformTarget(proxy, body.Arms, state.Arms);
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateCore, coreStarted);
        var rigStarted = MultiplayerPerformance.StartPhase();
        foreach (var rigState in state.RigBodies)
        {
            Rigidbody2D rigBody;
            if (proxy.RigBodies.TryGetValue(rigState.Id, out rigBody) && rigBody != null)
            {
                SetTarget(proxy, rigBody, rigState.Pose);
            }
        }
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateRig, rigStarted);

        var limbsStarted = MultiplayerPerformance.StartPhase();
        var limbs = body.limbs;
        for (var index = 0; index < state.Limbs.Length; index++)
        {
            if (index >= limbs.Count) continue;
            var limb = limbs[index];
            if (limb == null) continue;
            SetTransformTarget(proxy, limb.transform, state.IsAlive ? state.Limbs[index].Visual : state.Limbs[index].Pose);
            var dismembered = state.Limbs[index].Dismembered;
            if (limb.dismembered != dismembered) limb.dismembered = dismembered;
            if (index >= proxy.DismemberedLimbs.Length || proxy.DismemberedLimbs[index] != dismembered)
            {
                if (index < proxy.DismemberedLimbs.Length) proxy.DismemberedLimbs[index] = dismembered;
                proxy.DismembermentDirty = true;
            }
            SetRemoteFire(proxy, index, limb, state.Limbs[index].Burning);
        }
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateLimbs, limbsStarted);

        var tailsStarted = MultiplayerPerformance.StartPhase();
        var tailBases = body.tailBases;
        for (var index = 0; index < state.TailBases.Length && index < tailBases.Count; index++)
        {
            var tailBase = tailBases[index];
            if (tailBase != null)
            {
                SetTarget(proxy, tailBase, state.TailBases[index]);
            }
        }
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateTails, tailsStarted);
        var transformsStarted = MultiplayerPerformance.StartPhase();
        SetTransformTargets(proxy, body.tails, state.Tails);
        SetTransformTarget(proxy, body.gunTransform, state.Gun);
        SetTransformTarget(proxy, body.gunAnimTransform, state.GunAnimation);
        ApplyWeapon(proxy, state);
        if (state.WeaponSlot >= 0)
            SetTransformTarget(proxy, body.weapon == null ? null : body.weapon.transform, state.Weapon);
        ApplyLine(state.Laser, body.wepLaserLine, body.wepLaser);
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcStateTransforms, transformsStarted);
        var visualsStarted = MultiplayerPerformance.StartPhase();
        if (state.HasVisuals)
        {
            ApplyVisuals(proxy, state.Visuals);
            ApplyFacialExpressions(proxy.FacialExpressions, state.FacialExpressions);
            proxy.FacialExpressionStates = state.FacialExpressions;
        }
        if (proxy.DismembermentDirty)
        {
            ApplyDismembermentVisuals(proxy);
            proxy.DismembermentDirty = false;
        }
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcVisuals, visualsStarted);
        proxy.ReceivedFirstState = true;
        if (hostReportedDeath && MissionManager.main != null)
            MissionManager.main.EnemyKilled();
    }

    private static void ApplyLifeTransition(BodyScript body, bool hostAlive)
    {
        if (hostAlive)
        {
            if (!body.isAlive)
            {
                body.health = Mathf.Max(1f, body.maxHealth);
                body.CurrentState = 0;
                body.controlState = 0;
                body.isAlive = true;
                body.WakeUp();
            }
            return;
        }
        if (!body.isAlive) return;
        var wasPlayer = body.isPlayer;
        body.isPlayer = true;
        body.dropWeapon = false;
        ApplyingAuthoritativeDeath = true;
        try { body.Death(); }
        finally
        {
            ApplyingAuthoritativeDeath = false;
            body.isPlayer = wasPlayer;
            body.dropWeapon = false;
        }
    }

    internal static bool IsClientProxy(BodyScript body)
    {
        return MultiplayerSession.IsConnected && !MultiplayerSession.IsHost && Instance != null &&
            body != null && Instance.clientBodies.ContainsKey(body);
    }

    internal static void OnTailInitialized(CustJoint joint)
    {
        var body = joint.transConnect == null ? null : joint.transConnect.GetComponentInParent<BodyScript>();
        if (body == null || body.isPlayer || !IsClientProxy(body)) return;
        var proxy = Instance.clientBodies[body];
        CacheRigBodies(proxy);
        FreezeProxy(proxy);
    }

    private static bool InitializeTailJoints(NpcProxy proxy)
    {
        var initialized = false;
        foreach (var joint in proxy.TailJoints)
        {
            if (joint == null || !joint.enabled || !joint.gameObject.activeInHierarchy || joint.rb != null) continue;
            joint.Start();
            initialized = true;
        }
        if (initialized) CacheRigBodies(proxy);
        return initialized;
    }

    internal static void PrepareAuthoritativeNpcDeath(BodyScript body)
    {
        if (!MultiplayerSession.IsHosting || body == null || body.isPlayer || !body.isAlive ||
            body.weapon == null || body.unarmed) return;
        body.dropWeapon = true;
    }

    internal static void TryGrabClientCorpse(LevitatorScript levitator)
    {
        if (MultiplayerSession.IsHost || Instance == null || levitator == null ||
            levitator.currentlyLevitating != null || levitator.refBody == null) return;
        var camera = Camera.main;
        if (camera == null) return;
        var origin = (Vector2)levitator.refBody.transform.position;
        var mouse = (Vector2)camera.ScreenToWorldPoint(Input.mousePosition);
        foreach (var hit in PropHuntTelekinesisRaycastPatch.ExcludeSelf(Physics2D.LinecastAll(origin, mouse), levitator))
        {
            var collider = hit.collider;
            if (collider == null || collider.GetComponentInParent<BodyScript>() == levitator.refBody ||
                collider.gameObject.layer == LayerMask.NameToLayer("Cosmetic")) continue;
            var body = collider.GetComponentInParent<BodyScript>();
            NpcProxy proxy;
            if (body != null && Instance.clientBodies.TryGetValue(body, out proxy) && proxy != null &&
                proxy.ReceivedFirstState && !proxy.LastHostAlive)
            {
                var rigidbody = hit.rigidbody == null ? collider.attachedRigidbody : hit.rigidbody;
                if (rigidbody == null) return;
                levitator.currentlyLevitating = rigidbody;
                levitator.point = hit.point;
                levitator.localGrabPoint = rigidbody.transform.InverseTransformPoint(hit.point);
                return;
            }
            if (!collider.isTrigger) break;
        }
    }

    internal static void QueueClientCorpseGrab(LevitatorScript levitator)
    {
        if (MultiplayerSession.IsHost || Instance == null || levitator == null) return;
        var rigidbody = levitator.currentlyLevitating;
        if (rigidbody == null) return;
        var body = rigidbody.GetComponentInParent<BodyScript>();
        NpcProxy proxy;
        if (body == null) return;
        if (!Instance.clientBodies.TryGetValue(body, out proxy) || proxy == null) return;
        if (!proxy.ReceivedFirstState || proxy.LastHostAlive) return;
        ulong rigId = 0;
        var found = false;
        foreach (var pair in proxy.RigBodies)
            if (pair.Value == rigidbody) { rigId = pair.Key; found = true; break; }

        if (!found) rigId = RigId(NpcRoot(proxy.Body).transform, rigidbody);

        MultiplayerSession.Send(new NpcGrabPacket(
            Instance.WireId(proxy.NetworkId), rigId,
            levitator.point.x, levitator.point.y,
            levitator.localGrabPoint.x, levitator.localGrabPoint.y), 1);
    }

    internal static void QueueClientCorpseImpulse(Rigidbody2D rigidbody, Vector2 force, Vector2 point, ForceMode2D mode)
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHost || Instance == null || rigidbody == null ||
            PlayerScript.player == null || NetworkAvatarManager.currentShooter != PlayerScript.player.bodyScript) return;
        var body = rigidbody.GetComponentInParent<BodyScript>();
        if (body == null || !Instance.clientBodies.TryGetValue(body, out var proxy) || proxy == null ||
            !proxy.ReceivedFirstState || proxy.LastHostAlive) return;
        var localPoint = rigidbody.transform.InverseTransformPoint(point);
        var impulse = mode == ForceMode2D.Impulse ? force : force * Time.fixedDeltaTime;
        MultiplayerSession.Send(new NpcImpulsePacket(Instance.WireId(proxy.NetworkId),
            RigId(NpcRoot(body).transform, rigidbody), impulse.x, impulse.y, localPoint.x, localPoint.y), 1);
    }

    private void ApplyClientImpulse(ushort peerId, NpcImpulsePacket packet)
    {
        var force = new Vector2(packet.ForceX, packet.ForceY);
        var localPoint = new Vector2(packet.LocalPointX, packet.LocalPointY);
        if (float.IsNaN(force.x) || float.IsNaN(force.y) || float.IsInfinity(force.x) || float.IsInfinity(force.y) ||
            float.IsNaN(localPoint.x) || float.IsNaN(localPoint.y) || float.IsInfinity(localPoint.x) ||
            float.IsInfinity(localPoint.y)) return;
        var remotePlayer = NetworkAvatarManager.RemoteBodyForPeer(peerId);
        if (remotePlayer == null || !remotePlayer.isAlive ||
            !hostNpcs.TryGetValue(ResolveWireId(packet.NpcId), out var body) || body == null || body.isAlive) return;
        var root = NpcRoot(body);
        foreach (var target in root.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (RigId(root.transform, target) != packet.RigidBodyId) continue;
            target.simulated = true;
            target.bodyType = RigidbodyType2D.Dynamic;
            target.AddForceAtPosition(Vector2.ClampMagnitude(force, 1000f),
                target.transform.TransformPoint(localPoint), ForceMode2D.Impulse);
            return;
        }
    }

    internal static bool HandleClientDamaged(BodyScript body, bool critical)
    {
        if (!IsClientProxy(body)) return false;
        NpcProxy proxy;
        if (!Instance.clientBodies.TryGetValue(body, out proxy) || proxy == null) return false;
        if (!proxy.ReceivedFirstState)
        {
            body.isAlive = true;
            return true;
        }
        var amount = Mathf.Clamp(proxy.LastHostHealth - body.health, 0f, 1000f);
        body.health = proxy.LastHostHealth;
        body.isAlive = proxy.LastHostAlive;

        if (NetworkAvatarManager.ShouldCancelExplosionDamage())
            return true;

        if (amount > 0.001f)
        {
            ScoreboardSystem.RecordLocalDamageDealt(amount);
            Instance.SendClientDamage(proxy.NetworkId, amount, critical);
        }
        return true;
    }

    internal static bool HandleClientDeath(BodyScript body)
    {
        if (ApplyingAuthoritativeDeath || !IsClientProxy(body)) return false;
        NpcProxy proxy;
        if (!Instance.clientBodies.TryGetValue(body, out proxy) || proxy == null) return false;
        if (!proxy.ReceivedFirstState)
        {
            body.isAlive = true;
            return true;
        }
        body.health = proxy.LastHostHealth;
        body.isAlive = proxy.LastHostAlive;
        Instance.SendClientDamage(proxy.NetworkId, Mathf.Max(1f, proxy.LastHostHealth + 1f), true);
        return true;
    }

    private void SendClientDamage(string id, float amount, bool critical)
    {
        if (MultiplayerSession.IsHost) return;
        var shooter = PlayerScript.player?.bodyScript;
        var weapon = shooter != null ? NetworkAvatarManager.ActiveWeaponName(shooter) : "";
        MultiplayerSession.Send(new NpcDamagePacket(WireId(id), amount, critical, NetworkAvatarManager.IsRozaShot,
            AdvancedPlayerActionPacket.IsShortName(weapon) ? weapon : null, MultiplayerSession.CurrentSceneEpoch), 1);
    }

    internal static bool BlockClientWeaponDrop(BodyScript body)
    {
        return IsClientProxy(body);
    }

    internal static ulong ClientNpcId(BodyScript body) =>
        Instance != null && Instance.clientBodies.TryGetValue(body, out var proxy) && proxy.ReceivedFirstState ? Instance.WireId(proxy.NetworkId) : 0;

    internal static BodyScript HostNpcForId(ulong id) =>
        MultiplayerSession.IsHost && Instance != null && Instance.hostNpcs.TryGetValue(Instance.ResolveWireId(id), out var body) ? body : null;

    internal static ulong GetNpcId(BodyScript body)
    {
        var instance = Instance;
        if (body == null || instance == null || instance.activeSceneHandle != SceneManager.GetActiveScene().handle)
            return 0;
        if (MultiplayerSession.IsHost)
            return IsHostNpc(body) ? instance.WireId(instance.hostIds[body]) : 0;
        return ClientNpcId(body);
    }

    internal static BodyScript? GetNpcBody(ulong id)
    {
        var instance = Instance;
        if (id == 0 || instance == null || instance.activeSceneHandle != SceneManager.GetActiveScene().handle)
            return null;
        if (MultiplayerSession.IsHost) return HostNpcForId(id);
        return instance.clientNpcs.TryGetValue(instance.ResolveWireId(id), out var proxy) && proxy.ReceivedFirstState
            ? proxy.Body : null;
    }

    private void ApplyClientDamage(ushort peerId, NpcDamagePacket packet)
    {
        if (packet.Weapon != null && packet.Epoch != MultiplayerSession.CurrentSceneEpoch) return;
        var id = ResolveWireId(packet.NpcId);
        var amount = Mathf.Clamp(packet.Amount, 0f, 1000f);
        BodyScript body;
        if (!(amount > 0f) || !hostNpcs.TryGetValue(id, out body) || body == null || !body.isAlive) return;
        body.health -= amount;
        var source = NetworkAvatarManager.RemoteBodyForPeer(peerId);
        if (source != null) NetworkAvatarManager.RecordDamageSource(body, source, packet.Weapon ?? "");
        body.Damaged(packet.Critical);
        if (source != null && packet.Weapon is string weapon) LogicTickService.PublishWeaponHit(peerId, body, weapon);
        if (packet.IsRozaShot && body.temporarySlowdown < 0.5f)
            body.temporarySlowdown = 0.5f;
    }

    private void ApplyClientGrab(ushort peerId, NpcGrabPacket packet)
    {
        var id = ResolveWireId(packet.NpcId);
        var rigId = packet.RigidBodyId;
        var point = new Vector2(packet.PointX, packet.PointY);
        var localPoint = new Vector2(packet.LocalPointX, packet.LocalPointY);
        if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsInfinity(point.x) ||
            float.IsInfinity(point.y) || float.IsNaN(localPoint.x) || float.IsNaN(localPoint.y) ||
            float.IsInfinity(localPoint.x) || float.IsInfinity(localPoint.y)) return;
       
        var remotePlayer = NetworkAvatarManager.RemoteBodyForPeer(peerId);
       
        if (!hostNpcs.TryGetValue(id, out var body) || body == null || body.isAlive || remotePlayer == null || !remotePlayer.isAlive)
            return;
        
        Rigidbody2D target = null;
        var root = NpcRoot(body);
        foreach (var candidate in root.GetComponentsInChildren<Rigidbody2D>(true))
            if (RigId(root.transform, candidate) == rigId)
            {
                target = candidate;
                break;
            }
        
        if (target == null)
            return;
        target.simulated = true;
        target.bodyType = RigidbodyType2D.Dynamic;
        var force = point - target.position;
        if (force.magnitude > 5f) force = force.normalized * 5f;
        target.AddForceAtPosition(force * 100f, target.transform.TransformPoint(localPoint));
        target.angularVelocity *= 0.96f;
    }

    private static void ApplyWeapon(NpcProxy proxy, NpcState state)
    {
        var body = proxy.Body;
        var inventoryChanged = !SameWeapons(proxy.AppliedWeapons, state.Weapons);
        if (inventoryChanged)
        {
            var weapons = body.weapons;
            while (weapons.Count < state.Weapons.Length) weapons.Add(null);
            while (weapons.Count > state.Weapons.Length) weapons.RemoveAt(weapons.Count - 1);
            var resolved = true;
            for (var index = 0; index < state.Weapons.Length; index++)
            {
                var preset = WeaponPresetProvider.FindWeaponPresetByNameHash(state.Weapons[index]);
                if (preset != null || state.Weapons[index] == 0UL) weapons[index] = preset;
                else resolved = false;
            }
            if (resolved) proxy.AppliedWeapons = (ulong[])state.Weapons.Clone();
            proxy.AppliedWeapon = -2;
        }

        var slotChanged = proxy.AppliedWeapon != state.WeaponSlot;
        var currentWeapons = body.weapons;
        if (state.WeaponSlot >= 0 && state.WeaponSlot < currentWeapons.Count && currentWeapons[state.WeaponSlot] != null && proxy.AppliedWeapon != state.WeaponSlot)
        {
            try
            {
                ApplyProxyWeaponSlot(body, state);
                proxy.AppliedWeapon = state.WeaponSlot;
            }
            catch (Exception e)
            {
                proxy.AppliedWeapon = -2;
                GunsawMultiplayerPlugin.LogInfo($"Failed to apply NPC weapon: {e}");
            }
            FreezeProxy(proxy);
        }
        else if (state.WeaponSlot < 0 && proxy.AppliedWeapon != -1)
        {
            try
            {
                ApplyProxyUnarmed(body);
                proxy.AppliedWeapon = -1;
            }
            catch (Exception e)
            {
                proxy.AppliedWeapon = -2;
                GunsawMultiplayerPlugin.LogInfo($"Failed to apply NPC weapon: {e}");
            }
            FreezeProxy(proxy);
        }
        if (body.weapon != null) body.weapon.ammo = state.WeaponAmmo;
        if (inventoryChanged || slotChanged) ApplyWeaponBackShows(proxy);
    }

    private static bool SameWeapons(ulong[] left, ulong[] right)
    {
        if (left == right) return true;
        if (left == null || right == null || left.Length != right.Length) return false;
        for (var index = 0; index < left.Length; index++) if (left[index] != right[index]) return false;
        return true;
    }

    private static void ApplyProxyWeaponSlot(BodyScript body, NpcState state)
    {
        var weapon = body.weapon;
        if (weapon == null || weapon.dismembered) return;
        var weapons = body.weapons;
        var preset = state.WeaponSlot >= 0 && state.WeaponSlot < weapons.Count ? weapons[state.WeaponSlot] : null;
        if (preset == null) return;
        body.currentWeapon = state.WeaponSlot;
        weapon.stats = preset;
        weapon.ammo = state.WeaponAmmo;
        var renderer = weapon.GetComponent<SpriteRenderer>();
        if (renderer != null) renderer.sprite = preset.sprite;
        body.unarmed = false;
        var laser = body.wepLaser;
        if (preset.hasLaser)
        {
            if (laser == null)
            {
                var laserPrefab = Resources.Load<GameObject>("Spawnables/WeaponLaser");
                if (laserPrefab == null) return;
                laser = Instantiate(laserPrefab, weapon.transform);
                laser.transform.localScale = Vector3.one;
                body.wepLaser = laser;
                body.wepLaserLine = laser.GetComponent<LineRenderer>();
            }
            laser.transform.localPosition = preset.barrelPosition;
        }
        else if (laser != null)
        {
            Destroy(laser);
            body.wepLaser = null;
            body.wepLaserLine = null;
        }
    }

    private static void ApplyProxyUnarmed(BodyScript body)
    {
        var weapon = body.weapon;
        if (weapon != null)
        {
            var renderer = weapon.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.sprite = null;
            if (GameManager.main != null) weapon.stats = GameManager.main.unarmedWep;
            weapon.ammo = 0;
        }
        body.currentWeapon = -1;
        body.unarmed = true;
        if (body.wepLaser != null) Destroy(body.wepLaser);
        body.wepLaser = null;
        body.wepLaserLine = null;
    }

    private static void SetTarget(NpcProxy proxy, Rigidbody2D body, Pose pose)
    {
        if (body != null) SetTransformTarget(proxy, body.transform, pose);
    }

    private static void ApplyDistantState(NpcProxy proxy, NpcState state)
    {
        var body = proxy.Body;
        if (body == null || body.rb == null) return;
        proxy.BodyTargets.Clear();
        var origin = body.rb.position;
        var angle = Mathf.DeltaAngle(body.rb.rotation, state.Body.Rotation);
        var rotation = Quaternion.Euler(0f, 0f, angle);
        foreach (var rigidbody in proxy.RigidbodySettings.Keys)
        {
            if (rigidbody == null) continue;
            proxy.BodyTargets[rigidbody] = new Pose
            {
                Position = state.Body.Position + (Vector2)(rotation * (rigidbody.position - origin)),
                Rotation = rigidbody.rotation + angle
            };
        }
        foreach (var pair in proxy.BodyTargets)
        {
            pair.Key.interpolation = RigidbodyInterpolation2D.None;
            pair.Key.position = pair.Value.Position;
            pair.Key.rotation = pair.Value.Rotation;
        }
        proxy.BodyTargets.Clear();
        proxy.TransformTargets.Clear();
        proxy.PoseCulled = true;
        proxy.PhysicsInterpolated = false;
    }

    private static void SetTransformTargets(NpcProxy proxy, Transform[] transforms, Pose[] states)
    {
        for (var index = 0; index < states.Length && index < transforms.Length; index++)
            SetTransformTarget(proxy, transforms[index], states[index]);
    }

    private static void SetTransformTarget(NpcProxy proxy, Transform transform, Pose state)
    {
        if (transform == null) return;
        TrackTransformOrder(proxy, transform);
        TransformTarget previous;
        var hasPrevious = proxy.TransformTargets.TryGetValue(transform, out previous);
        if (hasPrevious && SamePose(previous.Target, state)) return;
        var rigidbody = hasPrevious ? previous.Body : transform.GetComponent<Rigidbody2D>();
        var from = new Pose
        {
            Position = transform.position,
            Rotation = transform.eulerAngles.z
        };
        if (hasPrevious)
        {
            var amount = proxy.RenderVisible ? Mathf.Clamp01((Time.unscaledTime - previous.StartedAt) / SnapshotInterval) : 1f;
            from.Position = Vector2.Lerp(previous.From.Position, previous.Target.Position, amount);
            from.Rotation = Mathf.LerpAngle(previous.From.Rotation, previous.Target.Rotation, amount);
        }
        if (!proxy.ReceivedFirstState || proxy.PoseCulled)
        {
            if (rigidbody != null)
            {
                rigidbody.position = state.Position;
                rigidbody.rotation = state.Rotation;
            }
            transform.position = state.Position;
            transform.rotation = Quaternion.Euler(0f, 0f, state.Rotation);
            from = state;
        }
        proxy.TransformTargets[transform] = new TransformTarget
        {
            Body = rigidbody,
            Hinge = hasPrevious ? previous.Hinge : transform.GetComponent<HingeJoint2D>(),
            Target = state,
            From = from,
            StartedAt = Time.unscaledTime
        };
    }

    private static void TrackTransformOrder(NpcProxy proxy, Transform transform)
    {
        var parent = transform.parent;
        TransformOrder previous;
        if (proxy.TransformOrderByTransform.TryGetValue(transform, out previous))
        {
            if (previous.Parent == parent) return;
            foreach (var tracked in proxy.OrderedTransformTargets)
            {
                if (tracked == null) continue;
                proxy.TransformOrderByTransform[tracked] = new TransformOrder
                {
                    Parent = tracked.parent,
                    Depth = TransformTargetDepth(proxy, tracked)
                };
            }
            proxy.OrderedTransformTargets.Sort((left, right) =>
                proxy.TransformOrderByTransform[left].Depth.CompareTo(proxy.TransformOrderByTransform[right].Depth));
            return;
        }

        var depth = TransformTargetDepth(proxy, transform);
        var index = proxy.OrderedTransformTargets.Count;
        while (index > 0 && proxy.TransformOrderByTransform[proxy.OrderedTransformTargets[index - 1]].Depth > depth)
            index--;
        proxy.OrderedTransformTargets.Insert(index, transform);
        proxy.TransformOrderByTransform[transform] = new TransformOrder { Parent = parent, Depth = depth };
    }

    private static int TransformTargetDepth(NpcProxy proxy, Transform transform)
    {
        var depth = NetworkAvatarUtilities.TransformDepth(transform);
        if (proxy.TailJointsByTransform.TryGetValue(transform, out var joint) && joint != null && joint.transConnect != null)
            depth += NetworkAvatarUtilities.TransformDepth(joint.transConnect);
        return depth;
    }

    private static bool SamePose(Pose left, Pose right)
    {
        return left.Position == right.Position && Mathf.Approximately(left.Rotation, right.Rotation);
    }

    private void InterpolateClientNpc(NpcProxy proxy)
    {
        if (proxy == null || proxy.LastVisualInterpolationFrame == Time.frameCount)
            return;

        proxy.LastVisualInterpolationFrame = Time.frameCount;

        if (proxy.Root == null || !proxy.Root.activeInHierarchy || proxy.Body == null || proxy.TransformTargets.Count == 0)
            return;

        if (!LoadDistanceSystem.IsNpcNearLocalPlayer(proxy.Body.transform.position))
            return;

        var visible = proxy.RenderVisible;
        if (proxy.PoseDirty)
        {
            visible = false;
            foreach (var renderer in proxy.SpriteRenderers)
                if (renderer != null && renderer.isVisible) { visible = true; break; }
            proxy.RenderVisible = visible;
        }
        if (!visible && !proxy.PoseDirty) return;
        proxy.PoseDirty = false;
        var interpolationChanged = visible != proxy.PhysicsInterpolated;

        var now = Time.unscaledTime;
        var transformsStarted = MultiplayerPerformance.StartPhase();
        if (!visible)
        {
            foreach (var pair in proxy.TransformTargets)
            {
                var body = pair.Value.Body;
                if (body == null) continue;
                if (interpolationChanged) body.interpolation = RigidbodyInterpolation2D.None;
                body.MovePosition(pair.Value.Target.Position);
                body.MoveRotation(pair.Value.Target.Rotation);
            }
            proxy.PhysicsInterpolated = false;
            MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcInterpolateBodies, transformsStarted);
            return;
        }

        for (var index = 0; index < proxy.OrderedTransformTargets.Count; index++)
        {
            var transform = proxy.OrderedTransformTargets[index];
            if (transform == null)
            {
                proxy.OrderedTransformTargets.RemoveAt(index--);
                proxy.TransformOrderByTransform.Remove(transform);
                proxy.TransformTargets.Remove(transform);
                continue;
            }
            TransformTarget target;
            if (!proxy.TransformTargets.TryGetValue(transform, out target)) continue;
            var amount = Mathf.Clamp01((now - target.StartedAt) / SnapshotInterval);
            var position = Vector2.Lerp(target.From.Position, target.Target.Position, amount);
            var rotation = Mathf.LerpAngle(target.From.Rotation, target.Target.Rotation, amount);
            var isTail = proxy.TailJointsByTransform.TryGetValue(transform, out var tailJoint);
            if (target.Body != null && target.Body.simulated && target.Body.gameObject.activeInHierarchy && !isTail)
            {
                if (interpolationChanged)
                    target.Body.interpolation = RigidbodyInterpolation2D.Interpolate;
                target.Body.MovePosition(position);
                target.Body.MoveRotation(rotation);
            }
            else
            {
                if (isTail && target.Body != null && target.Body.interpolation != RigidbodyInterpolation2D.None)
                    target.Body.interpolation = RigidbodyInterpolation2D.None;
                
                var parent = isTail && tailJoint != null ? tailJoint.transConnect : transform.parent;
                var parentTarget = default(TransformTarget);
                while (parent != null && !proxy.TransformTargets.TryGetValue(parent, out parentTarget))
                    parent = isTail ? null : parent.parent;
                if (parent != null)
                {
                    var parentAmount = Mathf.Clamp01((now - parentTarget.StartedAt) / SnapshotInterval);
                    var parentPosition = Vector2.Lerp(parentTarget.From.Position, parentTarget.Target.Position, parentAmount);
                    var parentRotation = Mathf.LerpAngle(parentTarget.From.Rotation, parentTarget.Target.Rotation, parentAmount);
                    var offset = Mathf.DeltaAngle(parentRotation, parent.eulerAngles.z);
                    position = (Vector2) parent.position + (Vector2)(Quaternion.Euler(0f, 0f, offset) * (position - parentPosition));
                    if (!isTail) 
                        rotation += offset;
                }
                
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
                var hinge = target.Hinge;
                
                if (isTail && hinge != null && hinge.enabled && hinge.connectedBody != null)
                    transform.position = hinge.connectedBody.transform.TransformPoint(hinge.connectedAnchor) - transform.TransformVector(hinge.anchor);
            }
        }
        proxy.PhysicsInterpolated = true;
        MultiplayerPerformance.AddPhase(MultiplayerPerformancePhase.NpcInterpolateTransforms, transformsStarted);
    }

    private static void CacheFireVisuals(NpcProxy proxy)
    {
        var limbs = proxy.Body.limbs;
        for (var index = 0; index < limbs.Count; index++)
        {
            var limb = limbs[index];
            if (limb == null) continue;
            foreach (var fire in limb.GetComponentsInChildren<FireScript>(true))
            {
                if (fire.GetComponentInParent<LimbScript>() != limb) continue;
                proxy.FireVisuals[index] = fire.gameObject;
                proxy.OriginalFireActive[fire.gameObject] = fire.gameObject.activeSelf;
                break;
            }
        }
    }

    private static bool IsBurning(FireScript fire)
    {
        return fire != null && fire.gameObject.activeInHierarchy;
    }

    private static void SetRemoteFire(NpcProxy proxy, int limbIndex, LimbScript limb, bool burning)
    {
        GameObject visual;
        proxy.FireVisuals.TryGetValue(limbIndex, out visual);
        if (!burning)
        {
            if (visual != null && visual.activeSelf) visual.SetActive(false);
            return;
        }
        if (visual == null)
        {
            var prefab = Resources.Load<GameObject>("Spawnables/FireParticle");
            if (prefab == null) return;
            visual = Instantiate(prefab, limb.transform.position, Quaternion.identity);
            visual.name = "MP NPC Fire";
            visual.transform.SetParent(limb.transform, true);
            proxy.FireVisuals[limbIndex] = visual;
            proxy.OwnedFireVisuals.Add(visual);
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            foreach (var behaviour in visual.GetComponentsInChildren<Behaviour>(true))
                if (behaviour.GetType().Name == "AudioSource") behaviour.enabled = false;
        }
        if (!visual.activeSelf) visual.SetActive(true);
    }

    private static void CacheDismembermentVisuals(NpcProxy proxy)
    {
        foreach (var limb in proxy.Body.limbs)
            if (limb != null && limb.limbType == 1)
                proxy.OriginalLimbParents[limb.transform] = limb.transform.parent;
        proxy.DismemberManagers = proxy.Body.GetComponentsInChildren<DismemberManager>(true);
        foreach (var manager in proxy.DismemberManagers)
        {
            if (manager.dismemberJoint != null)
                foreach (var joint in manager.dismemberJoint)
                    if (joint != null && !proxy.OriginalJointStates.ContainsKey(joint))
                        proxy.OriginalJointStates.Add(joint, joint.enabled);
            if (manager.dismemberRender == null) continue;
            foreach (var renderer in manager.dismemberRender)
                if (renderer != null && !proxy.OriginalDismemberSprites.ContainsKey(renderer))
                    proxy.OriginalDismemberSprites.Add(renderer, renderer.sprite);
        }
    }

    private static void ApplyDismembermentVisuals(NpcProxy proxy)
    {
        foreach (var limb in proxy.Body.limbs)
        {
            if (limb == null || !proxy.OriginalLimbParents.TryGetValue(limb.transform, out var originalParent)) continue;
            var parent = limb.dismembered ? proxy.Body.transform.parent : originalParent;
            if (limb.transform.parent == parent) continue;
            limb.transform.SetParent(parent, true);
            TrackTransformOrder(proxy, limb.transform);
        }
        foreach (var pair in proxy.OriginalDismemberSprites)
            if (pair.Key != null) pair.Key.sprite = pair.Value;
        foreach (var pair in proxy.OriginalJointStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (var manager in proxy.DismemberManagers)
        {
            var triggered = false;
            if (manager.dismemberLimbs != null)
                foreach (var limb in manager.dismemberLimbs)
                    if (limb != null && limb.dismembered) { triggered = true; break; }
            if (!triggered)
            {
                proxy.DisplayedDismembermentEffects.Remove(manager.GetInstanceID());
                continue;
            }
            if (proxy.DisplayedDismembermentEffects.Add(manager.GetInstanceID()) && proxy.ReceivedFirstState)
                NetworkAvatarReplication.SpawnRemoteDismembermentEffects(proxy.Body, manager);
           
            if (manager.dismemberJoint != null)
                foreach (var joint in manager.dismemberJoint)
                    if (joint != null) joint.enabled = false;
            if (manager.dismemberRender == null || manager.dismemberSprites == null) continue;
            var count = Mathf.Min(manager.dismemberRender.Length, manager.dismemberSprites.Length);
            for (var index = 0; index < count; index++)
                if (manager.dismemberRender[index] != null)
                    manager.dismemberRender[index].sprite = manager.dismemberSprites[index];
        }
    }

    private void ResetReplication(bool restoreClient)
    {
        if (restoreClient)
            foreach (var proxy in clientProxies) RestoreProxy(proxy);
        hostIds.Clear();
        registeredBodies.Clear();
        pendingBodies.Clear();
        bodyRegistryReady = false;
        hostNpcs.Clear();
        foreach (var layout in hostLayouts.Values) layout.Dispose();
        hostLayouts.Clear();
        npcRoots.Clear();
        clientNpcs.Clear();
        clientStateBuffers.Clear();
        decodedStates.Clear();
        clientBodies.Clear();
        clientProxies.Clear();
        advancedNpcRemovals.Clear();
        pendingAdvancedNpcRemovals.Clear();
        prefabRetryAt.Clear();
        receivedSequence = -1;
        nextSnapshot = 0f;
        nextFullSnapshot = 0f;
        nextDiscovery = 0f;
        lastSentStates.Clear();
        foreach (var scratch in stateScratch.Values) scratch.Dispose();
        stateScratch.Clear();
        lastChangedNpcAt.Clear();
        nextActivitySample = 0f;
        sentPacketsWindow = sentStatesWindow = receivedPacketsWindow = receivedStatesWindow = 0;
        sentPacketsPerSecond = sentStatesPerSecond = receivedPacketsPerSecond = receivedStatesPerSecond = 0;
        clientFullPoseWindow = clientPoseCulledWindow = clientSkippedPoseWindow = 0;
        clientFullPoseCount = clientPoseCulledCount = clientSkippedPoseCount = 0;
        coreBytesWindow = rigBytesWindow = limbBytesWindow = tailBytesWindow = weaponBytesWindow = effectsBytesWindow = 0;
        coreBytesPerSecond = rigBytesPerSecond = limbBytesPerSecond = tailBytesPerSecond = weaponBytesPerSecond = effectsBytesPerSecond = 0;
    }

    private void SampleActivity()
    {
        if (Time.unscaledTime < nextActivitySample) return;
        nextActivitySample = Time.unscaledTime + 1f;
        sentPacketsPerSecond = sentPacketsWindow;
        sentStatesPerSecond = sentStatesWindow;
        receivedPacketsPerSecond = receivedPacketsWindow;
        receivedStatesPerSecond = receivedStatesWindow;
        clientFullPoseCount = clientFullPoseWindow;
        clientPoseCulledCount = clientPoseCulledWindow;
        clientSkippedPoseCount = clientSkippedPoseWindow;
        coreBytesPerSecond = coreBytesWindow;
        rigBytesPerSecond = rigBytesWindow;
        limbBytesPerSecond = limbBytesWindow;
        tailBytesPerSecond = tailBytesWindow;
        weaponBytesPerSecond = weaponBytesWindow;
        effectsBytesPerSecond = effectsBytesWindow;
        sentPacketsWindow = sentStatesWindow = receivedPacketsWindow = receivedStatesWindow = 0;
        clientFullPoseWindow = clientPoseCulledWindow = clientSkippedPoseWindow = 0;
        coreBytesWindow = rigBytesWindow = limbBytesWindow = tailBytesWindow = weaponBytesWindow = effectsBytesWindow = 0;
    }

    private void RestoreProxy(NpcProxy proxy)
    {
        if (proxy == null || proxy.Root == null) return;
        if (proxy.Body != null && proxy.Body.rb != null) WorldReplication.Instance?.bodies.RemoveMapProperties(proxy.Body.rb);
        if (proxy.NetworkCreated)
        {
            Destroy(proxy.Root);
            return;
        }
        proxy.Root.SetActive(true);
        foreach (var pair in proxy.OriginalLimbParents)
            if (pair.Key != null) pair.Key.SetParent(pair.Value, true);
        foreach (var pair in proxy.Behaviours)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (var pair in proxy.OtherBehaviours)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (var pair in proxy.RigidbodySettings)
        {
            if (pair.Key == null) continue;
            pair.Key.bodyType = pair.Value.BodyType;
            pair.Key.simulated = pair.Value.Simulated;
            pair.Key.interpolation = pair.Value.Interpolation;
        }
        foreach (var pair in proxy.OriginalJointStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (var pair in proxy.OriginalFireActive)
            if (pair.Key != null) pair.Key.SetActive(pair.Value);
        foreach (var visual in proxy.OwnedFireVisuals)
            if (visual != null) Destroy(visual);
        if (proxy.Marker != null) Destroy(proxy.Marker);
        proxy.Root.SetActive(proxy.OriginalRootActive);
    }

    private static void WritePose(BinaryWriter writer, Rigidbody2D body)
    {
        if (body == null) { BinaryWriterRaw.WriteSingle(writer, 0f); BinaryWriterRaw.WriteSingle(writer, 0f); WriteRotation(writer, 0f); return; }
        BinaryWriterRaw.WriteSingle(writer, body.position.x);
        BinaryWriterRaw.WriteSingle(writer, body.position.y);
        WriteRotation(writer, body.rotation);
    }

    private static void WriteTailPose(BinaryWriter writer, Rigidbody2D body, Pose frame)
    {
        if (body == null) { WritePose(writer, body); return; }
        var position = frame.Position + (Vector2)(Quaternion.Euler(0f, 0f, frame.Rotation) * body.position);
        BinaryWriterRaw.WriteSingle(writer, position.x);
        BinaryWriterRaw.WriteSingle(writer, position.y);
        WriteRotation(writer, body.rotation + frame.Rotation);
    }

    private static void WriteLimbPose(BinaryWriter writer, Vector2 position, float rotation, Vector2 root)
    {
        var x = Math.Round((position.x - root.x) * LimbOffsetScale);
        var y = Math.Round((position.y - root.y) * LimbOffsetScale);
        if (x < short.MinValue + 1 || x > short.MaxValue || y < short.MinValue || y > short.MaxValue)
        {
            writer.Write(short.MinValue);
            BinaryWriterRaw.WriteSingle(writer, position.x);
            BinaryWriterRaw.WriteSingle(writer, position.y);
        }
        else
        {
            writer.Write((short)x);
            writer.Write((short)y);
        }
        WriteRotation(writer, rotation);
    }

    private static Rigidbody2D[] GetRigBodies(BodyScript body)
    {
        var result = new List<Rigidbody2D>();
        if (body == null) return result.ToArray();
        var dedicatedBodies = new HashSet<Rigidbody2D>();
        if (body.rb != null) dedicatedBodies.Add(body.rb);
        if (body.limbs != null)
            foreach (LimbScript limb in body.limbs)
                if (limb != null && limb.rb != null) dedicatedBodies.Add(limb.rb);
        if (body.tailBases != null)
            foreach (Rigidbody2D tailBase in body.tailBases)
                if (tailBase != null) dedicatedBodies.Add(tailBase);
        var root = NpcRoot(body);
        if (root == null) return result.ToArray();
        foreach (var rigBody in root.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (rigBody == null || rigBody.GetComponentInParent<WeaponScript>() != null ||
                rigBody.GetComponentInParent<DroppedWeapon>() != null || dedicatedBodies.Contains(rigBody)) continue;
            result.Add(rigBody);
        }
        return result.ToArray();
    }

    private HostNpcLayout HostLayout(BodyScript body)
    {
        HostNpcLayout layout;
        if (hostLayouts.TryGetValue(body, out layout))
        {
            if (HostLayoutMatches(body, layout)) return layout;
            layout.Dispose();
        }
        var root = NpcRoot(body);
        var rigBodies = GetRigBodies(body);
        var rigIds = new ulong[rigBodies.Length];
        var rigTailBodies = new bool[rigBodies.Length];
        for (var index = 0; index < rigBodies.Length; index++)
        {
            rigIds[index] = RigId(root == null ? null : root.transform, rigBodies[index]);
            rigTailBodies[index] = rigBodies[index].GetComponentInParent<CustJoint>() != null;
        }
        var limbSource = body.limbs;
        var limbs = limbSource == null ? Array.Empty<LimbScript>() : new LimbScript[limbSource.Count];
        var tailBaseSource = body.tailBases;
        var tailBases = tailBaseSource == null ? Array.Empty<Rigidbody2D>() : new Rigidbody2D[tailBaseSource.Count];
        var weaponSource = body.weapons;
        var weapons = weaponSource == null ? Array.Empty<WeaponPreset>() : new WeaponPreset[weaponSource.Count];
        var tails = body.tails ?? new Transform[0];
        var limbFires = new FireScript[limbs.Length];
        for (var index = 0; index < limbs.Length; index++)
        {
            var limb = limbSource[index];
            limbs[index] = limb;
            if (limb == null) continue;
            limbFires[index] = FindLimbFire(limb);
        }
        for (var index = 0; index < tailBases.Length; index++) tailBases[index] = tailBaseSource[index];
        for (var index = 0; index < weapons.Length; index++) weapons[index] = weaponSource[index];
        layout = new HostNpcLayout
        {
            Root = root,
            MainBody = body.rb,
            AiControllers = root == null ? Array.Empty<AIScript>() : root.GetComponentsInChildren<AIScript>(true),
            SimulationBodies = root == null ? Array.Empty<Rigidbody2D>() : root.GetComponentsInChildren<Rigidbody2D>(true),
            DestroyOnDeath = body.destroyOnDeath ?? new List<GameObject>(),
            RigBodies = rigBodies,
            RigIds = rigIds,
            RigTailBodies = rigTailBodies,
            Limbs = limbs,
            LimbFires = limbFires,
            TailBases = tailBases,
            Tails = tails,
            GunTransform = body.gunTransform,
            GunAnimationTransform = body.gunAnimTransform,
            Weapons = weapons,
            WeaponLaserLine = body.wepLaserLine,
            SpriteRenderers = GetSpriteRenderers(root),
            Particles = GetParticles(root),
            Lights = GetLights(root),
            FacialExpressions = root == null ? Array.Empty<FacialExpression>() :
                root.GetComponentsInChildren<FacialExpression>(true)
        };
        hostLayouts[body] = layout;
        return layout;
    }

    private void RemoveHostLayout(BodyScript body)
    {
        HostNpcLayout layout;
        if (hostLayouts.TryGetValue(body, out layout))
        {
            if (!ReferenceEquals(layout.MainBody, null))
                WorldReplication.Instance?.bodies.RemoveMapProperties(layout.MainBody);
            layout.Dispose();
        }
        hostLayouts.Remove(body);
    }

    internal static void GetSimulationComponents(BodyScript body, out AIScript[] aiControllers,
        out Rigidbody2D[] simulationBodies)
    {
        var current = Instance;
        if (current == null || body == null)
        {
            aiControllers = Array.Empty<AIScript>();
            simulationBodies = Array.Empty<Rigidbody2D>();
            return;
        }
        var layout = current.HostLayout(body);
        aiControllers = layout.AiControllers;
        simulationBodies = layout.SimulationBodies;
    }

    private static bool HostLayoutMatches(BodyScript body, HostNpcLayout layout)
    {
        return body != null && layout != null && layout.Root == NpcRoot(body) &&
            layout.Limbs.Length == (body.limbs == null ? 0 : body.limbs.Count) &&
            layout.TailBases.Length == (body.tailBases == null ? 0 : body.tailBases.Count) &&
            layout.Tails.Length == (body.tails == null ? 0 : body.tails.Length) &&
            layout.Weapons.Length == (body.weapons == null ? 0 : body.weapons.Count);
    }

    private static FireScript FindLimbFire(LimbScript limb)
    {
        if (limb == null) return null;
        foreach (var fire in limb.GetComponentsInChildren<FireScript>(true))
            if (fire != null && fire.GetComponentInParent<LimbScript>() == limb) return fire;
        return null;
    }

    private static void CacheRigBodies(NpcProxy proxy)
    {
        proxy.RigBodies.Clear();
        foreach (var rigBody in GetRigBodies(proxy.Body))
            proxy.RigBodies[RigId(NpcRoot(proxy.Body).transform, rigBody)] = rigBody;
    }

    private static ulong RigId(Transform root, Rigidbody2D body)
    {
        var hierarchy = new List<Transform>();
        for (var current = body.transform; current != null && current != root; current = current.parent)
            hierarchy.Add(current);
        var key = new StringBuilder();
        for (var index = hierarchy.Count - 1; index >= 0; index--)
        {
            var current = hierarchy[index];
            key.Append('/').Append(current.name).Append('#').Append(current.GetSiblingIndex());
        }
        var components = body.GetComponents<Rigidbody2D>();
        for (var index = 0; index < components.Length; index++)
            if (components[index] == body) { key.Append(":rb#").Append(index); break; }

        unchecked
        {
            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            var hash = offset;
            foreach (var character in key.ToString())
            {
                hash ^= (byte)character;
                hash *= prime;
                hash ^= (byte)(character >> 8);
                hash *= prime;
            }
            return hash;
        }
    }

    private static Pose ReadPose(BinaryReader reader)
    {
        return new Pose
        {
            Position = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
            Rotation = ReadRotation(reader)
        };
    }

    private static Pose ReadLimbPose(BinaryReader reader, Vector2 root)
    {
        var x = reader.ReadInt16();
        Vector2 position;
        if (x == short.MinValue)
            position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        else
            position = root + new Vector2(x / LimbOffsetScale, reader.ReadInt16() / LimbOffsetScale);
        return new Pose { Position = position, Rotation = ReadRotation(reader) };
    }

    private static void WriteTransforms(BinaryWriter writer, Transform[] transforms, Pose frame)
    {
        writer.Write((ushort)transforms.Length);
        foreach (var transform in transforms)
        {
            var body = transform == null ? null : transform.GetComponent<Rigidbody2D>();
            if (body != null) WriteTailPose(writer, body, frame);
            else WriteTransform(writer, transform);
        }
    }

    private static void ReadTransforms(BinaryReader reader, ref Pose[] states)
    {
        var count = reader.ReadUInt16();
        EnsureArray(ref states, count);
        for (var index = 0; index < count; index++) states[index] = ReadTransform(reader);
    }

    private static void WriteTransform(BinaryWriter writer, Transform transform)
    {
        if (transform == null) { BinaryWriterRaw.WriteSingle(writer, 0f); BinaryWriterRaw.WriteSingle(writer, 0f); WriteRotation(writer, 0f); return; }
        BinaryWriterRaw.WriteSingle(writer, transform.position.x);
        BinaryWriterRaw.WriteSingle(writer, transform.position.y);
        WriteRotation(writer, transform.eulerAngles.z);
    }

    private static Pose ReadTransform(BinaryReader reader)
    {
        return new Pose
        {
            Position = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
            Rotation = ReadRotation(reader)
        };
    }

    private static void WriteRotation(BinaryWriter writer, float rotation)
    {
        writer.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(rotation, 360f) * RotationToWire));
    }

    private static float ReadRotation(BinaryReader reader)
    {
        return reader.ReadUInt16() * RotationFromWire;
    }

    private static void WriteLine(BinaryWriter writer, LineRenderer line)
    {
        var visible = line != null && line.enabled && line.gameObject.activeInHierarchy && line.positionCount > 0;
        writer.Write(visible);
        if (!visible) return;
        var count = Mathf.Min(line.positionCount, 16);
        writer.Write((byte)count);
        writer.Write(line.useWorldSpace);
        WriteColor(writer, line.startColor);
        WriteColor(writer, line.endColor);
        BinaryWriterRaw.WriteSingle(writer, line.startWidth);
        BinaryWriterRaw.WriteSingle(writer, line.endWidth);
        for (var index = 0; index < count; index++)
        {
            var position = line.GetPosition(index);
            BinaryWriterRaw.WriteSingle(writer, position.x);
            BinaryWriterRaw.WriteSingle(writer, position.y);
            BinaryWriterRaw.WriteSingle(writer, position.z);
        }
    }

    private static bool RefreshVisuals(HostNpcLayout layout)
    {
        if (layout.VisualState != null && Time.unscaledTime < layout.NextVisualState) return false;
        layout.VisualStream.Position = 0;
        layout.VisualStream.SetLength(0);
        WriteVisualState(layout.VisualWriter, layout);
        var current = layout.VisualStream.ToArray();
        layout.NextVisualState = Time.unscaledTime + VisualStateInterval;
        var changed = !ByteArraysEqual(layout.VisualState, current);
        layout.VisualState = current;
        return changed;
    }

    private static bool ByteArraysEqual(byte[] left, byte[] right)
    {
        if (left == right) return true;
        if (left == null || right == null || left.Length != right.Length) return false;
        for (var index = 0; index < left.Length; index++) if (left[index] != right[index]) return false;
        return true;
    }

    private static void WriteFacialExpressions(BinaryWriter writer, FacialExpression[] expressions)
    {
        writer.Write((ushort)expressions.Length);
        foreach (var expression in expressions) writer.Write(FacialExpressionSprite(expression));
    }

    private static byte FacialExpressionSprite(FacialExpression expression)
    {
        if (expression == null || expression.head == null) return 0;
        var sprite = GunsawMultiplayer.Sawdium.DynamicAtlasSystem.GetOriginalSprite(expression.head.sprite);
        if (sprite == expression.normalFace) return 1;
        if (sprite == expression.worriedFace) return 2;
        if (sprite == expression.deadFace) return 3;
        if (sprite == expression.halfClosedFace) return 4;
        if (sprite == expression.sadFace) return 5;
        if (sprite == expression.alertFace) return 6;
        if (sprite == expression.fightFace) return 7;
        if (sprite == expression.specialSprite) return 8;
        return 0;
    }

    private static void ReadFacialExpressions(BinaryReader reader, ref byte[] states)
    {
        var count = reader.ReadUInt16();
        EnsureArray(ref states, count);
        for (var index = 0; index < count; index++) states[index] = reader.ReadByte();
    }

    private static void ApplyFacialExpressions(FacialExpression[] expressions, byte[] states)
    {
        if (expressions == null || states == null) return;
        for (var index = 0; index < expressions.Length && index < states.Length; index++)
        {
            var expression = expressions[index];
            if (expression == null || expression.head == null) continue;
            expression.head.sprite = FacialExpressionSprite(expression, states[index]);
        }
    }

    private static bool ApplyNpcSpeech(NpcProxy proxy, NpcSpeechPacket state)
    {
        if (proxy == null || string.IsNullOrEmpty(state.Text) || state.Duration <= 0f) return true;
        var applied = false;
        foreach (var chatter in proxy.Root.GetComponentsInChildren<Chatter>(true))
        {
            if (chatter == null) continue;
            applyingRemoteSpeech = true;
            try { chatter.Say(state.Text, state.Priority, state.Duration); applied = true; }
            catch (NullReferenceException) { }
            finally { applyingRemoteSpeech = false; }
        }
        return applied;
    }

    private static Sprite FacialExpressionSprite(FacialExpression expression, byte state)
    {
        switch (state)
        {
            case 1: return expression.normalFace;
            case 2: return expression.worriedFace;
            case 3: return expression.deadFace;
            case 4: return expression.halfClosedFace;
            case 5: return expression.sadFace;
            case 6: return expression.alertFace;
            case 7: return expression.fightFace;
            case 8: return expression.specialSprite;
            default: return null;
        }
    }

    private static void WriteVisualState(BinaryWriter writer, HostNpcLayout layout)
    {
        writer.Write((ushort)layout.SpriteRenderers.Length);
        foreach (var renderer in layout.SpriteRenderers)
        {
            var flags = renderer != null && renderer.gameObject.activeSelf ? 1 : 0;
            if (renderer != null && renderer.enabled) flags |= 2;
            writer.Write((byte)flags);
            WriteColor32(writer, renderer == null ? Color.clear : renderer.color);
        }
        writer.Write((ushort)layout.Particles.Length);
        foreach (var particle in layout.Particles)
        {
            var flags = particle != null && particle.gameObject.activeSelf ? 1 : 0;
            if (particle != null && particle.isPlaying) flags |= 2;
            writer.Write((byte)flags);
        }
        writer.Write((ushort)layout.Lights.Length);
        foreach (var light in layout.Lights)
        {
            var flags = light != null && light.gameObject.activeSelf ? 1 : 0;
            if (light != null && light.enabled) flags |= 2;
            writer.Write((byte)flags);
            BinaryWriterRaw.WriteSingle(writer, light == null ? 0f : light.intensity);
            WriteColor32(writer, light == null ? Color.white : light.color);
        }
    }

    private static NpcVisualState ReadVisuals(BinaryReader reader, NpcVisualState state)
    {
        if (state == null) state = new NpcVisualState();
        var rendererCount = reader.ReadUInt16();
        EnsureArray(ref state.Renderers, rendererCount);
        for (var index = 0; index < rendererCount; index++)
        {
            var flags = reader.ReadByte();
            state.Renderers[index] = new RendererVisualState
            {
                Active = (flags & 1) != 0,
                Enabled = (flags & 2) != 0,
                Color = ReadColor32(reader)
            };
        }
        var particleCount = reader.ReadUInt16();
        EnsureArray(ref state.Particles, particleCount);
        for (var index = 0; index < particleCount; index++)
        {
            var flags = reader.ReadByte();
            state.Particles[index] = new ParticleVisualState
            {
                Active = (flags & 1) != 0,
                Playing = (flags & 2) != 0
            };
        }
        var lightCount = reader.ReadUInt16();
        EnsureArray(ref state.Lights, lightCount);
        for (var index = 0; index < lightCount; index++)
        {
            var flags = reader.ReadByte();
            state.Lights[index] = new LightVisualState
            {
                Active = (flags & 1) != 0,
                Enabled = (flags & 2) != 0,
                Intensity = reader.ReadSingle(),
                Color = ReadColor32(reader)
            };
        }
        return state;
    }

    private static void EnsureArray<T>(ref T[] array, int length)
    {
        if (array == null || array.Length != length) array = new T[length];
    }

    private static void ApplyVisuals(NpcProxy proxy, NpcVisualState state)
    {
        if (proxy == null) return;
        for (var index = 0; index < state.Renderers.Length && index < proxy.SpriteRenderers.Length; index++)
        {
            var renderer = proxy.SpriteRenderers[index];
            if (renderer == null) continue;
            if (index >= proxy.ReplicatedSpriteRenderers.Length || !proxy.ReplicatedSpriteRenderers[index]) continue;
            if (renderer.gameObject.activeSelf != state.Renderers[index].Active)
                renderer.gameObject.SetActive(state.Renderers[index].Active);
            renderer.enabled = state.Renderers[index].Enabled;
            renderer.color = state.Renderers[index].Color;
        }
        for (var index = 0; index < state.Particles.Length && index < proxy.Particles.Length; index++)
        {
            var particle = proxy.Particles[index];
            if (particle == null) continue;
            if (particle.gameObject.activeSelf != state.Particles[index].Active)
                particle.gameObject.SetActive(state.Particles[index].Active);
            if (!state.Particles[index].Active) continue;
            if (state.Particles[index].Playing)
            {
                if (!particle.isPlaying) particle.Play(true);
            }
            else if (particle.isPlaying)
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        for (var index = 0; index < state.Lights.Length && index < proxy.Lights.Length; index++)
        {
            var light = proxy.Lights[index];
            if (light == null) continue;
            if (light.gameObject.activeSelf != state.Lights[index].Active)
                light.gameObject.SetActive(state.Lights[index].Active);
            light.enabled = state.Lights[index].Enabled;
            light.intensity = state.Lights[index].Intensity;
            light.color = state.Lights[index].Color;
        }
        proxy.LastVisualState = state;
        proxy.HasVisualState = true;
    }

    private static UnityEngine.Experimental.Rendering.Universal.Light2D[] GetLights(GameObject root)
    {
        var lights = root == null ? new UnityEngine.Experimental.Rendering.Universal.Light2D[0] :
            root.GetComponentsInChildren<UnityEngine.Experimental.Rendering.Universal.Light2D>(true);
        Array.Sort(lights, CompareByHierarchyPath);
        return lights;
    }

    private static SpriteRenderer[] GetSpriteRenderers(GameObject root)
    {
        var renderers = root == null ? new SpriteRenderer[0] : root.GetComponentsInChildren<SpriteRenderer>(true);
        Array.Sort(renderers, CompareByHierarchyPath);
        return renderers;
    }

    private static void InitializeSeasonalHats(GameObject root)
    {
        if (root == null) return;
        foreach (var hat in root.GetComponentsInChildren<SantaHatScript>(true))
        {
            if (DateTime.Now.Month != hat.month || PlayerPrefs.GetInt("seasonalHats") != 1)
            {
                DestroyImmediate(hat.gameObject);
                continue;
            }
            var renderer = hat.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.enabled = true;
            if (hat.transform.childCount == 0) continue;
            var pompom = hat.transform.GetChild(0).GetComponent<SpriteRenderer>();
            if (pompom != null) pompom.enabled = true;
        }
    }

    private static void ClearWeaponBackShows(BodyScript body)
    {
        if (body == null) return;
        foreach (var weaponBack in body.GetComponentsInChildren<WeaponBackShow>(true))
        {
            if (weaponBack.sprite1 != null) weaponBack.sprite1.sprite = null;
            if (weaponBack.sprite2 != null) weaponBack.sprite2.sprite = null;
        }
    }

    private static void ApplyWeaponBackShows(NpcProxy proxy)
    {
        var body = proxy.Body;
        if (body == null || body.weapons == null || body.weapons.Count < 3)
        {
            foreach (var weaponBack in proxy.WeaponBackShows)
            {
                if (weaponBack.sprite1 != null) weaponBack.sprite1.sprite = null;
                if (weaponBack.sprite2 != null) weaponBack.sprite2.sprite = null;
            }
            return;
        }
        foreach (var weaponBack in proxy.WeaponBackShows)
        {
            WeaponPreset first = null;
            WeaponPreset second = null;
            if (weaponBack.active)
            {
                if (body.currentWeapon == 0)
                {
                    first = body.weapons[1]; second = body.weapons[2];
                }
                else if (body.currentWeapon == 1)
                {
                    first = body.weapons[0]; second = body.weapons[2];
                }
                else if (body.currentWeapon == 2)
                {
                    first = body.weapons[0]; second = body.weapons[1];
                }
            }
            if (weaponBack.sprite1 != null) weaponBack.sprite1.sprite = first == null ? null : first.sprite;
            if (weaponBack.sprite2 != null) weaponBack.sprite2.sprite = second == null ? null : second.sprite;
        }
    }

    private static ParticleSystem[] GetParticles(GameObject root)
    {
        var particles = root == null ? new ParticleSystem[0] : root.GetComponentsInChildren<ParticleSystem>(true);
        Array.Sort(particles, CompareByHierarchyPath);
        return particles;
    }

    private static int CompareByHierarchyPath(Component left, Component right)
    {
        return string.CompareOrdinal(HierarchyPath(left == null ? null : left.transform),
            HierarchyPath(right == null ? null : right.transform));
    }

    private static string HierarchyPath(Transform transform)
    {
        var path = "";
        while (transform != null)
        {
            path = transform.GetSiblingIndex().ToString("D4") + "/" + path;
            transform = transform.parent;
        }
        return path;
    }

    private static bool IsCoreNpcRenderer(SpriteRenderer renderer)
    {
        return renderer.GetComponentInParent<LimbScript>() != null ||
               renderer.GetComponentInParent<WeaponScript>() != null ||
               renderer.GetComponentInParent<AnimatedBodyScript>() != null;
    }

    private static void WriteColor32(BinaryWriter writer, Color color)
    {
        var value = (Color32)color;
        writer.Write(value.r); writer.Write(value.g); writer.Write(value.b); writer.Write(value.a);
    }

    private static Color ReadColor32(BinaryReader reader)
    {
        return new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
    }

    private static LineState ReadLine(BinaryReader reader)
    {
        var line = new LineState { Visible = reader.ReadBoolean() };
        if (!line.Visible) return line;
        var count = reader.ReadByte();
        line.UseWorldSpace = reader.ReadBoolean();
        line.StartColor = ReadColor(reader);
        line.EndColor = ReadColor(reader);
        line.StartWidth = reader.ReadSingle();
        line.EndWidth = reader.ReadSingle();
        line.Points = new Vector3[count];
        for (var index = 0; index < count; index++)
            line.Points[index] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return line;
    }

    private static void ApplyLine(LineState state, LineRenderer line, GameObject container)
    {
        if (!state.Visible)
        {
            if (line != null) line.enabled = false;
            if (container != null) container.SetActive(false);
            return;
        }
        if (line == null) return;
        if (container != null) container.SetActive(true);
        line.gameObject.SetActive(true);
        line.enabled = true;
        line.useWorldSpace = state.UseWorldSpace;
        line.startColor = state.StartColor;
        line.endColor = state.EndColor;
        line.startWidth = state.StartWidth;
        line.endWidth = state.EndWidth;
        line.positionCount = state.Points.Length;
        line.SetPositions(state.Points);
    }

    private static void WriteColor(BinaryWriter writer, Color color)
    {
        BinaryWriterRaw.WriteSingle(writer, color.r); BinaryWriterRaw.WriteSingle(writer, color.g);
        BinaryWriterRaw.WriteSingle(writer, color.b); BinaryWriterRaw.WriteSingle(writer, color.a);
    }

    private static Color ReadColor(BinaryReader reader)
    {
        return new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    private static string StableId(BodyScript body)
    {
        var spawned = body.GetComponentInParent<AdvancedSpawnedObject>();
        if (spawned != null && spawned.Entity == body) return "advanced/npc/" + spawned.SpawnId;
        var path = new StringBuilder(body.gameObject.scene.name);
        var hierarchy = new List<Transform>();
        for (var current = body.transform; current != null; current = current.parent) hierarchy.Add(current);
        for (var index = hierarchy.Count - 1; index >= 0; index--)
        {
            var current = hierarchy[index];
            path.Append('/').Append(current.name).Append('#').Append(SameNameSiblingIndex(current));
        }
        var components = body.GetComponents<BodyScript>();
        for (var index = 0; index < components.Length; index++)
            if (components[index] == body) { path.Append(":body#").Append(index); break; }
        return path.ToString();
    }

    private static int SameNameSiblingIndex(Transform transform)
    {
        var ordinal = 0;
        if (transform.parent != null)
        {
            for (var index = 0; index < transform.GetSiblingIndex(); index++)
                if (transform.parent.GetChild(index).name == transform.name) ordinal++;
            return ordinal;
        }
        foreach (var root in transform.gameObject.scene.GetRootGameObjects())
        {
            if (root.transform == transform) break;
            if (root.name == transform.name) ordinal++;
        }
        return ordinal;
    }

    private static string CleanCloneName(string name)
    {
        const string suffix = "(Clone)";
        if (name != null && name.EndsWith(suffix, StringComparison.Ordinal))
            return name.Substring(0, name.Length - suffix.Length).Trim();
        return name == null ? "" : name.Trim();
    }

    private sealed class HostNpcLayout : IDisposable
    {
        public GameObject Root;
        public Rigidbody2D? MainBody;
        public AIScript[] AiControllers = [];
        public Rigidbody2D[] SimulationBodies = [];
        public IList DestroyOnDeath = new ArrayList();
        public Rigidbody2D[] RigBodies = [];
        public ulong[] RigIds = [];
        public bool[] RigTailBodies = [];
        public LimbScript[] Limbs = [];
        public FireScript[] LimbFires = [];
        public Rigidbody2D[] TailBases = [];
        public Transform[] Tails = [];
        public Transform GunTransform;
        public Transform GunAnimationTransform;
        public WeaponPreset[] Weapons = [];
        public LineRenderer WeaponLaserLine;
        public SpriteRenderer[] SpriteRenderers = [];
        public ParticleSystem[] Particles = [];
        public UnityEngine.Experimental.Rendering.Universal.Light2D[] Lights = [];
        public FacialExpression[] FacialExpressions = [];
        public byte[] VisualState;
        public float NextVisualState;
        public readonly MemoryStream VisualStream = new();
        public readonly BinaryWriter VisualWriter;

        public HostNpcLayout()
        {
            VisualWriter = new BinaryWriter(VisualStream, Encoding.UTF8, true);
        }

        public void Dispose()
        {
            VisualWriter.Dispose();
            VisualStream.Dispose();
        }
    }

    private sealed class NpcStateScratch : IDisposable
    {
        internal readonly MemoryStream Stream = new(4096);
        internal readonly BinaryWriter Writer;

        internal readonly ulong WireId;

        internal NpcStateScratch(ulong wireId)
        {
            WireId = wireId;
            Writer = new BinaryWriter(Stream, Encoding.UTF8, true);
        }

        public void Dispose()
        {
            Writer.Dispose();
            Stream.Dispose();
        }
    }

    private struct NpcSerializedState
    {
        public byte[] Data;
        public NpcWireBreakdown Breakdown;
    }

    private struct NpcWireBreakdown
    {
        public int Core;
        public int Rig;
        public int Limbs;
        public int Tails;
        public int Weapons;
        public int Effects;
    }

    private sealed class NpcProxy
    {
        public string NetworkId = "";
        public string RootName = "";
        public string SpeciesName = "";
        public BodyScript Body;
        public GameObject Root;
        public bool NetworkCreated;
        public bool OriginalRootActive;
        public bool NetworkVisible;
        public bool NetworkBound;
        public bool PoseCulled;
        public bool PoseDirty;
        public bool RenderVisible;
        public bool PhysicsInterpolated;
        public bool ReceivedFirstState;
        public float LastHostHealth;
        public bool LastHostAlive = true;
        public int LastVisualInterpolationFrame = -1;
        public int AppliedWeapon = -2;
        public ulong[] AppliedWeapons = [];
        public NpcNetworkReplica Marker;
        public readonly Dictionary<MonoBehaviour, bool> Behaviours = new ();
        public readonly Dictionary<Behaviour, bool> OtherBehaviours = new ();
        public readonly Dictionary<Rigidbody2D, RigidbodySettings> RigidbodySettings = new ();
        public readonly Dictionary<Rigidbody2D, Pose> BodyTargets = new ();
        public readonly Dictionary<ulong, Rigidbody2D> RigBodies = new ();
        public readonly Dictionary<Transform, TransformTarget> TransformTargets = new ();
        public readonly Dictionary<Transform, TransformOrder> TransformOrderByTransform = new ();
        public readonly List<Transform> OrderedTransformTargets = [];
        public readonly Dictionary<int, GameObject> FireVisuals = new ();
        public readonly Dictionary<GameObject, bool> OriginalFireActive = new ();
        public readonly HashSet<GameObject> OwnedFireVisuals = [];
        public readonly Dictionary<SpriteRenderer, Sprite> OriginalDismemberSprites = new ();
        public readonly Dictionary<Transform, Transform> OriginalLimbParents = new ();
        public readonly Dictionary<Joint2D, bool> OriginalJointStates = new ();
        public DismemberManager[] DismemberManagers = [];
        public readonly HashSet<int> DisplayedDismembermentEffects = new();
        public AIScript[] AiControllers = [];
        public CustJoint[] TailJoints = [];
        public readonly Dictionary<Transform, CustJoint> TailJointsByTransform = new ();
        public WeaponBackShow[] WeaponBackShows = [];
        public bool[] DismemberedLimbs = [];
        public bool DismembermentDirty = true;
        public SpriteRenderer[] SpriteRenderers = [];
        public bool[] ReplicatedSpriteRenderers = [];
        public ParticleSystem[] Particles = [];
        public UnityEngine.Experimental.Rendering.Universal.Light2D[] Lights = [];
        public FacialExpression[] FacialExpressions = [];
        public byte[] FacialExpressionStates = [];
        public NpcSpeechPacket? PendingSpeech;
        public bool HasVisualState;
        public NpcVisualState LastVisualState = new NpcVisualState();
    }

    private sealed class NpcState
    {
        internal WorldBodyProperties? MapProperties;
        public string Id = "";
        public string RootName = "";
        public string CharacterName = "";
        public string SpeciesName = "";
        public bool Active;
        public bool IsRight;
        public int CurrentState;
        public int ControlState;
        public float Health;
        public float Stamina;
        public bool IsAlive;
        public bool Grounded;
        public bool IsInWater;
        public bool NoLegs;
        public bool DeHeaded;
        public float BurnIntensity;
        public float Alertness;
        public bool[] DeathObjects = [];
        public Pose Body;
        public Pose Arms;
        public RigPose[] RigBodies = [];
        public LimbState[] Limbs = [];
        public Pose[] TailBases = [];
        public Pose[] Tails = [];
        public Pose Gun;
        public Pose GunAnimation;
        public Pose Weapon;
        public int WeaponSlot;
        public int WeaponAmmo;
        public ulong[] Weapons = [];
        public LineState Laser;
        public NpcVisualState Visuals = new ();
        public bool HasVisuals;
        public byte[] FacialExpressions = Array.Empty<byte>();
    }

    private sealed class NpcIdentity
    {
        public string RootName = "";
        public string CharacterName = "";
        public string SpeciesName = "";
    }

    private struct LimbState
    {
        public Pose Pose;
        public Pose Visual;
        public bool Dismembered;
        public bool Burning;
    }

    private struct RigPose
    {
        public ulong Id;
        public Pose Pose;
    }

    private sealed class NpcVisualState
    {
        public RendererVisualState[] Renderers = [];
        public ParticleVisualState[] Particles = [];
        public LightVisualState[] Lights = [];
    }

    private struct RendererVisualState
    {
        public bool Active;
        public bool Enabled;
        public Color Color;
    }

    private struct ParticleVisualState
    {
        public bool Active;
        public bool Playing;
    }

    private struct LightVisualState
    {
        public bool Active;
        public bool Enabled;
        public float Intensity;
        public Color Color;
    }

    private struct Pose
    {
        public Vector2 Position;
        public float Rotation;
    }

    private struct TransformTarget
    {
        public Rigidbody2D Body;
        public HingeJoint2D Hinge;
        public Pose Target;
        public Pose From;
        public float StartedAt;
    }

    private struct TransformOrder
    {
        public Transform Parent;
        public int Depth;
    }

    private struct RigidbodySettings
    {
        public RigidbodyType2D BodyType;
        public bool Simulated;
        public RigidbodyInterpolation2D Interpolation;
    }

    private struct LineState
    {
        public bool Visible;
        public bool UseWorldSpace;
        public Color StartColor;
        public Color EndColor;
        public float StartWidth;
        public float EndWidth;
        public Vector3[] Points;
    }
}

internal sealed class NpcNetworkReplica : MonoBehaviour;
