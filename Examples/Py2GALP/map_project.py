import ast
import inspect
import json
import linecache
import re
import textwrap
from contextvars import ContextVar
from pathlib import Path
from typing import TYPE_CHECKING, Any

from .galp import Map, PREFIX, _object, _stored, arguments, literal, unpack_arguments

if TYPE_CHECKING:
    from .gunsaw import _CompactOperations
else:
    _CompactOperations = object

active_layout = ContextVar("active_layout", default=None)

OPERANDS = {
    "Variable": {"b": "initial"},
    "Constant": {"a": "value"},
    "GetVariable": {"a": "variable"},
    "SetVariable": {"a": "variable", "b": "value"},
    "ModifyVariable": {"a": "variable", "b": "value", "c": "replacement"},
    "Math": {"a": "left", "b": "right", "c": "third"},
    "Compare": {"a": "left", "b": "right"},
    "Boolean": {"a": "left", "b": "right"},
    "Select": {"a": "condition", "b": "when_true", "c": "when_false"},
    "Convert": {"a": "value"},
    "IsValid": {"a": "reference"},
    "Sleep": {"a": "seconds"},
    "Debug": {"a": "message"},
    "Branch": {"a": "condition"},
    "Switch": {"a": "value"},
    "Hud": {"a": "recipient", "b": "content", "c": "extra_value"},
    "Camera": {"a": "recipient", "b": "value", "c": "extra_value"},
    "Sound": {"a": "recipient", "b": "position", "c": "volume"},
    "PlayerAction": {"a": "player", "b": "value", "c": "extra_value"},
    "TeleportPlayer": {"a": "player", "b": "position", "c": "reset_velocity"},
    "GameProperty": {"a": "target"},
    "SetProperty": {"a": "target", "b": "value"},
    "PropAction": {"a": "target", "b": "value"},
    "Function": {"b": "return_type"},
    "Array": {"a": "collection", "b": "item", "c": "extra_value"},
    "String": {"a": "text", "b": "value", "c": "extra_value"},
    "Vector": {"a": "vector_or_x", "b": "vector_or_y", "c": "fraction"},
    "EntityTemplate": {"a": "prefab", "b": "team"},
    "EntityAction": {"a": "template_or_entity", "b": "position", "c": "extra_value"},
    "NpcAction": {"a": "npc", "b": "value", "c": "extra_value"},
}
RAW_NAMES = {"a": "arg1", "b": "arg2", "c": "arg3"}
FIELD_NAMES = {
    "operation": "operation", "scope": "scope", "argumentData": "arguments",
    "functionId": "function", "eventId": "event", "detectorId": "detector",
    "templateId": "template", "actionId": "action", "hudId": "widget",
    "hudKind": "widget_kind", "hudAudience": "audience", "hudAnchor": "anchor",
    "hudPosition": "widget_position", "hudSize": "widget_size", "hudColor": "color",
    "hudOpacity": "opacity", "hudFontSize": "font_size",
    "interactionRadius": "radius", "interactionCooldown": "cooldown",
    "interactionEnabled": "enabled", "interactionVisible": "visible",
}
INTERNAL = {"version", "input", "result", "indexResult", "keyResult", "occupiedResult",
            "rayOutputs", "stopInput", "resetInput"}
