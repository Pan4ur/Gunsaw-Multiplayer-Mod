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
            if self._leaf(kind, data):
                method, source = self.writer._action_source(kind, data)
                if alias not in self.visible and "\n" in source:
                    return {"type": "route"}, self.writer._invoke(route)
                self.folded.add(alias)
                if self._captures(kind, data) and data["result"] in self.writer.read_results:
                    target = self.writer._capture_name(alias)
                    self.bindings[alias] = target
                    return {"type": "capture", "alias": alias, "method": method}, [f"{target} = {source}"]
                return {"type": "action", "alias": alias, "method": method}, [source]
        return {"type": "route"}, self.writer._invoke(route)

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

