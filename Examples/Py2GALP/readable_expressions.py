import ast
import json
import math
from contextlib import contextmanager
from keyword import iskeyword
from textwrap import indent
import re

from .script_operations import OPERATIONS
from .receiver_actions import PROPERTY_METHODS, receiver_source

COMPARE = {"equal": "==", "notequal": "!=", "less": "<", "lessorequal": "<=",
           "greater": ">", "greaterorequal": ">="}
MATH = {"add": "+", "subtract": "-", "multiply": "*", "divide": "/", "modulo": "%",
        "power": "**", "and": "&", "or": "|", "xor": "^", "leftshift": "<<", "rightshift": ">>"}
STATE_CHANGE = {"Add": "+", "Subtract": "-", "Multiply": "*", "Divide": "/", "Modulo": "%"}
VARIABLE_CALLS = {"Toggle": ("toggle", 0), "Reset": ("reset", 0), "CompareExchange": ("compare_and_set", 2)}
VARIABLE_OPERATIONS = {
    name.lower(): name for name in ("Set", "Min", "Max", *STATE_CHANGE, *VARIABLE_CALLS)
}
VARIABLE_OPERATIONS.update({
    symbol: name for name, symbol in STATE_CHANGE.items()
})
VARIABLE_OPERATIONS.update({symbol + "=": name for name, symbol in STATE_CHANGE.items()})
VARIABLE_OPERATIONS.update({"=": "Set", "!": "Toggle"})
PURE_OPERATIONS = {}
for _method, _operation in OPERATIONS.items():
    if not _operation.executes and _operation.result and _operation.kind not in {"Constant", "Convert", "GameProperty"}:
        PURE_OPERATIONS.setdefault((_operation.kind, (_operation.operation or "").lower()), (_method, _operation))


def variable_operation(kind, data):
    if kind == "SetVariable":
        return "Set"
    return VARIABLE_OPERATIONS.get(str(data.get("operation", "")).strip().lower())


def variable_method(operation):
    if operation == "Set":
        return "state="
    if operation in STATE_CHANGE:
        return f"state{STATE_CHANGE[operation]}="
    if operation in VARIABLE_CALLS:
        return VARIABLE_CALLS[operation][0]
    return f"state:{operation.lower()}"


def state_alias(name):
    name = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    name = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", name)
    return re.sub(r"\W+", "_", name.lower()).strip("_") or "variable"


