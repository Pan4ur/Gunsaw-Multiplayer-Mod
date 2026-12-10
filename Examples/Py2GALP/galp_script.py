import ast
import inspect
import textwrap

from .galp import CUSTOM, MAX_ID, OWNED_SCOPES, PROPERTY_TYPES, SCALAR_TYPES
from .galp import _object, _stored, arguments, literal, occupied_routes, ref
from .map_project import INTERNAL, NAMED_ACTIONS, field_map, is_operand, snake
from .receiver_actions import GAME_PROPERTY_TYPES, PROPERTY_GETTERS, authoring_spec, proxy_id, receiver_call
from .receiver_actions import receiver_option, receiver_proxy
from .script_operations import ALTERNATE_ACTIONS, COLLECTION_METHODS, OPERATIONS, value_type

MATH = {
    ast.Add: "Add", ast.Sub: "Subtract", ast.Mult: "Multiply", ast.Div: "Divide",
    ast.Mod: "Modulo", ast.Pow: "Power", ast.BitAnd: "And", ast.BitOr: "Or",
    ast.BitXor: "Xor", ast.LShift: "LeftShift", ast.RShift: "RightShift",
}
COMPARE = {
    ast.Eq: "Equal", ast.NotEq: "NotEqual", ast.Lt: "Less",
    ast.LtE: "LessOrEqual", ast.Gt: "Greater", ast.GtE: "GreaterOrEqual",
}
UNARY = {
    ast.Not: ("Boolean", "Not"),
    ast.USub: ("Math", "Negate"),
    ast.Invert: ("Math", "Not"),
}
VARIABLE_UPDATES = {ast.Add, ast.Sub, ast.Mult, ast.Div, ast.Mod}
MUTATIONS = {"toggle": ("Toggle", ()), "reset": ("Reset", ()),
             "set_min": ("Min", ("value",)), "set_max": ("Max", ("value",)),
             "compare_and_set": ("CompareExchange", ("expected", "replacement"))}
NULLABLE_TYPES = {"Array", "Dictionary", "PlayerRef", "EntityRef", "NpcRef", "PropRef", "ExecutionRef"}
BEFORE_KINDS = {"Branch", "Switch", "Sequence", "EventControl"}


class ScriptError(ValueError):
    pass


