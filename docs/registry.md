# Strand modules and the Module Registry

A **module** adds Triggers, Instructions, Conditions and Signals to Strand, and sometimes
components and Inspector fields. Tween, Audio, Input and Save are modules built into the
main package. Dialogue, Quests, Inventory, Behavior, Character and Traversal are official modules in
their own packages (`modules/` in the repository), and Stats, Shooter, Melee and Camera will follow.

The **Module Registry** is a public list of modules that the Strand Editor reads to show what
exists and install it in one click. This document describes both: what a module is made of, the
two file formats, how to install and publish modules, and the rules a module must follow to be
listed.

> Format versions: `strand.module/0` (manifest) and `strand.registry/0` (index). Both are drafts
> and can change before 1.0. Schemas: `spec/schema/module-v0.schema.json` and
> `spec/schema/registry-v0.schema.json`.

## 1. The three pieces

| Piece | File | Where it lives | Who reads it |
|---|---|---|---|
| **Manifest** | `strand-module.json` | Inside each module | The **Installed** tab, the MCP server, CI |
| **Registry index** | `registry.json` | A public URL (one file for the whole list) | The **Registry** tab |
| **Node provider** | A C# class (`IStrandNodeProvider`) | Inside each module's runtime assembly | The node catalog (the "Add Instruction…" menus) |

The manifest says *what the module is*. The index says *where to get it*. The provider adds the
nodes. Strand finds manifests and providers on its own: there is nothing to register by hand.

## 2. The Modules window

**Tools > Strand > Modules** has two tabs.

- **Installed** lists every `strand-module.json` in the project and its packages, with the number
  of nodes each module adds. **Nodes** lists them by kind, and **Docs** opens the module's guide.
- **Registry** reads an index and shows each module with its badge, version, category, authors and
  tags. **Install** adds it with the Package Manager. A module that is already installed shows
  "✓ Installed" and its version. A planned module shows "Coming soon".

The address field at the top chooses the index. Empty means the sample index bundled with the
package (`Editor/Registry/registry.json`). The public index goes live with the open-source
repository; a studio can also host its own private index (section 6).

## 3. The manifest: `strand-module.json`

Every module has one manifest at its root. Example (the Tween module):

```json
{
  "format": "strand.module/0",
  "id": "tween",
  "name": "Tween",
  "version": "0.2.0",
  "summary": "Animate position, rotation, scale, color and opacity with easing curves.",
  "description": "Instructions that change a value over time…",
  "icon": "spline",
  "color": "#F472B6",
  "category": "Animation",
  "nodes": "tween.*",
  "license": "MIT OR Apache-2.0",
  "authors": ["Helix Studios"],
  "docs": "Documentation~/modules/tween.md",
  "builtIn": true,
  "engines": { "unity": { "assembly": "HelixStudios.Strand.Tween" } },
  "dependencies": {}
}
```