EVENTS = {
    "MapLoaded", "MapStarted", "OnSignal", "DetectorEvent", "PlayerEvent", "RoundEvent",
    "EntityEvent", "CollisionEvent", "NpcEvent", "VariableEvent", "BeforeEvent",
    "CustomEvent", "CustomInput", "HudEvent", "Interaction", "AddonEvent",
}
SCRIPT_CALLS = {"call", "debug", "sleep", "emit_signal", "reset", "toggle", "compare_and_set", "say"}
OPERATION_PREFIXES = {
    "NpcAction": "npc", "PlayerAction": "player", "EntityAction": "entity",
    "PropAction": "prop", "PhysicsAction": "physics", "RoundAction": "round",
    "GameAction": "game", "SetProperty": "set", "Camera": "camera",
    "Hud": "hud", "Sound": "sound", "Effect": "effect", "EventControl": "event",
    "QueryEntities": "query_entities", "QueryPlayers": "query_players", "QueryFilter": "filter",
    "Array": "array", "Dictionary": "dictionary", "String": "string", "Vector": "vector",
    "Color": "color", "Math": "math", "Compare": "compare", "Boolean": "boolean",
    "Random": "random", "Convert": "convert",
}
ACTION_OPERAND_NAMES = {
    "npc_move_to": {"b": "position"},
    "npc_move_to_with_ai": {"b": "position"},
    "npc_look_at": {"b": "position"},
    "npc_look_at_angle": {"b": "angle"},
    "npc_look_at_smooth": {"b": "position"},
    "npc_look_at_angle_smooth": {"b": "angle"},
    "npc_position": {"a": "npc", "b": "position"},
    "npc_set_target": {"b": "target"},
    "npc_set_ai_enabled": {"b": "enabled"},
    "set_position": {"b": "position"},
    "query_players_in_team": {"a": "team"},
}
READABLE_ARGUMENTS = {
    "timer": {"a": "seconds"},
    "random_float": {"a": "minimum", "b": "maximum", "c": "seed"},
    "entity_spawn": {"a": "template"},
    "query_npc_by_uid": {"a": "uid"},
}
QUERY_METHODS = {
    ("QueryPlayers", "all_players"): "query_players",
    ("QueryPlayers", "alive_players"): "query_alive_players",
    ("QueryPlayers", "players_in_team"): "query_players_in_team",
    ("QueryEntities", "npc_by_uid"): "query_npc_by_uid",
}


def snake(name):
    name = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    return re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", name).lower()


def operation_method(kind, operation, *, legacy=False):
    prefix = OPERATION_PREFIXES.get(kind)
    if prefix and isinstance(operation, str):
        suffix = snake(operation.strip())
        suffix = re.sub(r"[^\w]+", "_", suffix).strip("_")
        if suffix:
            if not legacy and (kind, suffix) in QUERY_METHODS:
                return QUERY_METHODS[kind, suffix]
            return f"{prefix}_{suffix}"
    return None


AUTHORED_ACTIONS = {
    "NpcAction": "SetTarget ClearTarget SetAIEnabled SetTeam SetAggression MoveTo MoveToWithAI "
                 "StopMoving SetWeapon SetFacingDirection LookAt LookAtAngle LookAtSmooth LookAtAngleSmooth LookUnlock",
    "EntityAction": "Spawn Clone Destroy AddTag RemoveTag Damage Heal Activate Deactivate",
    "PlayerAction": "Damage Heal Kill GiveWeapon RemoveWeapon ClearInventory EquipWeapon SetAmmo SetLoadout "
                    "SetHealth ApplyImpulse ExitVehicle ChangeSpecies Respawn ChangeTeam GiveItem RemoveItem "
                    "SetConsciousness ForceRelease SetLives SetModifier DamageBodyPart RestoreBody SetObserver",
    "PropAction": "Activate SetEnabled SetMessage",
    "PhysicsAction": "ApplyForce ApplyImpulse ApplyTorque Attach Detach WatchCollisions",
    "RoundAction": "Start End Restart",
    "GameAction": "StartRound EndRound RestartRound RestartLevel SetScore AddScore ResetScores SetWinner ChangeMap",
    "SetProperty": "Health Position Velocity Rotation AngularVelocity Mass GravityScale Friction Bounciness "
                   "PhysicsEnabled SpeedMultiplier JumpMultiplier GravityMultiplier DamageMultiplier "
                   "DamageReceivedMultiplier InputEnabled Invulnerable Scale Color Opacity Visible CollisionEnabled "
                   "Enabled MessageText InfoScreenText",
    "Camera": "SetPosition FollowEntity SetZoom Shake Reset SmoothZoom SmoothPosition SmoothReset",
    "Hud": "Create Update Show Hide Destroy",
    "Sound": "Play Stop SetVolume SetPitch",
    "Effect": "Create Destroy",
    "EventControl": "Cancel SetAmount SetPosition",
}
NAMED_ACTIONS = {
    operation_method(kind, operation): (kind, operation)
    for kind, operations in AUTHORED_ACTIONS.items() for operation in operations.split()
}
NAMED_ACTIONS.update({
    "npc_position": ("SetProperty", "Position"),
    "hud_open_ui": ("Hud", "Open UI"),
    "hud_close_ui": ("Hud", "Close UI"),
})


def layout_path(path):
    return Path(path).with_suffix(".layout.json")


