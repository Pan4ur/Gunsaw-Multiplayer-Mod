using Kind = AdvancedLogicKind;
using Type = AdvancedLogicType;

internal static class AdvancedLogicGameOperations
{
    [Flags]
    internal enum Mode { Offline = 1, Multiplayer = 2, Headless = 4, All = Offline | Multiplayer | Headless }
    internal enum Context { Map, Host, PlayerOwner, ClientPresentation }
    internal enum Cost { Direct, SceneQuery, Physics, Spawn, SceneChange }

    internal readonly struct Input(string label, string expected, Type? type, bool optional = false)
    {
        internal readonly string Label = label;
        internal readonly string Expected = expected;
        internal readonly Type? Type = type;
        internal readonly bool Optional = optional;
        internal Input(string label, Type type) : this(label, type.ToString(), type) { }
    }

    internal sealed class Definition(string name, Input[] inputs, Type? result, Context context, Cost cost, Mode modes,
        bool dynamicResult = false)
    {
        internal readonly string Id = name.ToUpperInvariant();
        internal readonly string Name = name;
        internal readonly Input[] Inputs = inputs;
        internal readonly Type? Result = result;
        internal readonly bool HasResult = result.HasValue || dynamicResult;
        internal readonly Context RequiredContext = context;
        internal readonly Cost OperationCost = cost;
        internal readonly Mode SupportedModes = modes;
    }

    internal readonly struct Family(int argumentSlots, int resultField, bool canWrite, Definition[] operations,
        int[]? argumentFields = null, bool fixedOperation = false)
    {
        internal readonly int[] ArgumentFields = argumentFields ?? Enumerable.Range(2, argumentSlots).ToArray();
        internal readonly int ResultField = resultField;
        internal readonly bool CanWrite = canWrite;
        internal readonly Dictionary<string, Definition> Operations = operations.ToDictionary(entry => entry.Id, StringComparer.OrdinalIgnoreCase);
        internal readonly string Choices = string.Join(", ", operations.Select(operation => operation.Name));
        internal readonly Definition? FixedOperation = fixedOperation ? operations[0] : null;
    }

    private static readonly Input entity = new("Entity", "EntityRef, NpcRef, PlayerRef or PropRef", null);
    private static readonly Input body = new("Body", "EntityRef, NpcRef or PlayerRef", null);
    private static readonly Input npc = new("NPC", "NpcRef or EntityRef", null);
    private static readonly Input player = new("Player", Type.PlayerRef);
    private static readonly Input prop = new("Prop", Type.PropRef);
    private static readonly Input position = new("Position", Type.Vector2);
    private static readonly Input center = new("Center", Type.Vector2);
    private static readonly Input area = new("Radius or box size", "Float or Vector2", null);
    private static readonly Input tag = new("Tag", Type.String);
    private static readonly Input team = new("Team", Type.String);
    private static readonly Input array = new("Source", Type.Array);
    private static readonly Input amount = new("Amount", Type.Float);
    private static readonly Input score = new("Score", Type.Integer);
    private static readonly Input recipient = new("Recipient", "PlayerRef or Null (all players)", null);
    private static readonly Input duration = new("Duration (seconds)", Type.Float);
    private static readonly Input layerMask = new("Layer mask", "Optional signed integer bit mask", Type.Integer, optional: true);
    private static readonly Input number = new("Value", Type.Float);
    private static readonly Input vector = new("Vector", Type.Vector2);
    private static readonly Input otherVector = new("Other vector", Type.Vector2);
    private static readonly Input text = new("Text", Type.String);
    private static readonly Input color = new("Color", Type.Color);
    private static readonly Input fraction = new("Fraction", Type.Float);
    private static readonly Input seed = new("Seed", "Integer or Null", null, optional: true);

