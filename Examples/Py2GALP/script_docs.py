from dataclasses import dataclass

from .map_project import NAMED_ACTIONS, field_map, operation_method, snake
from .receiver_actions import PROPERTY_GETTERS, GAME_PROPERTY_TYPES
from .script_operations import ALTERNATE_ACTIONS, OPERATIONS

WIKI = "https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN"
SECTIONS = {
    **dict.fromkeys(("Variable", "ModifyVariable", "Constant", "Convert", "GetVariable", "SetVariable"),
                    "startup-and-variables"),
    **dict.fromkeys(("Math", "Boolean", "Compare", "Vector", "Color", "String", "Random"),
                    "calculations-and-conditions"),
    **dict.fromkeys(("Timer", "Sleep", "WaitUntil", "GetTick", "GetGameTime", "GetDeltaTime",
                     "GetExecution", "CancelExecution", "MapLoaded", "MapStarted"), "time-and-execution"),
    **dict.fromkeys(("Array", "Dictionary"), "collections"),
    **dict.fromkeys(("Function", "CallFunction", "Return"), "functions"),
    **dict.fromkeys(("CustomEvent", "EmitEvent", "WaitEvent"), "custom-events"),
    **dict.fromkeys(("BeforeEvent", "EventControl"), "before-events"),
    **dict.fromkeys(("ReadSignal", "SignalToBoolean", "BooleanToSignal", "EmitSignal",
                     "ExecutionToSignal", "OnSignal"), "legacy-logic"),
    **dict.fromkeys(("QueryPlayers", "QueryNpcs", "QueryEntities", "QueryFilter", "QueryInventory",
                     "Raycast", "Overlap"), "finding-objects"),
    **dict.fromkeys(("GameProperty", "SetProperty", "IsValid", "PropAction"), "reading-and-changing-properties"),
    **dict.fromkeys(("DetectorEvent", "DetectorState"), "detectors"),
    **dict.fromkeys(("PlayerAction", "TeleportPlayer"), "player-actions"),
    **dict.fromkeys(("PhysicsAction", "NpcAction"), "physics-and-npcs"),
    **dict.fromkeys(("EntityAction", "EntityTemplate"), "creating-objects"),
    **dict.fromkeys(("Hud", "HudEvent", "Camera", "Sound", "Effect"), "hud-and-presentation"),
    **dict.fromkeys(("GameRule", "CustomGameMode", "GameAction", "RoundAction", "RoundState",
                     "ResetRoundVariables"), "game-modes-and-rules"),
    **dict.fromkeys(("AddonAction", "AddonEvent", "AddonProperty", "AddonQuery"), "addon-integration"),
    "CustomInput": "custom-input",
    "Interaction": "interaction",
    "Sequence": "control-flow",
    "VariableEvent": "events",
    "Debug": "debugging",
}
DISPLAY_NAMES = {
    "Hud": "HUD", "HudEvent": "HUD Event", "NpcAction": "NPC Action", "QueryNpcs": "Query NPCs",
    "QueryEntities": "Query Entities and Props",
}


@dataclass(frozen=True)
class Doc:
    summary: str
    params: tuple = ()
    returns: str = ""
    kind: str = ""
    operation: str = ""
    note: str = ""
    section: str = ""

    def render(self):
        lines = [self.summary]
        if self.params or self.returns:
            lines.append("")
            lines.extend(f":param {name}: {detail}" for name, detail in self.params)
            if self.returns:
                lines.append(f":returns: {self.returns}")
        if self.note:
            lines.extend(("", self.note))
        if self.kind or self.section:
            lines.append("")
            if self.kind:
                name = DISPLAY_NAMES.get(self.kind, snake(self.kind).replace("_", " ").title())
                lines.append(f"Gunsaw prop — {name}" + (f", operation ``{self.operation}``." if self.operation else "."))
            section = self.section or SECTIONS.get(self.kind)
            url = WIKI + (f"#{section}" if section else "")
            lines.append(f"`Gunsaw reference <{url}>`_")
        return "\n".join(lines)


PARAMETERS = {
    "value": "Value read or written by the operation.",
    "variable": "Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.",
    "initial": "Value used when the variable is created or reset.",
    "type": "Gunsaw type name or the corresponding Python type.",
    "scope": "Storage scope. Use map, round, local, event, player, or entity.",
    "expected": "Value to compare atomically with the current value.",
    "replacement": "Value to write if the comparison matches.",
    "target": "Game reference to the target. Accepted types depend on the operation.",
    "reference": "Game reference to validate.",
    "player": "PlayerRef for the player.",
    "npc": "NpcRef or EntityRef for the NPC body.",
    "entity": "EntityRef for the object.",
    "other": "Second value for the operation.",
    "position": "Point in world coordinates.",
    "origin": "Ray origin in world coordinates.",
    "direction": "Direction vector. For angle-based operations, use the value specified by the method.",
    "center": "Center of the area in world coordinates.",
    "area": "Circle radius or Vector2 containing the dimensions of a rectangle.",
    "layers": "Integer Unity layer mask. Use an empty string for the default mask.",
    "distance": "Maximum distance in world units.",
    "scalar": "Numeric factor.",
    "a": "First operand.",
    "b": "Second operand.",
    "arg1": "First input. Its type and whether it is required depend on the operation.",
    "arg2": "Second input. Its type and whether it is required depend on the operation.",
    "arg3": "Third input. Its type and whether it is required depend on the operation.",
    "template": "Template from ``game.entity_template(...)`` or its numeric ID.",
    "reset_velocity": "If True, reset the player's velocity when teleporting.",
    "team": "Team name.",
    "tag": "Object tag.",
    "uid": "Persistent UID of the map object.",
    "collection": "Source game array or dictionary, depending on the operation.",
    "index": "Zero-based item index.",
    "start": "Zero-based start index.",
    "count": "Number of items or characters.",
    "default": "Value to return when the key is absent.",
    "key": "Entry key.",
    "text": "Input string.",
    "pattern": "Format string with positional placeholders such as ``{0}`` and ``{1}``.",
    "search": "Substring to search for.",
    "separator": "String delimiter.",
    "vector": "Source Vector2.",
    "color": "Source RGBA color.",
    "x": "Horizontal component.",
    "y": "Vertical component.",
    "red": "Red channel in the range 0–1.",
    "green": "Green channel in the range 0–1.",
    "blue": "Blue channel in the range 0–1.",
    "radians": "Angle in radians.",
    "fraction": "Interpolation factor.",
    "minimum": "Lower bound.",
    "maximum": "Upper bound. It must be at least the lower bound.",
    "seed": "Integer seed. None uses the map's shared random number generator.",
    "condition": "Boolean condition. Wait operations reevaluate it on logic ticks.",
    "timeout": "Timeout from 0 to 86,400 game seconds.",
    "on_timeout": "Game function with no parameters to call when the timeout expires.",
    "on_error": "Game function with no parameters to call through the prop's error output.",
    "signal": "Nonnegative legacy signal ID.",
    "detector": "Nonnegative detector ID in the map.",
    "active": "Boolean signal state.",
    "addon": "Registered operation ID in plugin.guid/name@version format.",
    "property": "Property name from the Game Property list.",
    "execution": "ExecutionRef for the execution context.",
    "amount": "Quantity in the units used by the action.",
    "seconds": "Duration in game seconds.",
    "arg": "Argument defined by the operation schema.",
    "fields": "Extra keyword arguments or fields for the corresponding prop.",
    "recipient": "Recipient. Use None for a broadcast where the operation supports it.",
    "widget": "Nonnegative HUD element ID.",
    "sound": "Nonnegative sound source ID.",
    "effect": "Nonnegative effect ID.",
    "asset": "Name of a sound or particle asset supported by the game.",
    "duration": "Duration in seconds.",
    "curve": "Easing curve. Use Linear, EaseIn, EaseOut, or EaseInOut.",
    "strength": "Camera shake strength.",
    "zoom": "Camera zoom factor.",
}

