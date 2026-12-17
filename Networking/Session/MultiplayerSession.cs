using BepInEx;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

internal enum ConnectionMode
{
    Relay,
    P2P,
    Auto
}

internal static partial class MultiplayerSession
{
    private const int MaxPendingEventPackets = 256;
    private const int MaxPendingIdentities = 64;
    private static readonly object statusLock = new();
    private static string status = "";
    private static bool isHost;
    private static ConnectionMode connectionMode = ConnectionMode.Relay;
    private static bool relayFallback;
    private static bool p2pHelloSent;
    private static long p2pConnectStartedTicks;
    private static long nextP2PKeepAliveTicks;
    private static byte[] p2pKey;
    private static readonly Dictionary<ushort, P2PPeer> p2pPeers = new();

    private static string hostScene = "";
    private static string pendingScene = "";
    private static bool pendingSceneReload;
    private static int pendingSceneCustomLevelTransferId;
    private static string pendingSceneCustomLevelHash = "";
    private static bool autoRestartSceneReload;
    private static bool pendingSceneAdvanced;
    private static int hostSceneEpoch;
    private static int lastHostSceneHandle;
    private static int expectedSceneEpoch = -1;
    private static string lastReceivedHostScene = "";
    private static string hostCustomLevel = "";
    private static string hostCustomLevelHash = "";
    private static string pendingCustomLevel = "";
    private static int pendingCustomLevelTransferId;
    private static readonly PeerRegistry peers = new PeerRegistry();
    private static readonly Queue<ushort> disconnectedPeers = new Queue<ushort>();
    private static int peerListRevision;
    private static readonly HashSet<ushort> blockedPeers = new HashSet<ushort>();
    private static readonly HashSet<ushort> timedOutPeers = new();
    private static readonly Dictionary<ushort, int> peerHelloSequences = new();
    private static readonly HashSet<ushort> reusedPeers = new();
    private static readonly HashSet<long> knownHellos = new();
    private static readonly Queue<long> knownHelloOrder = new();
    private static int localHelloSequence;
    private static readonly Dictionary<(ushort PeerId, int Session), HeadlampPacket> pendingHeadlamps = new();
    private static readonly Queue<PeerIdentity> identities = new Queue<PeerIdentity>();
    private static readonly Dictionary<ushort, PlayerSnapshotPacket> snapshots = new Dictionary<ushort, PlayerSnapshotPacket>();
    private static readonly Dictionary<ushort, PlayerStatePacket> playerStates = new Dictionary<ushort, PlayerStatePacket>();
    private static readonly Dictionary<ushort, PlayerSpecialLinesPacket> playerSpecialLines = new Dictionary<ushort, PlayerSpecialLinesPacket>();
    private static readonly Queue<PeerPacket<byte[]>> worldSnapshots = new Queue<PeerPacket<byte[]>>();
    private static readonly Queue<PeerPacket<WorldEnvironmentPacket>> worldEnvironments = new Queue<PeerPacket<WorldEnvironmentPacket>>();
    private static readonly Queue<PeerPacket<DoorStatePacket>> doorStates = new();
    private static readonly Queue<PeerPacket<WorldFirePacket>> worldFires = new Queue<PeerPacket<WorldFirePacket>>();
    private static readonly Queue<PeerPacket<WorldExplosionPacket>> worldExplosions = new Queue<PeerPacket<WorldExplosionPacket>>();
    private static readonly Queue<PeerPacket<WorldInputPacket>> worldInputs = new Queue<PeerPacket<WorldInputPacket>>();
    private static readonly Queue<PeerPacket<WorldDamagePacket>> worldDamage = new Queue<PeerPacket<WorldDamagePacket>>();
    private static readonly Queue<PeerPacket<byte[]>> npcSnapshots = new Queue<PeerPacket<byte[]>>();
    private static readonly Queue<PeerPacket<NpcDamagePacket>> npcDamage = new Queue<PeerPacket<NpcDamagePacket>>();
    private static readonly Queue<PeerPacket<DuneEatPacket>> duneEats = new();
    private static readonly Queue<PeerPacket<NpcSpeechPacket>> npcSpeech = new Queue<PeerPacket<NpcSpeechPacket>>();
    private static readonly Queue<PeerPacket<WorldInteractionPacket>> worldInteractions = new Queue<PeerPacket<WorldInteractionPacket>>();
    private static readonly Queue<PeerPacket<PlayerDamagePacket>> playerDamage = new Queue<PeerPacket<PlayerDamagePacket>>();
    private static readonly Queue<PeerPacket<PlayerDamagePacket>> pvpDamage = new Queue<PeerPacket<PlayerDamagePacket>>();
    private static readonly Queue<PeerPacket<ShotVisualPacket>> shotVisuals = new Queue<PeerPacket<ShotVisualPacket>>();
    private static readonly Queue<PeerPacket<ReloadEffectPacket>> reloadEffects = new Queue<PeerPacket<ReloadEffectPacket>>();
    private static readonly Queue<PeerPacket<PlayerSoundPacket>> playerSounds = new Queue<PeerPacket<PlayerSoundPacket>>();
    private static readonly Queue<PeerPacket<ProjectileImpactPacket>> projectileImpacts = new Queue<PeerPacket<ProjectileImpactPacket>>();
    private static readonly Queue<PeerPacket<VelvetWebPacket>> velvetWebs = new Queue<PeerPacket<VelvetWebPacket>>();
    private static readonly Queue<PeerPacket<PlayerTeleportPacket>> playerTeleports = new Queue<PeerPacket<PlayerTeleportPacket>>();
    private static readonly Queue<PeerPacket<AdvancedPlayerActionPacket>> advancedPlayerActions = new();
    private static readonly Queue<PeerPacket<ControlledHitPacket>> controlledHits = new();
    private static readonly Queue<PeerPacket<AutoRespawnPacket>> autoRespawns = new();
    private static readonly Queue<PeerPacket<ControlledDeathPacket>> controlledDeaths = new();
    private static readonly Queue<PeerPacket<AdvancedInputPacket>> advancedInputs = new();
    private static readonly Queue<PeerPacket<AdvancedHudPacket>> advancedHudStates = new();
    private static readonly Queue<PeerPacket<AdvancedPresentationPacket>> advancedPresentationStates = new();
    private static readonly Queue<PeerPacket<VehicleEjectPacket>> vehicleEjects = new Queue<PeerPacket<VehicleEjectPacket>>();
    private static readonly Queue<PeerPacket<VehicleImpactPacket>> vehicleImpacts = new Queue<PeerPacket<VehicleImpactPacket>>();
    private static readonly Queue<PeerPacket<HalfControlPacket>> halfControlEvents = new Queue<PeerPacket<HalfControlPacket>>();
    private static readonly Queue<PeerPacket<TeleportRequestPacket>> teleportRequests = new Queue<PeerPacket<TeleportRequestPacket>>();
    private static readonly Queue<PeerPacket<PlayerGrabPacket>> playerGrabs = new Queue<PeerPacket<PlayerGrabPacket>>();
    private static readonly Queue<PeerPacket<NpcGrabPacket>> npcGrabs = new Queue<PeerPacket<NpcGrabPacket>>();
    private static readonly Queue<PeerPacket<NpcImpulsePacket>> npcImpulses = new Queue<PeerPacket<NpcImpulsePacket>>();
    private static readonly Queue<PeerPacket<MissionFinishedPacket>> missionFinished = new Queue<PeerPacket<MissionFinishedPacket>>();
    private static readonly Queue<PeerPacket<PlayerPerformancePacket>> playerPerformance = new Queue<PeerPacket<PlayerPerformancePacket>>();
    private static readonly Queue<PeerPacket<(PlayerKillPacket Packet, PeerState? Killer)>> playerKills = new();
    private static readonly Queue<PeerPacket<(PlayerCarryPacket Packet, PeerState? Carrier, PeerState? Target, long ExpiresAt)>> playerCarries = new();
    private static readonly Queue<PeerPacket<HostFpsPacket>> hostFpsPackets = new Queue<PeerPacket<HostFpsPacket>>();
    private static readonly Queue<ChatMessage> chatMessages = new Queue<ChatMessage>();
    private static readonly Queue<PeerPacket<CustomLevelSuggestionPacket>> customLevelSuggestions = new Queue<PeerPacket<CustomLevelSuggestionPacket>>();
    private static readonly HashSet<long> receivedChatIds = new HashSet<long>();
    private static readonly Queue<long> receivedChatOrder = new Queue<long>();
    private static readonly Dictionary<int, NpcTransfer> npcTransfers = new Dictionary<int, NpcTransfer>();
    private static CustomLevelTransfer customLevelTransfer;
    private static int receivedCustomLevelTransferId;
    private static bool receivedCustomLevelComplete;
    private static int customLevelTransferId;
    private static int hostCustomLevelTransferId;
    private static long nextPingTicks;
    private static long pendingPingTicks;
    private static bool hostDisconnectPending;
    private static readonly Dictionary<ushort, int> receivedSnapshotSequences = new Dictionary<ushort, int>();
    private static long receivedSnapshotPackets;
    private static long lostSnapshotPackets;
    private static long receivedBytes;
    private static long sentBytes;
    private static long receivedPackets;
    private static long sentPackets;
    private static long sentNpcBytes;
    private static long sentWorldBytes;
    private static long sentAvatarBytes;
    private static long sentOtherBytes;
    private static readonly object networkStatsLock = new object();
    private static long statsSampleTicks;
    private static long sampledReceivedBytes;
    private static long sampledSentBytes;
    private static long sampledSentNpcBytes;
    private static long sampledSentWorldBytes;
    private static long sampledSentAvatarBytes;
    private static long sampledSentOtherBytes;
    private static int receivedBytesPerSecond;
    private static int sentBytesPerSecond;
    private static int sentNpcBytesPerSecond;
    private static int sentWorldBytesPerSecond;
    private static int sentAvatarBytesPerSecond;
    private static int sentOtherBytesPerSecond;
    private static string localPlayerName = "Player";
    private static ushort localPeerId;
    private static string lobbyId = "";
    private static ushort hostPeerId;
    private static int maxPlayers = 2;
    private const long PeerTimeoutTicks = TimeSpan.TicksPerSecond * 30;

