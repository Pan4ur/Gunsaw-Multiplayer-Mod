using BepInEx;
using BepInEx.Configuration;
using GunsawMultiplayer;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class HeadlessLobbyService : IDisposable
{
    internal static HeadlessLobbyService Instance { get; private set; }
    internal static bool IsHeadlessMode => Instance != null && Instance.IsEnabled;
    internal static bool IsHeadlessServer => IsHeadlessMode && MultiplayerSession.IsHosting;

    private readonly GunsawMultiplayerPlugin plugin;
    private readonly string[] commandLineArgs;
    private string operatorName;
    private PeerState? webOperator;
    private HeadlessLobbyWeb? web;
    private int levelChangeRevision;
    private ConfigEntry<bool>? brutalMode;
    internal bool IsEnabled { get; }
    internal string[] BuiltInScenes { get; private set; } = Array.Empty<string>();
    private bool startPending;
    private bool warningSkipped;
    private int hiddenAvatarScene = int.MinValue;
    private int fixedTicks;
    private int fixedTicksAtLastSample;
    private float tpsSampleTime = -1f;
    private int tps;
    private float lastFixedTickTime = -1f;
    private float tickIntervalTotalMs;
    private float tickIntervalMaxMs;
    private int tickIntervalCount;
    private int lateTickCount;
    private float tickIntervalAverageMs;
    private float tickJitterMs;
    private int lateTickPercent;
    private Timer keepAliveTimer;
    private int keepAliveInFlight;
    private string defaultMapJson = "";
    private readonly AddonChannel voteChannel;
    private HeadlessVote? activeVote;
    private readonly PeerState localVoter = new();
    private int voteId;
    private int voteRevision;
    private double nextVoteUpdate;
    private readonly Dictionary<ushort, PeerState> knownPeers = new();

    internal HeadlessLobbyService(GunsawMultiplayerPlugin plugin)
    {
        this.plugin = plugin;
        commandLineArgs = Environment.GetCommandLineArgs();
        IsEnabled = LobbySettingsSchema.HasCommandLineFlag(commandLineArgs, "-headlessLobby");
        operatorName = LobbySettingsSchema.CommandLineValue(commandLineArgs, "--operator").Trim();
        if (operatorName.StartsWith("-", StringComparison.Ordinal)) operatorName = "";
        voteChannel = MultiplayerApi.RegisterPacketChannel("gunsaw.multiplayer.headless-vote");
        voteChannel.RegisterPacket<HeadlessVoteStatus>(1, HeadlessVoteStatus.Read, ReceiveVoteStatus);
        voteChannel.RegisterPacket<HeadlessVoteChoice>(2, HeadlessVoteChoice.Read, ReceiveVoteChoice);
        Instance = this;
    }

    internal void Initialize()
    {
        if (!IsEnabled) return;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 50;
        HeadlessPresentation.Enable();
        ApplyCommandLineOptions();
        var mapPath = LobbySettingsSchema.CommandLineValue(commandLineArgs, "-headlessMap");
        if (string.IsNullOrEmpty(mapPath)) mapPath = Path.Combine(Paths.GameRootPath, "default_map.txt");
        try
        {
            var code = File.ReadAllText(mapPath).Trim();
            plugin.customLevelJson = CustomLevelCode.DecodeAndValidateLevelCode(code);
            plugin.customLevelCode = code;
            defaultMapJson = plugin.customLevelJson;
            GunsawMultiplayerPlugin.LogInfo("Headless lobby map loaded: " + mapPath);
        }
        catch (Exception exception)
        {
            GunsawMultiplayerPlugin.LogInfo("Headless lobby could not load map: " + exception.Message);
            plugin.customLevelJson = "";
        }
    }

    internal void Start()
    {
        if (!IsEnabled) return;
        BuiltInScenes = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings)
            .Select(index => Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(index)))
            .Where(scene => scene is not ("ViolenceWarning" or "LevelSelect" or "LevelEditor" or "LevelLoader"))
            .ToArray();
        web = new HeadlessLobbyWeb(plugin, this);
        var port = LobbySettingsSchema.CommandLineValue(commandLineArgs, "--web-port");
        web.Start(string.IsNullOrEmpty(port) ? 8765 : int.TryParse(port, out var parsed) ? parsed : 0);
        if (string.IsNullOrEmpty(plugin.customLevelJson))
        {
            plugin.status = "No valid startup map. Create a lobby to load a level from the panel.";
            GunsawMultiplayerPlugin.LogInfo(plugin.status);
            return;
        }
        CreateLobby();
    }

    internal void CreateLobby()
    {
        GunsawMultiplayerPlugin.LogInfo("Starting headless lobby.");
        if (SceneManager.GetActiveScene().name != "LevelSelect") SceneManager.LoadScene("LevelSelect");
        plugin.CreateLobby();
    }

    internal bool KeepRunning()
    {
        if (!IsEnabled) return false;
        if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
        if (Application.targetFrameRate != 50) Application.targetFrameRate = 50;
        var manager = GameManager.main;
        if (manager != null) manager.paused = false;
        Time.timeScale = 1f;
        Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
        return true;
    }

    internal bool UpdateEarly()
    {
        if (!IsEnabled) return false;
        UpdateTps();
        if (warningSkipped) return false;
        var warning = UnityEngine.Object.FindObjectOfType<ViolenceScreen>();
        if (warning == null) return false;
        warning.clicked = true;
        warningSkipped = true;
        return true;
    }

    internal void UpdateLobby()
    {
        UpdateVote();
        if (!IsEnabled) return;
        SendHelpToNewPlayers();
        HideHostAvatar();
        if (!startPending || !MultiplayerSession.IsHosting || SceneLoader.main == null) return;
        startPending = false;
        try
        {
            MultiplayerSession.StartHostCustomLevel(plugin.customLevelJson, plugin.customLevelCode);
            plugin.StartCustomLevelLocally(plugin.customLevelJson);
            GunsawMultiplayerPlugin.LogInfo("Headless lobby custom level started.");
        }
        catch (Exception exception) { GunsawMultiplayerPlugin.LogInfo("Headless lobby could not start map: " + exception.Message); }
    }

    internal void OnLobbyCreated(string lobbyId, string relayKey, string directoryUrl)
    {
        if (!IsEnabled) return;
        StartKeepAlive(lobbyId, relayKey, directoryUrl);
        startPending = !string.IsNullOrEmpty(plugin.customLevelJson);
    }

    internal void OnLobbyClosed()
    {
        levelChangeRevision++;
        keepAliveTimer?.Dispose();
        keepAliveTimer = null;
        startPending = false;
        webOperator = null;
        knownPeers.Clear();
        activeVote = null;
    }

    internal void FixedTick()
    {
        if (!IsEnabled) return;
        var now = Time.realtimeSinceStartup;
        if (lastFixedTickTime >= 0f)
        {
            var intervalMs = (now - lastFixedTickTime) * 1000f;
            tickIntervalTotalMs += intervalMs;
            tickIntervalMaxMs = Mathf.Max(tickIntervalMaxMs, intervalMs);
            tickIntervalCount++;
            if (intervalMs > Time.fixedDeltaTime * 1500f) lateTickCount++;
        }
        lastFixedTickTime = now;
        Interlocked.Increment(ref fixedTicks);
    }

    internal bool TryHandleLobbyChatCommand(ushort senderId, PeerState? sender, string message)
    {
        if (!MultiplayerSession.IsHost || string.IsNullOrWhiteSpace(message)) return false;
        var session = 0;
        if (senderId == MultiplayerSession.LocalPeerId && sender == null && !IsEnabled)
        {
            localVoter.Name = MultiplayerSession.LocalPlayerName;
            sender = localVoter;
        }
        else if (sender == null || !MultiplayerSession.TryGetPeerSession(senderId, out var current, out session) ||
                 !ReferenceEquals(sender, current)) return false;
        var command = message.Trim();
        if (command.StartsWith("/vote", StringComparison.OrdinalIgnoreCase) &&
            (command.Length == 5 || char.IsWhiteSpace(command[5])))
        {
            var question = command.Substring(5).Trim();
            if (question.Length == 0)
            {
                SendChat("Usage: /vote <question>", senderId, session);
                return true;
            }
            if (question.Length > 250) question = question.Substring(0, 250);
            return StartVote(senderId, session, sender, "", question);
        }
        if (!IsEnabled) return false;
        if (string.Equals(command, "!help", StringComparison.OrdinalIgnoreCase))
        {
            SendHelp(senderId, session);
            return true;
        }
        if (string.Equals(command, "!stop", StringComparison.OrdinalIgnoreCase))
        {
            if (IsOperator(sender))
                Application.Quit(0);
            else 
                SendChat("Only the lobby operator can stop the server.", senderId, session);
            return true;
        }
        if (string.Equals(command, "!tps", StringComparison.OrdinalIgnoreCase))
        {
            UpdateTps();
            var stats = MultiplayerSession.DebugStats();
            SendChat("TPS: " + tps + " | tick interval: avg " + tickIntervalAverageMs.ToString("0.0", CultureInfo.InvariantCulture) +
                " ms | max " + tickIntervalMaxMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms | jitter " +
                tickJitterMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms | late ticks: " + lateTickPercent + "% | RX: " + (stats.ReceivedBytesPerSecond / 1024f).ToString("0.0") +
                " KiB/s | TX: " + (stats.SentBytesPerSecond / 1024f).ToString("0.0") + " KiB/s");
            return true;
        }
        if (string.Equals(command, "!votedefault", StringComparison.OrdinalIgnoreCase))
            return StartVote(senderId, session, sender, "default", "load the default map");
        if (string.Equals(command, "!vote restart", StringComparison.OrdinalIgnoreCase))
            return StartVote(senderId, session, sender, "restart", "restart the current map");
        const string changeCommand = "!vote change";
        const string changePrefix = changeCommand + " ";
        if (string.Equals(command, changeCommand, StringComparison.OrdinalIgnoreCase))
        {
            SendChat("Usage: !vote change <map name or scene>", senderId, session);
            return true;
        }
        if (command.StartsWith(changePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var target = command.Substring(changePrefix.Length).Trim();
            return StartVote(senderId, session, sender, "change:" + target, "change the map to " + target);
        }
        return false;
    }

    private void SendHelpToNewPlayers()
    {
        if (!MultiplayerSession.IsHosting) return;
        var peers = MultiplayerSession.PeerIds();
        foreach (var peerId in peers)
            if (MultiplayerSession.TryGetPeerSession(peerId, out var connection, out var session) &&
                (!knownPeers.TryGetValue(peerId, out var greeted) || !ReferenceEquals(greeted, connection)) &&
                SendHelp(peerId, session))
                knownPeers[peerId] = connection;
    }

    private void StartKeepAlive(string lobbyId, string relayKey, string directoryUrl)
    {
        keepAliveTimer?.Dispose();
        keepAliveTimer = new Timer(_ =>
        {
            if (Interlocked.CompareExchange(ref keepAliveInFlight, 1, 0) != 0) return;
            try
            {
                MultiplayerSession.UpdatePing();
                var players = MultiplayerSession.PlayerCount;
                var map = MultiplayerSession.GetHostMapName();
                GunsawMultiplayerPlugin.HttpAt(directoryUrl, "PUT", "/v1/lobbies/" + lobbyId,
                    "{\"players\":" + players + ",\"map\":\"" + GunsawMultiplayerPlugin.EscapeJson(map) + "\"}", "Bearer " + relayKey);
            }
            catch (Exception exception) { GunsawMultiplayerPlugin.LogInfo("Headless keep-alive failed: " + exception.Message); }
            finally { Interlocked.Exchange(ref keepAliveInFlight, 0); }
        }, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
    }

    private void UpdateTps()
    {
        var now = Time.realtimeSinceStartup;
        if (tpsSampleTime < 0f)
        {
            tpsSampleTime = now;
            fixedTicksAtLastSample = Interlocked.CompareExchange(ref fixedTicks, 0, 0);
            return;
        }
        var elapsed = now - tpsSampleTime;
        if (elapsed < 0.25f) return;
        var ticks = Interlocked.CompareExchange(ref fixedTicks, 0, 0);
        tps = Mathf.RoundToInt((ticks - fixedTicksAtLastSample) / elapsed);
        if (tickIntervalCount > 0)
        {
            tickIntervalAverageMs = tickIntervalTotalMs / tickIntervalCount;
            tickJitterMs = tickIntervalMaxMs - tickIntervalAverageMs;
            lateTickPercent = Mathf.RoundToInt(lateTickCount * 100f / tickIntervalCount);
        }
        else
        {
            tickIntervalAverageMs = 0f;
            tickJitterMs = 0f;
            lateTickPercent = 0;
        }
        tickIntervalTotalMs = 0f;
        tickIntervalMaxMs = 0f;
        tickIntervalCount = 0;
        lateTickCount = 0;
        fixedTicksAtLastSample = ticks;
        tpsSampleTime = now;
    }

    private void HideHostAvatar()
    {
        if (!IsHeadlessServer || SceneManager.GetActiveScene().name != "LevelLoader") return;
        var sceneHandle = SceneManager.GetActiveScene().handle;
        if (hiddenAvatarScene == sceneHandle) return;
        var player = PlayerScript.player;
        if (player == null || player.bodyScript == null) return;
        hiddenAvatarScene = sceneHandle;
        var body = player.bodyScript;
        body.transform.position = new Vector3(100000f, 100000f, 0f);
        foreach (var collider in body.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
        foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>(true))
        {
            rigidbody.velocity = Vector2.zero;
            rigidbody.angularVelocity = 0f;
            rigidbody.simulated = false;
        }
    }

    internal bool IsOperator(ushort senderId) =>
        MultiplayerSession.GetPeer(senderId) is PeerState peer && IsOperator(peer);

    private bool IsOperator(PeerState peer)
    {
        return ReferenceEquals(peer, webOperator) ||
            (!string.IsNullOrEmpty(operatorName) && string.Equals(peer.Name, operatorName, StringComparison.OrdinalIgnoreCase));
    }

    internal void SetOperator(PeerState? peer)
    {
        operatorName = "";
        webOperator = peer;
        plugin.status = peer == null ? "Operator removed." : peer.Name + " is now the lobby operator.";
    }

    internal void ManageLevel(string action, string value)
    {
        var loader = SceneLoader.main;
        if (loader == null || loader.isLoading) throw new InvalidOperationException("Wait for the current level to finish loading.");
        levelChangeRevision++;
        switch (action)
        {
            case "restart":
                RestartCurrentLevel();
                break;
            case "default":
                StartCustomLevel(defaultMapJson);
                break;
            case "level":
                var levelJson = CustomLevelCode.DecodeAndValidateLevelCode(value, 8 * 1024 * 1024);
                StartCustomLevel(levelJson);
                break;
            case "change":
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Enter a map or scene name.");
                StartMapChange(value.Trim());
                break;
            case "scene":
                var scene = FindBuiltInScene(value);
                if (scene == null) throw new ArgumentException("Unknown built-in level.");
                StartBuiltInLevel(scene);
                break;
        }
    }

    private bool StartVote(ushort senderId, int session, PeerState proposer, string target, string action)
    {
        if (activeVote != null)
        {
            SendChat("A vote is already in progress.", senderId, session);
            return true;
        }
        activeVote = new HeadlessVote(++voteId, proposer, target, action, Time.realtimeSinceStartupAsDouble);
        nextVoteUpdate = 0;
        UpdateVote();
        SendChat("Vote started.", senderId, session);
        return true;
    }

    private void ReceiveVoteChoice(ushort senderId, HeadlessVoteChoice choice)
    {
        if (MultiplayerSession.IsHost && activeVote is { } vote && MultiplayerSession.GetPeer(senderId) is PeerState voter &&
            vote.TryCast(choice.Id, voter, choice.Yes, Time.realtimeSinceStartupAsDouble))
            nextVoteUpdate = 0;
    }

    private static void ReceiveVoteStatus(ushort senderId, HeadlessVoteStatus status)
    {
        if (!MultiplayerSession.IsHost && senderId == MultiplayerSession.HostPeerId)
            MultiplayerHud.Instance?.ReceiveHeadlessVote(status);
    }

    internal bool TrySendVote(int id, bool yes)
    {
        if (!MultiplayerSession.IsHost)
            return voteChannel.TrySend(MultiplayerSession.HostPeerId, new HeadlessVoteChoice(id, yes));
        if (activeVote == null || !activeVote.TryCast(id, localVoter, yes, Time.realtimeSinceStartupAsDouble)) return false;
        nextVoteUpdate = 0;
        return true;
    }

    private void UpdateVote()
    {
        if (activeVote is not { } vote || !MultiplayerSession.IsHosting) return;
        var now = Time.realtimeSinceStartupAsDouble;
        var remaining = vote.EndsAt - now;
        if (remaining > 0 && now < nextVoteUpdate) return;
        var connected = MultiplayerSession.PeerConnections();
        if (!IsEnabled) connected = connected.Concat(new[] { localVoter }).ToArray();
        var (yes, no, needed) = vote.Count(connected);
        if (remaining > 0)
        {
            nextVoteUpdate = now + 1;
            var milliseconds = (ushort)Math.Min(HeadlessVote.DurationSeconds * 1000, Math.Ceiling(remaining * 1000));
            var status = new HeadlessVoteStatus(++voteRevision, vote.Id, milliseconds,
                yes, no, needed, vote.Proposer.Name + (vote.Target.Length == 0 ? ": " : " proposes to ") + vote.Action);
            if (!IsEnabled && !ReferenceEquals(vote.Proposer, localVoter))
                MultiplayerHud.Instance?.ReceiveHeadlessVote(status);
            foreach (var peerId in voteChannel.GetCompatiblePeerIds())
                if (!ReferenceEquals(vote.Proposer, MultiplayerSession.GetPeer(peerId)))
                    voteChannel.TrySend(peerId, status);
            return;
        }

        activeVote = null;
        voteChannel.Broadcast(new HeadlessVoteStatus(++voteRevision, vote.Id, 0, 0, 0, 0, ""));
        if (!IsEnabled)
            MultiplayerHud.Instance?.ReceiveHeadlessVote(new HeadlessVoteStatus(voteRevision, vote.Id, 0, 0, 0, 0, ""));
        if (vote.Target.Length == 0)
        {
            var total = yes + no;
            var result = total == 0 ? "No votes" : yes == no ? "TIE" :
                $"{Math.Round(Math.Max(yes, no) * 100d / total)}% {(yes > no ? "YES" : "NO")}";
            SendChat($"Vote results: {vote.Action} ({result}).");
            return;
        }
        var passed = yes >= needed;
        SendChat($"Vote {(passed ? "passed" : "failed")}: {vote.Action} ({yes} YES, {no} NO, {needed} YES needed).");
        if (!passed) return;
        levelChangeRevision++;
        if (vote.Target == "restart") RestartCurrentLevel();
        else if (vote.Target == "default") StartCustomLevel(defaultMapJson);
        else StartMapChange(vote.Target.Substring("change:".Length));
    }

    private void StartMapChange(string mapOrScene)
    {
        var scene = FindBuiltInScene(mapOrScene);
        if (scene != null)
        {
            StartBuiltInLevel(scene);
            return;
        }
        plugin.status = "Looking up map: " + mapOrScene + "...";
        var cachedCode = CustomLevelBrowserUi.CatalogLevelCode(mapOrScene);
        if (!string.IsNullOrEmpty(cachedCode))
        {
            try { StartCustomLevel(CustomLevelCode.DecodeAndValidateCatalogLevelCode(cachedCode)); }
            catch (Exception exception) { ReportLevelError("Could not load map: " + exception.Message); }
            return;
        }
        SendChat("Looking up map: " + mapOrScene + "...");
        var revision = levelChangeRevision;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var catalog = new WebClient().DownloadString(GunsawMultiplayerPlugin.CustomLevelsUrl);
                plugin.RunOnMainThread(() =>
                {
                    if (MultiplayerSession.IsHosting && revision == levelChangeRevision)
                        LoadCatalogMap(catalog, mapOrScene);
                });
            }
            catch (Exception exception)
            {
                plugin.RunOnMainThread(() =>
                {
                    if (revision == levelChangeRevision) ReportLevelError("Could not load map: " + exception.Message);
                });
            }
        });
    }

    private void StartBuiltInLevel(string scene)
    {
        try
        {
            MultiplayerSession.EndHostCustomLevel(scene);
            SceneLoader.main.LoadScene(scene);
            plugin.status = "Loading " + scene + "...";
        }
        catch (Exception exception) { ReportLevelError("Could not load scene: " + exception.Message); }
    }

    private void LoadCatalogMap(string catalog, string requestedName)
    {
        try
        {
            HeadlessLevelEntry match = null;
            var requestedKey = NormalizeLevelName(requestedName);
            var catalogEntries = ParseCatalog(catalog);
            foreach (var entry in catalogEntries)
                if (NormalizeLevelName(entry.name) == requestedKey) { match = entry; break; }
            if (match == null || string.IsNullOrWhiteSpace(match.code))
            {
                var suggestions = new List<string>();
                foreach (var entry in catalogEntries)
                    if (!string.IsNullOrWhiteSpace(entry.name) &&
                        NormalizeLevelName(entry.name).Contains(requestedKey)) suggestions.Add(entry.name);
                throw new InvalidDataException(suggestions.Count == 0 ? "map not found" :
                    "map not found; try: " + string.Join(" | ", suggestions.GetRange(0, Math.Min(3, suggestions.Count)).ToArray()));
            }
            var mapJson = CustomLevelCode.DecodeAndValidateCatalogLevelCode(match.code);
            StartCustomLevel(mapJson);
        }
        catch (Exception exception) { ReportLevelError("Could not load map: " + exception.Message); }
    }

    private void StartCustomLevel(string levelJson)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(levelJson)) throw new InvalidDataException("no default map is loaded");
            if (SceneLoader.main == null || SceneLoader.main.isLoading) throw new InvalidOperationException("A scene change is already in progress.");
            var levelCode = Compression.Compress(levelJson);
            MultiplayerSession.StartHostCustomLevel(levelJson, levelCode);
            plugin.customLevelJson = levelJson;
            plugin.customLevelCode = levelCode;
            MultiplayerSession.NotifyHostSceneReload("LevelLoader", true);
            plugin.StartCustomLevelLocally(levelJson);
            plugin.status = "Loading custom level...";
        }
        catch (Exception exception) { ReportLevelError("Could not load map: " + exception.Message); }
    }

    private void RestartCurrentLevel()
    {
        try
        {
            var loader = SceneLoader.main;
            if (loader == null) throw new InvalidOperationException("scene loader is not ready");
            loader.LoadScene(SceneManager.GetActiveScene().name);
            plugin.status = "Restarting level...";
        }
        catch (Exception exception) { ReportLevelError("Could not restart level: " + exception.Message); }
    }

    private void ReportLevelError(string message)
    {
        plugin.status = message;
        SendChat(message);
    }
    private string? FindBuiltInScene(string value) =>
        BuiltInScenes.FirstOrDefault(scene => string.Equals(scene, value, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeLevelName(string value)
    {
        var source = value ?? "";
        var builder = new StringBuilder(source.Length);
        foreach (var character in source)
            if (char.IsLetterOrDigit(character)) builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private static List<HeadlessLevelEntry> ParseCatalog(string catalog)
    {
        var result = new List<HeadlessLevelEntry>();
        var matches = Regex.Matches(catalog ?? "", "\\\"name\\\"\\s*:\\s*\\\"(?<name>(?:\\\\.|[^\\\"])*)\\\".*?\\\"code\\\"\\s*:\\s*\\\"(?<code>(?:\\\\.|[^\\\"])*)\\\"", RegexOptions.Singleline);
        foreach (Match match in matches)
        {
            var name = Regex.Unescape(match.Groups["name"].Value);
            var code = Regex.Unescape(match.Groups["code"].Value);
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(code))
                result.Add(new HeadlessLevelEntry { name = name, code = code });
        }
        if (result.Count == 0) throw new InvalidDataException("level catalog returned no maps");
        return result;
    }

    private static bool SendHelp(ushort targetPeerId, int targetSession)
    {
        return SendChat("Maps: !vote change <name>; scenes: actualLevel1/campaign6; !vote restart | !tps | !votedefault | !help | !stop", targetPeerId, targetSession);
    }

    private static bool SendChat(string text, ushort targetPeerId = 0, int? targetSession = null)
    {
        if (!ChatService.TryCreate(text, true, out var packet)) return false;
        if (MultiplayerSession.IsHost && (targetPeerId == 0 || targetPeerId == MultiplayerSession.LocalPeerId))
            MultiplayerHud.AddSystemMessage(packet.Text);
        return targetPeerId == MultiplayerSession.LocalPeerId ||
            MultiplayerSession.Send(packet, targetPeerId, targetSession: targetSession);
    }

    private void ApplyCommandLineOptions()
    {
        brutalMode = plugin.Config.Bind("Headless", "BrutalMode", false, "Enable brutal mode on headless startup.");
        PlayerPrefs.SetInt("difficulty", LobbySettingsSchema.HasCommandLineFlag(commandLineArgs, "--brutal") || brutalMode.Value ? 1 : 0);
        var value = LobbySettingsSchema.CommandLineValue(commandLineArgs, "--master");
        if (!string.IsNullOrWhiteSpace(value) && GunsawMultiplayerPlugin.TryNormalizeServerAddress(value, out var normalized))
        {
            plugin.masterUrl.Value = normalized;
            plugin.lobbyServerAddress = GunsawMultiplayerPlugin.DisplayServerAddress(normalized);
        }
        value = LobbySettingsSchema.CommandLineValue(commandLineArgs, "--name");
        if (!string.IsNullOrWhiteSpace(value)) plugin.lobbyName = value.Trim();
        value = LobbySettingsSchema.CommandLineValue(commandLineArgs, "--host");
        if (!string.IsNullOrWhiteSpace(value)) plugin.playerName = value.Trim();
        LobbySettingsSchema.ApplyCommandLine(plugin.lobbySettings, commandLineArgs);
        if (plugin.lobbySettings.GrabOnlyUnconscious) plugin.lobbySettings.CanGrab = true;
        GunsawMultiplayerPlugin.LogInfo("Headless settings: lobby=" + plugin.lobbyName + ", host=" + plugin.playerName + ", max=" + plugin.lobbySettings.MaxPlayers + ".");
    }

    internal void SaveDifficulty(bool brutal)
    {
        if (MultiplayerSession.ReadBrutalMode() == brutal) return;
        PlayerPrefs.SetInt("difficulty", brutal ? 1 : 0);
        if (brutalMode != null) brutalMode.Value = brutal;
    }

    public void Dispose()
    {
        web?.Dispose();
        keepAliveTimer?.Dispose();
        keepAliveTimer = null;
        if (ReferenceEquals(Instance, this)) Instance = null;
    }

    private sealed class HeadlessLevelEntry { public string name; public string code; }
}
