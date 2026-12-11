import re
from textwrap import indent


class StructuredCode:
    def __init__(self, writer, reserved, protected, active, visible):
        self.writer = writer
        self.reserved = reserved
        self.protected = protected
        self.active = active
        self.visible = visible
        self.folded = set()
        self.bindings = {}
        self.parameters = {}
        self.in_function = False

    def _private(self, route):
        children = self.writer.receivers.get(route, ())
        if (len(children) != 1 or self.writer.referenced_routes[route] != 1
                or route in self.writer.additional_inputs or len(self.active) >= 32):
            return None
        alias, = children
        if alias in self.protected or alias in self.active or alias in self.reserved:
            return None
        return alias

    def _child(self, alias):
        child = StructuredCode(self.writer, self.reserved, self.protected, self.active | {alias}, self.visible)
        child.bindings = self.bindings.copy()
        child.parameters = self.parameters
        child.in_function = self.in_function
        return child

    def edge(self, route):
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
        for route in routes:
            step, text = self.step(route)
            steps.append(step)
            lines.extend(text)
        return {"sequence": alias, "steps": steps}, lines or ["pass"]

    def branch(self, alias, data):
        yes, body = self.edge(data.get("output"))
        no, otherwise = self.edge(data.get("alternate"))
        with self.writer.expressions.bind(self.bindings, self.parameters):
            condition = self.writer._operand(data["a"])
        lines = [f"if {condition}:", *self._body(body)]
        if otherwise != ["pass"]:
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
                plan, lines = child.branch(alias, data)
                self.folded.update(child.folded | {alias})
                return {"type": "if", **plan}, lines
            loop = self._loop_step(alias, kind, data)
            if loop is not None:
                return loop
            inline = self.writer._inline_call(route, allow_result=True)
            if inline:
                binding, source = inline
                self.folded.add(alias)
                if type(data.get("result")) is int and data["result"] in self.writer.read_results:
                    target = self.writer._capture_name(alias)
                    self.bindings[alias] = target
                    return {"type": "function_capture", "binding": binding}, [f"{target} = {source}"]
                return {"type": "call", "binding": binding}, [source]
            if kind == "Return" and self.in_function and all(data.get(port, -1) == -1 for port in ("output", "alternate")):
                self.folded.add(alias)
                value = self.writer._operand(data.get("a", "null"))
                return {"type": "action", "alias": alias, "method": "return"}, [f"return {value}"]
            linked = (alias in self.visible
                      and kind in {"Sleep", "QueryPlayers", "QueryNpcs", "QueryEntities", "EntityAction", "Random"}
                      and type(data.get("output")) is int and data["output"] >= 0
                      and data.get("alternate", -1) == -1 and self._private(data["output"]) in self.visible)
            if linked or self._leaf(kind, data):
                method, source = self.writer._action_source(kind, data, omit={"output"} if linked else ())
                if alias not in self.visible and "\n" in source:
                    return {"type": "route"}, self.writer._invoke(route)
                self.folded.add(alias)
                if self._captures(kind, data) and data["result"] in self.writer.read_results:
                    target = self.writer._capture_name(alias)
                    self.bindings[alias] = target
                    source = f"{target} = {source}"
                    action = {"type": "capture", "alias": alias, "method": method}
                else:
                    action = {"type": "action", "alias": alias, "method": method}
                if linked:
                    child = self._child(alias)
                    plan, lines = child.edge(data["output"])
                    self.folded.update(child.folded)
                    self.bindings.update(child.bindings)
                    steps = [{"type": "sequence", **plan}] if "sequence" in plan else plan.get("steps", ())
                    return {"type": "linked", "alias": alias, "steps": [action, *steps]}, [source, *lines]
                return action, [source]
        return {"type": "route"}, self.writer._invoke(route)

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
            elif (alias not in self.visible or alias in self.active | self.reserved | self.protected
                  or not self._leaf(kind, data)):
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
        if data.get("alternate", -1) != -1:
            return None
        operation = str(data.get("operation", "")).lower()
        child = self._child(alias)
        if kind == "Loop" and operation == "forever":
            header = "while True:"
        elif (kind == "ForEach" and isinstance(data.get("a"), str)
              and type(data.get("result")) is int and data["result"] >= 0
              and all(data.get(field, -1) == -1 for field in ("indexResult", "keyResult"))):
            source = self.writer._operand(data["a"])
            name = self.writer.values.get(int(data["a"][1:])) if data["a"].startswith("@") and data["a"][1:].isdigit() else None
            subject = "player" if self.writer.by_alias.get(name, ("", {}))[0] == "QueryPlayers" else "item"
            target = self.writer._loop_target(alias, subject)
            header = f"for {target} in {source}:"
            child.bindings[alias] = target
        else:
            return None
        body, lines = child.edge(data.get("output"))
        self.folded.update(child.folded | {alias})
        return {"type": "loop", "alias": alias, "body": body}, [header, *self._body(lines)]

    @staticmethod
    def _captures(kind, data):
        if type(data.get("result")) is not int or data["result"] < 0:
            return False
        if kind in {"Array", "Dictionary"}:
            return str(data.get("operation", "")).lower() in {
                "create", "copy", "slice", "pop", "remove", "removeat", "removevalue", "keys", "values"
            }
        return kind in {"EntityAction", "QueryEntities", "QueryPlayers", "QueryNpcs", "QueryInventory",
                        "QueryFilter", "Overlap", "Random", "AddonQuery"}

    @staticmethod
    def _leaf(kind, data):
        if kind == "ModifyVariable" and data.get("result", -1) != -1:
            return False
        if StructuredCode._captures(kind, data) or kind in {"Debug", "Sleep", "SetVariable", "ModifyVariable", "EmitEvent", "EmitSignal",
                    "Hud", "Camera", "Sound", "PlayerAction", "SetProperty", "PropAction",
                    "EntityAction", "NpcAction", "TeleportPlayer", "PhysicsAction", "GameAction"}:
            return data.get("output", -1) == -1 and (
                kind == "EmitSignal" or data.get("alternate", -1) == -1
            )
        return False