    internal static void StartHost(string lobbyId, string relayKey, string relayAddress,
        LobbySettings settings, ParsedLobbySettings parsed, string playerName, ushort assignedPeerId)
    {
        CloseSocket();
        ResetNetworkStats();
        lock (statusLock)
        {
            peers.Clear();
            ClearPeerQueuesLocked();
            hostDisconnectPending = false;
            hostCustomLevel = "";
            hostCustomLevelHash = "";
            pendingCustomLevel = "";
            pendingScene = "";
            pendingSceneReload = false;
            pendingSceneAdvanced = false;
            expectedSceneEpoch = -1;
            lastReceivedHostScene = "";
            customLevelTransfer = null;
            localPlayerName = NormalizePlayerName(playerName);
            localPeerId = assignedPeerId == 0 ? (ushort)1 : assignedPeerId;
            hostPeerId = localPeerId;
            hostSceneEpoch = 0;
            lastHostSceneHandle = 0;
            maxPlayers = Math.Max(2, Math.Min(64, parsed.MaxPlayers));
            connectionMode = settings.ConnectionMode;
            relayFallback = settings.ConnectionMode == ConnectionMode.Relay;
            p2pHelloSent = true;
            p2pConnectStartedTicks = DateTime.UtcNow.Ticks;
        }
        socket = ConnectRelay(relayAddress, lobbyId, relayKey);
        isHost = true;
        MultiplayerSession.lobbyId = lobbyId ?? "";
        if (connectionMode != ConnectionMode.Relay) EnableP2P();
        SawTuner.Reset();
        baselineHostSettings = settings.Clone();
        baselineSettingsUpdated = false;
        ApplyHostSettings(settings, parsed, false);
        LobbySettingsReceived = true;
        TeamSystem.Configure(TeamsEnabled, TeamsCfg, RacewarEnabled);
        RefreshHostBrutalMode();
        ResetPing();
        var receiveSocket = socket;
        ThreadPool.QueueUserWorkItem(_ => Receive(receiveSocket));
        RPCManager.CheckInstance();
        GunsawMultiplayerPlugin.LogInfo("Host connected to UDP relay " + relayAddress + " for lobby " + lobbyId + ".");
    }

