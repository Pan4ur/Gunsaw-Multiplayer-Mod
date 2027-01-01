using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using DiscordIPC.Internal;
using GunsawMultiplayer.Sawdium;
using HarmonyLib;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(CWF, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class GunsawMultiplayerPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.gunsaw.multiplayer";
    public const string PluginName = "Gunsaw Multiplayer";
    public const string PluginVersion = "0.5.5";
    private const string ReleasesApiUrl = "https://api.github.com/repos/Pan4ur/Gunsaw-Multiplayer-Mod/releases/latest";
    internal const string CustomLevelsUrl = "https://github.com/jimmyking9999999/gunsaw-level-editor-plus/raw/refs/heads/main/Levels.json";
    private const string ServersUrl = "https://raw.githubusercontent.com/Pan4ur/Gunsaw-Multiplayer-Mod/main/Assets/servers.json";
    private const string DefaultLobbyServer = "pl.expie.fun";
    private const string DefaultRelayServer = "udp://" + DefaultLobbyServer + ":27015";
    private const string HostedLobbyMissingMessage = "The lobby no longer exists on the server. Create it again.";
    private const string CWF = "com.Jimmyking.CustomWeaponFramework";

    internal static GunsawMultiplayerPlugin Instance { get; private set; }
    internal int UnityThreadId { get; private set; }

    internal readonly List<LobbyInfo> lobbies = [];
    internal readonly List<ServerInfo> servers = [];
    internal bool customLevelCatalogReady;
    internal string customLevelCatalogError = "";
    internal bool serverListLoading;
    internal string serverListError = "";
    internal ConfigEntry<string> masterUrl;
    internal bool firstBoot;
    private ConfigEntry<string> savedPlayerName;
    private ConfigEntry<string> savedLobbyName;
    private ConfigEntry<bool>? winterDecorations;
    private ConfigEntry<bool>? allowMapGameRules;
    private ConfigEntry<string>? mapChangeTargets;
    private ConfigEntry<bool> sawdiumEnabled;
    private ConfigEntry<bool> sawdiumSkyEnabled;
    private ConfigEntry<bool> sawdiumOriginalTextures;
    private SawdiumRuntime? sawdium;
    internal bool SawdiumAvailable => !HeadlessLobbyService.IsHeadlessMode;
    internal bool SawdiumEnabled => sawdiumEnabled.Value;
    internal bool SawdiumSkyEnabled => sawdiumSkyEnabled.Value;
    internal bool WinterDecorationsEnabled => winterDecorations?.Value == true;
    internal bool AllowsMapGameRules => allowMapGameRules?.Value == true;
    private readonly List<Func<bool>> lobbySettingSavers = [];
    private readonly List<LobbyPreset> lobbyPresets = [];
    internal bool visible;
    internal string status = "Select an option.";
    internal string updateStatus = "Checking for updates..."; 
    internal string lobbyServerAddress = DefaultLobbyServer;
    internal string lobbyName = "Lobby";
    internal string playerName = "Player";
    internal LobbySettings lobbySettings = new();
    internal string customLevelJson = "";
    internal string customLevelCode = "";
    private string receivedCustomLevelJson = "";
    private string receivedCustomLevelHash = "";
    private string loadedCustomLevelHash = "";
    private int receivedCustomLevelTransferId;
    private bool waitingForCustomLevel;
    private int waitingForCustomLevelTransferId;
    private string waitingForCustomLevelHash = "";
    private string requestedHostScene = "";
    private bool pendingHostDisconnect;
    private float customLevelPhysicsRefreshUntil;
    private float nextCustomLevelPhysicsRefresh;
    private LocalPlayerReplication avatarReplication;
    private WorldReplication worldReplication;
    private NpcReplication npcReplication;
    private MultiplayerHud multiplayerHud;
    private ChatCommandSystem _chatCommandSystem;
    private MultiplayerLobbyUi multiplayerLobbyUi;
    private MultiplayerReplicationDebugMode replicationDebugMode;
    private HeadlessLobbyService headlessLobbyService;
    private string hostedLobbyId = "";
    private string hostedLobbyDisplayName = "";
    private string editedLocalLevelCode = "";
    private string editedLocalLevelName = "";
    private string hostRelayKey = "";
    private float nextHeartbeat;
    private bool heartbeatInFlight;
    private int heartbeatFailures;
    private float hostedLobbyClosedNoticeUntil;
    internal string? HostedLobbyWarning => Time.unscaledTime < hostedLobbyClosedNoticeUntil
        ? HostedLobbyMissingMessage
        : heartbeatFailures >= 2 ? "Lobby server unreachable. Players may be unable to join." : null;
    private int lastHostedPeerListRevision = -1;
    private bool shuttingDown;
    private bool joinInProgress;
    internal bool CreatingLobby { get; private set; }
    internal bool UpdatingLobby { get; private set; }
    private int lobbyRefreshVersion;
    private string joinedLobbyId = "";
    private int updateCheckInProgress;
    private readonly object joinLock = new ();
    private readonly Queue<Action> mainThreadActions = new ();
    private readonly object mainThreadActionsLock = new ();
    public static WorldReplication World;

    private void Awake()
    {
        KeepMultiplayerRunningInBackground();
        Instance = this;
        UnityThreadId = Environment.CurrentManagedThreadId;
        NametagSettings.Initialize();
        _chatCommandSystem = new ChatCommandSystem();
        firstBoot = !File.Exists(Config.ConfigFilePath);
        masterUrl = Config.Bind("Network", "MasterUrl", "https://" + DefaultLobbyServer, "Lobby directory URL.");
        string normalizedServer;
        if (TryNormalizeServerAddress(masterUrl.Value, out normalizedServer)) masterUrl.Value = normalizedServer;
        lobbyServerAddress = DisplayServerAddress(masterUrl.Value);
        savedPlayerName = Config.Bind("Lobby", "PlayerName", playerName, "Name shown to other players.");
        savedLobbyName = Config.Bind("Lobby", "LobbyName", lobbyName, "Default name for new lobbies.");
        winterDecorations = Config.Bind("Lobby", "WinterDecorations", true, "Show seasonal lobby decorations.");
        allowMapGameRules = Config.Bind("Lobby", "AllowMapGameRules", false, "Allow custom maps to override gameplay rules for the current map.");
        mapChangeTargets = Config.Bind("Lobby", "MapChangeTargets", "", "Local map names, separated by semicolons, that map logic can load.");
        sawdiumEnabled = Config.Bind("Sawdium", "Enabled", true, "Enable client-side Sawdium optimizations.");
        sawdiumSkyEnabled = Config.Bind("Sawdium", "OptimizeSky", true, "Enable the optimized sky for weak GPUs.");
        sawdiumOriginalTextures = Config.Bind("Sawdium", "PreferOriginalSpriteTextures", true, "Keep original sprite textures where no secondary texture is needed.");
        lobbySettingSavers.AddRange(LobbySettingsSchema.BindConfig(Config, () => lobbySettings));
        playerName = savedPlayerName.Value;
        lobbyName = savedLobbyName.Value;
        LoadLobbyPresets();
        headlessLobbyService = new HeadlessLobbyService(this);
        GraffitiSystem.Initialize(headlessLobbyService.IsEnabled);
        headlessLobbyService.Initialize();
        var harmony = new Harmony(PluginGuid);
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(GunsawMultiplayerPlugin).Assembly))
            if (type.Namespace != typeof(SawdiumRuntime).Namespace)
                harmony.CreateClassProcessor(type).Patch();
        CustomWeaponsCompatibility.Initialize();
        avatarReplication = gameObject.AddComponent<LocalPlayerReplication>();
        if (!headlessLobbyService.IsEnabled)
        {
            gameObject.AddComponent<PlayerEmotes>();
            gameObject.AddComponent<AmmoShareMenu>();
        }
        gameObject.AddComponent<NetworkAvatarManager>();
        worldReplication = gameObject.AddComponent<WorldReplication>();
        gameObject.AddComponent<LevelEditorReplication>();
        npcReplication = gameObject.AddComponent<NpcReplication>();
        multiplayerHud = gameObject.AddComponent<MultiplayerHud>();
        replicationDebugMode = gameObject.AddComponent<MultiplayerReplicationDebugMode>();
        multiplayerLobbyUi = gameObject.AddComponent<MultiplayerLobbyUi>();
        World = worldReplication;
        Logger.LogInfo("Gunsaw Multiplayer " + PluginVersion + " loaded.");
        LoadCustomLevelCatalog();
        CheckForUpdates(false);
        RPCManager.CheckInstance();
        EmbeddedAudioLoader.Init();
    }

    private void Start()
    {
        KeepMultiplayerRunningInBackground();
        headlessLobbyService.Start();
        if (SawdiumAvailable)
        {
            sawdium = gameObject.AddComponent<SawdiumRuntime>();
            sawdium.Initialize(Logger, sawdiumOriginalTextures.Value, SawdiumEnabled, SawdiumSkyEnabled);
            WarmupFpsPatch.Install(Logger, sawdium.GetWarmupPercent);
        }
        else if (!HeadlessLobbyService.IsHeadlessMode)
            Logger.LogWarning("[Sawdium] The standalone plugin is installed. Remove it to use the integrated Sawdium settings.");
    }

    internal void SetSawdiumEnabled(bool value)
    {
        sawdiumEnabled.Value = value;
        sawdium?.SetActive(value);
    }

    internal void SetSawdiumSkyEnabled(bool value)
    {
        sawdiumSkyEnabled.Value = value;
        sawdium?.SetSky(value);
    }

    public static void LogInfo(string m)
    {
        Instance?.Logger.LogInfo(m);
    }

    private void OnApplicationFocus(bool focused)
    {
        KeepMultiplayerRunningInBackground();
    }

    private void OnApplicationPause(bool paused)
    {
        KeepMultiplayerRunningInBackground();
    }

    private void KeepMultiplayerRunningInBackground()
    {
        Application.runInBackground = true;
        if (headlessLobbyService != null && headlessLobbyService.KeepRunning()) return;
        
        MultiplayerTimeControl.KeepMultiplayerActive();
    }
    
    private void Update()
    {
        KeepMultiplayerRunningInBackground();
        if (headlessLobbyService.UpdateEarly()) return;
        while (true)
        {
            Action action;
            lock (mainThreadActionsLock)
            {
                if (mainThreadActions.Count == 0) break;
                action = mainThreadActions.Dequeue();
            }
            action();
        }
        MultiplayerSession.UpdateConnection();
        MapGameRules.ObserveScene(SceneManager.GetActiveScene().handle);
        AdvancedLogicPlayerActions.PumpNetwork();
        AdvancedLogicAutomaticRespawn.PumpNetwork();
        AdvancedLogicControlledDeath.Pump();
        MultiplayerSession.UpdateAddonChannels();
        ushort suggestingPeer;
        CustomLevelSuggestionPacket suggestion;
        while (MultiplayerSession.TryTakeCustomLevelSuggestion(out suggestingPeer, out suggestion))
        {
            if (HeadlessLobbyService.IsHeadlessServer && headlessLobbyService.IsOperator(suggestingPeer))
                AcceptCustomLevelSuggestion(suggestion);
            else
                multiplayerLobbyUi?.ShowCustomLevelSuggestion(MultiplayerSession.PlayerName(suggestingPeer), suggestion);
        }
        TeamSystem.Tick();
        ScoreboardSystem.Tick();
        PropHuntSystem.Tick();
        GunGameRule.Tick();
        AutoRestartSystem.Tick(MultiplayerSession.AutoRestart);
        MultiplayerSession.SyncBrutalMode();
        BlackoutRule.Tick();
        ObserverSystem.Tick();
        if (MultiplayerSession.IsHosting)
        {
            ushort disconnectedPeer;
            while (MultiplayerSession.TryTakePeerDisconnected(out disconnectedPeer))
                RemoveHostedPeer(disconnectedPeer);
        }
        LoadDistanceSystem.Apply();
        MultiplayerSession.NoteHostSceneHandle(SceneManager.GetActiveScene().handle);
        MultiplayerSession.SetHostScene(SceneManager.GetActiveScene().name);
        headlessLobbyService.UpdateLobby();
        if (Time.unscaledTime < customLevelPhysicsRefreshUntil &&
            Time.unscaledTime >= nextCustomLevelPhysicsRefresh)
        {
            nextCustomLevelPhysicsRefresh = Time.unscaledTime + 0.25f;
            NetworkAvatarManager.ForceRefreshRemotePhysics();
        }
        var sessionName = MultiplayerSession.IsHosting || MultiplayerSession.IsConnected ? MultiplayerSession.LocalPlayerName : playerName;
        multiplayerHud.Configure(sessionName, MultiplayerSession.IsHosting ? hostedLobbyDisplayName : lobbyName, visible);
        multiplayerLobbyUi.Configure(this);

        if (!heartbeatInFlight && MultiplayerSession.IsHosting && !string.IsNullOrEmpty(hostedLobbyId) &&
            lastHostedPeerListRevision != MultiplayerSession.PeerListRevision)
        {
            lastHostedPeerListRevision = MultiplayerSession.PeerListRevision;
            nextHeartbeat = Time.unscaledTime + 10f;
            SendHeartbeat();
        }
        else if (!string.IsNullOrEmpty(hostedLobbyId) && Time.unscaledTime >= nextHeartbeat)
        {
            nextHeartbeat = Time.unscaledTime + 10f;
            SendHeartbeat();
            MultiplayerSession.ResendHostScene();
        }

        string connectionMessage;
        if (MultiplayerSession.TryTakeStatus(out connectionMessage))
            status = connectionMessage;

        if (MultiplayerSession.TryTakeHostDisconnected()) pendingHostDisconnect = true;
        if (pendingHostDisconnect)
        {
            if (!LevelEditorReplication.PrepareSceneChange()) return;
            EndLocalLevelEditing();
            pendingHostDisconnect = false;
            joinedLobbyId = "";
            status = "Host closed the lobby.";
            Time.timeScale = 1f;
            if (SceneManager.GetActiveScene().name != "LevelSelect")
                SceneManager.LoadScene("LevelSelect");
            return;
        }

        string incomingCustomLevel;
        int incomingCustomLevelTransferId;
        if (MultiplayerSession.TryTakeCustomLevel(out incomingCustomLevel, out incomingCustomLevelTransferId))
        {
            try
            {
                var levelJson = CustomLevelCode.DecodeAndValidateLevelCode(incomingCustomLevel, 8 * 1024 * 1024);
                RPCManager.CheckInstance();
                RPCManager.instance?.UpdateCustomLevel(incomingCustomLevel);
                CustomLevelProgress.SetActive(incomingCustomLevel);
                receivedCustomLevelJson = levelJson;
                receivedCustomLevelHash = CustomLevelProgress.GetHash(incomingCustomLevel);
                receivedCustomLevelTransferId = incomingCustomLevelTransferId;
                if (waitingForCustomLevel && (!string.IsNullOrEmpty(waitingForCustomLevelHash)
                    ? receivedCustomLevelHash == waitingForCustomLevelHash
                    : waitingForCustomLevelTransferId == 0 || waitingForCustomLevelTransferId == incomingCustomLevelTransferId))
                {
                    StartCustomLevelLocally(receivedCustomLevelJson);
                    loadedCustomLevelHash = receivedCustomLevelHash;
                    waitingForCustomLevel = false;
                    waitingForCustomLevelTransferId = 0;
                    waitingForCustomLevelHash = "";
                }
            }
            catch (Exception e) { status = "Could not load custom level from host: " + e.Message; }
        }

        string sceneToLoad;
        bool sceneReload, sceneEpochAdvanced;
        int sceneCustomLevelTransferId;
        string sceneCustomLevelHash;
        if (MultiplayerSession.TryTakeScene(out sceneToLoad, out sceneReload, out sceneEpochAdvanced,
            out sceneCustomLevelTransferId, out sceneCustomLevelHash))
        {
            var activeScene = SceneManager.GetActiveScene().name;
            var mustReload = sceneReload || (sceneEpochAdvanced && sceneToLoad == activeScene) ||
                (sceneToLoad == "LevelLoader" && !string.IsNullOrEmpty(sceneCustomLevelHash) && sceneCustomLevelHash != loadedCustomLevelHash);
            if (!mustReload && (sceneToLoad == requestedHostScene || sceneToLoad == activeScene))
            {
                status = "Already in host scene " + sceneToLoad + ".";
                return;
            }
            if (!LevelEditorReplication.PrepareSceneChange())
            {
                MultiplayerSession.DeferScene(sceneToLoad, sceneReload, sceneEpochAdvanced, sceneCustomLevelTransferId, sceneCustomLevelHash);
                return;
            }
            requestedHostScene = sceneToLoad;
            LocalPlayerReplication.ResetExhaustedLives();
            ObserverSystem.ResetForLevelChange(mustReload);
            if (sceneToLoad == "LevelLoader")
            {
                var matches = !string.IsNullOrEmpty(sceneCustomLevelHash)
                    ? receivedCustomLevelHash == sceneCustomLevelHash
                    : sceneCustomLevelTransferId == 0 || receivedCustomLevelTransferId == sceneCustomLevelTransferId;
                if (matches && !string.IsNullOrEmpty(receivedCustomLevelJson))
                {
                    StartCustomLevelLocally(receivedCustomLevelJson);
                    loadedCustomLevelHash = receivedCustomLevelHash;
                    waitingForCustomLevel = false;
                    waitingForCustomLevelTransferId = 0;
                    waitingForCustomLevelHash = "";
                }
                else
                {
                    waitingForCustomLevel = true;
                    waitingForCustomLevelTransferId = sceneCustomLevelTransferId;
                    waitingForCustomLevelHash = sceneCustomLevelHash;
                    status = "Receiving custom level from host...";
                }
                return;
            }
            waitingForCustomLevel = false;
            waitingForCustomLevelTransferId = 0;
            waitingForCustomLevelHash = "";
            receivedCustomLevelJson = "";
            receivedCustomLevelHash = loadedCustomLevelHash = "";
            receivedCustomLevelTransferId = 0;
            status = mustReload ? "Host restarted the level. Reloading..." : "Loading host scene " + sceneToLoad + "...";
            EndLocalLevelEditing();
            SceneManager.LoadScene(sceneToLoad);
        }

        if (PaperNoteMenu.BlocksInput || MultiplayerLobbyUi.IsOpenInGame || MultiplayerHud.IsTyping || Controls.IsTextInputSelected || (multiplayerHud != null && multiplayerHud.ChatOpen)) return;
        if (Input.GetKeyDown(Controls.keys[Controls.PAIN_SOUND]) && !ArsenalMenu.ConsumesWhineKey(Controls.keys[Controls.PAIN_SOUND]) && (Controls.keys[Controls.PAIN_SOUND] != KeyCode.B || !PaperNoteRuntime.CanOpen))
        {
            var body = PlayerScript.player?.bodyScript;
            if (body != null)
            {
                body.screamTime = -1;
                body.DoGrunt();
            }
        }
        if (Input.GetKey(KeyCode.Space) && Input.GetKey(KeyCode.End) && Input.GetKeyDown(KeyCode.R))
        {
            multiplayerHud.ToggleReplicationDebugOverlay();
            return;
        }
        if (Input.GetKey(KeyCode.Space) && Input.GetKey(KeyCode.End) && Input.GetKeyDown(KeyCode.L))
        {
            replicationDebugMode.Toggle();
            return;
        }
        if (Input.GetKey(KeyCode.Space) && Input.GetKey(KeyCode.End) && Input.GetKeyDown(KeyCode.S))
        {
            multiplayerHud.ToggleNetworkStats();
            return;
        }
    }

    internal void SaveLobbyPreferences()
    {
        if (MultiplayerSession.IsConnected && !MultiplayerSession.IsHosting) return;
        var changed = LobbySettingsSchema.SetIfChanged(savedPlayerName, playerName);
        changed |= LobbySettingsSchema.SetIfChanged(savedLobbyName, lobbyName);
        foreach (var save in lobbySettingSavers) changed |= save();
        if (changed) Config.Save();
    }

    internal IReadOnlyList<LobbyPreset> LobbyPresets => lobbyPresets;

    internal void SaveLobbyPreset(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new InvalidOperationException("Preset name is empty.");
        if (name.Length > 32) name = name.Substring(0, 32);
        var preset = CreateLobbyPreset(name);
        var index = lobbyPresets.FindIndex(item => string.Equals(item.name, name, StringComparison.OrdinalIgnoreCase));
        var updated = new List<LobbyPreset>(lobbyPresets);
        if (index >= 0) updated[index] = preset;
        else updated.Add(preset);
        LobbyPresetStore.Save(updated);
        lobbyPresets.Clear();
        lobbyPresets.AddRange(updated);
    }

    internal void ApplyLobbyPreset(LobbyPreset preset)
    {
        if (preset?.settings == null) return;
        lobbySettings = preset.settings.Clone();
        SaveLobbyPreferences();
    }

    internal void DeleteLobbyPreset(LobbyPreset preset)
    {
        if (preset == null || !lobbyPresets.Contains(preset)) return;
        var updated = new List<LobbyPreset>(lobbyPresets);
        updated.Remove(preset);
        LobbyPresetStore.Save(updated);
        lobbyPresets.Clear();
        lobbyPresets.AddRange(updated);
    }

    private LobbyPreset CreateLobbyPreset(string name)
    {
        return new LobbyPreset { name = name, settings = lobbySettings.Clone() };
    }

    private void LoadLobbyPresets()
    {
        lobbyPresets.Clear();
        try { lobbyPresets.AddRange(LobbyPresetStore.Load()); }
        catch (Exception e) { Logger.LogInfo("Could not load lobby presets: " + e.Message); }
    }

    internal void RefreshLobbies()
    {
        var version = ++lobbyRefreshVersion;
        var addresses = servers.Select(server => server.address).ToList();
        addresses.Add(masterUrl.Value);
        lobbies.Clear();
        status = "Refreshing lobbies...";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                using var client = new WebClient();
                addresses.AddRange(ParseServerList(client.DownloadString(ServersUrl)).Select(server => server.address));
            }
            catch (Exception exception) { Logger.LogInfo("Could not refresh server catalog: " + exception.Message); }
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var address in addresses)
                if (TryNormalizeServerAddress(address, out var normalized)) targets.Add(normalized);
            var unavailable = 0;
            System.Threading.Tasks.Parallel.ForEach(targets, server =>
            {
                try
                {
                    var listed = ParseAndSortLobbies(HttpAt(server, "GET", "/v1/lobbies", null, null));
                    foreach (var lobby in listed) lobby.server = server;
                    RunOnMainThread(() =>
                    {
                        if (version != lobbyRefreshVersion) return;
                        lobbies.AddRange(listed);
                        lobbies.Sort((x, y) => x.name.CompareTo(y.name));
                        status = "Found " + lobbies.Count + " lobby(ies). Refreshing...";
                    });
                }
                catch (Exception exception)
                {
                    Interlocked.Increment(ref unavailable);
                    Logger.LogInfo("Lobby server unavailable (" + server + "): " + exception.Message);
                }
            });
            RunOnMainThread(() =>
            {
                if (version != lobbyRefreshVersion) return;
                status = "Found " + lobbies.Count + " lobby(ies)." +
                    (unavailable == 0 ? "" : " Unavailable servers: " + unavailable + ".");
            });
        });
    }

    internal void ConnectLobbyServer()
    {
        if (MultiplayerSession.IsHosting)
        {
            status = "Close the hosted lobby before changing lobby server.";
            return;
        }
        string normalized;
        if (!TryNormalizeServerAddress(lobbyServerAddress, out normalized))
        {
            status = "Invalid lobby server address.";
            return;
        }
        masterUrl.Value = normalized;
        Config.Save();
        lobbyServerAddress = DisplayServerAddress(normalized);
        lobbies.Clear();
        status = "Connecting to lobby server " + lobbyServerAddress + "...";
        RefreshLobbies();
    }

    internal void RefreshServerList()
    {
        if (serverListLoading) return;
        serverListLoading = true;
        serverListError = "";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var loaded = ParseServerList(new WebClient().DownloadString(ServersUrl));
                if (loaded.Count == 0) throw new InvalidDataException("The server list is empty.");
                foreach (var server in loaded)
                {
                    server.address = server.address.Trim();
                    server.location = string.IsNullOrWhiteSpace(server.location) ? "Unknown location" : server.location.Trim();
                    server.pingMs = MeasureServerPing(server.address);
                }
                RunOnMainThread(() =>
                {
                    servers.Clear();
                    servers.AddRange(loaded);
                    serverListLoading = false;
                });
            }
            catch (Exception exception)
            {
                RunOnMainThread(() =>
                {
                    serverListError = exception.Message;
                    serverListLoading = false;
                });
            }
        });
    }

    internal void SelectLobbyServer(string address)
    {
        lobbyServerAddress = address ?? "";
        ConnectLobbyServer();
    }

    private static int MeasureServerPing(string address)
    {
        try
        {
            using (var ping = new System.Net.NetworkInformation.Ping())
            {
                var reply = ping.Send(address, 1500);
                return reply != null && reply.Status == System.Net.NetworkInformation.IPStatus.Success && reply.RoundtripTime <= int.MaxValue ? (int)reply.RoundtripTime : -1;
            }
        }
        catch { return -1; }
    }

    private static List<ServerInfo> ParseServerList(string source)
    {
        var servers = new List<ServerInfo>();
        var matches = Regex.Matches(source ?? "", "\\{\\s*\\\"address\\\"\\s*:\\s*\\\"(?<address>(?:\\\\.|[^\\\"])*)\\\"\\s*,\\s*\\\"location\\\"\\s*:\\s*\\\"(?<location>(?:\\\\.|[^\\\"])*)\\\"\\s*\\}", RegexOptions.Singleline);
        foreach (Match match in matches)
        {
            var address = Regex.Unescape(match.Groups["address"].Value).Trim();
            if (string.IsNullOrWhiteSpace(address) || servers.Exists(item => string.Equals(item.address, address, StringComparison.OrdinalIgnoreCase))) continue;
            servers.Add(new ServerInfo { address = address, location = Regex.Unescape(match.Groups["location"].Value) });
        }
        return servers;
    }

    internal void PasteCustomLevel()
    {
        var clipboard = (GUIUtility.systemCopyBuffer ?? "").Trim();
        if (string.IsNullOrEmpty(clipboard))
        {
            status = "Clipboard does not contain a custom level.";
            return;
        }
        try
        {
            var levelJson = CustomLevelCode.DecodeAndValidateLevelCode(clipboard, 8 * 1024 * 1024);
            CustomLevelProgress.ClearActive();
            customLevelJson = levelJson;
            customLevelCode = Compression.Compress(levelJson);
            status = "Custom level loaded (" + Encoding.UTF8.GetByteCount(levelJson) / 1024 + " KiB).";
        }
        catch (Exception exception)
        {
            customLevelJson = "";
            status = "Could not load custom level: " + exception.Message;
        }
    }

    internal void StartCustomLevel()
    {
        if (!MultiplayerSession.IsHosting)
        {
            status = "Create a lobby before starting a custom level.";
            return;
        }
        if (string.IsNullOrEmpty(customLevelJson))
        {
            status = "Paste a custom level first.";
            return;
        }
        try
        {
            StartHostedCustomLevel(customLevelJson, customLevelCode);
        }
        catch (Exception e) { status = "Could not start custom level: " + e.Message; }
    }

    internal void ChangeMapFromLogic(string name)
    {
        name = name.Trim();
        if (!MultiplayerSession.IsHosting || name.Length is 0 or > 128
            || mapChangeTargets?.Value.Split(';').Any(target => string.Equals(target.Trim(), name, StringComparison.OrdinalIgnoreCase)) != true)
            throw new InvalidOperationException("The host has not allowed this Change Map target.");
        if (SceneLoader.main == null || SceneLoader.main.isLoading)
            throw new InvalidOperationException("The scene loader is busy.");
        try
        {
            var code = CustomLevelBrowserUi.LocalLevelCode(name)
                ?? throw new InvalidOperationException("Change Map requires one local map with the approved name.");
            var json = CustomLevelCode.DecodeAndValidateCatalogLevelCode(code, 4 * 1024 * 1024);
            if (string.Equals(SceneLoader.main.levelEditString, json, StringComparison.Ordinal))
                throw new InvalidOperationException("Use Restart Level to reload the current map.");
            StartHostedCustomLevel(json, code, true);
            customLevelJson = json;
            customLevelCode = code;
        }
        catch (Exception exception) when (exception is IOException or FormatException or ArgumentException)
        {
            throw new InvalidOperationException("The approved local map could not be loaded.", exception);
        }
    }

    private void StartHostedCustomLevel(string json, string code, bool notifyReload = false)
    {
        MultiplayerSession.StartHostCustomLevel(json, code);
        if (notifyReload) MultiplayerSession.NotifyHostSceneReload("LevelLoader", true);
        StartCustomLevelLocally(json);
        RPCManager.CheckInstance();
        RPCManager.instance?.UpdateCustomLevel(code);
    }

    internal void SuggestCustomLevel()
    {
        if (!MultiplayerSession.IsConnected || MultiplayerSession.IsHosting)
        {
            status = "Join a lobby before suggesting a custom level.";
            return;
        }
        
        if (string.IsNullOrWhiteSpace(customLevelJson) || string.IsNullOrWhiteSpace(customLevelCode))
        {
            status = "Load a custom level before suggesting it.";
            return;
        }
        
        var sizeKiB = (Encoding.UTF8.GetByteCount(customLevelJson) + 1023) / 1024;
        MultiplayerSession.SuggestCustomLevel(customLevelCode, sizeKiB);
        status = "Custom level suggestion sent to the host.";
    }

    internal void AcceptCustomLevelSuggestion(CustomLevelSuggestionPacket suggestion)
    {
        if (MultiplayerSession.IsHosting) StartCatalogCustomLevel(suggestion.LevelCode, "Untitled");
    }

    private void LoadCustomLevelCatalog()
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var catalog = new WebClient().DownloadString(CustomLevelsUrl);
                RunOnMainThread(() =>
                {
                    try
                    {
                        CustomLevelBrowserUi.CacheCatalog(catalog);
                        customLevelCatalogReady = true;
                    }
                    catch (Exception exception) { customLevelCatalogError = exception.Message; }
                });
            }
            catch (Exception exception) { RunOnMainThread(() => customLevelCatalogError = exception.Message); }
        });
    }

    internal void StartCatalogCustomLevel(string code, string levelName)
    {
        var hosting = MultiplayerSession.IsHosting;
        try
        {
            var levelJson = CustomLevelCode.DecodeAndValidateCatalogLevelCode(code, hosting ? 4 * 1024 * 1024 : int.MaxValue);
            if (!hosting)
            {
                if (!MultiplayerSession.IsConnected)
                {
                    customLevelJson = levelJson;
                    customLevelCode = code;
                    status = "Starting custom level: " + levelName;
                    StartCustomLevelLocally(levelJson);
                    RPCManager.CheckInstance();
                    RPCManager.instance?.UpdateCustomLevel(code);
                    return;
                }
                var sizeKiB = (Encoding.UTF8.GetByteCount(levelJson) + 1023) / 1024;
                MultiplayerSession.SuggestCustomLevel(code, sizeKiB);
                status = "Custom level suggestion sent to the host.";
                return;
            }
            CustomLevelProgress.SetActive(code);
            customLevelJson = levelJson;
            customLevelCode = code;
            status = "Starting custom level: " + levelName;
            StartCustomLevel();
        }
        catch (Exception e) { status = (hosting ? "Could not load custom level: " : "Could not suggest custom level: ") + e.Message; }
    }

    internal void OpenCustomLevelEditor(string code, string levelName)
    {
        try
        {
            var levelJson = CustomLevelCode.DecodeAndValidateLevelCode(code);
            var loader = SceneLoader.main;
            if (loader == null)
                throw new InvalidOperationException("Scene loader is not ready.");
            if (loader.isLoading)
                throw new InvalidOperationException("A scene change is already in progress.");
            if (!LevelEditorReplication.PrepareSceneChange())
            {
                status = "Could not preserve the current editor changes before opening another level.";
                return;
            }
            loader.levelEditString = levelJson;
            editedLocalLevelCode = code;
            editedLocalLevelName = levelName ?? "Untitled";
            status = "Opening level editor: " + levelName;
            loader.LoadScene("LevelEditor");
        }
        catch (Exception exception)
        {
            status = "Could not open level editor: " + exception.Message;
        }
    }

    internal bool HasLocalLevelEditorTarget => !string.IsNullOrWhiteSpace(editedLocalLevelCode);

    internal void SaveEditedLocalLevel(LevelEditor editor)
    {
        if (editor == null || !HasLocalLevelEditorTarget) return;
        if (!LevelEditorReplication.CanSave(editor))
        {
            editor.SetInfoText("Wait for the editor to synchronize before saving.");
            return;
        }
        try
        {
            var replacementCode = Compression.Compress(editor.GetLevelCode());
            if (multiplayerLobbyUi == null || !multiplayerLobbyUi.SaveEditedLocalLevel(editedLocalLevelCode,editedLocalLevelName, replacementCode))
                throw new InvalidOperationException("The original local level was not found.");
            editedLocalLevelCode = replacementCode;
            editor.SetInfoText("Saved changes to " + editedLocalLevelName + ".");
        }
        catch (Exception exception)
        {
            editor.SetInfoText("Could not save changes: " + exception.Message);
        }
    }

    internal void EndLocalLevelEditing()
    {
        editedLocalLevelCode = "";
        editedLocalLevelName = "";
    }

    internal void StartCustomLevelLocally(string levelJson)
    {
        if (string.IsNullOrWhiteSpace(levelJson)) return;
        var loader = SceneLoader.main;
        if (loader == null) throw new InvalidOperationException("Scene loader is not ready.");
        if (!LevelEditorReplication.PrepareSceneChange())
            throw new InvalidOperationException("Could not preserve the current editor changes before loading the level.");
        EndLocalLevelEditing();
        loader.levelEditString = levelJson;
        customLevelPhysicsRefreshUntil = Time.unscaledTime + 5f;
        nextCustomLevelPhysicsRefresh = 0f;
        status = "Loading custom level...";
        loader.LoadScene("LevelLoader");
    }

    internal void CreateLobby()
    {
        if (CreatingLobby || MultiplayerSession.IsActive) return;
        try
        {
            if (string.IsNullOrWhiteSpace(lobbyName)) lobbyName = "Lobby";
            var parsed = lobbySettings.Parse(4);
            var settings = lobbySettings.Clone();
            var requestedLobbyName = lobbyName;
            var requestedPlayerName = playerName;
            var body = JsonUtility.ToJson(BuildLobbyRequest(settings, parsed, requestedLobbyName, requestedPlayerName, "Host chooses level", 0, false));
            var server = masterUrl.Value.TrimEnd('/');
            CreatingLobby = true;
            status = "Creating lobby...";
            ThreadPool.QueueUserWorkItem(_ => CreateLobbyInDirectory(server, body, settings, parsed, requestedLobbyName, requestedPlayerName));
        }
        catch (Exception e) { CreatingLobby = false; status = "Could not create lobby: " + e.Message; }
    }

    internal void UpdateHostedLobby()
    {
        if (!MultiplayerSession.IsHosting)
        {
            status = "Create a lobby first.";
            return;
        }
        if (string.IsNullOrWhiteSpace(lobbyName)) lobbyName = "Lobby";
        var parsed = lobbySettings.Parse(MultiplayerSession.MaxPlayers);
        if (!MultiplayerSession.UpdateHostSettings(lobbySettings, parsed))
        {
            status = "Could not update lobby settings.";
            return;
        }
        hostedLobbyDisplayName = lobbyName;
        multiplayerLobbyUi.NoteAppliedLobbySettings(lobbySettings, lobbyName);
        status = "Lobby settings updated.";
        GunsawMultiplayer.MultiplayerApi.NotifyHostSettingsApplied();
        if (!string.IsNullOrEmpty(hostedLobbyId) && !string.IsNullOrEmpty(hostRelayKey))
        {
            try
            {
                var body = JsonUtility.ToJson(BuildLobbyRequest(lobbySettings, default, lobbyName, playerName, MultiplayerSession.GetHostMapName(), MultiplayerSession.PlayerCount, true));
                var server = masterUrl.Value.TrimEnd('/');
                var lobbyId = hostedLobbyId;
                var relayKey = hostRelayKey;
                UpdatingLobby = true;
                status = "Updating on lobby server...";
                ThreadPool.QueueUserWorkItem(_ => UpdateHostedLobbyInDirectory(server, lobbyId, relayKey, body));
            }
            catch (Exception e)
            {
                UpdatingLobby = false;
                LogInfo("Could not update hosted lobby: " + e.Message);
                status = "Could not update lobby server: " + e.Message;
            }
        }
    }

    internal Task CloseHostedLobby()
    {
        if (!MultiplayerSession.IsHosting)
        {
            status = "No hosted lobby is active.";
            return Task.CompletedTask;
        }
        var lobbyId = hostedLobbyId;
        var relayKey = hostRelayKey;
        ClearHostedLobby();
        status = "Lobby closed.";
        return !string.IsNullOrEmpty(lobbyId) && !string.IsNullOrEmpty(relayKey)
            ? DeleteHostedLobby(lobbyId, relayKey)
            : Task.CompletedTask;
    }

    private void ClearHostedLobby()
    {
        MultiplayerSession.Shutdown();
        hostedLobbyId = "";
        hostedLobbyDisplayName = "";
        hostRelayKey = "";
        UpdatingLobby = false;
        headlessLobbyService.OnLobbyClosed();
        requestedHostScene = "";
        waitingForCustomLevel = false;
        waitingForCustomLevelTransferId = 0;
        waitingForCustomLevelHash = "";
        receivedCustomLevelHash = loadedCustomLevelHash = "";
        receivedCustomLevelTransferId = 0;
        nextHeartbeat = 0f;
        heartbeatInFlight = false;
        heartbeatFailures = 0;
        lastHostedPeerListRevision = -1;
    }

    internal void JoinLobby(string id)
    {
        RunOnMainThread(() =>
        {
            var lobby = lobbies.Find(item => item.id == id && string.Equals(item.server, masterUrl.Value.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
            JoinLobby(lobby ?? new LobbyInfo { id = id, server = masterUrl.Value });
        });
    }

    internal bool IsLobbyOnAnotherServer(LobbyInfo lobby)
    {
        return !string.Equals(lobby.server, masterUrl.Value.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    internal void JoinLobby(LobbyInfo lobby, string? password = null)
    {
        if (!CanJoinLobby) return;
        if (lobby.hasPassword && password == null)
        {
            multiplayerLobbyUi.ShowPasswordDialog(lobby);
            return;
        }
        lock (joinLock)
        {
            if (joinInProgress || MultiplayerSession.IsHosting || MultiplayerSession.IsActive) return;
            joinInProgress = true;
        }
        try
        {
            if (IsLobbyOnAnotherServer(lobby))
            {
                masterUrl.Value = lobby.server;
                lobbyServerAddress = DisplayServerAddress(lobby.server);
                Config.Save();
            }
            status = "Joining lobby...";
            ThreadPool.QueueUserWorkItem(_ => JoinLobbyRequest(lobby, password ?? ""));
        }
        catch (Exception e)
        {
            SetJoinInProgress(false);
            status = "Could not join lobby: " + e.Message;
        }
    }

    internal void CheckForUpdates(bool manual)
    {
        if (Interlocked.CompareExchange(ref updateCheckInProgress, 1, 0) != 0) return;
        if (manual) updateStatus = "Checking GitHub releases...";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            string result;
            try
            {
                var release = ReleaseRequest(ReleasesApiUrl);
                var tag = JsonString(release, "tag_name").Trim();
                if (string.IsNullOrEmpty(tag)) throw new InvalidDataException("Latest release has no tag.");
                var comparison = CompareVersions(PluginVersion, tag);
                result = comparison < 0 ? "UPDATE AVAILABLE: " + tag : comparison > 0 ? "INSTALLED BUILD IS NEWER THAN (HOW??) " + tag : "YOU ARE UP TO DATE";
            }
            catch (Exception exception)
            {
                result = "UPDATE CHECK FAILED: " + exception.Message;
                Logger.LogInfo(result);
            }
            RunOnMainThread(() =>
            {
                updateStatus = result;
                Interlocked.Exchange(ref updateCheckInProgress, 0);
            });
        });
    }

    internal bool CanJoinLobby
    {
        get
        {
            lock (joinLock)
                return !joinInProgress && !CreatingLobby && !MultiplayerSession.IsActive;
        }
    }

    internal string JoinedLobbyName
    {
        get
        {
            foreach (var lobby in lobbies)
                if (string.Equals(lobby.id, joinedLobbyId, StringComparison.Ordinal) && !IsLobbyOnAnotherServer(lobby)) return lobby.name;
            return "Current lobby";
        }
    }

    internal void LeaveLobby()
    {
        if (!MultiplayerSession.IsActive || MultiplayerSession.IsHosting) return;
        MultiplayerSession.Shutdown();
        joinedLobbyId = "";
        requestedHostScene = "";
        waitingForCustomLevel = false;
        waitingForCustomLevelTransferId = 0;
        waitingForCustomLevelHash = "";
        receivedCustomLevelJson = "";
        receivedCustomLevelHash = loadedCustomLevelHash = "";
        receivedCustomLevelTransferId = 0;
        status = "Left lobby.";
        RefreshLobbies();
    }

    internal bool TryHandleHostCommand(string message)
    {
        return _chatCommandSystem != null && _chatCommandSystem.TryHandle(message);
    }

    internal bool CanBanPlayers => MultiplayerSession.IsHosting && !string.IsNullOrEmpty(hostedLobbyId) && !string.IsNullOrEmpty(hostRelayKey);

    internal void BanPlayerFromCommand(string playerName, ushort peerId)
    {
        var expectedPeer = MultiplayerSession.GetPeer(peerId);
        if (!CanBanPlayers || expectedPeer == null || !string.Equals(expectedPeer.Name, playerName, StringComparison.OrdinalIgnoreCase)) return;
        var lobbyId = hostedLobbyId;
        var relayKey = hostRelayKey;
        var server = masterUrl.Value.TrimEnd('/');
        status = "Banning " + playerName + "...";
        ThreadPool.QueueUserWorkItem(_ => BanPlayerInDirectory(server, lobbyId, relayKey, playerName, peerId, expectedPeer));
    }

    private void ConnectRelay(string address, string lobbyId, string relayKey, ushort peerId, ushort hostPeerId,
        int maxPlayers, ConnectionMode mode)
    {
        string error;
        if (!MultiplayerSession.Connect(address, lobbyId, relayKey, playerName, peerId, hostPeerId, maxPlayers,
            mode, out error))
        {
            SetJoinInProgress(false);
            joinedLobbyId = "";
            status = error;
            return;
        }
        SetJoinInProgress(false);
        requestedHostScene = "";
        avatarReplication.Configure(playerName);
        multiplayerHud.ResetChat();
        status = "Connecting via " + mode + " through UDP relay " + address + "...";
    }

    private void CreateLobbyInDirectory(string server, string body, LobbySettings settings, ParsedLobbySettings parsed, string requestedLobbyName, string requestedPlayerName)
    {
        try
        {
            var response = HttpAt(server, "POST", "/v1/lobbies", body, null);
            var lobbyId = JsonString(response, "id");
            var relayKey = JsonString(response, "hostRelayKey");
            var relayAddress = JsonString(response, "relayAddress");
            var hostPeerId = (ushort)Mathf.Clamp(JsonInt(response, "hostPeerId"), 1, 64);
            if (string.IsNullOrEmpty(relayAddress)) relayAddress = DefaultRelayServer;
            if (string.IsNullOrEmpty(lobbyId) || string.IsNullOrEmpty(relayKey)) throw new InvalidDataException("Invalid directory response.");
            RunOnMainThread(() =>
            {
                CreatingLobby = false;
                try { MultiplayerSession.StartHost(lobbyId, relayKey, relayAddress, settings, parsed, requestedPlayerName, hostPeerId); }
                catch (Exception exception)
                {
                    MultiplayerSession.Shutdown();
                    status = "Could not start lobby: " + exception.Message;
                    DeleteHostedLobby(lobbyId, relayKey, server);
                    return;
                }
                multiplayerLobbyUi.NoteAppliedLobbySettings(settings, requestedLobbyName);
                avatarReplication.Configure(requestedPlayerName); multiplayerHud.ResetChat(); hostedLobbyId = lobbyId; hostedLobbyDisplayName = requestedLobbyName; hostRelayKey = relayKey; nextHeartbeat = Time.unscaledTime + 10f; status = "Lobby created, start a level.";
                hostedLobbyClosedNoticeUntil = 0f;
                headlessLobbyService.OnLobbyCreated(lobbyId, relayKey, server);
                GunsawMultiplayer.MultiplayerApi.NotifyHostSettingsApplied();
            });
        }
        catch (Exception exception) { RunOnMainThread(() => { CreatingLobby = false; status = "Could not create lobby: " + exception.Message; }); }
    }

    private void FixedUpdate()
    {
        PlayerCarrySystem.FixedTick();
        headlessLobbyService.FixedTick();
    }

    public string GetCurrentLobbyId()
    {
        if (string.IsNullOrEmpty(joinedLobbyId))
            return hostedLobbyId;

        return joinedLobbyId;
    }

    private void JoinLobbyRequest(LobbyInfo lobby, string password)
    {
        try
        {
            var response = HttpAt(lobby.server, "POST", "/v1/lobbies/" + lobby.id + "/join", JsonUtility.ToJson(new JoinLobbyPayload { playerName = playerName, modVersion = PluginVersion, password = password }), null);
            var lobbyId = JsonString(response, "id");
            var relayKey = JsonString(response, "relayKey");
            var relayAddress = JsonString(response, "relayAddress");
            var peerId = (ushort)Mathf.Clamp(JsonInt(response, "peerId"), 2, 64);
            var hostPeerId = (ushort)Mathf.Clamp(JsonInt(response, "hostPeerId"), 1, 64);
            var maxPlayers = Mathf.Clamp(JsonInt(response, "maxPlayers"), 2, 64);
            var modeText = JsonString(response, "connectionMode");
            var mode = string.IsNullOrEmpty(modeText) ? lobby.connectionMode : ParseConnectionMode(modeText);
            if (string.IsNullOrEmpty(relayAddress)) relayAddress = DefaultRelayServer;
            if (string.IsNullOrEmpty(lobbyId) || string.IsNullOrEmpty(relayKey)) 
                throw new InvalidDataException("Invalid directory response.");
            RunOnMainThread(() =>
            {
                joinedLobbyId = lobbyId;
                ConnectRelay(relayAddress, lobbyId, relayKey, peerId, hostPeerId, maxPlayers, mode);
            });
        }
        catch (Exception exception)
        {
            RunOnMainThread(() =>
            {
                SetJoinInProgress(false);
                var error = GetDirectoryErrorMessage(exception.Message);
                status = "Could not join lobby: " + error;
                if (error.StartsWith("Incorrect password.", StringComparison.Ordinal))
                {
                    lobby.hasPassword = true;
                    multiplayerLobbyUi.ShowPasswordDialog(lobby, error);
                }
            });
        }
    }

    private void SetJoinInProgress(bool value)
    {
        lock (joinLock) joinInProgress = value;
    }

    private static string GetDirectoryErrorMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "unknown error";

        var jsonStart = message.IndexOf('{');

        if (jsonStart >= 0)
        {
            var json = message.Substring(jsonStart);
            var error = JsonString(json, "error");

            if (!string.IsNullOrWhiteSpace(error))
                return error;
        }

        return message;
    }
    
    internal void RunOnMainThread(Action action) { lock (mainThreadActionsLock) mainThreadActions.Enqueue(action); }

    private void BanPlayerInDirectory(string server, string lobbyId, string relayKey, string playerName, ushort expectedPeerId, PeerState expectedPeer)
    {
        try
        {
            var body = JsonUtility.ToJson(new BanPlayerRequest { playerName = playerName, durationMinutes = 60 });
            var response = HttpAt(server, "POST", "/v1/lobbies/" + lobbyId + "/ban", body, "Bearer " + relayKey);
            var bannedPeerId = JsonInt(response, "peerId");
            RunOnMainThread(() =>
            {
                if (hostedLobbyId != lobbyId || hostRelayKey != relayKey) return;
                if (bannedPeerId != 0 && bannedPeerId != expectedPeerId)
                {
                    status = "The lobby directory reported a different player for the ban of " + playerName + ".";
                    return;
                }
                MultiplayerSession.KickPeer(expectedPeerId, playerName + " was banned for 60 minutes.", expectedPeer);
                status = playerName + " was banned for 60 minutes.";
            });
        }
        catch (Exception exception)
        {
            RunOnMainThread(() =>
            {
                if (hostedLobbyId == lobbyId && hostRelayKey == relayKey)
                    status = "Could not ban " + playerName + ": " + exception.Message;
            });
        }
    }

    private string Http(string method, string path, string body, string authorization)
    {
        return HttpAt(masterUrl.Value.TrimEnd('/'), method, path, body, authorization);
    }
    
    internal static string HttpAt(string server, string method, string path, string body, string authorization)
    {
        if (!Uri.TryCreate(server.TrimEnd('/') + path, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Lobby server must use an HTTP or HTTPS URL.");
        return DirectoryRequest(uri, method, body, authorization);
    }

    private static string DirectoryRequest(Uri uri, string method, string body, string authorization)
    {
        var request = (HttpWebRequest)WebRequest.Create(uri);
        request.Method = method;
        request.Accept = "application/json";
        request.ContentType = "application/json; charset=utf-8";
        request.UserAgent = "GunsawMultiplayer/" + PluginVersion;
        request.Timeout = 10000;
        request.ReadWriteTimeout = 10000;
        if (!string.IsNullOrEmpty(authorization)) request.Headers[HttpRequestHeader.Authorization] = authorization;
        if (body != null)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            request.ContentLength = bytes.Length;
            using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
        }

        try
        {
            using var response = (HttpWebResponse)request.GetResponse();
            using var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (WebException e)
        {
            var response = e.Response as HttpWebResponse;
            if (response == null) throw new InvalidOperationException("Directory request failed: " + e.Message, e);
            using (response)
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var responseBody = reader.ReadToEnd().Trim();
                var detail = string.IsNullOrEmpty(responseBody) ? response.StatusDescription : responseBody;
                throw new DirectoryHttpException(response.StatusCode, detail, e);
            }
        }
    }

    private sealed class DirectoryHttpException(HttpStatusCode statusCode, string detail, WebException inner)
        : InvalidOperationException("Directory request failed (HTTP " + (int)statusCode + "): " + detail, inner)
    {
        internal HttpStatusCode StatusCode { get; } = statusCode;
    }

    private static string ReleaseRequest(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Invalid GitHub releases URL.");
        return DirectoryRequest(uri, "GET", null, null);
    }

    private static int CompareVersions(string local, string remote)
    {
        var localParts = ParseVersion(local, out var localSuffix);
        var remoteParts = ParseVersion(remote, out var remoteSuffix);
        var count = Math.Max(localParts.Length, remoteParts.Length);
        for (var index = 0; index < count; index++)
        {
            var left = index < localParts.Length ? localParts[index] : 0;
            var right = index < remoteParts.Length ? remoteParts[index] : 0;
            if (left != right) return left.CompareTo(right);
        }
        if (string.Equals(localSuffix, remoteSuffix, StringComparison.OrdinalIgnoreCase)) return 0;
        if (string.IsNullOrEmpty(localSuffix)) return -1;
        if (string.IsNullOrEmpty(remoteSuffix)) return 1;
        return string.Compare(localSuffix, remoteSuffix, StringComparison.OrdinalIgnoreCase);
    }

    private static int[] ParseVersion(string value, out string suffix)
    {
        value = (value ?? "").Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase)) value = value.Substring(1).TrimStart();
        var end = 0;
        while (end < value.Length && (char.IsDigit(value[end]) || value[end] == '.')) end++;
        suffix = value.Substring(end).Trim();
        var numeric = value.Substring(0, end).Split('.');
        var parts = new List<int>();
        foreach (var item in numeric)
            if (int.TryParse(item, out var part)) 
                parts.Add(part);
        
        return [.. parts];
    }

    private static string JsonString(string json, string name)
    {
        return JsonString(MiniJson.Deserialize(json) as Dictionary<string, object>, name);
    }

    private static ConnectionMode ParseConnectionMode(string value) =>
        Enum.TryParse(value, true, out ConnectionMode mode) ? mode : ConnectionMode.Relay;

    private static List<LobbyInfo> ParseAndSortLobbies(string json)
    {
        var result = new List<LobbyInfo>();
        var entries = MiniJson.Deserialize(json) as List<object>;
        if (entries == null)
        {
            var response = MiniJson.Deserialize(json) as Dictionary<string, object>;
            object value = null;
            if (response != null) response.TryGetValue("lobbies", out value);
            entries = value as List<object>;
        }
        if (entries == null) return result;

        foreach (var entry in entries)
        {
            var item = entry as Dictionary<string, object>;
            if (item == null) continue;
            var lobby = new LobbyInfo
            {
                id = JsonString(item, "id"),
                name = JsonString(item, "name"),
                hostName = JsonString(item, "hostName"),
                map = JsonString(item, "map"),
                players = JsonInt(item, "players"),
                maxPlayers = JsonInt(item, "maxPlayers"),
                hasPassword = JsonBool(item, "hasPassword"),
                pvp = JsonBool(item, "pvp"),
                propHunt = JsonBool(item, "propHunt"),
                gunGame = JsonBool(item, "gunGame"),
                brutalMode = JsonBool(item, "brutalMode"),
                teams = JsonBool(item, "teams"),
                blackout = JsonBool(item, "blackout"),
                restrictLight = JsonBool(item, "restrictLight"),
                modVersion = JsonString(item, "modVersion"),
                canGrab = JsonBool(item, "canGrab"),
                grabOnlyUnconscious = JsonBool(item, "grabOnlyUnconscious"),
                allowRespawn = JsonBool(item, "allowRespawn"),
                respawnTime = JsonInt(item, "respawnTime"),
                numberOfLives = JsonInt(item, "numberOfLives"),
                respawnAtStart = JsonBool(item, "respawnAtStart"),
                playerCollisions = JsonBool(item, "playerCollisions"),
                cheats = JsonBool(item, "cheats"),
                allowSwap = JsonBool(item, "allowSwap", true),
                hostP2P = JsonBool(item, "HostP2P") || JsonBool(item, "hostP2P"),
                connectionMode = ParseConnectionMode(JsonString(item, "connectionMode"))
            };
            if (!string.IsNullOrEmpty(lobby.id)) result.Add(lobby);
        }
        result.Sort((x, y) => x.name.CompareTo(y.name));
        return result;
    }

    private static int JsonInt(string json, string name)
    {
        return JsonInt(MiniJson.Deserialize(json) as Dictionary<string, object>, name);
    }

    private static string JsonString(Dictionary<string, object> values, string name)
    {
        return values != null && values.TryGetValue(name, out var value) && value != null ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? "" : "";
    }

    private static int JsonInt(Dictionary<string, object> values, string name)
    {
        if (values == null || !values.TryGetValue(name, out var value) || value == null) return 0;
        try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); }
        catch (Exception) { return 0; }
    }

    private static bool JsonBool(Dictionary<string, object> values, string name, bool defaultValue = false)
    {
        if (values == null || !values.TryGetValue(name, out var value) || value == null) return defaultValue;
        if (value is bool result) return result;
        return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result) ? result : defaultValue;
    }

    private void SendHeartbeat()
    {
        if (heartbeatInFlight) return;
        heartbeatInFlight = true;
        var scene = MultiplayerSession.GetHostMapName();
        var players = MultiplayerSession.PlayerCount;
        var lobbyId = hostedLobbyId;
        var relayKey = hostRelayKey;
        var server = masterUrl.Value.TrimEnd('/');
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Exception? error = null;
            try { HttpAt(server, "PUT", "/v1/lobbies/" + lobbyId, "{\"players\":" + players + ",\"map\":\"" + EscapeJson(scene) + "\"}", "Bearer " + relayKey); }
            catch (Exception exception)
            {
                error = exception;
                Logger.LogInfo("Lobby heartbeat failed: " + exception.Message);
            }
            RunOnMainThread(() =>
            {
                if (shuttingDown || hostedLobbyId != lobbyId || hostRelayKey != relayKey) return;
                heartbeatInFlight = false;
                if (error is DirectoryHttpException { StatusCode: HttpStatusCode.NotFound })
                {
                    ClearHostedLobby();
                    status = HostedLobbyMissingMessage;
                    hostedLobbyClosedNoticeUntil = Time.unscaledTime + 15f;
                }
                else
                    heartbeatFailures = error == null ? 0 : Math.Min(heartbeatFailures + 1, 2);
            });
        });
    }

    private void RemoveHostedPeer(ushort peerId)
    {
        var lobbyId = hostedLobbyId;
        var relayKey = hostRelayKey;
        if (string.IsNullOrEmpty(lobbyId) || string.IsNullOrEmpty(relayKey) || peerId == 0) return;
        RequestPeerRemoval(peerId, lobbyId, relayKey, masterUrl.Value.TrimEnd('/'), 1000);
    }

    private void RequestPeerRemoval(ushort peerId, string lobbyId, string relayKey, string server, int retryDelay)
    {
        _ = Task.Run(async () =>
        {
            var retry = false;
            try { HttpAt(server, "DELETE", "/v1/lobbies/" + lobbyId + "/peers/" + peerId, null, "Bearer " + relayKey); }
            catch (DirectoryHttpException exception) when (exception.StatusCode == HttpStatusCode.NotFound) { }
            catch (Exception exception)
            {
                LogInfo("Lobby peer removal failed: " + exception.Message);
                retry = true;
                await Task.Delay(retryDelay).ConfigureAwait(false);
            }
            RunOnMainThread(() =>
            {
                if (shuttingDown || hostedLobbyId != lobbyId || hostRelayKey != relayKey) return;
                if (retry)
                    RequestPeerRemoval(peerId, lobbyId, relayKey, server, Math.Min(retryDelay * 2, 10000));
                else
                    MultiplayerSession.CompletePeerRemoval(peerId);
            });
        });
    }

    private static CreateLobbyRequest BuildLobbyRequest(LobbySettings settings, ParsedLobbySettings parsed, string requestedLobbyName, string requestedPlayerName, string map, int players, bool live)
    {
        return new CreateLobbyRequest
        {
            name = requestedLobbyName,
            password = settings.Password,
            sawTuner = SawTunerValues.ApiOverrides(settings.SawTuner),
            sawTunerPlayers = settings.SawTunerPlayers,
            sawTunerNpcs = settings.SawTunerNpcs,
            hostName = requestedPlayerName,
            map = map,
            players = players,
            maxPlayers = live ? MultiplayerSession.MaxPlayers : parsed.MaxPlayers,
            hostPort = 27016,
            pvp = settings.Pvp,
            propHunt = live ? MultiplayerSession.PropHuntEnabled : settings.PropHunt,
            gunGame = live ? MultiplayerSession.GunGameEnabled : settings.GunGame,
            ggSequence = live ? MultiplayerSession.GGSequence : settings.GGSequence,
            ggOnDeath = (live ? MultiplayerSession.GGOnDeath : settings.GGOnDeath).ToString(),
            canGrab = settings.CanGrab,
            grabOnlyUnconscious = live ? settings.CanGrab && settings.GrabOnlyUnconscious : settings.GrabOnlyUnconscious,
            allowRespawn = settings.AllowRespawn,
            respawnTime = live ? MultiplayerSession.RespawnTimeSeconds : parsed.RespawnTime,
            numberOfLives = live ? MultiplayerSession.NumberOfLives : parsed.NumberOfLives,
            healthFactor = live ? MultiplayerSession.HealthFactor : parsed.HealthFactor,
            regenFactor = live ? MultiplayerSession.RegenFactor : parsed.RegenFactor,
            blackout = live ? MultiplayerSession.BlackoutEnabled : settings.Blackout,
            restrictLight = live ? MultiplayerSession.RestrictLightEnabled : settings.RestrictLight,
            respawnAtStart = live ? settings.AllowRespawn && settings.RespawnAtStart : settings.RespawnAtStart,
            playerCollisions = settings.PlayerCollisions,
            cheats = settings.Cheats,
            allowSwap = settings.AllowSwap,
            allowScaleChanging = settings.AllowScaleChanging,
            initialScale = live ? MultiplayerSession.InitialScale : parsed.InitialScale,
            startingWeapon = settings.StartingWeapon,
            respawnWeapon = settings.RespawnWeapon,
            startingAmmo = settings.StartingAmmo,
            respawnAmmo = settings.RespawnAmmo,
            allowObserver = settings.AllowObserver,
            teams = settings.Teams,
            teamsCfg = settings.TeamsCfg,
            brutalMode = MultiplayerSession.ReadBrutalMode(),
            hostP2P = settings.ConnectionMode != ConnectionMode.Relay,
            connectionMode = settings.ConnectionMode.ToString(),
            modVersion = PluginVersion
        };
    }

    private void UpdateHostedLobbyInDirectory(string server, string lobbyId, string relayKey, string body)
    {
        try
        {
            HttpAt(server, "PUT", "/v1/lobbies/" + lobbyId, body, "Bearer " + relayKey);
            RunOnMainThread(() =>
            {
                if (hostedLobbyId != lobbyId || hostRelayKey != relayKey) return;
                UpdatingLobby = false;
                status = "Lobby settings updated.";
            });
        }
        catch (Exception e)
        {
            Logger.LogInfo("Could not update hosted lobby: " + e.Message);
            RunOnMainThread(() =>
            {
                if (hostedLobbyId != lobbyId || hostRelayKey != relayKey) return;
                UpdatingLobby = false;
                status = "Could not update lobby server: " + e.Message;
            });
        }
    }

    private Task DeleteHostedLobby(string lobbyId, string relayKey, string? server = null)
    {
        server ??= masterUrl.Value.TrimEnd('/');
        return Task.Run(() =>
        {
            try { HttpAt(server, "DELETE", "/v1/lobbies/" + lobbyId, null, "Bearer " + relayKey); }
            catch (Exception e) { Logger.LogInfo("Could not remove hosted lobby: " + e.Message); }
        });
    }

    private void OnApplicationQuit()
    {
        ShutdownMultiplayer(true);
    }

    private void OnDestroy()
    {
        WarmupFpsPatch.Uninstall();
        ShutdownMultiplayer(false);
    }

    private void ShutdownMultiplayer(bool removeHostedLobby)
    {
        headlessLobbyService?.Dispose();
        if (shuttingDown) return;
        shuttingDown = true;
        MultiplayerSession.Shutdown();
        if (!removeHostedLobby || string.IsNullOrEmpty(hostedLobbyId) || string.IsNullOrEmpty(hostRelayKey)) return;
        var lobbyId = hostedLobbyId;
        var relayKey = hostRelayKey;
        DeleteHostedLobby(lobbyId, relayKey);
    }

    internal static string EscapeJson(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    internal static bool TryNormalizeServerAddress(string value, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(value)) return false;
        var candidate = value.Trim();
        if (!candidate.Contains("://")) candidate = "https://" + candidate;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrEmpty(uri.Host)) return false;
        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            var builder = new UriBuilder(uri) { Scheme = uri.Scheme };
            if (uri.IsDefaultPort) builder.Port = -1;
            uri = builder.Uri;
        }

        normalized = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        return true;
    }

    internal static string DisplayServerAddress(string value)
    {
        Uri uri;
        if (Uri.TryCreate(value, UriKind.Absolute, out uri))
        {
            var prefix = uri.Scheme == "https" ? "" : uri.Scheme + "://";
            var suffix = uri.IsDefaultPort ? "" : ":" + uri.Port;
            return $"{prefix}{uri.Host}{suffix}";
        }
        return value;
    }

    [Serializable]
    internal sealed class ServerInfo
    {
        public string address = "";
        public string location = "";
        [NonSerialized] public int pingMs = -1;
    }

    [Serializable]
    internal sealed class LobbyInfo
    {
        public bool hasPassword;
        public string server = "";
        public string id = "";
        public string name = "";
        public string hostName = "";
        public string map = "";
        public int players;
        public int maxPlayers;
        public string modVersion = "";
        public bool brutalMode;
        public bool pvp;
        public bool propHunt;
        public bool gunGame;
        public string ggSequence = "";
        public string ggOnDeath = "Reset";
        public bool canGrab;
        public bool grabOnlyUnconscious;
        public bool allowRespawn;
        public int respawnTime;
        public int numberOfLives;
        public float healthFactor = LobbyHealthRule.DefaultFactor;
        public float regenFactor = LobbyRegenRule.DefaultFactor;
        public bool blackout;
        public bool restrictLight;
        public bool respawnAtStart;
        public bool playerCollisions = true;
        public bool cheats;
        public bool allowSwap = true;
        public bool allowScaleChanging = true;
        public bool allowObserver = true;
        public bool teams;
        public string teamsCfg = "";
        public float initialScale = 1f;
        public string startingWeapon = "Default";
        public string respawnWeapon = "Default";
        public string startingAmmo = LobbyAmmoRules.StartingDefault;
        public string respawnAmmo = LobbyAmmoRules.RespawnDefault;
        public bool hostP2P;
        public ConnectionMode connectionMode = ConnectionMode.Relay;
    }

    [Serializable]
    private sealed class JoinLobbyPayload
    {
        public string password = "";
        public string playerName = "";
        public string modVersion = "";
    }

    [Serializable]
    private sealed class BanPlayerRequest
    {
        public string playerName = "";
        public int durationMinutes;
    }

    [Serializable]
    private sealed class CreateLobbyRequest
    {
        public SawTunerOverride[] sawTuner = [];
        public bool sawTunerPlayers = true;
        public bool sawTunerNpcs;
        public string password = "";
        public string name = "";
        public string hostName = "";
        public string map = "";
        public int players;
        public int maxPlayers;
        public int hostPort;
        public bool pvp;
        public bool propHunt;
        public bool gunGame;
        public string ggSequence = "";
        public string ggOnDeath = "Reset";
        public bool canGrab;
        public bool grabOnlyUnconscious;
        public bool allowRespawn;
        public int respawnTime;
        public int numberOfLives;
        public float healthFactor = LobbyHealthRule.DefaultFactor;
        public float regenFactor = LobbyRegenRule.DefaultFactor;
        public bool blackout;
        public bool restrictLight;
        public bool respawnAtStart;
        public bool playerCollisions = true;
        public bool cheats;
        public bool brutalMode;
        public bool allowSwap = true;
        public bool allowScaleChanging = true;
        public bool allowObserver = true;
        public bool teams;
        public string teamsCfg = "";
        public float initialScale = 1f;
        public string startingWeapon = "Default";
        public string respawnWeapon = "Default";
        public string startingAmmo = LobbyAmmoRules.StartingDefault;
        public string respawnAmmo = LobbyAmmoRules.RespawnDefault;
        public bool hostP2P;
        public string connectionMode = "Relay";
        public string modVersion = "";
    }
}