VALUE_RESULTS = {
    "int": "Integer.", "float": "Floating-point number.", "bool": "Boolean value.",
    "str": "String.", "Vector2": "Game Vector2 value.", "Color": "Game RGBA color.",
    "EntityRef": "EntityRef for the newly created object.", "ExecutionRef": "Reference to the current execution context.",
    "list[Any]": "Game array.", "dict[Any, Any]": "Game dictionary.",
    "list[PlayerRef]": "Array of PlayerRef values.", "list[NpcRef]": "Array of NpcRef values.",
    "list[PropRef]": "Array of PropRef values.", "list[EntityRef]": "Array of EntityRef values.",
    "Any": "Value of the type specified by the selected operation.", "None": "No game value is returned.",
}
GAME_VALUE_RESULTS = {
    "Integer": "int", "Float": "float", "Boolean": "bool", "String": "str",
    "Array": "list[Any]", "Dictionary": "dict[Any, Any]", "value": "Any",
}


SUMMARIES = {
    "AddonAction": "Executes an operation from an installed add-on.",
    "AddonProperty": "Reads a property registered by an installed add-on.",
    "AddonQuery": "Runs a query against an installed add-on and returns the result.",
    "BooleanToSignal": "Sends a Boolean state to a legacy logic channel.",
    "CancelExecution": "Cancels the active execution context referenced by an ExecutionRef.",
    "Constant": "Creates a constant of the specified game type.",
    "Convert": "Converts a value to a compatible Gunsaw type.",
    "ExecutionToSignal": "Sends a legacy signal pulse when the execution chain reaches this prop.",
    "GameProperty": "Reads a property of a player, NPC, entity, or prop.",
    "GetDeltaTime": "Reads the duration of the current logic tick in seconds.",
    "GetExecution": "Gets a reference to the current game execution context.",
    "GetGameTime": "Reads the current map's game time in seconds.",
    "GetTick": "Reads the current logic tick number.",
    "IsValid": "Checks whether a game reference points to a valid target.",
    "Overlap": "Returns objects within a circle or rectangle, subject to the layer mask.",
    "QueryInventory": "Reads an array of the player's items and equipment.",
    "QueryNpcs": "Collects references to NPCs in the current scene.",
    "ReadSignal": "Reads the current Boolean state of a legacy signal.",
    "ResetRoundVariables": "Restores Round-scoped variables to their initial values.",
    "SignalToBoolean": "Reads the state of a legacy logic channel as a Boolean.",
    "TeleportPlayer": "Moves the player to the specified world position.",
    "WaitUntil": "Pauses the current chain until the condition is true or the timeout expires.",
}