class ExpressionWriter:
    def __init__(self, nodes, values, literal_source):
        self.nodes = nodes
        self.values = values
        self.literal_source = literal_source
        self.names = {}
        self.state_names = {}
        self.fingerprints = {}
        self.expanded = set()
        self.bindings = {}
        self.parameters = {}

    @contextmanager
    def bind(self, bindings, parameters):
        previous = self.bindings, self.parameters
        self.bindings, self.parameters = bindings, parameters
        try:
            yield
        finally:
            self.bindings, self.parameters = previous

    def state(self, name):
        if name not in self.names:
            prefix = state_alias(name)
            alias, index = prefix, 1
            while alias in self.state_names:
                index += 1
                alias = f"{prefix}_{index}"
            self.names[name] = alias
            self.state_names[alias] = name
        alias = self.names[name]
        return f"state.{alias}" if alias.isidentifier() and not iskeyword(alias) else (
            f"state[{alias!r}]"
        )

    def render(self, value):
        source = self._operand(value, ())
        if isinstance(value, str) and value.startswith("@"):
            node = ast.parse(source, mode="eval").body
            source = self._format(node)
            fingerprint = ast.dump(node, include_attributes=False)
            originals = self.fingerprints.setdefault(value, [])
            if fingerprint not in originals:
                originals.append(fingerprint)
        return source

    def _format(self, node):
        source = ast.unparse(node)
        if isinstance(node, ast.JoinedStr) and len(source) > 100:
            lines, parts = [], []
            for value in node.values:
                combined = ast.unparse(ast.JoinedStr(values=[*parts, value]))
                if parts and len(combined) > 90:
                    lines.append(ast.unparse(ast.JoinedStr(values=parts)))
                    parts = []
                parts.append(value)
            lines.append(ast.unparse(ast.JoinedStr(values=parts)))
            return "(\n" + indent("\n".join(lines), "    ") + "\n)"
        if isinstance(node, ast.IfExp) and len(source) > 105:
            lines = [self._format(node.body), f"if {self._format(node.test)}"]
            alternative = node.orelse
            while isinstance(alternative, ast.IfExp):
                lines.append(f"else {self._format(alternative.body)}")
                lines.append(f"if {self._format(alternative.test)}")
                alternative = alternative.orelse
            lines.append(f"else {self._format(alternative)}")
            return "(\n" + indent("\n".join(lines), "    ") + "\n)"
        return source

    def _operand(self, value, trail):
        source = self._expand_operand(value, trail)
        if isinstance(value, str) and re.fullmatch(r"@\d+", value):
            name = self.values.get(int(value[1:]))
            if name is not None and source != self.bindings.get(name, f"results.{name}"):
                self.expanded.add(name)
        return source

    def _expand_operand(self, value, trail):
        if not isinstance(value, str):
            return self.literal_source(value)
        if re.fullmatch(r"\$[\w]+", value):
            if value[1:] in self.parameters:
                return self.parameters[value[1:]]
            return self.state(value[1:])
        if not re.fullmatch(r"@\d+", value):
            return self.literal_source(value)
        result = int(value[1:])
        if result in self.bindings:
            return self.bindings[result]
        name = self.values.get(result)
        if name is None:
            return f"raw({value!r})"
        fallback = self.bindings.get(name, f"results.{name}")
        if name in trail or len(trail) >= 16:
            return fallback
        kind, data = self.nodes[name]
        operation = str(data.get("operation", "")).lower()

        def arg(key):
            return self._operand(data[key], (*trail, name))

        try:
            if kind == "Select":
                condition, yes, no = arg("a"), arg("b"), arg("c")
                if yes == "True" and no == "False":
                    return condition
                if yes == "False" and no == "True":
                    return f"(not ({condition}))"
                if no == "False":
                    return f"(({condition}) and ({yes}))"
                if yes == "True":
                    return f"(({condition}) or ({no}))"
                return f"(({yes}) if ({condition}) else ({no}))"
            if kind in {"Math", "Compare"}:
                symbol = (MATH if kind == "Math" else COMPARE).get(operation)
                if symbol:
                    return f"(({arg('a')}) {symbol} ({arg('b')}))"
                if kind == "Math" and operation in {"negate", "not"}:
                    return f"({'-' if operation == 'negate' else '~'}({arg('a')}))"
            if kind == "Boolean":
                if operation == "not":
                    return f"(not ({arg('a')}))"
                if operation in {"and", "nand", "or", "nor"}:
                    symbol = "and" if operation in {"and", "nand"} else "or"
                    body = f"(({arg('a')}) {symbol} ({arg('b')}))"
                    return f"(not {body})" if operation in {"nand", "nor"} else body
                if operation in {"xor", "xnor"}:
                    return f"(({arg('a')}) {'!=' if operation == 'xor' else '=='} ({arg('b')}))"
            if kind == "Variable" and isinstance(data.get("a"), str) and data.get("scope", "Map") == "Map":
                return self.state(data["a"])
            if kind == "GetVariable" and data.get("scope", "Map") in ("", "Map"):
                variable = json.loads(data["a"])
                if isinstance(variable, str):
                    return self.state(variable)
            if kind == "IsValid":
                return f"is_valid({arg('a')})"
            if kind == "GameProperty":
                method = PROPERTY_METHODS.get(operation.strip())
                if method:
                    return f"{receiver_source(arg('a'))}.{method}()"
                return f"get_property({arg('a')}, {data['operation']!r})"
            if kind == "String":
                if operation == "concat":
                    left, right = arg("a"), arg("b")
                    parts = []
                    for source in (left, right):
                        node = ast.parse(source, mode="eval").body
                        if isinstance(node, ast.JoinedStr):
                            parts.extend(node.values)
                        elif isinstance(node, ast.Constant) and isinstance(node.value, str):
                            parts.append(node)
                        elif (isinstance(node, ast.Call) and isinstance(node.func, ast.Name)
                              and node.func.id == "convert" and len(node.args) == 2 and not node.keywords
                              and isinstance(node.args[1], ast.Constant) and node.args[1].value == "String"):
                            parts.append(ast.FormattedValue(value=node.args[0], conversion=-1))
                        else:
                            return f"concat({left}, {right})"
                    return ast.unparse(ast.JoinedStr(values=parts))
                if operation in {"format", "contains", "startswith", "endswith"}:
                    method = {"format": "format_text", "contains": "contains_text",
                              "startswith": "starts_with", "endswith": "ends_with"}[operation]
                    return f"{method}({arg('a')}, {arg('b')})"
                if operation in {"uppercase", "lowercase", "trim"}:
                    method = {"uppercase": "upper", "lowercase": "lower", "trim": "strip"}[operation]
                    return f"(({arg('a')}).{method}())"
            if kind == "Array" and operation == "length":
                return f"len({arg('a')})"
            if kind == "Array" and operation == "get":
                return f"({arg('a')})[{arg('b')}]"
            if kind == "Dictionary" and operation == "get":
                source = re.fullmatch(r"@(\d+)", data["a"])
                alias = self.values.get(int(source[1])) if source else None
                if alias in self.bindings:
                    source_kind, source_data = self.nodes[alias]
                    if source_kind == "Dictionary" and str(source_data.get("operation", "")).lower() in {"create", "copy"}:
                        return f"{self.bindings[alias]}[{arg('b')}]"
            if kind == "Constant":
                expected = {"integer": int, "float": float, "boolean": bool, "string": str,
                            "null": type(None)}.get(operation)
                if expected is not None and type(json.loads(data["a"])) is expected:
                    return self.literal_source(data["a"])
                return f"constant({arg('a')}, {data['operation']!r})"
            if kind == "Convert":
                if operation == "vector2":
                    text = json.loads(data["a"]) if data["a"].lstrip().startswith('"') else None
                    if isinstance(text, str):
                        try:
                            components = tuple(map(float, text.split(",")))
                        except ValueError:
                            components = ()
                        if len(components) == 2 and all(map(math.isfinite, components)):
                            return f"vector({components[0]!r}, {components[1]!r})"
                return f"convert({arg('a')}, {data['operation']!r})"
            pure = PURE_OPERATIONS.get((kind, operation)) or PURE_OPERATIONS.get((kind, ""))
            if pure:
                method, spec = pure
                args = [arg(key) for key in "abc"[:len(spec.fields)]]
                args.extend(f"{label}={data[field]!r}" for label, field in spec.options)
                return f"{method}({', '.join(args)})"
        except (KeyError, ValueError, TypeError):
            pass
        return fallback