    internal static bool Connect(string relayAddress, string lobbyId, string relayKey, string playerName,
        ushort assignedPeerId, ushort assignedHostPeerId, int lobbyMaxPlayers, ConnectionMode mode,
        out string error)
    {
        error = "";
        try
        {
            CloseSocket();
            ResetNetworkStats(1 + (Guid.NewGuid().GetHashCode() & 0x3fffffff));
            lock (statusLock)
            {
                peers.Clear();
                ClearPeerQueuesLocked();
                hostDisconnectPending = false;
                hostCustomLevel = "";
                hostCustomLevelHash = "";
                pendingCustomLevel = "";
                pendingScene = "";
                pendingSceneReload = false;
                pendingSceneAdvanced = false;
                expectedSceneEpoch = -1;
                lastReceivedHostScene = "";
                customLevelTransfer = null;
                localPlayerName = NormalizePlayerName(playerName);
                localPeerId = assignedPeerId;
                hostPeerId = assignedHostPeerId == 0 ? (ushort)1 : assignedHostPeerId;
                maxPlayers = Math.Max(2, Math.Min(64, lobbyMaxPlayers));
                connectionMode = mode;
                relayFallback = mode == ConnectionMode.Relay;
                p2pHelloSent = false;
                p2pConnectStartedTicks = DateTime.UtcNow.Ticks;
            }
            isHost = false;
            SawTuner.Reset();
            PvpEnabled = false;
            CanGrabPlayers = false;
            GrabOnlyUnconscious = false;
            AllowRespawn = false;
            MultiplayerSession.lobbyId = lobbyId ?? "";
            RespawnTimeSeconds = 0;
            RespawnAtStart = false;
            PlayerCollisions = true;
            CheatsEnabled = false;
            AllowSwap = true;
            AllowScaleChanging = true;
            InitialScale = 1f;
            StartingWeapon = "Default";
            RespawnWeapon = "Default";
            PropHuntEnabled = false;
            PropHuntTime = 300;
            PropHuntHunters = 1;
            PropHuntShotPenalty = 5f;
            PropHuntShotHealing = 15f;
            PropHuntTelekinesisPenalty = 5f;
            PropHuntTelekinesisInterval = 0.5f;
            PropHuntStunCooldown = 30f;
            PropHuntChangeCooldown = 30f;
            PropHuntLocator = true;
            PropHuntLocatorCooldown = 30f;
            GunGameEnabled = false;
            GGSequence = "";
            GGOnDeath = GunGameDeathMode.Reset;
            BrutalModeEnabled = false;
            AllowObserver = true;
            NoNpcs = false;
            BlackoutEnabled = false;
            TurnOffLamps = true;
            WeaponPickupEnabled = true;
            FriendlyFire = false;
            DefaultScoring = DefaultWinConditions = true;
            RestrictLightEnabled = false;
            HeadlampRadius = 12f;
            HeadlampAngle = 64f;
            ResetPing();
            socket = ConnectRelay(relayAddress, lobbyId, relayKey);
            if (connectionMode == ConnectionMode.Relay) SendInitialHello();
            else EnableP2P();
            var receiveSocket = socket;
            ThreadPool.QueueUserWorkItem(_ => Receive(receiveSocket));
            RPCManager.CheckInstance();
            GunsawMultiplayerPlugin.LogInfo("UDP relay handshake sent to " + relayAddress + ".");
            return true;
        }
        catch (Exception e)
        {
            CloseSocket();
            error = "UDP connection failed: " + e.Message;
            GunsawMultiplayerPlugin.LogInfo(error);
            return false;
        }
    }

    internal static bool TryTakeStatus(out string message)
    {
        lock (statusLock)
        {
            message = status;
            status = "";
            return !string.IsNullOrEmpty(message);
        }
    }

    internal static void SetHostScene(string scene)
    {
        if (!isHost || string.IsNullOrEmpty(scene) || !string.IsNullOrEmpty(hostCustomLevel)) return;
        if (hostScene == scene) return;
        hostScene = scene;
        Send(CreateHostScenePacket(scene, hostSceneEpoch), 0, false);
    }

    internal static void NoteHostSceneHandle(int handle)
    {
        if (!isHost || handle == 0) return;
        string customScene = "";
        int epoch = 0;
        lock (statusLock)
        {
            if (handle == lastHostSceneHandle) return;
            lastHostSceneHandle = handle;
            hostSceneEpoch++;
            if (!string.IsNullOrEmpty(hostCustomLevel))
            {
                customScene = hostScene;
                epoch = hostSceneEpoch;
            }
        }
        
        if (!string.IsNullOrEmpty(customScene))
            Send(CreateHostScenePacket(customScene, epoch), 0, false);
    }

    internal static int SnapshotEpoch { get { lock (statusLock) return hostSceneEpoch; } }
    internal static int CurrentSceneEpoch { get { lock (statusLock) return isHost ? hostSceneEpoch : (expectedSceneEpoch >= 0 ? expectedSceneEpoch : hostSceneEpoch); } }

    internal static bool IsSnapshotEpochCurrent(int epoch)
    {
        lock (statusLock) return expectedSceneEpoch < 0 || epoch == expectedSceneEpoch;
    }

    internal static void ResendHostScene()
    {
        if (!isHost) return;
        string scene;
        int epoch;
        lock (statusLock) { scene = hostScene; epoch = hostSceneEpoch; }
        if (string.IsNullOrEmpty(scene)) return;
        Send(CreateHostScenePacket(scene, epoch), 0, false);
    }

    private static ScenePacket CreateHostScenePacket(string scene, int epoch, string suffix = "")
    {
        lock (statusLock)
            return new ScenePacket(scene + "\n" + epoch + suffix +
                (scene == "LevelLoader" && !string.IsNullOrEmpty(hostCustomLevelHash) ? "\nH" + hostCustomLevelHash : ""));
    }

    internal static string GetHostMapName()
    {
        string scene;
        string levelCode;
        lock (statusLock)
        {
            scene = hostScene;
            levelCode = hostCustomLevel;
        }
        return scene == "LevelLoader" ? LevelNames.ResolveCustom(levelCode, scene) : LevelNames.Resolve(scene);
    }