class ScriptCompiler:
    def __init__(self, level, events):
        self.level = level
        self.reserved = occupied_routes(level.parts, events)
        self.next_route = 0
        self.readers = {}
        self.scopes = {}
        for scope, name in level.scoped_variables:
            self.scopes.setdefault(name, set()).add(scope)
        self.globals = None
        self.locals = set()
        self.local_reads = {}
        self.local_storage = None
        self.prefix = []
        self.collection_types = {}
        self.element_types = {}
        self.in_function = False
        self.timer_routes = {}
        self.before_event = None
        self.current_node = None
        self.event_types = {}

    def route(self):
        while self.next_route in self.reserved:
            self.next_route += 1
        if self.next_route > MAX_ID:
            raise ValueError("ran out of Advanced Logic IDs")
        route = self.next_route
        self.next_route += 1
        return route

    def compile(self, event, fields, handler, parameters=None):
        self.before_event = fields.get("operation") if event == "BeforeEvent" else None
        self.event_types = {}
        if event not in {"Function", "CustomEvent", "AddonEvent"} and parameters is not None:
            player_names = {"player", "killer", "attacker", "victim", "carrier", "grabber"}
            for name in parameters:
                if name in player_names:
                    self.event_types[name] = "PlayerRef"
                elif name == "npc":
                    self.event_types[name] = "NpcRef"
                elif name in {"entity", "other"}:
                    self.event_types[name] = "EntityRef"
                elif name == "owner" and fields.get("scope") in OWNED_SCOPES:
                    self.event_types[name] = fields["scope"] + "Ref"
        entry = self.compile_body(handler, parameters, event == "Function")
        if "_condition" in fields:
            fields = fields.copy()
            fields["c"] = self.interaction_condition(handler, fields.pop("_condition"))
        self.level.logic(event, output=entry, **{"name": handler.__name__, **fields})

    def interaction_condition(self, handler, condition):
        parameters = inspect.signature(condition).parameters
        if set(parameters) - {"player", "position"}:
            self.error(self.current_node, "interaction conditions accept only player and position")
        lines, start = inspect.getsourcelines(handler)
        tree = ast.parse(textwrap.dedent("".join(lines)))
        line = condition.__code__.co_firstlineno
        matches = [node.value for node in ast.walk(tree) if isinstance(node, ast.keyword)
                   and node.arg == "condition" and isinstance(node.value, ast.Lambda)
                   and start + node.value.lineno - 1 == line]
        if len(matches) != 1:
            self.error(self.current_node, "put the condition lambda inside @game.on_interact")
        self.locals = set()
        self.collection_types = self.event_types.copy()
        return self.pure_expression(matches[0].body, {name: "$" + name for name in parameters})

    def compile_body(self, handler, parameters, in_function=False):
        lines, self.start_line = inspect.getsourcelines(handler)
        self.filename = inspect.getsourcefile(handler)
        function, = ast.parse(textwrap.dedent("".join(lines))).body
        if not isinstance(function, ast.FunctionDef):
            self.error(function, "event handler must be a regular def")
        self.current_node = function
        self.globals = None
        self.locals = set()
        self.local_reads = {}
        self.local_storage = None
        self.collection_types = self.event_types.copy()
        self.element_types = {}
        self.in_function = in_function
        if in_function:
            self.collection_types.update(self.level.functions[function.name][1])
        elif parameters:
            for name, parameter in inspect.signature(handler).parameters.items():
                if parameter.annotation is not parameter.empty:
                    try:
                        self.collection_types[name] = value_type(parameter.annotation)
                    except ValueError:
                        pass
        if parameters is None:
            if inspect.signature(handler).parameters:
                self.error(function, "this event handler must have no parameters")
            return self.block(function.body, -1, {}, 0)
        return self.python_block(function, parameters)

    def compile_timers(self, timers):
        for name in timers:
            self.timer_routes[name] = {port: self.route() for port in ("start", "stop", "reset", "result")}
        for name, (duration, handlers) in timers.items():
            ports = self.timer_routes[name]
            routes = {}
            if callable(duration):
                duration = self.timer_duration(duration)
            for when, callbacks in handlers.items():
                entries = []
                for callback in callbacks:
                    parameters = inspect.signature(callback).parameters
                    if set(parameters) - {"remaining"}:
                        raise ValueError(f"{callback.__name__}: timer handler accepts only remaining")
                    bindings = {"remaining": ref(ports["result"])} if parameters else {}
                    entry = self.compile_body(callback, bindings)
                    if entry >= 0:
                        entries.append(entry)
                routes[when] = self.sequence(entries)
            self.level.logic("Timer", name=name, input=ports["start"], stopInput=ports["stop"],
                             resetInput=ports["reset"], result=ports["result"], a=duration,
                             output=routes.get("tick", -1), alternate=routes.get("finished", -1))

    def timer_duration(self, duration):
        lines, self.start_line = inspect.getsourcelines(duration)
        self.filename = inspect.getsourcefile(duration)
        tree = ast.parse(textwrap.dedent("".join(lines)))
        line = duration.__code__.co_firstlineno
        matches = [node for node in ast.walk(tree) if isinstance(node, ast.Lambda)
                   and self.start_line + node.lineno - 1 == line]
        if len(matches) != 1:
            raise ValueError(f"{self.filename}:{line}: expected one lambda for the timer duration")
        self.locals = set()
        self.collection_types = {}
        return self.pure_expression(matches[0].body, {})

    def python_block(self, function, parameters):
        nodes = [node for statement in function.body for node in ast.walk(statement)]
        self.globals = {name for node in nodes if isinstance(node, ast.Global) for name in node.names}
        for node in nodes:
            if isinstance(node, ast.Global):
                for name in node.names:
                    if name not in self.level.variables and name not in self.scopes:
                        self.error(node, f"unknown map variable {name!r}")
        self.locals = {node.id for node in nodes if isinstance(node, ast.Name) and isinstance(node.ctx, ast.Store)}
        self.locals.difference_update(self.globals)
        if self.before_event and self.locals:
            self.error(function, "before events accept conditions and event control, without local assignments")
        for node in nodes:
            if isinstance(node, ast.AnnAssign) and isinstance(node.target, ast.Name):
                try:
                    annotation = node.annotation
                    if isinstance(annotation, (ast.Name, ast.Constant)):
                        kind = value_type(annotation.id if isinstance(annotation, ast.Name) else annotation.value)
                        self.collection_types[node.target.id] = kind
                except ValueError:
                    pass
        assignments = [(node.targets[0].id, node.value) for node in nodes
                       if isinstance(node, ast.Assign) and len(node.targets) == 1
                       and isinstance(node.targets[0], ast.Name)]
        changed = True
        while changed:
            changed = False
            for name, value in assignments:
                kind = self.expression_kind(value)
                if kind and kind != "value" and name not in self.collection_types:
                    self.collection_types[name] = kind
                    changed = True
                member = self.element_kind(value)
                if member and name not in self.element_types:
                    self.element_types[name] = member
                    changed = True
        result = self.route() if self.locals else None
        if result is not None:
            self.local_storage = ref(result)
        entry = self.block(function.body, -1, parameters, 0)
        if result is not None:
            for name, value in reversed(tuple(parameters.items())):
                if name in self.locals:
                    entry = self.write_local(name, value, entry)
            entry = self.emit("Dictionary", entry, operation="Create", result=result)
        return entry

    def write_local(self, name, value, output):
        return self.emit("Dictionary", output, operation="Set", a=self.local_storage, b=literal(name), c=value)

    def write_variable(self, target, value, output, aliases):
        if isinstance(target, ast.Name) and target.id in self.locals:
            return self.write_local(target.id, value, output)
        owned = self.owned_variable(target, aliases)
        if not owned and isinstance(target, ast.Subscript) and not self.is_state_reference(target):
            kind, collection, index = self.collection_item(target, aliases)
            return self.emit(kind, output, operation="Set", a=collection, b=index, c=value)
        name, scope = owned or self.assignment_variable(target, aliases)
        declared_scope = scope.split()[0]
        kind = (self.level.variables.get(name) if declared_scope == "Map"
                else self.level.scoped_variables.get((declared_scope, name)))
        if value == "null" and kind in NULLABLE_TYPES:
            value = self.compute("Convert", operation=kind, a=value)
        return self.emit("SetVariable", output, a=literal(name), b=value, scope=scope)

    def error(self, node, message):
        line = self.start_line + node.lineno - 1
        raise ScriptError(f"{self.filename}:{line}: {message}")

    def emit(self, kind, output, **fields):
        if self.before_event and kind not in BEFORE_KINDS:
            self.error(self.current_node, f"{kind} is unavailable in before.{snake(self.before_event)}")
        if kind == "EventControl":
            operation = str(fields.get("operation")).strip().upper()
            allowed = {"Damage": "SETAMOUNT", "Respawn": "SETPOSITION"}.get(self.before_event)
            if self.before_event is None or operation not in {"CANCEL", allowed}:
                self.error(self.current_node, "event control is available in its matching before event")
        entry = self.route()
        self.level.logic(kind, input=entry, output=output, **fields)
        return entry

    def compute(self, kind, **fields):
        if self.before_event and kind == "AddonProperty":
            self.error(self.current_node, "addon operations are unavailable in before events")
        result = self.route()
        self.level.logic(kind, result=result, **fields)
        return ref(result)

    def block(self, statements, output, aliases, loops):
        for statement in reversed(statements):
            output = self.statement(statement, output, aliases, loops)
        return output

    def statement(self, node, output, aliases, loops):
        previous, self.prefix = self.prefix, []
        previous_node, self.current_node = self.current_node, node
        try:
            entry = self._statement(node, output, aliases, loops)
            return self.prepend(self.prefix, entry)
        finally:
            self.prefix = previous
            self.current_node = previous_node

    def prepend(self, prefix, entry):
        for kind, fields in reversed(prefix):
            if kind is None:
                entry = self.sequence([fields, entry])
            else:
                if kind == "ModifyVariable" and fields.get("operation") == "CompareExchange":
                    fields = {**fields, "alternate": entry}
                entry = self.emit(kind, entry, **fields)
        return entry

    def sequence(self, entries):
        entries = [entry for entry in entries if entry >= 0]
        if len(entries) < 2:
            return entries[0] if entries else -1
        if len(entries) > 64:
            entries = [self.sequence(entries[offset:offset + 64]) for offset in range(0, len(entries), 64)]
            return self.sequence(entries)
        return self.emit("Sequence", -1, a=",".join(map(str, entries)))

    def capture(self, node, aliases):
        previous, self.prefix = self.prefix, []
        try:
            return self.expression(node, aliases), self.prefix
        finally:
            self.prefix = previous

    def pure_expression(self, node, aliases):
        value, steps = self.capture(node, aliases)
        if steps:
            self.error(node, "this field requires a value that can be read without actions")
        return value

    def expressions(self, nodes, aliases):
        evaluated = [self.capture(node, aliases) for node in nodes]
        values = []
        last_action = max((index for index, (_, steps) in enumerate(evaluated) if steps), default=-1)
        storage = None
        for index, (value, steps) in enumerate(evaluated):
            self.prefix.extend(steps)
            if index < last_action and value.startswith(("@", "$")):
                if storage is None:
                    storage = self.queue_result("Dictionary", operation="Create")
                key = literal(index)
                self.prefix.append(("Dictionary", {"operation": "Set", "a": storage, "b": key, "c": value}))
                value = self.compute("Dictionary", operation="Get", a=storage, b=key)
            values.append(value)
        return values

    def _statement(self, node, output, aliases, loops):
        if isinstance(node, ast.Pass) or (self.globals is not None and isinstance(node, ast.Global)):
            return output
        if isinstance(node, ast.Expr):
            if isinstance(node.value, ast.Constant) and isinstance(node.value.value, str):
                return output
            return self.action(node.value, output, aliases)
        if isinstance(node, ast.Assign) and len(node.targets) == 1:
            return self.write_variable(node.targets[0], self.expression(node.value, aliases), output, aliases)
        if self.globals is not None and isinstance(node, ast.AnnAssign) and isinstance(node.target, ast.Name):
            if node.value is None:
                return output
            return self.write_variable(node.target, self.expression(node.value, aliases), output, aliases)
        if isinstance(node, ast.AugAssign) and type(node.op) in MATH:
            operation = MATH[type(node.op)]
            owned = self.owned_variable(node.target, aliases)
            right = self.expression(node.value, aliases)
            if owned:
                name, scope = owned
                if type(node.op) in VARIABLE_UPDATES:
                    return self.emit("ModifyVariable", output, operation=operation,
                                     a=literal(name), b=right, scope=scope)
                value = self.compute("Math", operation=operation, a=self.read_variable(name, scope), b=right)
                return self.emit("SetVariable", output, a=literal(name), b=value, scope=scope)
            if isinstance(node.target, ast.Subscript) and not self.is_state_reference(node.target):
                kind, collection, index = self.collection_item(node.target, aliases)
                left = self.compute(kind, operation="Get", a=collection, b=index)
                value = self.compute("Math", operation=operation, a=left, b=right)
                return self.emit(kind, output, operation="Set", a=collection, b=index, c=value)
            value = self.compute("Math", operation=operation, a=self.expression(node.target, aliases), b=right)
            return self.write_variable(node.target, value, output, aliases)
        if isinstance(node, ast.If):
            yes = self.block(node.body, output, aliases, loops)
            no = self.block(node.orelse, output, aliases, loops)
            return self.emit("Branch", yes, alternate=no, a=self.expression(node.test, aliases))
        if isinstance(node, ast.While) and not node.orelse:
            start = len(self.prefix)
            condition = self.expression(node.test, aliases)
            steps = self.prefix[start:]
            del self.prefix[start:]
            body = self.block(node.body, -1, aliases, loops + 1)
            if steps:
                stop = self.emit("Break", -1)
                body = self.prepend(steps, self.emit("Branch", body, alternate=stop, a=condition))
                condition = "true"
            return self.emit("Loop", body, alternate=output, operation="While", a=condition)
        if isinstance(node, ast.For) and not node.orelse:
            return self.for_loop(node, output, aliases, loops)
        if isinstance(node, ast.Match):
            return self.match(node, output, aliases, loops)
        if isinstance(node, ast.Return) and self.in_function:
            value = "null" if node.value is None else self.expression(node.value, aliases)
            return self.emit("Return", -1, a=value)
        if isinstance(node, (ast.Break, ast.Continue)) and loops:
            return self.emit(type(node).__name__, -1)
        self.error(node, f"unsupported statement {type(node).__name__} in event handler")

    def match(self, node, output, aliases, loops):
        subject = self.expression(node.subject, aliases)
        records = []
        default = output
        for case in node.cases:
            if case.guard is not None:
                self.error(case.guard, "match guards are not supported")
            entry = self.block(case.body, output, aliases, loops)
            if isinstance(case.pattern, ast.MatchAs) and case.pattern.name is None:
                default = entry
                continue
            patterns = case.pattern.patterns if isinstance(case.pattern, ast.MatchOr) else [case.pattern]
            for pattern in patterns:
                if isinstance(pattern, ast.MatchValue):
                    value = self.compile_literal(pattern.value)
                elif isinstance(pattern, ast.MatchSingleton):
                    value = pattern.value
                else:
                    self.error(pattern, "match accepts literal cases and a default _ case")
                records.append((PROPERTY_TYPES[type(value)], entry, literal(value)))
        if len(records) > 32 or len({value for _, _, value in records}) != len(records):
            self.error(node, "match requires up to 32 distinct cases")
        return self.emit("Switch", default, a=subject, argumentData=arguments(*records))

    def for_loop(self, node, output, aliases, loops):
        call = node.iter
        if not self.is_call(call, "range"):
            return self.for_each(node, output, aliases, loops)
        if not (isinstance(node.target, ast.Name) and 1 <= len(call.args) <= 3 and not call.keywords):
            self.error(node, "expected for name in range(start, stop, step)")
        name = node.target.id
        if self.globals is None and (name in aliases or name in self.level.variables):
            self.error(node.target, "loop index must have a distinct name")
        bounds = self.expressions(call.args, aliases)
        if len(bounds) == 1:
            bounds.insert(0, "0")
        if len(bounds) == 2:
            bounds.append("1")
        index = self.route()
        if self.globals is None:
            body = self.block(node.body, -1, {**aliases, name: ref(index)}, loops + 1)
        else:
            body = self.block(node.body, -1, aliases, loops + 1)
            body = self.write_variable(node.target, ref(index), body, aliases)
        return self.emit("Loop", body, alternate=output, operation="For",
                         a=",".join(bounds), result=index)

    def for_each(self, node, output, aliases, loops):
        iterable = node.iter
        if self.globals is None:
            self.error(node, "collection loops require a Game handler")
        targets = [node.target]
        fields = ["keyResult" if self.expression_kind(iterable) == "Dictionary" else "result"]
        if self.is_call(iterable, "enumerate") and len(iterable.args) == 1 and not iterable.keywords:
            iterable = iterable.args[0]
            fields = ["indexResult", "keyResult" if self.expression_kind(iterable) == "Dictionary" else "result"]
        elif (isinstance(iterable, ast.Call) and isinstance(iterable.func, ast.Attribute)
              and iterable.func.attr == "items" and not iterable.args and not iterable.keywords):
            iterable = iterable.func.value
            fields = ["keyResult", "result"]
        if len(fields) == 2 and isinstance(node.target, (ast.Tuple, ast.List)):
            targets = node.target.elts
        if len(targets) != len(fields) or any(not isinstance(target, ast.Name) for target in targets):
            self.error(node, "use one variable for a collection or two for enumerate(...) and dictionary.items()")
        collection = self.expression(iterable, aliases)
        results = {field: self.route() for field in fields}
        previous = self.collection_types.copy()
        try:
            member = self.element_kind(iterable)
            for field, target in zip(fields, targets):
                if field == "result" and member:
                    self.collection_types[target.id] = member
                elif field == "indexResult":
                    self.collection_types[target.id] = "Integer"
            body = self.block(node.body, -1, aliases, loops + 1)
        finally:
            self.collection_types = previous
        for field, target in reversed(tuple(zip(fields, targets))):
            body = self.write_variable(target, ref(results[field]), body, aliases)
        return self.emit("ForEach", body, alternate=output, a=collection, **results)

    @staticmethod
    def is_state_reference(node):
        return isinstance(node, (ast.Attribute, ast.Subscript)) and isinstance(node.value, ast.Name) and node.value.id == "state"

    def state_name(self, node):
        if not self.is_state_reference(node):
            return None
        if isinstance(node, ast.Attribute):
            label = node.attr
        elif isinstance(node.slice, ast.Constant) and isinstance(node.slice.value, str):
            label = node.slice.value
        else:
            self.error(node, "a map state key must be a string literal")
        if label not in self.level.state_names:
            self.error(node, f"unknown map state {label!r}")
        return self.level.state_names[label]

    def owned_variable(self, node, aliases):
        if not isinstance(node, ast.Subscript) or not isinstance(node.value, ast.Name):
            return None
        name = node.value.id
        if name in aliases or name in self.locals:
            return None
        scopes = self.scopes.get(name, set()) & OWNED_SCOPES
        if not scopes:
            return None
        if len(scopes) != 1:
            self.error(node, f"{name!r} is declared for both players and entities")
        scope, = scopes
        return name, f"{scope} {self.expression(node.slice, aliases)}"

    def named_scope(self, name, node):
        if name in self.level.variables:
            return "Map"
        scopes = self.scopes.get(name, set())
        shared = scopes - OWNED_SCOPES
        if len(shared) == 1:
            return next(iter(shared))
        if shared:
            self.error(node, f"{name!r} is declared in multiple scopes")
        if scopes:
            self.error(node, f"use {name}[owner] to access this variable")
        return None

    def assignment_variable(self, node, aliases):
        if isinstance(node, ast.Name):
            scope = self.named_scope(node.id, node)
            if self.globals is not None and node.id not in self.globals:
                self.error(node, f"unknown assignment target {node.id!r}")
            name = None if node.id in aliases else node.id
        else:
            name = self.state_name(node)
            scope = "Map" if name in self.level.variables else None
        if name is None or scope is None:
            self.error(node, "assignment requires a declared state variable")
        return name, scope

    def read_variable(self, name, scope="Map"):
        key = (scope, name)
        if key not in self.readers:
            self.readers[key] = self.compute("GetVariable", a=literal(name), scope=scope)
        return self.readers[key]

    @staticmethod
    def method_name(node):
        if isinstance(node, ast.Call):
            if isinstance(node.func, ast.Name):
                return node.func.id
            if (isinstance(node.func, ast.Attribute) and isinstance(node.func.value, ast.Name)
                    and node.func.value.id == "game"):
                return node.func.attr
        return None

    def expression_kind(self, node):
        if isinstance(node, ast.List):
            return "Array"
        if isinstance(node, ast.Dict):
            return "Dictionary"
        if isinstance(node, ast.JoinedStr) or (isinstance(node, ast.Constant) and isinstance(node.value, str)):
            return "String"
        if isinstance(node, ast.Name):
            return self.collection_types.get(node.id, self.level.variables.get(node.id))
        if self.is_state_reference(node):
            name = node.attr if isinstance(node, ast.Attribute) else (
                node.slice.value if isinstance(node.slice, ast.Constant) and isinstance(node.slice.value, str) else None
            )
            return self.level.variables.get(self.level.state_names.get(name))
        if isinstance(node, ast.Subscript):
            if isinstance(node.slice, ast.Slice):
                return "Array"
            if isinstance(node.value, ast.Name) and node.value.id not in self.locals:
                kinds = {self.level.scoped_variables[scope, node.value.id]
                         for scope in self.scopes.get(node.value.id, set()) & OWNED_SCOPES}
                if len(kinds) == 1:
                    return next(iter(kinds))
            return self.element_kind(node.value)
        if receiver_call(node):
            spec = authoring_spec(node.func.attr, self.expression_kind(node.func.value), len(node.args),
                                  receiver_proxy(node.func.value))
            return spec.result if spec else None
        if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
                and node.func.attr in PROPERTY_GETTERS and self.method_name(node) is None):
            return GAME_PROPERTY_TYPES[PROPERTY_GETTERS[node.func.attr]]
        node = self.collection_call(node)
        name = self.method_name(node)
        if name == "raycast":
            return "Dictionary"
        if name in {"constant", "convert"}:
            annotation = next((kw.value for kw in node.keywords if kw.arg == "type"),
                              node.args[1] if len(node.args) > 1 else None)
            if isinstance(annotation, (ast.Constant, ast.Name)):
                try:
                    return value_type(annotation.value if isinstance(annotation, ast.Constant) else annotation.id)
                except ValueError:
                    return None
        if name in self.level.functions:
            return self.level.functions[name][2]
        if name in OPERATIONS:
            return OPERATIONS[name].result
        return None

    def element_kind(self, node):
        if isinstance(node, ast.Name):
            return self.element_types.get(node.id)
        if isinstance(node, ast.Subscript) and isinstance(node.slice, ast.Slice):
            return self.element_kind(node.value)
        operation = OPERATIONS.get(self.method_name(node))
        if operation is None:
            return None
        if operation.kind == "QueryPlayers":
            return "PlayerRef"
        if operation.kind == "QueryNpcs":
            return "NpcRef"
        if operation.kind == "QueryEntities":
            if operation.operation.startswith("Props"):
                return "PropRef"
            if operation.operation == "NpcByUID":
                return "NpcRef"
            if operation.operation != "EntitiesInArea":
                return "EntityRef"
        if operation.kind == "QueryFilter":
            source = node.args[0] if node.args else next(
                (keyword.value for keyword in node.keywords if keyword.arg == "collection"), None
            )
            return self.element_kind(source)
        return None

    def collection_call(self, node):
        if not isinstance(node, ast.Call) or not isinstance(node.func, ast.Attribute):
            return node
        receiver = node.func.value
        match = COLLECTION_METHODS.get(self.expression_kind(receiver), {}).get(node.func.attr)
        if match is None:
            return node
        return ast.copy_location(ast.Call(func=ast.Name(id=match, ctx=ast.Load()),
                                          args=[receiver, *node.args], keywords=node.keywords), node)

    def collection_item(self, node, aliases):
        if isinstance(node.slice, ast.Slice):
            self.error(node, "slice assignment is not supported")
        kind = "Dictionary" if self.expression_kind(node.value) == "Dictionary" else "Array"
        return kind, self.expression(node.value, aliases), self.expression(node.slice, aliases)

    def array_slice(self, node, aliases):
        if self.expression_kind(node.value) not in {None, "Array", "value"}:
            self.error(node, "slicing is supported for arrays")
        lower, upper, step = node.slice.lower, node.slice.upper, node.slice.step
        if step is not None and not (isinstance(step, ast.Constant)
                                     and (step.value is None or (type(step.value) is int and step.value == 1))):
            self.error(step, "array slices require an omitted step or a step of 1")
        bounds = [bound for bound in (lower, upper)
                  if bound is not None and not (isinstance(bound, ast.Constant) and bound.value is None)]
        collection, *values = self.expressions([node.value, *bounds], aliases)
        length = self.compute("Array", operation="Length", a=collection)
        normalized = {}
        for bound, value in zip(bounds, values):
            negative = self.compute("Compare", operation="Less", a=value, b="0")
            relative = self.compute("Math", operation="Add", a=value, b=length)
            index = self.compute("Select", a=negative, b=relative, c=value)
            normalized[bound] = self.compute("Math", operation="Clamp", a=index, b="0", c=length)
        start = normalized.get(lower, "0")
        stop = normalized.get(upper, length)
        difference = self.compute("Math", operation="Subtract", a=stop, b=start)
        count = self.compute("Math", operation="Max", a="0", b=difference)
        return self.queue_result("Array", operation="Slice", a=collection, b=start, c=count)

    def formatted_value(self, node, aliases):
        if node.conversion not in {-1, ord("s")}:
            self.error(node, "f-strings support plain fields and !s")
        if node.format_spec is not None and node.format_spec.values:
            self.error(node.format_spec, "f-string format specifiers are not supported")
        return self.compute("Convert", operation="String", a=self.expression(node.value, aliases))

    def queue_result(self, kind, **fields):
        result = self.route()
        self.prefix.append((kind, {"result": result, **fields}))
        return ref(result)

    def collection_literal(self, node, aliases):
        kind = "Array" if isinstance(node, ast.List) else "Dictionary"
        collection = self.queue_result(kind, operation="Create")
        if isinstance(node, ast.List):
            for element in node.elts:
                value = self.expression(element, aliases)
                self.prefix.append((kind, {"operation": "Push", "a": collection, "b": value}))
        else:
            for key, element in zip(node.keys, node.values):
                if key is None:
                    self.error(node, "dictionary expansion is not supported")
                index = self.expression(key, aliases)
                value = self.expression(element, aliases)
                self.prefix.append((kind, {"operation": "Set", "a": collection, "b": index, "c": value}))
        return collection

    def expression(self, node, aliases):
        node = self.collection_call(node)
        if isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id in self.level.functions:
            return self.function_call(node, aliases, result=True)
        if receiver_call(node):
            spec, fields = self.receiver_fields(node, aliases)
            if not spec.result:
                self.error(node, f"{spec.method}() does not return a value")
            return self.queue_result(spec.kind, **fields)
        if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
                and node.func.attr in PROPERTY_GETTERS and self.method_name(node) is None):
            if node.args or node.keywords:
                self.error(node, f"{node.func.attr}() takes no arguments")
            return self.compute("GameProperty", operation=PROPERTY_GETTERS[node.func.attr],
                                a=self.expression(node.func.value, aliases))
        if isinstance(node, ast.Constant):
            try:
                return literal(node.value)
            except ValueError as error:
                self.error(node, str(error))
        if isinstance(node, ast.JoinedStr):
            parts = self.expressions(node.values, aliases)
            value = parts[0] if parts else literal("")
            for part in parts[1:]:
                value = self.compute("String", operation="Concat", a=value, b=part)
            return value
        if isinstance(node, ast.FormattedValue):
            return self.formatted_value(node, aliases)
        if isinstance(node, ast.Name):
            if node.id in self.locals:
                if node.id not in self.local_reads:
                    self.local_reads[node.id] = self.compute("Dictionary", operation="Get",
                                                             a=self.local_storage, b=literal(node.id))
                return self.local_reads[node.id]
            if node.id in aliases:
                return aliases[node.id]
            if node.id in self.level.symbols:
                return self.level.symbols[node.id]
            scope = self.named_scope(node.id, node)
            if scope:
                return self.read_variable(node.id, scope)
            self.error(node, f"unknown map variable {node.id!r}")
        if isinstance(node, (ast.List, ast.Dict)):
            return self.collection_literal(node, aliases)
        owned = self.owned_variable(node, aliases)
        if owned:
            return self.read_variable(*owned)
        state_name = self.state_name(node)
        if state_name is not None:
            if state_name in self.level.variables:
                return self.read_variable(state_name)
            return "$" + state_name
        if isinstance(node, ast.Subscript):
            if isinstance(node.slice, ast.Slice):
                return self.array_slice(node, aliases)
            kind, collection, index = self.collection_item(node, aliases)
            return self.compute(kind, operation="Get", a=collection, b=index)
        if isinstance(node, ast.Attribute) and self.expression_kind(node.value) == "Dictionary":
            return self.compute("Dictionary", operation="Get", a=self.expression(node.value, aliases),
                                b=literal(node.attr))
        if isinstance(node, ast.BinOp) and type(node.op) in MATH:
            left, right = self.expressions((node.left, node.right), aliases)
            return self.compute("Math", operation=MATH[type(node.op)], a=left, b=right)
        if isinstance(node, ast.Compare) and len(node.ops) == 1 and type(node.ops[0]) in COMPARE:
            left, right = self.expressions((node.left, node.comparators[0]), aliases)
            return self.compute("Compare", operation=COMPARE[type(node.ops[0])], a=left, b=right)
        if isinstance(node, ast.UnaryOp):
            if isinstance(node.op, (ast.USub, ast.UAdd)) and isinstance(node.operand, ast.Constant):
                operand = node.operand.value
                if type(operand) in (int, float):
                    try:
                        return literal(-operand if isinstance(node.op, ast.USub) else operand)
                    except ValueError as error:
                        self.error(node, str(error))
            if type(node.op) in UNARY:
                kind, operation = UNARY[type(node.op)]
                return self.compute(kind, operation=operation, a=self.expression(node.operand, aliases))
        if isinstance(node, ast.BoolOp):
            values = [self.capture(value, aliases) for value in node.values]
            result = values[-1]
            outer = self.prefix
            for condition, leading in reversed(values[:-1]):
                try:
                    self.prefix = leading
                    yes, no = (result, ("false", [])) if isinstance(node.op, ast.And) else (("true", []), result)
                    result = self.conditional_value(condition, yes, no), self.prefix
                finally:
                    self.prefix = outer
            result, steps = result
            self.prefix.extend(steps)
            return result
        if isinstance(node, ast.IfExp):
            condition = self.expression(node.test, aliases)
            return self.conditional_value(condition, self.capture(node.body, aliases), self.capture(node.orelse, aliases))
        if self.is_call(node, "is_valid", "len", "array_get", "get_property") and not node.keywords:
            name = node.func.id
            if name in {"is_valid", "len"} and len(node.args) == 1:
                source = self.expression(node.args[0], aliases)
                if name == "is_valid":
                    return self.compute("IsValid", a=source)
                kind = self.expression_kind(node.args[0])
                kind = kind if kind in {"String", "Dictionary"} else "Array"
                return self.compute(kind, operation="Count" if kind == "Dictionary" else "Length", a=source)
            if name == "array_get" and len(node.args) == 2:
                return self.compute("Array", operation="Get", a=self.expression(node.args[0], aliases),
                                    b=self.expression(node.args[1], aliases))
            if name == "get_property" and len(node.args) == 2 and isinstance(node.args[1], ast.Constant):
                if isinstance(node.args[1].value, str):
                    return self.compute("GameProperty", operation=node.args[1].value,
                                        a=self.expression(node.args[0], aliases))
            self.error(node, f"invalid arguments for {name}()")
        text_operations = {"concat": "Concat", "format_text": "Format", "contains_text": "Contains",
                           "starts_with": "StartsWith", "ends_with": "EndsWith"}
        if self.is_call(node, *text_operations) and len(node.args) == 2 and not node.keywords:
            return self.compute("String", operation=text_operations[node.func.id],
                                a=self.expression(node.args[0], aliases), b=self.expression(node.args[1], aliases))
        text_methods = {"upper": "Uppercase", "lower": "Lowercase", "strip": "Trim"}
        if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
                and node.func.attr in text_methods and not node.args and not node.keywords):
            return self.compute("String", operation=text_methods[node.func.attr],
                                a=self.expression(node.func.value, aliases))
        if self.is_call(node, "runtime"):
            return self.string_argument(node)
        if self.is_call(node, *SCALAR_TYPES) and len(node.args) == 1 and not node.keywords:
            kind = PROPERTY_TYPES[SCALAR_TYPES[node.func.id]]
            return self.compute("Convert", operation=kind, a=self.expression(node.args[0], aliases))
        method = self.method_name(node)
        if method == "compare_and_set":
            return self.queue_result("ModifyVariable", **self.mutation_fields(node, method, aliases))
        if method == "timer_remaining":
            return ref(self.timer_port(node, "result"))
        if method == "raycast":
            return self.raycast(node, aliases)
        if method in OPERATIONS and OPERATIONS[method].result:
            spec, fields = self.operation_fields(node, method, aliases)
            if spec.executes:
                return self.queue_result(spec.kind, **fields)
            return self.compute(spec.kind, **fields)
        self.error(node, f"unsupported expression {type(node).__name__} in event handler")

    def conditional_value(self, condition, yes, no):
        if not yes[1] and not no[1]:
            return self.compute("Select", a=condition, b=yes[0], c=no[0])
        result = self.queue_result("Dictionary", operation="Create")
        branches = [self.prepend(steps, self.emit("Dictionary", -1, operation="Set", a=result, b="0", c=value))
                    for value, steps in (yes, no)]
        branch = self.emit("Branch", branches[0], alternate=branches[1], a=condition)
        self.prefix.append((None, branch))
        return self.compute("Dictionary", operation="Get", a=result, b="0")

    def action(self, node, output, aliases):
        node = self.collection_call(node)
        method = self.method_name(node)
        if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
                and isinstance(node.func.value, ast.Call) and isinstance(node.func.value.func, ast.Attribute)
                and self.method_name(node.func.value) == "message"):
            return self.send_message(node, output, aliases)
        if receiver_call(node):
            spec, fields = self.receiver_fields(node, aliases)
            return self.emit(spec.kind, output, **fields)
        if method in self.level.functions and isinstance(node.func, ast.Name):
            return self.function_call(node, aliases, output=output)
        if self.is_call(node, "print"):
            return self.print_message(node, output, aliases)
        if method in MUTATIONS:
            fields = self.mutation_fields(node, method, aliases)
            if method == "compare_and_set":
                fields["alternate"] = output
            return self.emit("ModifyVariable", output, **fields)
        if method in {"start_timer", "stop_timer", "reset_timer"}:
            return self.sequence([self.timer_port(node, method.removesuffix("_timer")), output])
        if method == "sequence":
            if node.keywords:
                self.error(node, "sequence expects functions as positional arguments")
            routes = []
            for callback in node.args:
                route = self.failure_route({"on_error": callback}, aliases)["alternate"]
                routes.append(route)
            return self.sequence([*routes, output])
        if method == "raycast":
            self.raycast(node, aliases)
            return output
        if method == "wait_event":
            parts = self.call_arguments(node, ("event", "timeout"), {"timeout": 1})
            event = self.compile_literal(parts["event"])
            if not isinstance(event, str) or event not in self.level.named_events:
                self.error(parts["event"], f"unknown custom event {event!r}")
            identifier, _ = self.level.named_events[event]
            return self.emit("WaitEvent", output, eventId=identifier, a=self.expression(parts["timeout"], aliases),
                             **self.failure_route(parts, aliases))
        if method in OPERATIONS and OPERATIONS[method].executes:
            spec, fields = self.operation_fields(node, method, aliases)
            return self.emit(spec.kind, output, **fields)
        if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
                and isinstance(node.func.value, ast.Name) and node.func.value.id == "game"
                and node.func.attr in NAMED_ACTIONS):
            return self.named_action(node, output, aliases)
        if method in {"debug", "sleep"} and len(node.args) == 1 and not node.keywords:
            value = self.expression(node.args[0], aliases)
            if method == "debug":
                return self.emit("Debug", output, operation="Value", a=value)
            return self.emit("Sleep", output, a=value)
        if method == "emit_signal" and len(node.args) == 1 and not node.keywords:
            signal = node.args[0]
            if not isinstance(signal, ast.Constant) or type(signal.value) is not int or not 0 <= signal.value <= MAX_ID:
                self.error(signal, "emit_signal expects a nonnegative signal ID")
            return self.emit("EmitSignal", output, alternate=signal.value)
        if method == "emit":
            if (not node.args or node.keywords or not isinstance(node.args[0], ast.Constant)
                    or not isinstance(node.args[0].value, str)):
                self.error(node, "expected emit('event_name', *values)")
            name = node.args[0].value
            if name not in self.level.named_events:
                self.error(node, f"unknown custom event {name!r}")
            event, types = self.level.named_events[name]
            if len(node.args) - 1 != len(types):
                self.error(node, f"event {name!r} expects {len(types)} arguments")
            data = arguments(*((kind, -1, self.expression(value, aliases))
                               for kind, value in zip(types, node.args[1:])))
            return self.emit("EmitEvent", output, eventId=event, argumentData=data)
        if self.is_call(node, "action") and len(node.args) == 1:
            kind = self.string_argument(node, keywords=True)
            fields = {}
            for keyword in node.keywords:
                if keyword.arg in (None, "input", "output", "kind", "result"):
                    self.error(keyword, "action requires explicit fields and manages input and output")
                if keyword.arg in ("a", "b", "c"):
                    fields[keyword.arg] = self.expression(keyword.value, aliases)
                else:
                    try:
                        fields[keyword.arg] = ast.literal_eval(keyword.value)
                    except (ValueError, SyntaxError):
                        self.error(keyword, f"{keyword.arg} must be a Python literal")
            return self.emit(kind, output, **fields)
        self.error(node, f"unknown scripted action {method!r}" if method else "expected a scripted action")

    def send_message(self, node, output, aliases):
        target = node.func.value
        if node.func.attr != "send":
            self.error(node, "game.message(id) supports send(text, display)")
        identifier = proxy_id(target)
        if identifier is None:
            self.error(target, "game.message expects a nonnegative literal ID")
        for keyword in node.keywords:
            if keyword.arg not in {"text", "display"}:
                self.error(keyword, f"unexpected argument {keyword.arg!r}")
        parts = self.call_arguments(node, ("text", "display"), {"display": "Chat"})
        display = self.compile_literal(parts["display"])
        if not isinstance(display, str) or display.strip().lower() not in {"chat", "screen"}:
            self.error(parts["display"], "message display must be 'Chat' or 'Screen'")
        uid = self.message_target(parts["display"], identifier, display.strip().title())
        text = self.expression(parts["text"], aliases)
        return self.message_actions(output, uid, identifier, text)

    def print_message(self, node, output, aliases):
        format_args = {}
        for keyword in node.keywords:
            if keyword.arg not in {"sep", "end"} or keyword.arg in format_args:
                self.error(keyword, "game print() accepts only sep and end keyword arguments")
            if not isinstance(keyword.value, ast.Constant) or keyword.value.value is not None:
                format_args[keyword.arg] = keyword.value
        values = self.expressions([*node.args, *format_args.values()], aliases)
        options = dict(zip(format_args, values[len(node.args):]))
        separator = options.get("sep", literal(" "))
        suffix = options.get("end", literal(""))
        parts = [self.compute("Convert", operation="String", a=value) for value in values[:len(node.args)]]
        text = parts[0] if parts else literal("")
        for part in parts[1:]:
            text = self.compute("String", operation="Concat", a=text, b=separator)
            text = self.compute("String", operation="Concat", a=text, b=part)
        if suffix != literal(""):
            text = self.compute("String", operation="Concat", a=text, b=suffix)
        if self.level._print_uid is None:
            self.level._print_uid = self.level.prop(
                "MP/Message", name="Python print", data={"activationId": -1, "display": "Chat", "message": ""},
            )
        return self.message_actions(output, self.level._print_uid, None, text)

    def message_actions(self, output, uid, identifier, text):
        matches = self.queue_result("QueryEntities", operation="PropsByUID", a=literal(uid))
        prop = self.compute("Array", operation="Get", a=matches, b="0")
        activate = self.emit("PropAction", output, operation="Activate", a=prop,
                             b=literal(identifier if identifier is not None else -1))
        if identifier is None:
            self.level._print_activations.add(activate)
        return self.emit("PropAction", activate, operation="SetMessage", a=prop, b=text)

    def message_target(self, node, identifier, display):
        targets = self.level._message_targets
        if identifier in targets:
            previous_display, uid = targets[identifier]
            if display != previous_display:
                self.error(node, f"Message ID {identifier} is used with both {previous_display} and {display}")
            return uid

        candidates = []
        for part in self.level.parts:
            if not isinstance(part, dict) or part.get("path") != CUSTOM:
                continue
            payload = _object(part.get("team"))
            if payload and payload.get("type") == "MP/Message":
                data = _object(payload.get("data"))
                if data is not None:
                    activation_id = data.get("activationId", 0)
                    if type(activation_id) is int and activation_id == identifier:
                        candidates.append((part, payload, data))
        if len(candidates) > 1:
            self.error(node, f"multiple Message props use activation ID {identifier}")
        if candidates:
            part, payload, data = candidates[0]
            uid = payload.get("uid")
            if not isinstance(uid, str) or not uid:
                uid = payload["uid"] = self.level._allocate_uid()
                self.level._uids.add(uid)
            data["display"] = display
            payload["data"] = _stored(data, payload.get("data"))
            part["team"] = _stored(payload, part["team"])
        else:
            uid = self.level.prop("MP/Message", name=f"Message {identifier}",
                                  data={"activationId": identifier, "display": display, "message": ""})
        targets[identifier] = (display, uid)
        return uid

    def receiver_fields(self, node, aliases):
        target = node.func.value
        target_type = self.expression_kind(target)
        proxy = receiver_proxy(target)
        spec = authoring_spec(node.func.attr, target_type, len(node.args), proxy)
        if spec is None:
            message = (f"{node.func.attr}() is unavailable for {proxy or target_type}" if proxy or target_type
                       else f"declare the receiver type for {node.func.attr}()")
            self.error(target, message)
        required = len(spec.fields) - len(spec.defaults)
        if not required <= len(node.args) <= len(spec.fields):
            self.error(node, f"{spec.method}() expects {required}–{len(spec.fields)} positional arguments")
        callbacks = {}
        options = dict(spec.options)
        attributes = {}
        for keyword in node.keywords:
            if keyword.arg in options:
                field = options[keyword.arg]
                attributes[field] = receiver_option(field, self.compile_literal(keyword.value))
                continue
            if keyword.arg != "on_error" or spec.kind not in ALTERNATE_ACTIONS or keyword.arg in callbacks:
                self.error(keyword, f"unexpected argument {keyword.arg!r}")
            callbacks[keyword.arg] = keyword.value
        defaults = [ast.copy_location(ast.Constant(value), node)
                    for value in spec.defaults[len(node.args) - required:]]
        if proxy:
            identifier = proxy_id(target)
            if identifier is None:
                self.error(target, f"game.{proxy} expects a nonnegative ID")
            fields = dict(zip(spec.fields, self.expressions([*node.args, *defaults], aliases)))
            fields[spec.receiver_field] = identifier
        else:
            values = self.expressions([target, *node.args, *defaults], aliases)
            fields = dict(zip(("a", *spec.fields), values))
        if spec.kind == "EntityAction" and spec.operation in {"Clone", "Destroy"} and target_type in {"NpcRef", "PropRef"}:
            fields["a"] = self.compute("Convert", operation="EntityRef", a=fields["a"])
        fields.update(attributes)
        fields.update(self.failure_route(callbacks, aliases))
        if spec.kind != "TeleportPlayer":
            fields["operation"] = spec.operation
        if spec.modifier:
            fields["b"] = literal(spec.modifier)
        return spec, fields

    def named_action(self, node, output, aliases):
        if node.args:
            self.error(node, "pass named arguments to game methods")
        method = node.func.attr
        kind, operation = NAMED_ACTIONS[method]
        fields = {}
        callbacks = {}
        labels = {label: field for field, label in field_map(kind, method).items()}
        for keyword in node.keywords:
            if keyword.arg in {"on_error", "on_timeout"} and kind in ALTERNATE_ACTIONS:
                callbacks[keyword.arg] = keyword.value
                continue
            field = labels.get(keyword.arg, keyword.arg)
            if field is None or field in INTERNAL | {"operation", "output", "alternate", "kind", "name", "uid", "size", "position"}:
                self.error(keyword, f"invalid argument {keyword.arg!r} for game.{method}()")
            if is_operand(kind, field):
                fields[field] = self.expression(keyword.value, aliases)
            else:
                try:
                    fields[field] = ast.literal_eval(keyword.value)
                except (ValueError, SyntaxError):
                    self.error(keyword, f"{keyword.arg} must be a Python literal")
        if kind == "PlayerAction" and "attribution" not in fields:
            attribution_field = {"Kill": "b", "Damage": "c"}.get(operation)
            if attribution_field in fields:
                fields["attribution"] = fields.pop(attribution_field)
        fields.update(self.failure_route(callbacks, aliases))
        return self.emit(kind, output, operation=operation, **fields)

    def call_arguments(self, node, parameters, defaults=None, names=None):
        if len(node.args) > len(parameters):
            self.error(node, f"expected at most {len(parameters)} positional arguments")
        values = dict(zip(parameters, node.args))
        names = names or {}
        for keyword in node.keywords:
            name = names.get(keyword.arg, keyword.arg)
            if name not in (*parameters, "on_error", "on_timeout") or name in values:
                self.error(keyword, f"unexpected or repeated argument {keyword.arg!r}")
            values[name] = keyword.value
        defaults = defaults or {}
        for name in parameters:
            if name not in values:
                if name not in defaults:
                    self.error(node, f"missing argument {name!r}")
                values[name] = ast.copy_location(ast.Constant(defaults[name]), node)
        return values

    def compile_literal(self, node):
        try:
            return ast.literal_eval(node)
        except (ValueError, SyntaxError):
            self.error(node, "expected a Python literal")

    def failure_route(self, parts, aliases):
        error = parts.get("on_error")
        timeout = parts.get("on_timeout")
        if error is not None and timeout is not None:
            self.error(timeout, "use one failure handler")
        callback = error or timeout
        if callback is None:
            return {}
        if not isinstance(callback, ast.Name) or callback.id not in self.level.functions:
            self.error(callback, "expected a function declared with @game.function")
        identifier, parameters, _ = self.level.functions[callback.id]
        if parameters:
            self.error(callback, "failure handler must take no arguments")
        return {"alternate": self.emit("CallFunction", -1, functionId=identifier)}

    def operation_fields(self, node, method, aliases):
        spec = OPERATIONS[method]
        parameters = spec.fields + tuple(name for name, _ in spec.options)
        legacy = field_map(spec.kind, method)
        names = {legacy[field]: name for field, name in zip("abc", spec.fields)}
        names = {alias: name for alias, name in names.items() if alias not in parameters}
        parts = self.call_arguments(node, parameters, dict(spec.defaults), names)
        prefix_count = len(self.prefix)
        if spec.kind == "Constant":
            fields = {"a": literal(self.compile_literal(parts["value"]))}
        else:
            fields = dict(zip("abc", self.expressions([parts[name] for name in spec.fields], aliases)))
        if spec.kind == "WaitUntil" and len(self.prefix) != prefix_count:
            self.error(node, "wait_until requires a condition and timeout that can be read without actions")
        if spec.operation:
            fields["operation"] = spec.operation
        for name, field in spec.options:
            source = parts[name]
            value = (source.id if name == "type" and isinstance(source, ast.Name)
                     else self.compile_literal(source))
            if name == "type":
                try:
                    value = value_type(value)
                except ValueError as error:
                    self.error(source, str(error))
            if name == "layers":
                value = str(value)
            if name in {"detector", "signal"} and (type(value) is not int or not 0 <= value <= MAX_ID):
                self.error(source, f"{name} must be a nonnegative ID")
            fields[field] = value
        if "on_error" in parts or "on_timeout" in parts:
            if spec.kind not in ALTERNATE_ACTIONS:
                self.error(node, "this expression has no error route")
            fields.update(self.failure_route(parts, aliases))
        return spec, fields

    def mutation_fields(self, node, method, aliases):
        operation, names = MUTATIONS[method]
        parts = self.call_arguments(node, ("variable", *names))
        target = parts["variable"]
        owned = self.owned_variable(target, aliases)
        if owned:
            name, scope = owned
        elif isinstance(target, ast.Name) and target.id not in self.locals and target.id not in aliases:
            name, scope = target.id, self.named_scope(target.id, target)
        else:
            name = self.state_name(target)
            scope = "Map" if name in self.level.variables else None
        if scope is None:
            self.error(target, "expected a declared map, round or owned variable")
        fields = dict(zip("bc", self.expressions([parts[name] for name in names], aliases)))
        return {"operation": operation, "a": literal(name), "scope": scope, **fields}

    def function_call(self, node, aliases, *, output=-1, result=False):
        identifier, parameters, _ = self.level.functions[node.func.id]
        parts = self.call_arguments(node, tuple(name for name, _ in parameters))
        values = self.expressions([parts[name] for name, _ in parameters], aliases)
        encoded = arguments(*((kind, -1, value) for (_, kind), value in zip(parameters, values)))
        fields = {"functionId": identifier, "argumentData": encoded, **self.failure_route(parts, aliases)}
        if result:
            if "alternate" in fields:
                self.error(node, "a function used as a value must complete successfully")
            return self.queue_result("CallFunction", **fields)
        return self.emit("CallFunction", output, **fields)

    def raycast(self, node, aliases):
        parts = self.call_arguments(node, ("origin", "direction", "distance", "layers"), {"layers": ""})
        fields = dict(zip("abc", self.expressions([parts[name] for name in ("origin", "direction", "distance")], aliases)))
        result_ids = [self.route() for _ in range(5)]
        self.prefix.append(("Raycast", {**fields, "operation": str(self.compile_literal(parts["layers"])),
                                       "rayOutputs": ",".join(map(str, result_ids))}))
        result = self.queue_result("Dictionary", operation="Create")
        for name, slot in zip(("hit", "entity", "point", "normal", "distance"), result_ids):
            self.prefix.append(("Dictionary", {"operation": "Set", "a": result, "b": literal(name), "c": ref(slot)}))
        return result

    def timer_port(self, node, port):
        parts = self.call_arguments(node, ("timer",))
        name = self.compile_literal(parts["timer"])
        if not isinstance(name, str) or name not in self.timer_routes:
            self.error(parts["timer"], f"unknown timer {name!r}")
        return self.timer_routes[name][port]

    @staticmethod
    def is_call(node, *names):
        return isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id in names

    def string_argument(self, node, *, keywords=False):
        if (len(node.args) == 1 and isinstance(node.args[0], ast.Constant)
                and isinstance(node.args[0].value, str) and (keywords or not node.keywords)):
            return node.args[0].value
        self.error(node, f"{node.func.id} expects a string literal")

