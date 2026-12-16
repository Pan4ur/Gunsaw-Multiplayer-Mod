import re
from textwrap import indent

from .readable_expressions import VARIABLE_CALLS, variable_operation
from .receiver_actions import receiver_source


class StructuredCode:
    def __init__(self, writer, reserved, protected, active):
        self.writer = writer
        self.reserved = reserved
        self.protected = protected
        self.active = active
        self.folded = set()
        self.bindings = {}
        self.parameters = {}
        self.in_function = False
        self.in_loop = False
        self.exit_route = None
        self.join_route = None

    def _private(self, route):
        children = self.writer.receivers.get(route, ())
        if (len(children) != 1 or route != self.join_route and self.writer.referenced_routes[route] != 1
                or route in self.writer.additional_inputs or len(self.active) >= 32):
            return None
        alias, = children
        if alias in self.protected or alias in self.active or alias in self.reserved:
            return None
        return alias

    def _child(self, alias):
        child = StructuredCode(self.writer, self.reserved, self.protected, self.active | {alias})
        child.bindings = self.bindings.copy()
        child.parameters = self.parameters
        child.in_function = self.in_function
        child.in_loop = self.in_loop
        child.exit_route = self.exit_route
        return child

    def edge(self, route):
        if route is not None and route == self.exit_route:
            return {"exit": route}, ["pass"]
        alias = self._private(route)
        if alias is not None:
            kind, data = self.writer.by_alias[alias]
            if kind == "Sequence" and alias not in self.writer.event_queues:
                steps = self.writer._steps(data)
                if steps:
                    child = self._child(alias)
                    plan, lines = child.sequence(alias, steps)
                    self.folded.update(child.folded | {alias})
                    return plan, lines
        if route is None or route == -1:
            return {}, ["pass"]
        step, lines = self.step(route)
        return {"steps": [step]}, lines

    def sequence(self, alias, routes):
        steps, lines = [], []
        plan = {"sequence": alias, "steps": steps}
        if routes and routes[-1] == self.exit_route:
            plan["exit"] = routes[-1]
            routes = routes[:-1]
        for route in routes:
            step, text = self.step(route)
            steps.append(step)
            lines.extend(text)
        return plan, lines or ["pass"]

    def branch(self, alias, data):
        yes, body = self.edge(data.get("output"))
        no, otherwise = self.edge(data.get("alternate"))
        with self.writer.expressions.bind(self.bindings, self.parameters):
            condition = self.writer._operand(data["a"])
        lines = [f"if {condition}:", *self._body(body)]
        if len(no.get("steps", ())) == 1 and no["steps"][0]["type"] == "if":
            lines += ["el" + otherwise[0], *otherwise[1:]]
        elif otherwise != ["pass"]:
            lines += ["else:", *self._body(otherwise)]
        return {"alias": alias, "yes": yes, "no": no}, lines

    @staticmethod
    def _body(lines):
        return indent("\n".join(lines), "    ").splitlines()

    def step(self, route):
        with self.writer.expressions.bind(self.bindings, self.parameters):
            return self._step(route)

    def _step(self, route):
        shared = self._shared_npc_query(route)
        if shared is not None:
            return shared
        alias = self._private(route)
        if alias is not None:
            kind, data = self.writer.by_alias[alias]
            if kind == "Sequence" and alias not in self.writer.event_queues:
                steps = self.writer._steps(data)
                if steps:
                    child = self._child(alias)
                    plan, lines = child.sequence(alias, steps)
                    self.folded.update(child.folded | {alias})
                    self.bindings.update(child.bindings)
                    return {"type": "sequence", **plan}, lines
            if kind == "Branch" and isinstance(data.get("a"), str):
                child = self._child(alias)
                join = child._branch_join(data)
                if join is not None:
                    child.exit_route = join
                plan, lines = child.branch(alias, data)
                if join is not None and self._exits(plan, join) != self.writer.referenced_routes[join]:
                    join = None
                    child = self._child(alias)
                    plan, lines = child.branch(alias, data)
                self.folded.update(child.folded | {alias})
                branch = {"type": "if", **plan}
                if join is None:
                    return branch, lines
                continuation = self._child(alias)
                continuation.join_route = join
                tail, tail_lines = continuation.edge(join)
                self.folded.update(continuation.folded)
                self.bindings.update(continuation.bindings)
                return {"type": "joined", "route": join, "steps": [branch, *self._block_steps(tail)]}, [
                    *lines, *tail_lines
                ]
            if kind == "Switch" and isinstance(data.get("a"), str):
                child = self._child(alias)
                switch = self.writer._switch_source(child, data)
                if switch is not None:
                    plan, lines = switch
                    self.folded.update(child.folded | {alias})
                    return {"type": "switch", "alias": alias, **plan}, lines
            loop = self._loop_step(alias, kind, data)
            if loop is not None:
                return loop
            output, alternate = data.get("output", -1), data.get("alternate", -1)
            linked = (type(output) is int and output >= 0 and
                      (alternate == -1 or kind == "ModifyVariable" and output == alternate))
            inline = self.writer._inline_call(route, allow_result=True, linked=linked, joined=route == self.join_route)
            if inline:
                binding, source = inline
                self.folded.add(alias)
                if type(data.get("result")) is int and data["result"] in self.writer.read_results:
                    target = self.writer._capture_name(alias)
                    self.bindings[alias] = target
                    action = {"type": "function_capture", "binding": binding}
                    source = f"{target} = {source}"
                else:
                    action = {"type": "call", "binding": binding}
                if linked:
                    return self._linked(alias, action, source, output)
                return action, [source]
            if kind == "Return" and self.in_function and all(data.get(port, -1) == -1 for port in ("output", "alternate")):
                self.folded.add(alias)
                value = self.writer._operand(data.get("a", "null"))
                return {"type": "action", "alias": alias, "method": "return"}, [f"return {value}"]
            if kind in {"Break", "Continue"} and self.in_loop:
                self.folded.add(alias)
                return {"type": "action", "alias": alias, "method": kind.lower()}, [kind.lower()]
            linked = linked and self._action_kind(kind, data) and kind not in {"EmitSignal", "Timer"}
            if linked or self._leaf(kind, data):
                method, source = self.writer._action_source(kind, data, omit={"output", "alternate"} if linked else ())
                self.folded.add(alias)
                if self._captures(kind, data) and data["result"] in self.writer.read_results:
                    target = self.writer._capture_name(alias)
                    self.bindings[alias] = target
                    if method == "dictionary_create" and source == "game.dictionary_create()":
                        source = "{}"
                    source = f"{target} = {source}"
                    action = {"type": "capture", "alias": alias, "method": method}
                else:
                    action = {"type": "action", "alias": alias, "method": method}
                    if method == "dictionary_set" and all(key in data for key in "abc"):
                        collection, key, value = (self.writer._operand(data[key]) for key in "abc")
                        source = f"{receiver_source(collection)}[{key}] = {value}"
                if linked:
                    return self._linked(alias, action, source, output,
                                        ports=("output", "alternate") if output == alternate else ("output",))
                return action, [source]
        return {"type": "route"}, self.writer._invoke(route)

    def _linked(self, alias, action, source, route, *, ports=("output",)):
        child = self._child(alias)
        plan, lines = child.edge(route)
        self.folded.update(child.folded)
        self.bindings.update(child.bindings)
        step = {"type": "linked", "alias": alias, "ports": ports, "steps": [action, *self._block_steps(plan)]}
        if "exit" in plan and "sequence" not in plan:
            step["exit"] = plan["exit"]
            return step, [source]
        return step, [source, *lines]

    @staticmethod
    def _block_steps(plan):
        return [{"type": "sequence", **plan}] if "sequence" in plan else plan.get("steps", ())

    def _branch_join(self, data):
        if data.get("output") == data.get("alternate"):
            return None
        incoming = {}
        found = {}

        def paths(route, origin, trail):
            if type(route) is not int or route < 0 or route == self.exit_route or route in trail or len(trail) >= 32:
                return ()
            incoming.setdefault(route, set()).add(origin)
            if route in found:
                return found[route]
            receivers = self.writer.receivers.get(route, ())
            if len(receivers) != 1:
                return ()
            alias, = receivers
            kind, node = self.writer.by_alias[alias]
            if alias in self.active | self.reserved | self.protected or route in self.writer.additional_inputs:
                return ()
            output, alternate = node.get("output", -1), node.get("alternate", -1)
            if kind == "Branch":
                yes = paths(output, (alias, "output"), trail | {route})
                no = set(paths(alternate, (alias, "alternate"), trail | {route}))
                later = tuple(item for item in yes if item in no)
            elif kind == "Sequence" and (steps := self.writer._steps(node)):
                later = paths(steps[-1], (alias, len(steps) - 1), trail | {route})
            elif ((self._action_kind(kind, node) and kind not in {"EmitSignal", "Timer"} or kind == "CallFunction")
                  and (alternate == -1 or kind == "ModifyVariable" and output == alternate)):
                later = paths(output, (alias, "output"), trail | {route})
            else:
                later = ()
            found[route] = (route, *later)
            return found[route]

        yes = paths(data.get("output"), (None, "output"), set())
        no = set(paths(data.get("alternate"), (None, "alternate"), set()))
        return next((route for route in yes if route in no
                     and len(incoming[route]) == self.writer.referenced_routes[route]), None)

    @classmethod
    def _exits(cls, plan, route):
        if isinstance(plan, dict):
            return (plan.get("exit") == route) + sum(cls._exits(child, route) for child in plan.values())
        if isinstance(plan, list):
            return sum(cls._exits(child, route) for child in plan)
        return 0

    def _shared_npc_query(self, route):
        if self.writer.referenced_routes[route] != 1 or route in self.writer.additional_inputs:
            return None
        receivers = self.writer.receivers.get(route, ())
        if len(receivers) < 2:
            return None
        actions, reads = [], set()
        for alias in receivers:
            kind, data = self.writer.by_alias[alias]
            if kind == "Array" and str(data.get("operation", "")).lower() == "get":
                reads.add(alias)
            elif alias in self.active | self.reserved | self.protected or not self._leaf(kind, data):
                return None
            else:
                actions.append((alias, kind, data))
        if sorted(kind for _, kind, _ in actions) != ["NpcAction", "QueryEntities"]:
            return None
        (npc, _, npc_data), (query, _, query_data) = sorted(actions, key=lambda row: row[1])
        if (str(query_data.get("operation", "")).lower() != "npcbyuid"
                or not isinstance(query_data.get("a"), str)):
            return None
        target = npc_data.get("a")
        match = re.fullmatch(r"@([0-9]{1,10})", target) if isinstance(target, str) else None
        if match is None:
            return None
        item = self.writer.values.get(int(match[1]))
        if (item not in reads or self.writer.by_alias[item][1].get("a") != f'@{query_data["result"]}'
                or not self.writer._receiver_spec("NpcAction", npc_data)):
            return None
        name = self.writer._capture_name(query)
        query_method, query_source = self.writer._action_source("QueryEntities", query_data, omit={"b", "c"})
        self.bindings[query] = name
        npc_method, npc_source = self.writer._action_source("NpcAction", npc_data)
        self.folded.update({query, npc, item})
        return {"type": "shared", "route": route, "steps": [
            {"type": "capture", "alias": query, "method": query_method},
            {"type": "action", "alias": npc, "method": npc_method},
        ]}, [f"{name} = {query_source}", npc_source]

    def _loop_step(self, alias, kind, data):
        operation = str(data.get("operation", "")).lower()
        child = self._child(alias)
        child.in_loop = True
        if kind == "Loop" and (operation == "forever" or operation == "while" and isinstance(data.get("a"), str)):
            condition = "True" if operation == "forever" else self.writer._operand(data["a"])
            header = f"while {condition}:"
        elif (kind == "ForEach" and isinstance(data.get("a"), str)
              and type(data.get("result")) is int and data["result"] >= 0
              and data.get("keyResult", -1) == -1):
            source = self.writer._operand(data["a"])
            name = self.writer.values.get(int(data["a"][1:])) if data["a"].startswith("@") and data["a"][1:].isdigit() else None
            subject = "player" if self.writer.by_alias.get(name, ("", {}))[0] == "QueryPlayers" else "item"
            target = self.writer._loop_target(alias, subject)
            child.bindings[alias] = target
            index = data.get("indexResult", -1)
            if type(index) is int and index >= 0:
                counter = self.writer._loop_target((alias, "index"), "index")
                child.bindings[index] = counter
                header = f"for {counter}, {target} in enumerate({source}):"
            else:
                header = f"for {target} in {source}:"
        else:
            return None
        body, lines = child.edge(data.get("output"))
        self.folded.update(child.folded | {alias})
        action = {"type": "loop", "alias": alias, "body": body}
        source = "\n".join([header, *self._body(lines)])
        if type(data.get("alternate")) is int and data["alternate"] >= 0:
            return self._linked(alias, action, source, data["alternate"], ports=("alternate",))
        return action, [source]

    @staticmethod
    def _captures(kind, data):
        if type(data.get("result")) is not int or data["result"] < 0:
            return False
        if kind in {"Array", "Dictionary"}:
            return str(data.get("operation", "")).lower() in {
                "create", "copy", "slice", "pop", "remove", "removeat", "removevalue", "keys", "values"
            }
        if kind == "ModifyVariable":
            return variable_operation(kind, data) in VARIABLE_CALLS
        return kind in {"EntityAction", "QueryEntities", "QueryPlayers", "QueryNpcs", "QueryInventory",
                        "QueryFilter", "Overlap", "Random", "AddonQuery"}

    @staticmethod
    def _action_kind(kind, data):
        return StructuredCode._captures(kind, data) or kind in {"Debug", "Sleep", "SetVariable", "ModifyVariable",
                    "Dictionary", "EmitEvent", "EmitSignal",
                    "Hud", "Camera", "Sound", "PlayerAction", "SetProperty", "PropAction",
                    "EntityAction", "NpcAction", "TeleportPlayer", "PhysicsAction", "GameAction", "Timer"}

    @staticmethod
    def _leaf(kind, data):
        return (StructuredCode._action_kind(kind, data) and data.get("output", -1) == -1
                and (kind in {"EmitSignal", "Timer"} or data.get("alternate", -1) == -1))

