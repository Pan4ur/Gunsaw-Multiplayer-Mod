using System.Diagnostics;
using System.Text;

internal sealed partial class AdvancedLogicRuntime
{
    private const int DiagnosticHistorySize = 32;
    private const int DiagnosticSectionSize = 48;
    private DiagnosticHistory? diagnostics;

    internal bool DiagnosticsEnabled => diagnostics != null;

    internal void SetDiagnostics(bool enabled)
    {
        if (!enabled && DebuggerPaused) ResumeDebugger();
        diagnostics = enabled ? diagnostics ?? new DiagnosticHistory() : null;
    }

    internal string CaptureDiagnostics()
    {
        if (diagnostics == null) return "";
        var result = new StringBuilder(2048);
        var milliseconds = diagnostics.TickDuration * 1000.0 / Stopwatch.Frequency;
        result.AppendLine(FormattableString.Invariant($"Tick {tick}   Map time {gameTime:F2}s   Tick CPU {milliseconds:F3}ms   Operations {operations}"));
        result.AppendLine($"Executions queued {contexts.Count}   Game events queued {gameEvents.Count}   Timers {runningTimers.Count}");
        result.AppendLine($"\nActive executions ({active.Count})");
        foreach (var context in active.Values.Take(DiagnosticSectionSize))
            result.Append('#').Append(context.Id).Append(' ').Append(context.Source)
                .Append("   Frames ").Append(context.Pending.Count).Append("   Resume tick ").Append(context.Resume)
                .Append("   Wait event ").Append(context.WaitingForEvent).AppendLine();
        if (DebuggerPaused && debugger?.Context is Context pausedContext)
            result.AppendLine(DescribeEvent(pausedContext));
        result.AppendLine(DescribeVariables(DebuggerPaused ? debugger?.Context : null));
        AppendHistory(result, "Recent events", diagnostics.Events);
        AppendHistory(result, "Recent errors", diagnostics.Errors);
        AppendHistory(result, "Recent operations", diagnostics.Operations);
        AppendHistory(result, "Recent debug messages", diagnostics.Messages);
        return result.ToString();
    }

    private static void AppendHistory(StringBuilder result, string title, Queue<string> lines)
    {
        result.AppendLine().AppendLine(title);
        foreach (var line in lines.Reverse()) result.AppendLine(line);
    }

    private string DescribeVariables(Context? context)
    {
        var result = new StringBuilder();
        result.AppendLine("\nMap and round variables");
        foreach (var entry in variables.Where(entry => entry.Key.Scope is AdvancedLogicScope.Map or AdvancedLogicScope.Round).Take(DiagnosticSectionSize))
            result.Append(entry.Key.Scope).Append(' ').AppendLine(DescribeVariable(entry.Value));

        AppendTargetVariables(result, "Player variables", AdvancedLogicType.PlayerRef);
        AppendTargetVariables(result, "Entity variables", AdvancedLogicType.EntityRef);

        if (context == null) return result.ToString();
        result.AppendLine("\nEvent and local variables");
        if (context.EventVariables != null)
            foreach (var entry in context.EventVariables.Values.Take(DiagnosticSectionSize))
                result.Append("Event ").AppendLine(DescribeVariable(entry));
        if (context.Current.Locals != null)
            foreach (var entry in context.Current.Locals.Values.Take(DiagnosticSectionSize))
                result.Append("Local ").AppendLine(DescribeVariable(entry));
        return result.ToString();
    }

    private void AppendTargetVariables(StringBuilder result, string title, AdvancedLogicType targetType)
    {
        result.AppendLine().AppendLine(title);
        var remaining = DiagnosticSectionSize;
        foreach (var owner in targetVariables)
        {
            if (owner.Key.Type != targetType) continue;
            foreach (var entry in owner.Value.Values)
            {
                if (remaining-- == 0)
                {
                    result.AppendLine("…");
                    return;
                }
                result.Append(Display(owner.Key)).Append(' ').AppendLine(DescribeVariable(entry));
            }
        }
    }

    private static string DescribeVariable(VariableState state) => $"{state.Definition.Variable} = {Display(state.Value)}";

    private static string DescribeEvent(Context context)
    {
        var parameters = context.EventNode.Parameters;
        var arguments = context.EventArguments.Select((value, index) =>
            index < parameters.Length ? parameters[index].Name + " = " + Display(value) : Display(value));
        return $"#{context.Id} {context.Source} [{context.EventNode.Kind} {context.EventNode.Operation}] ("
            + string.Join(", ", arguments) + ")";
    }

    private static string Display(AdvancedLogicValue value) => TrimDiagnostic(value.ToString(), 160);

    private static string TrimDiagnostic(string text, int limit) =>
        text.Length <= limit ? text : text.Substring(0, limit) + "…";

    private sealed class DiagnosticHistory
    {
        internal readonly Queue<string> Events = new(DiagnosticHistorySize);
        internal readonly Queue<string> Errors = new(DiagnosticHistorySize);
        internal readonly Queue<string> Operations = new(DiagnosticHistorySize);
        internal readonly Queue<string> Messages = new(DiagnosticHistorySize);
        internal long TickDuration;

        internal void Event(long tick, Context context) => Add(Events, $"{tick}: {DescribeEvent(context)}");

        internal void Operation(long tick, Context context, AdvancedLogicNode node) =>
            Add(Operations, $"{tick}: #{context.Id} {node.Source} [{node.Kind} {node.Operation}]");

        internal void Report(long tick, string source, string operation, string message, Context? context, bool isError) =>
            Add(isError ? Errors : Messages, $"{tick}: {source} [{operation}]"
                + (context == null ? "" : $" #{context.Id} {context.Source}") + $": {message}");

        private static void Add(Queue<string> queue, string line)
        {
            if (queue.Count == DiagnosticHistorySize) queue.Dequeue();
            queue.Enqueue(TrimDiagnostic(line, 1024));
        }

        internal void Clear()
        {
            Events.Clear();
            Errors.Clear();
            Operations.Clear();
            Messages.Clear();
            TickDuration = 0;
        }
    }
}
