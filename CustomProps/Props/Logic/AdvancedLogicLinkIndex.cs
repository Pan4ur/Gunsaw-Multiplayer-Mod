internal sealed partial class AdvancedLogicRuntime
{
    private enum LinkKind { Value, Name, Function, Template, Route, CustomEvent, BeforeEvent, GameEvent, CustomInputLimit }

    private readonly Dictionary<(LinkKind Kind, int Id, string? Name), (AdvancedLogicNode First, List<AdvancedLogicNode>? Others)> linkIndex = new();
    private readonly Dictionary<AdvancedLogicNode, (long Order, (LinkKind Kind, int Id, string? Name)[] Keys)> linkNodes = new();
    private readonly HashSet<(LinkKind Kind, int Id, string? Name)> changedLinkKeys = new();
    private readonly HashSet<AdvancedLogicNode> changedLinkNodes = new();
    private readonly HashSet<AdvancedLogicNode> observedPlayerEvents = new();
    private readonly HashSet<AdvancedLogicNode> observedInventoryEvents = new();
    private readonly HashSet<AdvancedLogicNode> observedPlayerChanges = new();
    private readonly HashSet<AdvancedLogicNode> observedVariableEvents = new();
    private long nextLinkOrder;
    private bool linkStarted;

    private void IndexLinkNode(AdvancedLogicNode node)
    {
        var keys = NodeLinkKeys(node).Distinct().ToArray();
        linkNodes.Add(node, (++nextLinkOrder, keys));
        foreach (var key in keys)
        {
            if (!linkIndex.TryGetValue(key, out var group))
                linkIndex.Add(key, (node, null));
            else if (group.Others == null)
                linkIndex[key] = (group.First, [node]);
            else group.Others.Add(node);
        }
        if (linkStarted) changedLinkNodes.Add(node);
    }

    private void RemoveLinkNode(AdvancedLogicNode node)
    {
        var entry = linkNodes[node];
        foreach (var key in entry.Keys)
        {
            var group = linkIndex[key];
            if (group.First != node) group.Others!.Remove(node);
            else if (group.Others is not { Count: > 0 } others) linkIndex.Remove(key);
            else
            {
                var last = others.Count - 1;
                linkIndex[key] = (others[last], last == 0 ? null : others);
                others.RemoveAt(last);
            }
            if (linkStarted) changedLinkKeys.Add(key);
        }
        linkNodes.Remove(node);
        if (linkStarted) changedLinkNodes.Add(node);
        signals.Remove(entry.Order);
        roundVariables.Remove(entry.Order);
        debugger?.Breakpoints.Remove(node);
    }

    private void ClearLinkIndex()
    {
        linkIndex.Clear();
        linkNodes.Clear();
        changedLinkKeys.Clear();
        changedLinkNodes.Clear();
        observedPlayerEvents.Clear();
        observedInventoryEvents.Clear();
        observedPlayerChanges.Clear();
        observedVariableEvents.Clear();
        nextLinkOrder = 0;
        linkStarted = false;
    }

    private static IEnumerable<(LinkKind Kind, int Id, string? Name)> NodeLinkKeys(AdvancedLogicNode node)
    {
        if (node.Input >= 0) yield return (LinkKind.Route, node.Input, null);
        if (node.StopInput >= 0) yield return (LinkKind.Route, node.StopInput, null);
        if (node.ResetInput >= 0) yield return (LinkKind.Route, node.ResetInput, null);
        if (node.Result >= 0) yield return (LinkKind.Value, node.Result, null);
        if (node.IndexResult >= 0) yield return (LinkKind.Value, node.IndexResult, null);
        if (node.KeyResult >= 0) yield return (LinkKind.Value, node.KeyResult, null);
        foreach (var parameter in node.Parameters)
        {
            if (parameter.Result >= 0) yield return (LinkKind.Value, parameter.Result, null);
            if (node.Kind != AdvancedLogicKind.Raycast) yield return (LinkKind.Name, 0, parameter.Name);
        }
        foreach (var argument in node.Arguments)
        {
            if (argument.Reference is int id) yield return (LinkKind.Value, id, null);
            if (argument.Variable is string name) yield return (LinkKind.Name, 0, name);
        }
        if (node.Target is AdvancedLogicInput target)
        {
            if (target.Reference is int id) yield return (LinkKind.Value, id, null);
            if (target.Variable is string name) yield return (LinkKind.Name, 0, name);
        }
        if (node.Variable != null) yield return (LinkKind.Name, 0, node.Variable);
        if (node.VariableEventName != null) yield return (LinkKind.Name, 0, node.VariableEventName);
        if (node.Kind == AdvancedLogicKind.Function && node.FunctionId >= 0) yield return (LinkKind.Function, node.FunctionId, null);
        if (node.Kind == AdvancedLogicKind.EntityTemplate && node.TemplateId >= 0) yield return (LinkKind.Template, node.TemplateId, null);
        if (node.Kind == AdvancedLogicKind.CustomEvent && node.EventId >= 0) yield return (LinkKind.CustomEvent, node.EventId, null);
        if (node.Kind == AdvancedLogicKind.BeforeEvent) yield return (LinkKind.BeforeEvent, 0, node.Operation);
        if (node.Kind == AdvancedLogicKind.CustomInput) yield return (LinkKind.CustomInputLimit, 0, null);
        if (GameLinkKey(node) is { } game) yield return (LinkKind.GameEvent, game.Id, game.Event);
    }

    private static (string Event, int Id)? GameLinkKey(AdvancedLogicNode node) => node.Kind switch
    {
        AdvancedLogicKind.VariableEvent => VariableEventKey(node.Scope, node.VariableEventName!),
        AdvancedLogicKind.EntityEvent => EntityEventKey(node.Operation),
        AdvancedLogicKind.NpcEvent => (node.Operation, -3),
        AdvancedLogicKind.CollisionEvent => (node.Operation, -2),
        AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.RoundEvent => (node.Operation, node.DetectorId),
        AdvancedLogicKind.DetectorEvent when node.DetectorId >= 0 => (node.Operation, node.DetectorId),
        AdvancedLogicKind.CustomInput => (node.Operation, node.ActionId),
        AdvancedLogicKind.HudEvent => (node.Operation, node.HudId),
        AdvancedLogicKind.AddonEvent => (node.Addon?.Id ?? node.Operation, int.MinValue),
        _ => null
    };

    private IReadOnlyList<AdvancedLogicNode> CollectRelinkNodes(out Dictionary<(AdvancedLogicScope Scope, string Name), VariableState> previousVariables)
    {
        previousVariables = new();
        if (!linkStarted)
        {
            linkStarted = true;
            return nodes;
        }
        var pending = new Queue<AdvancedLogicNode>(changedLinkNodes);
        foreach (var key in changedLinkKeys) AddMembers(key);
        while (pending.Count != 0)
        {
            var node = pending.Dequeue();
            if (!linkNodes.TryGetValue(node, out var entry)) continue;
            foreach (var key in entry.Keys)
                if (changedLinkKeys.Add(key)) AddMembers(key);
        }
        void AddMembers((LinkKind Kind, int Id, string? Name) key)
        {
            if (!linkIndex.TryGetValue(key, out var group)) return;
            if (changedLinkNodes.Add(group.First)) pending.Enqueue(group.First);
            if (group.Others == null) return;
            foreach (var member in group.Others)
                if (changedLinkNodes.Add(member)) pending.Enqueue(member);
        }

        foreach (var node in changedLinkNodes)
        {
            invalid.Remove(node);
            observedPlayerEvents.Remove(node);
            observedInventoryEvents.Remove(node);
            observedPlayerChanges.Remove(node);
            observedVariableEvents.Remove(node);
            if (linkNodes.TryGetValue(node, out var entry))
            {
                signals.Remove(entry.Order);
                roundVariables.Remove(entry.Order);
            }
            if (node.Variable is string name && variables.TryGetValue((node.Scope, name), out var variable))
            {
                variables.Remove((node.Scope, name));
                previousVariables.Add((node.Scope, name), variable);
            }
        }
        foreach (var (kind, id, name) in changedLinkKeys)
        {
            switch (kind)
            {
                case LinkKind.Value: values.Remove(id); break;
                case LinkKind.Function: functions.Remove(id); break;
                case LinkKind.Template: entityTemplates.Remove(id); break;
                case LinkKind.Route: execution.Remove(id); invalidBeforeRoutes.Remove(id); break;
                case LinkKind.CustomEvent: listeners.Remove(id); break;
                case LinkKind.BeforeEvent: beforeListeners.Remove(name!); break;
                case LinkKind.GameEvent: gameListeners.Remove((name!, id)); customInputs.Remove((name!, id)); break;
            }
        }
        var affected = changedLinkNodes.Where(registered.Contains).OrderBy(node => linkNodes[node].Order).ToArray();
        changedLinkNodes.Clear();
        changedLinkKeys.Clear();
        return affected;
    }
}