OPERATIONS_TEXT = {
    "Array": {
        "Clear": "Removes every element from an existing array.",
        "Contains": "Checks whether the array contains a value.",
        "Copy": "Creates a new array containing the source array's current elements.",
        "Create": "Creates an empty game array.",
        "Get": "Reads an array element by its zero-based index.",
        "IndexOf": "Finds the first match and returns its index, or -1 if absent.",
        "Insert": "Inserts an element at the given index and shifts subsequent elements.",
        "Length": "Returns the number of elements in the array.",
        "Pop": "Removes and returns the last element. An empty array raises an error.",
        "Push": "Appends an element to an existing array.",
        "RemoveAt": "Removes and returns the element at the given index.",
        "RemoveValue": "Removes the first matching value and reports whether it was found.",
        "Reverse": "Reverses the elements of an existing array in place.",
        "Set": "Replaces the element at the given index without changing the array's length.",
        "Shuffle": "Shuffles the elements of an existing array in place.",
        "Slice": "Creates a new array with the requested number of elements starting at the given index.",
        "Sort": "Sorts the elements of an existing array using Gunsaw's ordering.",
    },
    "Dictionary": {
        "Clear": "Removes all key-value pairs from an existing dictionary.",
        "ContainsKey": "Checks whether the dictionary contains a key.",
        "Copy": "Creates a new dictionary with the source dictionary's current entries.",
        "Count": "Returns the number of entries.",
        "Create": "Creates an empty game dictionary.",
        "Get": "Reads the value for a key. A missing key raises an error.",
        "GetOrDefault": "Reads the value for a key or returns the supplied default.",
        "Keys": "Creates an array of the dictionary's current keys.",
        "Remove": "Removes the entry for a key and reports whether it was found.",
        "Set": "Adds a key-value pair or replaces the value for an existing key.",
        "Values": "Creates an array of the dictionary's current values.",
    },
    "Boolean": {
        "Nand": "Returns False only when both arguments are true.",
        "Nor": "Returns True only when both arguments are false.",
        "Xnor": "Returns True when the Boolean arguments are equal.",
        "Xor": "Returns True when exactly one argument is true.",
    },
    "Compare": {"ApproximatelyEqual": "Compares two numbers using Gunsaw's absolute tolerance of 0.00001."},
    "Math": {
        "Abs": "Returns the absolute value of a number.",
        "Acos": "Computes the arccosine of the argument in radians.",
        "Asin": "Computes the arcsine of the argument in radians.",
        "Atan": "Computes the arctangent of the argument in radians.",
        "Atan2": "Computes the angle in radians from y and x, accounting for the quadrant.",
        "Ceil": "Rounds a number up to a whole-number value.",
        "Clamp": "Clamps a value to the specified interval.",
        "Cos": "Computes the cosine of an angle in radians.",
        "Floor": "Rounds a number down to a whole-number value.",
        "Lerp": "Interpolates linearly between two numbers.",
        "Max": "Returns the larger of two numbers.",
        "Min": "Returns the smaller of two numbers.",
        "Round": "Rounds to the nearest whole-number value, choosing the even value on ties.",
        "Sign": "Returns the sign as -1, 0, or 1.",
        "Sin": "Computes the sine of an angle in radians.",
        "SquareRoot": "Computes the square root of a nonnegative number.",
        "Tan": "Computes the tangent of an angle in radians.",
    },
    "Color": {
        "Compose": "Creates a color from red, green, and blue channels with alpha set to 1.",
        "Lerp": "Blends two colors, clamping the interpolation factor to 0–1.",
        **{f"Get{channel}": f"Reads the {channel} channel of the color." for channel in ("Red", "Green", "Blue", "Alpha")},
        **{f"With{channel}": f"Creates a color with a new {channel} channel value in the range 0–1."
           for channel in ("Red", "Green", "Blue", "Alpha")},
    },
    "Vector": {
        "Add": "Adds two vectors component by component.",
        "Angle": "Returns the signed angle between two vectors in radians.",
        "Compose": "Creates a Vector2 from x and y components.",
        "Distance": "Returns the distance between two points.",
        "Divide": "Divides both vector components by a nonzero number.",
        "Dot": "Computes the dot product of two vectors.",
        "GetX": "Reads the horizontal component of a Vector2.",
        "GetY": "Reads the vertical component of a Vector2.",
        "Length": "Returns the vector's length.",
        "Lerp": "Interpolates linearly between two vectors component by component.",
        "Multiply": "Multiplies both vector components by a number.",
        "Normalize": "Returns a unit vector in the same direction. A zero vector stays zero.",
        "Rotate": "Rotates the vector by the specified angle in radians.",
        "Subtract": "Subtracts one vector from another component by component.",
    },
    "String": {
        "Join": "Joins the strings in an array using the specified separator.",
        "Length": "Returns the string length in UTF-16 code units.",
        "Replace": "Replaces every occurrence of a nonempty substring.",
        "Split": "Splits a string at a nonempty separator and returns an array of the pieces.",
        "Substring": "Reads a substring by start position and length.",
    },
    "Random": {
        "Float": "Generates a random floating-point number. If the bounds are equal, returns that bound.",
        "Integer": "Generates a random integer with both bounds inclusive.",
        "Item": "Picks a random value from a nonempty collection.",
    },
    "RoundState": {
        "HasResult": "Checks whether the round has a result.",
        "IsActive": "Checks whether a round is in progress.",
        "Number": "Reads the current round number.",
        "TimeRemaining": "Reads the game seconds remaining in the round.",
        "Winner": "Reads the winner of the round, if there is one.",
    },
    "RoundAction": {"Start": "Starts the round.", "End": "Ends the round.", "Restart": "Restarts the round."},
    "GameAction": {
        "StartRound": "Starts a new round under the map's rules.",
        "EndRound": "Ends the current round under the map's rules.",
        "RestartRound": "Restarts the round.",
        "RestartLevel": "Restarts the current map.",
        "SetScore": "Sets the target's score.",
        "AddScore": "Adds the specified amount to the target's score.",
        "ResetScores": "Resets the game scores.",
        "SetWinner": "Sets the round result or declares a draw.",
        "ChangeMap": "Requests that the host load another map.",
    },
    "Debug": {
        "Context": "Logs information about the current execution context.",
        "Format": "Logs a value using the specified format.",
        "Variables": "Logs the current variable values.",
    },
    "DetectorState": {
        "Count": "Reads the number of players or objects inside the detector.",
        "IsOccupied": "Checks whether at least one target is inside the detector.",
    },
    "QueryPlayers": {
        "AlivePlayers": "Collects references to players who are alive.",
        "AllPlayers": "Collects references to all players in the session.",
        "PlayersInTeam": "Collects references to players on the specified team.",
    },
    "QueryEntities": {
        "AllEntities": "Collects references to objects in the current scene.",
        "EntitiesByTag": "Collects objects with the specified tag.",
        "EntitiesByType": "Collects objects of the specified type.",
        "EntitiesInArea": "Collects objects within a circle or rectangle.",
        "NpcByUID": "Finds NPCs by map UID and returns an array of matches.",
        "PropsByTag": "Collects references to props with the specified tag.",
        "PropsByType": "Collects references to props of the specified type.",
        "PropsByUID": "Finds props by UID and returns an array of matches.",
    },
    "QueryFilter": {
        "OwnedBy": "Keeps only objects owned by the specified player.",
        "State": "Keeps only objects in the specified state.",
        "Tag": "Keeps only objects with the specified tag.",
        "Team": "Keeps only objects on the specified team.",
        "Type": "Keeps only objects of the specified type.",
        "WithinBox": "Keeps only objects within the specified rectangle.",
        "WithinRadius": "Keeps only objects within the specified radius.",
    },
    "EventControl": {
        "Cancel": "Cancels the current Before event.",
        "SetAmount": "Replaces the damage amount in a before.damage handler.",
        "SetPosition": "Replaces the spawn position in a before.respawn handler.",
    },
    "EntityAction": {
        "Spawn": "Creates an object from a declared template and returns its reference.",
        "Clone": "Clones an object at the given position and returns a reference to the copy.",
        "Activate": "Activates the game object.",
        "Deactivate": "Deactivates the game object.",
        "AddTag": "Adds a tag to the object.",
        "RemoveTag": "Removes a tag from the object.",
        "Damage": "Reduces the target's health.",
        "Heal": "Restores the target's health.",
        "Destroy": "Removes an object created by the logic system.",
    },
    "NpcAction": {
        "SetTarget": "Sets the NPC's target.",
        "ClearTarget": "Clears the NPC's target.",
        "SetAIEnabled": "Enables or disables the NPC's AI.",
        "SetTeam": "Changes the NPC's team.",
        "SetAggression": "Enables or disables aggressive behavior for the NPC.",
        "MoveTo": "Moves the NPC toward a position using direct movement.",
        "MoveToWithAI": "Moves the NPC toward a position using AI movement.",
        "StopMoving": "Stops the NPC's current movement command.",
        "SetWeapon": "Changes the NPC's weapon.",
        "SetFacingDirection": "Sets the direction the NPC faces.",
        "LookAt": "Locks the NPC's gaze on a world position and turns the NPC toward it.",
        "LookAtAngle": "Locks the NPC's gaze at a world angle and turns the NPC toward it.",
        "LookAtSmooth": "Smoothly turns the NPC's gaze toward a world position and keeps following it.",
        "LookAtAngleSmooth": "Smoothly turns the NPC's gaze to a world angle and holds it there.",
        "LookUnlock": "Returns control of the NPC's gaze and facing to its normal behavior.",
    },
    "PhysicsAction": {
        "ApplyForce": "Applies force to a physics body.",
        "ApplyImpulse": "Applies an instantaneous impulse to a physics body.",
        "ApplyTorque": "Applies torque to a physics body.",
        "Attach": "Attaches a physics body to the specified target.",
        "Detach": "Detaches the physics body.",
        "WatchCollisions": "Enables or disables collision tracking for the body.",
    },
    "PlayerAction": {
        "Damage": "Deals damage to the specified player.",
        "Heal": "Restores the player's health.",
        "Kill": "Kills the specified player's character.",
        "GiveWeapon": "Gives the specified weapon to the player.",
        "RemoveWeapon": "Removes the specified weapon from the player's inventory.",
        "ClearInventory": "Clears the player's inventory.",
        "EquipWeapon": "Equips the specified weapon for the player.",
        "SetAmmo": "Sets the ammunition count for the specified weapon.",
        "SetLoadout": "Sets the player's loadout from an array.",
        "SetHealth": "Sets the player's health.",
        "ApplyImpulse": "Applies an impulse to the player's body.",
        "ExitVehicle": "Makes the player leave their vehicle.",
        "ChangeSpecies": "Changes the player's character species.",
        "Respawn": "Respawns the player at the specified or default position.",
        "ChangeTeam": "Moves the player to another team.",
        "GiveItem": "Gives the player the specified quantity of items.",
        "RemoveItem": "Removes the specified quantity of items from the player.",
        "SetConsciousness": "Sets the character's conscious state.",
        "ForceRelease": "Makes the player release the object or character they are holding.",
        "SetLives": "Sets the player's remaining lives.",
        "SetModifier": "Changes a specific gameplay modifier for the player.",
        "DamageBodyPart": "Deals damage to the specified body part.",
        "RestoreBody": "Restores the player's character body.",
        "SetObserver": "Changes the player's observer mode.",
    },
    "PropAction": {
        "Activate": "Sends an activation ID to the selected prop.",
        "SetEnabled": "Enables or disables the selected prop.",
        "SetMessage": "Replaces the text on a prop that supports messages.",
    },
    "Camera": {
        "FollowEntity": "Makes the recipient's camera follow an object.",
        "Reset": "Returns the game camera to its normal controls.",
        "SetPosition": "Moves the recipient's camera to a world position.",
        "SetZoom": "Sets the recipient's camera zoom.",
        "Shake": "Shakes the camera for the specified duration.",
        "SmoothPosition": "Moves the recipient's camera smoothly to the specified position.",
        "SmoothReset": "Returns the camera smoothly to its normal controls.",
        "SmoothZoom": "Changes the recipient's camera zoom smoothly.",
    },
    "Hud": {
        "Create": "Creates a HUD element with the specified ID and audience.",
        "Update": "Updates the content and appearance of an existing HUD element.",
        "Show": "Shows an existing HUD element.",
        "Hide": "Hides an existing HUD element.",
        "Destroy": "Removes the HUD element with the specified ID.",
        "Open UI": "Opens the custom user interface for the selected audience.",
        "Close UI": "Closes the custom user interface for the selected audience.",
    },
    "Sound": {
        "Play": "Starts playing a supported sound.",
        "SetVolume": "Changes the volume of the sound with the specified ID.",
        "SetPitch": "Changes the pitch of the sound with the specified ID.",
        "Stop": "Stops the sound with the specified ID.",
    },
    "Effect": {
        "Create": "Starts a supported particle effect at the specified position.",
        "Destroy": "Removes a running effect by ID.",
    },
}


