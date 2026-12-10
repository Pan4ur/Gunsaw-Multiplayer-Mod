from dataclasses import dataclass

from .map_project import snake


VALUE_TYPES = {
    name.lower(): name for name in (
        "Null", "Integer", "Float", "Boolean", "String", "Vector2", "Color", "ExecutionRef",
        "Array", "Dictionary", "PlayerRef", "EntityRef", "NpcRef", "PropRef",
    )
}
VALUE_TYPES.update({"none": "Null", "int": "Integer", "bool": "Boolean", "str": "String",
                    "list": "Array", "dict": "Dictionary"})


def value_type(name):
    if name is None or name is type(None):
        return "Null"
    if isinstance(name, type):
        name = name.__name__
    result = VALUE_TYPES.get(name.strip().lower()) if isinstance(name, str) else None
    if result is None:
        raise ValueError(f"unknown Gunsaw value type {name!r}")
    return result


@dataclass(frozen=True)
class Operation:
    kind: str
    operation: str | None = None
    fields: tuple = ()
    result: str | None = None
    executes: bool = False
    options: tuple = ()
    defaults: tuple = ()


OPERATIONS = {
    "constant": Operation("Constant", fields=("value",), result="value", options=(("type", "operation"),)),
    "convert": Operation("Convert", fields=("value",), result="value", options=(("type", "operation"),)),
    "vector": Operation("Vector", "Compose", ("x", "y"), "Vector2"),
    "color": Operation("Color", "Compose", ("red", "green", "blue"), "Color"),
    "tick": Operation("GetTick", result="Integer"),
    "game_time": Operation("GetGameTime", result="Float"),
    "delta_time": Operation("GetDeltaTime", result="Float"),
    "current_execution": Operation("GetExecution", result="ExecutionRef"),
    "is_valid": Operation("IsValid", fields=("reference",), result="Boolean"),
    "get_property": Operation("GameProperty", fields=("target",), result="value",
                              options=(("property", "operation"),)),
    "cancel_execution": Operation("CancelExecution", fields=("execution",), executes=True),
    "reset_round_variables": Operation("ResetRoundVariables", executes=True),
    "teleport_player": Operation("TeleportPlayer", fields=("player", "position", "reset_velocity"),
                                 executes=True, defaults=(("reset_velocity", True),)),
    "npc_position": Operation("SetProperty", "Position", ("npc", "position"), executes=True),
    "event_cancel": Operation("EventControl", "Cancel", executes=True),
    "event_set_amount": Operation("EventControl", "SetAmount", ("amount",), executes=True),
    "event_set_position": Operation("EventControl", "SetPosition", ("position",), executes=True),
    "entity_spawn": Operation("EntityAction", "Spawn", ("template", "position"), "EntityRef", True),
    "entity_clone": Operation("EntityAction", "Clone", ("entity", "position"), "EntityRef", True),
    "read_signal": Operation("ReadSignal", result="Boolean", options=(("signal", "alternate"),)),
    "signal_to_boolean": Operation("SignalToBoolean", result="Boolean", options=(("signal", "alternate"),)),
    "execution_to_signal": Operation("ExecutionToSignal", executes=True, options=(("signal", "alternate"),)),
    "boolean_to_signal": Operation("BooleanToSignal", fields=("active",), executes=True,
                                   options=(("signal", "alternate"),)),
    "detector_count": Operation("DetectorState", "Count", result="Integer", options=(("detector", "detectorId"),)),
    "detector_occupied": Operation("DetectorState", "IsOccupied", result="Boolean",
                                   options=(("detector", "detectorId"),)),
    "query_npcs": Operation("QueryNpcs", result="Array", executes=True),
    "query_inventory": Operation("QueryInventory", fields=("player",), result="Array", executes=True),
    "overlap": Operation("Overlap", fields=("center", "area"), result="Array", executes=True,
                         options=(("layers", "operation"),), defaults=(("layers", ""),)),
    "random_int": Operation("Random", "Integer", ("minimum", "maximum", "seed"), "Integer", True,
                             defaults=(("seed", None),)),
    "random_float": Operation("Random", "Float", ("minimum", "maximum", "seed"), "Float", True,
                               defaults=(("seed", None),)),
    "random_item": Operation("Random", "Item", ("collection", "seed"), "value", True,
                              defaults=(("seed", None),)),
    "wait_until": Operation("WaitUntil", fields=("condition", "timeout"), executes=True),
    "debug_format": Operation("Debug", "Format", ("value",), executes=True, options=(("format", "b"),)),
    "debug_context": Operation("Debug", "Context", executes=True),
    "debug_variables": Operation("Debug", "Variables", executes=True),
}
ALTERNATE_ACTIONS = {
    "CallFunction", "TeleportPlayer", "PlayerAction", "RoundAction", "PhysicsAction", "NpcAction",
    "EntityAction", "PropAction", "Hud", "Camera", "SetProperty", "QueryFilter", "Sound", "Effect",
    "GameAction", "AddonAction", "AddonQuery", "Random", "WaitUntil", "WaitEvent",
}