    internal static void NotifyHostSceneReload(string scene, bool waitForCustomLevel = false)
    {
        if (!isHost || string.IsNullOrEmpty(scene)) return;
        ObserverSystem.BroadcastResetForLevelChange();
        LocalPlayerReplication.ResetExhaustedLives();
        hostScene = scene;
        var autoRestart = autoRestartSceneReload;
        autoRestartSceneReload = false;
        var customLevelSuffix = waitForCustomLevel && hostCustomLevelTransferId != 0
            ? "\nC" + hostCustomLevelTransferId : "";
        Send(CreateHostScenePacket(scene, hostSceneEpoch + 1, (autoRestart ? "\nA" : "\nR") + customLevelSuffix), 0, false);
    }

    internal static void MarkNextSceneReloadAutoRestart()
    {
        if (isHost) autoRestartSceneReload = true;
    }

    internal static void EndHostCustomLevel(string scene)
    {
        if (!isHost || string.IsNullOrEmpty(hostCustomLevel)) return;
        lock (statusLock)
        {
            hostCustomLevel = "";
            hostCustomLevelHash = "";
        }
        hostScene = scene;
        Send(CreateHostScenePacket(scene, hostSceneEpoch), 0, false);
    }

    internal static void StartHostCustomLevel(string levelJson, string levelCode)
    {
        if (!isHost) throw new InvalidOperationException("Only the host can start a custom level.");
        if (string.IsNullOrWhiteSpace(levelJson)) throw new InvalidOperationException("Custom level data is empty.");
        if (Encoding.UTF8.GetByteCount(levelJson) > CustomLevelSender.MaxLevelBytes)
            throw new InvalidOperationException("Custom level data exceeds 8 MiB.");
        if (string.IsNullOrWhiteSpace(levelCode)) throw new InvalidOperationException("Custom level code is empty.");
        levelCode = levelCode.Trim();
        if (Encoding.UTF8.GetByteCount(levelCode) > CustomLevelSender.MaxLevelBytes)
            throw new InvalidOperationException("The level code exceeds the 8 MiB multiplayer transfer limit.");
        var hash = CustomLevelProgress.GetHash(levelCode);
        lock (statusLock)
        {
            hostCustomLevelTransferId = QueueCustomLevelTransfer(levelCode);
            hostCustomLevel = levelCode;
            hostCustomLevelHash = hash;
            hostScene = "LevelLoader";
        }
        RefreshHostBrutalMode();
        Send(CreateSettingsPacket());
    }

    internal static bool TryTakeScene(out string scene, out bool reload, out bool epochAdvanced, out int customLevelTransferId, out string customLevelHash)
    {
        lock (statusLock)
        {
            scene = pendingScene;
            reload = pendingSceneReload;
            epochAdvanced = pendingSceneAdvanced;
            customLevelTransferId = pendingSceneCustomLevelTransferId;
            customLevelHash = pendingSceneCustomLevelHash;
            pendingScene = "";
            pendingSceneReload = false;
            pendingSceneAdvanced = false;
            pendingSceneCustomLevelTransferId = 0;
            pendingSceneCustomLevelHash = "";
            return !string.IsNullOrEmpty(scene);
        }
    }

    internal static bool TryTakeCustomLevel(out string levelJson, out int transferId)
    {
        lock (statusLock)
        {
            levelJson = pendingCustomLevel;
            transferId = pendingCustomLevelTransferId;
            pendingCustomLevel = "";
            pendingCustomLevelTransferId = 0;
            return !string.IsNullOrEmpty(levelJson);
        }
    }

    internal static void DeferScene(string scene, bool reload, bool epochAdvanced, int customLevelTransferId, string customLevelHash)
    {
        lock (statusLock)
        {
            if (!string.IsNullOrEmpty(pendingScene)) return;
            pendingScene = scene;
            pendingSceneReload = reload;
            pendingSceneAdvanced = epochAdvanced;
            pendingSceneCustomLevelTransferId = customLevelTransferId;
            pendingSceneCustomLevelHash = customLevelHash;
        }
    }

    public static bool IsInLobby { get { lock (statusLock) return socket != null &&
        relayConnected && (isHost || peers.Count > 0); } }

    public static bool IsConnected { get { lock (statusLock) return socket != null &&
        relayConnected && peers.Count > 0; } }

    public static bool IsActive { get { return socket != null; } }
    public static bool IsHosting { get { return socket != null && relayConnected && isHost; } }
    public static bool IsHost => IsHosting;
    public static bool PvpEnabled { get; private set; }
    public static bool NoNpcs { get; private set; }
    public static bool BlackoutEnabled { get; private set; }
    public static bool TurnOffLamps { get; private set; } = true;
    internal static bool WeaponPickupEnabled { get; private set; } = true;
    internal static bool FriendlyFire { get; private set; }
    internal static bool DefaultScoring { get; private set; } = true;
    internal static bool DefaultWinConditions { get; private set; } = true;
    public static bool RestrictLightEnabled { get; private set; }
    public static float HeadlampRadius { get; private set; } = 12f;
    public static float HeadlampAngle { get; private set; } = 64f;
    public static bool TeamsEnabled { get; private set; }
    public static bool RacewarEnabled { get; private set; }
    public static string TeamsCfg { get; private set; } = "";
    public static string StartingWeapon { get; private set; } = "Default";
    public static string RespawnWeapon { get; private set; } = "Default";
    public static bool PropHuntEnabled { get; private set; }
    public static ushort PropHuntTime { get; private set; } = 300;
    public static byte PropHuntHunters { get; private set; } = 1;
    public static float PropHuntShotPenalty { get; private set; } = 5f;
    public static float PropHuntShotHealing { get; private set; } = 15f;
    public static float PropHuntTelekinesisPenalty { get; private set; } = 5f;
    public static float PropHuntTelekinesisInterval { get; private set; } = 0.5f;
    public static float PropHuntStunCooldown { get; private set; } = 30f;
    public static float PropHuntChangeCooldown { get; private set; } = 30f;
    public static bool PropHuntLocator { get; private set; } = true;
    public static float PropHuntLocatorCooldown { get; private set; } = 30f;
    public static bool GunGameEnabled { get; private set; }
    public static string GGSequence { get; private set; } = "";
    public static GunGameDeathMode GGOnDeath { get; private set; } = GunGameDeathMode.Reset;
    public static string StartingAmmo { get; private set; } = LobbyAmmoRules.StartingDefault;
    public static string RespawnAmmo { get; private set; } = LobbyAmmoRules.RespawnDefault;
    public static bool LobbySettingsReceived { get; private set; }
    public static bool CanGrabPlayers { get; private set; }
    public static bool GrabOnlyUnconscious { get; private set; }
    public static bool AllowRespawn { get; private set; }
    public static int RespawnTimeSeconds { get; private set; }
    public static int NumberOfLives { get; private set; }
    public static string LobbyId => lobbyId;
    public static bool AutoRestart { get; private set; }
    public static bool UniformHP { get; private set; }
    public static float UHPValue { get; private set; } = LobbyHealthRule.DefaultUniformHPValue;
    public static float HealthFactor { get; private set; } = LobbyHealthRule.DefaultFactor;
    public static float RegenFactor { get; private set; } = LobbyRegenRule.DefaultFactor;
    public static bool RespawnAtStart { get; private set; }
    public static bool PlayerCollisions { get; private set; } = true;
    public static bool CheatsEnabled { get; private set; }
    public static bool AllowSwap { get; private set; } = true;
    public static bool AllowScaleChanging { get; private set; } = true;
    public static float InitialScale { get; private set; } = 1f;
    public static bool BrutalModeEnabled { get; private set; }
    public static bool AllowObserver { get; private set; } = true;