    private static readonly Dictionary<Kind, Family> families = new()
    {
        [Kind.Select] = new(3, 3, false,
            [Compute("Select", [new("Condition", Type.Boolean), new("True value", "Any", null), new("False value", "Any", null)])],
            argumentFields: [0, 1, 2], fixedOperation: true),
        [Kind.Random] = new(3, 6, true,
        [
            Compute("Integer", [new("Min", Type.Integer), new("Max", Type.Integer), seed], Type.Integer),
            Compute("Float", [new("Min", Type.Float), new("Max", Type.Float), seed], Type.Float),
            Compute("Item", [new("Collection", "Array or Dictionary", null), seed])
        ]),
        [Kind.Vector] = new(3, 4, false,
        [
            Compute("Compose", [new("X", Type.Float), new("Y", Type.Float)], Type.Vector2),
            Compute("GetX", [vector], Type.Float), Compute("GetY", [vector], Type.Float),
            Compute("Add", [vector, otherVector], Type.Vector2), Compute("Subtract", [vector, otherVector], Type.Vector2),
            Compute("Multiply", [vector, number], Type.Vector2), Compute("Divide", [vector, number], Type.Vector2),
            Compute("Normalize", [vector], Type.Vector2), Compute("Length", [vector], Type.Float),
            Compute("Distance", [vector, otherVector], Type.Float), Compute("Dot", [vector, otherVector], Type.Float),
            Compute("Rotate", [vector, new("Radians", Type.Float)], Type.Vector2),
            Compute("Angle", [vector, otherVector], Type.Float),
            Compute("Lerp", [vector, otherVector, fraction], Type.Vector2)
        ], argumentFields: [1, 2, 3]),
        [Kind.String] = new(3, 4, false,
        [
            Compute("Concat", [text, new("Suffix", Type.String)], Type.String),
            Compute("Format", [new("Pattern", Type.String), new("Arguments", "Value or Array", null)], Type.String),
            Compute("Length", [text], Type.Integer), Compute("Contains", [text, new("Search", Type.String)], Type.Boolean),
            Compute("StartsWith", [text, new("Prefix", Type.String)], Type.Boolean),
            Compute("EndsWith", [text, new("Suffix", Type.String)], Type.Boolean),
            Compute("Substring", [text, new("Start", Type.Integer), new("Length", Type.Integer)], Type.String),
            Compute("Replace", [text, new("Search", Type.String), new("Replacement", Type.String)], Type.String),
            Compute("Split", [text, new("Separator", Type.String)], Type.Array),
            Compute("Join", [array, new("Separator", Type.String)], Type.String),
            Compute("Uppercase", [text], Type.String), Compute("Lowercase", [text], Type.String), Compute("Trim", [text], Type.String)
        ], argumentFields: [1, 2, 3]),
        [Kind.Color] = new(3, 4, false,
        [
            Compute("Compose", [new("Red", Type.Float), new("Green", Type.Float), new("Blue", Type.Float)], Type.Color),
            Compute("GetRed", [color], Type.Float), Compute("GetGreen", [color], Type.Float),
            Compute("GetBlue", [color], Type.Float), Compute("GetAlpha", [color], Type.Float),
            Compute("WithRed", [color, number], Type.Color), Compute("WithGreen", [color, number], Type.Color),
            Compute("WithBlue", [color, number], Type.Color), Compute("WithAlpha", [color, number], Type.Color),
            Compute("Lerp", [color, new("Other color", Type.Color), fraction], Type.Color)
        ], argumentFields: [1, 2, 3]),
        [Kind.GameProperty] = new(1, 2, false, AdvancedLogicGameProperties.Definitions
            .Select(property => Property(property, write: false)).ToArray(), argumentFields: [1]),
        [Kind.SetProperty] = new(2, -1, true, AdvancedLogicGameProperties.Definitions
            .Where(property => property.Write != AdvancedLogicGameProperties.WriteMode.ReadOnly)
            .Select(property => Property(property, write: true)).ToArray()),
        [Kind.PlayerAction] = new(3, -1, true, AdvancedLogicPlayerOperations.Definitions.Where(entry => entry.Operation < AdvancedPlayerOperation.Teleport).Select(entry =>
            new Definition(entry.Operation.ToString(), entry.Inputs, null,
                entry.Operation == AdvancedPlayerOperation.ChangeTeam ? Context.Map : Context.PlayerOwner,
                entry.Operation is AdvancedPlayerOperation.Respawn or AdvancedPlayerOperation.RestoreBody or AdvancedPlayerOperation.ChangeSpecies ? Cost.Spawn : Cost.Direct,
                entry.Operation is AdvancedPlayerOperation.Respawn or AdvancedPlayerOperation.SetLives
                    ? Mode.Multiplayer | Mode.Headless : Mode.All)).ToArray()),
        [Kind.PhysicsAction] = new(2, -1, true,
        [
            Action("ApplyForce", [body, new("Force", Type.Vector2)], Cost.Physics),
            Action("ApplyImpulse", [body, new("Impulse", Type.Vector2)], Cost.Physics),
            Action("ApplyTorque", [body, new("Torque", Type.Float)], Cost.Physics),
            Action("Attach", [body, new("Anchor", "EntityRef, NpcRef, PlayerRef or Null", null)], Cost.Physics),
            Action("Detach", [body], Cost.Physics),
            Action("WatchCollisions", [body, new("Watch", Type.Boolean)], Cost.Physics)
        ]),
        [Kind.NpcAction] = new(2, -1, true,
        [
            Action("SetTarget", [npc, new("Target", body.Expected, null)]), Action("ClearTarget", [npc]),
            Action("SetAIEnabled", [npc, new("AI enabled", Type.Boolean)]), Action("SetTeam", [npc, team]),
            Action("SetAggression", [npc, new("Aggressive", Type.Boolean)]), Action("MoveTo", [npc, position]),
            Action("MoveToWithAI", [npc, position]),
            Action("StopMoving", [npc]), Action("SetWeapon", [npc, new("Weapon", Type.String)]),
            Action("SetFacingDirection", [npc, new("Direction (-1 left, 1 right)", Type.Float)]),
            Action("LookAt", [npc, new("Look position (world)", Type.Vector2)]),
            Action("LookAtAngle", [npc, new("Look angle (degrees, 0 right)", Type.Float)]),
            Action("LookAtSmooth", [npc, new("Look position (world)", Type.Vector2)]),
            Action("LookAtAngleSmooth", [npc, new("Look angle (degrees, 0 right)", Type.Float)]),
            Action("LookUnlock", [npc])
        ]),
        [Kind.EntityAction] = new(2, 6, true,
        [
            Action("Spawn", [new("Template ID", Type.Integer), position], Cost.Spawn, Type.EntityRef),
            Action("Clone", [new("Entity", Type.EntityRef), position], Cost.Spawn, Type.EntityRef),
            Action("Destroy", [new("Entity", Type.EntityRef)]),
            Action("AddTag", [entity, tag]), Action("RemoveTag", [entity, tag]),
            Action("Damage", [entity, amount]), Action("Heal", [entity, amount]),
            Action("Activate", [entity]), Action("Deactivate", [entity])
        ]),
        [Kind.QueryEntities] = new(2, 5, false,
        [
            Query("AllEntities", []), Query("EntitiesByType", [new("Type", Type.String)]), Query("EntitiesByTag", [tag]),
            Query("EntitiesInArea", [center, area], Cost.Physics), Query("PropsByType", [new("Prop type", Type.String)]),
            Query("PropsByUID", [new("Prop UID", Type.String)]), Query("PropsByTag", [tag]),
            Query("NpcByUID", [new("NPC UID", Type.String)], Cost.Direct)
        ]),
        [Kind.QueryFilter] = new(3, 7, false,
        [
            Query("Type", [array, new("Type", Type.String)]), Query("Team", [array, team]),
            Query("State", [array, new("State", Type.String)]), Query("Tag", [array, tag]),
            Query("WithinRadius", [array, center, new("Radius", Type.Float)]),
            Query("WithinBox", [array, center, new("Box size", Type.Vector2)]), Query("OwnedBy", [array, player])
        ]),
        [Kind.PropAction] = new(2, -1, true,
        [
            Action("Activate", [prop, new("Activation ID", Type.Integer)]),
            Action("SetEnabled", [prop, new("Enabled", Type.Boolean)]), Action("SetMessage", [prop, new("Message", Type.String)])
        ]),
        [Kind.QueryPlayers] = new(1, 4, false,
        [
            Query("AllPlayers", []), Query("AlivePlayers", []), Query("PlayersInTeam", [team])
        ]),
        [Kind.QueryNpcs] = new(0, 2, false, [Query("AllNpcs", [])], fixedOperation: true),
        [Kind.QueryInventory] = new(1, 3, false, [Query("Inventory", [player], Cost.Direct)],
            argumentFields: [1], fixedOperation: true),
        [Kind.Raycast] = new(4, -1, false,
            [new("Raycast", [new("Origin", Type.Vector2), new("Direction", Type.Vector2), new("Distance", Type.Float), layerMask],
                null, Context.Map, Cost.Physics, Mode.All)], argumentFields: [1, 2, 3, 5], fixedOperation: true),
        [Kind.Overlap] = new(3, 5, false, [Query("Overlap", [center, area, layerMask], Cost.Physics)],
            argumentFields: [1, 2, 3], fixedOperation: true),
        [Kind.TeleportPlayer] = new(3, -1, true,
            [new("Teleport", [player, position, new("Reset velocity", Type.Boolean)], null, Context.PlayerOwner, Cost.Direct, Mode.All)],
            argumentFields: [1, 2, 3], fixedOperation: true),
        [Kind.Camera] = new(3, -1, true,
        [
            Present("SetPosition", [recipient, position]), Present("FollowEntity", [recipient, entity]),
            Present("SetZoom", [recipient, new("Zoom", Type.Float)]),
            Present("Shake", [recipient, new("Strength", Type.Float), duration]), Present("Reset", [recipient]),
            Present("SmoothZoom", [recipient, new("Zoom", Type.Float)]), Present("SmoothPosition", [recipient, position]),
            Present("SmoothReset", [recipient])
        ]),
        [Kind.Hud] = new(2, -1, true,
        [
            Present("Create", [new("Audience target", "PlayerRef, team name or Null", null), new("Content", "Text, image ID or progress", null)]),
            Present("Update", [new("Audience target", "PlayerRef, team name or Null", null), new("Content", "Text, image ID or progress", null)]),
            Present("Show", []), Present("Hide", []), Present("Destroy", []),
            Present("Open UI", [new("Audience target", "PlayerRef, team name or Null", null)]),
            Present("Close UI", [new("Audience target", "PlayerRef, team name or Null", null)])
        ], argumentFields: [5, 6]),
        [Kind.Sound] = new(2, -1, true,
        [
            Present("Play", [recipient, position]), Present("Stop", []),
            Present("SetVolume", [new("Volume", Type.Float)]), Present("SetPitch", [new("Pitch", Type.Float)])
        ], argumentFields: [3, 4]),
        [Kind.Effect] = new(3, -1, true,
        [
            Present("Create", [recipient, position, duration]), Present("Destroy", [])
        ], argumentFields: [3, 4, 8]),
        [Kind.RoundAction] = new(0, -1, true, [Action("Start", []), Action("End", []), Action("Restart", [])]),
        [Kind.GameAction] = new(2, -1, true,
        [
            Action("StartRound", []), Action("EndRound", []), Action("RestartRound", []),
            Action("RestartLevel", [], Cost.SceneChange), Action("SetScore", [player, score]), Action("AddScore", [player, score]),
            Action("ResetScores", []), Action("SetWinner", [new("Winner", "PlayerRef, Array, team name or Null", null)]),
            new("ChangeMap", [new("Map", Type.String)], null, Context.Host, Cost.SceneChange, Mode.Multiplayer | Mode.Headless)
        ])
    };

