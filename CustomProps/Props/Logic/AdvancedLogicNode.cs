using System.Globalization;
using System.Text;
using GunsawMultiplayer;
using UnityEngine;

internal enum AdvancedLogicKind
{
    MapLoaded, Constant, Variable, GetVariable, SetVariable, ModifyVariable,
    Math, Compare, Boolean, Convert, Branch, Sequence, Sleep,
    EmitSignal, OnSignal, ReadSignal, SignalToBoolean, ExecutionToSignal, BooleanToSignal, Debug,
    Loop, Break, Continue, WaitUntil, GetExecution, CancelExecution, GetTick, GetGameTime, GetDeltaTime,
    Function, CallFunction, Return, Array, Dictionary, ForEach, CustomEvent, EmitEvent, Timer, Switch, WaitEvent,
    DetectorEvent, DetectorState, GameProperty, IsValid, QueryPlayers, TeleportPlayer, ResetRoundVariables, QueryNpcs,
    PlayerAction, QueryInventory, PlayerEvent, RoundAction, RoundEvent, RoundState, Raycast, Overlap, PhysicsAction, NpcAction,
    EntityTemplate, EntityAction, CustomInput, Hud, HudEvent, Camera, Sound, Effect, GameAction,
    AddonProperty, AddonAction, AddonQuery, AddonEvent, Interaction, BeforeEvent, EventControl, QueryEntities, PropAction,
    SetProperty = 77, EntityEvent, VariableEvent, CollisionEvent, MapStarted, NpcEvent, QueryFilter,
    Select, Random, Vector, String, Color
}

internal enum AdvancedLogicScope { Map, Local, Event, Round, Player, Entity }

[Serializable]
internal sealed class AdvancedLogicArgument
{
    public string value = "";
    public string type = "Integer";
    public int result = -1;
}

[Serializable]
internal sealed class AdvancedLogicData
{
    internal const int CurrentVersion = 1;
    public int version = CurrentVersion;
    public int input = -1;
    public int output = -1;
    public int alternate = -1;
    public int result = -1;
    public string operation = "";
    public string a = "";
    public string b = "";
    public string c = "";
    public string attribution = "";
    public string scope = "";
    public int functionId = -1;
    public string argumentData = "";
    public int indexResult = -1;
    public int keyResult = -1;
    public int eventId = -1;
    public int stopInput = -1;
    public int resetInput = -1;
    public int detectorId = -1;
    public int occupiedResult = -1;
    public string rayOutputs = "";
    public int templateId = -1;
    public int actionId = -1;
    public int hudId = -1;
    public string hudKind = "Text";
    public string hudAudience = "All";
    public string hudAnchor = "TopLeft";
    public string hudPosition = "16,16";
    public string hudSize = "240,36";
    public string hudColor = "#FFFFFF";
    public string hudOpacity = "1";
    public int hudFontSize = 16;
    public int presentationId = -1;
    public string presentationAsset = "";
    public string soundMode = "2D";
    public string? cameraDuration;
    public string? cameraCurve;
    public string addonId = "";
    public bool interactionEnabled = true;
    public float interactionRadius = 1.25f;
    public int interactionCooldown;
    public bool interactionVisible = true;
    public string interactionColor = "#FF9939";
    public string interactionCooldownColor = "";

    [NonSerialized] private AdvancedLogicArgument[]? arguments;

    internal AdvancedLogicArgument[] Arguments
    {
        get => arguments ??= DecodeArguments(argumentData);
        set
        {
            argumentData = string.Join("\n", value.Select(argument => string.Join("|", argument.type,
                argument.result.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(Encoding.UTF8.GetBytes(argument.value ?? "")))));
            arguments = value;
        }
    }

    internal bool TryGetArguments(out AdvancedLogicArgument[] parsed)
    {
        try { parsed = Arguments; return true; }
        catch (InvalidOperationException) { parsed = []; return false; }
    }

    internal void RestoreArguments(string? encoded)
    {
        argumentData = encoded ?? "";
        arguments = null;
    }

    private static AdvancedLogicArgument[] DecodeArguments(string? source)
    {
        if (source == null || source.Length == 0) return [];
        if (source.Length > 1024 * 1024) throw new InvalidOperationException("Argument list exceeds its storage limit.");
        var records = source.Split('\n');
        if (records.Length > AdvancedLogicNode.MaxArguments)
            throw new InvalidOperationException($"Use at most {AdvancedLogicNode.MaxArguments} valid arguments.");
        try
        {
            return Array.ConvertAll(records, record =>
            {
                var cells = record.Split('|');
                if (cells.Length != 3 || !int.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
                    throw new FormatException();
                return new AdvancedLogicArgument
                {
                    type = cells[0],
                    result = result,
                    value = Encoding.UTF8.GetString(Convert.FromBase64String(cells[2]))
                };
            });
        }
        catch (FormatException) { throw new InvalidOperationException("Invalid stored argument list."); }
    }
}

internal readonly struct AdvancedLogicParameter
{
    internal readonly string Name;
    internal readonly AdvancedLogicType Type;
    internal readonly int Result;

    internal AdvancedLogicParameter(string name, AdvancedLogicType type, int result)
    {
        Name = name;
        Type = type;
        Result = AdvancedLogicNode.CheckId(result);
    }

    internal AdvancedLogicParameter(AdvancedLogicArgument argument)
    {
        Name = AdvancedLogicInput.Name(argument.value?.Trim());
        Type = AdvancedLogicValue.ParseType(argument.type?.Trim() ?? "");
        Result = AdvancedLogicNode.CheckId(argument.result);
    }
}

internal sealed class AdvancedLogicNode
{
    internal const int MaxArguments = 32;
    internal readonly string Source;
    internal readonly AdvancedLogicKind Kind;
    internal readonly int Input;
    internal readonly int Output;
    internal readonly int Alternate;
    internal readonly int Result;
    internal readonly string Operation;
    internal readonly AdvancedLogicInput[] Arguments;
    internal readonly int[] Steps;
    internal readonly AdvancedLogicType Type;
    internal readonly string? Variable;
    internal readonly AdvancedLogicValue Initial;
    internal readonly AdvancedLogicScope Scope;
    internal readonly int FunctionId;
    internal readonly string? DisplayName;
    internal readonly AdvancedLogicParameter[] Parameters = [];
    internal readonly int IndexResult = -1;
    internal readonly int KeyResult = -1;
    internal readonly int EventId = -1;
    internal readonly int StopInput = -1;
    internal readonly int ResetInput = -1;
    internal readonly Dictionary<AdvancedLogicValue, int>? Cases;
    internal readonly int DetectorId = -1;
    internal readonly AdvancedLogicInput? Target;
    internal readonly AdvancedPlayerOperation PlayerOperation;
    private readonly AdvancedLogicGameOperations.Definition? gameOperation;
    internal readonly int TemplateId = -1;
    internal readonly string? Prefab;
    internal readonly string? SpawnTeam;
    internal readonly int ActionId = -1;
    internal readonly KeyCode InputKey;
    internal readonly KeyCode NegativeInputKey;
    internal readonly int HudId = -1;
    internal readonly AdvancedHudAudience HudAudience;
    internal readonly AdvancedLogicHudStyle HudStyle;
    internal readonly int PresentationId = -1;
    internal readonly uint PresentationAssetId;
    internal readonly float CameraDuration;
    internal readonly CameraCurve CameraCurve;
    internal readonly byte PresentationFlags;
    internal readonly AddonLogicOperation? Addon;
    internal readonly string? InteractionPrompt;
    internal readonly string? InteractionTeam;
    internal readonly float InteractionRadius;
    internal readonly int InteractionCooldown;
    internal readonly bool InteractionEnabled;
    internal readonly string? DebugFormat;
    internal readonly AdvancedLogicGameProperties.Property GameProperty;
    internal readonly string? VariableEventName;
    internal static bool IsMapInputKey(KeyCode key) => key is >= KeyCode.A and <= KeyCode.Z
        or >= KeyCode.Alpha0 and <= KeyCode.Alpha9 or >= KeyCode.Keypad0 and <= KeyCode.Keypad9
        or >= KeyCode.F1 and <= KeyCode.F12 or KeyCode.Comma or KeyCode.Period or KeyCode.Minus or KeyCode.Equals;