PROPERTY_DETAILS = {
    "Health": "the current health", "MaxHealth": "the maximum health",
    "IsAlive": "whether the target is alive", "IsConscious": "whether the target is conscious",
    "IsObserver": "whether observer mode is active", "Position": "the position in world coordinates",
    "Velocity": "the linear velocity", "Rotation": "the rotation angle",
    "AngularVelocity": "the angular velocity", "Mass": "the mass of the physics body",
    "GravityScale": "the gravity scale of the physics body", "Friction": "the friction coefficient",
    "Bounciness": "the bounce coefficient", "PhysicsEnabled": "whether physics simulation is enabled for the body",
    "IsGrounded": "whether the character is grounded", "IsInVehicle": "whether the character is in a vehicle",
    "CurrentVehicle": "the reference to the current vehicle", "Team": "the team", "Name": "the target's name",
    "Species": "the character species", "FacingDirection": "the direction the character faces",
    "AimPosition": "the aim position", "AimDirection": "the aim direction",
    "CurrentWeapon": "the current weapon", "MagazineAmmo": "the ammunition count in the current magazine",
    "Inventory": "the inventory and equipment", "Tags": "the object's tags",
    "IsGrabbed": "whether the target is grabbed", "GrabbedBy": "the reference to whoever grabbed the target",
    "IsCarried": "whether the target is being carried", "Carrier": "the reference to whoever is carrying the target",
    "Kills": "the number of kills", "Deaths": "the number of deaths", "Headshots": "the number of headshots",
    "LivesRemaining": "the remaining lives", "SpeedMultiplier": "the movement speed multiplier",
    "JumpMultiplier": "the jump multiplier", "GravityMultiplier": "the player's gravity multiplier",
    "DamageMultiplier": "the outgoing damage multiplier",
    "DamageReceivedMultiplier": "the incoming damage multiplier",
    "InputEnabled": "whether player input is enabled", "Invulnerable": "whether the player is invulnerable",
    "Scale": "the object's scale", "Color": "the object's color", "Opacity": "the object's opacity",
    "Visible": "the object's visibility", "CollisionEnabled": "whether collisions are enabled for the object",
    "Enabled": "whether the object is enabled", "ObjectType": "the object's game type",
    "UID": "the object's map UID", "MessageText": "the text of the message prop",
    "InfoScreenText": "the text displayed by an Info Screen",
}
PROPERTY_TARGETS = {
    **dict.fromkeys(("IsObserver", "Inventory", "IsGrabbed", "GrabbedBy", "IsCarried", "Carrier",
                     "Kills", "Deaths", "Headshots", "LivesRemaining", "SpeedMultiplier", "JumpMultiplier",
                     "GravityMultiplier", "DamageMultiplier", "DamageReceivedMultiplier", "InputEnabled",
                     "Invulnerable"), "Available for PlayerRef."),
    **dict.fromkeys(("UID", "MessageText", "InfoScreenText"), "Available for PropRef."),
    **dict.fromkeys(("MaxHealth", "IsAlive", "IsConscious", "IsGrounded", "IsInVehicle", "CurrentVehicle",
                     "Team", "Species", "FacingDirection", "AimPosition", "AimDirection",
                     "CurrentWeapon", "MagazineAmmo"), "Available for a player or character body."),
    **dict.fromkeys(("Velocity", "AngularVelocity", "Mass", "GravityScale", "Friction", "Bounciness",
                     "PhysicsEnabled", "CollisionEnabled"), "Requires a target with a physics body."),
}