| Field | Required | Meaning |
|---|---|---|
| `format` | yes | Always `strand.module/0` |
| `id` | yes | Lowercase, 2 to 32 characters: letters, digits and `-`, starting with a letter. It is also the prefix of every node the module adds (`tween.transform.move-to@1`). Unique across the registry. Never changes |
| `name` | yes | Display name, up to 40 characters ("Save & Load") |
| `version` | yes | Semantic version of the module (`1.4.0`, `0.2.0-preview.1`) |
| `summary` | yes | One sentence, up to 120 characters. Shown on the card |
| `description` | no | A longer text: what it adds and when to use it |
| `icon` | no | A [Lucide](https://lucide.dev) icon name, shown in a colored badge. Default `package` |
| `color` | no | Badge color, `#RRGGBB`. Default `#A78BFA` |
| `category` | no | A free word used to group and filter: Animation, Audio, Input, Data, Narrative, Gameplay, AI, Movement, Combat, Camera… |
| `nodes` | no | Always `<id>.*`. Kept so tools can match nodes to modules without knowing the rule |
| `license` | yes | An SPDX expression, such as `MIT`, `Apache-2.0` or `MIT OR Apache-2.0` |
| `authors` | no | People or studios |
| `repository` | no | Source code URL |
| `docs` | no | A path inside the package (`Documentation~/guide.md`) or an `https` URL |
| `tags` | no | Search words |
| `builtIn` | no | `true` only for the modules shipped inside the Strand package |
| `engines` | no | One entry per engine the module supports. For Unity: `assembly` (runtime assembly with the providers) and `editorAssembly` (optional) |
| `dependencies` | no | Other Strand modules this one needs: `{ "stats": "0.3.0" }` means "Stats 0.3.0 or newer" |
| `x-…` | no | Any key that starts with `x-` is free for tools and is ignored by Strand |

### Node ids belong to the module

Every node id starts with the module id: `inventory.item.add@1`, `inventory.item.has@1`. This is
what lets an Event document name its nodes without knowing which package they came from, and run
on any engine that has a module with the same id. Two rules follow:

1. A module never adds nodes outside its prefix.
2. A node id with a version (`@1`) never changes its meaning. A breaking change is a new node
   (`@2`); the old one stays, marked deprecated, so old documents keep working. Deprecated nodes
   are hidden from the "Add…" menus but still run, and the Inspector shows an **OLD** chip with
   the replacement.

## 4. The registry index: `registry.json`

One file lists many modules:

```json
{
  "format": "strand.registry/0",
  "name": "Strand Community Registry",
  "updated": "2026-12-10",
  "modules": [
    {
      "id": "inventory", "name": "Inventory", "version": "1.2.0",
      "status": "available", "verified": true,
      "summary": "Items, stacks, equipment and loot, with Conditions to check what the player carries.",
      "icon": "backpack", "color": "#A3E635", "category": "Gameplay",
      "authors": ["Helix Studios"], "license": "MIT OR Apache-2.0",
      "tags": ["items", "equipment", "loot"],
      "repository": "https://github.com/<owner>/strand-inventory",
      "engines": {
        "unity": {
          "package": "com.helixstudios.strand.inventory",
          "git": "https://github.com/<owner>/strand-inventory.git?path=/unity#v1.2.0",
          "minStrand": "0.3.0"
        }
      }
    }
  ]
}
```

An entry repeats the manifest's display fields (so the window can show a module before it is
installed) and adds:

| Field | Required | Meaning |
|---|---|---|
| `status` | yes | `available` (can be installed), `planned` (announced, shows "Coming soon") or `deprecated` (still installable, shows a warning; see `replacedBy`) |
| `verified` | no | `true` when the registry maintainers reviewed this version (section 8) |
| `replacedBy` | no | For `deprecated`: the id of the module to use instead |
| `dependencies` | no | Other modules it needs, as module id → minimum version (`{"character": "0.1.0-preview.1"}`). The window installs the missing ones from the same index first |
| `engines.unity.package` | yes, for Unity | The UPM package name, `com.<owner>.strand.<id>` by convention |
| `engines.unity.git` | yes, to install | A Git URL the Package Manager can add. Use `?path=` when the package is in a subfolder, and `#tag` to pin the version |
| `engines.unity.minStrand` | no | Oldest Strand version it works with. The window shows "Needs Strand X or newer" instead of Install when the project's Strand is older |

Other engines (`godot`, `unreal`, `love`, `monogame`, `web`) get their own keys when their adapters
ship; the format already reserves them. An `available` entry that is not built in must name at
least one engine.

## 5. Installing modules

**From the Registry tab.** Click **Install**. Strand calls the Package Manager with the entry's Git
URL. When it finishes, the module's nodes appear in the "Add…" menus and the module moves to the
Installed tab.

**By hand.** Any of these works, because a module is a normal Unity package:

- **Window > Package Manager > + > Add package from git URL…** and paste the `git` URL.
- Add it to `Packages/manifest.json`:
  `"com.helixstudios.strand.inventory": "https://github.com/<owner>/strand-inventory.git?path=/unity#v1.2.0"`.
- Copy the module folder into `Packages/` (an embedded package) or `Assets/`.

**Removing.** Remove the package in the Package Manager. Events that use its nodes keep their data:
the Inspector marks those nodes as missing (red) until the module is installed again, and the
validator reports `unknown-node`. Nothing is deleted.

> Installing a module runs its code in your Editor and your game, like any package. Install
> modules from sources you trust. "Verified" lowers the risk but is not a guarantee.

