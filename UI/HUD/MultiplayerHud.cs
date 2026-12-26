using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;

internal sealed partial class MultiplayerHud : MonoBehaviour
{
    private static readonly Regex tagRegex = new(@"<(/?)([A-Za-z][\w:-]*)[^>]*>", RegexOptions.Compiled);
    private static readonly HashSet<string> selfClosingTags = ["br", "page", "space", "sprite"];
    private static readonly Regex emojiRegex = new(@":([^:\s]*)(:?)\z", RegexOptions.Compiled);
    private static readonly List<string> emojiNames =
    [
        "roza", "expie", "milky", "dune", "abomination", "albino", "baron", "chik", "chompy",
        "crystal", "g4-a", "icke", "leapy", "orange", "shelly", "velvet", "voyager"
    ];
    private static string savedChatDraft = "";
    private static int savedChatCaretPosition;
    private static bool savedChatWasOpen;
    private static bool readingChatInput;
    private readonly List<ChatEntry> history = [];
    private readonly List<string> chatSuggestions = [];
    private int chatAutocompletePosition;
    private string localName = "Player";
    private string input = "";
    private int chatCaretPosition;
    private bool chatOpen;
    private bool chatCursorCaptured;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private bool focusChat;
    private bool replicationDebugOverlayEnabled;
    private bool networkStatsVisible;
    private GameObject networkStatsObject;
    private TextMeshProUGUI networkStatsText;
    private TextMeshProUGUI networkStatsTemplate;
    private string networkStatsTextValue = "";
    private float nextNetworkStatsUpdate;
    private MultiplayerHudUi nativeUi;
    private float hostFpsSampleStartedAt;
    private int hostFpsSampleFrames;
    private int hostFps;
    private float lowHostFpsSince = -1f;
    private float nextHostFpsSoundAt;
    private AudioSource warningAudioSource;
    private AudioSource chatMessageSound;
    private TMPro.TMP_Text? warningText;
    private string? lastHostedLobbyWarning;
    private TMP_SpriteAsset spriteAsset;
    private PlayerScript slowmoHudPlayer;
    private readonly Dictionary<GameObject, bool> slowmoHudObjects = [];

    internal static MultiplayerHud Instance { get; private set; }

    internal static bool IsTyping { get; private set; }
    internal bool ChatOpen => chatOpen;
    internal IReadOnlyList<ChatEntry> ChatHistory => history;
    internal IReadOnlyList<string> ChatSuggestions => chatSuggestions;
    internal string ChatInput
    {
        get => input;
        set
        {
            input = value ?? "";
            savedChatDraft = input;
            savedChatWasOpen = chatOpen;
            UpdateChatSuggestions();
        }
    }
    internal bool NetworkStatsVisible => networkStatsVisible;
    internal string NetworkStatsText => networkStatsTextValue;

    internal void Configure(string playerName, string lobbyName, bool menuOpen)
    {
        Instance = this;
        localName = SanitizeName(playerName);
        if (spriteAsset == null)
            CreateSpriteAsset();
        if (savedChatWasOpen && MultiplayerSession.IsInLobby && (!chatOpen || input != savedChatDraft))
        {
            chatOpen = true;
            IsTyping = true;
            focusChat = true;
            input = savedChatDraft;
            chatCaretPosition = Mathf.Clamp(savedChatCaretPosition, 0, input.Length);
            UpdateChatSuggestions();
        }
    }

    private void OnEnable()
    {
        Canvas.preWillRenderCanvases += UpdateNameTags;
        Camera.onPreCull += ApplyCarryPoseBeforeRender;
        Camera.onPostRender += RestoreCarryPoseAfterRender;
        RenderPipelineManager.beginContextRendering += ApplyCarryPoseBeforeRender;
        RenderPipelineManager.endContextRendering += RestoreCarryPoseAfterRender;
    }

    private void OnDisable()
    {
        if (warningText != null) warningText.enabled = false;
        Canvas.preWillRenderCanvases -= UpdateNameTags;
        Camera.onPreCull -= ApplyCarryPoseBeforeRender;
        Camera.onPostRender -= RestoreCarryPoseAfterRender;
        RenderPipelineManager.beginContextRendering -= ApplyCarryPoseBeforeRender;
        RenderPipelineManager.endContextRendering -= RestoreCarryPoseAfterRender;
        PlayerCarrySystem.RestoreRenderPose();
        RestoreSlowmoHud();
        UpdateChatCursor(false);
    }

    private void UpdateNameTags()
    {
        if (nativeUi != null) nativeUi.UpdateNameTags();
    }

    private static void ApplyCarryPoseBeforeRender(Camera camera) => PlayerCarrySystem.LateTick();

    private static void ApplyCarryPoseBeforeRender(ScriptableRenderContext context, List<Camera> cameras) =>
        PlayerCarrySystem.LateTick();