def describe(summary, kind="", operation="", /, *, returns="", note="", section="", **params):
    return Doc(summary, tuple(params.items()), returns, kind, operation, note, section)


VARIABLE_DOC = describe(
    "Declares a typed game variable with an initial value.", "Variable",
    initial=PARAMETERS["initial"], scope=PARAMETERS["scope"], type=PARAMETERS["type"],
    returns="A compiled variable, or storage indexed by owner.",
    note="The map scope persists across rounds. The round scope resets on a new round. "
         "The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. "
         "The player scope survives respawns. The entity scope lasts until the object is destroyed. "
         "Index a variable by its owner, for example ``score[player] += 1``.",
)


DECORATOR = "Decorator that registers the handler."
REGISTRATION_DOCS = {
    "__init__": describe("Creates an API object for registering map logic."),
    "function": describe(
        "Registers a game function that other handlers can call.", "Function",
        handler="Function declared with def, with parameter and return type annotations.",
        returns="The supplied function.",
    ),
    "entity_template": describe(
        "Declares a template for spawning an NPC or crate.", "EntityTemplate",
        prefab="Name of a supported prefab.", kind="Template kind, npc or crate.",
        team="Default team name.", returns="Template for ``game.entity_spawn(...)``.",
    ),
    "rule": describe(
        "Sets a game rule for the map.", "GameRule",
        name="Rule name from the Game Rule list.",
        value="Rule value. The accepted type and range depend on the rule.",
    ),
    "custom_mode": describe(
        "Configures built-in round mechanics for a custom game mode.", "CustomGameMode",
        disable_auto_restart="Disable automatic round restart.",
        disable_gun_game="Disable the built-in Gun Game mode.",
        disable_prop_hunt="Disable the built-in Prop Hunt mode.",
        disable_scoring="Disable default scoring.",
        disable_win_conditions="Disable the default win-condition checks.",
    ),
    "timer": describe(
        "Declares a map timer that can be started with start_timer.", "Timer",
        name="Unique timer name.",
        seconds="Duration from 0 to 86,400 game seconds, or a zero-argument lambda that computes the duration.",
    ),
    "on_timer": describe(
        "Registers a handler for a timer tick or completion.", "Timer",
        name="Name of the declared timer.", when="Use tick for a logic tick or finished for completion.",
        returns=DECORATOR,
    ),
    "on": describe(
        "Subscribes a function to a built-in or custom event.", section="events",
        event="Use start, load, a built-in event name such as player.died or before.damage, "
              "or a custom event name.",
        returns=DECORATOR,
        note="Built-in event handlers receive values by parameter name. "
             "Custom event arguments are passed in the order supplied to emit.",
    ),
    "on_signal": describe(
        "Subscribes a function to a legacy logic signal.", "OnSignal",
        signal=PARAMETERS["signal"],
        mode="Use rising_edge, falling_edge, any_change, or every_high_tick.", returns=DECORATOR,
    ),
    "on_detector": describe(
        "Subscribes a function to entry into or exit from a detector area.", "DetectorEvent",
        detector=PARAMETERS["detector"], when="Use enter or leave.", returns=DECORATOR,
        note="The handler can receive player, entity, count, and occupied.",
    ),
    "on_hud": describe(
        "Subscribes a function to a HUD element click.", "HudEvent",
        element="HUD element ID.", returns=DECORATOR,
        note="The handler can receive player and element.",
    ),
    "on_input": describe(
        "Creates a custom input action and binds it to a handler.", "CustomInput",
        action="Nonnegative action ID.", key="Primary key.",
        mode="Use pressed, released, held, or axis.", negative="Second key for axis mode. It must differ from key.",
        returns=DECORATOR, note="The handler can receive player, action, and value.",
    ),
    "on_interact": describe(
        "Creates a world interaction point and binds it to a handler.", "Interaction",
        prompt="Prompt text shown to the player.", position="World coordinate pair (x, y).",
        radius="Interaction radius from 0.1 to 32 world units.",
        cooldown="Reuse delay from 0 to 3,600 seconds. Use -1 for a one-time interaction.",
        team="Team allowed to interact. Use an empty string to allow all teams.",
        condition="Boolean, map expression, or lambda evaluated before the interaction.",
        enabled="Whether the interaction is enabled.", visible="Whether to show the prompt.", returns=DECORATOR,
    ),
    "on_addon": describe(
        "Subscribes a function to an event from an installed add-on.", "AddonEvent",
        addon="Registered add-on event ID.",
        arguments="Number of event arguments, from 0 to 3.", returns=DECORATOR,
    ),
    "on_change": describe(
        "Subscribes a function to changes in a game variable.", "VariableEvent",
        variable="Name of a declared variable.", scope=PARAMETERS["scope"], returns=DECORATOR,
        note="The handler can receive name, previous, and current. Player and entity scopes also provide the owner.",
    ),
}


