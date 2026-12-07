using UnityEngine;

internal interface ILogicTickNode
{
    void LogicEvaluate();
}

internal interface IActivationIdReceiver
{
    int ActivationId { get; }
}

internal sealed class LogicTickService : MonoBehaviour
{
    private static LogicTickService instance;
    private readonly List<ILogicTickNode> nodes = new List<ILogicTickNode>();
    private readonly HashSet<int> outputs = new HashSet<int>();
    private readonly List<ILogicTickNode> snapshot = new List<ILogicTickNode>();
    private readonly Dictionary<int, List<ActivationReceiver>> receivers = new Dictionary<int, List<ActivationReceiver>>();
    private readonly Stack<List<ActivationReceiver>> receiverLists = new Stack<List<ActivationReceiver>>();
    private readonly List<Component> components = new List<Component>();
    private readonly List<int> fallbackTargets = new List<int>();
    private bool routeAsMessage;
    private BodyScript[]? sceneBodies;
    private Rigidbody2D[]? sceneRigidbodies;
    private AdvancedLogicRuntime? advanced;
    private bool playerAimRequested;
    private bool playerMotionRequested;
    private bool playerDamageRequested;
    private bool damageControlRequested;
    private bool pickupControlRequested;
    private bool respawnControlRequested;
    private bool deathControlRequested;
    private AdvancedLogicInputControls? advancedInput;
    private AdvancedLogicHud? advancedHud;
    private AdvancedLogicPresentation? presentation;
    private string diagnosticText = "";
    private RectTransform? diagnosticCanvas;
    private RectTransform? diagnosticPanel;
    private UnityEngine.UI.ScrollRect? diagnosticScroll;
    private TMPro.TMP_Text? diagnosticLabel;
    private RectTransform? debuggerControls;
    private RectTransform? breakpointList;
    private TMPro.TMP_Text? debuggerLocation;
    private UnityEngine.UI.Button? pauseButton, stepButton, continueButton;
    private AdvancedLogicNode[] renderedBreakpoints = [];
    private float diagnosticRefresh;
    private static int loadedMapEpoch = int.MinValue;
    private static int loadedMapScene = int.MinValue;

    private readonly struct ActivationReceiver
    {
        internal readonly LogicRuntimeBase Node;
        internal readonly int TargetIndex;

        internal ActivationReceiver(LogicRuntimeBase node, int targetIndex)
        {
            Node = node;
            TargetIndex = targetIndex;
        }
    }

    internal static bool CanSimulate => !MultiplayerSession.IsActive || MultiplayerSession.IsHost;
    internal static bool NeedsPlayerAim => instance != null && instance.playerAimRequested;
    internal static void RequestPlayerAim() => Ensure().playerAimRequested = true;
    internal static bool NeedsPlayerMotion => instance != null && instance.playerMotionRequested;
    internal static void RequestPlayerMotion() => Ensure().playerMotionRequested = true;
    internal static bool NeedsPlayerDamage => instance != null && instance.playerDamageRequested;
    internal static void RequestPlayerDamage() => Ensure().playerDamageRequested = true;
    internal static bool NeedsDamageControl => instance != null && instance.damageControlRequested;
    internal static void RequestDamageControl() => Ensure().damageControlRequested = true;
    internal static bool NeedsPickupControl => instance != null && instance.pickupControlRequested;
    internal static void RequestPickupControl() => Ensure().pickupControlRequested = true;
    internal static bool NeedsRespawnControl => instance != null && instance.respawnControlRequested;
    internal static void RequestRespawnControl() => Ensure().respawnControlRequested = true;
    internal static bool NeedsDeathControl => instance != null && instance.deathControlRequested;
    internal static bool NeedsHitControl => NeedsDamageControl || NeedsDeathControl;
    internal static void RequestDeathControl() => Ensure().deathControlRequested = true;