    internal static void SyncBrutalMode()
    {
        if (isHost) return;
        var manager = GameManager.main;
        if (manager != null && IsConnected && manager.hardMode != BrutalModeEnabled)
            manager.hardMode = BrutalModeEnabled;
    }

    private static void RefreshHostBrutalMode()
    {
        BrutalModeEnabled = ReadBrutalMode();
    }

    internal static bool ReadBrutalMode() => PlayerPrefs.GetInt("difficulty") > 0;

    public static int PingMs
    {
        get
        {
            lock (statusLock)
            {
                PeerState host;
                return peers.TryGet(hostPeerId, out host) ? host.PingMs : -1;
            }
        }
    }
    public static string LocalPlayerName { get { lock (statusLock) return localPlayerName; } }
    public static ushort LocalPeerId { get { lock (statusLock) return localPeerId; } }
    internal static int LocalSessionSequence => Volatile.Read(ref localHelloSequence);
    public static ushort HostPeerId { get { lock (statusLock) return hostPeerId; } }
    public static int MaxPlayers { get { lock (statusLock) return maxPlayers; } }
    public static int PlayerCount { get { lock (statusLock) return 1 + peers.Count; } }
    public static int PeerListRevision { get { lock (statusLock) return peerListRevision; } }

    internal static bool TryTakePeerDisconnected(out ushort peerId)
    {
        lock (statusLock)
        {
            if (disconnectedPeers.Count == 0)
            {
                peerId = 0;
                return false;
            }
            peerId = disconnectedPeers.Dequeue();
            return true;
        }
    }
    
    public static string ActiveTransport
    {
        get
        {
            lock (statusLock)
            {
                if (connectionMode == ConnectionMode.Relay) return "RELAY";
                var direct = 0;
                foreach (var peer in p2pPeers.Values) if (peer.Connected) direct++;
                var total = peers.Count;
                if (connectionMode == ConnectionMode.P2P)
                {
                    if (total == 0) return relayFallback ? "P2P + RELAY" : "P2P: CONNECTING";
                    return direct >= total ? "P2P" : "P2P + RELAY";
                }
                if (total == 0) return relayFallback ? "AUTO: RELAY" : "AUTO: CONNECTING";
                if (direct >= total) return "AUTO: P2P";
                if (direct == 0) return "AUTO: RELAY";
                return "AUTO: P2P " + direct + "/" + total + " + RELAY";
            }
        }
    }

    public static NetworkDebugStats DebugStats()
    {
        var ping = PingMs;
        lock (networkStatsLock)
        {
            var now = DateTime.UtcNow.Ticks;
            var elapsedTicks = now - statsSampleTicks;
            if (statsSampleTicks == 0 || elapsedTicks >= TimeSpan.TicksPerMillisecond * 250)
            {
                var rx = Interlocked.Read(ref receivedBytes);
                var tx = Interlocked.Read(ref sentBytes);
                var txNpc = Interlocked.Read(ref sentNpcBytes);
                var txWorld = Interlocked.Read(ref sentWorldBytes);
                var txAvatar = Interlocked.Read(ref sentAvatarBytes);
                var txOther = Interlocked.Read(ref sentOtherBytes);
                if (statsSampleTicks != 0 && elapsedTicks > 0)
                {
                    var seconds = elapsedTicks / (double)TimeSpan.TicksPerSecond;
                    receivedBytesPerSecond = (int)Math.Max(0, (rx - sampledReceivedBytes) / seconds);
                    sentBytesPerSecond = (int)Math.Max(0, (tx - sampledSentBytes) / seconds);
                    sentNpcBytesPerSecond = (int)Math.Max(0, (txNpc - sampledSentNpcBytes) / seconds);
                    sentWorldBytesPerSecond = (int)Math.Max(0, (txWorld - sampledSentWorldBytes) / seconds);
                    sentAvatarBytesPerSecond = (int)Math.Max(0, (txAvatar - sampledSentAvatarBytes) / seconds);
                    sentOtherBytesPerSecond = (int)Math.Max(0, (txOther - sampledSentOtherBytes) / seconds);
                }
                sampledReceivedBytes = rx;
                sampledSentBytes = tx;
                sampledSentNpcBytes = txNpc;
                sampledSentWorldBytes = txWorld;
                sampledSentAvatarBytes = txAvatar;
                sampledSentOtherBytes = txOther;
                statsSampleTicks = now;
            }

            var received = Interlocked.Read(ref receivedSnapshotPackets);
            var lost = Interlocked.Read(ref lostSnapshotPackets);
            return new NetworkDebugStats
            {
                PingMs = ping,
                ReceivedBytesPerSecond = receivedBytesPerSecond,
                SentBytesPerSecond = sentBytesPerSecond,
                SentNpcBytesPerSecond = sentNpcBytesPerSecond,
                SentWorldBytesPerSecond = sentWorldBytesPerSecond,
                SentAvatarBytesPerSecond = sentAvatarBytesPerSecond,
                SentOtherBytesPerSecond = sentOtherBytesPerSecond,
                PacketLossPercent = received + lost == 0 ? 0f : (float)(lost * 100.0 / (received + lost))
            };
        }
    }