    private static Definition Action(string name, Input[] inputs, Cost cost = Cost.Direct, Type? result = null) =>
        new(name, inputs, result, Context.Map, cost, Mode.All);

    private static Definition Compute(string name, Input[] inputs, Type? result = null) =>
        new(name, inputs, result, Context.Map, Cost.Direct, Mode.All, dynamicResult: result == null);

    private static Definition Query(string name, Input[] inputs, Cost cost = Cost.SceneQuery) =>
        new(name, inputs, Type.Array, Context.Map, cost, Mode.All);

    private static Definition Present(string name, Input[] inputs) =>
        new(name, inputs, null, Context.ClientPresentation, Cost.Direct, Mode.All);

    private static Definition Property(AdvancedLogicGameProperties.Property property, bool write)
    {
        var target = write ? property.WriteTarget : property.Target;
        var inputType = target == AdvancedLogicGameProperties.Target.Player ? Type.PlayerRef
            : target == AdvancedLogicGameProperties.Target.Prop ? Type.PropRef : (Type?)null;
        var targetTypes = new List<string>(4);
        if ((target & AdvancedLogicGameProperties.Target.Player) != 0) targetTypes.Add(nameof(Type.PlayerRef));
        if ((target & AdvancedLogicGameProperties.Target.Body) != 0) targetTypes.Add(nameof(Type.NpcRef));
        if ((target & (AdvancedLogicGameProperties.Target.Body | AdvancedLogicGameProperties.Target.Entity)) != 0)
            targetTypes.Add(nameof(Type.EntityRef));
        if ((target & AdvancedLogicGameProperties.Target.Prop) != 0) targetTypes.Add(nameof(Type.PropRef));
        var input = new Input("Target", string.Join(" or ", targetTypes), inputType);
        var context = property.Write == AdvancedLogicGameProperties.WriteMode.OwnerCommand && write ? Context.PlayerOwner : Context.Map;
        var modes = write && property.Write == AdvancedLogicGameProperties.WriteMode.Offline ? Mode.Offline : Mode.All;
        var cost = write && property.Write is AdvancedLogicGameProperties.WriteMode.HostPhysics or AdvancedLogicGameProperties.WriteMode.WorldPhysics
            ? Cost.Physics : Cost.Direct;
        return write ? new Definition(property.Name, [input, new("New value", property.Type)], null, context, cost, modes)
            : new Definition(property.Name, [input], property.Type, context, cost, modes);
    }