    private static void RestoreCarryPoseAfterRender(Camera camera) => PlayerCarrySystem.RestoreRenderPose();

    private static void RestoreCarryPoseAfterRender(ScriptableRenderContext context, List<Camera> cameras) =>
        PlayerCarrySystem.RestoreRenderPose();

    internal void ResetChat()
    {
        history.Clear();
        input = "";
        chatCaretPosition = 0;
        savedChatCaretPosition = 0;
        chatSuggestions.Clear();
        CloseChat();
    }

    internal void ToggleReplicationDebugOverlay()
    {
        SetReplicationDebugOverlay(!replicationDebugOverlayEnabled);
    }

    internal void SetReplicationDebugOverlay(bool enabled)
    {
        if (replicationDebugOverlayEnabled == enabled) return;
        replicationDebugOverlayEnabled = enabled;
        if (!enabled && nativeUi != null) nativeUi.ClearDebugMarkers();
        AddSystemMessage("Replication markers: " + (replicationDebugOverlayEnabled ? "ON" : "OFF"));
    }

    internal void ToggleNetworkStats()
    {
        if (!MultiplayerSession.IsInLobby) return;
        networkStatsVisible = !networkStatsVisible;
        if (networkStatsVisible) MultiplayerPerformance.Reset();
        if (!networkStatsVisible) DestroyNetworkStatsWidget();
        AddSystemMessage("Network debug: " + (networkStatsVisible ? "ON" : "OFF"));
    }

