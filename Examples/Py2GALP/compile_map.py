import argparse
import linecache
import runpy
import sys
from contextlib import contextmanager
from importlib import import_module
from pathlib import Path
from threading import RLock

if __name__ == "__main__" and not __package__:
    package_dir = Path(__file__).resolve().parent
    sys.path.insert(0, str(package_dir.parent))
    sys.exit(import_module(f"{package_dir.name}.compile_map").main())

from . import galp, gunsaw, map_project
from .galp import Map, encode_map, write_output
from .gunsaw import Game


LEGACY_IMPORTS = {"galp": galp, "gunsaw": gunsaw, "map_project": map_project}
_source_lock = RLock()


@contextmanager
def _source_path(path):
    with _source_lock:
        previous = {name: sys.modules[name] for name in LEGACY_IMPORTS if name in sys.modules}
        sys.modules.update(LEGACY_IMPORTS)
        directory = str(path.resolve().parent)
        sys.path.insert(0, directory)
        try:
            yield
        finally:
            sys.path.remove(directory)
            for name in LEGACY_IMPORTS:
                if name in previous:
                    sys.modules[name] = previous[name]
                else:
                    sys.modules.pop(name, None)


def _build(namespace, path):
    build = namespace.get("build")
    games = {value for value in namespace.values() if isinstance(value, Game)}
    if len(games) > 1:
        raise ValueError(f"{path}: define one Game per map")
    if callable(build):
        level = build()
        if not isinstance(level, Map):
            raise ValueError(f"{path}: build() must return a galp.Map")
    elif games:
        level = None
    else:
        raise ValueError(f"{path}: define a Game or build()")
    if games:
        filename = namespace["__file__"]
        linecache.checkcache(filename)
        level = games.pop().compile(level, filename, "".join(linecache.getlines(filename)), namespace)
    return level.export()


def load_source(path):
    with _source_path(path):
        return _build(runpy.run_path(str(path)), path)


def load_text(source, path):
    filename = str(path.resolve())
    namespace = {"__name__": "<run_path>", "__file__": filename, "__package__": ""}
    with _source_path(path):
        previous = linecache.cache.get(filename)
        linecache.cache[filename] = (len(source), None, source.splitlines(keepends=True), filename)
        try:
            exec(compile(source, filename, "exec", dont_inherit=True), namespace)
            return _build(namespace, path)
        finally:
            if previous is None:
                linecache.cache.pop(filename, None)
            else:
                linecache.cache[filename] = previous


def main():
    parser = argparse.ArgumentParser(description="Compile trusted Python map source into a Gunsaw map code.")
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--json", action="store_true", help="write decoded map JSON")
    args = parser.parse_args()
    try:
        level = load_source(args.source)
        write_output(args.source, args.output, encode_map(level, json_output=args.json))
    except (OSError, ValueError, SyntaxError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()