    internal static bool TryGetFamily(Kind kind, out Family family) => families.TryGetValue(kind, out family);

    internal static string Choices(Kind kind) => families[kind].Choices;

    private static readonly Dictionary<Kind, (string Symbol, string Operation)[]> operationAliases = new()
    {
        [Kind.Math] = [("+", "ADD"), ("-", "SUBTRACT"), ("*", "MULTIPLY"), ("×", "MULTIPLY"),
            ("/", "DIVIDE"), ("÷", "DIVIDE"), ("%", "MODULO"), ("**", "POWER"), ("√", "SQUAREROOT"),
            ("&", "AND"), ("|", "OR"), ("^", "XOR"), ("~", "NOT"), ("<<", "LEFTSHIFT"), (">>", "RIGHTSHIFT")],
        [Kind.Compare] = [("==", "EQUAL"), ("=", "EQUAL"), ("!=", "NOTEQUAL"), ("≠", "NOTEQUAL"),
            ("<>", "NOTEQUAL"), (">", "GREATER"), (">=", "GREATEROREQUAL"), ("≥", "GREATEROREQUAL"),
            ("<", "LESS"), ("<=", "LESSOREQUAL"), ("≤", "LESSOREQUAL"), ("≈", "APPROXIMATELYEQUAL")],
        [Kind.Boolean] = [("&&", "AND"), ("&", "AND"), ("||", "OR"), ("|", "OR"), ("^", "XOR"), ("!", "NOT")],
        [Kind.ModifyVariable] = [("=", "SET"), ("+", "ADD"), ("+=", "ADD"), ("-", "SUBTRACT"), ("-=", "SUBTRACT"),
            ("*", "MULTIPLY"), ("*=", "MULTIPLY"), ("/", "DIVIDE"), ("/=", "DIVIDE"), ("%", "MODULO"), ("%=", "MODULO"),
            ("!", "TOGGLE")],
        [Kind.Vector] = [("+", "ADD"), ("-", "SUBTRACT"), ("*", "MULTIPLY"), ("×", "MULTIPLY"),
            ("/", "DIVIDE"), ("÷", "DIVIDE"), ("·", "DOT")],
        [Kind.String] = [("+", "CONCAT")]
    };

