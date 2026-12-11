// The object tree: select, add, duplicate, delete, reorder and parent objects.
import { useState } from "preact/hooks";
import { JsonObject } from "../model/catalog";
import { addObject, children, duplicateObject, indent, objectAt, outdent, removeObject, reorder, roots, samePath, view } from "../model/scene";
import { Icon } from "./Icon";

interface Props {
  scene: JsonObject;
  selected?: number[];
  problemObjects: Set<string>;
  onSelect: (at: number[] | undefined) => void;
  onChange: (scene: JsonObject, select?: number[]) => void;
}

const SHAPE_ICONS: Record<string, string> = { rect: "square", ellipse: "circle", sprite: "image", none: "circle-dot" };

export const NEW_OBJECT: JsonObject = { name: "Box", position: [480, 270], size: [80, 80], color: "#A78BFA" };

export function Hierarchy({ scene, selected, problemObjects, onSelect, onChange }: Props) {
  const [closed, setClosed] = useState<Set<string>>(new Set());
  const has = selected !== undefined && objectAt(scene, selected) !== undefined;
  const run = (r: { scene: JsonObject; at: number[] }) => onChange(r.scene, r.at);
  const toggle = (key: string) => {
    const next = new Set(closed);
    if (next.has(key)) next.delete(key);
    else next.add(key);
    setClosed(next);
  };

  const rows = (list: JsonObject[], prefix: number[], depth: number) =>
    list.map((o, i) => {
      const at = [...prefix, i];
      const key = at.join(".");
      const v = view(o);
      const kids = children(o);
      const events = Array.isArray(o.events) ? o.events.length : 0;
      const isOpen = !closed.has(key);
      return (
        <div key={key}>
          <div
            class={"tree-row" + (samePath(at, selected) ? " selected" : "") + (v.active ? "" : " inactive")}
            style={{ paddingLeft: 6 + depth * 14 + "px" }}
            onClick={() => onSelect(at)}
          >
            <span
              class="tree-caret"
              onClick={(e) => {
                e.stopPropagation();
                if (kids.length) toggle(key);
              }}
            >
              {kids.length > 0 && <Icon name={isOpen ? "chevron-down" : "chevron-right"} size={12} />}
            </span>
            <Icon name={v.text && v.shape === "none" ? "type" : SHAPE_ICONS[v.shape] ?? "square"} size={13} color={v.shape === "none" ? undefined : v.color.slice(0, 7)} />
            <span class="tree-name">{v.name || "(no name)"}</span>
            {problemObjects.has(key) && <Icon name="triangle-alert" size={12} class="warn-icon" title="Has problems" />}
            {events > 0 && (
              <span class="tree-badge" title={`${events} Event${events === 1 ? "" : "s"}`}>
                <Icon name="zap" size={11} /> {events}
              </span>
            )}
            {!v.visible && <Icon name="eye-off" size={12} class="muted" title="Hidden" />}
          </div>
          {kids.length > 0 && isOpen && rows(kids, at, depth + 1)}
        </div>
      );
    });

  return (
    <div class="hierarchy">
      <div class="panel-tools">
        <button class="tool" title="Add an object (inside the selected one with Shift)" onClick={(e) => run(addObject(scene, (e as MouseEvent).shiftKey && has ? selected! : [], NEW_OBJECT))}>
          <Icon name="plus" size={15} />
        </button>
        <button class="tool" title="Add a child of the selected object" disabled={!has} onClick={() => run(addObject(scene, selected!, { ...NEW_OBJECT, position: [0, 0], size: [40, 40] }))}>
          <Icon name="indent-increase" size={15} />
        </button>
        <button class="tool" title="Duplicate (Ctrl+D)" disabled={!has} onClick={() => run(duplicateObject(scene, selected!))}>
          <Icon name="copy" size={15} />
        </button>
        <button class="tool" title="Move up" disabled={!has} onClick={() => run(reorder(scene, selected!, -1))}>
          <Icon name="arrow-up" size={15} />
        </button>
        <button class="tool" title="Move down" disabled={!has} onClick={() => run(reorder(scene, selected!, 1))}>
          <Icon name="arrow-down" size={15} />
        </button>
        <button class="tool" title="Make it a child of the object above" disabled={!has || selected![selected!.length - 1] === 0} onClick={() => run(indent(scene, selected!))}>
          <Icon name="chevron-right" size={15} />
        </button>
        <button class="tool" title="Move it out of its parent" disabled={!has || selected!.length < 2} onClick={() => run(outdent(scene, selected!))}>
          <Icon name="chevron-left" size={15} />
        </button>
        <span class="spacer" />
        <button class="tool danger" title="Delete (Del)" disabled={!has} onClick={() => onChange(removeObject(scene, selected!), undefined)}>
          <Icon name="trash-2" size={15} />
        </button>
      </div>
      <div class="tree" onClick={(e) => e.target === e.currentTarget && onSelect(undefined)}>
        <div class={"tree-row scene-row" + (selected === undefined ? " selected" : "")} onClick={() => onSelect(undefined)}>
          <Icon name="clapperboard" size={13} />
          <span class="tree-name">{typeof scene.name === "string" ? scene.name : "Scene"}</span>
        </div>
        {rows(roots(scene), [], 1)}
      </div>
    </div>
  );
}