for method, kind, result, executes in (
    ("addon_property", "AddonProperty", "value", False),
    ("addon_action", "AddonAction", None, True),
    ("addon_query", "AddonQuery", "value", True),
):
    OPERATIONS[method] = Operation(kind, fields=("arg1", "arg2", "arg3"), result=result, executes=executes,
                                   options=(("addon", "addonId"),),
                                   defaults=(("arg1", None), ("arg2", None), ("arg3", None)))


def add_family(kind, prefix, definitions, *, executes=False):
    for operation, fields, result in definitions:
        OPERATIONS[f"{prefix}{snake(operation)}"] = Operation(
            kind, operation, tuple(fields.split()), result, executes
        )


add_family("RoundState", "round_", [
    ("Number", "", "Integer"), ("IsActive", "", "Boolean"), ("TimeRemaining", "", "Float"),
    ("HasResult", "", "Boolean"), ("Winner", "", "value"),
])
add_family("QueryPlayers", "query_", [
    ("AllPlayers", "", "Array"), ("AlivePlayers", "", "Array"), ("PlayersInTeam", "team", "Array"),
], executes=True)
add_family("QueryEntities", "query_", [
    ("AllEntities", "", "Array"), ("EntitiesByType", "type", "Array"), ("EntitiesByTag", "tag", "Array"),
    ("EntitiesInArea", "center area", "Array"), ("PropsByType", "type", "Array"),
    ("PropsByUID", "uid", "Array"), ("PropsByTag", "tag", "Array"), ("NpcByUID", "uid", "Array"),
], executes=True)
add_family("QueryFilter", "filter_", [
    ("Type", "collection type", "Array"), ("Team", "collection team", "Array"),
    ("State", "collection state", "Array"), ("Tag", "collection tag", "Array"),
    ("WithinRadius", "collection center radius", "Array"), ("WithinBox", "collection center size", "Array"),
    ("OwnedBy", "collection player", "Array"),
], executes=True)
add_family("Math", "", [
    (operation, "value", "value")
    for operation in ("Abs", "Sign", "Floor", "Ceil", "Round", "Sin", "Cos", "Tan", "Asin", "Acos", "Atan")
] + [
    ("Min", "a b", "value"), ("Max", "a b", "value"), ("Clamp", "value minimum maximum", "value"),
    ("Lerp", "a b fraction", "Float"), ("Atan2", "y x", "Float"),
])
OPERATIONS["sqrt"] = Operation("Math", "SquareRoot", ("value",), "Float")
OPERATIONS["approximately_equal"] = Operation("Compare", "ApproximatelyEqual", ("a", "b"), "Boolean")
add_family("Boolean", "", [(op, "a b", "Boolean") for op in ("Xor", "Nand", "Nor", "Xnor")])
add_family("Vector", "vector_", [
    ("GetX", "vector", "Float"), ("GetY", "vector", "Float"), ("Length", "vector", "Float"),
    ("Normalize", "vector", "Vector2"), ("Add", "a b", "Vector2"), ("Subtract", "a b", "Vector2"),
    ("Distance", "a b", "Float"), ("Dot", "a b", "Float"), ("Angle", "a b", "Float"),
    ("Multiply", "vector scalar", "Vector2"), ("Divide", "vector scalar", "Vector2"),
    ("Rotate", "vector radians", "Vector2"), ("Lerp", "a b fraction", "Vector2"),
])
add_family("Color", "color_", [
    (f"Get{channel}", "color", "Float") for channel in ("Red", "Green", "Blue", "Alpha")
] + [
    (f"With{channel}", "color value", "Color") for channel in ("Red", "Green", "Blue", "Alpha")
] + [("Lerp", "a b fraction", "Color")])
add_family("String", "text_", [
    ("Length", "text", "Integer"), ("Substring", "text start count", "String"),
    ("Replace", "text search replacement", "String"), ("Split", "text separator", "Array"),
    ("Join", "collection separator", "String"),
])
add_family("Array", "array_", [
    ("Get", "collection index", "value"), ("Length", "collection", "Integer"),
    ("Contains", "collection value", "Boolean"), ("IndexOf", "collection value", "Integer"),
])
add_family("Array", "array_", [
    ("Create", "", "Array"), ("Set", "collection index value", None), ("Push", "collection value", None),
    ("Pop", "collection", "value"), ("Insert", "collection index value", None),
    ("RemoveAt", "collection index", "value"), ("RemoveValue", "collection value", "Boolean"),
    ("Clear", "collection", None), ("Sort", "collection", None), ("Reverse", "collection", None),
    ("Shuffle", "collection", None), ("Copy", "collection", "Array"), ("Slice", "collection start count", "Array"),
], executes=True)
add_family("Dictionary", "dict_", [
    ("Get", "collection key", "value"), ("GetOrDefault", "collection key default", "value"),
    ("ContainsKey", "collection key", "Boolean"), ("Count", "collection", "Integer"),
])
add_family("Dictionary", "dict_", [
    ("Create", "", "Dictionary"), ("Set", "collection key value", None), ("Remove", "collection key", "Boolean"),
    ("Clear", "collection", None), ("Keys", "collection", "Array"), ("Values", "collection", "Array"),
    ("Copy", "collection", "Dictionary"),
], executes=True)

OPERATIONS["query_players"] = OPERATIONS["query_all_players"]
OPERATIONS["query_entities"] = OPERATIONS["query_all_entities"]
OPERATIONS["get_tick"] = OPERATIONS["tick"]
OPERATIONS["get_game_time"] = OPERATIONS["game_time"]
OPERATIONS["get_delta_time"] = OPERATIONS["delta_time"]
OPERATIONS["random_integer"] = OPERATIONS["random_int"]
RANDOM_INTEGER_METHODS = frozenset({"random_int", "random_integer"})

COLLECTION_METHODS = {
    "Array": {"append": "array_push", "pop": "array_pop", "clear": "array_clear", "copy": "array_copy",
              "insert": "array_insert", "index": "array_index_of", "reverse": "array_reverse",
              "sort": "array_sort", "remove": "array_remove_value"},
    "Dictionary": {"get": "dict_get_or_default", "keys": "dict_keys", "values": "dict_values",
                   "clear": "dict_clear", "copy": "dict_copy"},
    "String": {"split": "text_split", "replace": "text_replace"},
}
OPERATIONS["dict_get_or_default"] = Operation("Dictionary", "GetOrDefault",
                                             ("collection", "key", "default"), "value",
                                             defaults=(("default", None),))
