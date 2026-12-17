using System.Diagnostics;
using GunsawMultiplayer;

internal sealed partial class AdvancedLogicRuntime
{
    private const int MaxNodes = 16384;
    private const int MaxContexts = 256;
    private const int MaxFrames = 256;
    private const int MaxOperations = 10000;
    private const int MaxValueDepth = 32;
    private const int MaxReads = 128;
    private const int MaxCallDepth = 32;
    private const int MaxScopedVariables = 256;
    private const int MaxInvocationEntries = 512;
    private const int MaxContextCharacters = 128 * 1024;
    private const int MaxEventListeners = 64;
    private const int MaxRunningTimers = 256;
    private const int MaxGameEvents = 4096;
    private const int MaxScopedTargets = 512;
    private const int MaxTargetVariableInstances = 8192;
    private const int MaxTargetVariableCharacters = 4 * 1024 * 1024;
    private const int MaxMapRoundVariableCharacters = 4 * 1024 * 1024;
    private const int MaxGameQueriesPerTick = 16;
    private const int MaxTeleportsPerTick = 16;
    private const int MaxPlayerActionsPerTick = 16;
    private const int MaxPhysicsActionsPerTick = 32;
    private const int MaxEntityActionsPerTick = 8;
    private const int MaxAddonInvocationsPerTick = 32;
    private readonly IAdvancedLogicWorld? world;
    private readonly HashSet<AdvancedLogicNode> registered = new();
    private readonly List<AdvancedLogicNode> nodes = new();
    private readonly SortedList<long, AdvancedLogicNode> signals = new();
    private readonly HashSet<AdvancedLogicNode> invalid = new();
    private readonly Dictionary<int, List<AdvancedLogicNode>> execution = new();
    private readonly Dictionary<int, (AdvancedLogicNode Node, int Parameter)> values = new();
    private readonly Dictionary<int, AdvancedLogicNode> functions = new();
    private readonly Dictionary<int, List<AdvancedLogicNode>> listeners = new();
    private readonly Dictionary<(AdvancedLogicScope Scope, string Name), VariableState> variables = new();
    private readonly SortedDictionary<long, VariableState> roundVariables = new();
    private readonly AdvancedLogicCollectionBudget collectionBudget = new();
    private readonly Queue<Context> contexts = new();
    private readonly Dictionary<long, Context> active = new();
    private readonly HashSet<int> emitted = new();
    private readonly HashSet<int> observed = new();
    private readonly HashSet<AdvancedLogicNode> heldSignals = new();
    private readonly Dictionary<AdvancedLogicNode, bool> previousSignals = new();
    private readonly Dictionary<AdvancedLogicNode, TimerState> timerStates = new();
    private readonly List<AdvancedLogicNode> runningTimers = new();
    private readonly Dictionary<int, int> detectorCounts = new();
    private readonly Dictionary<(string Event, int Id), List<AdvancedLogicNode>> gameListeners = new();
    internal bool HasPlayerEvents { get; private set; }
    internal bool ObservesPlayerChanges { get; private set; }
    internal bool ObservesInventory { get; private set; }
    private bool hasVariableEvents;
    private readonly Dictionary<(string Event, int Id), AdvancedLogicNode> customInputs = new();
    internal const int MaxCustomInputs = 16;
    private readonly Queue<((string Event, int Id) Key, AdvancedLogicValue[] Arguments)> gameEvents = new();
    private AdvancedLogicNode[]? deferredEventListeners;
    private int nextDeferredEventListener;
    private readonly Dictionary<AdvancedLogicValue, Dictionary<AdvancedLogicNode, VariableState>> targetVariables = new();
    private readonly List<AdvancedLogicValue> expiredTargets = new();
    private int targetVariableInstances;
    private int targetVariableCharacters;
    private int mapRoundVariableCharacters;
    private long targetPruneTick = -1;
    private bool loaded;
    private bool dirty;
    private long tick;
    private long nextExecution;
    private double gameTime;
    private int logs;
    private int operations;
    private int reads;
    private int gameQueries;
    private int teleports;
    private int playerActions;
    private int physicsActions;
    private int entityActions;
    private int hudActions;
    private int presentationActions;
    private int gameActions;
    private int addonInvocations;
    private int interactionChecks;
    private readonly Dictionary<int, AdvancedLogicNode> entityTemplates = new();
    private int roundNumber;
    private bool roundActive;
    private bool roundHasResult;
    private AdvancedLogicValue roundWinner;
    private AdvancedLogicValue[]? roundWinningPlayers;
    private double roundDeadline;
    private float deltaTime;

    internal AdvancedLogicRuntime(IAdvancedLogicWorld? world = null) => this.world = world;
    private IAdvancedLogicWorld World => world ?? throw new InvalidOperationException("The game world is unavailable.");
    internal IAdvancedLogicWorld? GameWorld => world;
    internal IReadOnlyDictionary<(string Event, int Id), AdvancedLogicNode> CustomInputs
    {
        get { Link(); return customInputs; }
    }

    private sealed class Context
    {
        internal readonly string Source;
        internal readonly AdvancedLogicNode EventNode;
        internal readonly AdvancedLogicValue[] EventArguments;
        internal readonly AdvancedLogicValue TimerValue;
        internal readonly long Id;
        internal readonly Stack<Frame> Pending = new();
        internal readonly Invocation Root = new();
        internal Dictionary<AdvancedLogicNode, VariableState>? EventVariables;
        internal CallState? Call;
        internal Invocation Current => Call?.Values ?? Root;
        internal long Resume;
        internal bool Cancelled;
        internal int Entries;
        internal int Characters;
        internal int WaitingForEvent = -1;
        internal bool ReceivedEvent;

        internal Context(AdvancedLogicNode source, long id, AdvancedLogicValue[]? arguments, AdvancedLogicValue timerValue)
        {
            Source = string.IsNullOrEmpty(source.DisplayName) ? source.Source : $"{source.Source} ({source.DisplayName})";
            EventNode = source;
            EventArguments = arguments ?? [];
            foreach (var argument in EventArguments) Characters += StringCharacters(argument);
            TimerValue = timerValue;
            Id = id;
        }

        internal Context(Context source) : this(source.EventNode, source.Id, source.EventArguments, source.TimerValue)
        {
            Root = source.Root;
            Call = source.Call;
            EventVariables = source.EventVariables;
            Entries = source.Entries;
            Characters = source.Characters;
        }
    }

    private sealed class Invocation
    {
        internal readonly Dictionary<AdvancedLogicNode, AdvancedLogicValue> Results = new();
        internal Dictionary<AdvancedLogicNode, VariableState>? Locals;
        internal Dictionary<AdvancedLogicNode, LoopState>? Iterators;
        internal Dictionary<AdvancedLogicNode, (int Seed, Random Generator)>? RandomGenerators;
        internal int Characters;
    }

    private sealed class CallState
    {
        internal readonly AdvancedLogicNode Caller;
        internal readonly AdvancedLogicNode Function;
        internal readonly AdvancedLogicValue[] Arguments;
        internal readonly CallState? Parent;
        internal readonly Invocation Values = new();
        internal readonly int Depth;
        internal readonly int ArgumentCharacters;
        internal int Entries => Values.Results.Count + (Values.Locals?.Count ?? 0) + (Values.RandomGenerators?.Count ?? 0);

        internal CallState(AdvancedLogicNode caller, AdvancedLogicNode function, AdvancedLogicValue[] arguments,
            CallState? parent, int argumentCharacters)
        {
            Caller = caller;
            Function = function;
            Arguments = arguments;
            Parent = parent;
            ArgumentCharacters = argumentCharacters;
            Depth = (parent?.Depth ?? 0) + 1;
        }
    }

    private readonly struct Frame
    {
        internal readonly List<AdvancedLogicNode>? Receivers;
        internal readonly int[]? Sequence;
        internal readonly int Index;
        internal readonly int Route;
        internal readonly AdvancedLogicNode? Wait;
        internal readonly long Deadline;
        internal readonly LoopState? Loop;
        internal readonly CallState? Call;
        internal readonly AdvancedPlayerActionTicket? PlayerAction;

        internal Frame(List<AdvancedLogicNode> receivers, int route, int index = 0) : this()
        {
            Receivers = receivers;
            Sequence = null;
            Index = index;
            Route = route;
        }

        internal Frame(int[] sequence, int index = 0) : this()
        {
            Receivers = null;
            Sequence = sequence;
            Index = index;
        }

        internal Frame(AdvancedLogicNode wait, long deadline) : this()
        {
            Wait = wait;
            Deadline = deadline;
        }

        internal Frame(LoopState loop) : this() => Loop = loop;
        internal Frame(CallState call) : this() => Call = call;
        internal Frame(AdvancedLogicNode node, AdvancedPlayerActionTicket action) : this()
        {
            Wait = node;
            PlayerAction = action;
        }
    }

    private sealed class TimerState
    {
        internal bool Running;
        internal long Deadline;
        internal long StoppedWith;
        internal decimal SecondsPerTick;

        internal double Remaining(long tick) =>
            (double)((Running ? Math.Max(0, Deadline - tick) : StoppedWith) * SecondsPerTick);
    }

    private sealed class LoopState
    {
        internal readonly AdvancedLogicNode Node;
        internal readonly int End;
        internal readonly int Step;
        internal readonly AdvancedLogicValue? Previous;
        internal readonly KeyValuePair<AdvancedLogicValue, AdvancedLogicValue>[]? Snapshot;
        internal readonly LoopState? PreviousIterator;
        internal long Index;

        internal LoopState(AdvancedLogicNode node, int start, int end, int step, AdvancedLogicValue? previous)
        {
            Node = node;
            Index = start;
            End = end;
            Step = step;
            Previous = previous;
        }

        internal LoopState(AdvancedLogicNode node, KeyValuePair<AdvancedLogicValue, AdvancedLogicValue>[] snapshot, LoopState? previous)
            : this(node, 0, snapshot.Length, 1, null)
        {
            Snapshot = snapshot;
            PreviousIterator = previous;
        }
    }

    private sealed class VariableState
    {
        internal readonly AdvancedLogicNode Definition;
        internal AdvancedLogicValue Value;
        internal readonly AdvancedLogicValue Owner;

        internal VariableState(AdvancedLogicNode node, AdvancedLogicValue owner = default)
        {
            Definition = node;
            Value = node.Initial;
            Owner = owner;
        }
    }

    internal void Register(AdvancedLogicNode node)
    {
        if (nodes.Count >= MaxNodes) throw new InvalidOperationException("Advanced Logic node limit reached.");
        if (!registered.Add(node)) return;
        nodes.Add(node);
        IndexLinkNode(node);
        dirty = true;
    }

    internal void Unregister(AdvancedLogicNode node)
    {
        if (!registered.Remove(node)) return;
        nodes.Remove(node);
        RemoveLinkNode(node);
        previousSignals.Remove(node);
        heldSignals.Remove(node);
        timerStates.Remove(node);
        runningTimers.Remove(node);
        if (node.Variable != null && node.Scope is AdvancedLogicScope.Player or AdvancedLogicScope.Entity)
            RemoveTargetVariableDefinition(node);
        dirty = true;
    }