def field_map(kind, method=None):
    names = {**FIELD_NAMES, **RAW_NAMES, **OPERANDS.get(kind, {})}
    if kind == "Variable":
        names["operation"] = "value_type"
        names["a"] = "variable"
    if kind in {"OnSignal", "EmitSignal", "ExecutionToSignal", "BooleanToSignal",
                "ReadSignal", "SignalToBoolean"}:
        names["alternate"] = "signal"
    if kind == "Interaction":
        names.update(a="prompt", b="description", c="condition")
    names.update(ACTION_OPERAND_NAMES.get(method, {}))
    return names


def is_operand(kind, field):
    if kind == "PlayerAction" and field == "attribution":
        return True
    if field not in {"a", "b", "c"}:
        return False
    if kind == "Variable":
        return field == "b"
    if kind in {"Sequence", "Function", "CustomEvent", "CustomInput", "EntityTemplate",
                "Timer", "Loop"}:
        return False
    if kind == "Interaction":
        return field == "c"
    if kind == "Debug":
        return field == "a"
    return True


class Reference:
    def __init__(self, value):
        self.value = value


class References:
    def __init__(self, names, prefix):
        self._names = names
        self._prefix = prefix

    def __getattr__(self, name) -> Any:
        if name not in self._names:
            raise AttributeError(f"unknown name {name!r}")
        return self[name]

    def __getitem__(self, name) -> Any:
        return Reference(f"{self._prefix}{self._names[name]}")


def raw(text):
    """Passes an Advanced Logic expression as a prop operand.

    :param text: Expression in map syntax, for example ``@12`` or ``$player``.
    :returns: Reference that preserves the source expression.
    """
    return Reference(text)


def _encode_operand(value, original):
    if isinstance(value, Reference):
        return value.value
    if isinstance(original, str):
        try:
            previous = json.loads(original)
            if type(previous) is type(value) and previous == value:
                return original
        except ValueError:
            pass
    return literal(value)