    private static KeyCode ParseInputKey(string? text) =>
        Enum.TryParse<KeyCode>(text?.Trim(), true, out var key) && IsMapInputKey(key) ? key
            : throw new InvalidOperationException("Choose a letter, digit, function key or supported punctuation key.");
    internal bool IsCollection => Kind is AdvancedLogicKind.Array or AdvancedLogicKind.Dictionary;
    internal bool ReadsCollection => Operation is "GET" or "LENGTH" or "CONTAINS" or "INDEXOF" or "GETORDEFAULT" or "CONTAINSKEY" or "COUNT";

    internal static bool HasTransitionSettings(AdvancedLogicKind kind, string operation) =>
        kind == AdvancedLogicKind.Camera && operation.StartsWith("SMOOTH", StringComparison.Ordinal)
        || kind == AdvancedLogicKind.NpcAction && operation is "LOOKATSMOOTH" or "LOOKATANGLESMOOTH";

    internal AdvancedLogicNode(string source, AdvancedLogicKind kind, AdvancedLogicData data)
    {
        Source = source;
        if (data.version is < 0 or > AdvancedLogicData.CurrentVersion)
            throw new InvalidOperationException("Unsupported Advanced Logic configuration version.");
        Kind = kind;
        Operation = AdvancedLogicGameOperations.NormalizeOperation(kind, data.operation);
        if (AdvancedLogicGameOperations.TryGetFamily(kind, out _))
        {
            if (!AdvancedLogicGameOperations.TryGet(kind, Operation, out var registered))
                throw new InvalidOperationException("Unknown operation: " + Operation);
            gameOperation = registered;
        }
        if (kind is AdvancedLogicKind.GameProperty or AdvancedLogicKind.SetProperty)
            GameProperty = AdvancedLogicGameProperties.Require(Operation, kind == AdvancedLogicKind.SetProperty);
        if (kind == AdvancedLogicKind.SetProperty && GameProperty.Write == AdvancedLogicGameProperties.WriteMode.OwnerCommand)
            PlayerOperation = AdvancedPlayerOperation.SetModifier;
        var addonKind = kind switch
        {
            AdvancedLogicKind.AddonProperty => AddonLogicKind.Property,
            AdvancedLogicKind.AddonAction => AddonLogicKind.Action,
            AdvancedLogicKind.AddonQuery => AddonLogicKind.Query,
            AdvancedLogicKind.AddonEvent => AddonLogicKind.Event,
            _ => (AddonLogicKind?)null
        };
        if (addonKind.HasValue) Addon = AddonLogicRegistry.Require(data.addonId, addonKind.Value);
        Input = kind is AdvancedLogicKind.SetVariable or AdvancedLogicKind.ModifyVariable or AdvancedLogicKind.Branch
            or AdvancedLogicKind.Sequence or AdvancedLogicKind.Sleep or AdvancedLogicKind.EmitSignal or AdvancedLogicKind.Debug
            or AdvancedLogicKind.ExecutionToSignal or AdvancedLogicKind.BooleanToSignal or AdvancedLogicKind.Loop
            or AdvancedLogicKind.Break or AdvancedLogicKind.Continue or AdvancedLogicKind.WaitUntil or AdvancedLogicKind.CancelExecution
            or AdvancedLogicKind.CallFunction or AdvancedLogicKind.Return or AdvancedLogicKind.ForEach
            or AdvancedLogicKind.EmitEvent or AdvancedLogicKind.Timer or AdvancedLogicKind.Switch or AdvancedLogicKind.WaitEvent
            or AdvancedLogicKind.QueryPlayers or AdvancedLogicKind.QueryNpcs or AdvancedLogicKind.TeleportPlayer or AdvancedLogicKind.ResetRoundVariables
            or AdvancedLogicKind.PlayerAction or AdvancedLogicKind.QueryInventory or AdvancedLogicKind.RoundAction
            or AdvancedLogicKind.Raycast or AdvancedLogicKind.Overlap or AdvancedLogicKind.PhysicsAction or AdvancedLogicKind.NpcAction
            or AdvancedLogicKind.EntityAction or AdvancedLogicKind.Hud or AdvancedLogicKind.Camera or AdvancedLogicKind.Sound
            or AdvancedLogicKind.Effect or AdvancedLogicKind.GameAction or AdvancedLogicKind.AddonAction or AdvancedLogicKind.AddonQuery
            or AdvancedLogicKind.EventControl or AdvancedLogicKind.QueryEntities or AdvancedLogicKind.QueryFilter or AdvancedLogicKind.PropAction
            or AdvancedLogicKind.SetProperty or AdvancedLogicKind.Random
            || IsCollection && !ReadsCollection
            ? CheckId(data.input) : -1;
        Result = kind is AdvancedLogicKind.Constant or AdvancedLogicKind.Variable or AdvancedLogicKind.GetVariable
            or AdvancedLogicKind.ModifyVariable or AdvancedLogicKind.Math or AdvancedLogicKind.Compare or AdvancedLogicKind.Boolean
            or AdvancedLogicKind.Convert or AdvancedLogicKind.ReadSignal or AdvancedLogicKind.SignalToBoolean or AdvancedLogicKind.Loop
            or AdvancedLogicKind.GetExecution or AdvancedLogicKind.GetTick or AdvancedLogicKind.GetGameTime or AdvancedLogicKind.GetDeltaTime
            or AdvancedLogicKind.CallFunction or AdvancedLogicKind.ForEach or AdvancedLogicKind.Timer || IsCollection
            || kind is AdvancedLogicKind.DetectorState or AdvancedLogicKind.IsValid
                or AdvancedLogicKind.RoundState
            || gameOperation?.HasResult == true
            || kind is AdvancedLogicKind.AddonProperty or AdvancedLogicKind.AddonQuery
            ? CheckId(data.result) : -1;
        Output = CheckId(data.output);
        Alternate = CheckId(data.alternate);
        if (kind == AdvancedLogicKind.ForEach)
        {
            IndexResult = CheckId(data.indexResult);
            KeyResult = CheckId(data.keyResult);
        }
        if (kind == AdvancedLogicKind.Timer)
        {
            StopInput = CheckId(data.stopInput);
            ResetInput = CheckId(data.resetInput);
            if ((Input >= 0 && (Input == StopInput || Input == ResetInput)) || (StopInput >= 0 && StopInput == ResetInput))
                throw new InvalidOperationException("Timer inputs must have distinct Execution IDs.");
        }
        var (choices, count) = kind switch
        {
            AdvancedLogicKind.Math => ("ADD SUBTRACT MULTIPLY DIVIDE MODULO POWER SQUAREROOT MIN MAX CLAMP ABS NEGATE SIGN FLOOR CEIL ROUND SIN COS TAN ASIN ACOS ATAN ATAN2 LERP AND OR XOR NOT LEFTSHIFT RIGHTSHIFT", AdvancedLogicOperations.MathArgumentCount(Operation)),
            AdvancedLogicKind.Compare => ("EQUAL NOTEQUAL GREATER GREATEROREQUAL LESS LESSOREQUAL APPROXIMATELYEQUAL", 2),
            AdvancedLogicKind.Boolean => ("AND OR XOR NOT NAND NOR XNOR", Operation == "NOT" ? 1 : 2),
            AdvancedLogicKind.ModifyVariable => ("SET ADD SUBTRACT MULTIPLY DIVIDE MODULO TOGGLE MIN MAX RESET COMPAREEXCHANGE",
                Operation switch { "RESET" or "TOGGLE" => 1, "COMPAREEXCHANGE" => 3, _ => 2 }),
            AdvancedLogicKind.OnSignal => ("EVERYHIGHTICK RISINGEDGE FALLINGEDGE ANYCHANGE", 0),
            AdvancedLogicKind.DetectorEvent => ("ENTER LEAVE", 0),
            AdvancedLogicKind.PlayerEvent => ("JOINED LEFT SPAWNED RESPAWNED DIED KILLED DAMAGED HEALED UNCONSCIOUS RECOVERED SPECIESCHANGED TEAMCHANGED VEHICLEENTERED VEHICLEEXITED WEAPONCHANGED WEAPONFIRED WEAPONRELOADED WEAPONPICKEDUP WEAPONDROPPED WEAPONHIT ITEMADDED ITEMREMOVED CARRIED DROPPED GRABBED RELEASED", 0),
            AdvancedLogicKind.EntityEvent => ("SPAWNED DESTROYED DAMAGED HEALED ACTIVATED", 0),
            AdvancedLogicKind.CollisionEvent => ("ENTER EXIT", 0),
            AdvancedLogicKind.NpcEvent => ("SPAWNED DAMAGED KILLED DESTROYED", 0),
            AdvancedLogicKind.BeforeEvent => ("DAMAGE DEATH RESPAWN ITEMPICKUP INTERACTION", 0),
            AdvancedLogicKind.EventControl => ("CANCEL SETAMOUNT SETPOSITION", Operation == "CANCEL" ? 0 : 1),
            AdvancedLogicKind.CustomInput => ("PRESSED RELEASED HELD AXIS", 0),
            AdvancedLogicKind.HudEvent => ("CLICK", 0),
            AdvancedLogicKind.RoundEvent => ("STARTED ENDED RESTARTED", 0),
            AdvancedLogicKind.RoundState => ("NUMBER ISACTIVE TIMEREMAINING HASRESULT WINNER", 0),
            AdvancedLogicKind.DetectorState => ("COUNT ISOCCUPIED", 0),
            AdvancedLogicKind.EntityTemplate => ("CRATE NPC", 0),
            AdvancedLogicKind.IsValid => ("", 1),
            AdvancedLogicKind.Loop => ("REPEAT FOR WHILE FOREVER", Operation == "FOREVER" ? 0 : Operation == "FOR" ? 3 : 1),
            AdvancedLogicKind.Array => ("CREATE GET SET PUSH POP INSERT REMOVEAT REMOVEVALUE CLEAR LENGTH CONTAINS INDEXOF SORT REVERSE SHUFFLE COPY SLICE", Operation switch
            {
                "CREATE" => 0,
                "SET" or "INSERT" or "SLICE" => 3,
                "GET" or "PUSH" or "REMOVEAT" or "REMOVEVALUE" or "CONTAINS" or "INDEXOF" => 2,
                _ => 1
            }),
            AdvancedLogicKind.Dictionary => ("CREATE GET GETORDEFAULT SET REMOVE CLEAR CONTAINSKEY KEYS VALUES COUNT COPY", Operation switch
            {
                "CREATE" => 0,
                "GETORDEFAULT" or "SET" => 3,
                "GET" or "REMOVE" or "CONTAINSKEY" => 2,
                _ => 1
            }),
            AdvancedLogicKind.Debug => (" VALUE FORMAT CONTEXT VARIABLES", Operation is "CONTEXT" or "VARIABLES" ? 0 : 1),
            AdvancedLogicKind.Convert or AdvancedLogicKind.GetVariable or AdvancedLogicKind.Branch or AdvancedLogicKind.Sleep
                or AdvancedLogicKind.BooleanToSignal or AdvancedLogicKind.CancelExecution or AdvancedLogicKind.Return
                or AdvancedLogicKind.ForEach or AdvancedLogicKind.Timer or AdvancedLogicKind.Switch or AdvancedLogicKind.WaitEvent => ("", 1),
            AdvancedLogicKind.SetVariable or AdvancedLogicKind.WaitUntil => ("", 2),
            _ => ("", 0)
        };
        if (choices.Length != 0 && !choices.Split(' ').Contains(Operation))
            throw new InvalidOperationException("Unknown operation: " + Operation);
        if (gameOperation is { } registeredOperation) count = AdvancedLogicGameOperations.ArgumentCount(kind, registeredOperation, data);
        if (kind == AdvancedLogicKind.PlayerAction)
            PlayerOperation = (AdvancedPlayerOperation)Enum.Parse(typeof(AdvancedPlayerOperation), gameOperation!.Name);
        if (kind == AdvancedLogicKind.TeleportPlayer) PlayerOperation = AdvancedPlayerOperation.Teleport;

        if (Addon is { Kind: not AddonLogicKind.Event }) count = Addon.Arguments.Length;
        Arguments = new AdvancedLogicInput[count];
        if (kind == AdvancedLogicKind.Loop && Operation == "FOR")
        {
            var range = data.a?.Split(',');
            if (range == null || range.Length != 3)
                throw new InvalidOperationException("For requires start, end and step separated by commas.");
            for (var index = 0; index < count; index++) Arguments[index] = AdvancedLogicInput.Parse(range[index]);
        }
        else
        {
            if (count > 0) Arguments[0] = ParseArgument(data.a, 0);
            if (count > 1) Arguments[1] = ParseArgument(PlayerOperation == AdvancedPlayerOperation.Kill ? data.attribution : data.b, 1);
            if (count > 2 && kind != AdvancedLogicKind.Overlap)
                Arguments[2] = ParseArgument(PlayerOperation == AdvancedPlayerOperation.Damage ? data.attribution : data.c, 2);
            if (kind is AdvancedLogicKind.Raycast or AdvancedLogicKind.Overlap)
                Arguments[count - 1] = ParseArgument(string.IsNullOrWhiteSpace(data.operation)
                    ? UnityEngine.Physics2D.DefaultRaycastLayers.ToString(CultureInfo.InvariantCulture) : data.operation, count - 1);
        }

        if (kind == AdvancedLogicKind.Debug && Operation == "FORMAT")
        {
            DebugFormat = data.b ?? "";
            if (DebugFormat.Length > 256)
                throw new InvalidOperationException("Debug format exceeds 256 characters.");
        }
        if (kind == AdvancedLogicKind.Interaction)
        {
            InteractionPrompt = data.a?.Trim() ?? "";
            InteractionTeam = data.b?.Trim() ?? "";
            if (InteractionPrompt.Length is 0 or > 96 || InteractionPrompt.Any(char.IsControl)
                || InteractionTeam.Length > 64 || InteractionTeam.Any(char.IsControl))
                throw new InvalidOperationException("Use a single-line interaction prompt and optional team name.");
            if (!(data.interactionRadius is >= 0.1f and <= 32) || data.interactionCooldown is < -1 or > 3600)
                throw new InvalidOperationException("Interaction radius must be 0.1–32 and cooldown -1 or 0–3600 seconds.");
            InteractionRadius = data.interactionRadius;
            InteractionCooldown = data.interactionCooldown;
            InteractionEnabled = data.interactionEnabled;
            Arguments = [AdvancedLogicInput.Parse(string.IsNullOrWhiteSpace(data.c) ? "true" : data.c)];
            Parameters = [new("player", AdvancedLogicType.PlayerRef, data.result),
                new("position", AdvancedLogicType.Vector2, data.indexResult)];
        }

        if (kind is AdvancedLogicKind.Constant or AdvancedLogicKind.Variable or AdvancedLogicKind.Convert or AdvancedLogicKind.Function)
            Type = AdvancedLogicValue.ParseType(Operation);
        if (kind is AdvancedLogicKind.Variable or AdvancedLogicKind.GetVariable or AdvancedLogicKind.SetVariable
            or AdvancedLogicKind.ModifyVariable or AdvancedLogicKind.VariableEvent)
        {
            var scope = data.scope?.Trim() ?? "";
            var separator = scope.IndexOfAny([' ', '\t']);
            Scope = ParseScope(separator < 0 ? scope : scope.Substring(0, separator));
            if (separator >= 0)
            {
                if (kind == AdvancedLogicKind.VariableEvent)
                    throw new InvalidOperationException("Variable Event listens to every owner in the selected scope.");
                if (Scope is not (AdvancedLogicScope.Player or AdvancedLogicScope.Entity))
                    throw new InvalidOperationException("Only Player and Entity variables accept a target.");
                Target = AdvancedLogicInput.Parse(scope.Substring(separator + 1));
            }
        }
        if (kind == AdvancedLogicKind.Constant)
            Initial = ParseInitial(data.a);
        if (kind == AdvancedLogicKind.Variable)
        {
            Variable = AdvancedLogicInput.Name(data.a?.Trim());
            Initial = ParseInitial(data.b);
        }
        if (kind == AdvancedLogicKind.VariableEvent)
        {
            Type = AdvancedLogicValue.ParseType(Operation);
            VariableEventName = AdvancedLogicInput.Name(data.a?.Trim());
            Parameters = [new("name", AdvancedLogicType.String, data.result),
                new("previous", Type, data.indexResult), new("current", Type, data.keyResult),
                .. (Scope is AdvancedLogicScope.Player or AdvancedLogicScope.Entity
                    ? new[] { new AdvancedLogicParameter("owner",
                        Scope == AdvancedLogicScope.Player ? AdvancedLogicType.PlayerRef : AdvancedLogicType.EntityRef, data.occupiedResult) }
                    : Array.Empty<AdvancedLogicParameter>())];
        }
        Steps = kind == AdvancedLogicKind.Sequence ? ParseSteps(data.a) : [];
        if (kind == AdvancedLogicKind.EntityTemplate)
        {
            TemplateId = CheckId(data.templateId);
            Prefab = data.a?.Trim();
            SpawnTeam = data.b?.Trim();
            if (string.IsNullOrEmpty(Prefab) || Prefab!.Length > 96 || Prefab.IndexOfAny(['/', '\\', '\0', '\n', '\r']) >= 0)
                throw new InvalidOperationException("Expected a prefab or species name.");
            if ((SpawnTeam?.Length ?? 0) > 64) throw new InvalidOperationException("NPC team exceeds 64 characters.");
        }
        if (kind == AdvancedLogicKind.Raycast)
        {
            var outputs = RayOutputIds(data.rayOutputs);
            Parameters =
            [
                new("hit", AdvancedLogicType.Boolean, outputs[0]),
                new("entity", AdvancedLogicType.EntityRef, outputs[1]),
                new("point", AdvancedLogicType.Vector2, outputs[2]),
                new("normal", AdvancedLogicType.Vector2, outputs[3]),
                new("distance", AdvancedLogicType.Float, outputs[4])
            ];
        }
        if (kind == AdvancedLogicKind.RoundEvent)
            Parameters = [new("round", AdvancedLogicType.Integer, data.result)];
        if (Addon is { Kind: AddonLogicKind.Event } addonEvent)
        {
            var outputs = new[] { data.result, data.indexResult, data.keyResult };
            Parameters = addonEvent.Arguments.Select((type, index) => new AdvancedLogicParameter("arg" + (index + 1), type, outputs[index])).ToArray();
        }
        if (HasTransitionSettings(kind, Operation))
        {
            if (!float.TryParse(data.cameraDuration ?? "1", NumberStyles.Float, CultureInfo.InvariantCulture, out CameraDuration)
                || !CameraTransition.ValidDuration(CameraDuration))
                throw new InvalidOperationException("Transition duration must be between 0.05 and 30 seconds.");
            var curve = data.cameraCurve?.Trim() ?? nameof(CameraCurve.EaseInOut);
            if (!Enum.TryParse(curve, true, out CameraCurve) || CameraCurve > CameraCurve.EaseInOut
                || !string.Equals(CameraCurve.ToString(), curve, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose a valid transition curve.");
        }
        if (kind is AdvancedLogicKind.Sound or AdvancedLogicKind.Effect)
        {
            PresentationId = CheckId(data.presentationId);
            if (PresentationId < 0) throw new InvalidOperationException("Sound and Effect require a nonnegative ID.");
            if (Operation is "PLAY" or "CREATE")
            {
                var assetName = data.presentationAsset?.Trim() ?? "";
                if (kind == AdvancedLogicKind.Sound)
                {
                    PresentationAssetId = AdvancedLogicSoundResources.Resolve(assetName);
                    PresentationFlags = (byte)(data.soundMode?.Trim().ToUpperInvariant() switch
                    {
                        "2D" => AdvancedPresentationPacket.Active,
                        "SPATIAL" => AdvancedPresentationPacket.Active | AdvancedPresentationPacket.Spatial,
                        "2DLOOP" => AdvancedPresentationPacket.Active | AdvancedPresentationPacket.Loop,
                        "SPATIALLOOP" => AdvancedPresentationPacket.Active | AdvancedPresentationPacket.Spatial | AdvancedPresentationPacket.Loop,
                        _ => throw new InvalidOperationException("Sound mode must be 2D, Spatial, 2DLoop or SpatialLoop.")
                    });
                }
                else
                {
                    PresentationAssetId = NetworkWireId.FromResourceName(assetName);
                    var prefab = AdvancedLogicEffectResources.Find(PresentationAssetId);
                    if (prefab == null || !string.Equals(prefab.name, assetName, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Choose a particle effect from the game resources.");
                    PresentationFlags = AdvancedPresentationPacket.Active;
                }
            }
        }
        if (kind is AdvancedLogicKind.Hud or AdvancedLogicKind.HudEvent)
        {
            HudId = CheckId(data.hudId);
            if (HudId < 0) throw new InvalidOperationException("HUD requires an Element ID.");
            if (kind == AdvancedLogicKind.HudEvent)
                Parameters = [new("player", AdvancedLogicType.PlayerRef, data.result),
                    new("element", AdvancedLogicType.Integer, data.indexResult)];
            else if (Operation is "CREATE" or "UPDATE" or "OPEN UI" or "CLOSE UI")
            {
                if (!Enum.TryParse<AdvancedHudAudience>(data.hudAudience?.Trim(), true, out HudAudience)
                    || HudAudience > AdvancedHudAudience.Team)
                    throw new InvalidOperationException("HUD audience must be All, Player or Team.");
                if (Operation is "CREATE" or "UPDATE") HudStyle = AdvancedLogicHudStyle.Parse(data);
            }
        }
        if (kind == AdvancedLogicKind.CustomInput)
        {
            ActionId = CheckId(data.actionId);
            if (ActionId < 0) throw new InvalidOperationException("Custom Input requires an Action ID.");
            InputKey = ParseInputKey(data.b);
            if (Operation == "AXIS")
            {
                NegativeInputKey = ParseInputKey(data.c);
                if (NegativeInputKey == InputKey)
                    throw new InvalidOperationException("Axis keys must be distinct.");
            }
            Parameters =
            [
                new("player", AdvancedLogicType.PlayerRef, data.result),
                new("action", AdvancedLogicType.Integer, data.indexResult),
                new("value", AdvancedLogicType.Float, data.keyResult)
            ];
        }
        if (kind == AdvancedLogicKind.BeforeEvent)
            Parameters = Operation switch
            {
                "DAMAGE" => [new("player", AdvancedLogicType.PlayerRef, data.result), new("amount", AdvancedLogicType.Float, data.indexResult)],
                "RESPAWN" or "INTERACTION" => [new("player", AdvancedLogicType.PlayerRef, data.result), new("position", AdvancedLogicType.Vector2, data.keyResult)],
                "ITEMPICKUP" => [new("player", AdvancedLogicType.PlayerRef, data.result), new("position", AdvancedLogicType.Vector2, data.keyResult),
                    new("entity", AdvancedLogicType.EntityRef, data.occupiedResult), new("weapon", AdvancedLogicType.String, -1)],
                _ => [new("player", AdvancedLogicType.PlayerRef, data.result)]
            };
        if (kind == AdvancedLogicKind.PlayerEvent)
        {
            AdvancedLogicParameter[] extra = Operation switch
            {
                "KILLED" => [new("killer", AdvancedLogicType.PlayerRef, -1), new("weapon", AdvancedLogicType.String, -1),
                    new("cause", AdvancedLogicType.String, -1)],
                "DIED" => [new("cause", AdvancedLogicType.String, -1)],
                "DAMAGED" => [new("amount", AdvancedLogicType.Float, -1), new("attacker", AdvancedLogicType.PlayerRef, -1),
                    new("weapon", AdvancedLogicType.String, -1), new("bodyPart", AdvancedLogicType.String, -1),
                    new("attackerName", AdvancedLogicType.String, -1)],
                "HEALED" => [new("amount", AdvancedLogicType.Float, -1)],
                "SPECIESCHANGED" or "TEAMCHANGED" or "WEAPONCHANGED" =>
                    [new("previous", AdvancedLogicType.String, -1), new("current", AdvancedLogicType.String, -1)],
                "WEAPONFIRED" or "WEAPONRELOADED" or "WEAPONPICKEDUP" or "WEAPONDROPPED" or "WEAPONHIT" or "ITEMADDED" or "ITEMREMOVED" =>
                    [new("weapon", AdvancedLogicType.String, -1)],
                "CARRIED" or "DROPPED" => [new("carrier", AdvancedLogicType.PlayerRef, -1)],
                "GRABBED" or "RELEASED" => [new("grabber", AdvancedLogicType.PlayerRef, -1)],
                _ => []
            };
            Parameters = [new("player", AdvancedLogicType.PlayerRef, data.result), new("entity", AdvancedLogicType.EntityRef, data.indexResult),
                new("position", AdvancedLogicType.Vector2, data.keyResult), new("victim", AdvancedLogicType.PlayerRef, data.occupiedResult),
                .. extra];
        }
        if (kind == AdvancedLogicKind.EntityEvent)
            Parameters = Operation is "DAMAGED" or "HEALED"
                ? [new("entity", AdvancedLogicType.EntityRef, data.result), new("amount", AdvancedLogicType.Float, data.indexResult)]
                : [new("entity", AdvancedLogicType.EntityRef, data.result)];
        if (kind == AdvancedLogicKind.CollisionEvent)
            Parameters = [new("entity", AdvancedLogicType.EntityRef, data.result),
                new("other", AdvancedLogicType.EntityRef, data.indexResult)];
        if (kind == AdvancedLogicKind.NpcEvent)
            Parameters = [new("npc", AdvancedLogicType.NpcRef, data.result),
                new("position", AdvancedLogicType.Vector2, data.indexResult)];
        if (kind is AdvancedLogicKind.DetectorEvent or AdvancedLogicKind.DetectorState)
        {
            DetectorId = CheckId(data.detectorId);
            if (kind == AdvancedLogicKind.DetectorEvent)
                Parameters =
                [
                    new("player", AdvancedLogicType.PlayerRef, data.result),
                    new("entity", AdvancedLogicType.EntityRef, data.indexResult),
                    new("count", AdvancedLogicType.Integer, data.keyResult),
                    new("occupied", AdvancedLogicType.Boolean, data.occupiedResult)
                ];
        }
        if (kind == AdvancedLogicKind.Switch)
        {
            Cases = new Dictionary<AdvancedLogicValue, int>();
            foreach (var argument in data.Arguments)
            {
                var match = AdvancedLogicInput.Parse(argument.value);
                if (match.Reference.HasValue || match.Variable != null)
                    throw new InvalidOperationException("Switch cases must be literal values.");
                var target = CheckId(argument.result);
                if (Cases.ContainsKey(match.Literal)) throw new InvalidOperationException($"Duplicate Switch case {match.Literal}.");
                Cases.Add(match.Literal, target);
            }
        }
        if (kind == AdvancedLogicKind.WaitEvent) EventId = CheckId(data.eventId);
        if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction or AdvancedLogicKind.CustomEvent or AdvancedLogicKind.EmitEvent)
        {
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction) FunctionId = CheckId(data.functionId);
            else EventId = CheckId(data.eventId);
            var arguments = data.Arguments;
            if (arguments.Length > MaxArguments || arguments.Any(argument => argument == null))
                throw new InvalidOperationException($"Use at most {MaxArguments} valid arguments.");
            if (kind is AdvancedLogicKind.Function or AdvancedLogicKind.CustomEvent)
            {
                DisplayName = data.a?.Trim();
                if (DisplayName?.Length > 128) throw new InvalidOperationException("Name is too long.");
                Parameters = Array.ConvertAll(arguments, argument => new AdvancedLogicParameter(argument));
                if (Parameters.Select(parameter => parameter.Name).Distinct(StringComparer.Ordinal).Count() != Parameters.Length)
                    throw new InvalidOperationException("Argument names must be distinct.");
            }
            else Arguments = Array.ConvertAll(arguments, argument => AdvancedLogicInput.Parse(argument.value));
        }
    }

    internal AdvancedLogicType? KnownResultType => gameOperation is { } registeredOperation ? registeredOperation.Result : Kind switch
    {
        AdvancedLogicKind.AddonProperty or AdvancedLogicKind.AddonQuery => Addon!.Result,
        AdvancedLogicKind.Constant or AdvancedLogicKind.Variable or AdvancedLogicKind.Convert => Type,
        AdvancedLogicKind.ModifyVariable when Operation == "COMPAREEXCHANGE" => AdvancedLogicType.Boolean,
        AdvancedLogicKind.Compare or AdvancedLogicKind.Boolean or AdvancedLogicKind.ReadSignal or AdvancedLogicKind.SignalToBoolean => AdvancedLogicType.Boolean,
        AdvancedLogicKind.Math when IntegerMath || Operation == "SIGN" => AdvancedLogicType.Integer,
        AdvancedLogicKind.Loop or AdvancedLogicKind.GetTick => AdvancedLogicType.Integer,
        AdvancedLogicKind.GetGameTime or AdvancedLogicKind.GetDeltaTime => AdvancedLogicType.Float,
        AdvancedLogicKind.GetExecution => AdvancedLogicType.ExecutionRef,
        AdvancedLogicKind.Timer => AdvancedLogicType.Float,
        AdvancedLogicKind.RoundState => Operation switch
        {
            "NUMBER" => AdvancedLogicType.Integer,
            "TIMEREMAINING" => AdvancedLogicType.Float,
            "WINNER" => null,
            _ => AdvancedLogicType.Boolean
        },
        AdvancedLogicKind.DetectorState => Operation == "COUNT" ? AdvancedLogicType.Integer : AdvancedLogicType.Boolean,
        AdvancedLogicKind.IsValid => AdvancedLogicType.Boolean,
        AdvancedLogicKind.Array when Operation is "CREATE" or "COPY" or "SLICE" => AdvancedLogicType.Array,
        AdvancedLogicKind.Dictionary when Operation is "CREATE" or "COPY" => AdvancedLogicType.Dictionary,
        AdvancedLogicKind.Dictionary when Operation is "KEYS" or "VALUES" => AdvancedLogicType.Array,
        AdvancedLogicKind.Array when Operation is "LENGTH" or "INDEXOF" => AdvancedLogicType.Integer,
        AdvancedLogicKind.Dictionary when Operation == "COUNT" => AdvancedLogicType.Integer,
        AdvancedLogicKind.Array when Operation is "CONTAINS" or "REMOVEVALUE" => AdvancedLogicType.Boolean,
        AdvancedLogicKind.Dictionary when Operation is "CONTAINSKEY" or "REMOVE" => AdvancedLogicType.Boolean,
        _ => null
    };

    internal AdvancedLogicType? OutputType(int slot) => slot switch
    {
        >= 0 => Parameters[slot].Type,
        -2 => AdvancedLogicType.Integer,
        -3 => null,
        _ => KnownResultType
    };

    internal IEnumerable<(int Id, int Slot)> ValueOutputs()
    {
        if (Result >= 0) yield return (Result, -1);
        if (IndexResult >= 0) yield return (IndexResult, -2);
        if (KeyResult >= 0) yield return (KeyResult, -3);
        for (var index = 0; index < Parameters.Length; index++)
            if (Parameters[index].Result >= 0) yield return (Parameters[index].Result, index);
    }

    internal static bool MatchesInputType(AdvancedLogicType? expected, AdvancedLogicType? actual) =>
        expected == null || actual == null || expected == actual
        || expected == AdvancedLogicType.Float && actual == AdvancedLogicType.Integer;

    private bool IntegerMath => Operation is "AND" or "OR" or "XOR" or "NOT" or "LEFTSHIFT" or "RIGHTSHIFT";

    private AdvancedLogicInput ParseArgument(string? value, int index) =>
        AdvancedLogicInput.Parse(gameOperation?.Inputs[index].Optional == true && string.IsNullOrWhiteSpace(value) ? "null" : value);

    internal AdvancedLogicType? ExpectedArgumentType(int index) => gameOperation is { } operation && (Kind != AdvancedLogicKind.Hud || index != 0)
        ? operation.Inputs[index].Type : Kind switch
    {
        AdvancedLogicKind.Interaction => AdvancedLogicType.Boolean,
        AdvancedLogicKind.EventControl => Operation == "SETPOSITION" ? AdvancedLogicType.Vector2 : AdvancedLogicType.Float,
        AdvancedLogicKind.AddonProperty or AdvancedLogicKind.AddonAction or AdvancedLogicKind.AddonQuery => Addon!.Arguments[index],
        AdvancedLogicKind.Boolean or AdvancedLogicKind.Branch or AdvancedLogicKind.BooleanToSignal => AdvancedLogicType.Boolean,
        AdvancedLogicKind.Loop => Operation == "WHILE" ? AdvancedLogicType.Boolean : AdvancedLogicType.Integer,
        AdvancedLogicKind.WaitUntil => index == 0 ? AdvancedLogicType.Boolean : AdvancedLogicType.Float,
        AdvancedLogicKind.CancelExecution => AdvancedLogicType.ExecutionRef,
        AdvancedLogicKind.Hud when index == 0 => HudAudience switch
        {
            AdvancedHudAudience.Player => AdvancedLogicType.PlayerRef,
            AdvancedHudAudience.Team => AdvancedLogicType.String,
            _ => null
        },
        AdvancedLogicKind.Array when index == 0 => AdvancedLogicType.Array,
        AdvancedLogicKind.Dictionary when index == 0 => AdvancedLogicType.Dictionary,
        AdvancedLogicKind.Array when (index == 1 && Operation is "GET" or "SET" or "INSERT" or "REMOVEAT" or "SLICE")
            || (index == 2 && Operation == "SLICE") => AdvancedLogicType.Integer,
        AdvancedLogicKind.Math when IntegerMath => AdvancedLogicType.Integer,
        AdvancedLogicKind.Math or AdvancedLogicKind.Sleep or AdvancedLogicKind.Timer or AdvancedLogicKind.WaitEvent => AdvancedLogicType.Float,
        AdvancedLogicKind.Compare when Operation is not ("EQUAL" or "NOTEQUAL") => AdvancedLogicType.Float,
        AdvancedLogicKind.GetVariable or AdvancedLogicKind.SetVariable or AdvancedLogicKind.ModifyVariable when index == 0 => AdvancedLogicType.String,
        _ => null
    };

    private AdvancedLogicValue ParseInitial(string? text)
    {
        var input = AdvancedLogicInput.Parse(text);
        if (input.Reference.HasValue || input.Variable != null)
            throw new InvalidOperationException("Initial values must be literals.");
        try { return input.Literal.ConvertTo(Type); }
        catch (OverflowException) { throw new InvalidOperationException("Initial value exceeds its type's range."); }
    }

    private static int[] ParseSteps(string? text)
    {
        if (text == null || string.IsNullOrWhiteSpace(text)) return [];
        if (text.Length > 1024) throw new InvalidOperationException("Sequence is too long.");
        var steps = text.Split(',');
        if (steps.Length > 64) throw new InvalidOperationException("Sequence supports up to 64 steps.");
        return Array.ConvertAll(steps, step => AdvancedLogicInput.ParseId(step.Trim()));
    }

    internal static AdvancedLogicScope ParseScope(string? scope) => scope?.Trim().ToUpperInvariant() switch
    {
        null or "" or "MAP" => AdvancedLogicScope.Map,
        "LOCAL" => AdvancedLogicScope.Local,
        "EVENT" => AdvancedLogicScope.Event,
        "ROUND" => AdvancedLogicScope.Round,
        "PLAYER" => AdvancedLogicScope.Player,
        "ENTITY" => AdvancedLogicScope.Entity,
        _ => throw new InvalidOperationException("Scope must be Map, Round, Local, Event, Player or Entity.")
    };

    internal static int CheckId(int id) => id >= -1
        ? id : throw new InvalidOperationException("IDs must be nonnegative or -1 to disconnect.");

    internal static int[] RayOutputIds(string? text)
    {
        var outputs = new[] { -1, -1, -1, -1, -1 };
        if (string.IsNullOrWhiteSpace(text)) return outputs;
        if (text!.Length > 80) throw new InvalidOperationException("Raycast output IDs are too long.");
        var parts = text.Split(',');
        if (parts.Length > outputs.Length) throw new InvalidOperationException("Raycast accepts up to five output IDs.");
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index].Trim();
            if (part.Length != 0 && part != "-1") outputs[index] = AdvancedLogicInput.ParseId(part);
        }
        return outputs;
    }
}

internal static class AdvancedLogicOperations
{
    internal static int MathArgumentCount(string operation) => operation switch
    {
        "CLAMP" or "LERP" => 3,
        "SQUAREROOT" or "ABS" or "NEGATE" or "SIGN" or "FLOOR" or "CEIL" or "ROUND" or "SIN"
            or "COS" or "TAN" or "ASIN" or "ACOS" or "ATAN" or "NOT" => 1,
        _ => 2
    };

