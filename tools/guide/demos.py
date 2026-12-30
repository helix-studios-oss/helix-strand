"""Writes the list of demos, with the steps of their guided tours, from the demo builders and the Guide:
engines/unity/com.helixstudios.strand/Documentation~/demos.md and demos.es.md.

Usage: python3 tools/guide/demos.py
"""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CORE = ROOT / "engines/unity/com.helixstudios.strand"

TEXT = {
    "": {
        "intro": """# Strand demos and guided tours

Every demo is a scene made only with Strand Events. Open one from **Tools > Strand > Demos**, or from the
**Demos** page of the Guide (**Tools > Strand > Guide**), which also has a page for each demo with its
objects and their Events: click one to open the demo with that object selected.

Every demo has a **guided tour** in the Guide (side bar, *Demo tours*). Its steps open the demo, press Play
and select the objects that matter, and they tick themselves as you go. The same steps are below.

**The scenes** live in `Assets/Strand Modules`, one folder per module. Building a demo again replaces its scene, so
copy it before you change it.

**The characters** are one prefab, the project asset with the label `StrandDemoCharacter` (in the sample project, a
wooden mannequin), with one color per role. Without the Character package, or with no asset with that label,
the same demos build with simple shapes and play the same.

**How to read a demo:** open it, press Play, then select an object in the Hierarchy. Its **Strand Event**
components show each Event, and while it plays the running step is highlighted. Global and Local Variables
show their live values.
""",
        "menu": "Menu", "scene": "Scene", "with": "Comes with", "tour": "Guided tour",
    },
    ".es": {
        "intro": """# Demos de Strand y recorridos guiados

Cada demo es una escena hecha solo con Strand Events. Abrilas desde **Tools > Strand > Demos**, o desde la
página **Demos** de la Guía (**Tools > Strand > Guide**), que además tiene una página por demo con sus
objetos y sus Events: hacé click en uno para abrir la demo con ese objeto seleccionado.

Cada demo tiene un **recorrido guiado** en la Guía (barra lateral, *Recorridos por las demos*). Sus pasos
abren la demo, le dan Play y seleccionan los objetos importantes, y se marcan solos a medida que avanzás.
Los mismos pasos están acá abajo.

**Las escenas** están en `Assets/Strand Modules`, una carpeta por módulo. Volver a crear una demo reemplaza su
escena, así que copiala antes de cambiarla.

**Los personajes** son un solo prefab, el asset del proyecto con la etiqueta `StrandDemoCharacter` (en el
proyecto de ejemplo, un maniquí de madera), con un color por rol. Sin el paquete Character, o si ningún asset
tiene esa etiqueta, las mismas demos se arman con formas simples y se juegan igual.

**Cómo leer una demo:** abrila, dale Play y seleccioná un objeto en la Hierarchy. Sus componentes
**Strand Event** muestran cada Event, y mientras corre se resalta el paso que se está ejecutando. Las
Global y Local Variables muestran sus valores en vivo.
""",
        "menu": "Menú", "scene": "Escena", "with": "Viene con", "tour": "Recorrido guiado",
    },
}


def load(path):
    return json.loads(path.read_text(encoding="utf-8"))


def demos():
    # The menu of the demo that comes with the core is in another file.
    basics = re.search(r"\[MenuItem.*Basics.*", (CORE / "Editor/Demos/StrandDemos.cs").read_text(encoding="utf-8")).group(0)
    for path in [*CORE.glob("Editor/Demos/Demo*.cs"), *ROOT.glob("modules/*/unity/Editor/Demo/**/Demo*.cs")]:
        code = path.read_text(encoding="utf-8")
        if "TitleEn" not in code:
            continue
        text = lambda field: json.loads(re.search(field + r' = ("(?:[^"\\]|\\.)*")', code).group(1))
        package = next(p for p in path.parents if (p / "package.json").exists())
        folder = re.search(r'Folder = DemoLayout\.Root \+ "([^"]+)"', code).group(1)
        yield {
            "id": text(r"\bId"),
            "menu": re.search(r'MenuItem\("(Tools/Strand/Demos/[^"]+)"', code + basics).group(1),
            "scene": "Assets/Strand Modules" + folder + re.search(r'Scene = Folder \+ "([^"]+)"', code).group(1),
            "package": load(package / "package.json")["name"],
            "": (text("TitleEn"), text("SummaryEn")),
            ".es": (text("TitleEs"), text("SummaryEs")),
        }


def main():
    found = sorted(demos(), key=lambda d: (d["id"] != "basics", d[""][0]))
    catalogs = [ROOT / "engines/unity/catalog/unity.catalog.json", *ROOT.glob("modules/*/*.catalog.json")]
    nodes = {n["id"]: n["title"] for c in catalogs for n in load(c)["nodes"]}
    for lang, words in TEXT.items():
        guides = [load(p) for p in [*CORE.glob(f"Modules/*/strand-guide{lang}.json"), *ROOT.glob(f"modules/*/unity/strand-guide{lang}.json")]]
        titles = {f"{kind}:{page['id']}": page.get("title") or page["term"] for g in guides
                  for kind, section in (("topic", "topics"), ("term", "glossary"), ("lesson", "lessons")) for page in g.get(section, [])}
        titles.update({f"demo:{d['id']}": d[lang][0] for d in found})

        def plain(text):
            def name(m):
                page, label = m.group(1), m.group(2)
                node = nodes.get(page.removeprefix("node:"))
                return f"**{label or node}**" if node else f"*{label or titles[page]}*"
            return re.sub(r"\[\[([^\]|]+)(?:\|([^\]]+))?\]\]", name, text)

        out = [words["intro"]]
        for d in found:
            tour = next(l for g in guides for l in g.get("lessons", []) if l["id"] == "tour-" + d["id"])
            title, summary = d[lang]
            out.append(f"## {title}\n\n{words['menu']}: **{d['menu'].replace('/', ' > ')}** · {words['scene']}: `{d['scene']}`  \n"
                       f"{words['with']}: `{d['package']}`\n\n{plain(summary)}\n\n**{words['tour']}:** {tour['title']}\n\n"
                       + "\n".join(f"{i}. {plain(s['text'])}" for i, s in enumerate(tour["steps"], 1)) + "\n")
        (CORE / f"Documentation~/demos{lang}.md").write_text("\n".join(out), encoding="utf-8", newline="\n")
    print(len(found), "demos")


if __name__ == "__main__":
    main()
