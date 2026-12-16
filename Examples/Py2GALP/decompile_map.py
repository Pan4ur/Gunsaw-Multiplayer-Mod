import argparse
import json
import keyword
import math
import re
import sys
from collections import Counter, defaultdict
from importlib import import_module
from itertools import groupby
from pathlib import Path
from textwrap import indent

if __name__ == "__main__" and not __package__:
    package_dir = Path(__file__).resolve().parent
    sys.path.insert(0, str(package_dir.parent))
    sys.exit(import_module(f"{package_dir.name}.decompile_map").main())

from .editor_bindings import add_editor_bindings
from .galp import CUSTOM, MAX_ID, PREFIX, PROPERTY_TYPES, VARIABLE_SCOPES, _object, arguments
from .galp import decode_map, literal, unpack_arguments, write_output
from .map_project import EVENTS, INTERNAL, READABLE_ARGUMENTS, SCRIPT_CALLS
from .map_project import field_map, is_operand, layout_path, operation_method, snake
from .structured_codegen import StructuredCode
from .readable_expressions import ExpressionWriter, STATE_CHANGE, VARIABLE_CALLS, state_alias, variable_method, variable_operation
from .receiver_actions import OPTION_DEFAULTS, receiver_source, receiver_spec
from .script_operations import value_type

HIDDEN = INTERNAL | {"hudPosition", "hudSize"}
QUERY_KINDS = {"QueryPlayers", "QueryNpcs", "QueryEntities", "QueryInventory", "QueryFilter", "Overlap"}
PYTHON_ANNOTATIONS = {"Integer": "int", "Float": "float", "Boolean": "bool", "String": "str",
                      "Array": "list", "Dictionary": "dict", "Null": "None"}


def _name(value):
    name = re.sub(r"\W+", "_", snake(value), flags=re.UNICODE).strip("_")
    if not name or not name.isidentifier() or keyword.iskeyword(name):
        return "node_" + re.sub(r"[^a-z0-9_]", "", name)
    return name


def _unique(name, used):
    candidate = name
    suffix = 2
    while candidate in used:
        candidate = f"{name}_{suffix}"
        suffix += 1
    used.add(candidate)
    return candidate


def _format_call(callee, values, initial=()):
    arguments = [*initial, *(f"{name}={value}" for name, value in values)]
    inline = f"{callee}({', '.join(arguments)})"
    if len(inline) <= 100:
        return inline
    return f"{callee}(\n" + indent(",\n".join(arguments), "    ") + ",\n)"


def _reference(namespace, name):
    return f"{namespace}.{name}" if name.isidentifier() and not keyword.iskeyword(name) else (
        f"{namespace}[{name!r}]"
    )


def _coordinates(part):
    position = part.get("pos")
    if isinstance(position, dict):
        x, y = position.get("x"), position.get("y")
        if all(type(axis) is int or (type(axis) is float and math.isfinite(axis)) for axis in (x, y)):
            return x, y
    return None


