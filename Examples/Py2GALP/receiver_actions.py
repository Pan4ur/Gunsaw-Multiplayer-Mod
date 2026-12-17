import ast
import json
from collections import defaultdict
from dataclasses import dataclass

from .galp import MAX_ID
from .map_project import snake


@dataclass(frozen=True)
class ReceiverAction:
    kind: str
    operation: str
    method: str
    fields: tuple
    receivers: frozenset
    defaults: tuple = ()
    modifier: str | None = None
    result: str | None = None
    options: tuple = ()
    proxy: str | None = None

    @property
    def receiver_field(self):
        return PROXY_FIELDS[self.proxy] if self.proxy else "a"


PLAYER = frozenset({"PlayerRef"})
NPC = frozenset({"NpcRef"})
ENTITY = frozenset({"EntityRef"})
PROP = frozenset({"PropRef"})
BODY = PLAYER | NPC | ENTITY
ANY = BODY | PROP
PROXY_FIELDS = {"hud": "hudId", "sound": "presentationId", "effect": "presentationId"}

BY_KIND = defaultdict(dict)
BY_METHOD = defaultdict(list)


def register(kind, operation, receivers, fields=(), *, method=None, defaults=(), modifier=None, result=None,
             options=(), proxy=None):
    method = method or snake(operation)
    spec = ReceiverAction(kind, operation, method, fields, receivers, defaults, modifier, result, options, proxy)
    BY_KIND[kind][operation.lower(), modifier.lower() if modifier else None] = spec
    BY_METHOD[method].append(spec)


for operation, fields, defaults in (
    ("Damage", ("b", "attribution"), (None,)), ("Heal", ("b",), ()),
    ("Kill", ("attribution",), (None,)), ("GiveWeapon", ("b",), ()),
    ("RemoveWeapon", ("b",), ()), ("ClearInventory", (), ()), ("EquipWeapon", ("b",), ()),
    ("SetAmmo", ("b", "c"), ()), ("SetLoadout", ("b",), ()), ("SetHealth", ("b",), ()),
    ("ApplyImpulse", ("b",), ()), ("ExitVehicle", (), ()), ("ChangeSpecies", ("b",), ()),
    ("Respawn", ("b",), (None,)), ("ChangeTeam", ("b",), ()),
    ("GiveItem", ("b", "c"), ()), ("RemoveItem", ("b", "c"), ()),
    ("SetConsciousness", ("b",), ()), ("ForceRelease", (), ()), ("SetLives", ("b",), ()),
    ("SetModifier", ("b", "c"), ()), ("DamageBodyPart", ("b", "c"), ()),
    ("RestoreBody", (), ()), ("SetObserver", ("b",), ()),
):
    register("PlayerAction", operation, PLAYER, fields, defaults=defaults)

MODIFIERS = ("SpeedMultiplier", "JumpMultiplier", "GravityMultiplier", "DamageMultiplier",
             "DamageReceivedMultiplier", "InputEnabled", "Invulnerable")
for modifier in MODIFIERS:
    register("PlayerAction", "SetModifier", PLAYER, ("c",),
             method=f"set_{snake(modifier)}", modifier=modifier)

for operation in ("SetTarget", "SetAIEnabled", "SetTeam", "SetAggression", "MoveTo", "MoveToWithAI",
                  "SetWeapon", "SetFacingDirection", "LookAt", "LookAtAngle"):
    register("NpcAction", operation, NPC | ENTITY, ("b",))
for operation in ("LookAtSmooth", "LookAtAngleSmooth"):
    register("NpcAction", operation, NPC | ENTITY, ("b",), options=(("duration", "cameraDuration"), ("curve", "cameraCurve")))
for operation in ("ClearTarget", "StopMoving", "LookUnlock"):
    register("NpcAction", operation, NPC | ENTITY)

register("EntityAction", "Destroy", ENTITY | NPC | PROP)
for operation in ("Activate", "Deactivate"):
    register("EntityAction", operation, ANY)
for operation in ("AddTag", "RemoveTag", "Damage", "Heal"):
    register("EntityAction", operation, ANY, ("b",))
register("EntityAction", "Clone", ENTITY | NPC | PROP, ("b",), result="EntityRef")

for operation in ("Activate", "SetEnabled", "SetMessage"):
    register("PropAction", operation, PROP, ("b",))
for operation in ("ApplyForce", "ApplyImpulse", "ApplyTorque", "Attach", "WatchCollisions"):
    register("PhysicsAction", operation, BODY, ("b",))
