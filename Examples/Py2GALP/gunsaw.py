import ast
import inspect
from dataclasses import dataclass

from .galp import MAX_ID, OWNED_SCOPES, SCALAR_TYPES, VARIABLE_SCOPES, Map, arguments, literal, logic_parts, variable_scope
from .map_project import MapProject, active_layout, layout_path, snake
from .script_docs import REGISTRATION_DOCS, api_doc
from .script_names import GAME_METHODS, SCRIPT_HELPERS
from .script_operations import value_type

EVENT_GROUPS = {
    "player": ("PlayerEvent", "Joined Left Spawned Respawned Died Killed Damaged Healed "
               "Unconscious Recovered SpeciesChanged TeamChanged VehicleEntered VehicleExited "
               "WeaponChanged WeaponFired WeaponReloaded WeaponPickedUp WeaponDropped WeaponHit "
               "ItemAdded ItemRemoved Carried Dropped Grabbed Released"),
    "round": ("RoundEvent", "Started Ended Restarted"),
    "entity": ("EntityEvent", "Spawned Destroyed Damaged Healed Activated"),
    "collision": ("CollisionEvent", "Enter Exit"),
    "npc": ("NpcEvent", "Spawned Damaged Killed Destroyed"),
}
GAME_EVENTS = {
    f"{group}.{snake(operation)}": (kind, operation)
    for group, (kind, operations) in EVENT_GROUPS.items() for operation in operations.split()
}
GAME_EVENTS.update({f"before.{snake(operation)}": ("BeforeEvent", operation)
                    for operation in ("Damage", "Death", "Respawn", "ItemPickup", "Interaction")})
PLAYER_EXTRA = {
    "Killed": "killer weapon cause", "Died": "cause",
    "Damaged": "amount attacker weapon body_part attacker_name", "Healed": "amount",
    "SpeciesChanged": "previous current", "TeamChanged": "previous current",
    "WeaponChanged": "previous current", "WeaponFired": "weapon", "WeaponReloaded": "weapon",
    "WeaponPickedUp": "weapon", "WeaponDropped": "weapon", "WeaponHit": "weapon",
    "ItemAdded": "weapon", "ItemRemoved": "weapon", "Carried": "carrier", "Dropped": "carrier",
    "Grabbed": "grabber", "Released": "grabber",
}
PARAMETER_NAMES = {"body_part": "bodyPart", "attacker_name": "attackerName"}


class PlayerRef:
    pass


class NpcRef:
    pass


class EntityRef:
    pass


class PropRef:
    pass


class Vector2:
    pass


class Color:
    pass


class ExecutionRef:
    pass


def _compiled_operation(name):
    def operation(*args, **kwargs):
        raise RuntimeError(f"{name}() runs inside a compiled Gunsaw event handler")

    operation.__name__ = name
    operation.__doc__ = api_doc(name).render()
    return operation


def __getattr__(name):
    if name in SCRIPT_HELPERS:
        return _compiled_operation(name)
    raise AttributeError(name)


@dataclass(frozen=True)
class VariableDeclaration:
    initial: object
    scope: str
    value_type: str | None

    def initializer(self):
        initial = self.initial
        if self.value_type in {"Vector2", "Color"} and isinstance(initial, (tuple, list)):
            count = 2 if self.value_type == "Vector2" else 4
            if len(initial) != count or any(type(component) not in {int, float} for component in initial):
                raise ValueError(f"{self.value_type} requires {count} numeric components")
            return ",".join(literal(component) for component in initial)
        if initial is None and self.value_type in {"Integer", "Float", "Boolean", "Vector2", "Color"}:
            raise ValueError(f"{self.value_type} requires an initial value")
        return initial


def variable(initial, *, scope="map", type=None):
    return VariableDeclaration(initial, variable_scope(scope), value_type(type) if type is not None else None)


@dataclass(frozen=True)
class EntityTemplate:
    prefab: str
    kind: str
    team: str


