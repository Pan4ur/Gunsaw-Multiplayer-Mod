import base64
import binascii
import json
import math
import re
import uuid
import zlib
from copy import deepcopy
from pathlib import Path
from tempfile import NamedTemporaryFile

PREFIX = "MP/AdvancedLogic/"
CUSTOM = "MP/CustomProp"
MAX_ID = 2**31 - 1
ROUTE_FIELDS = {
    "input", "output", "alternate", "result", "indexResult", "keyResult",
    "occupiedResult", "stopInput", "resetInput",
}
PROPERTY_TYPES = {
    type(None): "Null",
    bool: "Boolean",
    int: "Integer",
    float: "Float",
    str: "String",
}
SCALAR_TYPES = {kind.__name__: kind for kind in (bool, int, float, str)}
VARIABLE_SCOPES = {scope.lower(): scope for scope in ("Map", "Round", "Player", "Entity", "Event", "Local")}
OWNED_SCOPES = {"Player", "Entity"}


def variable_scope(scope):
    normalized = VARIABLE_SCOPES.get(scope.strip().lower()) if isinstance(scope, str) else None
    if normalized is None:
        raise ValueError(f"unknown variable scope {scope!r}")
    return normalized


def compact(value, *, sort_keys=False):
    return json.dumps(value, ensure_ascii=False, allow_nan=False,
                      separators=(",", ":"), sort_keys=sort_keys)


def _unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"duplicate JSON key {key!r}")
        result[key] = value
    return result


def _invalid_constant(value):
    raise ValueError(f"invalid JSON number {value}")


def parse_json(source):
    return json.loads(source, object_pairs_hook=_unique_pairs, parse_constant=_invalid_constant)


def _level(value):
    if not isinstance(value, dict) or not isinstance(value.get("parts"), list):
        raise ValueError("the map must be a JSON object with a parts list")
    return value


def decode_map(source):
    source = source.lstrip("\ufeff \r\n\t")
    if source.startswith("{"):
        return _level(parse_json(source))
    try:
        compressed = base64.b64decode("".join(source.split()), validate=True)
        inflater = zlib.decompressobj(-zlib.MAX_WBITS)
        payload = inflater.decompress(compressed)
        if not inflater.eof or inflater.unused_data:
            raise ValueError("incomplete DEFLATE stream or trailing data")
        return _level(parse_json(payload.decode("utf-8-sig")))
    except (binascii.Error, zlib.error, ValueError) as error:
        raise ValueError(f"invalid Gunsaw map code: {error}") from error


def encode_map(level, *, json_output=False):
    payload = compact(_level(level))
    if json_output:
        return payload + "\n"
    compressor = zlib.compressobj(9, wbits=-zlib.MAX_WBITS)
    data = compressor.compress(payload.encode("utf-8")) + compressor.flush()
    return base64.b64encode(data).decode("ascii") + "\n"


def literal(value):
    if type(value) not in PROPERTY_TYPES:
        raise ValueError("expected None, bool, int, float or str")
    if type(value) is int and not -MAX_ID - 1 <= value <= MAX_ID:
        raise ValueError("Advanced Logic integers must fit in signed 32 bits")
    if type(value) is float and not math.isfinite(value):
        raise ValueError("Advanced Logic requires a finite number")
    if isinstance(value, str):
        if len(value.encode("utf-16-le")) // 2 > 4096:
            raise ValueError("Advanced Logic strings are limited to 4096 UTF-16 code units")
        for old, new in (("\\", "\\\\"), ('"', '\\"'), ("\n", "\\n"),
                         ("\r", "\\r"), ("\t", "\\t")):
            value = value.replace(old, new)
        return '"' + value + '"'
    return compact(value)


def ref(number):
    if type(number) is not int or not 0 <= number <= MAX_ID:
        raise ValueError("Value ID must be an integer from 0 to 2147483647")
    return f"@{number}"


def arguments(*records):
    return "\n".join(f"{kind}|{route}|{base64.b64encode(value.encode('utf-8')).decode('ascii')}"
                     for kind, route, value in records)


def unpack_arguments(encoded):
    records = []
    for line in encoded.split("\n") if encoded else ():
        kind, route, value = line.split("|")
        records.append((kind, int(route), base64.b64decode(value, validate=True).decode("utf-8")))
    return records


def _object(source):
    if isinstance(source, str):
        try:
            value = parse_json(source)
        except ValueError:
            return None
        if isinstance(value, dict):
            return value
    return None