register("PhysicsAction", "Detach", BODY)
register("TeleportPlayer", "Teleport", PLAYER, ("b", "c"), defaults=(True,))
for operation in ("SetScore", "AddScore"):
    register("GameAction", operation, PLAYER, ("b",))

for operation, method, fields in (
    ("SetPosition", "set_camera_position", ("b",)), ("FollowEntity", "follow_with_camera", ("b",)),
    ("SetZoom", "set_camera_zoom", ("b",)), ("Shake", "shake_camera", ("b", "c")),
    ("Reset", "reset_camera", ()), ("SmoothPosition", "smooth_camera_position", ("b",)),
    ("SmoothZoom", "smooth_camera_zoom", ("b",)), ("SmoothReset", "smooth_reset_camera", ()),
):
    options = (("duration", "cameraDuration"), ("curve", "cameraCurve")) if operation.startswith("Smooth") else ()
    register("Camera", operation, PLAYER, fields, method=method, options=options)

HUD_STYLE = (
    ("kind", "hudKind"), ("audience", "hudAudience"), ("anchor", "hudAnchor"),
    ("position", "hudPosition"), ("size", "hudSize"), ("color", "hudColor"),
    ("opacity", "hudOpacity"), ("font_size", "hudFontSize"),
)
OPTION_DEFAULTS = {
    "hudKind": "Text", "hudAudience": "All", "hudAnchor": "TopLeft", "hudPosition": "16,16",
    "hudSize": "240,36", "hudColor": "#FFFFFF", "hudOpacity": "1", "hudFontSize": 16,
    "soundMode": "2D",
}
for operation in ("Create", "Update"):
    register("Hud", operation, frozenset(), ("b", "a"), defaults=(None, None), options=HUD_STYLE, proxy="hud")
for operation in ("Show", "Hide", "Destroy"):
    register("Hud", operation, frozenset(), proxy="hud")
for operation in ("Open UI", "Close UI"):
    register("Hud", operation, frozenset(), ("a",), defaults=(None,), options=(("audience", "hudAudience"),),
             method=operation.lower().replace(" ", "_"), proxy="hud")

register("Sound", "Play", frozenset(), ("a", "b"), defaults=(None, None),
         options=(("asset", "presentationAsset"), ("mode", "soundMode")), proxy="sound")
for operation in ("SetVolume", "SetPitch"):
    register("Sound", operation, frozenset(), ("a",), proxy="sound")
register("Sound", "Stop", frozenset(), proxy="sound")
register("Effect", "Create", frozenset(), ("a", "b", "c"),
         options=(("asset", "presentationAsset"),), proxy="effect")
register("Effect", "Destroy", frozenset(), proxy="effect")

for property_name in ("Health", "Position", "Velocity", "Rotation", "AngularVelocity", "Mass", "GravityScale",
                      "Friction", "Bounciness", "PhysicsEnabled", *MODIFIERS, "Scale", "Color", "Opacity",
                      "Visible", "CollisionEnabled", "Enabled", "MessageText", "InfoScreenText"):
    receivers = (PLAYER if property_name in MODIFIERS else PROP if property_name in {"MessageText", "InfoScreenText"}
                 else ANY if property_name in {"Scale", "Color", "Opacity", "Visible", "Enabled"} else BODY)
    register("SetProperty", property_name, receivers, ("b",), method=f"set_{snake(property_name)}")

PROPERTY_GETTERS = {
    f"get_{snake(name)}": name for name in (
        "Health", "MaxHealth", "IsAlive", "IsConscious", "IsObserver", "Position", "Velocity",
        "Rotation", "AngularVelocity", "Mass", "GravityScale", "Friction", "Bounciness", "PhysicsEnabled",
        "IsGrounded", "IsInVehicle", "CurrentVehicle", "Team", "Name", "Species", "FacingDirection",
        "AimPosition", "AimDirection", "CurrentWeapon", "MagazineAmmo", "Inventory", "Tags", "IsGrabbed",
        "GrabbedBy", "IsCarried", "Carrier", "Kills", "Deaths", "Headshots", "LivesRemaining", *MODIFIERS,
        "Scale", "Color", "Opacity", "Visible", "CollisionEnabled", "Enabled", "ObjectType", "UID", "MessageText", "InfoScreenText",
    )
}
PROPERTY_METHODS = {name.lower(): method for method, name in PROPERTY_GETTERS.items()}