    private void Update()
    {
        MissionEndReplication.Tick();
        PlayerCarrySystem.Tick();
        ScoreboardSystem.Tick();
        UpdateHostFpsWarning();
        UpdateHostedLobbyWarningSound();
        MultiplayerPerformance.AdvancedEnabled = networkStatsVisible;
        MultiplayerPerformance.Sample();
        if (networkStatsVisible && Input.GetKeyDown(KeyCode.C) &&
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            GUIUtility.systemCopyBuffer = networkStatsTextValue;
        string sender;
        string message;
        ushort senderId;
        while (MultiplayerSession.TryTakeChat(out senderId, out sender, out message, out var connection))
        {
            if (ChatCommandSystem.TryBroadcastActionRequest(senderId, message)) continue;
            if (NetworkAvatarManager.TryBroadcastSwapRequest(senderId, message)) continue;
            if (HeadlessLobbyService.Instance?.TryHandleLobbyChatCommand(senderId, connection, message) == true) continue;
            AddMessage(sender, message, false, senderId);
        }

        if (!MultiplayerSession.IsInLobby)
        {
            DestroyNetworkStatsWidget();
            if (chatOpen) CloseChat();
            return;
        }
        if (networkStatsVisible && MultiplayerSession.IsInLobby) UpdateNetworkStatsWidget();
        else if (networkStatsObject != null) DestroyNetworkStatsWidget();
        if (CanCastHeadlessVote)
        {
            if (Input.GetKeyDown(KeyCode.F5))
                CastHeadlessVote(true);
            else if (Input.GetKeyDown(KeyCode.F6))
                CastHeadlessVote(false);
        }
        if (ArsenalMenu.IsOpen || PaperNoteMenu.BlocksInput || MultiplayerLobbyUi.IsOpenInGame
            || !chatOpen && LogicTickService.HudCapturesInput) return;
        bool chatOpenKeyDown = Input.GetKeyDown(Controls.keys[Controls.OPEN_CHAT]);
        if (!chatOpen && chatOpenKeyDown && CanOpenChat(Controls.keys[Controls.OPEN_CHAT]))
        {
            chatOpen = true;
            IsTyping = true;
            focusChat = true;
            input = "";
            chatCaretPosition = 0;
            savedChatDraft = "";
            savedChatCaretPosition = 0;
            savedChatWasOpen = true;
            UpdateChatSuggestions();
            return;
        }
        if (!chatOpen) return;
        if (GetChatKeyDown(Controls.keys[Controls.CLOSE_CHAT]))
        { // Lets hope that bind is not typable
            CloseChat();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            CompleteChatInput();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            Submit();
    }

    private static bool CanOpenChat(KeyCode key)
    {
        if (MissionManager.main != null && MissionManager.main.finished && (key == KeyCode.Return || key == KeyCode.KeypadEnter))
            return false;

        return !Controls.IsTextInputSelected;
    }

    private static bool GetChatKeyDown(KeyCode key)
    {
        readingChatInput = true;
        try
        {
            return Input.GetKeyDown(key);
        }
        finally
        {
            readingChatInput = false;
        }
    }

    private void LateUpdate()
    {
        if (HeadlessLobbyService.IsHeadlessMode) return;
        UpdateChatCursor(chatOpen || MultiplayerLobbyUi.IsOpenInGame || LogicTickService.HudCapturesInput ||
            CanCastHeadlessVote && !ArsenalMenu.IsOpen && !PaperNoteMenu.BlocksInput);
        UpdateSlowmoHud();
        if (nativeUi == null) nativeUi = gameObject.GetComponent<MultiplayerHudUi>() ?? gameObject.AddComponent<MultiplayerHudUi>();
        if (replicationDebugOverlayEnabled && MultiplayerSession.IsHost)
        {
            nativeUi.BeginDebugFrame();
            if (WorldReplication.Instance != null) WorldReplication.Instance.DrawReplicationDebugOverlay();
            if (NpcReplication.Instance != null) NpcReplication.Instance.DrawReplicationDebugOverlay();
        }
        nativeUi.Configure(this);
        UpdateHeadlessVoteUi();
        UpdateHostWarning();
    }

    private void UpdateChatCursor(bool visible)
    {
        if (visible)
        {
            if (!chatCursorCaptured)
            {
                previousCursorVisible = Cursor.visible;
                previousCursorLock = Cursor.lockState;
                chatCursorCaptured = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (chatCursorCaptured)
        {
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible || GameManager.main != null && GameManager.main.paused;
            chatCursorCaptured = false;
        }
    }

    private void UpdateSlowmoHud()
    {
        var player = PlayerScript.player;
        if (!MultiplayerSession.IsInLobby || player != slowmoHudPlayer)
            RestoreSlowmoHud();
            
        if (!MultiplayerSession.IsInLobby || player == null)
            return;
            
        slowmoHudPlayer = player;
        
        if (player.slowmoBarImage != null && player.slowmoBarImage.transform.parent != null)
            HideSlowmoHudObject(player.slowmoBarImage.transform.parent.gameObject);
            
        if (player.powerImage != null)
            HideSlowmoHudObject(player.powerImage.gameObject);
            
        if (player.powerBackImage != null)
            HideSlowmoHudObject(player.powerBackImage.gameObject);
    }

    private void HideSlowmoHudObject(GameObject target)
    {
        if (!slowmoHudObjects.ContainsKey(target))
            slowmoHudObjects.Add(target, target.activeSelf);
            
        if (target.activeSelf) 
            target.SetActive(false);
    }

    private void RestoreSlowmoHud()
    {
        foreach (var entry in slowmoHudObjects)
            if (entry.Key != null) 
                entry.Key.SetActive(entry.Value);
                
        slowmoHudObjects.Clear();
        slowmoHudPlayer = null;
    }

    private void UpdateHostFpsWarning()
    {
        if (!MultiplayerSession.IsActive)
        {
            hostFps = 0;
            lowHostFpsSince = -1f;
            return;
        }
        if (MultiplayerSession.IsHost)
        {
            hostFpsSampleFrames++;
            if (hostFpsSampleStartedAt <= 0f) hostFpsSampleStartedAt = Time.unscaledTime;
            var elapsed = Time.unscaledTime - hostFpsSampleStartedAt;
            if (elapsed >= 0.5f)
            {
                hostFps = Mathf.RoundToInt(hostFpsSampleFrames / elapsed);
                hostFpsSampleFrames = 0;
                hostFpsSampleStartedAt = Time.unscaledTime;
                MultiplayerSession.Send(new HostFpsPacket((ushort)Mathf.Clamp(hostFps, 0, ushort.MaxValue)), 0, false);
            }
        }
        else
        {
            while (MultiplayerSession.TryTakeHostFps(out _, out var packet)) hostFps = packet.FPS;
        }
        if (MultiplayerSession.IsHost)
        {
            lowHostFpsSince = -1f;
            nextHostFpsSoundAt = 0f;
            return;
        }
        if (hostFps > 0 && hostFps < 50)
        {
            if (lowHostFpsSince < 0f) lowHostFpsSince = Time.unscaledTime;
        }
        else
        {
            lowHostFpsSince = -1f;
            nextHostFpsSoundAt = 0f;
        }
        UpdateHostFpsAlertSound();
    }

    private bool HostFpsWarningActive => lowHostFpsSince >= 0f &&
        Time.unscaledTime - lowHostFpsSince >= 5f;

    private void UpdateHostFpsAlertSound()
    {
        if (!HostFpsWarningActive || hostFps >= 20 || !MultiplayerSession.IsActive ||
            Time.unscaledTime < nextHostFpsSoundAt) return;
        PlayWarningSound();
        nextHostFpsSoundAt = Time.unscaledTime + 30f;
    }

    private void UpdateHostedLobbyWarningSound()
    {
        var warning = GunsawMultiplayerPlugin.Instance?.HostedLobbyWarning;
        if (warning == lastHostedLobbyWarning) return;
        lastHostedLobbyWarning = warning;
        if (warning != null) PlayWarningSound();
    }

    private void PlayWarningSound()
    {
        if (warningAudioSource == null)
        {
            warningAudioSource = gameObject.AddComponent<AudioSource>();
            warningAudioSource.clip = Resources.Load<AudioClip>("Sounds/oxygenAlert");
            warningAudioSource.spatialBlend = 0f;
        }
        if (warningAudioSource.clip != null) warningAudioSource.PlayOneShot(warningAudioSource.clip, 0.65f);
    }

    private void UpdateHostWarning()
    {
        var warning = GunsawMultiplayerPlugin.Instance?.HostedLobbyWarning;
        var color = Color.red;
        if (warning == null)
        {
            if (!MultiplayerSession.IsActive || MultiplayerSession.IsHost || !HostFpsWarningActive)
            {
                if (warningText != null) warningText.enabled = false;
                return;
            }
            warning = "The host cannot handle the load. Issues with props are inevitable.";
            if (hostFps >= 20) color = new Color(1f, 0.52f, 0f);
        }

        if (warningText == null)
        {
            var canvas = OverlayUi.Canvas(transform, "Host warning", 140);
            var label = OverlayUi.Rect(canvas, "Warning");
            label.anchorMin = label.anchorMax = Vector2.right;
            label.pivot = Vector2.right;
            label.anchoredPosition = new Vector2(-20, 20);
            label.sizeDelta = new Vector2(550, 52);
            warningText = OverlayUi.Text(label, "", 16, TMPro.TextAlignmentOptions.BottomRight);
            warningText.fontStyle = TMPro.FontStyles.Bold;
            warningText.enableWordWrapping = false;
        }
        warningText.enabled = true;
        warningText.color = color;
        var icon = Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? "[!]" : "[.]";
        warningText.text = icon + " " + warning;
    }

    private void UpdateNetworkStatsWidget()
    {
        if (Time.unscaledTime >= nextNetworkStatsUpdate)
        {
            nextNetworkStatsUpdate = Time.unscaledTime + 0.25f;
            var stats = MultiplayerSession.DebugStats();
            var npc = NpcReplication.Instance;
            var world = WorldReplication.Instance;
            networkStatsTextValue = "MODE " + MultiplayerSession.ActiveTransport + "   HOST FPS " + hostFps + "\n" + string.Format("PING {0} ms   RX {1:0.0} KB/s   TX {2:0.0} KB/s   PLOSS {3:0.0}%\n" +
                "OUT/s  NPC P:{4} S:{5}   WORLD P:{6} S:{7}\n" +
                "IN/s   NPC P:{8} S:{9}   WORLD P:{10} S:{11}\n" +
                "LAST  NPC {12}/{13}   PROPS {14}/{15}   OTHER {16}/{17}\n" +
                "SLEEP NPC {18}   PROPS {19}   OTHER {20}\n" +
                "CPU/s  NPC {21:0.0}ms  WORLD {22:0.0}ms  AVATAR {23:0.0}ms  DIST {24:0.0}ms\n" +
                "AV S {25:0.0}ms  A {26:0.0}ms\n" +
                "TX MIX  NPC {27:0.0}KB {28:0}%  WORLD {29:0.0}KB {30:0}%\n" +
                "        AVATAR {31:0.0}KB {32:0}%  OTHER {33:0.0}KB {34:0}%\n" +
                "NPC PART  core {35:0.0}  rig {36:0.0}  limbs {37:0.0} KB/s\n" +
                "          tails {38:0.0}  weapon {39:0.0}  fx {40:0.0} KB/s\n",
                stats.PingMs < 0 ? "-" : stats.PingMs.ToString(),
                stats.ReceivedBytesPerSecond / 1024f,
                stats.SentBytesPerSecond / 1024f,
                stats.PacketLossPercent,
                npc == null ? 0 : npc.SentPacketsPerSecond,
                npc == null ? 0 : npc.SentStatesPerSecond,
                world == null ? 0 : world.SentPacketsPerSecond,
                world == null ? 0 : world.SentStatesPerSecond,
                npc == null ? 0 : npc.ReceivedPacketsPerSecond,
                npc == null ? 0 : npc.ReceivedStatesPerSecond,
                world == null ? 0 : world.ReceivedPacketsPerSecond,
                world == null ? 0 : world.ReceivedStatesPerSecond,
                npc == null ? 0 : npc.TotalNpcCount,
                npc == null ? 0 : npc.LastSnapshotNpcCount,
                world == null ? 0 : world.TotalPropCount,
                world == null ? 0 : world.LastSnapshotPropCount,
                world == null ? 0 : world.TotalOtherCount,
                world == null ? 0 : world.LastSnapshotOtherCount,
                npc == null ? 0 : npc.CulledNpcCount,
                world == null ? 0 : world.CulledPropCount,
                world == null ? 0 : world.CulledOtherCount,
                MultiplayerPerformance.NpcMillisecondsPerSecond,
                MultiplayerPerformance.WorldMillisecondsPerSecond,
                MultiplayerPerformance.AvatarMillisecondsPerSecond,
                MultiplayerPerformance.DistanceMillisecondsPerSecond,
                MultiplayerPerformance.AvatarSerializeMillisecondsPerSecond,
                MultiplayerPerformance.AvatarApplyMillisecondsPerSecond,
                stats.SentNpcBytesPerSecond / 1024f,
                TrafficPercent(stats.SentNpcBytesPerSecond, stats.SentBytesPerSecond),
                stats.SentWorldBytesPerSecond / 1024f,
                TrafficPercent(stats.SentWorldBytesPerSecond, stats.SentBytesPerSecond),
                stats.SentAvatarBytesPerSecond / 1024f,
                TrafficPercent(stats.SentAvatarBytesPerSecond, stats.SentBytesPerSecond),
                stats.SentOtherBytesPerSecond / 1024f,
                TrafficPercent(stats.SentOtherBytesPerSecond, stats.SentBytesPerSecond),
                (npc == null ? 0 : npc.CoreBytesPerSecond) / 1024f,
                (npc == null ? 0 : npc.RigBytesPerSecond) / 1024f,
                (npc == null ? 0 : npc.LimbBytesPerSecond) / 1024f,
                (npc == null ? 0 : npc.TailBytesPerSecond) / 1024f,
                (npc == null ? 0 : npc.WeaponBytesPerSecond) / 1024f,
                (npc == null ? 0 : npc.EffectsBytesPerSecond) / 1024f);
            networkStatsTextValue += string.Format("\nWORLD CPU  disc {0:0.0}  ser {1:0.0}  read {2:0.0}  apply {3:0.0}\n" +
                "           input {4:0.0}  contacts {5:0.0} ms/s\n" +
                "NPC CPU    disc {6:0.0}  anim {7:0.0}  ser {8:0.0}  read {9:0.0}\n" +
                "           apply {10:0.0}  interp {11:0.0} ms/s\n" +
                "WORLD DETAIL bodies {12:0.0}  env {13:0.0}  spawn {14:0.0}  parse {22:0.0}  wire {24:0.0}  decode {25:0.0}  dispatch {26:0.0}  env-ap {23:0.0}\n" +
                "NPC DETAIL   state {15:0.0}  zip {16:0.0}  unzip {17:0.0}  parse {18:0.0}\n" +
                "NPC APPLY    proxy {19:0.0}  pose {20:0.0}  visual {21:0.0} ms/s",
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldDiscovery),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSerialize),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotRead),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldStateApply),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldInput),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldContacts),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcDiscovery),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcAnimation),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcSerialize),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcSnapshotRead),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateApply),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcInterpolate),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSerializeBodies),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSerializeEnvironment),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotObjects),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcSerializeStates),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcCompress),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcDecompress),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcSnapshotParse),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcProxyLookup),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStatePose),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcVisuals),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotParse),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldEnvironmentApply),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotWireResolve),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotDecode),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotDispatch));
            networkStatsTextValue += string.Format("\nWORLD FLOW  fire {0:0.0}  zone {1:0.0}  queue {2:0.0}  saws {3:0.0}  weapons {4:0.0}\n" +
                "            authority {5:0.0}  send {6:0.0}  lod-freeze {7:0.0}  rest {8:0.0} ms/s",
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldFireRefresh),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldZonePrompt),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldSnapshotQueue),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldClientSaws),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldDroppedWeaponIndicators),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldAuthorityMaintenance),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldClientSend),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.WorldClientLodFreeze),
                MultiplayerPerformance.WorldUnaccountedMillisecondsPerSecond);
            networkStatsTextValue += string.Format("\nNPC POSE     core {0:0.0}  rig {1:0.0}  limbs {2:0.0}  tails {3:0.0}\n" +
                "             xform {4:0.0} ms/s\n" +
                "NPC INTERP   bodies {5:0.0}  xform {6:0.0} ms/s\n" +
                "NPC LOD      in {7}  full {8}  root {9}  skip {10}",
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateCore),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateRig),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateLimbs),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateTails),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcStateTransforms),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcInterpolateBodies),
                MultiplayerPerformance.PhaseMillisecondsPerSecond(MultiplayerPerformancePhase.NpcInterpolateTransforms),
                npc == null ? 0 : npc.ReceivedStatesPerSecond,
                npc == null ? 0 : npc.ClientFullPoseCount,
                npc == null ? 0 : npc.ClientPoseCulledCount,
                npc == null ? 0 : npc.ClientSkippedPoseCount);
        }
        var manager = GameManager.main;
        if (manager == null) return;
        var template = manager.pauseMenuText;
        if (template == null) return;
        if (networkStatsObject == null || networkStatsTemplate != template)
            CreateNetworkStatsWidget(template);
        if (networkStatsText == null) return;
        networkStatsText.text = networkStatsTextValue;
    }

    private static float TrafficPercent(int bytes, int total)
    {
        return total <= 0 ? 0f : bytes * 100f / total;
    }

    private void CreateNetworkStatsWidget(TextMeshProUGUI template)
    {
        DestroyNetworkStatsWidget();
        var clone = Instantiate(template.gameObject, template.transform.parent, false);
        clone.name = "GunsawMultiplayerNetworkStats";
        clone.transform.SetAsLastSibling();
        networkStatsObject = clone;
        networkStatsTemplate = template;
        networkStatsText = clone.GetComponent<TextMeshProUGUI>();
        var sourceRect = template.transform as RectTransform;
        var cloneRect = clone.transform as RectTransform;
        if (sourceRect != null && cloneRect != null)
        {
            cloneRect.anchorMin = Vector2.zero;
            cloneRect.anchorMax = Vector2.zero;
            cloneRect.pivot = Vector2.zero;
            cloneRect.anchoredPosition = new Vector2(18f, 18f);
            cloneRect.sizeDelta = new Vector2(Mathf.Max(sourceRect.sizeDelta.x, 920f),
                Mathf.Max(sourceRect.sizeDelta.y, 550f));
        }
        ConfigureNetworkStatsTextOverflow();
        clone.SetActive(true);
    }

    private void ConfigureNetworkStatsTextOverflow()
    {
        if (networkStatsText == null) return;
        networkStatsText.enableWordWrapping = false;
        networkStatsText.overflowMode = TextOverflowModes.Overflow;
    }

    private void DestroyNetworkStatsWidget()
    {
        if (networkStatsObject != null) Destroy(networkStatsObject);
        networkStatsObject = null;
        networkStatsText = null;
        networkStatsTemplate = null;
        networkStatsTextValue = "";
        nextNetworkStatsUpdate = 0f;
    }

    private void CreateSpriteAsset()
    {
        if (spriteAsset != null)
        {
            TMP_Settings.defaultSpriteAsset.fallbackSpriteAssets.Remove(spriteAsset);
            Destroy(spriteAsset);
        }

        var atlas = EmbeddedTextureLoader.Load("GunsawMultiplayer.Assets.emoji.png", TextureFormat.RGBA32, true);
        if (atlas == null)
            return;

        spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        spriteAsset.name = "emoji";
        spriteAsset.material = new Material(Shader.Find("TextMeshPro/Sprite")) { mainTexture = atlas };
        spriteAsset.spriteSheet = atlas;

        // Set version string to make TMP_SpriteAsset shut up.
        // If you don't do this, you get a useless debug message from TMP_SpriteAsset.UpgradeSpriteAsset()
        // Not only does that method not 'upgrade' anything, as there are no glyphs in the asset right now,
        // but it will also later throw an exception since spriteInfoList is null.
        // Intentionally using reflection here so that we don't need to publicize the entire TextMeshPro assembly
        AccessTools.Field(typeof(TMP_SpriteAsset), "m_Version").SetValue(spriteAsset, "1.1.0");

        const int glyphSize = 64;
        int n = atlas.width / glyphSize;
        for (int i = 0; i < n; i++)
        {
            float x = i * glyphSize;
            float y = 0;

            var glyph = new TMP_SpriteGlyph
            {
                index = (uint)i,
                metrics = new GlyphMetrics(
                    width: glyphSize,
                    height: glyphSize,
                    bearingX: 0,
                    bearingY: glyphSize * 0.8f,
                    advance: glyphSize),
                glyphRect = new GlyphRect((int)x, (int)y, glyphSize, glyphSize),
                scale = 1.5f,
                sprite = Sprite.Create(
                    atlas,
                    new Rect(x, y, glyphSize, glyphSize),
                    new Vector2(0.5f, 0.5f),
                    100f)
            };
            spriteAsset.spriteGlyphTable.Add(glyph);

            var character = new TMP_SpriteCharacter((uint)i, glyph)
            {
                name = emojiNames[i],
                scale = 1f
            };
            spriteAsset.spriteCharacterTable.Add(character);
        }

        spriteAsset.UpdateLookupTables();

        TMP_Settings.defaultSpriteAsset.fallbackSpriteAssets.Add(spriteAsset);
    }

    internal void Submit()
    {
        var message = SanitizeMessage(input);
        input = "";
        chatCaretPosition = 0;
        savedChatDraft = "";
        savedChatCaretPosition = 0;
        chatSuggestions.Clear();
        if (!string.IsNullOrEmpty(message))
        {
            if (GunsawMultiplayerPlugin.Instance.TryHandleHostCommand(message))
            {
                CloseChat();
                return;
            }
            if (message.StartsWith(">", StringComparison.Ordinal))
                message = "<color=#789922>" + message + "</color>";
                
            AddMessage(localName, message, true, MultiplayerSession.LocalPeerId);
            ChatPacket packet;
            if (MultiplayerSession.IsConnected && ChatService.TryCreate(message, false, out packet)) MultiplayerSession.Send(packet);
        }
        CloseChat();
    }

    internal void CloseChat()
    {
        chatOpen = false;
        UpdateChatCursor(false);
        focusChat = false;
        IsTyping = false;
        savedChatWasOpen = false;
        savedChatDraft = "";
        savedChatCaretPosition = 0;
        chatSuggestions.Clear();
    }

    internal int ChatCaretPosition => Mathf.Clamp(chatCaretPosition, 0, input.Length);

    internal void SetChatCaretPosition(int value)
    {
        chatCaretPosition = Mathf.Clamp(value, 0, input.Length);
        if (!chatOpen) return;
        savedChatCaretPosition = chatCaretPosition;
        savedChatDraft = input;
        savedChatWasOpen = true;
    }

    private void UpdateChatSuggestions()
    {
        chatSuggestions.Clear();
        if (input.StartsWith("/", StringComparison.Ordinal))
        {
            chatAutocompletePosition = 0;
            var separator = input.IndexOfAny([' ', '\t']);
            if (separator < 0)
            {
                foreach (var command in ChatCommandSystem.CommandNames)
                    if (command.StartsWith(input, StringComparison.OrdinalIgnoreCase)) 
                        chatSuggestions.Add(command);
                return;
            }

            var commandName = input.Substring(0, separator);
            if (string.Equals(commandName, "/w", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(commandName, "/msg", StringComparison.OrdinalIgnoreCase))
            {
                var whisperPrefix = input.Substring(separator).TrimStart();
                var quotedPrefix = whisperPrefix.StartsWith("\"", StringComparison.Ordinal) ? whisperPrefix : "\"" + whisperPrefix;
                foreach (var peerId in MultiplayerSession.PeerIds().Concat(new[] { MultiplayerSession.LocalPeerId }))
                {
                    var name = MultiplayerSession.PlayerName(peerId);
                    if (name.IndexOf('"') < 0)
                        AddPlayerSuggestion("\"" + name + "\"", commandName + " ", quotedPrefix);
                    else
                        AddPlayerSuggestion(name, commandName + " ", whisperPrefix);
                }
                return;
            }
            if (string.Equals(commandName, "/swap", StringComparison.OrdinalIgnoreCase))
            {
                var characterPrefix = input.Substring(separator).TrimStart();
                foreach (var character in NetworkAvatarManager.SwapCharacterNames())
                {
                    if (character.StartsWith(characterPrefix, StringComparison.OrdinalIgnoreCase))
                        chatSuggestions.Add("/swap " + character);
                }
                return;
            }
            
            if (!string.Equals(commandName, "/tp", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(commandName, "/ban", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(commandName, "/kick", StringComparison.OrdinalIgnoreCase))
                return;

            var namePrefix = input.Substring(separator).TrimStart();
            foreach (var peerId in MultiplayerSession.PeerIds())
                AddPlayerSuggestion(MultiplayerSession.PlayerName(peerId), commandName + " ", namePrefix);
            return;
        }

        var mentionPosition = input.LastIndexOf('@');
        if (mentionPosition >= 0 && (mentionPosition == 0 || !char.IsLetterOrDigit(input[mentionPosition - 1]) && input[mentionPosition - 1] != '_' && input[mentionPosition - 1] != '@'))
        {
            var namePrefix = input.Substring(mentionPosition + 1);
            chatAutocompletePosition = mentionPosition;
            
            foreach (var peerId in MultiplayerSession.PeerIds())
                AddPlayerSuggestion(SanitizeName(MultiplayerSession.PlayerName(peerId)), "@", namePrefix);
           
            AddPlayerSuggestion(localName, "@", namePrefix);
           
            if (chatSuggestions.Count > 0) 
                return;
        }

        if (input.Contains(':'))
        {
            var match = emojiRegex.Match(input);
            if (!match.Success) return;
            var emojiName = match.Groups[1].Value;
            bool isClosed = match.Groups[2].Length > 0;
            if (isClosed)
            {
                var canonical = emojiNames.Find(e => string.Equals(e, emojiName, StringComparison.OrdinalIgnoreCase));
                if (canonical == null) return;
                var chatInput = ChatInput.Substring(0, match.Index);
                chatInput += $"<sprite name=\"{canonical}\">";
                ChatInput = chatInput;
                SetChatCaretPosition(ChatInput.Length);
            }
            else
            {
                chatAutocompletePosition = match.Index;
                foreach (var emoji in emojiNames)
                    if (emoji.StartsWith(emojiName, StringComparison.OrdinalIgnoreCase))
                        chatSuggestions.Add($":{emoji}:");
            }
        }
    }

    private void AddPlayerSuggestion(string playerName, string prefix, string namePrefix)
    {
        if (string.IsNullOrEmpty(playerName) ||
            !playerName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) return;
        var suggestion = prefix + playerName;
        if (!chatSuggestions.Contains(suggestion)) chatSuggestions.Add(suggestion);
    }

    private void CompleteChatInput()
    {
        if (chatSuggestions.Count == 0) return;
        var chatInput = ChatInput.Substring(0, chatAutocompletePosition);
        chatInput += chatSuggestions[0];
        if (chatSuggestions[0].StartsWith("@", StringComparison.Ordinal) || string.Equals(chatInput, "/tp", StringComparison.OrdinalIgnoreCase) || string.Equals(chatInput, "/ban", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(chatInput, "/w", StringComparison.OrdinalIgnoreCase) || string.Equals(chatInput, "/msg", StringComparison.OrdinalIgnoreCase) ||
            chatInput.StartsWith("/w ", StringComparison.OrdinalIgnoreCase) || chatInput.StartsWith("/msg ", StringComparison.OrdinalIgnoreCase))
            chatInput += " ";
        ChatInput = chatInput;
        SetChatCaretPosition(ChatInput.Length);
    }

    private void AddMessage(string sender, string message, bool local, ushort peerId = 0)
    {
        var entry = new ChatEntry
        {
            Sender = SanitizeName(sender),
            Message = sender == "SYSTEM" && peerId == 0 ? CloseTags((message ?? "").Replace("\r", "").Trim()) : SanitizeMessage(message),
            Local = local,
            PeerId = peerId,
            CreatedAt = Time.unscaledTime,
            Clock = DateTime.Now.ToString("HH:mm")
        };
        if (string.IsNullOrEmpty(entry.Message)) return;
        entry.DisplayMessage = ChatLinks.Format(entry.Message, localName, MultiplayerSession.PeerIds()
                                        .Select(peerId => SanitizeName(MultiplayerSession.PlayerName(peerId))));
        history.Add(entry);
        
        while (history.Count > 80) 
            history.RemoveAt(0);
        
        var shouldSend = entry.Sender.IndexOf("SYSTEM", StringComparison.OrdinalIgnoreCase) < 0 || 
                         entry.Message.IndexOf("joined", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         entry.Message.IndexOf("left", StringComparison.OrdinalIgnoreCase) >= 0;
        
        if (!local && shouldSend)
            PlayChatMessageSound();
    }

    private void PlayChatMessageSound()
    {
        if (chatMessageSound == null)
        {
            chatMessageSound = gameObject.AddComponent<AudioSource>();
            chatMessageSound.clip = Resources.Load<AudioClip>("sounds/hitmark");
            chatMessageSound.spatialBlend = 0f;
        }
        if (chatMessageSound.clip != null) chatMessageSound.PlayOneShot(chatMessageSound.clip);
    }

    internal static void AddSystemMessage(string message)
    {
        Instance?.AddMessage("SYSTEM", message, false);
    }

    internal static void DrawReplicationMarker(Vector3 position, bool sent)
    {
        if (Instance != null && Instance.nativeUi != null) Instance.nativeUi.AddDebugMarker(position, sent);
    }

    private static string SanitizeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Player";
        var result = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return result.Length > 32 ? result.Substring(0, 32) : result;
    }

    private static string SanitizeMessage(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = value.Replace("\r", " ").Replace("\n", " ").Trim();
        var trimmed = result.Length > 256 ? result.Substring(0, 256) : result;
        return CloseTags(trimmed);
    }

    private static string CloseTags(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        var sb = new StringBuilder();
        var stack = new List<string>();
        int lastIndex = 0;

        foreach (Match match in tagRegex.Matches(input))
        {
            sb.Append(input, lastIndex, match.Index - lastIndex);
            lastIndex = match.Index + match.Length;

            bool isClosing = match.Groups[1].Value == "/";
            string tagName = match.Groups[2].Value;

            if (selfClosingTags.Contains(tagName))
            {
                sb.Append(match.Value);
                continue;
            }

            if (!isClosing)
            {
                sb.Append(match.Value);
                stack.Add(tagName);
            }
            else
            {
                int matchIndex = stack.LastIndexOf(tagName);
                if (matchIndex == -1)
                    continue; // We found a stray closing tag, just drop it

                for (int i = stack.Count - 1; i > matchIndex; i--)
                    sb.Append(GetClosingTag(stack[i]));

                sb.Append(match.Value);

                stack.RemoveRange(matchIndex, stack.Count - matchIndex);
            }
        }

        sb.Append(input, lastIndex, input.Length - lastIndex);

        for (int i = stack.Count - 1; i >= 0; i--)
            sb.Append(GetClosingTag(stack[i]));

        return sb.ToString();

        static string GetClosingTag(string tagName)
        {
            if (string.Equals(tagName, "alpha", StringComparison.OrdinalIgnoreCase))
                return "<alpha=#FF>";
            return $"</{tagName}>";
        }
    }

    internal sealed class ChatEntry
    {
        internal string Sender;
        internal string Message;
        internal string DisplayMessage;
        internal bool Local;
        internal ushort PeerId;
        internal float CreatedAt;
        internal string Clock;
    }

    // Prevents game ui from reading anything when chat is open

}