    public static bool HasPeer(ushort peerId)
    {
        lock (statusLock) return peers.Contains(peerId);
    }

    internal static PeerState? GetPeer(ushort peerId)
    {
        lock (statusLock) return peers.TryGet(peerId, out var peer) ? peer : null;
    }

    public static string PlayerName(ushort peerId)
    {
        lock (statusLock)
        {
            if (peerId == localPeerId) return localPlayerName;
            PeerState peer;
            return peers.TryGet(peerId, out peer) ? peer.Name : "Player";
        }
    }

    public static string PeerCharacterPrefab(ushort peerId)
    {
        lock (statusLock) return peers.TryGet(peerId, out var peer) ? peer.CharacterPrefab : "";
    }

    public static int PeerPing(ushort peerId)
    {
        lock (statusLock)
        {
            PeerState peer;
            return peers.TryGet(peerId, out peer) ? peer.PingMs : -1;
        }
    }

    public static ushort[] PeerIds()
    {
        lock (statusLock)
        {
            return peers.Ids();
        }
    }

    internal static PeerState[] PeerConnections()
    {
        lock (statusLock) return peers.All.ToArray();
    }

    internal static void CompletePeerRemoval(ushort peerId)
    {
        lock (statusLock) blockedPeers.Remove(peerId);
    }

    internal static void KickPeer(ushort peerId, string message, PeerState? bannedPeer = null)
    {
        if (!isHost || peerId == 0 || peerId == localPeerId) return;
        lock (statusLock)
        {
            if (!peers.TryGet(peerId, out var current) || bannedPeer != null && !ReferenceEquals(current, bannedPeer)) return;
            var sequence = PeerHelloSequence(peerId);
            Send(DisconnectPacket.PeerLeft(peerId, sequence));
            DropPeer(peerId, false, message, bannedPeer == null);
            if (bannedPeer == null) Send(DisconnectPacket.ClientClosed(sequence), peerId);
        }
    }

    internal static void UpdateConnection()
    {
        var now = DateTime.UtcNow.Ticks;
        UpdateP2PConnection(now);
        var timedOut = new List<ushort>();
        lock (statusLock)
            foreach (var pair in peers.Entries)
                if (pair.Value.LastPacketTicks > 0 && now - pair.Value.LastPacketTicks > PeerTimeoutTicks)
                    timedOut.Add(pair.Key);
        foreach (var peerId in timedOut)
        {
            var hostLeft = !isHost && peerId == hostPeerId;
            DropPeer(peerId, hostLeft,
                hostLeft ? "Host connection timed out." : PlayerName(peerId) + " timed out.", timedOutAt: now - PeerTimeoutTicks);
        }
    }

    private static void UpdateP2PConnection(long now)
    {
        var current = socket;
        if (current == null || !relayConnected) return;
        if (now >= nextP2PKeepAliveTicks)
        {
            nextP2PKeepAliveTicks = now + P2PKeepAliveTicks;
            SendControlToRelay(UdpKeepAlive);
        }
        if (connectionMode == ConnectionMode.Relay) return;
        RetryP2PProbes(now);
        if (isHost || p2pHelloSent) return;
        if (IsP2PConnected(hostPeerId))
        {
            SendInitialHello();
            return;
        }
        if (now - p2pConnectStartedTicks < P2PConnectTimeoutTicks) return;
        if (connectionMode == ConnectionMode.Auto)
        {
            relayFallback = true;
            GunsawMultiplayerPlugin.LogInfo("P2P direct connection timed out; falling back to relay.");
            SendInitialHello();
            return;
        }
        GunsawMultiplayerPlugin.LogInfo("P2P direct connection timed out.");
        DropRelay(current, true, "P2P connection timed out. Try Auto or Relay mode.");
    }

    private static void RetryP2PProbes(long now)
    {
        var peersToProbe = new List<ushort>();
        lock (statusLock)
        {
            foreach (var pair in p2pPeers)
            {
                var peer = pair.Value;
                if (peer == null || peer.Endpoint == null || peer.Connected || now < peer.NextProbeTicks)
                    continue;
                peer.NextProbeTicks = now + P2PProbeRetryTicks;
                peersToProbe.Add(pair.Key);
            }
        }
        foreach (var peerId in peersToProbe) SendDirectProbe(peerId);
    }

    private static void SendInitialHello()
    {
        if (p2pHelloSent) return;
        p2pHelloSent = true;
        Send(new HelloPacket(localPlayerName), hostPeerId, true);
    }

    internal static bool TryTakeHostDisconnected()
    {
        lock (statusLock)
        {
            var pending = hostDisconnectPending;
            hostDisconnectPending = false;
            return pending;
        }
    }