SPECIAL_DOCS = {
    "variable": VARIABLE_DOC,
    "action": describe(
        "Inserts a logic prop with the specified type and fields.", section="control-flow",
        prop="Prop type key, for example PlayerAction.", fields=PARAMETERS["fields"],
    ),
    "debug": describe("Writes a value to the log and debug screen.", "Debug", "Value",
                      value="Value to display."),
    "sleep": describe(
        "Pauses the current chain for the specified game time.", "Sleep",
        seconds="Duration from 0 to 86,400 game seconds.",
    ),
    "emit": describe(
        "Emits a custom map event.", "EmitEvent",
        event="Custom event name.", values="Positional arguments for the event handler.",
    ),
    "emit_signal": describe(
        "Sends a pulse to a legacy logic channel.", "EmitSignal", signal=PARAMETERS["signal"],
    ),
    "runtime": describe(
        "Reads a special operand from the current prop's execution context.", section="time-and-execution",
        operand="Operand name recognized by the compiler and game.",
        returns="Value of the operand in the current context.",
    ),
    "state_in": describe(
        "Accesses game variables in an explicitly specified scope.", "Variable",
        scope=PARAMETERS["scope"], returns="Variable namespace for the selected scope.",
    ),
    "result_of": describe(
        "Reads the value output of a named step in an imported script.", section="values",
        name="Name of the step that produced a value in the current context.",
        returns="Value from the step's output.",
    ),
    "call": describe(
        "Calls a declared game function by name.", "CallFunction",
        name="Function name.", args="Arguments in declaration order.",
    ),
    "say": describe(
        "Displays a spoken line to players in an imported map scene.", section="hud-and-presentation",
        speaker="Speaker name.", message="Message text.", seconds="Display duration in seconds.",
    ),
    "concat": describe(
        "Concatenates two strings.", "String", "Concat",
        left="Initial string.", right="String to append.", returns="Combined string.",
    ),
    "format_text": describe(
        "Substitutes values into a format string.", "String", "Format",
        pattern=PARAMETERS["pattern"], values="Values for the positional placeholders.",
        returns="Formatted string.",
    ),
    "contains_text": describe(
        "Checks whether a string contains a substring.", "String", "Contains", text=PARAMETERS["text"],
        value="Substring to find.", returns="True if the substring is present.",
    ),
    "starts_with": describe(
        "Checks the beginning of a string.", "String", "StartsWith", text=PARAMETERS["text"],
        prefix="Prefix to look for.", returns="True if the string starts with the prefix.",
    ),
    "ends_with": describe(
        "Checks the end of a string.", "String", "EndsWith", text=PARAMETERS["text"],
        suffix="Suffix to look for.", returns="True if the string ends with the suffix.",
    ),
    "start_timer": describe(
        "Starts the timer from its full duration.", "Timer", "Start", timer="Name of the declared timer.",
    ),
    "stop_timer": describe(
        "Stops the timer and preserves its remaining time.", "Timer", "Stop", timer="Name of the declared timer.",
    ),
    "reset_timer": describe(
        "Restarts a running timer or clears a stopped timer.", "Timer", "Reset",
        timer="Name of the declared timer.",
    ),
    "timer_remaining": describe(
        "Reads the remaining time on the timer.", "Timer", timer="Name of the declared timer.",
        returns="Remaining time in game seconds.",
    ),
    "wait_event": describe(
        "Pauses the chain until a custom event arrives or the timeout expires.", "WaitEvent",
        event="Name of the custom event to wait for.",
        timeout=PARAMETERS["timeout"], on_timeout=PARAMETERS["on_timeout"],
    ),
    "sequence": describe(
        "Runs branches in the given order, waiting for each to finish.", "Sequence",
        callbacks="Zero-argument game functions to run in order.",
    ),
    "raycast": describe(
        "Checks for the first collision along a ray.", "Raycast",
        **{name: PARAMETERS[name] for name in ("origin", "direction", "distance", "layers")},
        returns="Result containing hit, entity, point, normal, and distance.",
    ),
    "toggle": describe(
        "Inverts a Boolean game variable.", "ModifyVariable", "Toggle", variable=PARAMETERS["variable"],
    ),
    "reset": describe(
        "Resets a game variable to its initial value.", "ModifyVariable", "Reset",
        variable=PARAMETERS["variable"],
    ),
    "set_min": describe(
        "Stores the smaller of the current and supplied values.", "ModifyVariable", "Min",
        variable=PARAMETERS["variable"], value="Number to compare with the current value.",
    ),
    "set_max": describe(
        "Stores the larger of the current and supplied values.", "ModifyVariable", "Max",
        variable=PARAMETERS["variable"], value="Number to compare with the current value.",
    ),
    "compare_and_set": describe(
        "Writes a new value only if the current value matches the expected one.", "ModifyVariable", "CompareExchange",
        **{name: PARAMETERS[name] for name in ("variable", "expected", "replacement")},
        returns="True if the comparison matched and the value was written.",
        note="Both expected and replacement must have the same game type as the variable.",
    ),
    "hud": describe(
        "Selects a HUD element to operate on.", "Hud",
        widget=PARAMETERS["widget"], returns="Object with methods for controlling the selected element.",
    ),
    "sound": describe(
        "Selects a sound ID for playback and control.", "Sound",
        sound=PARAMETERS["sound"], returns="Object with methods for controlling the selected sound.",
    ),
    "effect": describe(
        "Selects a particle effect ID to create or remove.", "Effect",
        effect=PARAMETERS["effect"], returns="Object with methods for controlling the selected effect.",
    ),
    "message": describe(
        "Selects a Message prop by its activation ID.", section="hud-and-presentation",
        message_id="Nonnegative literal activation ID.",
        returns="Message handle with a send method.",
        note="The compiler reuses the matching Message prop or creates one on the first send.",
    ),
}

MESSAGE_SEND_DOC = describe(
    "Updates the selected Message prop's text and sends it.", section="hud-and-presentation",
    text="System message text. It can be computed at runtime.",
    display="Literal display mode. Use Chat for system chat or Screen for a timed screen message.",
    note="All sends using the same ID in a map must use the same display mode.",
)


