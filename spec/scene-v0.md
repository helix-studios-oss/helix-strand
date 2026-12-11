# Scene files v0 (`strand.scene/0`)

Engines with an editor of their own (Unity, Godot) keep Events in their scenes. Engines without one
(MonoGame, LÖVE, the browser) use **scene files**: plain JSON with objects, their shapes and
colliders, variables and the Event documents of each object. [Strand Stage](../engines/stage/) runs
them, and the [web editor](../tools/editor-web/) writes them. Schema:
[scene-v0.schema.json](schema/scene-v0.schema.json).

Scene files are flat (2D). Positions are **pixels with y pointing down**, the origin at the top left
of the view.

```json
{
  "format": "strand.scene/0",
  "name": "Basics",
  "size": [960, 540],
  "background": "#9EBFE6",
  "variables": { "hasKey": false },
  "objects": [
    { "name": "Door", "position": [480, 375], "size": [120, 170], "color": "#8C5433",
      "events": [ { "document": { "format": "strand.event/0", "id": "open-door", "triggers": [], "instructions": [] },
                    "references": ["sounds/door.wav"] } ] }
  ]
}
```

## Scene

| Field | Type | Default | Meaning |
|---|---|---|---|
| `format` | `"strand.scene/0"` | required | |
| `name` | text | `"Scene"` | |
| `size` | `[w, h]` | `[960, 540]` | Logical size of the view. Hosts scale it to their window. |
| `background` | color | `#1F1F24` | Colors are `#RRGGBB` or `#RRGGBBAA`. |
| `variables` | object | `{}` | Global variables, defined when they are not defined yet (loading another scene keeps the values). |
| `objects` | list | `[]` | Root objects, drawn and run in this order. |

## Objects

| Field | Type | Default | Meaning |
|---|---|---|---|
| `name` | text | required | No `/`. Names need not be unique; paths find the first match. |
| `position` | `[x, y]` | `[0, 0]` | Center, relative to the parent. |
| `size` | `[w, h]` | `[0, 0]` | Before scaling. Also the collider and the click area. |
| `rotation` | number | `0` | Degrees, clockwise on screen. |
| `scale` | `[x, y]` | `[1, 1]` | |
| `shape` | `rect`, `ellipse`, `sprite`, `none` | `rect` | |
| `sprite` | path | | An image relative to the scene file (PNG in the MonoGame player). |
| `color` | color | `#FFFFFF` | Fill, or sprite tint. Its alpha also fades the object's text and children. |
| `text`, `textColor`, `textSize` | | `""`, `#000000`, `20` | Text drawn centered on the object. |
| `layer` | integer | `0` | Higher layers are drawn in front and get clicks first; equal layers keep scene order. |
| `active` | bool | `true` | Inactive objects and their children are not drawn, do not collide, and their Events are off. |
| `visible` | bool | `true` | Hidden objects (and their children) are not drawn but still run and collide. |
| `tags` | list of text | `[]` | Compared ignoring case. |
| `collider` | `none`, `area`, `solid` | `none` | Box colliders (rotation is ignored). Overlaps fire On enter and On exit; solid objects that move with Keep moving or Move with input stop at other solid objects. |
| `locals` | object | `{}` | Local variables of the object, shared by its Events. |
| `save` | object | none | What Save game keeps: `id` (default: the object's path), `locals` (default true), `transform`, `active`. |
| `events` | list | `[]` | Event entries, below. |
| `children` | list | `[]` | Objects that move, turn, scale, fade and switch off with this one. |

Fields starting with `x-` are kept and ignored (editors store their state there). Any other unknown
field is an error, so typos are caught when the scene loads.

## Event entries

| Field | Meaning |
|---|---|
| `document` | An Event document ([format v0](format-v0.md)) written inline. |
| `file` | Or a file with the document, relative to the scene file. Exactly one of the two. |
| `references` | What `"#0"`, `"#1"`… mean in the document: object paths for object params, file paths for asset params. |

The Event's **owner** is the entry, and **local variables belong to its object**, so every Event on
an object shares them. Object params are resolved like this:

| Value | Object |
|---|---|
| empty, `"self"` | the Event's object |
| `"target"` | the run's Target |
| `"#i"` | the object at path `references[i]` |
| a path | relative to the Event's object (`Light`, `../Door`), then from the scene root (`Game/Door`, `/Game/Door`), then the first object with that name |

Asset params (`{"asset": "sounds/door.wav"}` or `{"asset": "#0"}`) are files relative to the scene
file.

## Loading and frames

1. Global `variables` are defined, objects are created in order (parents first) with their locals,
   and every Event is loaded **off**.
2. Then the Events of active objects whose documents are enabled are turned on, in scene order, so
   On start runs once every object exists.
3. Each frame: the Host ticks (suspended runs resume, on-change and on-tick fire, then modules poll
   input, advance tweens and fade sounds), clicks are delivered, messages count down, overlaps are
   compared with the last frame (On enter, On exit), destroyed objects are removed, and a scene
   requested by Load scene or Reload scene is loaded.

Turning an object off disables the Events of it and its children (their runs are canceled); turning it
on enables them again (On start does not fire twice). Spawn copies an object as it is now, children
and Events included, with the local variables written in the scene.

## Nodes

The `stage` catalog ([stage.catalog.json](../engines/stage/catalog/stage.catalog.json)) adds Triggers
On enter, On exit and On click; Instructions Set active, Set visible, Destroy, Spawn, Set color, Show
message, Set text, Send command, Load scene, Reload scene and Keep moving; Conditions Is active, Has
tag, Is touching and Chance; Signals Position, Name, Random number and Vector. The Tween, Input,
Audio and Save modules keep the ids and parameters they have in Unity and Godot, so most documents
move between engines unchanged; [unity-to-stage.json](../engines/stage/catalog/unity-to-stage.json)
lists the Unity nodes that get new ids.