class ProjectWriter:
    def __init__(self, level):
        self.level = level
        self.nodes = {}
        self.values = {}
        self.variables = {}
        self.receivers = defaultdict(list)
        self.groups = defaultdict(list)
        self.detectors = defaultdict(list)
        self.structures = {}
        used = {"game", "values", "variables", "raw", "call"}
        for index, part in enumerate(level["parts"]):
            if not isinstance(part, dict) or part.get("path") != CUSTOM:
                continue
            payload = _object(part.get("team"))
            if payload and payload.get("type") == "MP/PlayerDetector":
                data = _object(payload.get("data")) or {}
                identifier = data.get("advancedId")
                position = _coordinates(part)
                if isinstance(identifier, str) and position is not None:
                    try:
                        detector = int(identifier)
                    except ValueError:
                        continue
                    if 0 <= detector <= MAX_ID:
                        self.detectors[detector].append(position)
                continue
            if not payload or not str(payload.get("type")).startswith(PREFIX):
                continue
            data = _object(payload.get("data"))
            if data is None:
                continue
            kind = payload["type"].removeprefix(PREFIX)
            if not snake(kind).isidentifier() or keyword.iskeyword(snake(kind)) and kind != "Return":
                continue
            label = str(payload.get("name") or kind)
            match = re.fullmatch(r"(\d+) +(.+)", label)
            section, title = (match[1], match[2]) if match else ("", label)
            if kind == "Variable" and isinstance(data.get("a"), str):
                title = data["a"]
                self.variables[title] = title
            elif title.lower() in {kind.lower(), str(data.get("operation", "")).lower()}:
                if isinstance(data.get("a"), str) and data["a"].startswith("$"):
                    title += " " + data["a"][1:]
            base = _name(title)
            if kind == "Function" and base in SCRIPT_CALLS:
                base = f"{base}_function"
            alias = _unique(base, used)
            self.nodes[alias] = index
            self.groups[section].append((alias, kind, data))
            if type(data.get("input")) is int and data["input"] >= 0:
                self.receivers[data["input"]].append(alias)
            if type(data.get("result")) is int and data["result"] >= 0:
                self.values.setdefault(data["result"], alias)
        self.routes = {}
        for route, receivers in self.receivers.items():
            label = receivers[0] if len(receivers) == 1 else _unique(receivers[0] + "_group", used)
            self.routes[route] = label
        self.used = used
        self.executable_aliases = {alias for aliases in self.receivers.values() for alias in aliases}

    def _invoke(self, route):
        if route is None or route == -1:
            return []
        if type(route) is not int:
            raise ValueError("invalid execution route")
        if route not in self.routes:
            self.routes[route] = _unique(f"route_{route}", self.used)
        return [f"{self.routes[route]}()"]

    def _operand(self, value):
        if not isinstance(value, str):
            return repr(value)
        normalized = value.strip()
        if re.fullmatch(r"@\d+", normalized):
            name = self.values.get(int(normalized[1:]))
            if name is not None and value == normalized:
                return _reference("values", name)
        if re.fullmatch(r"\$[\w]+", normalized) and value == normalized:
            self.variables.setdefault(normalized[1:], normalized[1:])
            return _reference("variables", normalized[1:])
        return self._literal_source(value)

    @staticmethod
    def _literal_source(value):
        if not isinstance(value, str):
            return f"raw({value!r})"
        try:
            scalar = json.loads(value)
            if scalar is None or type(scalar) in {str, int, bool} or (
                type(scalar) is float and math.isfinite(scalar)
            ):
                if type(scalar) is not int or -2**31 <= scalar < 2**31:
                    return repr(scalar)
        except ValueError:
            pass
        return f"raw({value!r})"

    def _fields(self, kind, data, omit=(), *, runtime=False, method=None):
        omit = set(omit)
        mode = str(data.get("operation", "")).lower()
        if kind == "Vector" and mode == "compose":
            omit.update({"a", "b", "c"})
        if kind == "Convert" and mode == "vector2" and str(data.get("a", "")).lstrip().startswith('"'):
            omit.add("a")
        names = field_map(kind, method)
        output = []
        for field, value in data.items():
            if field in HIDDEN or field in omit:
                continue
            if field in {"output", "alternate"} and field not in names and type(value) is int:
                if value >= 0:
                    route, = self._invoke(value)
                    name = "next_step" if field == "output" else "otherwise"
                    output.append((name, repr(route[:-2])))
                continue
            name = names.get(field, field)
            if not name.isidentifier() or keyword.iskeyword(name):
                continue
            if field == "argumentData" and isinstance(value, str) and value:
                try:
                    records = unpack_arguments(value)
                    formatted = repr(records) if arguments(*records) == value else repr(value)
                except ValueError:
                    formatted = repr(value)
            elif is_operand(kind, field):
                formatted = self._operand(value) if runtime else self._field_operand(value)
            else:
                formatted = repr(value)
            output.append((name, formatted))
        return output

    def _field_operand(self, value):
        return self._operand(value)

    def _event_comments(self, alias, event):
        if event not in {"Interaction", "DetectorEvent"}:
            return []
        part = self.level["parts"][self.nodes[alias]]
        position = _coordinates(part)
        if event == "Interaction":
            return [f"# Interaction (x, y) = {position}"] if position is not None else []
        payload = _object(part["team"])
        detector = (_object(payload["data"]) or {}).get("detectorId")
        comments = [f"# Detector {detector} (x, y) = {point}"
                    for point in self.detectors.get(detector, ())] if type(detector) is int else []
        if position is not None:
            comments.append(f"# Detector event prop (x, y) = {position}")
        return comments

    def _function(self, alias, body, fields=(), *, event=None, parameters=(), returns=None):
        if event:
            decorator = _format_call("game.event", fields, [repr(event)])
        else:
            decorator = "game.control" if not fields else _format_call("game.control", fields)
        block = indent("\n".join(body or ["pass"]), "    ")
        signature = f"{alias}({', '.join(parameters)})"
        if returns is not None:
            signature += f" -> {returns}"
        return "\n".join([*self._event_comments(alias, event), f"@{decorator}", f"def {signature}:", block])

    @staticmethod
    def _receiver_spec(kind, data):
        spec = receiver_spec(kind, data)
        if not spec:
            return None
        receiver = data.get(spec.receiver_field)
        if spec.proxy and (type(receiver) is not int or not 0 <= receiver <= MAX_ID):
            return None
        if spec.receiver_field in data and all(field in data for field in spec.fields[:len(spec.fields) - len(spec.defaults)]):
            return spec
        return None

    def _receiver_source(self, spec, data):
        target = (f"game.{spec.proxy}({data[spec.receiver_field]})" if spec.proxy
                  else receiver_source(self._operand(data["a"])))
        count = len(spec.fields)
        defaults = dict(zip(spec.fields[count - len(spec.defaults):], spec.defaults))
        while count and spec.fields[count - 1] in defaults and (
            spec.fields[count - 1] not in data or data[spec.fields[count - 1]] == literal(defaults[spec.fields[count - 1]])
        ):
            count -= 1
        values = [self._operand(data[field]) if field in data else repr(defaults[field]) for field in spec.fields[:count]]
        values.extend(f"{name}={data[field]!r}" for name, field in spec.options
                      if data.get(field) is not None and data[field] != OPTION_DEFAULTS.get(field))
        args = ", ".join(values)
        return f"{target}.{spec.method}({args})"

    def _node(self, alias, kind, data):
        if kind == "Return":
            return _format_call("game.configure", self._fields(kind, data), [repr(alias)])
        if kind == "Sequence":
            steps = data.get("a", "")
            if isinstance(steps, str) and (not steps.strip() or re.fullmatch(r"\s*\d+(?:\s*,\s*\d+)*\s*", steps)):
                calls = []
                for step in steps.split(",") if steps.strip() else ():
                    calls.extend(self._invoke(int(step)))
                return self._function(alias, calls, self._fields(kind, data, {"a"}))
        if kind == "Branch" and isinstance(data.get("a"), str):
            yes = self._invoke(data.get("output"))
            no = self._invoke(data.get("alternate"))
            block = [f"if {self._operand(data['a'])}:", *indent("\n".join(yes or ["pass"]), "    ").splitlines()]
            if no:
                block.extend(["else:", *indent("\n".join(no), "    ").splitlines()])
            return self._function(alias, block, self._fields(kind, data, {"a", "output", "alternate"}))
        if kind == "Loop" and isinstance(data.get("a"), str):
            mode = str(data.get("operation", "")).lower()
            bounds = data["a"].split(",")
            head = None
            if mode == "while":
                head = f"while {self._operand(data['a'])}:"
            if mode == "for" and len(bounds) == 3:
                head = f"for index in range({', '.join(map(self._operand, bounds))}):"
            if head:
                body = self._invoke(data.get("output"))
                after = self._invoke(data.get("alternate"))
                block = [head, *indent("\n".join(body or ["pass"]), "    ").splitlines()]
                block.extend(after)
                return self._function(alias, block, self._fields(kind, data, {"a", "output", "alternate"}))
        if kind in EVENTS:
            return self._function(alias, self._invoke(data.get("output")),
                                  self._fields(kind, data, {"output"}), event=kind)
        if (kind in {"PlayerAction", "NpcAction", "TeleportPlayer", "SetProperty", "PhysicsAction",
                     "EntityAction", "GameAction", "Camera"} and alias in self.executable_aliases):
            spec = self._receiver_spec(kind, data)
            if spec:
                self.structures[alias] = {"kind": "receiver_action", "method": spec.method, "captures": False}
                fields = self._fields(kind, data, set(data) - {"output", "alternate"})
                return self._function(alias, [self._receiver_source(spec, data)], fields)
        method = f"game.{snake(kind)}"
        fields = self._fields(kind, data)
        if alias in self.executable_aliases:
            return self._function(alias, [_format_call(method, fields)])
        return _format_call(method, fields, [repr(alias)])

    def _join_nodes(self, declarations):
        return "\n\n".join(declarations)

    def _namespace_source(self):
        return "values, variables = game.values, game.vars"

    def _build_source(self, calls):
        return (f"from {__package__}.map_project import MapProject, raw\n\n\n"
                "def build():\n    game = MapProject.load(__file__)\n"
                f"{calls}    return game.finish()\n")

    def generate(self):
        sections = []
        for number, nodes in sorted(self.groups.items()):
            section = f"section_{number}" if number else "logic"
            ordered = sorted(nodes, key=lambda node: (
                0 if node[1] in EVENTS else 1 if node[0] not in self.executable_aliases else 2
            ))
            code = self._join_nodes(self._node(*node) for node in ordered)
            body = indent(self._namespace_source() + "\n\n" + code, "    ")
            sections.append((section, f"def {section}(game: MapProject):\n{body}"))
        calls = "".join(f"    {name}(game)\n" for name, _ in sections)
        source = self._build_source(calls)
        if sections:
            source += "\n\n" + "\n\n\n".join(body for _, body in sections) + "\n"
        layout = {
            "level": self.level,
            "nodes": self.nodes,
            "routes": {name: route for route, name in self.routes.items()},
            "values": {name: value for value, name in self.values.items()},
            "variables": self.variables,
            "structures": self.structures,
        }
        return source, layout