    internal static void Shutdown()
    {
        SendDisconnectImmediately();
        CloseSocket();
        isHost = false;
        SawTuner.Reset();
        PvpEnabled = false;
        CanGrabPlayers = false;
        GrabOnlyUnconscious = false;
        AllowRespawn = false;
        RespawnTimeSeconds = 0;
        NumberOfLives = 0;
        UniformHP = false;
        UHPValue = LobbyHealthRule.DefaultUniformHPValue;
        HealthFactor = LobbyHealthRule.DefaultFactor;
        RegenFactor = LobbyRegenRule.DefaultFactor;
        RespawnAtStart = false;
        PlayerCollisions = true;
        CheatsEnabled = false;
        AllowSwap = true;
        AllowScaleChanging = true;
        InitialScale = 1f;
        StartingWeapon = "Default";
        RespawnWeapon = "Default";
        PropHuntEnabled = false;
        PropHuntTime = 300;
        PropHuntHunters = 1;
        PropHuntShotPenalty = 5f;
        PropHuntShotHealing = 15f;
        PropHuntTelekinesisPenalty = 5f;
        PropHuntTelekinesisInterval = 0.5f;
        PropHuntStunCooldown = 30f;
        PropHuntChangeCooldown = 30f;
        PropHuntLocator = true;
        PropHuntLocatorCooldown = 30f;
        GunGameEnabled = false;
        GGSequence = "";
        GGOnDeath = GunGameDeathMode.Reset;
        BrutalModeEnabled = false;
        AllowObserver = true;
        NoNpcs = false;
        BlackoutEnabled = false;
        TurnOffLamps = true;
        WeaponPickupEnabled = true;
        FriendlyFire = false;
        DefaultScoring = DefaultWinConditions = true;
        RestrictLightEnabled = false;
        HeadlampRadius = 12f;
        HeadlampAngle = 64f;
        TeamsEnabled = false;
        RacewarEnabled = false;
        TeamsCfg = "";
        LobbySettingsReceived = false;
        lock (statusLock)
        {
            peers.Clear();
            ClearPeerQueuesLocked();
            pendingScene = "";
            pendingSceneReload = false;
            pendingSceneAdvanced = false;
            expectedSceneEpoch = -1;
            lastReceivedHostScene = "";
            hostCustomLevel = "";
            hostCustomLevelHash = "";
            pendingCustomLevel = "";
            hostDisconnectPending = false;
            maxPlayers = 2;
        }
    }

    public static bool UpdateHostSettings(LobbySettings settings, ParsedLobbySettings parsed)
    {
        if (!IsHosting) return false;
        var previous = CreateSettingsPacket();
        baselineHostSettings = settings.Clone();
        baselineSettingsUpdated = true;
        var effective = MapGameRules.Effective(settings);
        lock (statusLock)
            ApplyHostSettings(effective, ReferenceEquals(effective, settings) ? parsed : effective.Parse(parsed.MaxPlayers), true);
        TeamSystem.Configure(TeamsEnabled, TeamsCfg, RacewarEnabled);
        RefreshHostBrutalMode();
        lock (statusLock) maxPlayers = Math.Max(2, Math.Min(64, parsed.MaxPlayers));
        var current = CreateSettingsPacket();
        Send(current);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (GameManager.main != null && scene != "LevelSelect" && scene != "LevelEditor")
        {
            var changes = DescribeSettingsChanges(previous, current);
            if (changes.Count > 0)
            {
                BroadcastSystemChat("Lobby settings changed:");
                foreach (var change in changes) BroadcastSystemChat(change);
            }
        }
        return true;
    }

    private static LobbySettings? baselineHostSettings;
    private static bool baselineSettingsUpdated;

    internal static void RefreshMapGameRules()
    {
        if (!IsHosting || baselineHostSettings == null) return;
        var effective = MapGameRules.Effective(baselineHostSettings);
        lock (statusLock) ApplyHostSettings(effective, effective.Parse(MaxPlayers), baselineSettingsUpdated);
        TeamSystem.Configure(TeamsEnabled, TeamsCfg, RacewarEnabled);
        RefreshHostBrutalMode();
        Send(CreateSettingsPacket());
    }