def _stored(value, original):
    if original is not None:
        previous = _object(original)
        if previous is not None and compact(previous, sort_keys=True) == compact(value, sort_keys=True):
            return original
    return compact(value)


def _point(pair):
    x, y = pair
    return {"x": x, "y": y}


class Map:
    def __init__(self, metadata=None, *, logic_origin=(0, -30)):
        self.metadata = ({"lightIntensity": 1.0, "lightColor": {"r": 1, "g": 1, "b": 1, "a": 1},
                          "hasBackground": True} if metadata is None else deepcopy(metadata))
        self.parts = []
        self.logic_origin = logic_origin
        self.variables = {}
        self.scoped_variables = {}
        self.state_names = {}
        self.initial_names = set()
        self.scripts = []
        self.named_events = {}
        self.functions = {}
        self.timers = {}
        self.symbols = {}
        self._message_targets = {}
        self._print_uid = None
        self._print_activations = set()
        self._uids = set()
        self._uid_index = 0

    def add(self, part):
        part = deepcopy(part)
        self.parts.append(part)
        if isinstance(part, dict) and part.get("path") == CUSTOM:
            payload = _object(part.get("team"))
            if payload is not None and isinstance(payload.get("uid"), str):
                self._uids.add(payload["uid"])
        return part

    def geometry(self, path, position, size=(0, 0), *, force=(0, 0), id=0, activId=0,
                 team="", rot=0, **extra):
        return self.add(dict(path=path, pos=_point(position), size=_point(size), force=_point(force),
                             id=id, activId=activId, team=team, rot=rot, **extra))

    def custom(self, payload, *, data=None, part, original_team=None, original_data=None):
        payload = dict(payload)
        if data is not None:
            payload["data"] = _stored(data, original_data) if isinstance(data, dict) else data
        placed = dict(part)
        placed["team"] = _stored(payload, original_team)
        return self.add(placed)

    def _allocate_uid(self):
        while True:
            candidate = uuid.uuid5(uuid.NAMESPACE_URL, f"pytogalp/prop/{self._uid_index}").hex
            self._uid_index += 1
            if candidate not in self._uids:
                return candidate

    def prop(self, type_id, *, name=None, uid=None, position=None, size=(2, 2), data=None, note=None):
        slot = self._uid_index
        if uid is None:
            uid = self._allocate_uid()
        if uid in self._uids:
            raise ValueError(f"duplicate custom prop UID {uid!r}")
        if position is None:
            x, y = self.logic_origin
            position = (x + slot % 16 * 3, y - slot // 16 * 3)
        payload = dict(version=1, uid=uid, type=type_id,
                       name=type_id.rsplit("/", 1)[-1] if name is None else name,
                       data=compact({} if data is None else data))
        if note is not None:
            payload["note"] = note
        self.geometry(CUSTOM, position, size, team=compact(payload))
        return uid

    def logic(self, kind, *, name=None, uid=None, position=None, size=(2, 2), **fields):
        return self.prop(PREFIX + kind, name=name, uid=uid, position=position, size=size,
                         data={"version": 1, **fields})

    def variable(self, name, initial, *, scope="Map", value_type=None):
        scope = variable_scope(scope)
        variables, key = (self.variables, name) if scope == "Map" else (self.scoped_variables, (scope, name))
        if not re.fullmatch(r"[A-Za-z_][A-Za-z_0-9]{0,127}", name) or key in variables:
            raise ValueError(f"invalid or duplicate variable name {name!r}")
        value = literal(initial)
        kind = value_type or PROPERTY_TYPES[type(initial)]
        self.logic("Variable", name=name, operation=kind,
                   a=name, b=value, scope=scope)
        variables[key] = kind
        if scope == "Map":
            self.state_names.setdefault(name, name)

    def script(self, event="MapStarted", *, _parameters=None, **fields):
        if not isinstance(event, str) or not event or "output" in fields:
            raise ValueError("script requires an event name and manages its output automatically")

        def register(handler):
            self.scripts.append((event, fields, handler, _parameters))
            return handler

        return register

    def export(self):
        from .galp_script import ScriptCompiler

        level = Map(self.metadata, logic_origin=self.logic_origin)
        level.parts = deepcopy(self.parts)
        level._uids = self._uids.copy()
        level._uid_index = self._uid_index
        level.variables = self.variables.copy()
        level.scoped_variables = self.scoped_variables.copy()
        level.state_names = self.state_names.copy()
        level.named_events = self.named_events.copy()
        level.functions = self.functions.copy()
        level.symbols = self.symbols.copy()
        level._message_targets = self._message_targets.copy()
        level._print_uid = self._print_uid
        level._print_activations = self._print_activations.copy()
        compiler = ScriptCompiler(level, (fields for _, fields, _, _ in self.scripts))
        compiler.compile_timers(self.timers)
        for event, fields, handler, parameters in self.scripts:
            compiler.compile(event, fields, handler, parameters)
        level._assign_print_activation()
        return {**level.metadata, "parts": level.parts}

    def _assign_print_activation(self):
        if self._print_uid is None:
            return
        used = occupied_routes(self.parts, ())
        edits = []
        signal_fields = {"id", "activid", "input", "inputa", "inputb", "output", "outadd", "outremove",
                         "alternate", "signal", "activationid", "outputids"}
        for part in self.parts:
            if not isinstance(part, dict):
                continue
            for field in ("id", "activId"):
                value = part.get(field)
                if type(value) is int and value >= 0:
                    used.add(value)
            if part.get("path") != CUSTOM:
                continue
            payload = _object(part.get("team"))
            data = _object(payload.get("data")) if payload else None
            if data is None:
                continue
            kind = payload.get("type")
            for key, value in data.items():
                if key.lower() not in signal_fields:
                    continue
                if type(value) is int and value >= 0:
                    used.add(value)
                elif isinstance(value, str):
                    used.update(int(number) for number in re.findall(r"(?<![\w-])\d{1,10}\b", value))
            if kind == "MP/Message" and payload.get("uid") == self._print_uid:
                edits.append((part, payload, data, "activationId"))
            elif kind == PREFIX + "PropAction" and str(data.get("operation", "")).lower() == "activate":
                route = data.get("input")
                if type(route) is int and route in self._print_activations:
                    edits.append((part, payload, data, "b"))
                elif isinstance(data.get("b"), str) and re.fullmatch(r"[+]?[0-9]{1,10}", data["b"].strip()):
                    used.add(int(data["b"]))

        identifier = MAX_ID
        while identifier in used:
            identifier -= 1
        if identifier < 0:
            raise ValueError("ran out of activation IDs for print()")
        for part, payload, data, field in edits:
            data[field] = identifier if field == "activationId" else literal(identifier)
            payload["data"] = _stored(data, payload.get("data"))
            part["team"] = _stored(payload, part["team"])


def logic_parts(parts):
    for part in parts:
        if isinstance(part, dict) and part.get("path") == CUSTOM:
            payload = _object(part.get("team"))
            if payload and isinstance(payload.get("type"), str) and payload["type"].startswith(PREFIX):
                data = _object(payload.get("data"))
                if data:
                    yield payload["type"].removeprefix(PREFIX), data


def occupied_routes(parts, events):
    used = set()

    def reserve(data, kind=""):
        for key, value in data.items():
            if key in ROUTE_FIELDS and type(value) is int and value >= 0:
                used.add(value)
            if isinstance(value, str):
                used.update(int(match) for match in re.findall(r"(?<!\w)@([0-9]{1,10})\b", value))
        if kind == "Sequence" or "rayOutputs" in data:
            field = "a" if kind == "Sequence" else "rayOutputs"
            used.update(int(number) for number in re.findall(r"\b[0-9]{1,10}\b", str(data.get(field, ""))))
        if isinstance(data.get("argumentData"), str):
            try:
                records = unpack_arguments(data["argumentData"])
            except (ValueError, binascii.Error):
                return
            for _, route, value in records:
                if route >= 0:
                    used.add(route)
                used.update(int(match) for match in re.findall(r"(?<!\w)@([0-9]{1,10})\b", value))

    for kind, data in logic_parts(parts):
        reserve(data, kind)
    for fields in events:
        reserve(fields)
    return used


def write_output(source, target, content, *, encoding="utf-8"):
    target = Path(target)
    if source is not None:
        source = Path(source)
        if source.resolve() == target.resolve() or (
            source.exists() and target.exists() and source.samefile(target)
        ):
            raise ValueError("input and output must be separate files")
    with NamedTemporaryFile(mode="w", encoding=encoding, newline="\n", dir=target.parent,
                            delete=False) as stream:
        temporary = Path(stream.name)
        try:
            stream.write(content)
        except BaseException:
            stream.close()
            temporary.unlink(missing_ok=True)
            raise
    try:
        temporary.replace(target)
    finally:
        temporary.unlink(missing_ok=True)