## 6. Private and studio registries

A registry is just a JSON file at a URL, so a studio can keep its own list (internal modules,
forks, pinned versions):

1. Write a `registry.json` with the format above.
2. Host it where the Editor can download it: a raw file in a private Git repository, an internal
   web server, a cloud bucket.
3. Paste the URL in the address field of the Registry tab. It is saved per machine (EditorPrefs
   key `Strand.RegistryUrl`). Clear the field to go back to the default index.

For private Git repositories the Package Manager uses your Git credentials (SSH key or credential
helper), as with any Git package.

## 7. Publishing a module

1. **Write the module** following [module-authoring.md](module-authoring.md): a Unity package with
   a runtime assembly, an optional Editor assembly, `strand-module.json` and documentation.
2. **Check it.** `python3 tools/schema-check/check.py` validates manifests and indexes. Run the
   module's tests in the Unity Test Runner. Every node needs a description, an icon and a summary
   (the Strand test `EveryNodeHasAnIconAndSummary` checks the whole catalog).
3. **Release it.** Commit, tag the version (`v1.2.0`) and push. The tag is what the `git` URL pins.
4. **List it.** Open a pull request to the registry repository that adds or updates your entry in
   `registry.json`. CI validates the entry against the schema and checks that the Git URL and tag
   exist.
5. **Review.** A maintainer reviews the release (section 8). If it passes, the entry gets
   `"verified": true`. Unverified entries can also be listed; they show no "Verified" chip.

Every new version is a new pull request that changes `version` and the `#tag` in the URL. Users
see the new version in the Registry tab; the Package Manager updates the package.

## 8. Rules for listed modules

A module is listed when it follows these rules, and **verified** when a maintainer checked them for
that version:

- **License.** An OSI-approved license, declared in `license` and in a `LICENSE` file. Third-party
  code and assets are credited in a `NOTICE` or `THIRD-PARTY-NOTICES` file.
- **Clean room.** No code, art, icons, text or names taken from commercial packages or tools. Ideas
  and conventions are fine; copies are not. Modules that clone a commercial asset's content are
  removed.
- **Ids.** The module id is free in the registry, and every node id uses it as its prefix and has a
  version (`@1`).
- **Compatibility.** Node ids never change meaning between versions (section 3). Removing a node
  needs a major version and a deprecated period of at least one minor version.
- **Presentation.** Every node has a title, a description, an icon (a Lucide name) and a summary
  sentence. Parameters have labels or clear names.
- **No surprises.** No network calls, telemetry or file access outside the project and
  `Application.persistentDataPath` unless the module's purpose is exactly that and its docs say so.
  No native binaries without source.
- **Documentation.** `docs` points to a guide that says what each node does and when to use it, and a
  `strand-guide.json` gives every node a page in the Guide window, with examples
  ([module-authoring.md §10](module-authoring.md#10-guide-pages)).

## 9. Built-in modules

The Strand package ships these modules inside `Modules/`. They follow the same rules and have
manifests, but install with Strand and cannot be removed separately:

| Id | Name | Adds |
|---|---|---|
| `core` | Core | Control flow, waits, variables, logic, math, text, time (the spec's nodes) |
| `unity` | Unity Basics | Physics Triggers, set active, destroy, spawn, set color, load scene, message, position, name |
| `tween` | Tween | Move, rotate, scale, color and fade over time, 25 easing curves |
| `audio` | Audio | Sounds and music by channel, volumes and fades |
| `input` | Input | Press and release Triggers, held Condition, direction and pointer Signals, for keyboard, mouse, gamepad and Input Actions |
| `save` | Save & Load | Save slots, Save State component, "On game loaded" Trigger |

When the registry repository opens, Tween, Audio, Input and Save may move to their own packages;
their ids and node ids will stay the same, so documents will not change.

## 10. For tools and agents

- **Tools > Strand > Export Node Catalog (JSON)…** writes every installed node with its module,
  parameters, icon and summary (`spec/catalog-v0.md`). The MCP server will serve the same data.
- The manifest and index are plain JSON with schemas, so CI, the MCP server and the future web
  editor read the same files as the Unity window.