class MapProject(_CompactOperations):
    def __init__(self, layout):
        original = layout["level"]
        self.map = Map({key: value for key, value in original.items() if key != "parts"})
        for part in original["parts"]:
            self.map.add(part)
        self.nodes = layout.get("nodes", {})
        self.routes = layout.get("routes", {})
        self.retained = set(layout.get("retained", ()))
        self.structures = layout.get("structures", {})
        self.expressions = layout.get("expressions", {})
        self.state_names = dict(layout.get("state_names", {}))
        self.map.state_names = self.state_names
        self.map.initial_names.update(layout.get("initial_declarations", {}))
        self.state_values = References(self.state_names, "$")
        self._source_trees = {}
        self.inline_calls = layout.get("inline_calls", {})
        self.event_queues = layout.get("event_queues", {})
        self.dialogues = layout.get("dialogues", {})
        self.speaker_colors = layout.get("speaker_colors", {})
        self.scene_queues = layout.get("scene_queues", {})
        self.values = References(layout.get("values", {}), "@")
        self.vars = References(layout.get("variables", {}), "$")
        self._compiler = None
        self._seen = set()
        self.operation_methods = dict(NAMED_ACTIONS)
        self.function_ids = {}
        self.dictionary_results = set()
        self._template_nodes = []
        for alias in self.nodes:
            _, _, data, kind = self._node(alias)
            if kind == "EntityTemplate":
                self._template_nodes.append(alias)
            method = operation_method(kind, data.get("operation"))
            if method:
                self.operation_methods.setdefault(method, (kind, data["operation"]))
                self.operation_methods.setdefault(operation_method(kind, data["operation"], legacy=True),
                                                  (kind, data["operation"]))
            if kind == "Function" and type(data.get("functionId")) is int and data["functionId"] >= 0:
                self.function_ids[alias] = data["functionId"]
            if (kind == "Dictionary" and str(data.get("operation", "")).lower() in {"create", "copy"}
                    and type(data.get("result")) is int and data["result"] >= 0):
                self.dictionary_results.add(f"@{data['result']}")
            if (kind == "Variable" and isinstance(data.get("a"), str)
                    and str(data.get("scope") or "").strip().lower() in {"", "map"}):
                self.map.variables[data["a"]] = data.get("operation", "")

    @classmethod
    def load(cls, filename, namespace=None):
        """Loads a map project and applies initial values from the script.

        :param filename: Python script path. The companion .layout.json supplies the map layout.
        :param namespace: Script namespace, usually globals().
        :returns: Project containing map geometry, connections, and original props.
        """
        layout = active_layout.get()
        if layout is None:
            layout = json.loads(layout_path(filename).read_text(encoding="utf-8-sig"))
        project = cls(layout)
        if namespace is not None:
            for name, (alias, _) in layout.get("initial_declarations", {}).items():
                if name in namespace:
                    project._declared_initial(alias, namespace[name])
        return project

    def _declared_initial(self, alias, value):
        from .gunsaw import VariableDeclaration

        data = self._node(alias, "variable")[2]
        fields = {}
        if isinstance(value, VariableDeclaration):
            if str(data.get("scope") or "Map").strip().lower() != value.scope.lower():
                fields["scope"] = value.scope
            if value.value_type and str(data.get("operation", "")).strip().lower() != value.value_type.lower():
                fields["value_type"] = value.value_type
            value = value.initializer()
        if value is not None or data.get("b") is not None:
            fields["initial"] = value
        self._edit(alias, "variable", fields)

    def state(self, name, initial):
        """Adds a map variable with the specified initial value."""
        self.map.variable(name, initial)
        self.state_names.setdefault(name, name)

    def on(self, event="MapStarted", **fields):
        """Adds an event handler to the loaded map.

        :param event: Event prop type, for example MapStarted.
        :param fields: Additional fields for the event prop.
        :returns: Decorator for the event handler.
        """
        return self.map.script(event, **fields)

    def on_start(self, handler):
        """Registers a Map Started handler for the first logic tick."""
        return self.on("MapStarted")(handler)

    def on_load(self, handler):
        """Registers a Map Loaded handler for map logic initialization."""
        return self.on("MapLoaded")(handler)

    def on_signal(self, signal, *, mode="RisingEdge"):
        """Registers a legacy logic signal handler.

        :param signal: Signal ID.
        :param mode: Use RisingEdge, FallingEdge, AnyChange, or EveryHighTick.
        :returns: Decorator for the signal handler.
        """
        return self.on("OnSignal", operation=mode, alternate=signal)

    def finish(self):
        """Returns the map after applying the script and removing omitted nodes."""
        removed = {index for alias, index in self.nodes.items() if alias not in self._seen and alias not in self.retained}
        self.map.parts = [part for index, part in enumerate(self.map.parts) if index not in removed]
        return self.map

    def _node(self, alias, expected=None):
        if alias not in self.nodes:
            raise ValueError(f"unknown action or value {alias!r}")
        part = self.map.parts[self.nodes[alias]]
        payload = _object(part["team"])
        kind = payload["type"].removeprefix(PREFIX)
        if expected is not None and snake(kind) != expected:
            raise ValueError(f"{alias!r} is a {kind} prop, but this call expects {expected}")
        return part, payload, _object(payload["data"]), kind

    def _edit(self, alias, expected, fields):
        part, payload, data, kind = self._node(alias)
        method = operation_method(kind, data.get("operation"))
        legacy = operation_method(kind, data.get("operation"), legacy=True)
        if expected not in {None, snake(kind), method, legacy}:
            raise ValueError(f"{alias!r} is a {kind} prop, but this call expects {expected}")
        route = data.get("input", -1)
        slice_steps = [] if type(route) is int and route >= 0 else None
        data = self._apply_fields(kind, expected, data, fields, slice_steps=slice_steps)
        if slice_steps:
            data["input"] = self._compiler.route()
            entry = self._compiler.prepend(slice_steps, data["input"])
            self.map.logic("Sequence", input=route, a=str(entry))
        self._store(part, payload, data)
        self._seen.add(alias)

    def _apply_fields(self, kind, method, data, fields, *, slice_steps=None):
        names = {alias: key for key, alias in field_map(kind, method).items()}
        data = dict(data)
        for label, value in fields.items():
            if label in {"next_step", "otherwise"}:
                field = "output" if label == "next_step" else "alternate"
                data[field] = -1 if value is None else self.routes[value]
                continue
            field = names.get(label, label)
            old = data.get(field)
            if field == "argumentData" and not isinstance(value, str):
                if unpack_arguments(old or "") != list(value):
                    data[field] = arguments(*value)
            elif is_operand(kind, field):
                if inspect.isfunction(value) and value.__name__ == "<lambda>":
                    data[field] = self._lambda_value(value, label, old, slice_steps=slice_steps)
                else:
                    data[field] = _encode_operand(value, old)
            else:
                data[field] = value
        return data

    @staticmethod
    def _store(part, payload, data):
        payload["data"] = _stored(data, payload["data"])
        part["team"] = _stored(payload, part["team"])

    def configure(self, alias, **fields):
        """Changes the fields of an existing prop by its layout node name.

        :param alias: Node name in the imported script.
        :param fields: New field values. next_step and otherwise accept route names.
        """
        self._edit(alias, None, fields)

    def entity_template(self, alias: int | str, **fields: Any) -> None:
        """Configures an existing entity template in the map.

        :param alias: Numeric template ID or the original layout name.
        :param fields: Template fields, such as kind, prefab, and team.
        """
        if type(alias) is int:
            matches = [name for name in self._template_nodes
                       if self._node(name)[2].get("templateId") == alias]
            if len(matches) != 1:
                raise ValueError(f"expected exactly one entity template with ID {alias}")
            alias = matches[0]
            if "kind" in fields:
                fields["operation"] = fields.pop("kind")
        self._edit(alias, "entity_template", fields)

    def __getattr__(self, method) -> Any:
        if method.startswith("_"):
            raise AttributeError(method)

        def edit(alias, **fields):
            """Configures a node of this type by name in the imported script.

            :param alias: Name of an existing layout node.
            :param fields: New field values and continuation route names.
            """
            self._edit(alias, method, fields)

        from .script_docs import COMPACT_OPERATIONS, compact_doc

        if method in COMPACT_OPERATIONS:
            edit.__doc__ = compact_doc(method).render()
        return edit

    def event(self, kind, **fields):
        """Compiles a handler for an existing event prop.

        :param kind: Event prop type, for example PlayerEvent.
        :param fields: Original event fields to update.
        :returns: Decorator for a function named after the layout node.
        """
        def register(handler):
            self._node(handler.__name__, snake(kind))
            return self.control(handler, **fields)

        return register

    def initial(self, alias, value, *, name=None, kind=None):
        """Sets the initial value of an existing or new game variable.

        :param alias: Layout name of a Variable node, or the name of a new variable.
        :param value: Initial value.
        :param name: In-game variable name if it differs from alias.
        :param kind: Gunsaw type, for example Integer or PlayerRef.
        """
        if alias not in self.nodes:
            variable = name or alias
            if kind is None:
                self.state(variable, value)
            else:
                self.map.logic("Variable", name=variable, a=variable, b=literal(value),
                               operation=kind, scope="Map")
                self.map.variables[variable] = kind
            self.state_names[alias] = variable
            return
        data = self._node(alias, "variable")[2]
        fields = {"initial": value}
        if name is not None and name in self.state_names and self.state_names[name] != data.get("a"):
            raise ValueError(f"{name!r} does not match the variable {alias!r}")
        if kind is not None:
            fields["value_type"] = kind
        self._edit(alias, "variable", fields)

    def once(self, alias, flag, *, then):
        """Configures an existing one-time transition built with Modify Variable.

        :param alias: Source node name in the layout.
        :param flag: Game variable that tracks whether the transition has run.
        :param then: Route to execute when the flag check succeeds.
        """
        self._edit(alias, "modify_variable", {"variable": flag, "next_step": then})

    def push_and_emit(self, alias, *, item, event):
        """Configures an existing chain that appends to an array and emits an event.

        :param alias: Chain name in the layout.
        :param item: Value to append to the array.
        :param event: Name of the event to emit.
        """
        push, emitter = self.event_queues[alias]
        self._edit(push, "array", {"item": item})
        self._edit(emitter, "emit_event", {"event": event})
        self._seen.add(alias)

    def _is_function_call(self, node, bindings):
        return isinstance(node.func, ast.Name) and (
            node.func.id in self.function_ids and node.func.id not in SCRIPT_CALLS
            or node.func.id == "call" and bool(bindings)
        )

    def _function_call(self, bindings, used, node, filename, start, *, existing=None, values=None):
        function = node.func.id
        args = node.args
        if function == "call":
            if not args or not isinstance(args[0], ast.Constant) or not isinstance(args[0].value, str):
                raise ValueError("expected a function name")
            function, args = args[0].value, args[1:]
        if node.keywords or any(isinstance(arg, ast.Starred) for arg in args):
            raise ValueError("pass function arguments explicitly and in order")
        matches = [alias for name, alias, _ in bindings if name == function]
        index = used.get(function, 0)
        if existing is not None or matches:
            alias = existing if existing is not None else matches[min(index, len(matches) - 1)]
            part, payload, data, _ = self._node(alias, "call_function")
            route = data.get("input", -1)
        else:
            data = {}
        if function not in self.function_ids and not matches:
            raise ValueError(f"unknown function {function!r}")
        identifier = self.function_ids.get(function, data.get("functionId"))
        same_function = data.get("functionId") == identifier
        old = unpack_arguments(data.get("argumentData", "")) if same_function else []
        if same_function:
            template = old
        else:
            definition = self._node(function, "function")[2]
            template = [(kind, -1, None) for kind, _, _ in unpack_arguments(definition.get("argumentData", ""))]
        if len(args) != len(template):
            raise ValueError(f"{function!r} expects {len(template)} arguments")
        updated = [(kind, target, self._value(argument, value, filename, start, values))
                   for (kind, target, value), argument in zip(template, args)]
        if not same_function:
            data["functionId"] = identifier
        if updated != old or not same_function and "argumentData" in data:
            data["argumentData"] = arguments(*updated)
        if existing is not None or index < len(matches):
            self._store(part, payload, data)
        else:
            if self._compiler is None:
                from .galp_script import ScriptCompiler

                self._compiler = ScriptCompiler(self.map, ())
            route = self._compiler.route()
            copied = {key: value for key, value in data.items() if key != "result"}
            self.map.logic("CallFunction", name=function, **{**copied, "input": route})
        used[function] = index + 1
        return route

    def queue_scene(self, alias, scene):
        """Configures adding a scene to an existing queue.

        :param alias: Layout name of the queue action.
        :param scene: Scene name recognized by the queue.
        """
        push, scenes = self.scene_queues[alias]
        if scene not in scenes:
            raise ValueError(f"unknown scene {scene!r}")
        self._edit(push, "array", {"item": scenes[scene]})
        self._seen.add(alias)

    def _dialogue_line(self, bindings, index, speaker, message, seconds):
        if not isinstance(speaker, str) or not isinstance(message, str):
            raise ValueError("the speaker name and dialogue line must be strings")
        if type(seconds) not in {int, float} or seconds < 0:
            raise ValueError("the dialogue duration must be a nonnegative number")
        alias, route, original_speaker, original_color = bindings[min(index, len(bindings) - 1)]
        part, payload, data, _ = self._node(alias, "call_function")
        old = unpack_arguments(data["argumentData"])
        color = original_color if speaker == original_speaker else self.speaker_colors.get(speaker, "#ffffff")
        text = f"<color={color}>{speaker}</color>: {message}"
        duration = old[1][2] if float(old[1][2]) == seconds else literal(float(seconds))
        updated = [(old[0][0], old[0][1], _encode_operand(text, old[0][2])),
                   (old[1][0], old[1][1], duration)]
        if updated != old:
            data["argumentData"] = arguments(*updated)
        if index < len(bindings):
            self._store(part, payload, data)
        else:
            if self._compiler is None:
                from .galp_script import ScriptCompiler

                self._compiler = ScriptCompiler(self.map, ())
            route = self._compiler.route()
            self.map.logic("CallFunction", name=speaker, **{**data, "input": route})
        return route

    def _lambda_value(self, value, label, old, *, slice_steps=None):
        filename, line = value.__code__.co_filename, value.__code__.co_firstlineno
        if filename not in self._source_trees:
            self._source_trees[filename] = ast.parse("".join(linecache.getlines(filename)))
        matches = [keyword.value for keyword in ast.walk(self._source_trees[filename])
                   if isinstance(keyword, ast.keyword) and keyword.arg == label
                   and isinstance(keyword.value, ast.Lambda) and keyword.value.lineno == line]
        if len(matches) != 1 or inspect.signature(value).parameters:
            raise ValueError(f"{filename}:{line}: {label} expects a lambda with no parameters")
        return self._value(matches[0].body, old, filename, 1, slice_steps=slice_steps)

    def _value(self, node, old, filename, start, bindings=None, *, slice_steps=None):
        original = self.expressions.get(old) if isinstance(old, str) else None
        fingerprints = (original,) if isinstance(original, str) else (original or ())
        if ast.dump(node, include_attributes=False) in fingerprints:
            return old
        bindings = bindings or {}
        namespaces = {"values", "variables", "state", "results"}
        context = {"values": self.values, "variables": self.vars, "state": self.state_values,
                   "results": self.values, "raw": raw, "result_of": self.values.__getitem__,
                   **bindings}

        def reference(expression):
            return eval(compile(ast.Expression(expression), filename, "eval"), context)

        if (isinstance(node, ast.UnaryOp) and isinstance(node.op, (ast.UAdd, ast.USub))
                and isinstance(node.operand, ast.Constant)):
            return _encode_operand(ast.literal_eval(node), old)
        if isinstance(node, ast.Constant):
            return _encode_operand(node.value, old)
        if isinstance(node, ast.Name) and node.id in bindings:
            return _encode_operand(bindings[node.id], old)
        if (isinstance(node, (ast.Attribute, ast.Subscript)) and isinstance(node.value, ast.Name)
                and node.value.id in namespaces):
            return _encode_operand(reference(node), old)
        if isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id in {"raw", "result_of"}:
            return _encode_operand(reference(node), old)

        from .galp_script import ScriptCompiler

        dictionary_results = self.dictionary_results

        class ReadReferences(ast.NodeTransformer):
            def visit(self, expression):
                if isinstance(expression, ast.expr) and ast.dump(expression, include_attributes=False) in fingerprints:
                    return self._runtime(old, expression)
                return super().visit(expression)
            def visit_Attribute(self, attribute):
                return self._reference(attribute)

            def visit_Subscript(self, subscript):
                binding = bindings.get(subscript.value.id) if isinstance(subscript.value, ast.Name) else None
                if binding is not None and binding.value in dictionary_results:
                    call = ast.Call(func=ast.Name(id="dict_get", ctx=ast.Load()),
                                    args=[subscript.value, subscript.slice], keywords=[])
                    return self.generic_visit(ast.copy_location(call, subscript))
                return self._reference(subscript)

            def visit_Name(self, name):
                if name.id in bindings:
                    return self._runtime(bindings[name.id].value, name)
                return name

            def visit_Call(self, call):
                if isinstance(call.func, ast.Name) and call.func.id in {"raw", "result_of"}:
                    return self._replace(call)
                return self.generic_visit(call)

            def _reference(self, expression):
                if not isinstance(expression.value, ast.Name) or expression.value.id not in namespaces:
                    return self.generic_visit(expression)
                return self._replace(expression)

            @staticmethod
            def _replace(expression):
                return ReadReferences._runtime(reference(expression).value, expression)

            @staticmethod
            def _runtime(value, expression):
                call = ast.Call(func=ast.Name(id="runtime", ctx=ast.Load()),
                                args=[ast.Constant(value=value)], keywords=[])
                return ast.copy_location(call, expression)

        if self._compiler is None:
            self._compiler = ScriptCompiler(self.map, ())
        self._compiler.filename, self._compiler.start_line = filename, start
        expression = ReadReferences().visit(node)
        if slice_steps is not None and any(isinstance(part, ast.Slice) for part in ast.walk(expression)):
            value, steps = self._compiler.capture(expression, {})
            slice_steps.extend(steps)
            return value
        return self._compiler.pure_expression(expression, {})


    def control(self, decorated=None, **fields):
        """Compiles a function body as logic for the existing node of the same name.

        :param decorated: Function named after the layout node when decorating directly.
        :param fields: Original node fields to update.
        :returns: Registered function or a decorator when called with fields.
        """
        def register(handler):
            alias = handler.__name__
            self._seen.add(alias)
            if fields:
                self._edit(alias, None, fields)
            part, payload, data, kind = self._node(alias)
            lines, start = inspect.getsourcelines(handler)
            filename = inspect.getsourcefile(handler)
            function, = ast.parse(textwrap.dedent("".join(lines))).body
            if alias in self.structures:
                from .structured_compile import StructuredCompiler

                StructuredCompiler(self, filename, start, raw).compile(alias, data, function, self.structures[alias])
                return handler

            def error(node, message):
                raise ValueError(f"{filename}:{start + node.lineno - 1}: {message}")

            def calls(statements):
                routes = []
                inline = self.inline_calls.get(alias, ())
                used_calls = {}
                bindings = self.dialogues.get(alias, ())
                line_index = 0
                for statement in statements:
                    if isinstance(statement, ast.Pass):
                        continue
                    if isinstance(statement, ast.Expr) and isinstance(statement.value, ast.Call):
                        call = statement.value
                        if self._is_function_call(call, inline):
                            try:
                                routes.append(self._function_call(inline, used_calls, call, filename, start))
                            except (ValueError, SyntaxError) as problem:
                                error(call, str(problem))
                            continue
                        if bindings and isinstance(call.func, ast.Name) and call.func.id == "say":
                            if (len(call.args) != 2 or len(call.keywords) != 1
                                    or call.keywords[0].arg != "seconds"):
                                error(call, "expected say(speaker, message, seconds=duration)")
                            try:
                                speaker, message = map(ast.literal_eval, call.args)
                                seconds = ast.literal_eval(call.keywords[0].value)
                                routes.append(self._dialogue_line(bindings, line_index, speaker, message, seconds))
                            except (ValueError, SyntaxError) as problem:
                                error(call, str(problem))
                            line_index += 1
                            continue
                        if (isinstance(call.func, ast.Name) and call.func.id in self.routes
                                and not call.args and not call.keywords):
                            routes.append(self.routes[call.func.id])
                            continue
                    error(statement, "expected a call to a named action with no arguments")
                return routes

            if kind == "Sequence":
                steps = calls(function.body)
                old = [int(value) for value in re.split(r"[\s,]+", data.get("a", "").strip()) if value]
                if old != steps:
                    data["a"] = ",".join(map(str, steps))
            elif kind == "Branch":
                if len(function.body) != 1 or not isinstance(function.body[0], ast.If):
                    error(function, "the branch must contain one if statement")
                branch = function.body[0]
                data["a"] = self._value(branch.test, data.get("a"), filename, start)
                for edge, statements in (("output", branch.body), ("alternate", branch.orelse)):
                    routes = calls(statements)
                    if len(routes) > 1:
                        error(statements[1], "use one action or a named sequence")
                    if routes or edge in data:
                        data[edge] = routes[0] if routes else -1
            elif kind == "Loop" and str(data.get("operation", "")).lower() in {"while", "for"}:
                mode = data["operation"].lower()
                loop_type = ast.While if mode == "while" else ast.For
                if not function.body or not isinstance(function.body[0], loop_type):
                    error(function, f"expected one {mode} statement")
                loop = function.body[0]
                context = {"values": self.values, "variables": self.vars, "raw": raw}
                if mode == "while":
                    data["a"] = self._value(loop.test, data.get("a"), filename, start)
                else:
                    call = loop.iter
                    if not (isinstance(call, ast.Call) and isinstance(call.func, ast.Name)
                            and call.func.id == "range" and len(call.args) == 3 and not call.keywords):
                        error(loop, "expected range(start, stop, step)")
                    old = data["a"].split(",")
                    bounds = [eval(compile(ast.Expression(arg), filename, "eval"), context) for arg in call.args]
                    encoded = [_encode_operand(value, previous) for value, previous in zip(bounds, old)]
                    data["a"] = ",".join(encoded)
                for edge, statements in (("output", loop.body), ("alternate", function.body[1:])):
                    routes = calls(statements)
                    if len(routes) > 1:
                        error(statements[1], "use one action or a named sequence")
                    if routes or edge in data:
                        data[edge] = routes[0] if routes else -1
            elif kind in EVENTS:
                routes = calls(function.body)
                if len(routes) > 1:
                    error(function.body[1], "use one action or a named sequence")
                if routes or "output" in data:
                    data["output"] = routes[0] if routes else -1
            else:
                if len(function.body) != 1 or not isinstance(function.body[0], ast.Expr):
                    error(function, "expected one action API call")
                action = function.body[0].value
                if not (isinstance(action, ast.Call) and isinstance(action.func, ast.Attribute)
                        and isinstance(action.func.value, ast.Name) and action.func.value.id == "game"
                        and action.func.attr == snake(kind) and not action.args):
                    error(action, f"expected a call to game.{snake(kind)}(...)")
                context = {"game": self, "values": self.values, "variables": self.vars, "raw": raw}
                updates = {}
                for field in action.keywords:
                    if field.arg is None:
                        error(field, "pass keyword arguments explicitly")
                    expression = ast.increment_lineno(ast.Expression(field.value), start - 1)
                    updates[field.arg] = eval(compile(expression, filename, "eval"), context)
                self._edit(alias, snake(kind), updates)
                return handler
            self._store(part, payload, data)
            return handler

        return register(decorated) if decorated is not None else register

