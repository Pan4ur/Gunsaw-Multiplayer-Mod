using System.Globalization;

internal static class AdvancedLogicCopy
{
    internal static void Remap(IReadOnlyList<(AdvancedLogicKind Kind, AdvancedLogicData Data)> copies,
        IEnumerable<(AdvancedLogicKind Kind, AdvancedLogicData Data)> existing)
    {
        if (copies.Count == 0) return;
        var execution = new HashSet<int>();
        var values = new HashSet<int>();
        var functions = new HashSet<int>();
        var templates = new HashSet<int>();
        var actions = new HashSet<int>();
        var hudIds = new HashSet<int>();
        var soundIds = new HashSet<int>();
        var effectIds = new HashSet<int>();
        var events = new HashSet<int>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var parameterNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (kind, data) in existing.Concat(copies))
        {
            data.TryGetArguments(out var storedArguments);
            execution.Add(data.input);
            if (kind == AdvancedLogicKind.Timer)
            {
                execution.Add(data.stopInput);
                execution.Add(data.resetInput);
            }
            foreach (var output in Outputs(kind, data)) execution.Add(output);
            values.Add(data.result);
            if (kind == AdvancedLogicKind.Raycast && TryRayOutputs(data, out var outputs)) values.UnionWith(outputs);
            if (kind is AdvancedLogicKind.ForEach or AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.BeforeEvent
                or AdvancedLogicKind.CustomInput or AdvancedLogicKind.AddonEvent or AdvancedLogicKind.VariableEvent)
            {
                values.Add(data.indexResult);
                values.Add(data.keyResult);
                if (kind is AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.VariableEvent or AdvancedLogicKind.BeforeEvent)
                    values.Add(data.occupiedResult);
            }
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction) functions.Add(data.functionId);
            if (kind == AdvancedLogicKind.EntityTemplate) templates.Add(data.templateId);
            if (kind == AdvancedLogicKind.CustomInput) actions.Add(data.actionId);
            if (kind is AdvancedLogicKind.Hud or AdvancedLogicKind.HudEvent) hudIds.Add(data.hudId);
            if (kind == AdvancedLogicKind.Sound) soundIds.Add(data.presentationId);
            if (kind == AdvancedLogicKind.Effect) effectIds.Add(data.presentationId);
            if (kind is AdvancedLogicKind.HudEvent or AdvancedLogicKind.Interaction) values.Add(data.indexResult);
            if (kind is AdvancedLogicKind.EntityEvent or AdvancedLogicKind.CollisionEvent or AdvancedLogicKind.NpcEvent) values.Add(data.indexResult);
            if (IsSpawn(kind, data) && TryId(data.a?.Trim() ?? "", out var templateInput)) templates.Add(templateInput);
            if (kind is AdvancedLogicKind.CustomEvent or AdvancedLogicKind.EmitEvent or AdvancedLogicKind.WaitEvent)
                events.Add(data.eventId);
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CustomEvent)
                foreach (var argument in storedArguments)
                {
                    values.Add(argument.result);
                    if (argument.value != null) parameterNames.Add(argument.value.Trim());
                }
            if (kind == AdvancedLogicKind.DetectorEvent)
                parameterNames.UnionWith(["player", "entity", "count", "occupied"]);
            if (kind == AdvancedLogicKind.PlayerEvent)
                parameterNames.UnionWith(["player", "entity", "position", "victim", "amount", "previous", "current", "weapon",
                    "carrier", "grabber", "killer", "cause", "attacker", "bodyPart", "attackerName"]);
            if (kind == AdvancedLogicKind.BeforeEvent)
                parameterNames.UnionWith(["player", "amount", "position", "entity", "weapon"]);
            if (kind == AdvancedLogicKind.VariableEvent)
                parameterNames.UnionWith(["name", "previous", "current", "owner"]);
            if (kind == AdvancedLogicKind.EntityEvent) parameterNames.UnionWith(["entity", "amount"]);
            if (kind == AdvancedLogicKind.CollisionEvent) parameterNames.UnionWith(["entity", "other"]);
            if (kind == AdvancedLogicKind.NpcEvent) parameterNames.UnionWith(["npc", "position"]);
            if (kind == AdvancedLogicKind.CustomInput)
                parameterNames.UnionWith(["player", "action", "value"]);
            if (kind == AdvancedLogicKind.AddonEvent)
                parameterNames.UnionWith(["arg1", "arg2", "arg3"]);
            if (kind == AdvancedLogicKind.HudEvent)
                parameterNames.UnionWith(["player", "element"]);
            if (kind == AdvancedLogicKind.Interaction)
                parameterNames.UnionWith(["player", "position"]);
            if (kind == AdvancedLogicKind.RoundEvent) parameterNames.Add("round");
            if (kind == AdvancedLogicKind.Variable && !string.IsNullOrWhiteSpace(data.a)) names.Add(data.a.Trim());
            IEnumerable<string?> arguments = kind == AdvancedLogicKind.Loop && string.Equals(data.operation?.Trim(), "For", StringComparison.OrdinalIgnoreCase)
                ? (data.a ?? "").Split(',')
                : kind is AdvancedLogicKind.CallFunction or AdvancedLogicKind.EmitEvent ? storedArguments.Select(argument => argument.value)
                : kind == AdvancedLogicKind.Interaction ? new[] { data.c }
                : kind == AdvancedLogicKind.PlayerAction ? new[] { data.a ?? "", data.b, data.c, data.attribution }
                : new[] { data.a ?? "", data.b, data.c };
            if (kind is AdvancedLogicKind.Raycast or AdvancedLogicKind.Overlap) arguments = arguments.Append(data.operation);
            foreach (var argument in arguments.Append(ScopeTarget(data.scope)))
            {
                var text = argument?.Trim();
                if (TryReference(text, out var id)) values.Add(id);
                if (text?.StartsWith("$", StringComparison.Ordinal) == true) names.Add(text.Substring(1));
            }
        }

        var inputs = new HashSet<int>(copies.Select(copy => copy.Data.input).Where(id => id >= 0));
        var eventEmitters = new HashSet<int>();
        foreach (var (kind, data) in copies)
        {
            if (kind == AdvancedLogicKind.EmitEvent && data.eventId >= 0) eventEmitters.Add(data.eventId);
            if (kind != AdvancedLogicKind.Timer) continue;
            if (data.stopInput >= 0) inputs.Add(data.stopInput);
            if (data.resetInput >= 0) inputs.Add(data.resetInput);
        }
        var internalExecutions = new Dictionary<int, int>();
        var internalValues = new Dictionary<int, int>();
        var internalFunctions = new Dictionary<int, int>();
        var internalTemplates = new Dictionary<int, int>();
        var internalActions = new Dictionary<int, int>();
        var internalHudIds = new Dictionary<int, int>();
        var internalSoundIds = new Dictionary<int, int>();
        var internalEffectIds = new Dictionary<int, int>();
        var internalEvents = new Dictionary<int, int>();
        var internalNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var nextExecution = 0;
        var nextValue = 0;
        var nextFunction = 0;
        var nextTemplate = 0;
        var nextAction = 0;
        var nextHud = 0;
        var nextSound = 0;
        var nextEffect = 0;
        var nextEvent = 0;
        foreach (var (kind, data) in copies)
        {
            foreach (var output in Outputs(kind, data))
                if (inputs.Contains(output) && !internalExecutions.ContainsKey(output))
                    internalExecutions.Add(output, Reserve(execution, ref nextExecution));
            void ReserveResult(int id)
            {
                if (id >= 0 && !internalValues.ContainsKey(id)) internalValues.Add(id, Reserve(values, ref nextValue));
            }
            ReserveResult(data.result);
            if (kind == AdvancedLogicKind.EntityTemplate && data.templateId >= 0 && !internalTemplates.ContainsKey(data.templateId))
                internalTemplates.Add(data.templateId, Reserve(templates, ref nextTemplate));
            if (kind == AdvancedLogicKind.CustomInput && data.actionId >= 0 && !internalActions.ContainsKey(data.actionId))
                internalActions.Add(data.actionId, Reserve(actions, ref nextAction));
            if (kind == AdvancedLogicKind.Hud && data.hudId >= 0
                && string.Equals(data.operation?.Trim(), "Create", StringComparison.OrdinalIgnoreCase)
                && !internalHudIds.ContainsKey(data.hudId))
                internalHudIds.Add(data.hudId, Reserve(hudIds, ref nextHud));
            if (data.presentationId >= 0)
            {
                if (kind == AdvancedLogicKind.Sound && string.Equals(data.operation?.Trim(), "Play", StringComparison.OrdinalIgnoreCase)
                    && !internalSoundIds.ContainsKey(data.presentationId))
                    internalSoundIds.Add(data.presentationId, Reserve(soundIds, ref nextSound));
                if (kind == AdvancedLogicKind.Effect && string.Equals(data.operation?.Trim(), "Create", StringComparison.OrdinalIgnoreCase)
                    && !internalEffectIds.ContainsKey(data.presentationId))
                    internalEffectIds.Add(data.presentationId, Reserve(effectIds, ref nextEffect));
            }
            if (kind is AdvancedLogicKind.HudEvent or AdvancedLogicKind.Interaction) ReserveResult(data.indexResult);
            if (kind is AdvancedLogicKind.EntityEvent or AdvancedLogicKind.CollisionEvent or AdvancedLogicKind.NpcEvent) ReserveResult(data.indexResult);
            if (kind == AdvancedLogicKind.Raycast && TryRayOutputs(data, out var outputs))
                foreach (var id in outputs) ReserveResult(id);
            if (kind is AdvancedLogicKind.ForEach or AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.BeforeEvent
                or AdvancedLogicKind.CustomInput or AdvancedLogicKind.AddonEvent or AdvancedLogicKind.VariableEvent)
            {
                ReserveResult(data.indexResult);
                ReserveResult(data.keyResult);
                if (kind is AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.VariableEvent or AdvancedLogicKind.BeforeEvent)
                    ReserveResult(data.occupiedResult);
            }
            if (kind is AdvancedLogicKind.CustomEvent or AdvancedLogicKind.WaitEvent
                && eventEmitters.Contains(data.eventId) && !internalEvents.ContainsKey(data.eventId))
                internalEvents.Add(data.eventId, Reserve(events, ref nextEvent));
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CustomEvent)
            {
                if (kind == AdvancedLogicKind.Function && data.functionId >= 0 && !internalFunctions.ContainsKey(data.functionId))
                    internalFunctions.Add(data.functionId, Reserve(functions, ref nextFunction));
                if (data.TryGetArguments(out var storedArguments))
                    foreach (var argument in storedArguments)
                        ReserveResult(argument.result);
            }
            if (kind != AdvancedLogicKind.Variable || string.IsNullOrWhiteSpace(data.a)) continue;
            var name = data.a.Trim();
            if (internalNames.ContainsKey(name)) continue;
            for (var suffix = 1; ; suffix++)
            {
                var copyName = "_copy" + suffix.ToString(CultureInfo.InvariantCulture);
                var candidate = name.Substring(0, Math.Min(name.Length, 128 - copyName.Length)) + copyName;
                if (!names.Add(candidate)) continue;
                internalNames.Add(name, candidate);
                break;
            }
        }

        string RemapValue(string? original)
        {
            var text = original?.Trim();
            if (TryReference(text, out var id) && internalValues.TryGetValue(id, out var newId))
                return "@" + newId.ToString(CultureInfo.InvariantCulture);
            if (text?.StartsWith("$", StringComparison.Ordinal) == true
                && !parameterNames.Contains(text.Substring(1))
                && internalNames.TryGetValue(text.Substring(1), out var name))
                return "$" + name;
            return original ?? "";
        }

        foreach (var (kind, data) in copies)
        {
            data.input = internalExecutions.TryGetValue(data.input, out var input) ? input : -1;
            if (kind == AdvancedLogicKind.Timer)
            {
                data.stopInput = internalExecutions.TryGetValue(data.stopInput, out var stop) ? stop : -1;
                data.resetInput = internalExecutions.TryGetValue(data.resetInput, out var reset) ? reset : -1;
            }
            if (internalExecutions.TryGetValue(data.output, out var output)) data.output = output;
            if (HasAlternateExecution(kind)
                && internalExecutions.TryGetValue(data.alternate, out var alternate))
                data.alternate = alternate;
            if (internalValues.TryGetValue(data.result, out var result)) data.result = result;
            if (kind == AdvancedLogicKind.EntityTemplate && internalTemplates.TryGetValue(data.templateId, out var template))
                data.templateId = template;
            if (kind == AdvancedLogicKind.CustomInput && internalActions.TryGetValue(data.actionId, out var action))
                data.actionId = action;
            if ((kind is AdvancedLogicKind.Hud or AdvancedLogicKind.HudEvent)
                && internalHudIds.TryGetValue(data.hudId, out var element))
                data.hudId = element;
            if (kind is AdvancedLogicKind.HudEvent or AdvancedLogicKind.Interaction or AdvancedLogicKind.EntityEvent or AdvancedLogicKind.CollisionEvent or AdvancedLogicKind.NpcEvent
                && internalValues.TryGetValue(data.indexResult, out var elementResult))
                data.indexResult = elementResult;
            if (kind == AdvancedLogicKind.Sound && internalSoundIds.TryGetValue(data.presentationId, out var sound))
                data.presentationId = sound;
            if (kind == AdvancedLogicKind.Effect && internalEffectIds.TryGetValue(data.presentationId, out var effect))
                data.presentationId = effect;
            if (IsSpawn(kind, data) && TryId(data.a?.Trim() ?? "", out var sourceTemplate)
                && internalTemplates.TryGetValue(sourceTemplate, out var mappedTemplate))
                data.a = mappedTemplate.ToString(CultureInfo.InvariantCulture);
            if (kind == AdvancedLogicKind.Raycast && TryRayOutputs(data, out var outputs))
                data.rayOutputs = string.Join(", ", outputs.Select(id => internalValues.TryGetValue(id, out var mapped)
                    ? mapped.ToString(CultureInfo.InvariantCulture) : id.ToString(CultureInfo.InvariantCulture)));
            if (kind is AdvancedLogicKind.ForEach or AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.BeforeEvent
                or AdvancedLogicKind.CustomInput or AdvancedLogicKind.AddonEvent or AdvancedLogicKind.VariableEvent)
            {
                if (internalValues.TryGetValue(data.indexResult, out var index)) data.indexResult = index;
                if (internalValues.TryGetValue(data.keyResult, out var key)) data.keyResult = key;
                if ((kind is AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.PlayerEvent or AdvancedLogicKind.VariableEvent or AdvancedLogicKind.BeforeEvent)
                    && internalValues.TryGetValue(data.occupiedResult, out var occupied))
                    data.occupiedResult = occupied;
            }
            if (kind is AdvancedLogicKind.CustomEvent or AdvancedLogicKind.EmitEvent or AdvancedLogicKind.WaitEvent)
            {
                if (internalEvents.TryGetValue(data.eventId, out var eventId)) data.eventId = eventId;
                else if (kind == AdvancedLogicKind.CustomEvent) data.eventId = -1;
            }
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction or AdvancedLogicKind.CustomEvent or AdvancedLogicKind.EmitEvent)
            {
                if (internalFunctions.TryGetValue(data.functionId, out var function)) data.functionId = function;
                if (!data.TryGetArguments(out var storedArguments)) continue;
                foreach (var argument in storedArguments)
                {
                    if (kind is AdvancedLogicKind.CallFunction or AdvancedLogicKind.EmitEvent) argument.value = RemapValue(argument.value);
                    else if (internalValues.TryGetValue(argument.result, out var argumentId)) argument.result = argumentId;
                }
                data.Arguments = storedArguments;
                continue;
            }
            if (kind == AdvancedLogicKind.Switch && data.TryGetArguments(out var cases))
            {
                foreach (var entry in cases)
                    if (internalExecutions.TryGetValue(entry.result, out var mapped)) entry.result = mapped;
                data.Arguments = cases;
            }
            if (kind == AdvancedLogicKind.Sequence)
            {
                if (data.a != null)
                    data.a = string.Join(", ", data.a.Split(',').Select(step =>
                        TryId(step.Trim(), out var id) && internalExecutions.TryGetValue(id, out var mapped)
                            ? mapped.ToString(CultureInfo.InvariantCulture) : step.Trim()));
                continue;
            }
            if (kind == AdvancedLogicKind.Interaction)
            {
                data.c = RemapValue(data.c);
                continue;
            }
            if (kind is (AdvancedLogicKind.Variable or AdvancedLogicKind.VariableEvent) && data.a != null
                && internalNames.TryGetValue(data.a.Trim(), out var variable))
                data.a = variable;
            else if (kind == AdvancedLogicKind.Loop && string.Equals(data.operation?.Trim(), "For", StringComparison.OrdinalIgnoreCase))
                data.a = string.Join(", ", (data.a ?? "").Split(',').Select(RemapValue).Select(arg => arg.Trim()));
            else if ((kind is AdvancedLogicKind.GetVariable or AdvancedLogicKind.SetVariable or AdvancedLogicKind.ModifyVariable)
                && data.a?.Trim() is { Length: >= 2 } name && name[0] == '"' && name[name.Length - 1] == '"'
                && internalNames.TryGetValue(name.Substring(1, name.Length - 2), out variable))
                data.a = "\"" + variable + "\"";
            else data.a = RemapValue(data.a);
            if (kind != AdvancedLogicKind.Debug) data.b = RemapValue(data.b);
            data.c = RemapValue(data.c);
            if (kind == AdvancedLogicKind.PlayerAction) data.attribution = RemapValue(data.attribution);
            if (kind is AdvancedLogicKind.Raycast or AdvancedLogicKind.Overlap) data.operation = RemapValue(data.operation);
            if (ScopeTarget(data.scope) is string target)
            {
                var separator = data.scope.Trim().IndexOfAny([' ', '\t']);
                data.scope = data.scope.Trim().Substring(0, separator) + " " + RemapValue(target);
            }
        }
    }

    private static bool IsSpawn(AdvancedLogicKind kind, AdvancedLogicData data) =>
        kind == AdvancedLogicKind.EntityAction && string.Equals(data.operation?.Trim(), "Spawn", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<int> Outputs(AdvancedLogicKind kind, AdvancedLogicData data)
    {
        yield return data.output;
        if (HasAlternateExecution(kind)) yield return data.alternate;
        if (kind == AdvancedLogicKind.Switch && data.TryGetArguments(out var cases))
            foreach (var entry in cases) yield return entry.result;
        if (kind != AdvancedLogicKind.Sequence || data.a == null) yield break;
        foreach (var step in data.a.Split(','))
            if (TryId(step.Trim(), out var id)) yield return id;
    }

    internal static bool HasAlternateExecution(AdvancedLogicKind kind) =>
        kind is AdvancedLogicKind.Branch or AdvancedLogicKind.Loop or AdvancedLogicKind.ForEach or AdvancedLogicKind.ModifyVariable
            or AdvancedLogicKind.WaitUntil or AdvancedLogicKind.CallFunction or AdvancedLogicKind.Timer or AdvancedLogicKind.WaitEvent
            or AdvancedLogicKind.TeleportPlayer or AdvancedLogicKind.PlayerAction or AdvancedLogicKind.RoundAction
            or AdvancedLogicKind.PhysicsAction or AdvancedLogicKind.NpcAction or AdvancedLogicKind.EntityAction
            or AdvancedLogicKind.PropAction or AdvancedLogicKind.PlayerModel or AdvancedLogicKind.SetProperty or AdvancedLogicKind.QueryFilter or AdvancedLogicKind.Hud
            or AdvancedLogicKind.Camera or AdvancedLogicKind.Sound or AdvancedLogicKind.Effect or AdvancedLogicKind.GameAction
            or AdvancedLogicKind.AddonAction or AdvancedLogicKind.AddonQuery or AdvancedLogicKind.Random;

    internal static bool TryRayOutputs(AdvancedLogicData data, out int[] outputs)
    {
        try { outputs = AdvancedLogicNode.RayOutputIds(data.rayOutputs); return true; }
        catch (InvalidOperationException) { outputs = []; return false; }
    }

    private static string? ScopeTarget(string? scope)
    {
        var text = scope?.Trim() ?? "";
        var separator = text.IndexOfAny([' ', '\t']);
        return separator >= 0 ? text.Substring(separator + 1) : null;
    }

    private static int Reserve(HashSet<int> used, ref int next)
    {
        while (!used.Add(next)) next++;
        return next++;
    }

    private static bool TryReference(string? input, out int id)
    {
        id = -1;
        return input?.StartsWith("@", StringComparison.Ordinal) == true && TryId(input.Substring(1), out id);
    }

    private static bool TryId(string text, out int id) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id);
}