    internal static bool AllowGameplayDeath(ushort peer, BodyScript body)
    {
        if (!CanSimulate || instance == null || instance.advanced is not AdvancedLogicRuntime runtime
            || !runtime.HasBeforeDeath || runtime.GameWorld is not AdvancedLogicUnityWorld world
            || !IsLoadedMapEpoch(MultiplayerSession.CurrentSceneEpoch, body.gameObject.scene.handle))
            return true;
        var target = world.CapturePlayer(peer, body);
        return target.Player.HasValue && runtime.AllowDeath(target);
    }

    internal static bool AdjustAutomaticRespawn(ushort peer, BodyScript body, ref Vector2 position)
    {
        if (!CanSimulate || instance == null || instance.advanced is not AdvancedLogicRuntime runtime
            || !runtime.HasBeforeRespawn || runtime.GameWorld is not AdvancedLogicUnityWorld world)
            return true;
        var target = world.CapturePlayer(peer, body);
        return target.Player.HasValue && runtime.AdjustRespawn(target, ref position);
    }

    internal static bool AdjustGameplayDamage(ushort peer, BodyScript body, ref float amount)
    {
        if (!CanSimulate || instance == null || instance.advanced is not AdvancedLogicRuntime runtime
            || !runtime.HasBeforeDamage || runtime.GameWorld is not AdvancedLogicUnityWorld world
            || !IsLoadedMapEpoch(MultiplayerSession.CurrentSceneEpoch, body.gameObject.scene.handle))
            return true;
        var target = world.CapturePlayer(peer, body);
        return !target.Player.HasValue || runtime.AdjustDamage(target, ref amount);
    }
    internal static bool IsAdvancedJointBody(Rigidbody2D body) =>
        instance != null && instance.advanced?.GameWorld is AdvancedLogicUnityWorld world && world.IsJointBody(body);

    internal static bool AllowLocalItemPickup(BodyWepPickup pickup)
    {
        var local = PlayerScript.player;
        var weapon = pickup.curDrop;
        if (local == null || local.bodyScript == null || weapon == null || Input.GetKey(local.keys["Walk"])) return true;
        return AllowItemPickup(MultiplayerSession.LocalPeerId, local.bodyScript, weapon);
    }

    internal static bool AllowItemPickup(ushort peer, BodyScript body, DroppedWeapon weapon)
    {
        if (!CanSimulate || instance == null || instance.advanced is not AdvancedLogicRuntime runtime
            || !runtime.HasBeforeItemPickup || runtime.GameWorld is not AdvancedLogicUnityWorld world
            || !IsLoadedMapEpoch(MultiplayerSession.CurrentSceneEpoch, body.gameObject.scene.handle))
            return true;
        var player = world.CapturePlayer(peer, body);
        if (!player.Player.HasValue) return false;
        return runtime.AllowItemPickup(player, new AdvancedLogicValue((Vector2)weapon.transform.position),
            world.CaptureEntity(weapon).ConvertTo(AdvancedLogicType.EntityRef), new AdvancedLogicValue(weapon.stats?.name ?? ""));
    }
    internal static BodyScript[] SceneBodies => Ensure().sceneBodies ??= FindObjectsOfType<BodyScript>();
    internal static Rigidbody2D[] SceneRigidbodies => Ensure().sceneRigidbodies ??= FindObjectsOfType<Rigidbody2D>();
    internal static AdvancedLogicRuntime Advanced
    {
        get
        {
            var manager = Ensure();
            return manager.advanced ??= new AdvancedLogicRuntime(new AdvancedLogicUnityWorld());
        }
    }

    internal static void CompleteLevelLoad(int scene)
    {
        loadedMapScene = scene;
        loadedMapEpoch = MultiplayerSession.CurrentSceneEpoch;
        if (instance != null) instance.advanced?.CompleteLevelLoad();
    }

    internal static bool IsLoadedMapEpoch(int epoch, int scene) => loadedMapScene == scene
        && (MultiplayerSession.IsHost || loadedMapEpoch == epoch) && MultiplayerSession.CurrentSceneEpoch == epoch;