GAME_PROPERTY_TYPES = {
    **dict.fromkeys(("Health", "MaxHealth", "Rotation", "AngularVelocity", "Mass", "GravityScale", "Friction",
                     "Bounciness", "FacingDirection", "SpeedMultiplier", "JumpMultiplier", "GravityMultiplier",
                     "DamageMultiplier", "DamageReceivedMultiplier", "Scale", "Opacity"), "Float"),
    **dict.fromkeys(("IsAlive", "IsConscious", "IsObserver", "PhysicsEnabled", "IsGrounded", "IsInVehicle",
                     "IsGrabbed", "IsCarried", "InputEnabled", "Invulnerable", "Visible", "CollisionEnabled",
                     "Enabled"), "Boolean"),
    **dict.fromkeys(("Position", "Velocity", "AimPosition", "AimDirection"), "Vector2"),
    **dict.fromkeys(("Team", "Name", "Species", "CurrentWeapon", "ObjectType", "UID", "MessageText", "InfoScreenText"), "String"),
    **dict.fromkeys(("MagazineAmmo", "Kills", "Deaths", "Headshots", "LivesRemaining"), "Integer"),
    **dict.fromkeys(("Inventory", "Tags"), "Array"),
    **dict.fromkeys(("CurrentVehicle", "GrabbedBy"), "EntityRef"),
    "Carrier": "PlayerRef", "Color": "Color",
}

PROPERTY_RECEIVERS = {
    **dict.fromkeys(("UID", "MessageText", "InfoScreenText"), PROP),
    **dict.fromkeys(("IsObserver", "Inventory", "IsGrabbed", "GrabbedBy", "IsCarried", "Carrier",
                     "Kills", "Deaths", "Headshots", "LivesRemaining", *MODIFIERS), PLAYER),
    **dict.fromkeys(("Health", "MaxHealth", "IsAlive", "IsConscious", "Velocity", "AngularVelocity",
                     "Mass", "GravityScale", "Friction", "Bounciness", "PhysicsEnabled", "IsGrounded",
                     "IsInVehicle", "CurrentVehicle", "Team", "Species", "FacingDirection", "AimPosition",
                     "AimDirection", "CurrentWeapon", "MagazineAmmo", "CollisionEnabled"), BODY),
}

def receiver_source(source):
    if isinstance(ast.parse(source, mode="eval").body, (ast.Name, ast.Attribute, ast.Subscript, ast.Call)):
        return source
    return f"({source})"


def receiver_spec(kind, data):
    operation = str(data.get("operation", "")).strip().lower()
    if kind == "TeleportPlayer":
        operation = "teleport"
    if kind == "Camera" and str(data.get("a") or "").strip().lower() in {"", "null"}:
        return None
    choices = BY_KIND.get(kind, {})
    if kind == "PlayerAction" and operation == "setmodifier":
        try:
            modifier = json.loads(data.get("b", ""))
        except (ValueError, TypeError):
            modifier = None
        if isinstance(modifier, str):
            return choices.get((operation, modifier.lower()), choices.get((operation, None)))
    return choices.get((operation, None))


def receiver_call(node):
    return (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
            and not (isinstance(node.func.value, ast.Name) and node.func.value.id == "game")
            and node.func.attr in BY_METHOD)


def receiver_proxy(node):
    if (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute)
            and isinstance(node.func.value, ast.Name) and node.func.value.id == "game"
            and node.func.attr in PROXY_FIELDS):
        return node.func.attr
    return None


def proxy_id(node):
    if (len(node.args) == 1 and not node.keywords and isinstance(node.args[0], ast.Constant)
            and type(node.args[0].value) is int and 0 <= node.args[0].value <= MAX_ID):
        return node.args[0].value
    return None


def authoring_spec(method, receiver_type, arity, proxy=None):
    choices = [spec for spec in BY_METHOD[method] if spec.proxy == proxy]
    matches = [spec for spec in choices if len(spec.fields) - len(spec.defaults) <= arity <= len(spec.fields)]
    if matches:
        choices = matches
    compatible = [spec for spec in choices if receiver_type in spec.receivers]
    if compatible:
        return min(compatible, key=lambda spec: len(spec.receivers))
    if not proxy and receiver_type in ANY:
        return None
    if len(choices) == 1:
        return choices[0]
    if choices and {spec.kind for spec in choices} <= {"PlayerAction", "SetProperty"}:
        return next(spec for spec in choices if spec.kind == "SetProperty")
    return None


def receiver_option(field, value):
    if field in {"cameraDuration", "hudOpacity"} and type(value) in {int, float}:
        return str(value)
    if field in {"hudPosition", "hudSize"} and isinstance(value, (tuple, list)):
        if len(value) != 2 or any(type(component) not in {int, float} for component in value):
            raise ValueError(f"{field} requires two numeric components")
        return ",".join(map(str, value))
    return value