    internal void CompleteLevelLoad()
    {
        if (loaded) return;
        Link();
        loaded = true;
        foreach (var node in nodes)
        {
            if (node.Kind == AdvancedLogicKind.MapLoaded && !invalid.Contains(node))
                Start(node);
        }
    }

    internal void Clear()
    {
        diagnostics?.Clear();
        debugger = null;
        ClearLinkIndex();
        registered.Clear();
        nodes.Clear();
        signals.Clear();
        invalid.Clear();
        execution.Clear();
        values.Clear();
        functions.Clear();
        listeners.Clear();
        variables.Clear();
        roundVariables.Clear();
        roundNumber = 0;
        roundActive = false;
        ClearRoundWinner();
        roundDeadline = 0;
        collectionBudget.Clear();
        contexts.Clear();
        active.Clear();
        emitted.Clear();
        observed.Clear();
        heldSignals.Clear();
        previousSignals.Clear();
        timerStates.Clear();
        runningTimers.Clear();
        detectorCounts.Clear();
        gameListeners.Clear();
        HasPlayerEvents = false;
        ObservesPlayerChanges = false;
        ObservesInventory = false;
        hasVariableEvents = false;
        beforeListeners.Clear();
        invalidBeforeRoutes.Clear();
        customInputs.Clear();
        gameEvents.Clear();
        deferredEventListeners = null;
        nextDeferredEventListener = 0;
        entityTemplates.Clear();
        targetVariables.Clear();
        expiredTargets.Clear();
        targetVariableInstances = 0;
        targetVariableCharacters = 0;
        mapRoundVariableCharacters = 0;
        targetPruneTick = -1;
        loaded = false;
        dirty = false;
        tick = 0;
        nextExecution = 0;
        gameTime = 0;
        logs = 0;
    }

    private void Link()
    {
        if (!dirty) return;
        dirty = false;
        var affected = CollectRelinkNodes(out var oldVariables);
        var parameterNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in affected)
        {
            if (node.Kind == AdvancedLogicKind.EntityTemplate && node.TemplateId >= 0)
            {
                if (entityTemplates.TryGetValue(node.TemplateId, out var template))
                {
                    if (invalid.Add(template)) Report(template, $"Conflicting entity template ID {node.TemplateId}.");
                    Invalidate(node, $"Conflicting entity template ID {node.TemplateId}.");
                }
                else entityTemplates.Add(node.TemplateId, node);
            }
            AddValueSource(node, node.Result, -1);
            AddValueSource(node, node.IndexResult, -2);
            AddValueSource(node, node.KeyResult, -3);
            if (node.Kind == AdvancedLogicKind.Function && node.FunctionId >= 0)
            {
                if (functions.TryGetValue(node.FunctionId, out var previous))
                {
                    if (invalid.Add(previous)) Report(previous, $"Conflicting Function ID {node.FunctionId}.");
                    Invalidate(node, $"Conflicting Function ID {node.FunctionId}.");
                }
                else functions.Add(node.FunctionId, node);

            }
            for (var index = 0; index < node.Parameters.Length; index++)
            {
                var parameter = node.Parameters[index];
                if (node.Kind != AdvancedLogicKind.Raycast) parameterNames.Add(parameter.Name);
                AddValueSource(node, parameter.Result, index);
            }
            if (node.Variable != null)
            {
                var key = (node.Scope, node.Variable);
                if (variables.TryGetValue(key, out var previous))
                {
                    if (invalid.Add(previous.Definition)) Report(previous.Definition, $"Duplicate variable {node.Variable}.");
                    Invalidate(node, $"Duplicate variable {node.Variable}.");
                }
                else
                {
                    if (!oldVariables.TryGetValue(key, out var state) || state.Definition != node) state = new VariableState(node);
                    variables.Add(key, state);
                    if (node.Scope == AdvancedLogicScope.Round) roundVariables.Add(linkNodes[node].Order, state);
                }
            }
        }
        foreach (var entry in oldVariables)
            if (entry.Key.Scope is AdvancedLogicScope.Map or AdvancedLogicScope.Round
                && (!variables.TryGetValue(entry.Key, out var current) || !ReferenceEquals(current, entry.Value)))
                mapRoundVariableCharacters -= AdditionalVariableCharacters(entry.Value, entry.Value.Value);

