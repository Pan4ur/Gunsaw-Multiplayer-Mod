internal sealed partial class AdvancedLogicRuntime
{
    private LocalDebugger? debugger;

    internal bool DebuggerEnabled => debugger?.Enabled == true;
    internal bool DebuggerPaused => debugger?.Paused == true;
    internal string DebuggerLocation => debugger?.Point is AdvancedLogicNode node && debugger.Context is Context context
        ? $"{(debugger.BeforePoint ? "Before" : "After")} #{context.Id} {node.Source} [{node.Kind} {node.Operation}]" : "";

    internal void EnableDebugger(bool stopAtFirst)
    {
        debugger = new LocalDebugger { StopBeforeNext = stopAtFirst };
        if (stopAtFirst) SetDiagnostics(true);
    }

    internal void DisableDebugger()
    {
        if (debugger == null) return;
        ResumeDebugger();
        debugger.Enabled = false;
        debugger.Breakpoints.Clear();
    }

    internal void PauseDebugger()
    {
        if (!DebuggerEnabled || debugger!.Paused) return;
        debugger.Paused = true;
        debugger.Point = null;
        debugger.Context = null;
    }

    internal void ResumeDebugger(bool oneOperation = false)
    {
        if (debugger == null) return;
        debugger.Paused = false;
        debugger.SingleStep = oneOperation;
        debugger.StopBeforeNext = false;
    }

    internal IEnumerable<AdvancedLogicNode> SearchBreakpointNodes(string filter, int limit) =>
        nodes.Where(node => !invalid.Contains(node) && execution.TryGetValue(node.Input, out var receivers) && receivers.Contains(node)
            && (node.Source.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                node.Operation.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)).Take(limit);

    internal bool IsBreakpoint(AdvancedLogicNode node) => debugger?.Breakpoints.Contains(node) == true;

    internal void ToggleBreakpoint(AdvancedLogicNode node)
    {
        if (!DebuggerEnabled || !registered.Contains(node)) return;
        if (!debugger!.Breakpoints.Remove(node) && debugger.Breakpoints.Count < 64)
            debugger.Breakpoints.Add(node);
    }

    private AdvancedLogicNode? NextDebugOperation(Context context)
    {
        var frame = context.Pending.Peek();
        if (frame.Receivers == null) return null;
        var candidate = frame.Receivers[frame.Index];
        return registered.Contains(candidate) && !invalid.Contains(candidate) ? candidate : null;
    }

    private static void DeferDebugSignals(LocalDebugger state, HashSet<int> incoming)
    {
        foreach (var signal in incoming)
        {
            if (state.DeferredSignals.Count >= MaxGameEvents) break;
            state.DeferredSignals.Add(signal);
        }
    }

    private void BreakAt(LocalDebugger state, Context context, AdvancedLogicNode node, bool before)
    {
        state.Paused = true;
        state.SingleStep = false;
        state.StopBeforeNext = false;
        state.OpenTick = true;
        state.Context = context;
        state.Point = node;
        state.BeforePoint = before;
        if (before) state.Suspended = context;
        if (!DiagnosticsEnabled) SetDiagnostics(true);
    }

    private sealed class LocalDebugger
    {
        internal readonly HashSet<AdvancedLogicNode> Breakpoints = new();
        internal readonly HashSet<int> DeferredSignals = new();
        internal bool Enabled = true;
        internal bool Paused;
        internal bool SingleStep;
        internal bool StopBeforeNext;
        internal bool OpenTick;
        internal bool BeforePoint;
        internal AdvancedLogicNode? Point;
        internal Context? Context;
        internal Context? Suspended;
    }
}
