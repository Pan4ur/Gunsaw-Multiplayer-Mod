from .map_project import NAMED_ACTIONS
from .script_operations import OPERATIONS

REFERENCE_TYPES = ("PlayerRef", "NpcRef", "EntityRef", "PropRef", "Vector2", "Color", "ExecutionRef")
FLOW_METHODS = {
    "start_timer", "stop_timer", "reset_timer", "timer_remaining", "wait_event", "sequence", "raycast",
}
MUTATION_METHODS = {"toggle", "reset", "set_min", "set_max", "compare_and_set"}
COMMON_HELPERS = {"debug", "sleep", "emit", "emit_signal", "action"}
EXPRESSION_HELPERS = {
    "runtime", "state_in", "result_of", "call", "say", "concat", "format_text",
    "contains_text", "starts_with", "ends_with", "get_property", "is_valid",
}
SCRIPT_HELPERS = set(OPERATIONS) | FLOW_METHODS | MUTATION_METHODS | COMMON_HELPERS | EXPRESSION_HELPERS
GAME_METHODS = set(NAMED_ACTIONS) | set(OPERATIONS) | FLOW_METHODS | MUTATION_METHODS | COMMON_HELPERS | {
    "hud", "sound", "effect", "message",
}