    public static List<string> DescribeSettingsChanges(SettingsPacket previous, SettingsPacket current)
    {
        var changes = new List<string>();
        foreach (var field in typeof(SettingsPacket).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
        {
            if (field.Name is nameof(SettingsPacket.SawTunerRevision) or nameof(SettingsPacket.Revision)) continue;
            if (field.Name == nameof(SettingsPacket.SawTuner))
            {
                if (previous.SawTuner != current.SawTuner)
                    changes.Add("SawTuner updated (" + SawTunerValues.Parse(current.SawTuner).Count + " overrides).");
                continue;
            }
            var before = field.GetValue(previous);
            var after = field.GetValue(current);
            if (Equals(before, after)) continue;
            var label = System.Text.RegularExpressions.Regex.Replace(field.Name, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ").Replace("Pvp", "PvP");
            changes.Add(label + ": " + FormatSettingValue(before) + " to " + FormatSettingValue(after));
        }
        return changes;
    }

    private static string FormatSettingValue(object value)
    {
        if (value is bool enabled)
            return enabled ? "On" : "Off";
            
        var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        return string.IsNullOrEmpty(text) ? "(empty)" : text.Replace('\r', ' ').Replace('\n', ' ');
    }

    private static int settingsRevision;
    private static int receivedSettingsRevision;

    private static SettingsPacket CreateSettingsPacket()
    {
        lock (statusLock)
        {
            var tuning = SawTuner.Snapshot;
            return new SettingsPacket(PvpEnabled, CanGrabPlayers, GrabOnlyUnconscious, AllowRespawn,
                RespawnAtStart, (ushort)RespawnTimeSeconds, (byte)MaxPlayers, PlayerCollisions, CheatsEnabled,
                AllowSwap, AllowScaleChanging, InitialScale, BrutalModeEnabled, AllowObserver, TeamsEnabled, TeamsCfg,
                StartingWeapon, RespawnWeapon, StartingAmmo, RespawnAmmo, (ushort)NumberOfLives, AutoRestart,
                HealthFactor, RegenFactor, BlackoutEnabled, RestrictLightEnabled, GunGameEnabled, GGSequence, GGOnDeath, UniformHP, UHPValue, PropHuntEnabled, PropHuntTime, PropHuntHunters, PropHuntShotPenalty, PropHuntShotHealing, PropHuntTelekinesisPenalty, PropHuntTelekinesisInterval, PropHuntStunCooldown, PropHuntChangeCooldown, NoNpcs, PropHuntLocator, PropHuntLocatorCooldown, HeadlampRadius, HeadlampAngle, tuning.Revision, tuning.Overrides, tuning.Players, tuning.Npcs, TurnOffLamps, ++settingsRevision, WeaponPickupEnabled, FriendlyFire, DefaultScoring, DefaultWinConditions, RacewarEnabled);
        }
    }

    private static void ApplyHostSettings(LobbySettings settings, ParsedLobbySettings parsed, bool updating)
    {
        SawTuner.Configure(settings.SawTuner, settings.SawTunerPlayers, settings.SawTunerNpcs);
        PropHuntLocator = settings.PropHuntLocator;
        PropHuntLocatorCooldown = LobbySettings.ParsePropHuntValue(settings.PropHuntLocatorCooldown, 30f, 0f, 3600f);
        PropHuntEnabled = settings.PropHunt;
        PropHuntShotPenalty = LobbySettings.ParsePropHuntValue(settings.PropHuntShotPenalty, 5f, 0f, 100f);
        PropHuntShotHealing = LobbySettings.ParsePropHuntValue(settings.PropHuntShotHealing, 15f, 0f, 100f);
        PropHuntTelekinesisPenalty = LobbySettings.ParsePropHuntValue(settings.PropHuntTelekinesisPenalty, 5f, 0f, 100f);
        PropHuntTelekinesisInterval = LobbySettings.ParsePropHuntValue(settings.PropHuntTelekinesisInterval, 0.5f, 0.01f, 3600f);
        PropHuntStunCooldown = LobbySettings.ParsePropHuntValue(settings.PropHuntStunCooldown, 30f, 0f, 3600f);
        PropHuntChangeCooldown = LobbySettings.ParsePropHuntValue(settings.PropHuntChangeCooldown, 30f, 0f, 3600f);
        PropHuntHunters = (byte)(int.TryParse(settings.PropHuntHunters, out var hunters) ? Math.Max(1, Math.Min(63, hunters)) : 1);
        PropHuntTime = (ushort)(int.TryParse(settings.PropHuntTime, out var duration) ? Math.Max(1, Math.Min(3600, duration)) : 300);
        PvpEnabled = settings.PropHunt || settings.Pvp;
        CanGrabPlayers = settings.PropHunt || settings.CanGrab;
        GrabOnlyUnconscious = !settings.PropHunt && settings.CanGrab && settings.GrabOnlyUnconscious;
        AllowRespawn = !settings.PropHunt && settings.AllowRespawn;
        AutoRestart = !settings.PropHunt && settings.AutoRestart;
        RespawnTimeSeconds = Math.Max(0, Math.Min(3600, parsed.RespawnTime));
        NumberOfLives = Math.Max(0, Math.Min(ushort.MaxValue, parsed.NumberOfLives));
        RespawnAtStart = updating ? settings.AllowRespawn && settings.RespawnAtStart : settings.RespawnAtStart;
        PlayerCollisions = settings.PlayerCollisions;
        CheatsEnabled = !settings.PropHunt && settings.Cheats;
        AllowSwap = !settings.PropHunt && settings.AllowSwap;
        AllowScaleChanging = !settings.PropHunt && settings.AllowScaleChanging;
        InitialScale = settings.PropHunt ? 1f : AvatarScaleHandler.Clamp(parsed.InitialScale);
        AllowObserver = settings.AllowObserver;
        TeamsEnabled = !settings.PropHunt && settings.Teams;
        RacewarEnabled = TeamsEnabled && settings.Racewar;
        TeamsCfg = settings.TeamsCfg ?? "";
        StartingWeapon = settings.StartingWeapon ?? "Default";
        RespawnWeapon = settings.RespawnWeapon ?? "Default";
        GunGameEnabled = !settings.PropHunt && settings.GunGame;
        GGSequence = settings.GGSequence ?? "";
        GGOnDeath = settings.GGOnDeath;
        StartingAmmo = settings.StartingAmmo ?? LobbyAmmoRules.StartingDefault;
        RespawnAmmo = settings.RespawnAmmo ?? LobbyAmmoRules.RespawnDefault;
        UniformHP = settings.UniformHP;
        UHPValue = LobbyHealthRule.ClampUniformHPValue(parsed.UHPValue);
        HealthFactor = LobbyHealthRule.Clamp(parsed.HealthFactor);
        RegenFactor = LobbyRegenRule.Clamp(parsed.RegenFactor);
        NoNpcs = settings.NoNpcs;
        BlackoutEnabled = settings.Blackout;
        TurnOffLamps = settings.TurnOffLamps;
        WeaponPickupEnabled = MapGameRules.WeaponPickupEnabled ?? true;
        FriendlyFire = MapGameRules.FriendlyFire;
        DefaultScoring = MapGameRules.DefaultScoring;
        DefaultWinConditions = MapGameRules.DefaultWinConditions;
        RestrictLightEnabled = settings.RestrictLight;
        HeadlampRadius = parsed.HeadlampRadius;
        HeadlampAngle = parsed.HeadlampAngle;
    }

    private static string NormalizePlayerName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Player";
        var normalized = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return normalized.Length > 32 ? normalized.Substring(0, 32) : normalized;
    }

    private sealed class NpcTransfer
    {
        internal readonly int TotalLength;
        internal readonly byte[][] Chunks;
        internal int Received;

        internal NpcTransfer(int totalLength, int chunkCount)
        {
            TotalLength = totalLength;
            Chunks = new byte[chunkCount][];
        }
    }

    private sealed class CustomLevelTransfer
    {
        internal readonly int TransferId;
        internal readonly int TotalLength;
        internal readonly byte[][] Chunks;
        internal int Received;

        internal CustomLevelTransfer(int transferId, int totalLength, int chunkCount)
        {
            TransferId = transferId;
            TotalLength = totalLength;
            Chunks = new byte[chunkCount][];
        }
    }

    private sealed class P2PPeer
    {
        internal IPEndPoint CandidateEndpoint;
        internal int? SessionSequence;
        internal IPEndPoint Endpoint; // main
        internal IPEndPoint LocalEndpoint; // local network
        internal bool Connected;
        internal long NextProbeTicks;
    }

    private sealed class ChatMessage
    {
        internal ushort PeerId;
        internal PeerState Connection;
        internal string Message = "";
        internal bool System;
    }

    private sealed class PeerIdentity
    {
        internal ushort PeerId;
        internal string Identity = "";
    }

    private sealed class PeerPacket<TPacket>
    {
        internal ushort PeerId;
        internal PeerState Connection;
        internal TPacket Packet;
    }

}

internal struct NetworkDebugStats
{
    internal int PingMs;
    internal int ReceivedBytesPerSecond;
    internal int SentBytesPerSecond;
    internal int SentNpcBytesPerSecond;
    internal int SentWorldBytesPerSecond;
    internal int SentAvatarBytesPerSecond;
    internal int SentOtherBytesPerSecond;
    internal float PacketLossPercent;
}
