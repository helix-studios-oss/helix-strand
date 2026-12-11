// The node picker: search the catalog by title, id, module or description; arrows and Enter pick.
import { useEffect, useMemo, useRef, useState } from "preact/hooks";
import { Catalog, NodeDesc, categoryOf, moduleOf, paramLabel, readable, returnsCompatible } from "../model/catalog";
import { PickRequest } from "./context";
import { Icon } from "./Icon";
import { KIND_COLORS, KIND_NAMES, moduleInfo, moduleOrder, nodeColor } from "./theme";

interface Group {
  module: string;
  category: string;
  nodes: NodeDesc[];
}

export function candidates(catalog: Catalog, request: Pick<PickRequest, "kind" | "paramType">): NodeDesc[] {
  return catalog.nodes.filter(
    (n) => n.kind === request.kind && !n.deprecated && (request.kind !== "signal" || !request.paramType || returnsCompatible(n.returns, request.paramType)),
  );
}

export function search(nodes: NodeDesc[], query: string): NodeDesc[] {
  const words = query.toLowerCase().split(/\s+/).filter((w) => w.length > 0);
  if (words.length === 0) return nodes;
  const scored = nodes
    .map((n) => {
      const title = n.title.toLowerCase();
      const hay = [title, n.id, n.description ?? "", moduleInfo(moduleOf(n.id)).name, categoryOf(n.id)].join(" ").toLowerCase();
      if (!words.every((w) => hay.includes(w))) return undefined;
      const score = title.startsWith(words[0]) ? 0 : title.includes(words[0]) ? 1 : 2;
      return { n, score };
    })
    .filter((x): x is { n: NodeDesc; score: number } => x !== undefined);
  return scored.sort((a, b) => a.score - b.score).map((x) => x.n);
}

export function NodePicker({ catalog, request, onClose }: { catalog: Catalog; request: PickRequest; onClose: () => void }) {
  const [query, setQuery] = useState("");
  const [index, setIndex] = useState(0);
  const input = useRef<HTMLInputElement>(null);
  const list = useRef<HTMLDivElement>(null);
  const all = useMemo(() => candidates(catalog, request), [catalog, request]);
  const found = useMemo(() => search(all, query), [all, query]);
  const groups = useMemo(() => {
    if (query.trim().length > 0) return [{ module: "", category: "", nodes: found }] as Group[];
    const map = new Map<string, Group>();
    for (const n of found) {
      const key = moduleOf(n.id) + "." + categoryOf(n.id);
      if (!map.has(key)) map.set(key, { module: moduleOf(n.id), category: categoryOf(n.id), nodes: [] });
      map.get(key)!.nodes.push(n);
    }
    return [...map.values()].sort((a, b) => moduleOrder(a.module, b.module, catalog.engine));
  }, [found, query, catalog]);
  const ordered = groups.flatMap((g) => g.nodes);
  const current = ordered[Math.min(index, ordered.length - 1)];

  useEffect(() => input.current?.focus(), []);
  useEffect(() => setIndex(0), [query]);
  useEffect(() => {
    list.current?.querySelector(".pick.active")?.scrollIntoView({ block: "nearest" });
  }, [index, query]);

  const choose = (n: NodeDesc | undefined) => {
    if (!n) return;
    request.onPick(n);
    onClose();
  };

  return (
    <div class="modal-back" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div class="modal picker" role="dialog" aria-label={request.title ?? `Add a ${KIND_NAMES[request.kind]}`}>
        <div class="picker-head" style={{ "--accent": KIND_COLORS[request.kind] }}>
          <Icon name="search" size={16} />
          <input
            ref={input}
            value={query}
            placeholder={`${request.title ?? "Add a " + KIND_NAMES[request.kind]}: type to search ${all.length} nodes`}
            onInput={(e) => setQuery(e.currentTarget.value)}
            onKeyDown={(e) => {
              if (e.key === "ArrowDown") {
                e.preventDefault();
                setIndex((i) => Math.min(i + 1, ordered.length - 1));
              } else if (e.key === "ArrowUp") {
                e.preventDefault();
                setIndex((i) => Math.max(i - 1, 0));
              } else if (e.key === "Enter") {
                e.preventDefault();
                choose(current);
              } else if (e.key === "Escape") onClose();
            }}
          />
          <button class="tool" title="Close" onClick={onClose}>
            <Icon name="x" size={16} />
          </button>
        </div>
        <div class="picker-main">
          <div class="picker-list" ref={list}>
            {ordered.length === 0 && <div class="empty">No {KIND_NAMES[request.kind]} matches “{query}”.</div>}
            {groups.map((g) => (
              <div key={g.module + "." + g.category}>
                {g.module && (
                  <div class="group" style={{ color: moduleInfo(g.module).color }}>
                    <Icon name={moduleInfo(g.module).icon} size={13} /> {moduleInfo(g.module).name} › {readable(g.category)}
                  </div>
                )}
                {g.nodes.map((n) => (
                  <div
                    key={n.id}
                    class={"pick" + (n === current ? " active" : "")}
                    onMouseEnter={() => setIndex(ordered.indexOf(n))}
                    onClick={() => choose(n)}
                  >
                    <Icon name={n.icon} size={15} color={nodeColor(n, n.id)} />
                    <span class="pick-title">{n.title}</span>
                    {!g.module && <span class="pick-module">{moduleInfo(moduleOf(n.id)).name}</span>}
                  </div>
                ))}
              </div>
            ))}
          </div>
          {current && (
            <div class="picker-info">
              <div class="info-title">
                <Icon name={current.icon} size={18} color={nodeColor(current, current.id)} /> {current.title}
              </div>
              <code class="small">{current.id}</code>
              {current.description && <p>{current.description}</p>}
              {current.returns && <p class="muted">Returns {current.returns}.</p>}
              {current.params.length > 0 && (
                <ul class="info-params">
                  {current.params.map((p) => (
                    <li key={p.name}>
                      <b>{paramLabel(p)}</b> <span class="muted">{p.type}</span>
                      {p.description && <> · {p.description}</>}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          )}
        </div>
        <div class="picker-foot muted small">↑ ↓ to move · Enter to add · Esc to close</div>
      </div>
    </div>
  );
}