        foreach (var node in affected)
        {
            if (invalid.Contains(node))
            {
                if (node.Input >= 0) invalidBeforeRoutes.Add(node.Input);
                continue;
            }
            for (var index = 0; index < node.Arguments.Length + (node.Target.HasValue ? 1 : 0); index++)
            {
                var target = index == node.Arguments.Length;
                var argument = target ? node.Target!.Value : node.Arguments[index];
                AdvancedLogicType? actual;
                if (argument.Reference is int id)
                {
                    if (!values.TryGetValue(id, out var source))
                    {
                        ReportInvalidArgument(node, $"Missing Value ID {id}.");
                        break;
                    }
                    actual = source.Node.OutputType(source.Parameter);
                }
                else if (argument.Variable is string name)
                {
                    if (parameterNames.Contains(name)) actual = null;
                    else if (FindVariable(name) is VariableState variable) actual = variable.Definition.Type;
                    else
                    {
                        ReportInvalidArgument(node, $"Missing variable {name}.");
                        break;
                    }
                }
                else actual = argument.Literal.Type;

                var expectedType = target ? node.Scope == AdvancedLogicScope.Player ? AdvancedLogicType.PlayerRef : AdvancedLogicType.EntityRef
                    : node.ExpectedArgumentType(index);
                if (!AdvancedLogicNode.MatchesInputType(expectedType, actual))
                {
                    ReportInvalidArgument(node, $"Input {index + 1} expects {expectedType}, got {actual}.");
                    break;
                }
            }
            if (invalid.Contains(node))
            {
                if (node.Input >= 0) invalidBeforeRoutes.Add(node.Input);
                continue;
            }
            if (node.Kind == AdvancedLogicKind.OnSignal && node.Alternate >= 0) signals.Add(linkNodes[node].Order, node);
            if (node.Kind == AdvancedLogicKind.PlayerEvent)
            {
                observedPlayerEvents.Add(node);
                if (node.Operation is "ITEMADDED" or "ITEMREMOVED") observedInventoryEvents.Add(node);
                if (node.Operation is "DAMAGED" or "HEALED" or "UNCONSCIOUS" or "RECOVERED" or "SPECIESCHANGED"
                    or "TEAMCHANGED" or "VEHICLEENTERED" or "VEHICLEEXITED" or "WEAPONCHANGED" or "CARRIED" or "DROPPED" or "GRABBED" or "RELEASED")
                    observedPlayerChanges.Add(node);
            }
            if (node.Kind == AdvancedLogicKind.BeforeEvent)
            {
                if (!beforeListeners.TryGetValue(node.Operation, out var handlers))
                    beforeListeners.Add(node.Operation, handlers = new List<AdvancedLogicNode>());
                if (handlers.Count >= MaxEventListeners) Invalidate(node, "Synchronous event listener limit reached.");
                else handlers.Add(node);
            }
            if (node.Kind == AdvancedLogicKind.VariableEvent)
            {
                if (!variables.TryGetValue((node.Scope, node.VariableEventName!), out var watched)
                    || invalid.Contains(watched.Definition) || watched.Definition.Type != node.Type)
                    Invalidate(node, "The watched variable is missing or has a different type.");
                else observedVariableEvents.Add(node);
            }
            if (!invalid.Contains(node) && GameLinkKey(node) is { } key)
            {
                if (node.Kind == AdvancedLogicKind.CustomInput)
                {
                    if (customInputs.ContainsKey(key) || customInputs.Count >= MaxCustomInputs)
                    {
                        Invalidate(node, "Duplicate Custom Input Action ID and mode, or too many bindings.");
                        continue;
                    }
                    customInputs.Add(key, node);
                }
                AddGameListener(key, node);
            }
            if (node.Kind == AdvancedLogicKind.CustomEvent && node.EventId >= 0)
            {
                if (!listeners.TryGetValue(node.EventId, out var subscriptions))
                    listeners.Add(node.EventId, subscriptions = new List<AdvancedLogicNode>());
                if (subscriptions.Count >= MaxEventListeners)
                    Invalidate(node, $"Custom event {node.EventId} listener limit reached.");
                else subscriptions.Add(node);
            }
            AddExecutionRoute(node, node.Input);
            AddExecutionRoute(node, node.StopInput);
            AddExecutionRoute(node, node.ResetInput);
        }
        foreach (var node in affected)
            if (invalid.Contains(node)) heldSignals.Remove(node);
        HasPlayerEvents = observedPlayerEvents.Count != 0;
        ObservesInventory = observedInventoryEvents.Count != 0;
        ObservesPlayerChanges = observedPlayerChanges.Count != 0;
        hasVariableEvents = observedVariableEvents.Count != 0;
    }

    private void AddGameListener((string Event, int Id) key, AdvancedLogicNode node)
    {
        if (!gameListeners.TryGetValue(key, out var subscriptions))
            gameListeners.Add(key, subscriptions = new List<AdvancedLogicNode>());
        if (subscriptions.Count >= MaxEventListeners) Invalidate(node, "Game event listener limit reached.");
        else subscriptions.Add(node);
    }

    private static (string Event, int Id) VariableEventKey(AdvancedLogicScope scope, string name) =>
        (name, -100 - (int)scope);

    private static (string Event, int Id) EntityEventKey(string operation) => ("entity:" + operation, -1);

    internal bool HasCollisionEvent(string operation) => gameListeners.ContainsKey((operation, -2));

    internal bool HasNpcEvent(string operation) => gameListeners.ContainsKey((operation, -3));

    internal void QueueNpcEvent(string operation, AdvancedLogicValue npc, AdvancedLogicValue position)
    {
        if (loaded && gameEvents.Count < MaxGameEvents && HasNpcEvent(operation))
            gameEvents.Enqueue(((operation, -3), [npc, position.Type == AdvancedLogicType.Vector2 ? position
                : new AdvancedLogicValue(UnityEngine.Vector2.zero)]));
    }

    internal void QueueCollisionEvent(string operation, AdvancedLogicValue entity, AdvancedLogicValue other)
    {
        if (gameEvents.Count < MaxGameEvents)
            gameEvents.Enqueue(((operation, -2), [entity, other]));
    }

    private void StoreVariable(VariableState state, AdvancedLogicValue value, Context? context = null)
    {
        var old = state.Value;
        if (state.Owner.Type != AdvancedLogicType.Null)
        {
            var change = StringCharacters(value) - StringCharacters(old);
            EnsureTargetVariableCapacity(0, change);
            targetVariableCharacters += change;
        }
        else if (context != null && state.Definition.Scope is AdvancedLogicScope.Event or AdvancedLogicScope.Local)
        {
            var change = StringCharacters(value) - StringCharacters(old);
            EnsureContextCharacters(context.Characters + change);
            context.Characters += change;
            if (state.Definition.Scope == AdvancedLogicScope.Local) context.Current.Characters += change;
        }
        else if (state.Definition.Scope is AdvancedLogicScope.Map or AdvancedLogicScope.Round)
        {
            var change = AdditionalVariableCharacters(state, value) - AdditionalVariableCharacters(state, old);
            if (mapRoundVariableCharacters + change > MaxMapRoundVariableCharacters)
                throw new InvalidOperationException("Map and round variable string storage limit reached.");
            mapRoundVariableCharacters += change;
        }
        state.Value = value;
        if (!hasVariableEvents || old.Equals(value) || gameEvents.Count >= MaxGameEvents) return;
        var name = state.Definition.Variable!;
        var key = VariableEventKey(state.Definition.Scope, name);
        if (!gameListeners.ContainsKey(key)) return;
        var label = new AdvancedLogicValue(name);
        gameEvents.Enqueue((key, state.Definition.Scope is AdvancedLogicScope.Player or AdvancedLogicScope.Entity
            ? [label, old, value, state.Owner] : [label, old, value]));
    }

    private void QueueEntityEvent(string operation, AdvancedLogicValue target, double? amount = null)
    {
        var key = EntityEventKey(operation);
        if (gameEvents.Count < MaxGameEvents && gameListeners.ContainsKey(key))
            gameEvents.Enqueue((key, amount.HasValue ? [target, new AdvancedLogicValue(amount.Value)] : [target]));
    }

    private void AddExecutionRoute(AdvancedLogicNode node, int id)
    {
        if (id < 0) return;
        if (!execution.TryGetValue(id, out var receivers))
            execution.Add(id, receivers = new List<AdvancedLogicNode>());
        receivers.Add(node);
    }

    private void ReportInvalidArgument(AdvancedLogicNode node, string message)
    {
        if (node.Kind == AdvancedLogicKind.CallFunction) Report(node, message);
        else Invalidate(node, message);
    }

    private void AddValueSource(AdvancedLogicNode node, int id, int parameter)
    {
        if (id < 0) return;
        if (values.TryGetValue(id, out var previous))
        {
            if (invalid.Add(previous.Node)) Report(previous.Node, $"Conflicting Value ID {id}.");
            Invalidate(node, $"Conflicting Value ID {id}.");
        }
        else values.Add(id, (node, parameter));
    }

    internal void Tick(HashSet<int> legacy, float fixedDeltaTime)
    {
        var debug = debugger;
        if (debug?.Paused == true)
        {
            DeferDebugSignals(debug, legacy);
            legacy.Clear();
            return;
        }
        var diagnosticStart = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
        var resumingTick = debug?.OpenTick == true;
        if (debug != null) debug.OpenTick = false;
        try
        {
            if (resumingTick) DeferDebugSignals(debug!, legacy);
            else BeginTick(legacy, fixedDeltaTime, debug);
            RunTickContexts(debug);
            if (world is AdvancedLogicUnityWorld && debug?.Paused != true) AdvancedLogicNpcLook.Refresh();
        }
        finally
        {
            legacy.Clear();
            if (debug?.OpenTick != true)
            {
                observed.Clear();
                legacy.UnionWith(emitted);
                foreach (var node in heldSignals) legacy.Add(node.Alternate);
                emitted.Clear();
                if (debug?.Enabled == false && debug.DeferredSignals.Count == 0) debugger = null;
            }
            if (diagnostics != null) diagnostics.TickDuration = diagnosticStart == 0 ? 0 : Stopwatch.GetTimestamp() - diagnosticStart;
        }
    }

    private void BeginTick(HashSet<int> legacy, float fixedDeltaTime, LocalDebugger? debug)
    {
        tick++;
        logs = 0;
        operations = 0;
        gameQueries = 0;
        teleports = 0;
        playerActions = 0;
        physicsActions = 0;
        entityActions = 0;
        hudActions = 0;
        presentationActions = 0;
        gameActions = 0;
        addonInvocations = 0;
        interactionChecks = 0;
        beforeOperations = 0;
        deltaTime = fixedDeltaTime;
        gameTime += fixedDeltaTime;
        if (!loaded) CompleteLevelLoad();
        Link();
        if (tick == 1)
            foreach (var node in nodes)
                if (node.Kind == AdvancedLogicKind.MapStarted && !invalid.Contains(node)) Start(node);
        if (world != null && tick % 50 == 0) PruneGameState();
        if (debug != null)
        {
            observed.UnionWith(debug.DeferredSignals);
            debug.DeferredSignals.Clear();
        }
        observed.UnionWith(legacy);
        var linkedSignals = signals.Values;
        for (var index = 0; index < linkedSignals.Count; index++)
        {
            var node = linkedSignals[index];
            var active = observed.Contains(node.Alternate);
            previousSignals.TryGetValue(node, out var previous);
            previousSignals[node] = active;
            var fire = node.Operation switch
            {
                "EVERYHIGHTICK" => active,
                "RISINGEDGE" => active && !previous,
                "FALLINGEDGE" => !active && previous,
                _ => active != previous
            };
            if (fire) Start(node);
        }
        AdvanceTimers();
        if (roundActive && roundDeadline > 0 && gameTime + 0.00001 >= roundDeadline && gameEvents.Count < MaxGameEvents)
            ChangeRound("END");
        DeliverGameEvents();
    }

    private void RunTickContexts(LocalDebugger? debug)
    {
        var begin = Stopwatch.GetTimestamp();
        var waiting = 0;
        var first = true;
        while ((debug?.Suspended != null || contexts.Count > waiting) && operations < MaxOperations
            && (first || Stopwatch.GetTimestamp() - begin < Stopwatch.Frequency / 1000))
        {
            var suspended = debug?.Suspended;
            if (suspended != null) debug!.Suspended = null;
            var context = suspended ?? contexts.Dequeue();
            if (context.Cancelled)
            {
                active.Remove(context.Id);
                waiting = 0;
                continue;
            }
            if (context.Resume > tick)
            {
                contexts.Enqueue(context);
                waiting++;
                continue;
            }
            waiting = 0;
            var node = debug?.Enabled == true ? NextDebugOperation(context) : null;
            if (node != null && suspended == null && !debug!.SingleStep && (debug.StopBeforeNext || debug.Breakpoints.Contains(node)))
            {
                BreakAt(debug, context, node, before: true);
                return;
            }
            first = false;
            if (Step(context) && !context.Cancelled && context.Pending.Count != 0)
                contexts.Enqueue(context);
            else active.Remove(context.Id);
            if (node != null && debug!.SingleStep)
            {
                BreakAt(debug, context, node, before: false);
                return;
            }
        }
    }

    internal bool RegisterDetector(int id)
    {
        if (detectorCounts.ContainsKey(id)) return false;
        detectorCounts.Add(id, 0);
        return true;
    }

    internal void UpdateDetector(int id, int count) => detectorCounts[id] = count;

    internal void UnregisterDetector(int id) => detectorCounts.Remove(id);

    internal void QueueDetectorEvent(int id, bool entered, AdvancedLogicValue player, AdvancedLogicValue entity, int count)
    {
        var key = (entered ? "ENTER" : "LEAVE", id);
        if (gameEvents.Count < MaxGameEvents && gameListeners.ContainsKey(key))
            gameEvents.Enqueue((key,
            [
                player.ConvertTo(AdvancedLogicType.PlayerRef), entity.ConvertTo(AdvancedLogicType.EntityRef),
                new AdvancedLogicValue(count), new AdvancedLogicValue(count > 0)
            ]));
    }

    internal bool HasPlayerEvent(string name) => gameListeners.ContainsKey((name, -1));

    internal void QueueCustomInput(string mode, int action, int input, AdvancedLogicValue player)
    {
        var key = (mode, action);
        if (gameEvents.Count < MaxGameEvents && customInputs.ContainsKey(key))
            gameEvents.Enqueue((key, [player.ConvertTo(AdvancedLogicType.PlayerRef), new AdvancedLogicValue(action),
                new AdvancedLogicValue((double)input)]));
    }

    internal void QueueHudClick(int element, AdvancedLogicValue player)
    {
        var key = ("CLICK", element);
        if (gameEvents.Count < MaxGameEvents && gameListeners.ContainsKey(key))
            gameEvents.Enqueue((key, [player.ConvertTo(AdvancedLogicType.PlayerRef), new AdvancedLogicValue(element)]));
    }

    internal bool QueueAddonEvent(AddonLogicOperation operation, object?[] values)
    {
        if (!loaded || gameEvents.Count >= MaxGameEvents) return false;
        Link();
        var key = (operation.Id, int.MinValue);
        if (!gameListeners.ContainsKey(key)) return false;
        if (values == null || values.Length != operation.Arguments.Length)
            throw new ArgumentException("The addon event payload does not match the registered argument count.", nameof(values));
        var arguments = new AdvancedLogicValue[values.Length];
        for (var index = 0; index < arguments.Length; index++)
            arguments[index] = AddonLogicRegistry.RequireType(AddonLogicRegistry.Scalar(values[index]), operation.Arguments[index]);
        gameEvents.Enqueue((key, arguments));
        return true;
    }

    internal void QueuePlayerEvent(string name, AdvancedLogicValue player, AdvancedLogicValue entity, AdvancedLogicValue position,
        AdvancedLogicValue victim = default, double amount = 0, string previous = "", string current = "",
        AdvancedLogicValue attacker = default, string weapon = "", string bodyPart = "", string attackerName = "")
    {
        var key = (name, -1);
        if (gameEvents.Count >= MaxGameEvents || !gameListeners.ContainsKey(key)) return;
        var target = player.ConvertTo(AdvancedLogicType.PlayerRef);
        var body = entity.ConvertTo(AdvancedLogicType.EntityRef);
        var other = victim.ConvertTo(AdvancedLogicType.PlayerRef);
        AdvancedLogicValue[] payload = name switch
        {
            "KILLED" => [target, body, position, other, target, new AdvancedLogicValue(previous),
                new AdvancedLogicValue(current.Length == 0 ? "Unknown" : current)],
            "DIED" => [target, body, position, other, new AdvancedLogicValue(current.Length == 0 ? "Unknown" : current)],
            "DAMAGED" => [target, body, position, other, new AdvancedLogicValue(amount), attacker.ConvertTo(AdvancedLogicType.PlayerRef),
                new AdvancedLogicValue(weapon), new AdvancedLogicValue(bodyPart), new AdvancedLogicValue(attackerName)],
            "HEALED" => [target, body, position, other, new AdvancedLogicValue(amount)],
            "SPECIESCHANGED" or "TEAMCHANGED" or "WEAPONCHANGED" =>
                [target, body, position, other, new AdvancedLogicValue(previous), new AdvancedLogicValue(current)],
            "WEAPONFIRED" or "WEAPONRELOADED" or "WEAPONPICKEDUP" or "WEAPONDROPPED" or "WEAPONHIT" or "ITEMADDED" or "ITEMREMOVED" =>
                [target, body, position, other, new AdvancedLogicValue(current)],
            "CARRIED" or "DROPPED" or "GRABBED" or "RELEASED" =>
                [target, body, position, default(AdvancedLogicValue).ConvertTo(AdvancedLogicType.PlayerRef), other],
            _ => [target, body, position, other]
        };
        gameEvents.Enqueue((key, payload));
    }

    private void DeliverGameEvents()
    {
        var remaining = MaxContexts;
        while (gameEvents.Count != 0 && remaining > 0)
        {
            var change = gameEvents.Peek();
            IReadOnlyList<AdvancedLogicNode> subscriptions;
            if (deferredEventListeners != null) subscriptions = deferredEventListeners;
            else if (gameListeners.TryGetValue(change.Key, out var current)) subscriptions = current;
            else
            {
                gameEvents.Dequeue();
                remaining--;
                continue;
            }

            var next = nextDeferredEventListener;
            while (next < subscriptions.Count && remaining > 0)
            {
                var listener = subscriptions[next];
                if (registered.Contains(listener) && !invalid.Contains(listener) && execution.ContainsKey(listener.Output))
                {
                    if (contexts.Count >= MaxContexts) break;
                    Start(listener, listener.Output, change.Arguments);
                }
                next++;
                remaining--;
            }
            if (next != subscriptions.Count)
            {
                if (next != 0)
                {
                    deferredEventListeners ??= subscriptions.ToArray();
                    nextDeferredEventListener = next;
                }
                return;
            }

            gameEvents.Dequeue();
            deferredEventListeners = null;
            nextDeferredEventListener = 0;
        }
    }

    private void PruneGameState()
    {
        World.Prune();
        targetPruneTick = tick;
        expiredTargets.Clear();
        foreach (var target in targetVariables.Keys)
            if (!World.IsValid(target)) expiredTargets.Add(target);
        foreach (var target in expiredTargets)
        {
            var variables = targetVariables[target];
            targetVariableInstances -= variables.Count;
            foreach (var state in variables.Values) targetVariableCharacters -= StringCharacters(state.Value);
            targetVariables.Remove(target);
        }
    }

    private void RemoveTargetVariableDefinition(AdvancedLogicNode definition)
    {
        expiredTargets.Clear();
        foreach (var owner in targetVariables)
        {
            if (!owner.Value.TryGetValue(definition, out var state)) continue;
            owner.Value.Remove(definition);
            targetVariableInstances--;
            targetVariableCharacters -= StringCharacters(state.Value);
            if (owner.Value.Count == 0) expiredTargets.Add(owner.Key);
        }
        foreach (var target in expiredTargets) targetVariables.Remove(target);
    }

    private void EnsureTargetVariableCapacity(int instances, int characters)
    {
        if (targetVariableInstances + instances <= MaxTargetVariableInstances
            && targetVariableCharacters + characters <= MaxTargetVariableCharacters) return;
        if (targetPruneTick != tick) PruneGameState();
        if (targetVariableInstances + instances > MaxTargetVariableInstances
            || targetVariableCharacters + characters > MaxTargetVariableCharacters)
            throw new InvalidOperationException("Map player and entity variable storage limit reached.");
    }

    private static int StringCharacters(AdvancedLogicValue value) =>
        value.Type == AdvancedLogicType.String ? value.String.Length : 0;

    private static int AdditionalVariableCharacters(VariableState state, AdvancedLogicValue value) =>
        value.Type == AdvancedLogicType.String && !ReferenceEquals(state.Definition.Initial.String, value.String)
            ? value.String.Length : 0;

    private void Start(AdvancedLogicNode source) => Start(source, source.Output);

    private void Start(AdvancedLogicNode source, int output, AdvancedLogicValue[]? arguments = null, AdvancedLogicValue timerValue = default)
    {
        if (!execution.TryGetValue(output, out var receivers)) return;
        if (contexts.Count >= MaxContexts)
        {
            Report(source, "Active execution limit reached.");
            return;
        }
        var context = new Context(source, ++nextExecution, arguments, timerValue);
        StartContext(context, receivers, output);
    }

    internal bool TryInteract(AdvancedLogicNode node, AdvancedLogicValue player, AdvancedLogicValue position)
    {
        if (!loaded || !node.InteractionEnabled || !registered.Contains(node) || contexts.Count >= MaxContexts || interactionChecks >= 32)
            return false;
        Link();
        if (invalid.Contains(node)) return false;
        interactionChecks++;
        var context = new Context(node, ++nextExecution, [player, position], default);
        reads = 0;
        try
        {
            if (!Read(context, node.Arguments[0], 0).Boolean) return false;
        }
        catch (Exception error) when (error is InvalidOperationException or ArithmeticException)
        {
            Report(node, $"Interaction condition failed: {error.Message}", context);
            return false;
        }
        if (!RunBeforeEvent("INTERACTION", player, position, default, out _)) return false;
        if (execution.TryGetValue(node.Output, out var receivers))
            StartContext(context, receivers, node.Output);
        return true;
    }

    private void StartContext(Context context, List<AdvancedLogicNode> receivers, int output)
    {
        context.Pending.Push(new Frame(receivers, output));
        active.Add(context.Id, context);
        contexts.Enqueue(context);
        diagnostics?.Event(tick, context);
    }

    private bool Step(Context context)
    {
        operations++;
        var frame = context.Pending.Peek();
        AdvancedLogicNode? node = frame.Wait ?? frame.Loop?.Node ?? frame.Call?.Caller;
        reads = 0;
        try
        {
            if (frame.Call is CallState call)
            {
                if (call.Function.Type != AdvancedLogicType.Null)
                    throw new InvalidOperationException($"Function {call.Function.FunctionId} finished without a Return.");
                FinishCall(context, call, default);
                return true;
            }
            context.Pending.Pop();
            if (frame.Sequence is int[] steps)
            {
                if (frame.Index + 1 < steps.Length) Push(context, new Frame(steps, frame.Index + 1));
                Dispatch(context, steps[frame.Index]);
                return true;
            }
            if (frame.Receivers is List<AdvancedLogicNode> receivers)
            {
                node = receivers[frame.Index];
                if (frame.Index + 1 < receivers.Count) Push(context, new Frame(receivers, frame.Route, frame.Index + 1));
            }
            if (node == null || !registered.Contains(node) || invalid.Contains(node)) return true;
            diagnostics?.Operation(tick, context, node);
            if (frame.PlayerAction != null)
                ContinuePlayerAction(context, node, frame.PlayerAction);
            else if (frame.Wait != null && node.Kind == AdvancedLogicKind.WaitEvent)
            {
                var delivered = context.ReceivedEvent;
                context.WaitingForEvent = -1;
                context.ReceivedEvent = false;
                Dispatch(context, delivered ? node.Output : node.Alternate);
            }
            else if (frame.Wait != null) Wait(context, node, frame.Deadline);
            else if (frame.Loop != null) AdvanceLoop(context, frame.Loop);
            else Execute(context, node, frame.Route);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or ArithmeticException)
        {
            if (node?.Kind is AdvancedLogicKind.CallFunction or AdvancedLogicKind.TeleportPlayer
                or AdvancedLogicKind.PlayerAction or AdvancedLogicKind.RoundAction or AdvancedLogicKind.PhysicsAction or AdvancedLogicKind.NpcAction
                or AdvancedLogicKind.EntityAction or AdvancedLogicKind.PropAction or AdvancedLogicKind.Hud
                or AdvancedLogicKind.Camera or AdvancedLogicKind.SetProperty or AdvancedLogicKind.QueryFilter
                or AdvancedLogicKind.Sound or AdvancedLogicKind.Effect or AdvancedLogicKind.GameAction
                or AdvancedLogicKind.AddonAction or AdvancedLogicKind.AddonQuery or AdvancedLogicKind.Random
                && frame.Call == null && TryErrorOutput(context, node, error.Message))
                return true;
            while (context.Call is CallState failed)
            {
                LeaveCall(context, failed);
                if (TryErrorOutput(context, failed.Caller, error.Message)) return true;
            }
            if (node != null) Report(node, error.Message, context);
            else ReportConfiguration(context.Source, error.Message);
            return false;
        }
    }

    private void Execute(Context context, AdvancedLogicNode node, int route)
    {
        var output = node.Output;
        switch (node.Kind)
        {
            case AdvancedLogicKind.Random:
                CheckResultCapacity(context, context.Current.Results, node);
                var first = Read(context, node.Arguments[0], 0);
                var second = Read(context, node.Arguments[1], 0);
                var seed = node.Operation == "ITEM" ? second : Read(context, node.Arguments[2], 0);
                var generator = seed.Type == AdvancedLogicType.Null ? collectionBudget.Random : SeededRandom(context, node, seed.Integer);
                var randomValue = node.Operation switch
                {
                    "INTEGER" => new AdvancedLogicValue(AdvancedLogicComputation.RandomInteger(generator, first.Integer, second.Integer)),
                    "FLOAT" => AdvancedLogicComputation.RandomFloat(generator, first.Number, second.Number),
                    _ => first.Collection.RandomItem(generator)
                };
                if (node.Result >= 0) SetResult(context, context.Current.Results, node, randomValue);
                break;
            case AdvancedLogicKind.SetVariable:
            case AdvancedLogicKind.ModifyVariable:
                var name = Read(context, node.Arguments[0], 0).String;
                var variable = GetVariable(context, name, node.Scope, node.Target);
                if (node.Kind == AdvancedLogicKind.ModifyVariable && node.Operation == "COMPAREEXCHANGE")
                {
                    var expected = Read(context, node.Arguments[1], 0);
                    var replacement = Read(context, node.Arguments[2], 0);
                    if (expected.Type != variable.Definition.Type || replacement.Type != variable.Definition.Type)
                        throw new InvalidOperationException($"CompareExchange expects {variable.Definition.Type} values.");
                    var matched = variable.Value.Equals(expected);
                    if (node.Result >= 0)
                        SetResult(context, context.Current.Results, node, new AdvancedLogicValue(matched));
                    if (matched) StoreVariable(variable, replacement, context);
                    else output = node.Alternate;
                    break;
                }
                var result = node.Kind == AdvancedLogicKind.SetVariable || node.Operation == "SET"
                    ? Read(context, node.Arguments[1], 0)
                    : node.Operation switch
                    {
                        "RESET" => variable.Definition.Initial,
                        "TOGGLE" => new AdvancedLogicValue(!variable.Value.Boolean),
                        _ => AdvancedLogicOperations.Math(node.Operation, variable.Value, Read(context, node.Arguments[1], 0))
                    };
                if (result.Type != variable.Definition.Type)
                    throw new InvalidOperationException($"Variable {variable.Definition.Variable} expects {variable.Definition.Type}, got {result.Type}.");
                if (node.Result >= 0)
                    SetResult(context, context.Current.Results, node, result);
                StoreVariable(variable, result, context);
                break;
            case AdvancedLogicKind.Branch:
                if (!Read(context, node.Arguments[0], 0).Boolean) output = node.Alternate;
                break;
            case AdvancedLogicKind.Switch:
                if (node.Cases!.TryGetValue(Read(context, node.Arguments[0], 0), out var selected)) output = selected;
                break;
            case AdvancedLogicKind.Sequence:
                if (node.Steps.Length > 0) Push(context, new Frame(node.Steps));
                return;
            case AdvancedLogicKind.Sleep:
                context.Resume = tick + DurationTicks(Read(context, node.Arguments[0], 0).Number);
                break;
            case AdvancedLogicKind.WaitUntil:
                Wait(context, node, tick + DurationTicks(Read(context, node.Arguments[1], 0).Number));
                return;
            case AdvancedLogicKind.WaitEvent:
                if (node.EventId < 0) throw new InvalidOperationException("Wait Event requires an Event ID.");
                var timeout = DurationTicks(Read(context, node.Arguments[0], 0).Number);
                if (timeout == 0) Dispatch(context, node.Alternate);
                else
                {
                    context.Resume = tick + timeout;
                    context.WaitingForEvent = node.EventId;
                    context.ReceivedEvent = false;
                    Push(context, new Frame(node, context.Resume));
                }
                return;
            case AdvancedLogicKind.Loop:
                var start = node.Operation == "FOR" ? Read(context, node.Arguments[0], 0).Integer : 0;
                var end = node.Operation switch
                {
                    "FOR" => Read(context, node.Arguments[1], 0).Integer,
                    "REPEAT" => Read(context, node.Arguments[0], 0).Integer,
                    _ => 0
                };
                var step = node.Operation == "FOR" ? Read(context, node.Arguments[2], 0).Integer : 1;
                if (step == 0 || (node.Operation == "REPEAT" && end < 0))
                    throw new InvalidOperationException("For requires a nonzero step and Repeat requires a nonnegative count.");
                AdvanceLoop(context, new LoopState(node, start, end, step,
                    context.Current.Results.TryGetValue(node, out var previous) ? previous : null));
                return;
            case AdvancedLogicKind.ForEach:
                var snapshot = Read(context, node.Arguments[0], 0).Collection.Snapshot();
                var iterators = context.Current.Iterators ??= new Dictionary<AdvancedLogicNode, LoopState>();
                iterators.TryGetValue(node, out var previousIterator);
                var iterator = new LoopState(node, snapshot, previousIterator);
                iterators[node] = iterator;
                AdvanceLoop(context, iterator);
                return;
            case AdvancedLogicKind.Break:
            case AdvancedLogicKind.Continue:
                while (context.Pending.Count > 0 && context.Pending.Peek().Call == null)
                {
                    var frame = context.Pending.Pop();
                    if (frame.Loop is not LoopState loop) continue;
                    if (node.Kind == AdvancedLogicKind.Break) FinishLoop(context, loop);
                    else Push(context, frame);
                    return;
                }
                throw new InvalidOperationException("This operation requires an active loop.");
            case AdvancedLogicKind.CallFunction:
                BeginCall(context, node);
                return;
            case AdvancedLogicKind.EmitEvent:
                EmitEvent(context, node);
                break;
            case AdvancedLogicKind.ResetRoundVariables:
                ResetRoundVariables();
                break;
            case AdvancedLogicKind.RoundAction:
                ChangeRound(node.Operation);
                break;
            case AdvancedLogicKind.GameAction:
                if (gameActions >= 8) throw new InvalidOperationException("Game action budget reached.");
                gameActions++;
                if (node.Operation.EndsWith("ROUND", StringComparison.Ordinal))
                    ChangeRound(node.Operation.Substring(0, node.Operation.Length - 5));
                else if (node.Operation == "SETWINNER")
                    SetRoundWinner(Read(context, node.Arguments[0], 0));
                else World.ApplyGameAction(node.Operation,
                    node.Arguments.Length > 0 ? Read(context, node.Arguments[0], 0) : default,
                    node.Arguments.Length > 1 ? Read(context, node.Arguments[1], 0) : default);
                break;
            case AdvancedLogicKind.AddonAction:
            case AdvancedLogicKind.AddonQuery:
                if (node.Result >= 0) CheckResultCapacity(context, context.Current.Results, node);
                var addonResult = InvokeAddon(context, node, 0);
                if (node.Result >= 0) SetResult(context, context.Current.Results, node, addonResult);
                break;
            case AdvancedLogicKind.QueryPlayers:
            case AdvancedLogicKind.QueryNpcs:
            case AdvancedLogicKind.QueryEntities:
            case AdvancedLogicKind.QueryFilter:
            case AdvancedLogicKind.QueryInventory:
            case AdvancedLogicKind.Overlap:
                if (gameQueries >= MaxGameQueriesPerTick) throw new InvalidOperationException("Game query budget reached.");
                gameQueries++;
                if (node.Result >= 0) CheckResultCapacity(context, context.Current.Results, node);
                var targets = new AdvancedLogicCollection(collectionBudget, true);
                var found = node.Kind switch
                {
                    AdvancedLogicKind.QueryNpcs => World.QueryNpcs(),
                    AdvancedLogicKind.QueryEntities => World.QueryEntities(node.Operation,
                        node.Arguments.Length == 0 ? default : Read(context, node.Arguments[0], 0),
                        node.Arguments.Length < 2 ? default : Read(context, node.Arguments[1], 0)),
                    AdvancedLogicKind.QueryFilter => World.FilterTargets(node.Operation, Read(context, node.Arguments[0], 0).Collection,
                        Read(context, node.Arguments[1], 0), node.Arguments.Length < 3 ? default : Read(context, node.Arguments[2], 0)),
                    AdvancedLogicKind.QueryInventory => World.QueryInventory(Read(context, node.Arguments[0], 0)),
                    AdvancedLogicKind.Overlap => World.Overlap(Read(context, node.Arguments[0], 0).Vector,
                        Read(context, node.Arguments[1], 0), Read(context, node.Arguments[2], 0).Integer),
                    _ => World.QueryPlayers(node.Operation, node.Arguments.Length == 0 ? null : Read(context, node.Arguments[0], 0).String)
                };
                foreach (var entry in found) targets.Evaluate("PUSH", entry, default);
                if (node.Result >= 0) SetResult(context, context.Current.Results, node, new AdvancedLogicValue(targets));
                break;
            case AdvancedLogicKind.Raycast:
                if (gameQueries >= MaxGameQueriesPerTick) throw new InvalidOperationException("Game query budget reached.");
                gameQueries++;
                CheckResultCapacity(context, context.Current.Results, node);
                var hit = World.Raycast(Read(context, node.Arguments[0], 0).Vector, Read(context, node.Arguments[1], 0).Vector,
                    (float)Read(context, node.Arguments[2], 0).Number, Read(context, node.Arguments[3], 0).Integer);
                SetResult(context, context.Current.Results, node, new AdvancedLogicValue(hit));
                break;
            case AdvancedLogicKind.PhysicsAction:
            case AdvancedLogicKind.NpcAction:
            case AdvancedLogicKind.SetProperty when node.PlayerOperation != AdvancedPlayerOperation.SetModifier:
                if (physicsActions >= MaxPhysicsActionsPerTick) throw new InvalidOperationException("Physics and NPC action budget reached.");
                physicsActions++;
                var entity = Read(context, node.Arguments[0], 0);
                var entityArgument = node.Arguments.Length > 1 ? Read(context, node.Arguments[1], 0) : default;
                if (node.Kind == AdvancedLogicKind.PhysicsAction) World.ApplyPhysics(node.Operation, entity, entityArgument);
                else if (node.Kind == AdvancedLogicKind.NpcAction)
                {
                    var follow = node.Operation is "LOOKAT" or "LOOKATSMOOTH" ? BindLookPosition(context, node.Arguments[1]) : null;
                    World.ApplyNpc(node.Operation, entity, entityArgument, follow, (node.CameraDuration, node.CameraCurve));
                }
                else
                {
                    if (node.GameProperty.CanAwaitOwner && context.Pending.Count >= MaxFrames)
                        throw new InvalidOperationException("Execution stack limit reached.");
                    if (World.SetProperty(node.Operation, entity, entityArgument) is AdvancedPlayerActionTicket write)
                    {
                        ContinuePlayerAction(context, node, write);
                        return;
                    }
                }
                break;
            case AdvancedLogicKind.EntityAction:
                ExecuteEntityAction(context, node);
                break;
            case AdvancedLogicKind.PropAction:
                if (entityActions >= MaxEntityActionsPerTick) throw new InvalidOperationException("Entity action budget reached.");
                entityActions++;
                World.ApplyProp(node.Operation, Read(context, node.Arguments[0], 0), Read(context, node.Arguments[1], 0));
                break;
            case AdvancedLogicKind.Hud:
                if (hudActions >= 16) throw new InvalidOperationException("HUD action budget reached.");
                hudActions++;
                World.ApplyHud(node, node.Arguments.Length == 0 ? default : Read(context, node.Arguments[0], 0),
                    node.Arguments.Length < 2 ? default : Read(context, node.Arguments[1], 0));
                break;
            case AdvancedLogicKind.Camera:
            case AdvancedLogicKind.Sound:
            case AdvancedLogicKind.Effect:
                if (presentationActions >= 12) throw new InvalidOperationException("Presentation action budget reached.");
                presentationActions++;
                World.ApplyPresentation(node,
                    node.Arguments.Length > 0 ? Read(context, node.Arguments[0], 0) : default,
                    node.Arguments.Length > 1 ? Read(context, node.Arguments[1], 0) : default,
                    node.Arguments.Length > 2 ? Read(context, node.Arguments[2], 0) : default);
                break;
            case AdvancedLogicKind.TeleportPlayer:
                if (teleports >= MaxTeleportsPerTick) throw new InvalidOperationException("Teleport budget reached.");
                if (context.Pending.Count >= MaxFrames) throw new InvalidOperationException("Execution stack limit reached.");
                teleports++;
                ContinuePlayerAction(context, node, World.Teleport(Read(context, node.Arguments[0], 0),
                    Read(context, node.Arguments[1], 0).Vector, Read(context, node.Arguments[2], 0).Boolean));
                return;
            case AdvancedLogicKind.PlayerAction:
            case AdvancedLogicKind.SetProperty:
                if (playerActions >= MaxPlayerActionsPerTick) throw new InvalidOperationException("Player action budget reached.");
                if (context.Pending.Count >= MaxFrames) throw new InvalidOperationException("Execution stack limit reached.");
                playerActions++;
                var player = Read(context, node.Arguments[0], 0);
                var argument = node.Arguments.Length > 1 ? Read(context, node.Arguments[1], 0) : default;
                var amount = node.Arguments.Length > 2 ? Read(context, node.Arguments[2], 0) : default;
                if (node.Kind == AdvancedLogicKind.SetProperty)
                {
                    amount = argument;
                    argument = new AdvancedLogicValue(node.GameProperty.Name);
                }
                if (node.PlayerOperation is AdvancedPlayerOperation.Damage or AdvancedPlayerOperation.DamageBodyPart)
                {
                    var damageAmount = node.PlayerOperation == AdvancedPlayerOperation.Damage ? argument : amount;
                    if (!RunBeforeEvent("DAMAGE", player, default, damageAmount, out var adjusted))
                        throw new InvalidOperationException("Damage was cancelled by Before Event.");
                    if (node.PlayerOperation == AdvancedPlayerOperation.Damage) argument = adjusted;
                    else amount = adjusted;
                }
                else if (node.PlayerOperation == AdvancedPlayerOperation.Kill
                    && !RunBeforeEvent("DEATH", player, default, default, out _))
                    throw new InvalidOperationException("Death was cancelled by Before Event.");
                else if (node.PlayerOperation == AdvancedPlayerOperation.Respawn)
                {
                    if (!RunBeforeEvent("RESPAWN", player, argument, default, out var destination))
                        throw new InvalidOperationException("Respawn was cancelled by Before Event.");
                    argument = destination;
                }
                ContinuePlayerAction(context, node, World.StartPlayerAction(node.PlayerOperation, player, argument, amount));
                return;
            case AdvancedLogicKind.EventControl:
                throw new InvalidOperationException("Event Control requires a synchronous Before Event.");
            case AdvancedLogicKind.Timer:
                ConfigureTimer(context, node, route);
                return;
            case AdvancedLogicKind.Return:
                var call = context.Call ?? throw new InvalidOperationException("Return requires an active function call.");
                var returned = Read(context, node.Arguments[0], 0);
                if (returned.Type != call.Function.Type)
                    throw new InvalidOperationException($"Function {call.Function.FunctionId} returns {call.Function.Type}, got {returned.Type}.");
                FinishCall(context, call, returned);
                return;
            case AdvancedLogicKind.Array:
            case AdvancedLogicKind.Dictionary:
                if (node.Result >= 0) CheckResultCapacity(context, context.Current.Results, node);
                var collectionResult = EvaluateCollection(context, node, 0);
                if (node.Result >= 0) SetResult(context, context.Current.Results, node, collectionResult);
                break;
            case AdvancedLogicKind.CancelExecution:
                var executionId = Read(context, node.Arguments[0], 0).Execution;
                if (!active.TryGetValue(executionId, out var target) || target.Cancelled)
                    throw new InvalidOperationException("Execution reference is no longer active.");
                target.Cancelled = true;
                break;
            case AdvancedLogicKind.EmitSignal:
            case AdvancedLogicKind.ExecutionToSignal:
                if (node.Alternate >= 0) emitted.Add(node.Alternate);
                break;
            case AdvancedLogicKind.BooleanToSignal:
                if (Read(context, node.Arguments[0], 0).Boolean && node.Alternate >= 0)
                    heldSignals.Add(node);
                else heldSignals.Remove(node);
                break;
            case AdvancedLogicKind.Debug:
                var message = node.Operation switch
                {
                    "CONTEXT" => DescribeEvent(context),
                    "VARIABLES" => DescribeVariables(context),
                    "FORMAT" => node.DebugFormat!.Replace("{0}", Display(Read(context, node.Arguments[0], 0))),
                    _ => Read(context, node.Arguments[0], 0).ToString()
                };
                Report(node, message, context, isError: false);
                break;
        }
        Dispatch(context, output);
    }

    private void ResetRoundVariables()
    {
        foreach (var state in roundVariables.Values) StoreVariable(state, state.Definition.Initial);
    }

    private void ExecuteEntityAction(Context context, AdvancedLogicNode node)
    {
        if (entityActions >= MaxEntityActionsPerTick) throw new InvalidOperationException("Entity action budget reached.");
        entityActions++;
        if (node.Result >= 0) CheckResultCapacity(context, context.Current.Results, node);
        var target = Read(context, node.Arguments[0], 0);
        if (node.Operation == "DESTROY")
        {
            World.DestroySpawned(target);
            QueueEntityEvent("DESTROYED", target);
            return;
        }
        if (node.Operation is "ADDTAG" or "REMOVETAG")
        {
            World.SetEntityTag(target, Read(context, node.Arguments[1], 0).String, node.Operation == "ADDTAG");
            return;
        }
        if (node.Operation is "DAMAGE" or "HEAL")
        {
            var heal = node.Operation == "HEAL";
            var changed = World.ChangeEntityHealth(target, Read(context, node.Arguments[1], 0).Number, heal);
            if (changed > 0) QueueEntityEvent(heal ? "HEALED" : "DAMAGED", target.ConvertTo(AdvancedLogicType.EntityRef), changed);
            return;
        }
        if (node.Operation is "ACTIVATE" or "DEACTIVATE")
        {
            var activate = node.Operation == "ACTIVATE";
            World.SetProperty("ENABLED", target, new AdvancedLogicValue(activate));
            if (activate) QueueEntityEvent("ACTIVATED", target.ConvertTo(AdvancedLogicType.EntityRef));
            return;
        }
        var position = Read(context, node.Arguments[1], 0).Vector;
        AdvancedLogicValue created;
        if (node.Operation == "SPAWN")
        {
            var id = target.Integer;
            if (!entityTemplates.TryGetValue(id, out var template) || invalid.Contains(template))
                throw new InvalidOperationException($"Entity template ID {id} has no valid definition.");
            created = World.Spawn(template, position);
        }
        else created = World.Clone(target, position);
        QueueEntityEvent("SPAWNED", created);
        if (node.Result >= 0) SetResult(context, context.Current.Results, node, created);
    }

    private void ChangeRound(string operation)
    {
        if (operation == "START" && roundActive) throw new InvalidOperationException("The round is already active.");
        if (operation != "START" && !roundActive) throw new InvalidOperationException("There is no active round.");
        var ended = operation == "END";
        var key = (operation == "START" ? "STARTED" : ended ? "ENDED" : "RESTARTED", -1);
        var report = gameListeners.ContainsKey(key);
        if (report && gameEvents.Count >= MaxGameEvents) throw new InvalidOperationException("Game event queue is full.");
        if (!ended)
        {
            roundNumber = checked(roundNumber + 1);
            ClearRoundWinner();
        }
        roundActive = !ended;
        var seconds = world?.RoundDuration ?? 0;
        roundDeadline = !ended && seconds > 0 ? gameTime + seconds : 0;
        if (operation != "START") world?.ResetPresentationCamera();
        ResetRoundVariables();
        if (report) gameEvents.Enqueue((key, [new AdvancedLogicValue(roundNumber)]));
    }

    private void SetRoundWinner(AdvancedLogicValue winner)
    {
        AdvancedLogicValue[]? players = null;
        if (winner.Type == AdvancedLogicType.Array)
        {
            var group = winner.Collection;
            if (group.Count is 0 or > 64) throw new InvalidOperationException("Set Winner accepts 1–64 players.");
            players = new AdvancedLogicValue[group.Count];
            for (var index = 0; index < players.Length; index++) players[index] = group.GetArrayItem(index);
        }
        World.ApplyGameAction("SETWINNER", winner, default);
        roundWinner = players == null ? winner : default;
        roundWinningPlayers = players;
        roundHasResult = true;
    }

    private void ClearRoundWinner()
    {
        roundWinner = default;
        roundWinningPlayers = null;
        roundHasResult = false;
    }

    private AdvancedLogicValue ReadRoundWinner()
    {
        if (roundWinningPlayers == null) return roundWinner;
        var players = new AdvancedLogicCollection(collectionBudget, true, roundWinningPlayers.Length);
        foreach (var player in roundWinningPlayers) players.Evaluate("PUSH", player, default);
        return new AdvancedLogicValue(players);
    }

    private void ContinuePlayerAction(Context context, AdvancedLogicNode node, AdvancedPlayerActionTicket ticket)
    {
        switch (ticket.Status)
        {
            case AdvancedPlayerActionStatus.Pending:
                Push(context, new Frame(node, ticket));
                context.Resume = tick + 1;
                break;
            case AdvancedPlayerActionStatus.Applied:
                Dispatch(context, node.Output);
                break;
            default:
                throw new InvalidOperationException($"{node.Operation} returned {ticket.Status}.");
        }
    }

    private void EmitEvent(Context context, AdvancedLogicNode emitter)
    {
        if (emitter.EventId < 0) throw new InvalidOperationException("Emit Event requires an Event ID.");
        if (!listeners.TryGetValue(emitter.EventId, out var subscriptions))
        {
            WakeEventWaiters(emitter.EventId);
            return;
        }
        var arguments = new AdvancedLogicValue[emitter.Arguments.Length];
        for (var index = 0; index < arguments.Length; index++)
            arguments[index] = Read(context, emitter.Arguments[index], 0);
        var requiredContexts = 0;
        foreach (var listener in subscriptions)
        {
            if (listener.Parameters.Length != arguments.Length)
                throw new InvalidOperationException($"Custom event {emitter.EventId} argument count does not match a listener.");
            for (var index = 0; index < arguments.Length; index++)
                if (listener.Parameters[index].Type != arguments[index].Type)
                    throw new InvalidOperationException($"Custom event {emitter.EventId} argument {index + 1} expects {listener.Parameters[index].Type}.");
            if (execution.ContainsKey(listener.Output)) requiredContexts++;
        }
        if (contexts.Count + requiredContexts >= MaxContexts)
            throw new InvalidOperationException("Custom event exceeds the active execution limit.");
        WakeEventWaiters(emitter.EventId);
        foreach (var listener in subscriptions) Start(listener, listener.Output, arguments);
    }

    private void WakeEventWaiters(int eventId)
    {
        foreach (var waiter in active.Values)
        {
            if (waiter.Cancelled || waiter.WaitingForEvent != eventId || waiter.Resume <= tick) continue;
            waiter.WaitingForEvent = -1;
            waiter.ReceivedEvent = true;
            waiter.Resume = tick;
        }
    }

    private void ConfigureTimer(Context context, AdvancedLogicNode node, int route)
    {
        if (!timerStates.TryGetValue(node, out var timer))
            timerStates.Add(node, timer = new TimerState());
        if (route == node.StopInput)
        {
            if (timer.Running)
            {
                timer.StoppedWith = Math.Max(0, timer.Deadline - tick);
                timer.Running = false;
                runningTimers.Remove(node);
            }
            return;
        }
        if (route == node.ResetInput && !timer.Running)
        {
            timer.StoppedWith = 0;
            return;
        }
        var duration = DurationTicks(Read(context, node.Arguments[0], 0).Number);
        if (duration != 0 && !timer.Running && runningTimers.Count >= MaxRunningTimers)
            throw new InvalidOperationException("Running timer limit reached.");
        if (duration == 0)
        {
            timer.Running = false;
            timer.StoppedWith = 0;
            runningTimers.Remove(node);
            Start(node, node.Alternate, timerValue: new AdvancedLogicValue(0d));
            return;
        }
        if (!timer.Running) runningTimers.Add(node);
        timer.Running = true;
        timer.Deadline = tick + duration;
        timer.SecondsPerTick = (decimal)deltaTime;
    }

    private void AdvanceTimers()
    {
        for (var index = 0; index < runningTimers.Count;)
        {
            var node = runningTimers[index];
            var timer = timerStates[node];
            if (!invalid.Contains(node) && tick < timer.Deadline)
            {
                Start(node, node.Output, timerValue: new AdvancedLogicValue(timer.Remaining(tick)));
                index++;
                continue;
            }
            timer.Running = false;
            timer.StoppedWith = 0;
            runningTimers.RemoveAt(index);
            if (!invalid.Contains(node)) Start(node, node.Alternate, timerValue: new AdvancedLogicValue(0d));
        }
    }

    private void BeginCall(Context context, AdvancedLogicNode caller)
    {
        if (!functions.TryGetValue(caller.FunctionId, out var function) || invalid.Contains(function))
            throw new InvalidOperationException($"Function ID {caller.FunctionId} has no valid definition.");
        if ((context.Call?.Depth ?? 0) >= MaxCallDepth)
            throw new InvalidOperationException($"Function call depth exceeds {MaxCallDepth}.");
        if (context.Pending.Count > MaxFrames - 2)
            throw new InvalidOperationException("Execution stack limit reached.");
        if (caller.Arguments.Length != function.Parameters.Length)
            throw new InvalidOperationException($"Function {function.FunctionId} expects {function.Parameters.Length} arguments.");
        var arguments = new AdvancedLogicValue[caller.Arguments.Length];
        var characters = 0;
        for (var index = 0; index < arguments.Length; index++)
        {
            var value = Read(context, caller.Arguments[index], 0);
            var parameter = function.Parameters[index];
            if (value.Type != parameter.Type)
                throw new InvalidOperationException($"Argument {parameter.Name} expects {parameter.Type}, got {value.Type}.");
            arguments[index] = value;
            characters += StringCharacters(value);
        }
        EnsureContextCharacters(context.Characters + characters);
        var call = new CallState(caller, function, arguments, context.Call, characters);
        Push(context, new Frame(call));
        context.Characters += characters;
        context.Call = call;
        Dispatch(context, function.Output);
    }

    private void FinishCall(Context context, CallState call, AdvancedLogicValue result)
    {
        var caller = call.Caller;
        var callerResults = (call.Parent?.Values ?? context.Root).Results;
        if (caller.Result >= 0 && !callerResults.ContainsKey(caller)
            && (callerResults.Count >= 256 || context.Entries - call.Entries >= MaxInvocationEntries))
            throw new InvalidOperationException("Execution storage limit reached.");
        if (caller.Result >= 0)
        {
            callerResults.TryGetValue(caller, out var previous);
            EnsureContextCharacters(context.Characters - call.ArgumentCharacters - call.Values.Characters
                + StringCharacters(result) - StringCharacters(previous));
        }
        LeaveCall(context, call);
        if (caller.Result >= 0) SetResult(context, callerResults, caller, result);
        if (registered.Contains(caller) && !invalid.Contains(caller)) Dispatch(context, caller.Output);
    }

    private static void LeaveCall(Context context, CallState call)
    {
        while (context.Pending.Count != 0 && context.Pending.Pop().Call != call) { }
        context.Call = call.Parent;
        context.Resume = 0;
        context.WaitingForEvent = -1;
        context.ReceivedEvent = false;
        context.Entries -= call.Entries;
        context.Characters -= call.ArgumentCharacters + call.Values.Characters;
    }

    private bool TryErrorOutput(Context context, AdvancedLogicNode caller, string error)
    {
        if (!registered.Contains(caller) || invalid.Contains(caller) || context.Pending.Count >= MaxFrames
            || !execution.ContainsKey(caller.Alternate)) return false;
        RemoveResult(context, caller);
        Report(caller, error, context);
        Dispatch(context, caller.Alternate);
        return true;
    }

    private long DurationTicks(double seconds)
    {
        var step = deltaTime > 0 && deltaTime <= 86400 ? (decimal)deltaTime : 0;
        if (seconds < 0 || seconds > 86400 || step <= 0 || (double)step * int.MaxValue < seconds)
            throw new InvalidOperationException("Duration exceeds the supported tick range.");
        return seconds == 0 ? 0 : Math.Max(1L, (long)Math.Ceiling((decimal)seconds / step));
    }

    private void Wait(Context context, AdvancedLogicNode node, long deadline)
    {
        if (Read(context, node.Arguments[0], 0).Boolean) Dispatch(context, node.Output);
        else if (tick >= deadline) Dispatch(context, node.Alternate);
        else
        {
            Push(context, new Frame(node, deadline));
            context.Resume = tick + 1;
        }
    }

    private void AdvanceLoop(Context context, LoopState loop)
    {
        var node = loop.Node;
        var run = node.Operation switch
        {
            "FOREVER" => true,
            "WHILE" => Read(context, node.Arguments[0], 0).Boolean,
            _ => loop.Step > 0 ? loop.Index < loop.End : loop.Index > loop.End
        };
        if (!run)
        {
            FinishLoop(context, loop);
            return;
        }
        if (loop.Snapshot == null && node.Result >= 0)
            SetResult(context, context.Current.Results, node, new AdvancedLogicValue(checked((int)loop.Index)));
        loop.Index += loop.Step;
        Push(context, new Frame(loop));
        Dispatch(context, node.Output);
    }

    private void FinishLoop(Context context, LoopState loop)
    {
        if (loop.Snapshot != null)
        {
            var iterators = context.Current.Iterators!;
            if (loop.PreviousIterator == null) iterators.Remove(loop.Node);
            else iterators[loop.Node] = loop.PreviousIterator;
        }
        else if (loop.Previous is AdvancedLogicValue previous) SetResult(context, context.Current.Results, loop.Node, previous);
        else RemoveResult(context, loop.Node);
        Dispatch(context, loop.Node.Alternate);
    }

    private static void SetResult(Context context, Dictionary<AdvancedLogicNode, AdvancedLogicValue> results, AdvancedLogicNode node, AdvancedLogicValue value)
    {
        CheckResultCapacity(context, results, node);
        var hadPrevious = results.TryGetValue(node, out var previous);
        var change = StringCharacters(value) - StringCharacters(previous);
        EnsureContextCharacters(context.Characters + change);
        if (!hadPrevious) context.Entries++;
        context.Characters += change;
        context.Current.Characters += change;
        results[node] = value;
    }

    private static void RemoveResult(Context context, AdvancedLogicNode node)
    {
        var results = context.Current.Results;
        if (!results.TryGetValue(node, out var previous)) return;
        results.Remove(node);
        context.Entries--;
        var characters = StringCharacters(previous);
        context.Characters -= characters;
        context.Current.Characters -= characters;
    }

    private static void EnsureContextCharacters(int characters)
    {
        if (characters > MaxContextCharacters)
            throw new InvalidOperationException("Execution string storage limit reached.");
    }

    private static void CheckResultCapacity(Context context, Dictionary<AdvancedLogicNode, AdvancedLogicValue> results, AdvancedLogicNode node)
    {
        if (!results.ContainsKey(node) && (results.Count >= 256 || context.Entries >= MaxInvocationEntries))
            throw new InvalidOperationException("Execution storage limit reached.");
    }

    private static Random SeededRandom(Context context, AdvancedLogicNode node, int seed)
    {
        var generators = context.Current.RandomGenerators ??= new();
        if (generators.TryGetValue(node, out var previous))
        {
            if (previous.Seed == seed) return previous.Generator;
        }
        else ReserveEntry(context);
        var generator = new Random(seed);
        generators[node] = (seed, generator);
        return generator;
    }

    private static void ReserveEntry(Context context)
    {
        if (context.Entries >= MaxInvocationEntries) throw new InvalidOperationException("Execution storage limit reached.");
        context.Entries++;
    }

    private Func<AdvancedLogicValue>? BindLookPosition(Context context, AdvancedLogicInput input)
    {
        if (!input.Reference.HasValue && input.Variable == null) return null;
        var scope = new Context(context);
        return () =>
        {
            if (operations >= MaxOperations) return default;
            reads = 0;
            return Read(scope, input, 0);
        };
    }

    private AdvancedLogicValue Read(Context context, AdvancedLogicInput input, int depth)
    {
        if (readingBeforeEvent) SpendBeforeOperation();
        else operations++;
        if (++reads > MaxReads || depth > MaxValueDepth)
            throw new InvalidOperationException("Value evaluation limit reached. Check for cycles or split the expression.");
        if (input.Variable is string variable)
        {
            if (context.Call is CallState call)
            {
                var parameters = call.Function.Parameters;
                for (var index = 0; index < parameters.Length; index++)
                    if (parameters[index].Name == variable) return call.Arguments[index];
            }
            var eventParameters = context.EventNode.Parameters;
            for (var index = 0; index < eventParameters.Length; index++)
                if (eventParameters[index].Name == variable) return context.EventArguments[index];
            return GetVariable(context, variable, null).Value;
        }
        if (input.Reference is not int id) return input.Literal;
        if (!values.TryGetValue(id, out var source) || invalid.Contains(source.Node))
            throw new InvalidOperationException($"Value ID {id} has no valid source.");
        var node = source.Node;
        if (readingBeforeEvent && node.Kind == AdvancedLogicKind.AddonProperty)
            throw new InvalidOperationException("Addon operations are not allowed in synchronous event handlers.");
        if (source.Parameter >= 0)
        {
            if (node.Kind == AdvancedLogicKind.Raycast)
            {
                if (context.Current.Results.TryGetValue(node, out var hit)) return hit.RayHit.Field(source.Parameter);
                throw new InvalidOperationException($"Value ID {id} requires Raycast to execute first.");
            }
            if (context.Call is CallState call && call.Function == node) return call.Arguments[source.Parameter];
            if (context.EventNode == node) return context.EventArguments[source.Parameter];
            throw new InvalidOperationException($"Value ID {id} requires its declaring function or event.");
        }
        if (node.Kind == AdvancedLogicKind.ForEach)
        {
            if (context.Current.Iterators == null || !context.Current.Iterators.TryGetValue(node, out var iterator))
                throw new InvalidOperationException($"Value ID {id} requires an active For Each body.");
            var index = checked((int)(iterator.Index - 1));
            var entry = iterator.Snapshot![index];
            return source.Parameter switch
            {
                -2 => new AdvancedLogicValue(index),
                -3 => entry.Key,
                _ => entry.Value
            };
        }
        AdvancedLogicValue Arg(int index) => index < node.Arguments.Length
            ? Read(context, node.Arguments[index], depth + 1) : default;
        return node.Kind switch
        {
            AdvancedLogicKind.Constant => node.Initial,
            AdvancedLogicKind.Variable => GetVariable(context, node.Variable!, node.Scope, node.Target).Value,
            AdvancedLogicKind.GetVariable => GetVariable(context, Arg(0).String, node.Scope, node.Target).Value,
            AdvancedLogicKind.Math => AdvancedLogicOperations.Math(node.Operation, Arg(0), Arg(1), Arg(2)),
            AdvancedLogicKind.Compare => AdvancedLogicOperations.Compare(node.Operation, Arg(0), Arg(1)),
            AdvancedLogicKind.Boolean => AdvancedLogicOperations.Boolean(node.Operation, Arg(0), Arg(1)),
            AdvancedLogicKind.Convert => Arg(0).ConvertTo(node.Type),
            AdvancedLogicKind.Select => Arg(0).Boolean ? Arg(1) : Arg(2),
            AdvancedLogicKind.Vector => AdvancedLogicComputation.Vector(node.Operation, Arg(0), Arg(1), Arg(2)),
            AdvancedLogicKind.Color => AdvancedLogicComputation.ColorValue(node.Operation, Arg(0), Arg(1), Arg(2)),
            AdvancedLogicKind.String => AdvancedLogicComputation.Text(node.Operation, Arg(0), Arg(1), Arg(2), collectionBudget),
            AdvancedLogicKind.Random when context.Current.Results.TryGetValue(node, out var randomValue) => randomValue,
            AdvancedLogicKind.ReadSignal or AdvancedLogicKind.SignalToBoolean => new AdvancedLogicValue(observed.Contains(node.Alternate)),
            AdvancedLogicKind.GetExecution => new AdvancedLogicValue(context.Id),
            AdvancedLogicKind.GetTick => new AdvancedLogicValue(checked((int)tick)),
            AdvancedLogicKind.GetGameTime => new AdvancedLogicValue(gameTime),
            AdvancedLogicKind.GetDeltaTime => new AdvancedLogicValue((double)(decimal)deltaTime),
            AdvancedLogicKind.GameProperty when node.Operation is "INVENTORY" or "TAGS" => ReadObjectCollection(node.Operation, Arg(0)),
            AdvancedLogicKind.GameProperty => World.GetProperty(node.Operation, Arg(0)),
            AdvancedLogicKind.AddonProperty => InvokeAddon(context, node, depth),
            AdvancedLogicKind.AddonQuery when context.Current.Results.TryGetValue(node, out var queryResult) => queryResult,
            AdvancedLogicKind.IsValid => new AdvancedLogicValue(World.IsValid(Arg(0))),
            AdvancedLogicKind.DetectorState => ReadDetector(node),
            AdvancedLogicKind.RoundState => node.Operation switch
            {
                "NUMBER" => new AdvancedLogicValue(roundNumber),
                "TIMEREMAINING" => new AdvancedLogicValue(roundDeadline == 0 ? 0d : Math.Max(0, roundDeadline - gameTime)),
                "HASRESULT" => new AdvancedLogicValue(roundHasResult),
                "WINNER" => ReadRoundWinner(),
                _ => new AdvancedLogicValue(roundActive)
            },
            AdvancedLogicKind.QueryPlayers or AdvancedLogicKind.QueryNpcs or AdvancedLogicKind.QueryEntities or AdvancedLogicKind.QueryFilter
                or AdvancedLogicKind.QueryInventory or AdvancedLogicKind.Overlap
                when context.Current.Results.TryGetValue(node, out var targets) => targets,
            AdvancedLogicKind.EntityAction when context.Current.Results.TryGetValue(node, out var created) => created,
            AdvancedLogicKind.Timer when context.EventNode == node => context.TimerValue,
            AdvancedLogicKind.Timer => new AdvancedLogicValue(timerStates.TryGetValue(node, out var timer) ? timer.Remaining(tick) : 0d),
            AdvancedLogicKind.Array or AdvancedLogicKind.Dictionary when node.ReadsCollection => EvaluateCollection(context, node, depth + 1),
            AdvancedLogicKind.ModifyVariable or AdvancedLogicKind.Loop or AdvancedLogicKind.CallFunction
                when context.Current.Results.TryGetValue(node, out var value) => value,
            AdvancedLogicKind.Array or AdvancedLogicKind.Dictionary when context.Current.Results.TryGetValue(node, out var result) => result,
            _ => throw new InvalidOperationException($"Value ID {id} has no result in this execution.")
        };
    }

    private AdvancedLogicValue ReadDetector(AdvancedLogicNode node)
    {
        if (!detectorCounts.TryGetValue(node.DetectorId, out var count))
            throw new InvalidOperationException($"Detector ID {node.DetectorId} has no active detector.");
        return node.Operation == "COUNT" ? new AdvancedLogicValue(count) : new AdvancedLogicValue(count > 0);
    }

    private AdvancedLogicValue ReadObjectCollection(string operation, AdvancedLogicValue target)
    {
        if (!readingBeforeEvent)
        {
            if (gameQueries >= MaxGameQueriesPerTick)
                throw new InvalidOperationException("Game query budget reached.");
            gameQueries++;
        }
        var values = new AdvancedLogicCollection(collectionBudget, true);
        foreach (var value in operation == "TAGS" ? World.QueryTags(target) : World.QueryInventory(target))
            values.Evaluate("PUSH", value, default);
        return new AdvancedLogicValue(values);
    }

    private AdvancedLogicValue InvokeAddon(Context context, AdvancedLogicNode node, int depth)
    {
        var operation = node.Addon!;
        var arguments = new object?[node.Arguments.Length];
        for (var index = 0; index < arguments.Length; index++)
        {
            var value = AddonLogicRegistry.RequireType(Read(context, node.Arguments[index], depth + 1), operation.Arguments[index]);
            arguments[index] = value.Type switch
            {
                AdvancedLogicType.Integer => value.Integer,
                AdvancedLogicType.Float => value.Number,
                AdvancedLogicType.Boolean => value.Boolean,
                AdvancedLogicType.String => value.String,
                AdvancedLogicType.Vector2 => value.Vector,
                AdvancedLogicType.Color => value.Color,
                AdvancedLogicType.PlayerRef when value.Player.HasValue && World.IsValid(value) => value.Player.Value.Peer,
                AdvancedLogicType.PlayerRef => throw new InvalidOperationException("Addon argument requires a current player."),
                _ => null
            };
        }
        if (addonInvocations >= MaxAddonInvocationsPerTick) throw new InvalidOperationException("Addon invocation budget reached.");
        addonInvocations++;
        object? result;
        try { result = operation.Callback!(arguments); }
        catch (Exception error) { throw new InvalidOperationException($"Addon operation '{operation.Id}' failed: {error.Message}", error); }
        if (operation.Result != AdvancedLogicType.Array)
            return AddonLogicRegistry.RequireType(AddonLogicRegistry.Scalar(result), operation.Result);
        if (result is not object?[] elements || elements.Length > AdvancedLogicCollection.Limit)
            throw new InvalidOperationException("An addon array query must return an object array within the collection limit.");
        var array = new AdvancedLogicCollection(collectionBudget, true, elements.Length);
        foreach (var element in elements) array.Evaluate("PUSH", AddonLogicRegistry.Scalar(element), default);
        return new AdvancedLogicValue(array);
    }

    private AdvancedLogicValue EvaluateCollection(Context context, AdvancedLogicNode node, int depth)
    {
        var isArray = node.Kind == AdvancedLogicKind.Array;
        if (node.Operation == "CREATE") return new AdvancedLogicValue(new AdvancedLogicCollection(collectionBudget, isArray));
        var collection = Read(context, node.Arguments[0], depth).Collection;
        if (collection.IsArray != isArray)
            throw new InvalidOperationException(isArray ? "Expected an Array." : "Expected a Dictionary.");
        var b = node.Arguments.Length > 1 ? Read(context, node.Arguments[1], depth) : default;
        var c = node.Arguments.Length > 2 ? Read(context, node.Arguments[2], depth) : default;
        return collection.Evaluate(node.Operation, b, c);
    }

    private VariableState? FindVariable(string name) =>
        variables.TryGetValue((AdvancedLogicScope.Local, name), out var local) ? local
        : variables.TryGetValue((AdvancedLogicScope.Event, name), out var eventValue) ? eventValue
        : variables.TryGetValue((AdvancedLogicScope.Round, name), out var round) ? round
        : variables.TryGetValue((AdvancedLogicScope.Map, name), out var map) ? map
        : variables.TryGetValue((AdvancedLogicScope.Player, name), out var player) ? player
        : variables.TryGetValue((AdvancedLogicScope.Entity, name), out var entity) ? entity : null;

    private VariableState GetVariable(Context context, string name, AdvancedLogicScope? scope, AdvancedLogicInput? target = null)
    {
        var variable = scope is AdvancedLogicScope specified
            ? variables.TryGetValue((specified, name), out var explicitVariable) ? explicitVariable : null
            : FindVariable(name);
        if (variable == null || invalid.Contains(variable.Definition))
            throw new InvalidOperationException($"Variable {name} has no valid definition.");
        var node = variable.Definition;
        if (node.Scope is AdvancedLogicScope.Map or AdvancedLogicScope.Round) return variable;
        if (node.Scope is AdvancedLogicScope.Player or AdvancedLogicScope.Entity)
        {
            var expected = node.Scope == AdvancedLogicScope.Player ? AdvancedLogicType.PlayerRef : AdvancedLogicType.EntityRef;
            var owner = target.HasValue ? Read(context, target.Value, 0) : EventTarget(context, expected);
            if (owner.Type != expected || !World.IsValid(owner))
                throw new InvalidOperationException($"Variable {name} requires a valid {expected} target.");
            if (targetVariables.TryGetValue(owner, out var ownedVariables)
                && ownedVariables.TryGetValue(node, out var value)) return value;
            if (ownedVariables?.Count >= MaxScopedVariables) throw new InvalidOperationException("Target variable limit reached.");
            var characters = StringCharacters(node.Initial);
            EnsureTargetVariableCapacity(1, characters);
            if (ownedVariables == null)
            {
                if (targetVariables.Count >= MaxScopedTargets && targetPruneTick != tick) PruneGameState();
                if (targetVariables.Count >= MaxScopedTargets) throw new InvalidOperationException("Map variable target limit reached.");
                targetVariables.Add(owner, ownedVariables = new Dictionary<AdvancedLogicNode, VariableState>());
            }
            ownedVariables.Add(node, value = new VariableState(node, owner));
            targetVariableInstances++;
            targetVariableCharacters += characters;
            return value;
        }
        var storage = node.Scope == AdvancedLogicScope.Event
            ? context.EventVariables ??= new Dictionary<AdvancedLogicNode, VariableState>()
            : context.Current.Locals ??= new Dictionary<AdvancedLogicNode, VariableState>();
        if (storage.TryGetValue(node, out var scopedVariable)) return scopedVariable;
        if (storage.Count >= MaxScopedVariables) throw new InvalidOperationException("Scoped variable limit reached.");
        var initialCharacters = StringCharacters(node.Initial);
        EnsureContextCharacters(context.Characters + initialCharacters);
        ReserveEntry(context);
        storage.Add(node, scopedVariable = new VariableState(node));
        context.Characters += initialCharacters;
        if (node.Scope == AdvancedLogicScope.Local) context.Current.Characters += initialCharacters;
        return scopedVariable;
    }

    private static AdvancedLogicValue EventTarget(Context context, AdvancedLogicType type)
    {
        foreach (var argument in context.EventArguments)
            if (argument.Type == type) return argument;
        return default;
    }

    private void Dispatch(Context context, int id)
    {
        if (readingBeforeEvent && invalidBeforeRoutes.Contains(id))
            throw new InvalidOperationException($"Synchronous execution route {id} contains an invalid node.");
        if (execution.TryGetValue(id, out var receivers)) Push(context, new Frame(receivers, id));
    }

    private static void Push(Context context, Frame frame)
    {
        if (context.Pending.Count >= MaxFrames)
            throw new InvalidOperationException("Execution stack limit reached.");
        context.Pending.Push(frame);
    }

    private void Invalidate(AdvancedLogicNode node, string message)
    {
        invalid.Add(node);
        Report(node, message);
    }

    private void Report(AdvancedLogicNode node, string message, Context? context = null, bool isError = true)
    {
        diagnostics?.Report(tick, node.Source, $"{node.Kind} {node.Operation}", message, context, isError);
        if (logs++ < 8)
            GunsawMultiplayerPlugin.LogInfo($"Advanced Logic tick {tick}, {node.Source} [{node.Kind} {node.Operation}]: "
                + (isError && context != null ? "Error: " : "") + message
                + (context == null || !isError ? "" : $" Event: {context.Source} #{context.Id}"));
    }

    internal void ReportConfiguration(string source, string message, string operation = "Configuration")
    {
        diagnostics?.Report(tick, source, operation, message, null, true);
        if (logs++ < 8)
            GunsawMultiplayerPlugin.LogInfo($"Advanced Logic configuration, tick {tick}, {source} [{operation}]: {message}");
    }

    internal void ObserveActivation(int id)
    {
        if (id >= 0 && observed.Count < MaxNodes) observed.Add(id);
    }
}