FIELD_DETAILS = {
    "PlayerAction": {
        "Damage": ("Amount of damage to deal.",),
        "Heal": ("Amount of health to restore.",),
        "GiveWeapon": ("Name of the weapon to give.",),
        "RemoveWeapon": ("Name of the weapon to remove.",),
        "EquipWeapon": ("Name of the weapon to equip.",),
        "SetAmmo": ("Weapon name.", "Amount of ammunition."),
        "SetLoadout": ("Loadout for the player.",),
        "SetHealth": ("New health value.",),
        "ApplyImpulse": ("Impulse vector to apply to the body.",),
        "ChangeSpecies": ("Name of the new character species.",),
        "Respawn": ("Respawn position. None uses the game's default. Available in multiplayer.",),
        "ChangeTeam": (PARAMETERS["team"],),
        "GiveItem": ("Name of the item to give.", "Item quantity."),
        "RemoveItem": ("Name of the item to remove.", "Item quantity."),
        "SetConsciousness": ("True restores consciousness. False makes the character unconscious.",),
        "SetLives": ("Number of remaining lives. Available in multiplayer.",),
        "SetModifier": ("Player modifier name, for example SpeedMultiplier.", "New modifier value."),
        "DamageBodyPart": ("Body part name or numeric ID.", "Amount of damage to deal."),
        "SetObserver": ("True enables observer mode. False disables it.",),
    },
    "NpcAction": {
        "SetTarget": ("Reference to the NPC's new target.",),
        "SetAIEnabled": ("Whether to enable the NPC's AI.",),
        "SetTeam": (PARAMETERS["team"],),
        "SetAggression": ("Whether to enable aggressive behavior for the NPC.",),
        "MoveTo": (PARAMETERS["position"],),
        "MoveToWithAI": (PARAMETERS["position"],),
        "SetWeapon": ("Name of the NPC's weapon.",),
        "SetFacingDirection": ("Facing direction. Use -1 for left or 1 for right.",),
        "LookAt": ("World position to follow. A variable or value reference updates each logic tick.",),
        "LookAtAngle": ("World angle in degrees. Use 0 for right, 90 for up, and 180 for left.",),
        "LookAtSmooth": ("World position to follow. A variable or value reference updates each logic tick.",),
        "LookAtAngleSmooth": ("World angle in degrees. Use 0 for right, 90 for up, and 180 for left.",),
    },
    "EntityAction": {
        "Spawn": (PARAMETERS["position"],),
        "Clone": (PARAMETERS["position"],),
        "AddTag": (PARAMETERS["tag"],),
        "RemoveTag": (PARAMETERS["tag"],),
        "Damage": ("Amount of damage to deal.",),
        "Heal": ("Amount of health to restore.",),
    },
    "PropAction": {
        "Activate": ("Integer prop activation ID.",),
        "SetEnabled": ("Whether to enable the prop.",),
        "SetMessage": ("New message text.",),
    },
    "PhysicsAction": {
        "ApplyForce": ("Force vector to apply.",),
        "ApplyImpulse": ("Impulse vector to apply.",),
        "ApplyTorque": ("Amount of torque.",),
        "Attach": ("Reference to the other body. None attaches this body to the world.",),
        "WatchCollisions": ("Whether to track collisions.",),
    },
    "Camera": {
        "SetPosition": (PARAMETERS["position"],),
        "FollowEntity": ("Reference to the object the camera should follow.",),
        "SetZoom": (PARAMETERS["zoom"],),
        "Shake": (PARAMETERS["strength"], PARAMETERS["duration"]),
        "SmoothPosition": (PARAMETERS["position"],),
        "SmoothZoom": (PARAMETERS["zoom"],),
    },
    "Hud": {
        "Create": ("Element content. Its meaning depends on the HUD element kind.",),
        "Update": ("New element content. Its meaning depends on the HUD element kind.",),
    },
    "Sound": {
        "Play": ("Sound source position in world coordinates for 3D mode.",),
    },
    "Effect": {
        "Create": (PARAMETERS["position"], "Effect lifetime in seconds."),
    },
}

OPTION_DETAILS = {
    "kind": "HUD element kind, for example Text or Button.",
    "audience": "HUD audience, for example All, Player, or Team.",
    "anchor": "Screen anchor for the HUD element, for example TopLeft.",
    "position": "HUD element offset from its anchor.",
    "size": "Width and height.",
    "color": "HUD element color.",
    "opacity": "HUD element opacity from 0 to 1.",
    "font_size": "HUD text size.",
    "mode": "Playback mode, 2D or 3D.",
}

OPERATION_PARAMETERS = {
    "debug_format": {"format": "Format used to log the value."},
    "entity_clone": {"entity": "Reference to the object to copy."},
    "filter_state": {"state": "State to filter targets by."},
    "filter_type": {"type": "Game type to filter targets by."},
    "filter_within_box": {"size": "Rectangle dimensions in world units."},
    "filter_within_radius": {"radius": "Circle radius in world units."},
    "query_entities_by_type": {"type": "Game type of the objects to find."},
    "query_props_by_type": {"type": "Map prop type to find."},
    "text_join": {"collection": "Array of strings to join."},
    "text_replace": {"replacement": "Text to substitute for each match."},
}

PROPERTY_SET_VALUES = {
    **{name: "Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero."
       for name in ("SpeedMultiplier", "JumpMultiplier", "GravityMultiplier",
                    "DamageMultiplier", "DamageReceivedMultiplier")},
    "InputEnabled": "True enables player input. False disables it.",
    "Invulnerable": "True grants invulnerability. False removes it.",
}


def summary_for(kind, operation, modifier=None):
    if kind == "SetProperty" or modifier:
        return f"Sets {PROPERTY_DETAILS[modifier or operation]}."
    if operation and kind != "TeleportPlayer":
        return OPERATIONS_TEXT[kind][operation]
    return SUMMARIES[kind]


