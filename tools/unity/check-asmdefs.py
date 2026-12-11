#!/usr/bin/env python3
"""Checks that every Unity assembly (asmdef) references the Strand assemblies whose namespaces it uses.

Unity asmdef references are not transitive: an editor assembly that uses Strand.Modules.Stats must
reference HelixStudios.Strand.Stats itself, even when it references Melee, which references Stats.
A plain .NET build does not catch that (project references are transitive there), so this script
reads the sources: for each .cs file it finds the Strand namespaces named in `using` lines and in
qualified names (Strand.Modules.Stats.StrandStats), and reports the ones that no assembly the asmdef
references (or the asmdef itself) declares.

Usage: python3 tools/unity/check-asmdefs.py
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
SEARCH = [ROOT / "engines/unity", ROOT / "modules", ROOT / "tools/unity/devtools"]

NAMESPACE = re.compile(r"^\s*namespace\s+([\w.]+)", re.M)
USING = re.compile(r"^\s*using\s+(?:static\s+)?(?:\w+\s*=\s*)?(Strand(?:\.\w+)*)\s*;", re.M)
QUALIFIED = re.compile(r"(?<![\w.])(?:global::)?(Strand(?:\.[A-Za-z_]\w*)+)")
COMMENT = re.compile(r"//[^\n]*|/\*.*?\*/", re.S)
STRING = re.compile(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"')


def asmdefs():
    found = {}
    for base in SEARCH:
        for path in base.rglob("*.asmdef"):
            if "/Library/" in path.as_posix() or "/node_modules/" in path.as_posix():
                continue
            data = json.loads(path.read_text(encoding="utf-8-sig"))
            found[data["name"]] = (path.parent, data)
    return found


def sources(folder, others):
    """The .cs files of an asmdef folder, without the folders of nested asmdefs."""
    nested = [o for o in others if o != folder and folder in o.parents]
    for path in folder.rglob("*.cs"):
        if any(n in path.parents for n in nested):
            continue
        yield path


def main():
    defs = asmdefs()
    folders = [d for d, _ in defs.values()]
    files = {name: list(sources(folder, folders)) for name, (folder, _) in defs.items()}
    declared = {}  # namespace -> assemblies that declare it
    texts = {}
    for name, paths in files.items():
        for path in paths:
            text = STRING.sub('""', COMMENT.sub("", path.read_text(encoding="utf-8-sig")))
            texts[path] = text
            for ns in NAMESPACE.findall(text):
                declared.setdefault(ns, set()).add(name)

    def owner(dotted):
        """The longest declared namespace that dotted starts with."""
        parts = dotted.split(".")
        for n in range(len(parts), 0, -1):
            ns = ".".join(parts[:n])
            if ns in declared:
                return ns
        return None

    problems = []
    for name, paths in files.items():
        refs = set(defs[name][1].get("references", [])) | {name}
        for path in paths:
            text = texts[path]
            own = set(NAMESPACE.findall(text))
            seen = set()
            for dotted in USING.findall(text) + QUALIFIED.findall(text):
                ns = owner(dotted)
                if ns is None or ns in seen:
                    continue
                seen.add(ns)
                # A file inside namespace A.B can name A.B.C as C.X, but that is still A.B.C: checked above.
                if declared[ns] & refs:
                    continue
                # Namespaces enclosing the file's own namespace resolve to the file's assembly first.
                if any(o == ns or o.startswith(ns + ".") for o in own) and name in declared.get(ns, set()):
                    continue
                problems.append(f"{path.relative_to(ROOT)}: uses {ns} ({', '.join(sorted(declared[ns]))}) "
                                f"but {name} does not reference it")
    for p in problems:
        print(p)
    print(f"{len(defs)} asmdefs, {sum(len(p) for p in files.values())} files: "
          + ("ok" if not problems else f"{len(problems)} missing references"))
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