    internal static string NormalizeOperation(Kind kind, string? name)
    {
        var value = name?.Trim() ?? "";
        if (operationAliases.TryGetValue(kind, out var aliases))
            foreach (var (symbol, operation) in aliases)
                if (value == symbol) return operation;
        return value.ToUpperInvariant();
    }

    internal static IEnumerable<string> AliasesFor(Kind kind, string name)
    {
        if (!operationAliases.TryGetValue(kind, out var aliases)) yield break;
        foreach (var (symbol, operation) in aliases)
            if (string.Equals(name, operation, StringComparison.OrdinalIgnoreCase)) yield return symbol;
    }

    internal static bool TryGet(Kind kind, string? name, out Definition definition)
    {
        definition = null!;
        if (!families.TryGetValue(kind, out var family)) return false;
        if (family.FixedOperation == null) return family.Operations.TryGetValue(NormalizeOperation(kind, name), out definition!);
        definition = family.FixedOperation;
        return true;
    }

    internal static int ArgumentCount(Kind kind, Definition operation, AdvancedLogicData data) =>
        kind == Kind.Sound && operation.Id == "PLAY"
            && data.soundMode?.Trim().StartsWith("Spatial", StringComparison.OrdinalIgnoreCase) != true
            ? 1 : operation.Inputs.Length;
}