def _event_parameters(kind, operation):
    if kind == "PlayerEvent":
        return ("player entity position victim " + PLAYER_EXTRA.get(operation, "")).split()
    if kind == "EntityEvent" and operation in {"Damaged", "Healed"}:
        return ["entity", "amount"]
    if kind == "BeforeEvent":
        return {
            "Damage": ("player", "amount"), "Respawn": ("player", "position"),
            "Interaction": ("player", "position"), "ItemPickup": ("player", "position", "entity", "weapon"),
        }.get(operation, ("player",))
    return {
        "RoundEvent": ["round"], "EntityEvent": ["entity"],
        "CollisionEvent": ["entity", "other"], "NpcEvent": ["npc", "position"],
        "VariableEvent": ["name", "previous", "current"],
        "DetectorEvent": ["player", "entity", "count", "occupied"],
        "HudEvent": ["player", "element"], "CustomInput": ["player", "action", "value"],
        "Interaction": ["player", "position"], "AddonEvent": ["arg1", "arg2", "arg3"],
    }.get(kind, ())


class Game:
    def __init__(self):
        self._handlers = []
        self._functions = []
        self._timers = {}
        self._timer_handlers = {}
        self._map_props = []

    variable = staticmethod(variable)

    def __getattr__(self, name):
        if name in GAME_METHODS:
            return _compiled_operation(name)
        raise AttributeError(name)

    def function(self, handler):
        if not inspect.isfunction(handler) or handler.__name__ == "<lambda>":
            raise ValueError("game.function expects a Python def")
        self._functions.append(handler)
        return handler

    @staticmethod
    def entity_template(prefab, *, kind="npc", team=""):
        if not isinstance(kind, str) or kind.lower() not in {"npc", "crate"}:
            raise ValueError("entity template kind must be npc or crate")
        if not isinstance(prefab, str) or not prefab.strip() or not isinstance(team, str):
            raise ValueError("entity template needs a prefab name and optional team")
        return EntityTemplate(prefab, kind.title(), team)

    def rule(self, name, value):
        if not isinstance(name, str) or not name.strip():
            raise ValueError("game rule needs a name")
        if isinstance(value, (tuple, list)):
            if len(value) != 2 or any(type(component) not in {int, float} for component in value):
                raise ValueError("vector game rules need two numbers")
            value = ",".join(literal(component) for component in value)
        elif not isinstance(value, str):
            value = literal(value)
        self._map_props.append(("MP/GameRule", name, {"rule": name, "value": value}))

    def custom_mode(self, *, disable_auto_restart=True, disable_gun_game=True, disable_prop_hunt=True,
                    disable_scoring=False, disable_win_conditions=False):
        fields = {
            "disableAutoRestart": disable_auto_restart, "disableGunGame": disable_gun_game,
            "disablePropHunt": disable_prop_hunt, "disableDefaultScoring": disable_scoring,
            "disableDefaultWinConditions": disable_win_conditions,
        }
        if any(type(value) is not bool for value in fields.values()):
            raise ValueError("custom mode options must be booleans")
        self._map_props.append(("MP/CustomGameMode", "Custom Game Mode",
                                {field: literal(value) for field, value in fields.items()}))

    def timer(self, name, seconds):
        if not isinstance(name, str) or not name or name in self._timers:
            raise ValueError("timer needs a unique name")
        if inspect.isfunction(seconds) and seconds.__name__ == "<lambda>" and not inspect.signature(seconds).parameters:
            self._timers[name] = seconds
        elif type(seconds) in {int, float} and 0 <= seconds <= 86400:
            self._timers[name] = literal(seconds)
        else:
            raise ValueError("timer duration requires 0–86400 seconds or a lambda without parameters")

    def on_timer(self, name, *, when="finished"):
        if when not in {"tick", "finished"}:
            raise ValueError("timer events are tick and finished")

        def register(handler):
            self._timer_handlers.setdefault(name, {}).setdefault(when, []).append(handler)
            return handler

        return register

    def _register(self, event, kind, **fields):
        def register(handler):
            if not inspect.isfunction(handler) or handler.__name__ == "<lambda>":
                raise ValueError("event handler must be declared with def")
            self._handlers.append((event, kind, fields, handler))
            return handler
        return register

    def on(self, event):
        if not isinstance(event, str):
            raise ValueError(f"unknown game event {event!r}")
        if event == "start":
            return self._register(event, "MapStarted")
        if event == "load":
            return self._register(event, "MapLoaded")
        if event in GAME_EVENTS:
            kind, operation = GAME_EVENTS[event]
            return self._register(event, kind, operation=operation)
        if not event.isascii() or not event.isidentifier() or len(event) > 128:
            raise ValueError(f"unknown game event {event!r}")
        return self._register(event, "CustomEvent", a=event)

    def on_signal(self, signal, *, mode="rising_edge"):
        if type(signal) is not int or not 0 <= signal <= MAX_ID:
            raise ValueError("on_signal expects a nonnegative signal ID")
        modes = {snake(name): name for name in ("RisingEdge", "FallingEdge", "AnyChange", "EveryHighTick")}
        if not isinstance(mode, str) or snake(mode) not in modes:
            raise ValueError("unknown signal mode")
        return self._register(signal, "OnSignal", operation=modes[snake(mode)], alternate=signal)

    def on_detector(self, detector, *, when="enter"):
        if type(detector) is not int or not 0 <= detector <= MAX_ID or when not in {"enter", "leave"}:
            raise ValueError("detector event requires a nonnegative ID and enter or leave")
        return self._register(detector, "DetectorEvent", detectorId=detector, operation=when.title())

    def on_hud(self, element):
        if type(element) is not int or not 0 <= element <= MAX_ID:
            raise ValueError("HUD event requires a nonnegative widget ID")
        return self._register(element, "HudEvent", hudId=element, operation="Click")

    def on_input(self, action, key, *, mode="pressed", negative=None):
        if (type(action) is not int or not 0 <= action <= MAX_ID or not isinstance(key, str)
                or mode not in {"pressed", "released", "held", "axis"}):
            raise ValueError("input event requires a nonnegative action ID, a key and an input mode")
        if mode == "axis" and (not isinstance(negative, str) or negative == key):
            raise ValueError("axis input requires a distinct negative key")
        return self._register(action, "CustomInput", actionId=action, operation=mode.title(), b=key, c=negative or "")

    def on_interact(self, prompt, *, position, radius=1.25, cooldown=0, team="", condition=True,
                    enabled=True, visible=True):
        if not isinstance(prompt, str) or not prompt.strip() or not isinstance(team, str):
            raise ValueError("interaction requires a prompt and an optional team name")
        if not isinstance(position, (tuple, list)) or len(position) != 2:
            raise ValueError("interaction position requires two coordinates")
        if (type(radius) not in {int, float} or not 0.1 <= radius <= 32
                or type(cooldown) is not int or not -1 <= cooldown <= 3600):
            raise ValueError("interaction radius must be 0.1–32 and cooldown -1 or 0–3600")
        extra = {}
        if type(condition) is bool:
            condition = literal(condition)
        elif inspect.isfunction(condition) and condition.__name__ == "<lambda>":
            extra["_condition"] = condition
            condition = "true"
        elif not isinstance(condition, str):
            raise ValueError("interaction condition requires a boolean, a lambda or a map expression")
        return self._register(prompt, "Interaction", a=prompt, b=team, c=condition, position=tuple(position),
                              interactionRadius=radius, interactionCooldown=cooldown,
                              interactionEnabled=enabled, interactionVisible=visible, **extra)

    def on_addon(self, addon, *, arguments=3):
        if not isinstance(addon, str) or not addon.strip():
            raise ValueError("addon event requires an addon identifier")
        if type(arguments) is not int or not 0 <= arguments <= 3:
            raise ValueError("addon events support zero to three arguments")
        return self._register(addon, "AddonEvent", addonId=addon, _arguments=arguments)

    def on_change(self, variable, *, scope="map"):
        if not isinstance(variable, str):
            raise ValueError("on_change expects a variable name")
        return self._register(variable, "VariableEvent", a=variable, scope=variable_scope(scope))

    def compile(self, level, filename, source, namespace):
        if level is None:
            if active_layout.get() is not None or layout_path(filename).is_file():
                level = MapProject.load(filename).map
            else:
                level = Map()
        used_ids = {fields["eventId"] for _, fields, _, _ in level.scripts
                    if type(fields.get("eventId")) is int}
        function_ids = {fields["functionId"] for kind, fields, _, _ in level.scripts
                        if kind == "Function" and type(fields.get("functionId")) is int}
        template_ids = set()
        level.variables.clear()
        level.scoped_variables.clear()
        for kind, data in logic_parts(level.parts):
            if kind in {"CustomEvent", "EmitEvent", "WaitEvent"} and type(data.get("eventId")) is int:
                used_ids.add(data["eventId"])
            if kind in {"Function", "CallFunction"} and type(data.get("functionId")) is int:
                function_ids.add(data["functionId"])
            if kind == "EntityTemplate" and type(data.get("templateId")) is int:
                template_ids.add(data["templateId"])
            if kind == "Variable" and isinstance(data.get("a"), str):
                name = data["a"].strip()
                scope = VARIABLE_SCOPES.get(str(data.get("scope") or "").strip().lower() or "map")
                if scope == "Map":
                    level.variables[name] = data.get("operation", "")
                elif scope is not None:
                    level.scoped_variables[scope, name] = data.get("operation", "")
        for type_id, name, data in self._map_props:
            level.prop(type_id, name=name, data=data)
        function_id = 0
        for handler in self._functions:
            name = handler.__name__
            if name in level.functions:
                raise ValueError(f"duplicate function {name!r}")
            signature = inspect.signature(handler)
            parameters = self._typed_parameters(handler)
            returns = value_type(signature.return_annotation if signature.return_annotation is not signature.empty else None)
            while function_id in function_ids:
                function_id += 1
            level.functions[name] = function_id, parameters, returns
            function_ids.add(function_id)
            fields = {"functionId": function_id, "a": name, "operation": returns,
                      "argumentData": arguments(*((kind, -1, param) for param, kind in parameters))}
            bindings = {param: "$" + param for param, _ in parameters}
            level.script("Function", _parameters=bindings, **fields)(handler)
        if missing_timers := self._timer_handlers.keys() - self._timers.keys():
            raise ValueError(f"unknown timer {min(missing_timers)!r}")
        for name, duration in self._timers.items():
            level.timers[name] = (duration, self._timer_handlers.get(name, {}))
        declarations = {}
        for node in ast.parse(source, filename=filename).body:
            if isinstance(node, ast.Assign):
                for target in node.targets:
                    if isinstance(target, ast.Name):
                        declarations[target.id] = node
            elif isinstance(node, ast.AnnAssign) and isinstance(node.target, ast.Name):
                declarations[node.target.id] = node
        template_id = 0
        for name, node in declarations.items():
            if name in level.initial_names:
                continue
            value = namespace.get(name)
            try:
                if isinstance(value, VariableDeclaration):
                    level.variable(name, value.initializer(), scope=value.scope, value_type=value.value_type)
                elif isinstance(value, EntityTemplate):
                    while template_id in template_ids:
                        template_id += 1
                    level.logic("EntityTemplate", name=name, templateId=template_id, operation=value.kind,
                                a=value.prefab, b=value.team)
                    level.symbols[name] = literal(template_id)
                    template_ids.add(template_id)
                elif type(value) in SCALAR_TYPES.values():
                    level.variable(name, value)
            except ValueError as error:
                raise ValueError(f"{filename}:{node.lineno}: {error}") from error

        event_id = 0
        for event, kind, original, handler in self._handlers:
            fields = original.copy()
            location = f"{handler.__code__.co_filename}:{handler.__code__.co_firstlineno}"
            parameters = tuple(inspect.signature(handler).parameters.values())
            if any(parameter.kind not in (parameter.POSITIONAL_ONLY, parameter.POSITIONAL_OR_KEYWORD)
                   or parameter.default is not parameter.empty for parameter in parameters):
                raise ValueError(f"{location}: event parameters must be positional without defaults")
            if kind == "CustomEvent":
                signature = tuple(kind for _, kind in self._typed_parameters(handler))
                if event not in level.named_events:
                    while event_id in used_ids:
                        event_id += 1
                    level.named_events[event] = (event_id, signature)
                    used_ids.add(event_id)
                identifier, expected = level.named_events[event]
                if signature != expected:
                    raise ValueError(f"{location}: handlers for {event!r} must declare the same parameter types")
                fields["eventId"] = identifier
                if signature:
                    fields["argumentData"] = arguments(*(
                        (value_type, -1, parameter.name) for value_type, parameter in zip(signature, parameters)
                    ))
            else:
                if kind == "VariableEvent":
                    scope = fields["scope"]
                    watched_type = (level.variables.get(event) if scope == "Map"
                                    else level.scoped_variables.get((scope, event)))
                    if watched_type is None:
                        raise ValueError(f"{location}: unknown {scope.lower()} variable {event!r}")
                    fields["operation"] = watched_type
                available = _event_parameters(kind, fields.get("operation"))
                if kind == "VariableEvent" and fields["scope"] in OWNED_SCOPES:
                    available.append("owner")
                if kind == "AddonEvent":
                    available = available[:fields.pop("_arguments")]
                for parameter in parameters:
                    if parameter.name not in available:
                        message = ", ".join(available) or "none"
                        raise ValueError(f"{location}: unknown parameter {parameter.name!r}. Available parameters: {message}")
            bindings = {p.name: "$" + (p.name if kind == "CustomEvent" else PARAMETER_NAMES.get(p.name, p.name))
                        for p in parameters}
            level.script(kind, _parameters=bindings, **fields)(handler)
        return level

    @staticmethod
    def _typed_parameters(handler):
        parameters = tuple(inspect.signature(handler).parameters.values())
        location = f"{handler.__code__.co_filename}:{handler.__code__.co_firstlineno}"
        if len(parameters) > 32 or any(
            parameter.kind not in (parameter.POSITIONAL_ONLY, parameter.POSITIONAL_OR_KEYWORD)
            or parameter.default is not parameter.empty or not parameter.name.isascii() or len(parameter.name) > 128
            for parameter in parameters
        ):
            raise ValueError(f"{location}: expected up to 32 positional parameters with ASCII names and no defaults")
        try:
            return tuple((parameter.name, value_type(parameter.annotation)) for parameter in parameters)
        except ValueError as error:
            raise ValueError(f"{location}: {error}") from error


def debug(value):
    raise RuntimeError("debug() runs inside a compiled Gunsaw event handler")


def sleep(seconds):
    raise RuntimeError("sleep() runs inside a compiled Gunsaw event handler")


def emit(event, *values):
    raise RuntimeError("emit() runs inside a compiled Gunsaw event handler")


def emit_signal(signal):
    raise RuntimeError("emit_signal() runs inside a compiled Gunsaw event handler")


def action(prop, **fields):
    raise RuntimeError("action() runs inside a compiled Gunsaw event handler")


for _name, _documentation in REGISTRATION_DOCS.items():
    getattr(Game, _name).__doc__ = _documentation.render()

for _helper in (variable, debug, sleep, emit, emit_signal, action):
    _helper.__doc__ = api_doc(_helper.__name__).render()
