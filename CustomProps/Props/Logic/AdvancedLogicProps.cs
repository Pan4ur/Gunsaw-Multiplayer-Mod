using UnityEngine;

internal sealed class AdvancedLogicDefinition : CustomPropDefinition<AdvancedLogicData>
{
    internal AdvancedLogicKind Kind { get; }
    private readonly string iconName;
    private readonly CustomPropField[] fields;
    private readonly (string Name, Func<object, object?> Read)[] storedFields;

    internal AdvancedLogicDefinition(AdvancedLogicKind kind)
    {
        Kind = kind;
        iconName = "advanced-" + kind.ToString().ToLowerInvariant();
        var activation = Integer("Activation ID", "Legacy Activation ID", nameof(AdvancedLogicData.alternate), d => d.alternate, (d, n) => d.alternate = n, -1);
        fields = kind switch
        {
            AdvancedLogicKind.MapLoaded or AdvancedLogicKind.MapStarted => [Out],
            AdvancedLogicKind.Constant => [Operation("Type", AdvancedLogicValue.Types), A("Value"), Result],
            AdvancedLogicKind.Variable => [Operation("Type", AdvancedLogicValue.Types), A("Name"), B("Initial value"), Result, Scope],
            AdvancedLogicKind.GetVariable => [A("Variable name"), Result, Scope],
            AdvancedLogicKind.SetVariable => [In, A("Variable name"), B("Value"), Out, Scope],
            AdvancedLogicKind.ModifyVariable => [In, Operation("Operation", "Set, Add, Subtract, Multiply, Divide, Modulo, Toggle, Min, Max, Reset, CompareExchange"),
                A("Variable name"), B("Value or expected value"), Out, Result, Scope,
                Text("Replacement", "Value used by CompareExchange", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s),
                Alternate("Mismatch", "Execution ID")],
            AdvancedLogicKind.Math => [Operation("Operation", "Add, Subtract, Multiply, Divide, Modulo, Power, SquareRoot, Min, Max, Clamp, Abs, Negate, Sign, Floor, Ceil, Round, Sin, Cos, Tan, Asin, Acos, Atan, Atan2, Lerp, And, Or, Xor, Not, LeftShift, RightShift"), A("A"), B("B"), C("C"), Result],
            AdvancedLogicKind.Compare => [Operation("Operation", "Equal, NotEqual, Greater, GreaterOrEqual, Less, LessOrEqual, ApproximatelyEqual"), A("A"), B("B"), Result],
            AdvancedLogicKind.Boolean => [Operation("Operation", "And, Or, Xor, Not, Nand, Nor, Xnor"), A("A"), B("B"), Result],
            AdvancedLogicKind.Convert => [Operation("Type", AdvancedLogicValue.Types), A("Value"), Result],
            AdvancedLogicKind.Select => [A("Condition"), B("True value"), C("False value"), Result],
            AdvancedLogicKind.Random => [In, ComputationOperation(kind), A("Min or collection"), B("Max or seed"),
                C("Seed"), Output("Done"), Result, Alternate("Error", "Execution ID")],
            AdvancedLogicKind.Vector or AdvancedLogicKind.String or AdvancedLogicKind.Color =>
                [ComputationOperation(kind), A("Value"), B("Argument 2"), C("Argument 3"), Result],
            AdvancedLogicKind.Branch => [In, A("Condition"), Output("True"), Integer("False", "Execution ID", nameof(AdvancedLogicData.alternate), d => d.alternate, (d, n) => d.alternate = n, -1)],
            AdvancedLogicKind.Sequence => [In, Text("Steps", "Execution IDs in order, separated by commas", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s)],
            AdvancedLogicKind.Sleep => [In, A("Seconds"), Out],
            AdvancedLogicKind.WaitUntil => [In, A("Condition"), B("Timeout (seconds)"), Output("Done"), Alternate("Timeout", "Execution ID")],
            AdvancedLogicKind.Loop => [In, Operation("Mode", "Repeat, For, While, Forever"),
                Text("Count / condition / range", "For range: start, exclusive end, step", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s),
                Output("Body"), Alternate("Done", "Execution ID"), Result],
            AdvancedLogicKind.Break or AdvancedLogicKind.Continue => [In],
            AdvancedLogicKind.GetExecution or AdvancedLogicKind.GetTick or AdvancedLogicKind.GetGameTime or AdvancedLogicKind.GetDeltaTime => [Result],
            AdvancedLogicKind.CancelExecution => [In, A("Execution"), Out],
            AdvancedLogicKind.Function => [FunctionId, Text("Function name", "Optional name", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s),
                Operation("Return type", AdvancedLogicValue.Types), Output("Body")],
            AdvancedLogicKind.CallFunction => [In, FunctionId, Output("Done"), Alternate("Error", "Execution ID"), Result],
            AdvancedLogicKind.CustomEvent => [EventId, Text("Event name", "Optional name", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s), Output("On event")],
            AdvancedLogicKind.EmitEvent => [In, EventId, Output("Done")],
            AdvancedLogicKind.WaitEvent => [In, EventId, A("Timeout (seconds)"), Output("Done"), Alternate("Timeout", "Execution ID")],
            AdvancedLogicKind.Switch => [In, A("Value"), Output("Default")],
            AdvancedLogicKind.Return => [In, A("Return value")],
            AdvancedLogicKind.Array or AdvancedLogicKind.Dictionary => [Operation("Operation", kind == AdvancedLogicKind.Array
                ? "Create, Get, Set, Push, Pop, Insert, RemoveAt, RemoveValue, Clear, Length, Contains, IndexOf, Sort, Reverse, Shuffle, Copy, Slice"
                : "Create, Get, GetOrDefault, Set, Remove, Clear, ContainsKey, Keys, Values, Count, Copy"),
                A("Collection"), B("Index / key / value"), C("Value / count"),
                In, Out, Result],
            AdvancedLogicKind.ForEach => [In, A("Collection"), Output("Body"), Alternate("Done", "Execution ID"),
                Integer("Element", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Index", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Key", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1)],
            AdvancedLogicKind.Timer => [Integer("Start", "Execution ID", nameof(AdvancedLogicData.input), d => d.input, (d, n) => d.input = n, -1),
                Integer("Stop", "Execution ID", nameof(AdvancedLogicData.stopInput), d => d.stopInput, (d, n) => d.stopInput = n, -1),
                Integer("Reset", "Execution ID", nameof(AdvancedLogicData.resetInput), d => d.resetInput, (d, n) => d.resetInput = n, -1),
                A("Duration (seconds)"), Output("Tick"), Alternate("Finished", "Execution ID"), Result],
            AdvancedLogicKind.DetectorEvent => [DetectorId, Operation("Transition", "Enter, Leave"), Out,
                Integer("Player", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Entity", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Occupant count", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1),
                Integer("Is occupied", "Value ID", nameof(AdvancedLogicData.occupiedResult), d => d.occupiedResult, (d, n) => d.occupiedResult = n, -1)],
            AdvancedLogicKind.DetectorState => [DetectorId, Operation("Property", "Count, IsOccupied"), Result],
            AdvancedLogicKind.PlayerEvent => [Operation("Event", "Joined, Left, Spawned, Respawned, Died, Killed, Damaged, Healed, Unconscious, Recovered, SpeciesChanged, TeamChanged, VehicleEntered, VehicleExited, WeaponChanged, WeaponFired, WeaponReloaded, WeaponPickedUp, WeaponDropped, WeaponHit, ItemAdded, ItemRemoved, Carried, Dropped, Grabbed, Released"), Out,
                Integer("Player", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Body", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Position", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1),
                Integer("Victim", "Value ID for Killed, Died or WeaponHit", nameof(AdvancedLogicData.occupiedResult), d => d.occupiedResult, (d, n) => d.occupiedResult = n, -1)],
            AdvancedLogicKind.CustomInput => [Integer("Action ID", "Nonnegative ID", nameof(AdvancedLogicData.actionId), d => d.actionId, (d, n) => d.actionId = n, 0),
                Operation("Mode", "Pressed, Released, Held, Axis"),
                InputKey("Key / positive key", "Unity key name", nameof(AdvancedLogicData.b), d => d.b, (d, s) => d.b = s),
                InputKey("Negative key", "Only used in Axis mode", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s), Out,
                Integer("Player", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Action", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Input value", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1)],
            AdvancedLogicKind.Hud => [In, Integer("Element ID", "Nonnegative ID", nameof(AdvancedLogicData.hudId), d => d.hudId, (d, n) => d.hudId = n, 0),
                Operation("Operation", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.Hud)),
                ChoiceText("Element type", "Text, Image, Progress Bar, Panel, Button", nameof(AdvancedLogicData.hudKind), d => d.hudKind, (d, s) => d.hudKind = s),
                ChoiceText("Audience", "All, Player, Team", nameof(AdvancedLogicData.hudAudience), d => d.hudAudience, (d, s) => d.hudAudience = s), A("Player or team"),
                B("Text, image ID or progress"),
                ChoiceText("Anchor", "TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight",
                    nameof(AdvancedLogicData.hudAnchor), d => d.hudAnchor, (d, s) => d.hudAnchor = s),
                Text("Position", "X,Y offset in reference pixels", nameof(AdvancedLogicData.hudPosition), d => d.hudPosition, (d, s) => d.hudPosition = s),
                Text("Size", "Width,Height in reference pixels", nameof(AdvancedLogicData.hudSize), d => d.hudSize, (d, s) => d.hudSize = s),
                Text("Color", "HTML color", nameof(AdvancedLogicData.hudColor), d => d.hudColor, (d, s) => d.hudColor = s),
                Text("Opacity", "Number from 0 to 1", nameof(AdvancedLogicData.hudOpacity), d => d.hudOpacity, (d, s) => d.hudOpacity = s),
                Integer("Font size", "8 to 72", nameof(AdvancedLogicData.hudFontSize), d => d.hudFontSize, (d, n) => d.hudFontSize = n, 16),
                Output("Queued"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.HudEvent => [Integer("Element ID", "Button Element ID", nameof(AdvancedLogicData.hudId), d => d.hudId, (d, n) => d.hudId = n, 0), Out,
                Integer("Player", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Element", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1)],
            AdvancedLogicKind.Camera => [In, Operation("Operation", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.Camera)),
                A("Recipient (null = all)"), B("Position, target, zoom or shake strength"),
                Text("Shake duration", "Seconds, 0.05–3", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s),
                TransitionDuration(), TransitionCurve(),
                Output("Queued"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.Sound => [In, Operation("Operation", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.Sound)),
                Integer("Sound ID", "Nonnegative ID", nameof(AdvancedLogicData.presentationId), d => d.presentationId, (d, n) => d.presentationId = n, 0),
                A("Recipient (Play) or amount"), B("Spatial position"), Output("Queued"), Alternate("Error", "Execution ID"),
                SoundField(),
                ChoiceText("Playback", "2D, Spatial, 2DLoop, SpatialLoop", nameof(AdvancedLogicData.soundMode), d => d.soundMode, (d, s) => d.soundMode = s)],
            AdvancedLogicKind.Effect => [In, Operation("Operation", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.Effect)),
                Integer("Effect ID", "Nonnegative ID", nameof(AdvancedLogicData.presentationId), d => d.presentationId, (d, n) => d.presentationId = n, 0),
                A("Recipient (null = all)"), B("World position"), Output("Queued"), Alternate("Error", "Execution ID"),
                EffectField(),
                Text("Lifetime", "Seconds, up to 30", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s)],
            AdvancedLogicKind.GameProperty => [Operation("Property", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.GameProperty)),
                A("Player, NPC, entity or prop"), Result],
            AdvancedLogicKind.SetProperty => [In, Operation("Property", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.SetProperty)),
                A("Player, entity or legacy prop"), B("New value"), Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.Raycast => [In, A("Origin"), B("Direction"), C("Distance"), Out, Layers,
                Text("Output IDs", "Hit, Entity, Point, Normal, Distance", nameof(AdvancedLogicData.rayOutputs), d => d.rayOutputs, (d, s) => d.rayOutputs = s)],
            AdvancedLogicKind.Overlap => [In, A("Center"), B("Radius or box dimensions"), Layers, Out, Result],
            AdvancedLogicKind.PhysicsAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.PhysicsAction)), A("Entity"),
                B("Vector, torque, target or Boolean"), Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.NpcAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.NpcAction)),
                A("NPC"), B("Target, Boolean, team, position or weapon"), TransitionDuration(), TransitionCurve(),
                Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.EntityTemplate => [Integer("Template ID", "Nonnegative ID", nameof(AdvancedLogicData.templateId), d => d.templateId, (d, n) => d.templateId = n, -1),
                Operation("Kind", "Crate, NPC"),
                EntityPrefab(),
                Text("NPC team", "Optional team", nameof(AdvancedLogicData.b), d => d.b, (d, s) => d.b = s)],
            AdvancedLogicKind.EntityAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.EntityAction)),
                A("Template ID or entity"), B("Position, tag or amount"), Output("Done"), Alternate("Error", "Execution ID"), Result],
            AdvancedLogicKind.QueryEntities => [In, Operation("Query", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.QueryEntities)),
                A("Type, tag, UID or center"), B("Radius or box dimensions"), Out, Result],
            AdvancedLogicKind.QueryFilter => [In, Operation("Filter", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.QueryFilter)),
                A("Source array"), B("Filter value or center"), C("Radius or box dimensions"),
                Output("Done"), Alternate("Error", "Execution ID"), Result],
            AdvancedLogicKind.PropAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.PropAction)),
                A("PropRef"), B("Activation ID, Boolean or message"), Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.IsValid => [A("Reference"), Result],
            AdvancedLogicKind.QueryPlayers => [In, Operation("Query", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.QueryPlayers)), A("Team"), Out, Result],
            AdvancedLogicKind.QueryNpcs => [In, Out, Result],
            AdvancedLogicKind.QueryInventory => [In, A("Player"), Out, Result],
            AdvancedLogicKind.PlayerAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.PlayerAction)),
                A("Player"), B("Health / weapon / loadout"),
                C("Amount or modifier value"),
                Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.TeleportPlayer => [In, A("Player"), B("Position"),
                Text("Reset velocity", "Boolean or reference", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s),
                Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.ResetRoundVariables => [In, Out],
            AdvancedLogicKind.RoundAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.RoundAction)), Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.GameAction => [In, Operation("Action", AdvancedLogicGameOperations.Choices(AdvancedLogicKind.GameAction)),
                A("Player, group, team, null (draw) or map name"), B("Score"), Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.AddonProperty => [AddonId, A("Argument 1"), B("Argument 2"), AddonArgument3, Result],
            AdvancedLogicKind.AddonAction => [In, AddonId, A("Argument 1"), B("Argument 2"), AddonArgument3,
                Output("Done"), Alternate("Error", "Execution ID")],
            AdvancedLogicKind.AddonQuery => [In, AddonId, A("Argument 1"), B("Argument 2"), AddonArgument3,
                Output("Done"), Alternate("Error", "Execution ID"), Result],
            AdvancedLogicKind.AddonEvent => [AddonId, Out,
                Integer("Argument 1", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Argument 2", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Argument 3", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1)],
            AdvancedLogicKind.Interaction => [Text("Prompt", "Text displayed above the use key", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s),
                Float("Radius", "0.1–32 world units", nameof(AdvancedLogicData.interactionRadius), d => d.interactionRadius, (d, n) => d.interactionRadius = n, 0.1f),
                Integer("Cooldown", "0–3600 seconds, -1 for single use", nameof(AdvancedLogicData.interactionCooldown), d => d.interactionCooldown, (d, n) => d.interactionCooldown = n, -1),
                Text("Team", "Optional team; blank for everyone", nameof(AdvancedLogicData.b), d => d.b, (d, s) => d.b = s),
                Text("Condition", "Boolean, @Value ID or $variable; blank for true", nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s),
                Output("On Interact"),
                Boolean("Enabled", nameof(AdvancedLogicData.interactionEnabled), d => d.interactionEnabled, (d, value) => d.interactionEnabled = value),
                Integer("Activator", "PlayerRef Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Position", "Vector2 Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Boolean("Show button", nameof(AdvancedLogicData.interactionVisible), d => d.interactionVisible, (d, value) => d.interactionVisible = value),
                Text("Button color", "HTML color", nameof(AdvancedLogicData.interactionColor), d => d.interactionColor, (d, s) => d.interactionColor = s),
                Text("Cooldown color", "HTML color or blank", nameof(AdvancedLogicData.interactionCooldownColor), d => d.interactionCooldownColor, (d, s) => d.interactionCooldownColor = s)],
            AdvancedLogicKind.RoundEvent => [Operation("Event", "Started, Ended, Restarted"), Out, Result],
            AdvancedLogicKind.RoundState => [Operation("Property", "Number, IsActive, TimeRemaining, HasResult, Winner"), Result],
            AdvancedLogicKind.EmitSignal or AdvancedLogicKind.ExecutionToSignal => [In, activation, Out],
            AdvancedLogicKind.BooleanToSignal => [In, A("State"), activation, Out],
            AdvancedLogicKind.OnSignal => [activation, Operation("Mode", "EveryHighTick, RisingEdge, FallingEdge, AnyChange"), Out],
            AdvancedLogicKind.ReadSignal or AdvancedLogicKind.SignalToBoolean => [activation, Result],
            AdvancedLogicKind.Debug => [In, Operation("Mode", "Value, Format, Context, Variables"),
                A("Value"), B("Format (use {0} for value)"), Out],
            AdvancedLogicKind.BeforeEvent => [Operation("Before", "Damage, Death, Respawn, ItemPickup, Interaction"), Out,
                Integer("Player", "PlayerRef Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Damage amount", "Float Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Position", "Vector2 Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1),
                Integer("Item entity", "EntityRef Value ID", nameof(AdvancedLogicData.occupiedResult), d => d.occupiedResult, (d, n) => d.occupiedResult = n, -1)],
            AdvancedLogicKind.EventControl => [In, Operation("Action", "Cancel, SetAmount, SetPosition"), A("Damage amount or respawn position"), Out],
            AdvancedLogicKind.EntityEvent => [Operation("Event", "Spawned, Destroyed, Damaged, Healed, Activated"), Out, Result,
                Integer("Amount", "Float Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1)],
            AdvancedLogicKind.CollisionEvent => [Operation("Event", "Enter, Exit"), Out, Result,
                Integer("Other entity", "EntityRef Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1)],
            AdvancedLogicKind.NpcEvent => [Operation("Event", "Spawned, Damaged, Killed, Destroyed"), Out, Result,
                Integer("Position", "Vector2 Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1)],
            AdvancedLogicKind.VariableEvent => [Text("Variable", "Name of the variable", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s),
                Operation("Type", AdvancedLogicValue.Types), Scope, Out,
                Integer("Name", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1),
                Integer("Previous", "Value ID", nameof(AdvancedLogicData.indexResult), d => d.indexResult, (d, n) => d.indexResult = n, -1),
                Integer("Current", "Value ID", nameof(AdvancedLogicData.keyResult), d => d.keyResult, (d, n) => d.keyResult = n, -1),
                Integer("Owner", "PlayerRef or EntityRef Value ID", nameof(AdvancedLogicData.occupiedResult), d => d.occupiedResult, (d, n) => d.occupiedResult = n, -1)],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        (string Name, Func<object, object?> Read)? storedOnlyField = kind switch
        {
            AdvancedLogicKind.Function or AdvancedLogicKind.CallFunction or AdvancedLogicKind.CustomEvent
                or AdvancedLogicKind.EmitEvent or AdvancedLogicKind.Switch =>
                (nameof(AdvancedLogicData.argumentData), data => ((AdvancedLogicData)data).argumentData),
            AdvancedLogicKind.PlayerAction => (nameof(AdvancedLogicData.attribution), data => ((AdvancedLogicData)data).attribution),
            AdvancedLogicKind.HudEvent => (nameof(AdvancedLogicData.operation), data => ((AdvancedLogicData)data).operation),
            _ => null
        };
        var bindings = fields.Select(field => field.DataBinding ?? throw new InvalidOperationException($"Missing data binding for {field.Label}."));
        if (storedOnlyField is { } binding) bindings = bindings.Append(binding);
        storedFields = bindings.ToArray();
    }

    public override string TypeId => "MP/AdvancedLogic/" + Kind;
    public override string DisplayName => Kind switch
    {
        AdvancedLogicKind.MapLoaded => "Map Loaded",
        AdvancedLogicKind.MapStarted => "Map Started",
        AdvancedLogicKind.GetVariable => "Get Variable",
        AdvancedLogicKind.SetVariable => "Set Variable",
        AdvancedLogicKind.ModifyVariable => "Modify Variable",
        AdvancedLogicKind.EmitSignal => "Emit Signal",
        AdvancedLogicKind.OnSignal => "On Signal",
        AdvancedLogicKind.ReadSignal => "Read Signal",
        AdvancedLogicKind.SignalToBoolean => "Signal To Boolean",
        AdvancedLogicKind.ExecutionToSignal => "Execution To Signal",
        AdvancedLogicKind.BooleanToSignal => "Boolean To Signal",
        AdvancedLogicKind.WaitUntil => "Wait Until",
        AdvancedLogicKind.GetExecution => "Get Execution",
        AdvancedLogicKind.CancelExecution => "Cancel Execution",
        AdvancedLogicKind.CallFunction => "Call Function",
        AdvancedLogicKind.ForEach => "For Each",
        AdvancedLogicKind.CustomEvent => "Custom Event",
        AdvancedLogicKind.EmitEvent => "Emit Event",
        AdvancedLogicKind.WaitEvent => "Wait Event",
        AdvancedLogicKind.DetectorEvent => "Detector Event",
        AdvancedLogicKind.DetectorState => "Detector State",
        AdvancedLogicKind.PlayerEvent => "Player Event",
        AdvancedLogicKind.CustomInput => "Custom Input",
        AdvancedLogicKind.Hud => "HUD",
        AdvancedLogicKind.HudEvent => "HUD Event",
        AdvancedLogicKind.GameProperty => "Game Property",
        AdvancedLogicKind.SetProperty => "Set Property",
        AdvancedLogicKind.IsValid => "Is Valid",
        AdvancedLogicKind.QueryPlayers => "Query Players",
        AdvancedLogicKind.QueryNpcs => "Query NPCs",
        AdvancedLogicKind.QueryInventory => "Query Inventory",
        AdvancedLogicKind.PlayerAction => "Player Action",
        AdvancedLogicKind.TeleportPlayer => "Teleport Player",
        AdvancedLogicKind.ResetRoundVariables => "Reset Round Variables",
        AdvancedLogicKind.PhysicsAction => "Physics Action",
        AdvancedLogicKind.NpcAction => "NPC Action",
        AdvancedLogicKind.EntityTemplate => "Entity Template",
        AdvancedLogicKind.EntityAction => "Entity Action",
        AdvancedLogicKind.QueryEntities => "Query Entities and Props",
        AdvancedLogicKind.QueryFilter => "Query Filter",
        AdvancedLogicKind.PropAction => "Prop Action",
        AdvancedLogicKind.RoundAction => "Round Action",
        AdvancedLogicKind.GameAction => "Game Action",
        AdvancedLogicKind.AddonProperty => "Addon Property",
        AdvancedLogicKind.AddonAction => "Addon Action",
        AdvancedLogicKind.AddonQuery => "Addon Query",
        AdvancedLogicKind.AddonEvent => "Addon Event",
        AdvancedLogicKind.Interaction => "Interaction",
        AdvancedLogicKind.BeforeEvent => "Before Event",
        AdvancedLogicKind.EventControl => "Event Control",
        AdvancedLogicKind.EntityEvent => "Entity Event",
        AdvancedLogicKind.CollisionEvent => "Collision Event",
        AdvancedLogicKind.NpcEvent => "NPC Event",
        AdvancedLogicKind.VariableEvent => "Variable Event",
        AdvancedLogicKind.RoundEvent => "Round Event",
        AdvancedLogicKind.RoundState => "Round State",
        AdvancedLogicKind.GetTick => "Get Tick",
        AdvancedLogicKind.GetGameTime => "Get Game Time",
        AdvancedLogicKind.GetDeltaTime => "Get Delta Time",
        _ => Kind.ToString()
    };
    public override string Description => "Advanced Logic Prop.";
    public override CustomPropCategory EditorCategory => CustomPropCategory.AdvancedLogic;
    public override Sprite Icon => Kind == AdvancedLogicKind.Interaction ? AdvancedLogicInteraction.EditorSprite : LogicPropIcon.Get(iconName);
    public override CustomPropField[] Fields => fields;

    public override AdvancedLogicData CreateDefault() => new()
    {
        actionId = Kind == AdvancedLogicKind.CustomInput ? 0 : -1,
        hudId = Kind is AdvancedLogicKind.Hud or AdvancedLogicKind.HudEvent ? 0 : -1,
        presentationId = Kind is AdvancedLogicKind.Sound or AdvancedLogicKind.Effect ? 0 : -1,
        presentationAsset = Kind switch { AdvancedLogicKind.Sound => "buttonClick", AdvancedLogicKind.Effect => "Spark", _ => "" },
        operation = Kind switch
        {
            AdvancedLogicKind.Math or AdvancedLogicKind.ModifyVariable => "Add",
            AdvancedLogicKind.Compare => "Equal",
            AdvancedLogicKind.Boolean => "And",
            AdvancedLogicKind.OnSignal => "RisingEdge",
            AdvancedLogicKind.Loop => "Repeat",
            AdvancedLogicKind.Constant or AdvancedLogicKind.Variable or AdvancedLogicKind.Convert => "Integer",
            AdvancedLogicKind.Random => "Integer",
            AdvancedLogicKind.Vector or AdvancedLogicKind.Color => "Compose",
            AdvancedLogicKind.String => "Concat",
            AdvancedLogicKind.Function => "Null",
            AdvancedLogicKind.Array or AdvancedLogicKind.Dictionary => "Create",
            AdvancedLogicKind.DetectorEvent => "Enter",
            AdvancedLogicKind.DetectorState => "Count",
            AdvancedLogicKind.PlayerEvent => "Spawned",
            AdvancedLogicKind.BeforeEvent => "Damage",
            AdvancedLogicKind.EntityEvent => "Spawned",
            AdvancedLogicKind.CollisionEvent => "Enter",
            AdvancedLogicKind.NpcEvent => "Spawned",
            AdvancedLogicKind.VariableEvent => "Integer",
            AdvancedLogicKind.EventControl => "Cancel",
            AdvancedLogicKind.QueryEntities => "AllEntities",
            AdvancedLogicKind.QueryFilter => "Type",
            AdvancedLogicKind.PropAction => "Activate",
            AdvancedLogicKind.SetProperty => "Velocity",
            AdvancedLogicKind.CustomInput => "Pressed",
            AdvancedLogicKind.Hud => "Create",
            AdvancedLogicKind.HudEvent => "Click",
            AdvancedLogicKind.Camera => "SetZoom",
            AdvancedLogicKind.Sound => "Play",
            AdvancedLogicKind.Effect => "Create",
            AdvancedLogicKind.RoundAction => "Start",
            AdvancedLogicKind.GameAction => "StartRound",
            AdvancedLogicKind.RoundEvent => "Started",
            AdvancedLogicKind.RoundState => "Number",
            AdvancedLogicKind.PhysicsAction => "ApplyImpulse",
            AdvancedLogicKind.NpcAction => "ClearTarget",
            AdvancedLogicKind.EntityTemplate => "Crate",
            AdvancedLogicKind.EntityAction => "Spawn",
            AdvancedLogicKind.GameProperty => "Health",
            AdvancedLogicKind.QueryPlayers => "AllPlayers",
            AdvancedLogicKind.PlayerAction => "Heal",
            _ => ""
        },
        a = Kind switch
        {
            AdvancedLogicKind.Select => "false",
            AdvancedLogicKind.String => "\"\"",
            AdvancedLogicKind.Branch or AdvancedLogicKind.Boolean or AdvancedLogicKind.BooleanToSignal or AdvancedLogicKind.WaitUntil => "false",
            AdvancedLogicKind.Variable => "score",
            AdvancedLogicKind.GetVariable or AdvancedLogicKind.SetVariable or AdvancedLogicKind.ModifyVariable => "\"score\"",
            AdvancedLogicKind.Sequence or AdvancedLogicKind.Function or AdvancedLogicKind.CustomEvent => "",
            AdvancedLogicKind.Timer or AdvancedLogicKind.WaitEvent => "1",
            AdvancedLogicKind.Return => "null",
            AdvancedLogicKind.GameProperty or AdvancedLogicKind.TeleportPlayer or AdvancedLogicKind.PlayerAction or AdvancedLogicKind.QueryInventory => "$player",
            AdvancedLogicKind.IsValid => "null",
            AdvancedLogicKind.QueryPlayers => "\"\"",
            AdvancedLogicKind.Raycast or AdvancedLogicKind.Overlap or AdvancedLogicKind.PhysicsAction or AdvancedLogicKind.NpcAction => "@0",
            AdvancedLogicKind.EntityTemplate => "LabCrate Variant",
            AdvancedLogicKind.Hud => "null",
            AdvancedLogicKind.Camera or AdvancedLogicKind.Sound or AdvancedLogicKind.Effect => "null",
            AdvancedLogicKind.GameAction => "null",
            AdvancedLogicKind.Interaction => "Interact",
            _ => "0"
        },
        b = Kind switch { AdvancedLogicKind.Boolean => "false", AdvancedLogicKind.WaitUntil => "1",
            AdvancedLogicKind.Random => "100",
            AdvancedLogicKind.String => "\"\"",
            AdvancedLogicKind.TeleportPlayer or AdvancedLogicKind.PhysicsAction or AdvancedLogicKind.EntityAction => "@0", AdvancedLogicKind.Raycast => "@1",
            AdvancedLogicKind.EntityTemplate => "badguys",
            AdvancedLogicKind.CustomInput => "F6",
            AdvancedLogicKind.Interaction => "",
            AdvancedLogicKind.Hud => "\"Objective\"",
            AdvancedLogicKind.Camera => "8",
            AdvancedLogicKind.Sound or AdvancedLogicKind.Effect => "@0",
            AdvancedLogicKind.PlayerAction => "20", AdvancedLogicKind.Overlap => "3", _ => "0" },
        c = Kind switch { AdvancedLogicKind.TeleportPlayer => "true", AdvancedLogicKind.Raycast => "100",
            AdvancedLogicKind.Random => "null",
            AdvancedLogicKind.CustomInput => "F7", AdvancedLogicKind.Interaction => "", _ => "1" }
    };

    protected override string Serialize(AdvancedLogicData data) => AdvancedLogicSerialization.Write(data, storedFields);

    protected override AdvancedLogicData Deserialize(string json) => ParseConfiguration(json) ?? CreateDefault();

    internal static AdvancedLogicData? ParseConfiguration(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.TrimStart()[0] != '{') return null;
        try
        {
            var data = new AdvancedLogicData();
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.version is < 0 or > AdvancedLogicData.CurrentVersion) return null;
            data.version = AdvancedLogicData.CurrentVersion;
            if (data.cameraDuration == "") data.cameraDuration = null;
            if (data.cameraCurve == "") data.cameraCurve = null;
            return data;
        }
        catch (ArgumentException) { return null; }
    }

    public override void CreateRuntime(GameObject gameObject, AdvancedLogicData data)
    {
        if (Kind == AdvancedLogicKind.Interaction)
        {
            gameObject.AddComponent<AdvancedLogicInteraction>().Configure(data);
            return;
        }
        if (Kind == AdvancedLogicKind.GameProperty && data.operation?.Trim().ToUpperInvariant() is "AIMPOSITION" or "AIMDIRECTION")
            LogicTickService.RequestPlayerAim();
        if (Kind is AdvancedLogicKind.GameProperty or AdvancedLogicKind.SetProperty &&
            data.operation?.Trim().ToUpperInvariant() is "POSITION" or "VELOCITY" or "ROTATION" or "ANGULARVELOCITY")
            LogicTickService.RequestPlayerMotion();
        if (Kind == AdvancedLogicKind.PlayerEvent && string.Equals(data.operation?.Trim(), "Damaged", StringComparison.OrdinalIgnoreCase))
            LogicTickService.RequestPlayerDamage();
        if (Kind == AdvancedLogicKind.BeforeEvent && string.Equals(data.operation?.Trim(), "Damage", StringComparison.OrdinalIgnoreCase))
            LogicTickService.RequestDamageControl();
        if (Kind == AdvancedLogicKind.BeforeEvent && string.Equals(data.operation?.Trim(), "ItemPickup", StringComparison.OrdinalIgnoreCase))
            LogicTickService.RequestPickupControl();
        if (Kind == AdvancedLogicKind.BeforeEvent && string.Equals(data.operation?.Trim(), "Respawn", StringComparison.OrdinalIgnoreCase))
            LogicTickService.RequestRespawnControl();
        if (Kind == AdvancedLogicKind.BeforeEvent && string.Equals(data.operation?.Trim(), "Death", StringComparison.OrdinalIgnoreCase))
            LogicTickService.RequestDeathControl();
        if (LogicTickService.CanSimulate || Kind == AdvancedLogicKind.CustomInput)
            gameObject.AddComponent<AdvancedLogicMarker>().Configure(Kind, data);
        if (Kind == AdvancedLogicKind.Hud) LogicTickService.RegisterHud();
        if (Kind is AdvancedLogicKind.Camera or AdvancedLogicKind.Sound or AdvancedLogicKind.Effect)
            LogicTickService.RegisterPresentation();
    }

    private static CustomPropField In => Integer("Execution In", "Execution ID", nameof(AdvancedLogicData.input), d => d.input, (d, n) => d.input = n, -1);
    private static CustomPropField Out => Output("Execution Out");
    private static CustomPropField Result => Integer("Value Out", "Value ID", nameof(AdvancedLogicData.result), d => d.result, (d, n) => d.result = n, -1);
    private static CustomPropField TransitionDuration() => Text("Duration (seconds)", "0.05–30 seconds", nameof(AdvancedLogicData.cameraDuration), d => d.cameraDuration, (d, s) => d.cameraDuration = s, display: value => value ?? "1");
    private static CustomPropField TransitionCurve() => ChoiceText("Curve", string.Join(", ", Enum.GetNames(typeof(CameraCurve))), nameof(AdvancedLogicData.cameraCurve), d => d.cameraCurve, (d, s) => d.cameraCurve = s, display: value => value ?? nameof(CameraCurve.EaseInOut));
    private static CustomPropField FunctionId => Integer("Function ID", "Nonnegative function identifier", nameof(AdvancedLogicData.functionId), d => d.functionId, (d, n) => d.functionId = n, -1);
    private static CustomPropField EventId => Integer("Event ID", "Nonnegative custom event identifier", nameof(AdvancedLogicData.eventId), d => d.eventId, (d, n) => d.eventId = n, -1);
    private static CustomPropField DetectorId => Integer("Detector ID", "ID configured in PlayerDetector", nameof(AdvancedLogicData.detectorId), d => d.detectorId, (d, n) => d.detectorId = n, -1);
    private static CustomPropField AddonId => Text("Addon ID", "plugin.guid/name@version", nameof(AdvancedLogicData.addonId), d => d.addonId, (d, s) => d.addonId = s.Trim());
    private static CustomPropField AddonArgument3 => C("Argument 3");
    private static CustomPropField Layers => ValueField("Layer mask", nameof(AdvancedLogicData.operation), d => d.operation, (d, s) => d.operation = s);
    private static CustomPropField Scope => ChoiceText("Scope", "Map, Round, Local, Event, Player [target], Entity [target]",
        nameof(AdvancedLogicData.scope), d => d.scope, (d, s) => d.scope = s,
        ["Map", "Round", "Local", "Event", "Player", "Entity"], display: value => value is null or "" ? "Map" : value);
    private static CustomPropField Output(string label) => Integer(label, "Execution ID", nameof(AdvancedLogicData.output), d => d.output, (d, n) => d.output = n, -1);
    private static CustomPropField Alternate(string label, string placeholder) => Integer(label, placeholder, nameof(AdvancedLogicData.alternate), d => d.alternate, (d, n) => d.alternate = n, -1);
    private static CustomPropField A(string label) => ValueField(label, nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s);
    private static CustomPropField B(string label) => ValueField(label, nameof(AdvancedLogicData.b), d => d.b, (d, s) => d.b = s);
    private static CustomPropField C(string label) => ValueField(label, nameof(AdvancedLogicData.c), d => d.c, (d, s) => d.c = s);

    private static CustomPropField ValueField(string label, string name, Func<AdvancedLogicData, string?> read,
        Action<AdvancedLogicData, string> write)
    {
        var field = Text(label, "Literal, @Value ID or $variable", name, read, write);
        field.IsValueInput = true;
        return field;
    }
    private static CustomPropField InputKey(string label, string placeholder, string name, Func<AdvancedLogicData, string?> read,
        Action<AdvancedLogicData, string> write)
    {
        var field = Text(label, placeholder, name, read, write);
        field.ChoiceSource = _ => CustomPropField.NamedChoices(Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>()
            .Where(AdvancedLogicNode.IsMapInputKey).Select(key => key.ToString()));
        return field;
    }

    private static CustomPropField SoundField()
    {
        var field = Text("Sound", "Game sound resource path", nameof(AdvancedLogicData.presentationAsset), d => d.presentationAsset, (d, s) => d.presentationAsset = s);
        field.ChoiceSource = _ => CustomPropField.NamedChoices(AdvancedLogicSoundResources.Paths);
        return field;
    }

    private static CustomPropField EffectField()
    {
        var field = Text("Effect", "Game particle effect name", nameof(AdvancedLogicData.presentationAsset), d => d.presentationAsset, (d, s) => d.presentationAsset = s);
        field.ChoiceSource = _ => CustomPropField.NamedChoices(AdvancedLogicEffectResources.Names);
        return field;
    }

    private static CustomPropField EntityPrefab()
    {
        var field = Text("Prefab or species", "Crate prefab name or NPC species", nameof(AdvancedLogicData.a), d => d.a, (d, s) => d.a = s);
        field.ChoiceSource = data => CustomPropField.NamedChoices(
            AdvancedLogicGameOperations.NormalizeOperation(AdvancedLogicKind.EntityTemplate, ((AdvancedLogicData)data).operation) == "NPC"
                ? NpcSpawnerRuntime.NpcNames() : WorldCratePrefabIds.VanillaNames);
        return field;
    }

    private static CustomPropField ChoiceText(string label, string placeholder, string name, Func<AdvancedLogicData, string?> read,
        Action<AdvancedLogicData, string> write, string[]? choices = null, Func<string?, string>? display = null)
    {
        var field = Text(label, placeholder, name, read, write, display);
        field.Choices = (choices ?? placeholder.Split(',')).Select(choice => choice.Trim())
            .Select(choice => (choice, choice)).ToArray();
        return field;
    }

    private static CustomPropField Text(string label, string placeholder, string name, Func<AdvancedLogicData, string?> read,
        Action<AdvancedLogicData, string> write, Func<string?, string>? display = null)
    {
        var field = CustomPropDefinition<AdvancedLogicData>.Text(label, placeholder, data =>
        {
            var value = read(data);
            return display?.Invoke(value) ?? value ?? "";
        }, write);
        field.DataBinding = (name, data => read((AdvancedLogicData)data));
        return field;
    }

    private static CustomPropField Integer(string label, string placeholder, string name, Func<AdvancedLogicData, int> read,
        Action<AdvancedLogicData, int> write, int minimum)
    {
        var field = CustomPropDefinition<AdvancedLogicData>.Integer(label, placeholder, read, write, minimum);
        field.DataBinding = (name, data => read((AdvancedLogicData)data));
        return field;
    }

    private static CustomPropField Float(string label, string placeholder, string name, Func<AdvancedLogicData, float> read,
        Action<AdvancedLogicData, float> write, float minimum)
    {
        var field = CustomPropDefinition<AdvancedLogicData>.Float(label, placeholder, read, write, minimum);
        field.DataBinding = (name, data => read((AdvancedLogicData)data));
        return field;
    }

    private static CustomPropField Boolean(string label, string name, Func<AdvancedLogicData, bool> read,
        Action<AdvancedLogicData, bool> write) =>
        new(label, "", CustomPropFieldType.Boolean,
            data => read((AdvancedLogicData)data) ? "true" : "false",
            (data, value) => write((AdvancedLogicData)data, bool.Parse(value)))
        { DataBinding = (name, data => read((AdvancedLogicData)data)) };

    private CustomPropField Operation(string label, string choices)
    {
        var field = ChoiceText(label, choices, nameof(AdvancedLogicData.operation), d => d.operation, (d, s) => d.operation = s);
        field.Choices = field.Choices!.Select(choice =>
        {
            var aliases = string.Join(" ", AdvancedLogicGameOperations.AliasesFor(Kind, choice.Value));
            return (aliases.Length == 0 ? choice.Name : $"{choice.Name} ({aliases})", choice.Value);
        }).ToArray();
        return field;
    }

    private CustomPropField ComputationOperation(AdvancedLogicKind kind) =>
        Operation("Operation", AdvancedLogicGameOperations.Choices(kind));
}

internal sealed class AdvancedLogicMarker : MonoBehaviour
{
    private AdvancedLogicRuntime? runtime;
    private AdvancedLogicNode? node;

    internal void Configure(AdvancedLogicKind kind, AdvancedLogicData data)
    {
        try
        {
            node = new AdvancedLogicNode(gameObject.name, kind, data);
            runtime = LogicTickService.Advanced;
            runtime.Register(node);
            if (kind is AdvancedLogicKind.OnSignal or AdvancedLogicKind.ReadSignal or AdvancedLogicKind.SignalToBoolean)
                LogicTickService.ObserveLegacySignals();
        }
        catch (InvalidOperationException error)
        {
            LogicTickService.Advanced.ReportConfiguration(gameObject.name, error.Message, $"{kind} {data.operation}");
        }
    }

    private void OnDestroy()
    {
        if (node != null) runtime?.Unregister(node);
    }
}
