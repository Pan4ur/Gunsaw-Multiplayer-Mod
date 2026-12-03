internal sealed partial class AdvancedLogicRuntime
{
    private const int MaxBeforeOperationsPerTick = 1024;
    private const int MaxBeforeOperationsPerEvent = 128;
    private readonly Dictionary<string, List<AdvancedLogicNode>> beforeListeners = new(StringComparer.Ordinal);
    private readonly HashSet<int> invalidBeforeRoutes = new();
    private int beforeOperations;
    private int beforeEventOperations;
    private bool readingBeforeEvent;
    internal bool HasBeforeItemPickup => beforeListeners.ContainsKey("ITEMPICKUP");
    internal bool HasBeforeDamage => beforeListeners.ContainsKey("DAMAGE");
    internal bool HasBeforeRespawn => beforeListeners.ContainsKey("RESPAWN");
    internal bool HasBeforeDeath => beforeListeners.ContainsKey("DEATH");

    internal bool AllowDeath(AdvancedLogicValue player) =>
        RunBeforeEvent("DEATH", player, default, default, out _);

    internal bool AdjustRespawn(AdvancedLogicValue player, ref UnityEngine.Vector2 position)
    {
        if (!RunBeforeEvent("RESPAWN", player, new AdvancedLogicValue(position), default, out var adjusted))
            return false;
        position = adjusted.Vector;
        return true;
    }

    internal bool AdjustDamage(AdvancedLogicValue player, ref float amount)
    {
        if (!RunBeforeEvent("DAMAGE", player, default, new AdvancedLogicValue((double)amount), out var adjusted))
            return false;
        amount = (float)adjusted.Number;
        return true;
    }

    internal bool AllowItemPickup(AdvancedLogicValue player, AdvancedLogicValue position, AdvancedLogicValue entity, AdvancedLogicValue weapon) =>
        RunBeforeEvent("ITEMPICKUP", player, position, default, out _, [player, position, entity, weapon]);

    private void SpendBeforeOperation()
    {
        if (beforeOperations >= MaxBeforeOperationsPerTick || beforeEventOperations >= MaxBeforeOperationsPerEvent)
            throw new InvalidOperationException("Synchronous event budget reached.");
        beforeOperations++;
        beforeEventOperations++;
    }

    private bool RunBeforeEvent(string operation, AdvancedLogicValue player, AdvancedLogicValue position,
        AdvancedLogicValue amount, out AdvancedLogicValue adjusted, AdvancedLogicValue[]? eventArguments = null)
    {
        adjusted = amount;
        if (operation == "RESPAWN") adjusted = position;
        if (!beforeListeners.TryGetValue(operation, out var handlers)) return true;

        beforeEventOperations = 0;
        var savedReads = reads;
        readingBeforeEvent = true;
        var damage = operation == "DAMAGE";
        AdvancedLogicValue[] arguments = eventArguments ?? (operation == "DEATH" ? [player] : [player, damage ? amount : position]);
        try
        {
            foreach (var handler in handlers)
            {
                if (!execution.ContainsKey(handler.Output) && !invalidBeforeRoutes.Contains(handler.Output)) continue;
                var context = new Context(handler, ++nextExecution, arguments, default);
                var node = handler;
                try
                {
                    SpendBeforeOperation();
                    diagnostics?.Event(tick, context);
                    Dispatch(context, handler.Output);
                    while (context.Pending.Count > 0)
                    {
                        SpendBeforeOperation();
                        var frame = context.Pending.Pop();
                        if (frame.Sequence is int[] steps)
                        {
                            if (frame.Index + 1 < steps.Length) Push(context, new Frame(steps, frame.Index + 1));
                            Dispatch(context, steps[frame.Index]);
                            continue;
                        }
                        var receivers = frame.Receivers!;
                        node = receivers[frame.Index];
                        if (frame.Index + 1 < receivers.Count) Push(context, new Frame(receivers, frame.Route, frame.Index + 1));
                        diagnostics?.Operation(tick, context, node);
                        reads = 0;
                        switch (node.Kind)
                        {
                            case AdvancedLogicKind.EventControl when node.Operation == "CANCEL":
                                return false;
                            case AdvancedLogicKind.EventControl when damage && node.Operation == "SETAMOUNT":
                                var requested = Read(context, node.Arguments[0], 0);
                                var value = (float)requested.Number;
                                if (float.IsNaN(value) || value <= 0 || value > AdvancedPlayerActionPacket.MaxHealthAmount)
                                    throw new InvalidOperationException("Invalid damage amount.");
                                arguments[1] = requested.ConvertTo(AdvancedLogicType.Float);
                                Dispatch(context, node.Output);
                                break;
                            case AdvancedLogicKind.EventControl when operation == "RESPAWN" && node.Operation == "SETPOSITION":
                                var destination = Read(context, node.Arguments[0], 0);
                                var vector = destination.Vector;
                                if (!(Math.Abs(vector.x) <= 100000 && Math.Abs(vector.y) <= 100000))
                                    throw new InvalidOperationException("Invalid respawn position.");
                                arguments[1] = destination;
                                Dispatch(context, node.Output);
                                break;
                            case AdvancedLogicKind.Branch:
                            case AdvancedLogicKind.Switch:
                            case AdvancedLogicKind.Sequence:
                                Execute(context, node, frame.Route);
                                break;
                            default:
                                throw new InvalidOperationException($"{node.Kind} {node.Operation} is unavailable in Before {operation}.");
                        }
                    }
                }
                catch (Exception error) when (error is InvalidOperationException or ArithmeticException)
                {
                    Report(node, error.Message, context);
                    return false;
                }
            }
            if (damage || operation == "RESPAWN") adjusted = arguments[1];
            return true;
        }
        finally
        {
            readingBeforeEvent = false;
            reads = savedReads;
        }
    }
}
