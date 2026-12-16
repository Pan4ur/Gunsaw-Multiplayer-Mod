import ast
import re
from collections import defaultdict, deque

from .galp import PREFIX, PROPERTY_TYPES, arguments, literal, unpack_arguments
from .galp_script import ScriptCompiler
from .map_project import READABLE_ARGUMENTS, field_map, is_operand
from .readable_expressions import VARIABLE_CALLS, variable_method, variable_operation
from .receiver_actions import BY_METHOD, proxy_id, receiver_call, receiver_option, receiver_proxy, receiver_spec
from .script_operations import RANDOM_INTEGER_METHODS, value_type

ASSIGNMENT_OPERATIONS = {
    ast.Add: "Add", ast.Sub: "Subtract", ast.Mult: "Multiply", ast.Div: "Divide", ast.Mod: "Modulo",
}
CALL_OPERATIONS = {name: (operation, count) for operation, (name, count) in VARIABLE_CALLS.items()}


class StructuredCompiler:
    def __init__(self, project, filename, start, raw):
        self.project = project
        self.filename = filename
        self.start = start
        self.context = {"values": project.values, "variables": project.vars, "raw": raw}
        self.raw = raw
        self.call_bindings = []
        self.used_calls = {}
        self.action_bindings = defaultdict(deque)
        self.used_actions = set()
        self.result_bindings = {}
        self.slice_steps = None
        self.in_function = False

    def compile(self, alias, data, function, plan):
        self._collect_slots(plan)
        kind = plan["kind"]
        if kind in {"query", "receiver_action"}:
            self._linked_action(alias, function, plan)
            return
        if kind == "variable":
            action = self._variable_statement(function.body[0]) if len(function.body) == 1 else None
            if action is None:
                self.error(function, "expected one variable operation")
            self._state_write(action, alias)
            return
        if kind == "function_call":
            if (len(function.body) != 1 or not isinstance(function.body[0], ast.Expr)
                    or not isinstance(function.body[0].value, ast.Call)
                    or not self.project._is_function_call(function.body[0].value, ())):
                self.error(function, "expected one call to a map function")
            self._function_call(function.body[0].value, existing=alias)
            return
        if kind == "function_definition":
            self.in_function = True
            self._function_definition(function, data)
        if kind == "branch":
            if len(function.body) != 1 or not isinstance(function.body[0], ast.If):
                self.error(function, "this block must contain one if statement")
            self._branch(function.body[0], plan["branch"], 0)
            return
        if kind == "sequence":
            self._block(function.body, plan["block"], 0)
            return
        if kind == "loop":
            self._loop(function, data, plan)
        elif kind == "switch":
            if len(function.body) != 1 or not isinstance(function.body[0], ast.Match):
                self.error(function, "expected one match statement")
            self._switch(function.body[0], data, plan, 0)
        else:
            self._port(data, "output", self._block(function.body, plan["block"], 0))
        part, payload, _, _ = self.project._node(alias)
        self.project._store(part, payload, data)

    def _switch(self, node, data, plan, loops):
        default = node.cases[-1]
        if (len(node.cases) != len(plan["cases"]) + 1
                or not isinstance(default.pattern, ast.MatchAs) or default.pattern.name is not None
                or any(case.guard is not None for case in node.cases)):
            self.error(node, "keep the existing case layout and the final wildcard case")
        data["a"] = self._value(node.subject, data.get("a"))
        records = []
        bindings = self.result_bindings.copy()
        for case, slot in zip(node.cases, plan["cases"]):
            patterns = case.pattern.patterns if isinstance(case.pattern, ast.MatchOr) else [case.pattern]
            if len(patterns) != len(slot["values"]):
                self.error(case.pattern, "keep the existing number of alternatives in this case")
            self.result_bindings = bindings.copy()
            output = self._block(case.body, slot["block"], loops)
            for pattern, old in zip(patterns, slot["values"]):
                if isinstance(pattern, ast.MatchValue):
                    expression = pattern.value
                elif isinstance(pattern, ast.MatchSingleton):
                    expression = ast.copy_location(ast.Constant(pattern.value), pattern)
                else:
                    self.error(pattern, "case accepts literal values")
                value = self._compiler().compile_literal(expression)
                if type(value) not in PROPERTY_TYPES:
                    self.error(pattern, "unsupported case value type")
                records.append((PROPERTY_TYPES[type(value)], output, self._value(expression, old)))
        if len({value for _, _, value in records}) != len(records):
            self.error(node, "match requires distinct case values")
        if records != unpack_arguments(data.get("argumentData", "")):
            data["argumentData"] = arguments(*records)
        self.result_bindings = bindings.copy()
        self._port(data, "output", self._block(default.body, plan["default"], loops))
        self.result_bindings = bindings

    def _function_definition(self, function, data):
        args = function.args
        declarations = [*args.posonlyargs, *args.args]
        records = unpack_arguments(data.get("argumentData") or "")
        if len(declarations) != len(records) or args.kwonlyargs or args.vararg or args.kwarg or args.defaults:
            self.error(function, f"expected {len(records)} positional parameters")
        updated = []
        for param, (kind, result, name) in zip(declarations, records):
            annotation = self._annotation(param.annotation)
            if annotation is not None and annotation != value_type(kind):
                kind = annotation
            updated.append((kind, result, name))
            self.result_bindings[param.arg] = self.raw("$" + name)
        if updated != records:
            data["argumentData"] = arguments(*updated)
        returns = self._annotation(function.returns)
        if returns is not None and returns != value_type(data.get("operation") or "Null"):
            data["operation"] = returns

    def _annotation(self, node):
        if node is None:
            return None
        if isinstance(node, ast.Name):
            name = node.id
        elif isinstance(node, ast.Constant):
            name = node.value
        else:
            self.error(node, "expected a Gunsaw type name")
        try:
            return value_type(name)
        except ValueError as error:
            self.error(node, str(error))

    def _return(self, statement, actions):
        alias = self._action_slot("return", actions)
        if alias is None:
            value = "null" if statement.value is None else self._value(statement.value, None)
            return self._compiler().emit("Return", -1, a=value)
        part, payload, data, _ = self.project._node(alias, "return")
        value = "null" if statement.value is None else self._value(statement.value, data.get("a"))
        if "a" in data or value != "null":
            data["a"] = value
        self.project._store(part, payload, data)
        return data.get("input", -1)

    def _linked_action(self, alias, function, plan):
        first, *continuation = function.body
        if (plan["captures"] and isinstance(first, ast.Assign) and len(first.targets) == 1
                and isinstance(first.targets[0], ast.Name)):
            call = first.value
            target = first.targets[0]
        elif not plan["captures"] and isinstance(first, ast.Expr):
            call = first.value
            target = None
        else:
            self.error(first, "the first statement must call an action")
        if plan["kind"] == "receiver_action":
            if not receiver_call(call):
                self.error(call, f"expected a call to {plan['method']}(...)")
            self._receiver_action(call, alias)
        else:
            if not self._game_method(call) or call.func.attr != plan["method"]:
                self.error(call, f"expected a call to game.{plan['method']}(...)")
            self._game_action(call, plan["method"], {}, existing=alias)
        if target is not None:
            self._bind_result(target, alias)
        if "block" in plan:
            part, payload, data, _ = self.project._node(alias)
            self._port(data, "output", self._block(continuation, plan["block"], 0))
            self.project._store(part, payload, data)
        elif continuation:
            self.error(continuation[0], "this chain must contain one action")

    def _collect_slots(self, plan):
        if isinstance(plan, dict):
            if plan.get("type") in {"call", "function_capture"}:
                self.call_bindings.append(plan["binding"])
            if plan.get("type") in {"action", "capture"}:
                self.action_bindings[plan["method"]].append(plan["alias"])
            for child in plan.values():
                self._collect_slots(child)
        elif isinstance(plan, list):
            for child in plan:
                self._collect_slots(child)

    def error(self, node, message):
        raise ValueError(f"{self.filename}:{self.start + node.lineno - 1}: {message}")

    def _value(self, node, old):
        return self.project._value(node, old, self.filename, self.start, self.result_bindings,
                                   slice_steps=self.slice_steps)

    def _compiler(self):
        if self.project._compiler is None:
            self.project._compiler = ScriptCompiler(self.project.map, ())
        compiler = self.project._compiler
        compiler.filename, compiler.start_line = self.filename, self.start
        return compiler

    @staticmethod
    def _port(data, name, route):
        if route != -1 or name in data:
            data[name] = route

    def _flat_steps(self, steps):
        for step in steps:
            if step["type"] in {"sequence", "linked", "shared", "joined"}:
                yield from self._flat_steps(step["steps"])
            else:
                yield step

    def _sequence_steps(self, routes):
        while len(routes) > 64:
            chunks = []
            for offset in range(0, len(routes), 64):
                route = self._compiler().route()
                steps = ",".join(map(str, routes[offset:offset + 64]))
                self.project.map.logic("Sequence", input=route, a=steps)
                chunks.append(route)
            routes = chunks
        return ",".join(map(str, routes))

    def _write_sequence(self, alias, routes):
        part, payload, data, _ = self.project._node(alias, "sequence")
        previous = [int(value) for value in re.split(r"[\s,]+", data.get("a", "").strip()) if value]
        if previous != routes:
            data["a"] = self._sequence_steps(routes)
        self.project._store(part, payload, data)
        return data.get("input", -1)

    def _group_routes(self, steps, routes):
        grouped = []
        for step in steps:
            if step["type"] == "sequence":
                members = self._group_routes(step["steps"], routes)
                if "exit" in step:
                    members.append(step["exit"])
                grouped.append(self._write_sequence(step["sequence"], members))
            elif step["type"] == "shared":
                members = self._group_routes(step["steps"], routes)
                if members != [step["route"]] * len(step["steps"]):
                    raise ValueError("the NPC query and action must keep their shared execution route")
                grouped.append(step["route"])
            elif step["type"] == "linked":
                head, *tail = self._group_routes(step["steps"], routes)
                if "exit" in step:
                    tail.append(step["exit"])
                if self._link_output(step["alias"], head, self._sequence_route(tail), step.get("ports", ("output",))):
                    grouped.append(head)
                else:
                    grouped.extend([head, *tail])
            elif step["type"] == "joined":
                head, *tail = self._group_routes(step["steps"], routes)
                if tail != [step["route"]]:
                    raise ValueError("keep the first action after a shared branch")
                grouped.append(head)
            else:
                grouped.append(next(routes))
        return grouped

    def _link_output(self, alias, head, output, ports):
        part, payload, data, _ = self.project._node(alias)
        matches = head is None or head == data.get("input")
        for port in ports:
            self._port(data, port, output if matches else -1)
        self.project._store(part, payload, data)
        return matches

    def _unlink_steps(self, steps):
        for step in steps:
            if step["type"] == "joined" or step["type"] in {"linked", "sequence"} and "exit" in step:
                raise ValueError("keep the actions that join at the end of this branch")
            if step["type"] == "linked":
                self._link_output(step["alias"], None, -1, step.get("ports", ("output",)))
            if step["type"] in {"linked", "sequence"}:
                self._unlink_steps(step["steps"])

    def _collapse_shared_routes(self, steps, routes):
        for step in steps:
            if step["type"] == "shared":
                positions = [index for index, route in enumerate(routes) if route == step["route"]]
                if positions:
                    count = len(step["steps"])
                    start = positions[0]
                    if positions != list(range(start, start + count)):
                        raise ValueError("keep the NPC query and action together on their shared execution route")
                    del routes[start + 1:start + count]
            elif step["type"] in {"linked", "sequence"}:
                self._collapse_shared_routes(step["steps"], routes)

    @staticmethod
    def _state_target(target):
        if not isinstance(target, (ast.Attribute, ast.Subscript)):
            return False
        owner = target.value
        if isinstance(owner, ast.Name):
            return owner.id == "state"
        return (isinstance(target, ast.Subscript) and isinstance(owner, ast.Call)
                and isinstance(owner.func, ast.Name) and owner.func.id == "state_in")

    def _variable_statement(self, statement):
        if isinstance(statement, ast.Assign) and len(statement.targets) == 1:
            target = statement.targets[0]
            if self._state_target(target):
                value = statement.value
                if (isinstance(value, ast.Call) and isinstance(value.func, ast.Name)
                        and value.func.id in {"min", "max"} and len(value.args) == 2 and not value.keywords
                        and ast.unparse(value.args[0]) == ast.unparse(target)):
                    return value.func.id.title(), target, [value.args[1]]
                return "Set", target, [value]
        if isinstance(statement, ast.AugAssign) and self._state_target(statement.target):
            operation = ASSIGNMENT_OPERATIONS.get(type(statement.op))
            if operation is None:
                self.error(statement, "unsupported assignment operator")
            return operation, statement.target, [statement.value]
        if isinstance(statement, ast.Expr) and isinstance(statement.value, ast.Call):
            call = statement.value
            if isinstance(call.func, ast.Name) and call.func.id in CALL_OPERATIONS and (call.args or call.keywords):
                operation, count = CALL_OPERATIONS[call.func.id]
                if len(call.args) != count + 1 or call.keywords or not self._state_target(call.args[0]):
                    self.error(call, f"{call.func.id} expects a variable and {count} values")
                return operation, call.args[0], call.args[1:]
        return None

    def _state_write(self, action, alias):
        operation, target, operands = action
        scoped = isinstance(target.value, ast.Call)
        if scoped:
            scope_args = target.value.args
            if (len(scope_args) != 1 or target.value.keywords or not isinstance(scope_args[0], ast.Constant)
                    or not isinstance(scope_args[0].value, str)):
                self.error(target, "state_in expects a scope name as a string")
            scope, variable = scope_args[0].value, target.slice
        else:
            scope = "Map"
            name = target.attr if isinstance(target, ast.Attribute) else (
                target.slice.value if isinstance(target.slice, ast.Constant) else None
            )
            if not isinstance(name, str) or name not in self.project.state_names:
                self.error(target, f"unknown map variable {name!r}")
            variable = ast.Constant(self.project.state_names[name])
        if alias is None:
            data = {"input": self._compiler().route(), "scope": scope}
            kind = "SetVariable" if operation == "Set" else "ModifyVariable"
        else:
            part, payload, data, kind = self.project._node(alias)
            original_scope = data.get("scope")
            if (scoped and (original_scope if original_scope is not None else "Map") != scope
                    or not scoped and str(original_scope or "").strip().lower() not in {"", "map"}):
                data["scope"] = scope
            if kind == "SetVariable" and operation != "Set":
                kind = "ModifyVariable"
                payload["type"] = PREFIX + kind
        if kind == "ModifyVariable" and variable_operation(kind, data) != operation:
            data["operation"] = operation
        for field, node in zip("abc", (variable, *operands)):
            value = self._value(node, data.get(field))
            if field in data or value != "":
                data[field] = value
        if alias is None:
            self.project.map.logic(kind, **data)
        else:
            self.project._store(part, payload, data)
        return data.get("input", -1)

    def _block(self, statements, plan, loops):
        branches, switches, loop_plans, actions = deque(), deque(), deque(), defaultdict(deque)
        steps = plan.get("steps", ())
        slots = list(self._flat_steps(steps))
        for step in slots:
            if step["type"] == "if":
                branches.append(step)
            elif step["type"] == "switch":
                switches.append(step)
            elif step["type"] == "loop":
                loop_plans.append(step)
            elif step["type"] in {"action", "capture"}:
                actions[step["method"]].append(step["alias"])
        routes = []
        for statement in statements:
            if isinstance(statement, ast.Pass):
                continue
            previous, self.slice_steps = self.slice_steps, []
            try:
                route = self._step(statement, branches, switches, loop_plans, actions, loops)
                if self.slice_steps:
                    route = self._compiler().prepend(self.slice_steps, route)
            finally:
                self.slice_steps = previous
            if route != -1:
                routes.append(route)

        if len(routes) == len(slots):
            routes = self._group_routes(steps, iter(routes))
        else:
            self._unlink_steps(steps)
            self._collapse_shared_routes(steps, routes)
        if "exit" in plan:
            routes.append(plan["exit"])
        if "sequence" in plan:
            return self._write_sequence(plan["sequence"], routes)
        return self._sequence_route(routes)

    def _sequence_route(self, routes):
        if len(routes) < 2:
            return routes[0] if routes else -1
        route = self._compiler().route()
        self.project.map.logic("Sequence", input=route, a=self._sequence_steps(routes))
        return route

    def _step(self, statement, branches, switches, loop_plans, actions, loops):
        if isinstance(statement, ast.If):
            return self._branch(statement, branches.popleft() if branches else {}, loops)
        if isinstance(statement, ast.Match) and switches:
            plan = switches.popleft()
            part, payload, data, _ = self.project._node(plan["alias"], "switch")
            self._switch(statement, data, plan, loops)
            self.project._store(part, payload, data)
            return data.get("input", -1)
        if isinstance(statement, (ast.For, ast.While)) and loop_plans:
            return self._nested_loop(statement, loop_plans.popleft(), loops)
        if isinstance(statement, ast.Return) and self.in_function:
            return self._return(statement, actions)
        if isinstance(statement, (ast.Break, ast.Continue)):
            method = type(statement).__name__.lower()
            alias = self._action_slot(method, actions)
            if alias is not None:
                return self.project._node(alias)[2].get("input", -1)
        if (action := self._variable_statement(statement)) is not None:
            return self._state_write(action, self._action_slot(variable_method(action[0]), actions))
        if (isinstance(statement, ast.Assign) and len(statement.targets) == 1
                and isinstance(statement.targets[0], ast.Name)):
            value = statement.value
            if isinstance(value, ast.Dict) and not value.keys:
                alias = self._action_slot("dictionary_create", actions)
                if alias is not None:
                    self._bind_result(statement.targets[0], alias)
                    return self.project._node(alias)[2].get("input", -1)
            if isinstance(value, ast.Call) and isinstance(value.func, ast.Name) and value.func.id in CALL_OPERATIONS:
                action = self._variable_statement(ast.Expr(value=value))
                alias = self._action_slot(variable_method(action[0]), actions)
                if alias is not None:
                    route = self._state_write(action, alias)
                    self._bind_result(statement.targets[0], alias)
                    return route
            if self._game_method(value) or receiver_call(value):
                return self._capture(statement, actions)
            if (isinstance(value, ast.Call) and isinstance(value.func, ast.Name)
                    and value.func.id in self.project.function_ids):
                return self._capture_function(statement)
        if isinstance(statement, ast.Expr) and isinstance(statement.value, ast.Call):
            return self._action(statement.value, actions)
        if (isinstance(statement, ast.Assign) and len(statement.targets) == 1
                and isinstance(statement.targets[0], ast.Subscript)):
            alias = self._action_slot("dictionary_set", actions)
            if alias is not None:
                part, payload, data, _ = self.project._node(alias, "dictionary")
                target = statement.targets[0]
                for field, node in zip("abc", (target.value, target.slice, statement.value)):
                    data[field] = self._value(node, data.get(field))
                self.project._store(part, payload, data)
                return data.get("input", -1)
        return self._compiler().statement(statement, -1, {}, loops)

    def _nested_loop(self, statement, plan, loops):
        alias = plan["alias"]
        part, payload, data, kind = self.project._node(alias)
        inherited = self.result_bindings.copy()
        if kind == "ForEach" and isinstance(statement, ast.For):
            source, target = statement.iter, statement.target
            if (isinstance(target, ast.Tuple) and len(target.elts) == 2
                    and all(isinstance(item, ast.Name) for item in target.elts)
                    and isinstance(source, ast.Call) and isinstance(source.func, ast.Name)
                    and source.func.id == "enumerate" and len(source.args) == 1 and not source.keywords
                    and type(data.get("indexResult")) is int and data["indexResult"] >= 0):
                index, target = target.elts
                source, = source.args
                self._bind_value(index, data["indexResult"])
            if not isinstance(target, ast.Name):
                self.error(statement.target, "expected a loop variable or an enumerate pair")
            data["a"] = self._value(source, data.get("a"))
            self._bind_value(target, data["result"])
        elif kind == "Loop" and isinstance(statement, ast.While):
            if str(data.get("operation", "")).lower() == "while":
                data["a"] = self._value(statement.test, data.get("a"))
            elif not (isinstance(statement.test, ast.Constant) and statement.test.value is True):
                data["operation"] = "While"
                data["a"] = self._value(statement.test, data.get("a"))
        else:
            self.error(statement, "expected the existing foreach or while loop")
        if statement.orelse:
            self.error(statement, "loop else is unavailable")
        self._port(data, "output", self._block(statement.body, plan["body"], loops + 1))
        self.result_bindings = inherited
        self.project._store(part, payload, data)
        return data.get("input", -1)

    def _branch(self, node, plan, loops):
        alias = plan.get("alias")
        route = -1
        data = {}
        if alias is not None:
            part, payload, data, _ = self.project._node(alias, "branch")
            route = data.get("input", -1)
        data["a"] = self._value(node.test, data.get("a"))
        inherited = self.result_bindings.copy()
        self._port(data, "output", self._block(node.body, plan.get("yes", {}), loops))
        self.result_bindings = inherited.copy()
        self._port(data, "alternate", self._block(node.orelse, plan.get("no", {}), loops))
        self.result_bindings = inherited
        if alias is None:
            route = self._compiler().route()
            self.project.map.logic("Branch", input=route, **data)
        else:
            self.project._store(part, payload, data)
        return route

    def _loop(self, function, data, plan):
        mode = data["operation"].lower()
        head = function.body[0]
        if mode == "while" and isinstance(head, ast.While) and not head.orelse:
            data["a"] = self._value(head.test, data.get("a"))
        elif mode == "for" and isinstance(head, ast.For) and not head.orelse:
            call = head.iter
            if not (isinstance(call, ast.Call) and isinstance(call.func, ast.Name)
                    and call.func.id == "range" and len(call.args) == 3 and not call.keywords):
                self.error(head, "expected range(start, stop, step)")
            before = data["a"].split(",")
            data["a"] = ",".join(self._value(node, value)
                                 for node, value in zip(call.args, before))
        else:
            self.error(head, f"expected a {mode} statement without else")
        inherited = self.result_bindings.copy()
        self._port(data, "output", self._block(head.body, plan["body"], 1))
        self.result_bindings = inherited
        self._port(data, "alternate", self._block(function.body[1:], plan["after"], 0))

    def _action_slot(self, method, actions):
        for slots in (actions[method], self.action_bindings[method]):
            while slots:
                alias = slots.popleft()
                if alias not in self.used_actions:
                    self.used_actions.add(alias)
                    return alias
        return None

    def _function_call(self, call, *, existing=None):
        try:
            return self.project._function_call(
                self.call_bindings, self.used_calls, call, self.filename, self.start,
                existing=existing, values=self.result_bindings
            )
        except (ValueError, SyntaxError) as problem:
            self.error(call, str(problem))

    @staticmethod
    def _game_method(call):
        return (isinstance(call, ast.Call) and isinstance(call.func, ast.Attribute)
                and isinstance(call.func.value, ast.Name) and call.func.value.id == "game"
                and (not call.args or call.func.attr in RANDOM_INTEGER_METHODS))

    def _capture(self, statement, actions):
        call = statement.value
        method = call.func.attr
        on_receiver = receiver_call(call)
        if method in RANDOM_INTEGER_METHODS:
            method = "random_integer"
        alias = self._action_slot(f"receiver:{method}" if on_receiver else method, actions)
        if alias is None:
            if not on_receiver and method == "random_integer":
                result = self._compiler().route()
                route = self._game_action(call, method, actions, result=result)
                self._bind_value(statement.targets[0], result)
                return route
            self.error(statement, "this chain has no matching action with a result")
        route = (self._receiver_action(call, alias) if on_receiver
                 else self._game_action(call, method, actions, existing=alias))
        self._bind_result(statement.targets[0], alias)
        return route

    def _capture_function(self, statement):
        call = statement.value
        function = call.func.id
        matches = [alias for name, alias, _ in self.call_bindings if name == function]
        index = self.used_calls.get(function, 0)
        if index >= len(matches):
            self.error(statement, "this chain has no matching function call with a result")
        route = self._function_call(call)
        self._bind_result(statement.targets[0], matches[index])
        return route

    def _bind_result(self, target, alias):
        result = self.project._node(alias)[2].get("result", -1)
        if type(result) is not int or result < 0:
            self.error(target, "this action has no value output")
        self._bind_value(target, result)

    def _bind_value(self, target, result):
        if target.id in {"game", "state", "results", "values", "variables", "raw", "result_of"}:
            self.error(target, "this name is reserved by the scripting API")
        self.result_bindings[target.id] = self.raw(f"@{result}")

    def _receiver_action(self, call, alias):
        part, payload, data, kind = self.project._node(alias)
        old = receiver_spec(kind, data)
        spec = old
        proxy = receiver_proxy(call.func.value)
        if spec is None or spec.method != call.func.attr:
            choices = [candidate for candidate in BY_METHOD[call.func.attr]
                       if candidate.kind == kind and candidate.proxy == proxy]
            if len(choices) != 1:
                self.error(call, f"{call.func.attr}() does not match the {kind} action")
            spec = choices[0]
        required = len(spec.fields) - len(spec.defaults)
        if not required <= len(call.args) <= len(spec.fields):
            self.error(call, f"{spec.method}() expects {required} to {len(spec.fields)} positional arguments")
        if spec != old and kind != "TeleportPlayer":
            data["operation"] = spec.operation
        if spec.modifier and spec != old:
            data["b"] = literal(spec.modifier)
        if spec.proxy != proxy:
            self.error(call.func.value, f"expected the original receiver of the {kind} action")
        if proxy:
            target = call.func.value
            identifier = proxy_id(target)
            if identifier is None:
                self.error(target, f"game.{proxy} expects a nonnegative ID")
            data[spec.receiver_field] = identifier
        else:
            data["a"] = self._value(call.func.value, data.get("a"))
        defaults = dict(zip(spec.fields[required:], spec.defaults))
        for field, argument in zip(spec.fields, call.args):
            if (field not in data and field in defaults and isinstance(argument, ast.Constant)
                    and type(argument.value) is type(defaults[field]) and argument.value == defaults[field]):
                continue
            data[field] = self._value(argument, data.get(field))
        for field, default in zip(spec.fields[required:], spec.defaults):
            if field not in spec.fields[:len(call.args)] and field in data:
                data[field] = literal(default)
        options = dict(spec.options)
        for keyword in call.keywords:
            if keyword.arg not in options:
                self.error(keyword, f"unexpected argument {keyword.arg!r} for {spec.method}()")
            field = options[keyword.arg]
            value = ast.literal_eval(keyword.value)
            if field not in data or type(value) is not type(data[field]) or value != data[field]:
                data[field] = receiver_option(field, value)
        self.project._store(part, payload, data)
        return data.get("input", -1)

    def _random_integer_keywords(self, call, data):
        operands = ("arg1", "arg2", "arg3")
        labels = dict(zip(("minimum", "maximum", "seed"), operands)) | dict(zip("abc", operands))
        if len(call.args) > len(operands):
            self.error(call, "random_integer() expects at most three positional arguments")
        fields = dict(zip(operands, call.args))
        for keyword in call.keywords:
            label = labels.get(keyword.arg, keyword.arg)
            if label in fields:
                self.error(keyword, f"random_integer() received repeated argument {keyword.arg!r}")
            fields[label] = keyword.value
        if any(label not in fields for label in ("arg1", "arg2")):
            self.error(call, "random_integer() requires minimum and maximum")
        if "arg3" not in fields and data.get("c") not in (None, "", "null"):
            fields["arg3"] = ast.copy_location(ast.Constant(None), call)
        return (ast.copy_location(ast.keyword(arg=label, value=value), value)
                for label, value in fields.items())

    def _game_action(self, call, method, actions, *, existing=None, result=None):
        random_integer = method in RANDOM_INTEGER_METHODS
        if random_integer:
            method = "random_integer"
        alias = existing or self._action_slot(method, actions)
        if alias is None:
            spec = ("Random", "Integer") if random_integer else self.project.operation_methods.get(method)
            if spec is None:
                return None
            kind, operation = spec
            data = {"operation": operation}
            if result is not None:
                data["result"] = result
        else:
            _, _, data, kind = self.project._node(alias)
        labels = {label: field for field, label in field_map(kind, method).items()}
        readable = {label: field for field, label in READABLE_ARGUMENTS.get(method, {}).items()}
        labels.update(readable)
        values = {}
        keywords = self._random_integer_keywords(call, data) if random_integer else call.keywords
        for keyword in keywords:
            if keyword.arg is None:
                self.error(keyword, "pass keyword arguments explicitly")
            field = labels.get(keyword.arg, keyword.arg)
            label = readable.get(keyword.arg, keyword.arg)
            if is_operand(kind, field):
                value = self._value(keyword.value, data.get(field))
                values[label] = self.raw(value)
            else:
                values[label] = eval(compile(ast.Expression(keyword.value), self.filename, "eval"), self.context)
        if alias is not None:
            self.project._edit(alias, method, values)
            return data.get("input", -1)
        data = self.project._apply_fields(kind, method, data, values)
        data["input"] = self._compiler().route()
        self.project.map.logic(kind, **data)
        return data["input"]

    def _action(self, call, actions):
        function = call.func
        if isinstance(function, ast.Name):
            if self.project._is_function_call(call, self.call_bindings):
                return self._function_call(call)
            alias = self._action_slot(function.id, actions) if function.id in {"debug", "sleep", "emit_signal"} else None
            if alias is not None:
                if len(call.args) != 1 or call.keywords:
                    self.error(call, f"{function.id} expects one argument")
                _, _, data, _ = self.project._node(alias, function.id)
                if function.id == "emit_signal":
                    value = ast.literal_eval(call.args[0])
                    field = "signal"
                else:
                    value = self.raw(self._value(call.args[0], data.get("a")))
                    field = "message" if function.id == "debug" else "seconds"
                self.project._edit(alias, function.id, {field: value})
                return data.get("input", -1)
            if function.id in self.project.routes and not call.args and not call.keywords:
                return self.project.routes[function.id]
        if self._game_method(call):
            route = self._game_action(call, function.attr, actions)
            if route is not None:
                return route
        if receiver_call(call):
            alias = self._action_slot(f"receiver:{function.attr}", actions)
            if alias is not None:
                return self._receiver_action(call, alias)
        aliases = {name: reference.value for name, reference in self.result_bindings.items()}
        return self._compiler().statement(ast.copy_location(ast.Expr(call), call), -1, aliases, 0)