    internal static bool HudCapturesInput => instance != null && instance.advancedHud?.CapturesInput == true;

    internal static bool PublishAddonEvent(GunsawMultiplayer.AddonLogicOperation operation, object?[] values) =>
        CanSimulate && instance != null && instance.advanced != null
        && IsLoadedMapEpoch(MultiplayerSession.CurrentSceneEpoch, UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle)
        && instance.advanced.QueueAddonEvent(operation, values);

    internal static void ReceivePlayerActionResult(ushort peer, AdvancedPlayerActionPacket packet)
    {
        if (instance != null && instance.advanced?.GameWorld is AdvancedLogicUnityWorld world)
            world.ReceivePlayerActionResult(peer, packet);
    }

    internal static void ObservePlayerLifecycle(ushort peer, BodyScript body, PlayerDamageSample[]? damage = null)
    {
        if (instance != null && CanSimulate && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.ObservePlayerLifecycle(runtime, peer, body, damage);
    }

    internal static void ObservePlayerInventory(ushort peer, BodyScript body)
    {
        if (instance != null && CanSimulate && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.ObserveInventory(runtime, peer, body);
    }

    internal static void PublishWeaponActivity(ushort peer, string operation, string weapon, Vector2? position = null)
    {
        if (instance != null && CanSimulate && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.PublishWeaponActivity(runtime, peer, operation, weapon, position);
    }

    internal static void PublishNpcActivity(string operation, BodyScript body)
    {
        if (instance != null && CanSimulate && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.PublishNpcActivity(runtime, operation, body);
    }

    internal static void PublishWeaponHit(ushort attacker, BodyScript victim, string weapon)
    {
        if (instance != null && CanSimulate && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.PublishWeaponHit(runtime, attacker, victim, weapon);
    }

    internal static void PublishOwnerWeaponActivity(AdvancedWeaponActivity activity, string weapon)
    {
        if (!AdvancedPlayerActionPacket.IsShortName(weapon)) return;
        if (CanSimulate)
            PublishWeaponActivity(MultiplayerSession.LocalPeerId, ReloadEffectPacket.Operation(activity), weapon);
        else if (MultiplayerSession.IsConnected)
        {
            try { MultiplayerSession.Send(new ReloadEffectPacket(weapon, activity), MultiplayerSession.HostPeerId); }
            catch (IOException) { }
        }
    }

    internal static void PublishPlayerKill(ushort killer, ushort victim, string weapon, PlayerDeathCause cause)
    {
        if (instance != null && MultiplayerSession.IsHost && MultiplayerSession.PvpEnabled && instance.advanced is AdvancedLogicRuntime runtime
            && runtime.GameWorld is AdvancedLogicUnityWorld world)
            world.PublishPlayerKill(runtime, killer, victim, weapon, cause);
    }

    internal static void ObserveLegacySignals() => Ensure().gameObject.tag = "Activateable";

    internal static AdvancedLogicHud RegisterHud()
    {
        var manager = Ensure();
        _ = Advanced;
        return manager.advancedHud ??= new AdvancedLogicHud();
    }

    internal static AdvancedLogicPresentation? Presentation => instance != null ? instance.presentation : null;

    internal static AdvancedLogicPresentation RegisterPresentation()
    {
        var manager = Ensure();
        _ = Advanced;
        return manager.presentation ??= new AdvancedLogicPresentation(manager.transform);
    }

    private void Activate(int id)
    {
        if (CanSimulate) advanced?.ObserveActivation(id);
    }

    internal static void ResetRuntime()
    {
        loadedMapEpoch = int.MinValue;
        loadedMapScene = int.MinValue;
        AdvancedLogicPlayerActions.ResetMap();
        if (instance != null)
        {
            instance.enabled = false;
            instance.nodes.Clear();
            instance.outputs.Clear();
            instance.snapshot.Clear();
            if (instance.advanced?.GameWorld is AdvancedLogicUnityWorld world) world.ClearPhysics();
            instance.advanced?.Clear();
            instance.presentation?.Dispose();
            instance.presentation = null;
            instance.advanced = null;
            instance.ClearActivationRoutes();
            Destroy(instance.gameObject);
        }
        instance = null;
    }

    internal static void Register(ILogicTickNode node)
    {
        if (node == null) return;
        var manager = Ensure();
        if (!manager.nodes.Contains(node)) manager.nodes.Add(node);
    }

    internal static void Unregister(ILogicTickNode node)
    {
        if (instance == null || node == null) 
            return;
        
        instance.nodes.Remove(node);
    }

    internal static void OutputHigh(int activationId)
    {
        if (activationId < 0 || !CanSimulate) 
            return;
        
        Ensure().outputs.Add(activationId);
    }

    private static LogicTickService Ensure()
    {
        if (instance != null) return instance;
        var gameObject = new GameObject("MP Logic Tick Manager");
        instance = gameObject.AddComponent<LogicTickService>();
        return instance;
    }

    private static bool localPlayTestPending;
    private static bool pauseAtPlayTestStart;
    private bool breakpointSearchOpen;
    private string breakpointSearch = "";
    private AdvancedLogicNode[] breakpointMatches = [];

    internal static void ResetLocalPlayTest() => localPlayTestPending = false;

    internal static void BeginLocalPlayTest(bool pause)
    {
        localPlayTestPending = !MultiplayerSession.IsActive;
        pauseAtPlayTestStart = pause;
    }

    internal static void AttachLocalPlayTest()
    {
        var pending = localPlayTestPending;
        ResetLocalPlayTest();
        if (pending && !MultiplayerSession.IsActive && instance != null)
            instance.advanced?.EnableDebugger(pauseAtPlayTestStart);
    }

    private void Update()
    {
        if (advanced == null) return;
        if (CanSimulate && Input.GetKeyDown(KeyCode.F9)
            && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
        {
            advanced.SetDiagnostics(!advanced.DiagnosticsEnabled);
            diagnosticText = "";
            if (diagnosticScroll != null) diagnosticScroll.verticalNormalizedPosition = 1;
            diagnosticRefresh = 0;
        }
        if (CanSimulate && advanced.DiagnosticsEnabled && Time.unscaledTime >= diagnosticRefresh)
        {
            diagnosticText = advanced.CaptureDiagnostics();
            diagnosticRefresh = Time.unscaledTime + 0.25f;
            if (breakpointSearchOpen && advanced.DebuggerEnabled)
            {
                var matches = advanced.SearchBreakpointNodes(breakpointSearch, 8).ToArray();
                if (!breakpointMatches.SequenceEqual(matches)) breakpointMatches = matches;
            }
        }
        advancedHud?.Update(advanced);
        if (advanced.GameWorld is AdvancedLogicUnityWorld world) presentation?.Update(world);
        if (advanced.CustomInputs.Count != 0 || advancedHud != null)
            (advancedInput ??= new AdvancedLogicInputControls()).Update(advanced, advancedHud);
        advancedHud?.UpdateView(advanced, transform);
        UpdateDiagnosticsView(advanced);
    }

    private void UpdateDiagnosticsView(AdvancedLogicRuntime runtime)
    {
        var show = CanSimulate && runtime.DiagnosticsEnabled && !HeadlessLobbyService.IsHeadlessMode;
        if (diagnosticCanvas != null) diagnosticCanvas.gameObject.SetActive(show);
        if (!show) return;
        OverlayUi.EnsureInput(transform);
        if (diagnosticCanvas == null) CreateDiagnosticsView(runtime);
        var width = Mathf.Min(700, Screen.width - 24);
        var height = Mathf.Min(560, Screen.height - 24);
        OverlayUi.Place(diagnosticPanel!, 12, 12, width, height);
        var debugger = !MultiplayerSession.IsActive && runtime.DebuggerEnabled;
        debuggerControls!.gameObject.SetActive(debugger);
        var top = 32f;
        if (debugger)
        {
            var paused = runtime.DebuggerPaused;
            pauseButton!.gameObject.SetActive(!paused);
            stepButton!.gameObject.SetActive(paused);
            continueButton!.gameObject.SetActive(paused);
            debuggerLocation!.text = !paused ? "" : string.IsNullOrEmpty(runtime.DebuggerLocation) ? "Logic paused" : runtime.DebuggerLocation;
            breakpointList!.gameObject.SetActive(breakpointSearchOpen);
            if (breakpointSearchOpen) UpdateBreakpointView(runtime);
            top = breakpointSearchOpen ? 118 + 23 * Mathf.Max(1, breakpointMatches.Length) : 90;
        }
        var viewHeight = Mathf.Max(30, height - top - 8);
        OverlayUi.Place((RectTransform)diagnosticScroll!.transform, 8, top, width - 16, viewHeight);
        if (diagnosticLabel!.text != diagnosticText || diagnosticLabel.rectTransform.rect.width != width - 24)
        {
            diagnosticLabel.text = diagnosticText;
            var textWidth = width - 24;
            var textHeight = diagnosticLabel.GetPreferredValues(diagnosticText, textWidth, 0).y + 8;
            OverlayUi.Place(diagnosticLabel.rectTransform, 4, 4, textWidth, textHeight);
        }
        diagnosticScroll.content.sizeDelta = new Vector2(0, Mathf.Max(viewHeight, diagnosticLabel.rectTransform.sizeDelta.y + 8));
    }

    private void CreateDiagnosticsView(AdvancedLogicRuntime runtime)
    {
        diagnosticCanvas = OverlayUi.Canvas(transform, "Advanced Logic Diagnostics", 150, true);
        diagnosticPanel = OverlayUi.Rect(diagnosticCanvas, "Diagnostics");
        OverlayUi.Fill(diagnosticPanel, new Color(0.10f, 0.10f, 0.13f, 0.94f), true);
        var title = OverlayUi.Rect(diagnosticPanel, "Title");
        OverlayUi.Place(title, 8, 4, 340, 24);
        OverlayUi.Text(title, "Advanced Logic - Ctrl+Shift+F9", 17, TMPro.TextAlignmentOptions.MidlineLeft);
        var scroll = OverlayUi.Rect(diagnosticPanel, "Log");
        diagnosticScroll = OverlayUi.Scroll(scroll);
        diagnosticLabel = OverlayUi.Text(OverlayUi.Rect(diagnosticScroll.content, "Log text"), "", 15, TMPro.TextAlignmentOptions.TopLeft);
        debuggerControls = OverlayUi.Rect(diagnosticPanel, "Debugger");
        pauseButton = AddButton("Pause logic", 8, 32, () => runtime.PauseDebugger());
        stepButton = AddButton("Step operation", 8, 32, () => runtime.ResumeDebugger(oneOperation: true));
        continueButton = AddButton("Continue", 132, 32, () => runtime.ResumeDebugger());
        AddButton("Breakpoints", 256, 32, () => { breakpointSearchOpen = !breakpointSearchOpen; diagnosticRefresh = 0; });
        var location = OverlayUi.Rect(debuggerControls, "Location");
        OverlayUi.Place(location, 8, 60, 575, 24);
        debuggerLocation = OverlayUi.Text(location, "", 14, TMPro.TextAlignmentOptions.MidlineLeft);
        debuggerLocation.enableWordWrapping = false;
        debuggerLocation.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        breakpointList = OverlayUi.Rect(debuggerControls, "Breakpoints");
        var field = TMPro.TMP_DefaultControls.CreateInputField(new TMPro.TMP_DefaultControls.Resources()).GetComponent<TMPro.TMP_InputField>();
        field.transform.SetParent(breakpointList, false);
        var search = (RectTransform)field.transform;
        search.anchorMin = search.anchorMax = search.pivot = new Vector2(0, 1);
        OverlayUi.Place(search, 8, 88, 330, 25);
        if (field.placeholder is TMPro.TMP_Text hint) hint.text = "Prop name or UID";
        field.characterLimit = 128;
        field.onValueChanged.AddListener(value => { breakpointSearch = value; diagnosticRefresh = 0; });
        foreach (var text in diagnosticCanvas.GetComponentsInChildren<TMPro.TMP_Text>(true))
            OverlayUi.UseGameFont(text);

        UnityEngine.UI.Button AddButton(string label, float x, float y, Action click)
        {
            var rect = OverlayUi.Rect(debuggerControls, label);
            OverlayUi.Place(rect, x, y, 120, 25);
            var button = OverlayUi.Button(rect, label, click);
            var text = button.GetComponentInChildren<TMPro.TMP_Text>();
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = 15f;
            return button;
        }
    }

    private void UpdateBreakpointView(AdvancedLogicRuntime runtime)
    {
        if (breakpointList!.childCount > 1 && ReferenceEquals(renderedBreakpoints, breakpointMatches)) return;
        renderedBreakpoints = breakpointMatches;
        for (var index = breakpointList.childCount - 1; index > 0; index--)
        {
            var child = breakpointList.GetChild(index);
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        if (breakpointMatches.Length == 0)
        {
            var empty = OverlayUi.Rect(breakpointList, "No matches");
            OverlayUi.Place(empty, 8, 116, 330, 22);
            OverlayUi.UseGameFont(OverlayUi.Text(empty, "No matching executable props", 14, TMPro.TextAlignmentOptions.MidlineLeft));
        }
        for (var index = 0; index < breakpointMatches.Length; index++)
        {
            var node = breakpointMatches[index];
            var row = OverlayUi.Rect(breakpointList, "Breakpoint");
            OverlayUi.Place(row, 8, 116 + 23 * index, 330, 21);
            string Caption() => $"{(runtime.IsBreakpoint(node) ? "[x]" : "[ ]")} {node.Source} [{node.Operation}]";
            TMPro.TMP_Text? text = null;
            var button = OverlayUi.Button(row, Caption(), () => { runtime.ToggleBreakpoint(node); text!.text = Caption(); }, 13);
            text = button.GetComponentInChildren<TMPro.TMP_Text>();
            OverlayUi.UseGameFont(text);
            text.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            text.enableWordWrapping = false;
            text.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        }
    }

    private void FixedUpdate()
    {
        sceneBodies = null;
        sceneRigidbodies = null;
        if (advanced?.DebuggerEnabled == true && MultiplayerSession.IsActive) advanced.DisableDebugger();
        if (!CanSimulate)
        {
            outputs.Clear();
            return;
        }

        snapshot.Clear();
        if (advanced != null && PlayerScript.player?.bodyScript is BodyScript local && local != null)
        {
            ObservePlayerLifecycle(MultiplayerSession.LocalPeerId, local);
            if (advanced.ObservesInventory) ObservePlayerInventory(MultiplayerSession.LocalPeerId, local);
        }
        snapshot.AddRange(nodes);
        foreach (var node in snapshot)
        {
            var behaviour = node as MonoBehaviour;
            
            if (node == null || behaviour == null || !behaviour.isActiveAndEnabled)
                continue;
            
            node.LogicEvaluate();
        }

        if (outputs.Count == 0)
        {
            advanced?.Tick(outputs, Time.fixedDeltaTime);
            return;
        }
        RouteActivation();
        if (advanced == null)
            outputs.Clear();
        else advanced.Tick(outputs, Time.fixedDeltaTime);
    }

    private void RouteActivation()
    {
        var targets = GameObject.FindGameObjectsWithTag("Activateable");
        BuildActivationRoutes(targets);
        foreach (var id in outputs)
        {
            receivers.TryGetValue(id, out var routed);
            var receiverIndex = 0;
            var fallbackIndex = 0;
            object? boxedId = null;
            while (receiverIndex < (routed?.Count ?? 0) || fallbackIndex < fallbackTargets.Count)
            {
                if (receiverIndex < (routed?.Count ?? 0) &&
                    (fallbackIndex >= fallbackTargets.Count || routed[receiverIndex].TargetIndex < fallbackTargets[fallbackIndex]))
                {
                    var receiver = routed[receiverIndex++];
                    var target = targets[receiver.TargetIndex];
                    if (target == null) continue;
                    if (ReferenceEquals(receiver.Node, null))
                    {
                        if (boxedId == null) boxedId = id;
                        target.SendMessage("Activate", boxedId, SendMessageOptions.DontRequireReceiver);
                    }
                    else if (receiver.Node != null && target.activeInHierarchy)
                        receiver.Node.ReceiveActivation(id);
                }
                else
                {
                    var target = targets[fallbackTargets[fallbackIndex++]];
                    if (target != null)
                    {
                        if (boxedId == null) boxedId = id;
                        target.SendMessage("Activate", boxedId, SendMessageOptions.DontRequireReceiver);
                    }
                }
            }
        }
    }

    internal void AddActivationReceiver(int id, LogicRuntimeBase node, int targetIndex)
    {
        if (id < 0) return;
        if (routeAsMessage) node = null;
        if (!receivers.TryGetValue(id, out var list))
        {
            list = receiverLists.Count > 0 ? receiverLists.Pop() : new List<ActivationReceiver>();
            receivers.Add(id, list);
        }
        if (list.Count > 0 && list[list.Count - 1].TargetIndex == targetIndex &&
            ReferenceEquals(list[list.Count - 1].Node, node)) return;
        list.Add(new ActivationReceiver(node, targetIndex));
    }

    private void BuildActivationRoutes(GameObject[] targets)
    {
        ClearActivationRoutes();
        for (var index = 0; index < targets.Length; index++)
        {
            var target = targets[index];
            if (target == null) continue;
            target.GetComponents(components);
            var knownOnly = true;
            routeAsMessage = false;
            foreach (var component in components)
            {
                if (component is IActivationIdReceiver)
                {
                    routeAsMessage = true;
                    continue;
                }

                if (component is MonoBehaviour && !(component is LogicRuntimeBase) && !(component is ButtonScript) && !(component is Snowifier))
                {
                    knownOnly = false;
                    break;
                }
            }
            if (!knownOnly)
            {
                fallbackTargets.Add(index);
                continue;
            }
            foreach (var component in components)
            {
                if (component is LogicRuntimeBase node) node.AddActivationRoutes(this, index);
                else if (component is IActivationIdReceiver receiver)
                    AddActivationReceiver(receiver.ActivationId, null, index);
            }
        }
        routeAsMessage = false;
        components.Clear();
    }

    private void ClearActivationRoutes()
    {
        foreach (var list in receivers.Values)
        {
            list.Clear();
            receiverLists.Push(list);
        }
        receivers.Clear();
        fallbackTargets.Clear();
        components.Clear();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (advanced?.GameWorld is AdvancedLogicUnityWorld world) world.ClearPhysics();
        advanced?.Clear();
        presentation?.Dispose();
        presentation = null;
        advanced = null;
        nodes.Clear();
        outputs.Clear();
        snapshot.Clear();
        ClearActivationRoutes();
        receiverLists.Clear();
    }
}

internal abstract class LogicRuntimeBase : MonoBehaviour, ILogicTickNode
{
    protected virtual void Awake()
    {
        LogicTickService.Register(this);
    }

    protected virtual void OnDestroy()
    {
        LogicTickService.Unregister(this);
    }

    public abstract void LogicEvaluate();

    internal virtual void AddActivationRoutes(LogicTickService service, int targetIndex) { }

    internal virtual void ReceiveActivation(int id) { }
}