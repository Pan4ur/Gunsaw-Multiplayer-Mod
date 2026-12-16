import ast
import builtins
import symtable

from .galp import PREFIX, _object
from .script_names import REFERENCE_TYPES, SCRIPT_HELPERS


IMPLICIT = {
    "__builtins__", "__cached__", "__doc__", "__file__", "__loader__", "__name__", "__package__", "__spec__",
}


def unresolved_globals(source):
    root = symtable.symtable(source, "<script>", "exec")
    defined = {symbol.get_name() for symbol in root.get_symbols()
               if symbol.is_assigned() or symbol.is_imported() or symbol.is_namespace()}
    defined |= IMPLICIT | set(vars(builtins))
    scopes = [root]
    missing = set()
    while scopes:
        scope = scopes.pop()
        scopes.extend(scope.get_children())
        missing.update(symbol.get_name() for symbol in scope.get_symbols()
                       if symbol.is_referenced() and symbol.is_global() and symbol.get_name() not in defined)
    return missing, defined


def _function_signatures(tree, layout, missing):
    aliases = {}
    parts = layout["level"]["parts"]
    for name in sorted(missing & layout.get("nodes", {}).keys()):
        part = parts[layout["nodes"][name]]
        payload = _object(part.get("team")) or {}
        if payload.get("type") == PREFIX + "Function":
            aliases[name] = "*args, **kwargs", "object"
    if aliases:
        for node in ast.walk(tree):
            if isinstance(node, ast.FunctionDef) and node.name in aliases:
                returns = ast.unparse(node.returns) if node.returns else "None"
                aliases[node.name] = ast.unparse(node.args), returns
    return aliases


def add_editor_bindings(source, layout):
    missing, defined = unresolved_globals(source)
    tree = ast.parse(source)
    type_names = set(REFERENCE_TYPES)
    helpers = missing & (SCRIPT_HELPERS | type_names)
    for node in ast.walk(tree):
        annotation = (node.returns if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef))
                      else node.annotation if isinstance(node, (ast.arg, ast.AnnAssign)) else None)
        if isinstance(annotation, ast.Constant) and isinstance(annotation.value, str):
            if annotation.value in type_names and annotation.value not in defined:
                helpers.add(annotation.value)
    functions = _function_signatures(tree, layout, missing - helpers)
    routes = (missing - helpers - functions.keys()) & layout.get("routes", {}).keys()
    if not helpers and not routes and not functions:
        return source

    imports = []
    if helpers:
        names = ", ".join(sorted(helpers))
        if len(names) <= 80:
            imports.append(f"from {__package__}.gunsaw import {names}\n")
        else:
            imports.append(f"from {__package__}.gunsaw import (\n")
            imports.extend(f"    {name},\n" for name in sorted(helpers))
            imports.append(")\n")
    if routes or functions:
        checking = "_TYPE_CHECKING"
        while checking in defined:
            checking += "_"
        imports.append(f"from typing import TYPE_CHECKING as {checking}\n")

    rows = source.splitlines(keepends=True)
    start = 0
    for index, statement in enumerate(tree.body):
        if isinstance(statement, (ast.Import, ast.ImportFrom)) or (
            index == 0 and isinstance(statement, ast.Expr) and isinstance(statement.value, ast.Constant)
            and isinstance(statement.value.value, str)
        ):
            start = statement.end_lineno
        else:
            break
    rows[start:start] = imports
    updated = "".join(rows)
    if routes or functions:
        declarations = {name: ("", "None") for name in routes} | functions
        lines = [f"    def {name}({params}) -> {returns}: ..."
                 for name, (params, returns) in sorted(declarations.items())]
        updated = updated.rstrip() + f"\n\n\nif {checking}:\n" + "\n".join(lines) + "\n"
    return updated