    internal static AdvancedLogicValue Math(string op, AdvancedLogicValue a, AdvancedLogicValue b = default, AdvancedLogicValue c = default)
    {
        if (op is "AND" or "OR" or "XOR" or "NOT" or "LEFTSHIFT" or "RIGHTSHIFT")
        {
            var x = a.Integer;
            return new AdvancedLogicValue(op switch
            {
                "AND" => x & b.Integer,
                "OR" => x | b.Integer,
                "XOR" => x ^ b.Integer,
                "NOT" => ~x,
                "LEFTSHIFT" => x << Shift(b.Integer),
                _ => x >> Shift(b.Integer)
            });
        }

        if (a.Type == AdvancedLogicType.Integer)
        {
            var x = a.Integer;
            if (op == "ABS") return new AdvancedLogicValue(System.Math.Abs(x));
            if (op == "NEGATE") return new AdvancedLogicValue(checked(-x));
            if (op is "FLOOR" or "CEIL" or "ROUND") return a;
            if (b.Type == AdvancedLogicType.Integer)
            {
                var y = b.Integer;
                switch (op)
                {
                    case "ADD": return new AdvancedLogicValue(checked(x + y));
                    case "SUBTRACT": return new AdvancedLogicValue(checked(x - y));
                    case "MULTIPLY": return new AdvancedLogicValue(checked(x * y));
                    case "DIVIDE": return new AdvancedLogicValue(checked(x / y));
                    case "MODULO": return new AdvancedLogicValue(x % y);
                    case "MIN": return new AdvancedLogicValue(System.Math.Min(x, y));
                    case "MAX": return new AdvancedLogicValue(System.Math.Max(x, y));
                    case "CLAMP" when c.Type == AdvancedLogicType.Integer:
                        if (y > c.Integer) throw new InvalidOperationException("Clamp minimum exceeds maximum.");
                        return new AdvancedLogicValue(System.Math.Max(y, System.Math.Min(x, c.Integer)));
                }
            }
        }
        var first = a.Number;
        if (op == "SIGN") return new AdvancedLogicValue(System.Math.Sign(first));
        return new AdvancedLogicValue(op switch
        {
            "ADD" => first + b.Number,
            "SUBTRACT" => first - b.Number,
            "MULTIPLY" => first * b.Number,
            "DIVIDE" => first / NonZero(b.Number),
            "MODULO" => first % NonZero(b.Number),
            "POWER" => System.Math.Pow(first, b.Number),
            "SQUAREROOT" => System.Math.Sqrt(first),
            "MIN" => System.Math.Min(first, b.Number),
            "MAX" => System.Math.Max(first, b.Number),
            "CLAMP" => b.Number <= c.Number ? System.Math.Max(b.Number, System.Math.Min(first, c.Number))
                : throw new InvalidOperationException("Clamp minimum exceeds maximum."),
            "ABS" => System.Math.Abs(first),
            "NEGATE" => -first,
            "FLOOR" => System.Math.Floor(first),
            "CEIL" => System.Math.Ceiling(first),
            "ROUND" => System.Math.Round(first),
            "SIN" => System.Math.Sin(first),
            "COS" => System.Math.Cos(first),
            "TAN" => System.Math.Tan(first),
            "ASIN" => System.Math.Asin(first),
            "ACOS" => System.Math.Acos(first),
            "ATAN" => System.Math.Atan(first),
            "ATAN2" => System.Math.Atan2(first, b.Number),
            "LERP" => first + (b.Number - first) * c.Number,
            _ => throw new InvalidOperationException("Unknown math operation.")
        });
    }