class CompactWriter(ProjectWriter):
    def __init__(self, level):
        super().__init__(level)
        self.by_alias = {alias: (kind, data) for nodes in self.groups.values() for alias, kind, data in nodes}
        self._name_sequences()
        self.by_alias = {alias: (kind, data) for nodes in self.groups.values() for alias, kind, data in nodes}
        self.expressions = ExpressionWriter(self.by_alias, self.values, super()._operand)
        self.inline_calls = {}
        self.structured_text = {}
        self.initial_declarations = {}
        self.initial_lines = []
        self.scoped_initials = False
        self.capture_names = {}
        self.template_ids = Counter(
            data["templateId"] for kind, data in self.by_alias.values()
            if kind == "EntityTemplate" and type(data.get("templateId")) is int
        )
        self.additional_inputs = {
            data[field] for _, data in self.by_alias.values()
            for field in ("stopInput", "resetInput") if type(data.get(field)) is int
        }
        self.event_queues = {}
        self.functions = defaultdict(list)
        self.read_results = set()
        for alias, (kind, data) in self.by_alias.items():
            if kind == "Function" and type(data.get("functionId")) is int:
                self.functions[data["functionId"]].append(alias)
        self.referenced_routes = Counter()
        for kind, data in self.by_alias.values():
            operands = [value for value in data.values() if isinstance(value, str)]
            try:
                operands.extend(value for _, _, value in unpack_arguments(data.get("argumentData", "")))
            except (ValueError, TypeError):
                pass
            for operand in operands:
                self.read_results.update(int(value) for value in re.findall(r"(?<!\w)@(\d+)\b", operand))
            self.referenced_routes.update(self._steps(data) if kind == "Sequence" else ())
            self.referenced_routes.update(data[key] for key in ("output", "alternate")
                                          if type(data.get(key)) is int and data[key] >= 0)
            if kind == "Switch":
                try:
                    self.referenced_routes.update(route for _, route, _ in unpack_arguments(data.get("argumentData", "")))
                except ValueError:
                    pass

    def _name_sequences(self):
        unnamed = {
            alias for alias, (kind, _) in self.by_alias.items()
            if kind == "Sequence" and re.fullmatch(r"sequence(?:_\d+)?", alias)
        }
        incoming = defaultdict(list)
        for alias, (kind, data) in self.by_alias.items():
            for route in [data.get("output"), data.get("alternate"), *(
                self._steps(data) if kind == "Sequence" else ()
            )]:
                if type(route) is int and route >= 0:
                    incoming[route].append(alias)

        def meaning(alias):
            kind, data = self.by_alias[alias]
            if kind in {"SetVariable", "ModifyVariable"}:
                try:
                    variable = json.loads(data.get("a", ""))
                except (ValueError, TypeError):
                    variable = None
                if isinstance(variable, str):
                    return f"{'update' if kind == 'ModifyVariable' else 'set'}_{_name(variable)}"
            if kind == "Hud" and "hudId" in data:
                return f"{_name(data.get('operation', 'change'))}_hud_{data['hudId']}"
            if alias not in unnamed:
                return alias
            return ""

        renamed = {}
        for alias in self.nodes:
            if alias not in unnamed:
                continue
            _, data = self.by_alias[alias]
            parents = [name for name in incoming.get(data.get("input"), ()) if name not in unnamed]
            first_actions = [meaning(node) for step in self._steps(data) for node in self.receivers.get(step, ())]
            if len(parents) == 1:
                hint = meaning(parents[0]).removeprefix("latch_").removeprefix("branch_")
                if hint.isidentifier() and not re.fullmatch(r"\d+", hint):
                    base = f"{hint}_steps"
                else:
                    base = "run_" + next((name for name in first_actions if name), "actions")
            else:
                hint = next((name for name in first_actions if name), "")
                base = f"run_{hint}" if hint else "run_actions"
            renamed[alias] = _unique(_name(base), self.used)
        self.unnamed_sequences = set(renamed.values())
        self.nodes = {renamed.get(alias, alias): index for alias, index in self.nodes.items()}
        self.groups = {
            section: [(renamed.get(alias, alias), kind, data) for alias, kind, data in rows]
            for section, rows in self.groups.items()
        }
        self.receivers = {route: [renamed.get(alias, alias) for alias in rows]
                          for route, rows in self.receivers.items()}
        self.routes = {route: renamed.get(alias, alias) for route, alias in self.routes.items()}
        self.executable_aliases = {renamed.get(alias, alias) for alias in self.executable_aliases}

    @staticmethod
    def _steps(data):
        steps = data.get("a")
        if isinstance(steps, str) and re.fullmatch(r"\s*\d+(?:\s*,\s*\d+)*\s*", steps):
            return [int(step) for step in steps.split(",")]
        return []

    def _inline_call(self, step, *, allow_result=False):
        receivers = self.receivers.get(step, ())
        if len(receivers) != 1 or self.referenced_routes[step] != 1:
            return None
        alias, = receivers
        kind, data = self.by_alias[alias]
        if (kind != "CallFunction" or any(data.get(port, -1) != -1 for port in ("output", "alternate"))
                or not allow_result and data.get("result", -1) != -1):
            return None
        call = self._function_source(data)
        if call:
            function, source = call
            return (function, alias, step), source
        return None

    def _function_source(self, data):
        functions = self.functions.get(data.get("functionId"), ())
        if len(functions) != 1:
            return None
        function, = functions
        try:
            records = unpack_arguments(data.get("argumentData", ""))
        except (ValueError, TypeError):
            return None
        args = ", ".join(self._operand(value) for _, _, value in records)
        return function, f"{function}({args})"

    def _namespace_source(self):
        return "state, results = game.state_values, game.values"

    def _capture_name(self, alias):
        if alias not in self.capture_names:
            kind, _ = self.by_alias[alias]
            name = {"QueryPlayers": "players", "QueryEntities": "npcs" if
                    self.by_alias[alias][1].get("operation") == "NpcByUID" else f"{alias}_result",
                    "Random": "angle" if "angle" in alias else "random_value",
                    "EntityAction": "entity"}.get(kind, f"{alias}_result")
            self.capture_names[alias] = _unique(name, self.used)
        return self.capture_names[alias]

    def _loop_target(self, alias, name):
        if alias not in self.capture_names:
            self.capture_names[alias] = _unique(name, self.used)
        return self.capture_names[alias]

    def _build_source(self, calls):
        if not self.initial_lines:
            return super()._build_source(calls)
        initials = "\n".join(self.initial_lines)
        variables = f"from {__package__}.gunsaw import variable\n" if self.scoped_initials else ""
        return (f"from {__package__}.map_project import MapProject, raw\n"
                f"{variables}\n"
                f"{initials}\n\n\n"
                "def build():\n    game = MapProject.load(__file__, globals())\n"
                f"{calls}    return game.finish()\n")

    def _declare_initials(self, visible):
        used = {"MapProject", "raw", "globals", "build", "logic", "variable"}
        used.update(f"section_{section}" for section in self.groups if section)
        declared = set()
        for alias, (kind, data) in self.by_alias.items():
            scope = str(data.get("scope") or "Map").strip().lower() or "map"
            if (alias not in visible or kind != "Variable" or not isinstance(data.get("a"), str)
                    or scope not in VARIABLE_SCOPES):
                continue
            variable = data["a"]
            if scope == "map":
                self.expressions.state(variable)
                state_name = self.expressions.names[variable]
            else:
                state_name = state_alias(variable)
            name = _unique(_name(state_name), used)
            initial = data.get("b")
            source = "None" if initial is None else self._literal_source(initial)
            if scope != "map":
                self.scoped_initials = True
                source = f"variable({source}, scope={scope!r})"
            self.initial_lines.append(f"{name} = {source}")
            self.initial_declarations[name] = (alias, state_name if scope == "map" else None)
            declared.add(alias)
        return declared

    @staticmethod
    def _function_signature(data):
        used = {*SCRIPT_CALLS, "game", "state", "results", "values", "variables", "raw"}
        parameters = {}
        signature = []
        try:
            for kind, _, name in unpack_arguments(data.get("argumentData", "")):
                alias = _unique(_name(name), used)
                parameters[name] = alias
                canonical = value_type(kind)
                signature.append(f"{alias}: {PYTHON_ANNOTATIONS.get(canonical, repr(canonical))}")
            returns = value_type(data.get("operation") or "Null")
        except (ValueError, TypeError):
            return None
        return parameters, signature, PYTHON_ANNOTATIONS.get(returns, repr(returns))

    def _operand(self, value):
        return self.expressions.render(value)

    def _field_operand(self, value):
        expression = self._operand(value)
        if isinstance(value, str) and re.fullmatch(r"@\d+", value):
            return f"lambda: {expression}"
        return expression

    def _join_nodes(self, declarations):
        result = []
        previous_compact = False
        for declaration in declarations:
            compact = declaration.startswith("game.") and "\n" not in declaration
            if result and not (compact and previous_compact):
                result.append("")
            result.append(declaration)
            previous_compact = compact
        return "\n".join(result)

    def _fields(self, kind, data, omit=(), *, runtime=False, method=None):
        omit = set(omit)
        if data.get("scope") == "Map":
            omit.add("scope")
        if kind == "Hud":
            omit.update({"hudColor", "hudAnchor", "hudFontSize", "hudKind", "hudOpacity", "hudAudience"})
        if kind == "Interaction":
            omit.add("interactionRadius")
        return super()._fields(kind, data, omit, runtime=runtime, method=method)

    def _push_and_emit(self, alias, steps):
        if len(steps) != 2 or any(self.referenced_routes[step] != 1 for step in steps):
            return None
        push, emit = (self.receivers.get(step, ()) for step in steps)
        if len(push) != 1 or len(emit) != 1:
            return None
        push_kind, push_data = self.by_alias[push[0]]
        emit_kind, emit_data = self.by_alias[emit[0]]
        if (push_kind != "Array" or push_data.get("operation") != "Push"
                or emit_kind != "EmitEvent" or "b" not in push_data or "eventId" not in emit_data):
            return None
        self.event_queues[alias] = [push[0], emit[0]]
        item = self._field_operand(push_data["b"])
        return f"game.push_and_emit({alias!r}, item={item}, event={emit_data['eventId']!r})"

    def _once(self, alias, data):
        if (data.get("operation") != "CompareExchange" or data.get("scope", "Map") != "Map"
                or data.get("b") != "false" or data.get("c") != "true"
                or data.get("result", -1) != -1 or data.get("alternate", -1) != -1):
            return None
        try:
            flag = json.loads(data.get("a", ""))
        except (ValueError, TypeError):
            return None
        if not isinstance(flag, str):
            return None
        calls = self._invoke(data.get("output"))
        if calls:
            route = calls[0][:-2]
            return f"game.once({alias!r}, {flag!r}, then={route!r})"
        return None

    def _expanded(self, roots):
        visible = set()
        for route in roots:
            receivers = self.receivers.get(route, ())
            for alias in receivers:
                visible.add(alias)
                kind, data = self.by_alias[alias]
                if kind == "Sequence":
                    steps = self._steps(data)
                    if len(steps) <= 3:
                        for step in steps:
                            visible.update(self.receivers.get(step, ()))
                if kind in {"Branch", "Loop"}:
                    for edge in ("output", "alternate"):
                        visible.update(self.receivers.get(data.get(edge), ()))
        return visible

    def _visible(self):
        if len(self.by_alias) <= 80:
            return set(self.by_alias)
        visible = {
            alias for alias, (kind, _) in self.by_alias.items()
            if kind in EVENTS or kind in {"Variable", "Function"} or (kind == "Sequence" and alias not in self.unnamed_sequences)
        }
        roots = [data.get("output") for kind, data in self.by_alias.values() if kind in EVENTS]
        visible.update(self._expanded(roots))
        continuation = {self.by_alias[alias][1].get("output") for alias in visible}
        for alias in self.unnamed_sequences:
            route = self.by_alias[alias][1].get("input")
            if route in continuation or self.referenced_routes[route] > 1:
                visible.add(alias)
        return visible

    def _variable_source(self, kind, data):
        operation = variable_operation(kind, data)
        if operation is None or not isinstance(data.get("a"), str):
            return None
        scope = data.get("scope")
        if scope is None:
            scope = "Map"
        if not isinstance(scope, str):
            return None
        try:
            name = json.loads(data["a"])
        except ValueError:
            name = None
        if isinstance(name, str) and scope.strip().lower() in {"", "map"}:
            target = self.expressions.state(name)
        else:
            target = f"state_in({scope!r})[{self._operand(data['a'])}]"
        count = VARIABLE_CALLS[operation][1] if operation in VARIABLE_CALLS else 1
        args = [self._operand(data.get(key, "")) for key in "bc"[:count]]
        if operation in VARIABLE_CALLS:
            callee = VARIABLE_CALLS[operation][0]
            source = f"{callee}({', '.join([target, *args])})"
        elif operation in {"Min", "Max"}:
            source = f"{target} = {operation.lower()}({target}, {args[0]})"
        else:
            symbol = STATE_CHANGE.get(operation, "")
            source = f"{target} {symbol}= {args[0]}"
        return variable_method(operation), source

    def _action_source(self, kind, data, *, omit=()):
        spec = self._receiver_spec(kind, data)
        if spec:
            return f"receiver:{spec.method}", self._receiver_source(spec, data)
        if kind in {"SetVariable", "ModifyVariable"}:
            variable = self._variable_source(kind, data)
            if variable:
                return variable
        if kind == "Debug" and "a" in data and str(data.get("operation", "")).lower() in {"", "value"}:
            return "debug", f"debug({self._operand(data['a'])})"
        if kind == "Sleep" and "a" in data:
            return "sleep", f"sleep({self._operand(data['a'])})"
        if kind == "EmitSignal" and type(data.get("alternate")) is int and data["alternate"] >= 0:
            return "emit_signal", f"emit_signal({data['alternate']})"
        specialized = operation_method(kind, data.get("operation"))
        method = specialized or snake(kind)
        omit = set(omit)
        if specialized:
            omit.add("operation")
        fields = self._fields(kind, data, omit, runtime=True, method=method)
        if kind == "QueryPlayers" and str(data.get("operation", "")).lower() in {"allplayers", "aliveplayers"}:
            fields = [(name, value) for name, value in fields if name != "arg1" or value != "''"]
        if method in READABLE_ARGUMENTS:
            names = field_map(kind, method)
            renamed = {names[field]: name for field, name in READABLE_ARGUMENTS[method].items()}
            fields = [(renamed.get(name, name), value) for name, value in fields
                      if not (renamed.get(name) == "seed" and value == "None")]
        return method, _format_call(f"game.{method}", fields)

    def _node(self, alias, kind, data):
        if alias in self.structured_text:
            return self.structured_text[alias]
        if kind == "Return":
            return super()._node(alias, kind, data)
        if kind == "Sequence":
            steps = self._steps(data)
            queue = self._push_and_emit(alias, steps)
            if queue:
                return queue
            lines = []
            bindings = []
            for step in steps:
                call = self._inline_call(step)
                if call:
                    binding, source = call
                    bindings.append(binding)
                    lines.append(source)
                else:
                    lines.extend(self._invoke(step))
            if bindings:
                self.inline_calls[alias] = bindings
                return self._function(alias, lines, self._fields(kind, data, {"a"}))
        if kind == "ModifyVariable":
            latch = self._once(alias, data)
            if latch:
                return latch
        if kind == "CallFunction":
            call = self._function_source(data)
            if call:
                self.structures[alias] = {"kind": "function_call"}
                fields = self._fields(kind, data, {"functionId", "argumentData"})
                return self._function(alias, [call[1]], fields)
        spec = self._receiver_spec(kind, data)
        if spec:
            self.structures[alias] = {"kind": "receiver_action", "method": spec.method, "captures": False}
            fields = self._fields(kind, data, set(data) - {"output", "alternate"})
            return self._function(alias, [self._receiver_source(spec, data)], fields)
        if kind in {"SetVariable", "ModifyVariable"}:
            variable = self._variable_source(kind, data)
            if variable:
                _, source = variable
                self.structures[alias] = {"kind": "variable"}
                fields = self._fields(kind, data, {"a", "b", "c", "operation", "scope"})
                return self._function(alias, [source], fields)
        if kind == "Variable" and data.get("scope", "Map") == "Map":
            fields = self._fields(kind, data, {"a", "scope", "operation"})
            return _format_call("game.variable", fields, [repr(alias)])
        if kind == "EntityTemplate" and "kind" not in data:
            template = data.get("templateId")
            if type(template) is int and 0 <= template <= MAX_ID and self.template_ids[template] == 1:
                fields = [("kind" if name == "operation" else name, value)
                          for name, value in self._fields(kind, data, {"templateId"})]
                return _format_call("game.entity_template", fields, [str(template)])
        loop = str(data.get("operation", "")).lower()
        if (kind not in EVENTS | {"Sequence", "Branch"} and not (kind == "Loop" and loop in {"for", "while"})):
            method = operation_method(kind, data.get("operation"))
            if method:
                fields = self._fields(kind, data, {"operation"}, method=method)
                return _format_call(f"game.{method}", fields, [repr(alias)])
            return _format_call(f"game.{snake(kind)}", self._fields(kind, data), [repr(alias)])
        return super()._node(alias, kind, data)

    def _structure(self, visible):
        queue_aliases = {
            alias for alias, (kind, data) in self.by_alias.items()
            if kind == "Sequence" and self._push_and_emit(alias, self._steps(data))
        }
        reserved = queue_aliases | {member for children in self.event_queues.values() for member in children}
        folded, roots = set(), set()
        priority = {"Function": 0, "Sequence": 1, "Branch": 2, "Loop": 2}
        priority.update((kind, 1) for kind in QUERY_KINDS)
        candidates = sorted((alias for alias in self.by_alias if alias in visible),
                            key=lambda alias: 0 if self.by_alias[alias][0] in EVENTS
                            else priority.get(self.by_alias[alias][0], 3))
        for alias in candidates:
            if alias in folded or alias in reserved:
                continue
            kind, data = self.by_alias[alias]
            code = StructuredCode(self, reserved, roots, {alias}, visible)
            event = None
            parameters, returns = (), None
            if kind in EVENTS:
                block, body = code.edge(data.get("output"))
                structure = {"kind": "event", "block": block}
                omit = {"output"}
                event = kind
            elif kind == "Function" and (signature := self._function_signature(data)) is not None:
                code.parameters, parameters, returns = signature
                code.in_function = True
                block, body = code.edge(data.get("output"))
                structure = {"kind": "function_definition", "block": block}
                omit = set(data)
            elif kind == "Sequence" and self._steps(data):
                block, body = code.sequence(alias, self._steps(data))
                structure = {"kind": "sequence", "block": block}
                omit = {"a"}
            elif ((kind in QUERY_KINDS or self._receiver_spec(kind, data))
                  and type(data.get("output")) is int and data["output"] >= 0
                  and data.get("alternate", -1) == -1):
                method, action = self._action_source(kind, data, omit={"output", "alternate"})
                receiver = method.startswith("receiver:")
                captures = type(data.get("result")) is int and data["result"] in self.read_results
                if not receiver and type(data.get("result")) is int and data["result"] >= 0:
                    captures = True
                if captures:
                    target = self._capture_name(alias)
                    action = f"{target} = {action}"
                    code.bindings[alias] = target
                block, continuation = code.edge(data["output"])
                body = [action, *continuation]
                structure = {"kind": "receiver_action" if receiver else "query",
                             "method": method.removeprefix("receiver:"), "captures": captures, "block": block}
                omit = set(data)
            elif kind == "Branch" and isinstance(data.get("a"), str):
                plan, body = code.branch(alias, data)
                structure = {"kind": "branch", "branch": plan}
                omit = {"a", "output", "alternate"}
            elif kind == "Switch" and isinstance(data.get("a"), str):
                result = self._switch_source(code, data)
                if result is None:
                    continue
                structure, body = result
                omit = {"a", "output", "argumentData"}
            elif kind == "Loop" and isinstance(data.get("a"), str):
                mode = str(data.get("operation", "")).lower()
                bounds = data["a"].split(",")
                if mode == "while":
                    head = f"while {self._operand(data['a'])}:"
                elif mode == "for" and len(bounds) == 3:
                    head = f"for index in range({', '.join(map(self._operand, bounds))}):"
                else:
                    continue
                loop, loop_body = code.edge(data.get("output"))
                after, after_body = code.edge(data.get("alternate"))
                body = [head, *code._body(loop_body)]
                if after_body != ["pass"]:
                    body.extend(after_body)
                structure = {"kind": "loop", "body": loop, "after": after}
                omit = {"a", "output", "alternate"}
            else:
                continue
            roots.add(alias)
            folded.update(code.folded)
            self.structures[alias] = structure
            self.structured_text[alias] = self._function(alias, body, self._fields(kind, data, omit), event=event,
                                                         parameters=parameters, returns=returns)
        return folded

    def _switch_source(self, code, data):
        try:
            records = unpack_arguments(data.get("argumentData", ""))
            values = [json.loads(value) for _, _, value in records]
            if not records or any(PROPERTY_TYPES.get(type(value)) != kind
                                  for value, (kind, _, _) in zip(values, records)):
                return None
            for value in values:
                literal(value)
        except (ValueError, TypeError):
            return None
        lines = [f"match {self._operand(data['a'])}:"]
        cases = []
        bindings = code.bindings.copy()
        for route, group in groupby(zip(values, records), key=lambda row: row[1][1]):
            rows = list(group)
            choices = " | ".join(repr(value) for value, _ in rows)
            code.bindings = bindings.copy()
            plan, body = code.edge(route)
            lines.extend([f"    case {choices}:", *indent("\n".join(body), "        ").splitlines()])
            cases.append({"block": plan, "values": [record[2] for _, record in rows]})
        code.bindings = bindings
        default, body = code.edge(data.get("output"))
        lines.extend(["    case _:", *indent("\n".join(body), "        ").splitlines()])
        return {"kind": "switch", "cases": cases, "default": default}, lines

    def generate(self):
        visible = self._visible()
        folded = self._structure(visible)
        for alias in visible:
            kind, data = self.by_alias[alias]
            if kind != "Sequence" or alias in folded or alias in self.structures:
                continue
            steps = self._steps(data)
            if self._push_and_emit(alias, steps):
                folded.update(self.event_queues[alias])
            else:
                for step in steps:
                    inline = self._inline_call(step)
                    if inline:
                        folded.add(inline[0][1])
        visible.difference_update(folded)
        for alias in sorted(visible):
            kind, data = self.by_alias[alias]
            for field in "abc":
                value = data.get(field)
                if isinstance(value, str) and value.startswith("@") and is_operand(kind, field):
                    self.expressions.render(value)
        visible.difference_update(
            alias for alias in self.expressions.expanded if alias not in self.executable_aliases
            and self.by_alias[alias][0] not in EVENTS | {"Variable", "Function"}
        )
        declarations = self._declare_initials(visible)
        self.groups = {section: [node for node in nodes if node[0] in visible and node[0] not in declarations]
                       for section, nodes in self.groups.items()}
        self.groups = {section: nodes for section, nodes in self.groups.items() if nodes}
        source, layout = super().generate()
        layout.update(
            retained=[alias for alias in self.nodes if alias not in visible],
            inline_calls=self.inline_calls,
            event_queues=self.event_queues,
            structures=self.structures,
            expressions=self.expressions.fingerprints,
            state_names=self.expressions.state_names,
            initial_declarations=self.initial_declarations,
        )
        return source, layout


def project_source(level, *, detailed=False):
    writer = ProjectWriter if detailed else CompactWriter
    source, layout = writer(level).generate()
    return add_editor_bindings(source, layout), layout


def write_layout(source, target, layout):
    data = json.dumps(layout, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
    write_output(source, layout_path(target), data + "\n")


def main():
    parser = argparse.ArgumentParser(description="Decompile a Gunsaw map into Python source and a layout file.")
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--detailed", action="store_true", help="show all props and execution routes")
    args = parser.parse_args()
    try:
        if args.output.suffix.lower() != ".py":
            raise ValueError("the Python filename must end with .py")
        level = decode_map(args.source.read_text(encoding="utf-8-sig"))
        code, layout = project_source(level, detailed=args.detailed)
        write_layout(args.source, args.output, layout)
        write_output(args.source, args.output, code)
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()