def field_detail(kind, operation, field, label):
    if field == "attribution":
        return "Optional information about the source of damage or death."
    if field == "a":
        if kind == "GameAction" and operation in {"SetScore", "AddScore"}:
            return PARAMETERS["player"]
        if kind == "GameAction" and operation == "SetWinner":
            return "Winner as a player, array of winners, team name, or None."
        if kind == "GameAction" and operation == "ChangeMap":
            return "Name of the map to load."
        if kind == "PhysicsAction":
            return "Reference to an object with a physics body."
        if kind == "EntityAction":
            return PARAMETERS["template"] if operation == "Spawn" else "Reference to the target object."
        if kind == "Sound" and operation in {"SetPitch", "SetVolume"}:
            return "New volume." if operation == "SetVolume" else "New pitch factor."
        if kind == "Hud" and operation in {"Create", "Update", "Open UI", "Close UI"}:
            return "Audience target. Use a player reference, team name, or None as appropriate for audience."
        if kind == "Camera":
            return "Player to receive the command. None sends the command to everyone."
        if kind == "EventControl" and operation in {"SetAmount", "SetPosition"}:
            return "New event amount." if operation == "SetAmount" else PARAMETERS["position"]
        if kind == "Effect" and operation == "Create":
            return "Recipient of the effect, if specified."
    if field in {"b", "c"}:
        if kind == "SetProperty" and field == "b":
            return PROPERTY_SET_VALUES.get(operation, f"New value for the {operation} property.")
        if kind == "GameAction" and operation in {"SetScore", "AddScore"} and field == "b":
            return "Number of points."
        details = FIELD_DETAILS.get(kind, {}).get(operation, ())
        index = 0 if field == "b" else 1
        if index < len(details):
            return details[index]
    if label in {"arg1", "arg2", "arg3", "extra_value", "value", "volume", "content", "recipient"}:
        if kind in NAMED_ACTION_KINDS:
            return "Extra prop field. Usually left empty for this operation."
    return PARAMETERS.get(label, f"Value of the {label} field for this operation.")


NAMED_ACTION_KINDS = {kind for kind, _ in NAMED_ACTIONS.values()}


def operation_result(kind, operation, result, raw_result=None):
    if kind == "Array" and operation == "IndexOf":
        return "Index of the first match, or -1 if the item is absent."
    if kind == "Dictionary" and operation == "GetOrDefault":
        return "Value for the key, or default if the entry is absent."
    if kind in {"QueryFilter", "Overlap"} or (kind == "QueryEntities" and operation == "EntitiesInArea"):
        return "Array of game references to matching targets."
    if kind == "QueryPlayers":
        return "Array of PlayerRef values."
    if kind == "QueryNpcs" or (kind == "QueryEntities" and operation == "NpcByUID"):
        return "Array of NpcRef values."
    if kind == "QueryEntities":
        return "Array of PropRef values." if operation.startswith("Props") else "Array of EntityRef values."
    return VALUE_RESULTS.get(result or GAME_VALUE_RESULTS.get(raw_result, raw_result),
                             VALUE_RESULTS["Any" if raw_result else "None"])


def api_doc(name, result=None):
    if name in SPECIAL_DOCS:
        return SPECIAL_DOCS[name]
    if name in REGISTRATION_DOCS:
        return REGISTRATION_DOCS[name]
    spec = OPERATIONS.get(name)
    if spec:
        kind, operation = spec.kind, spec.operation
        overrides = OPERATION_PARAMETERS.get(name, {})
        labels = [*spec.fields, *(label for label, _ in spec.options)]
        params = [(label, overrides.get(label, PARAMETERS.get(label, f"Value for the {label} parameter.")))
                  for label in labels]
    else:
        kind, operation = NAMED_ACTIONS[name]
        labels = field_map(kind, name)
        params = [(labels[field], field_detail(kind, operation, field, labels[field])) for field in "abc"]
    if kind in ALTERNATE_ACTIONS:
        callback = "on_timeout" if kind == "WaitUntil" else "on_error"
        params.append((callback, PARAMETERS[callback]))
    params.append(("fields", PARAMETERS["fields"]))
    note = ("Use in a before.* event handler." if kind == "EventControl" else "")
    return Doc(summary_for(kind, operation), tuple(params),
               operation_result(kind, operation, result, spec.result if spec else None),
               kind, operation or "", note)


def receiver_doc(spec, fields, result):
    kind, operation = spec.kind, spec.operation
    params = []
    for label, field in fields:
        if spec.modifier:
            detail = PROPERTY_SET_VALUES[spec.modifier]
        else:
            detail = field_detail(kind, operation, field, label)
        params.append((label, detail))
    for label, _ in spec.options:
        detail = OPTION_DETAILS.get(label) if kind in {"Hud", "Sound"} else None
        params.append((label, detail or PARAMETERS[label]))
    if kind in ALTERNATE_ACTIONS:
        params.append(("on_error", PARAMETERS["on_error"]))
    prop_operation = f"{operation} / {spec.modifier}" if spec.modifier else operation
    return Doc(summary_for(kind, operation, spec.modifier), tuple(params),
               operation_result(kind, operation, result), kind, prop_operation)


def property_doc(method):
    prop = PROPERTY_GETTERS[method]
    return describe(f"Reads {PROPERTY_DETAILS[prop]}.", "GameProperty", prop,
                    returns=f"Value of the {prop} property, of type {GAME_PROPERTY_TYPES[prop]}.",
                    note=PROPERTY_TARGETS.get(prop, ""))


COMPACT_OPERATIONS = {
    name: (kind, operation)
    for kind, descriptions in (OPERATIONS_TEXT | {"SetProperty": PROPERTY_SET_VALUES}).items()
    for operation in descriptions
    for name in (operation_method(kind, operation), operation_method(kind, operation, legacy=True))
    if name
} | NAMED_ACTIONS


def compact_doc(name):
    kind, operation = COMPACT_OPERATIONS[name]
    labels = field_map(kind, name)
    if kind == "QueryEntities":
        inputs = {
            "EntitiesByType": ("Game object type.",), "EntitiesByTag": (PARAMETERS["tag"],),
            "EntitiesInArea": (PARAMETERS["center"], PARAMETERS["area"]),
            "PropsByType": ("Map prop type.",), "PropsByUID": (PARAMETERS["uid"],),
            "PropsByTag": (PARAMETERS["tag"],), "NpcByUID": (PARAMETERS["uid"],),
        }.get(operation, ())
    elif kind == "QueryPlayers" and operation == "PlayersInTeam":
        inputs = (PARAMETERS["team"],)
    elif kind == "EntityAction" and operation in {"Spawn", "Clone"}:
        inputs = (field_detail(kind, operation, "a", labels["a"]), PARAMETERS["position"])
    else:
        inputs = ()
    details = " ".join(f"``{labels[field]}`` — {detail}" for field, detail in zip("abc", inputs))
    result = operation_result(kind, operation, None) if kind in {"QueryEntities", "QueryPlayers"} else ""
    return describe(
        summary_for(kind, operation), kind, operation, returns=result,
        alias="Source node name when configuring the map. Inside @game.control, supply the fields directly.",
        next_step="Name of the continuation route if the prop has that output.",
        otherwise="Name of the alternate route if the prop has that output.",
        fields=details or "Keyword fields for the prop in the imported script.",
        note="Availability in an imported script depends on the map layout.",
    )