    private static int Shift(int bits) => bits is >= 0 and <= 31
        ? bits : throw new InvalidOperationException("Shift count must be between 0 and 31.");

    private static double NonZero(double value) => value != 0 ? value : throw new DivideByZeroException();

    internal static AdvancedLogicValue Compare(string op, AdvancedLogicValue a, AdvancedLogicValue b) => new(op switch
    {
        "EQUAL" => a.Equals(b),
        "NOTEQUAL" => !a.Equals(b),
        "GREATER" => a.Number > b.Number,
        "GREATEROREQUAL" => a.Number >= b.Number,
        "LESS" => a.Number < b.Number,
        "LESSOREQUAL" => a.Number <= b.Number,
        "APPROXIMATELYEQUAL" => System.Math.Abs(a.Number - b.Number) <= 0.00001,
        _ => throw new InvalidOperationException("Unknown comparison.")
    });

    internal static AdvancedLogicValue Boolean(string op, AdvancedLogicValue a, AdvancedLogicValue b) => new(op switch
    {
        "AND" => a.Boolean & b.Boolean,
        "OR" => a.Boolean | b.Boolean,
        "XOR" => a.Boolean ^ b.Boolean,
        "NOT" => !a.Boolean,
        "NAND" => !(a.Boolean & b.Boolean),
        "NOR" => !(a.Boolean | b.Boolean),
        "XNOR" => a.Boolean == b.Boolean,
        _ => throw new InvalidOperationException("Unknown Boolean operation.")
    });
}
