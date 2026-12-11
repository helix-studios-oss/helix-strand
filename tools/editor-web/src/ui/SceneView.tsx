// The scene canvas: draws objects in the runtime's order, selects them and drags them.
import { useEffect, useMemo, useRef, useState } from "preact/hooks";
import { JsonObject } from "../model/catalog";
import { Flat, Matrix, Vec2, apply, drawOrder, flatten, invert, round, samePath, sceneBackground, sceneSize, updateObject, view } from "../model/scene";
import { Icon } from "./Icon";

interface Props {
  scene: JsonObject;
  selected?: number[];
  onSelect: (at: number[] | undefined) => void;
  /** Shows a scene while dragging, without an undo step. */
  onPreview: (scene: JsonObject) => void;
  /** Ends a drag: one undo step from `before`. */
  onCommit: (before: JsonObject, after: JsonObject) => void;
}

interface Drag {
  kind: "move" | "pan";
  at?: number[];
  before: JsonObject;
  start: Vec2;
  startClient: Vec2;
  startPosition: Vec2;
  parentInverse: Matrix;
  startPan: Vec2;
  moved: boolean;
  latest?: JsonObject;
}

const MARGIN = 60;

const rgb = (c: string) => c.slice(0, 7);
const matrixAttr = (m: Matrix) => `matrix(${m.map((x) => Math.round(x * 1e4) / 1e4).join(" ")})`;

export function SceneView({ scene, selected, onSelect, onPreview, onCommit }: Props) {
  const svg = useRef<SVGSVGElement>(null);
  const drag = useRef<Drag | undefined>(undefined);
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState<Vec2>([0, 0]);
  const [grid, setGrid] = useState(true);
  const [showHidden, setShowHidden] = useState(true);
  const [cursor, setCursor] = useState<Vec2 | undefined>();
  const [w, h] = sceneSize(scene);
  const flat = useMemo(() => flatten(scene), [scene]);
  const order = useMemo(() => drawOrder(flat), [flat]);
  const sel = flat.find((f) => samePath(f.at, selected));

  const baseW = w + MARGIN * 2;
  const baseH = h + MARGIN * 2;
  const vw = baseW / zoom;
  const vh = baseH / zoom;
  const cx = w / 2 + pan[0];
  const cy = h / 2 + pan[1];
  const viewBox = `${cx - vw / 2} ${cy - vh / 2} ${vw} ${vh}`;

  const toScene = (clientX: number, clientY: number): Vec2 => {
    const el = svg.current;
    const ctm = el?.getScreenCTM();
    if (!el || !ctm) return [0, 0];
    const p = new DOMPoint(clientX, clientY).matrixTransform(ctm.inverse());
    return [p.x, p.y];
  };

  useEffect(() => {
    const move = (e: PointerEvent) => {
      const d = drag.current;
      const pt = toScene(e.clientX, e.clientY);
      setCursor(pt);
      if (!d) return;
      if (Math.abs(e.clientX - d.startClient[0]) + Math.abs(e.clientY - d.startClient[1]) > 2) d.moved = true;
      if (!d.moved) return;
      if (d.kind === "pan") {
        const el = svg.current!;
        const scale = vw / el.clientWidth;
        const nx = d.startPan[0] - (e.clientX - d.startClient[0]) * scale;
        const ny = d.startPan[1] - (e.clientY - d.startClient[1]) * scale;
        setPan([nx, ny]);
        return;
      }
      const dx = pt[0] - d.start[0];
      const dy = pt[1] - d.start[1];
      const m = d.parentInverse;
      const lx = m[0] * dx + m[2] * dy;
      const ly = m[1] * dx + m[3] * dy;
      let nx = d.startPosition[0] + lx;
      let ny = d.startPosition[1] + ly;
      if (e.shiftKey) {
        nx = Math.round(nx / 10) * 10;
        ny = Math.round(ny / 10) * 10;
      } else {
        nx = Math.round(nx);
        ny = Math.round(ny);
      }
      const next = updateObject(d.before, d.at!, (o) => (o.position = [round(nx), round(ny)]));
      d.latest = next;
      onPreview(next);
    };
    const up = () => {
      const d = drag.current;
      drag.current = undefined;
      if (d?.kind === "move" && d.moved && d.latest) onCommit(d.before, d.latest);
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
    return () => {
      window.removeEventListener("pointermove", move);
      window.removeEventListener("pointerup", up);
    };
  });

  const startMove = (e: PointerEvent, f: Flat) => {
    if (e.button !== 0) return;
    e.stopPropagation();
    onSelect(f.at);
    const parent = flat.find((p) => samePath(p.at, f.at.slice(0, -1)));
    const v = view(f.object);
    drag.current = {
      kind: "move",
      at: f.at,
      before: scene,
      start: toScene(e.clientX, e.clientY),
      startClient: [e.clientX, e.clientY],
      startPosition: v.position,
      parentInverse: (parent && invert(parent.matrix)) || [1, 0, 0, 1, 0, 0],
      startPan: pan,
      moved: false,
    };
  };

  const startPan = (e: PointerEvent) => {
    if (e.button === 0) onSelect(undefined);
    drag.current = {
      kind: "pan",
      before: scene,
      start: toScene(e.clientX, e.clientY),
      startClient: [e.clientX, e.clientY],
      startPosition: [0, 0],
      parentInverse: [1, 0, 0, 1, 0, 0],
      startPan: pan,
      moved: false,
    };
  };

  const wheel = (e: WheelEvent) => {
    e.preventDefault();
    const factor = e.deltaY < 0 ? 1.15 : 1 / 1.15;
    const nz = Math.min(12, Math.max(0.2, zoom * factor));
    const pt = toScene(e.clientX, e.clientY);
    // Keep the point under the cursor where it is.
    const ncx = pt[0] - (pt[0] - cx) * (zoom / nz);
    const ncy = pt[1] - (pt[1] - cy) * (zoom / nz);
    setZoom(nz);
    setPan([ncx - w / 2, ncy - h / 2]);
  };

  return (
    <div class="scene-view">
      <svg
        ref={svg}
        viewBox={viewBox}
        preserveAspectRatio="xMidYMid meet"
        onPointerDown={(e) => startPan(e as unknown as PointerEvent)}
        onWheel={(e) => wheel(e as unknown as WheelEvent)}
        onPointerLeave={() => setCursor(undefined)}
      >
        <defs>
          <pattern id="grid" width="40" height="40" patternUnits="userSpaceOnUse">
            <path d="M 40 0 L 0 0 0 40" fill="none" stroke="rgba(0,0,0,0.12)" stroke-width="1" vector-effect="non-scaling-stroke" />
          </pattern>
        </defs>
        <rect class="scene-bg" x={0} y={0} width={w} height={h} fill={rgb(sceneBackground(scene))} />
        {grid && <rect x={0} y={0} width={w} height={h} fill="url(#grid)" pointer-events="none" />}
        {order.map((f) => {
          const shown = f.activeInHierarchy && f.visibleInHierarchy;
          if (!shown && !showHidden) return null;
          return <SceneObject key={f.at.join(".")} f={f} ghost={!shown} onPointerDown={(e) => startMove(e, f)} />;
        })}
        <rect class="scene-frame" x={0} y={0} width={w} height={h} fill="none" vector-effect="non-scaling-stroke" pointer-events="none" />
        {sel && <Selection f={sel} />}
      </svg>
      <div class="view-tools">
        <button class="tool" title="Zoom in" onClick={() => setZoom(Math.min(12, zoom * 1.25))}>
          <Icon name="zoom-in" size={15} />
        </button>
        <button class="tool" title="Zoom out" onClick={() => setZoom(Math.max(0.2, zoom / 1.25))}>
          <Icon name="zoom-out" size={15} />
        </button>
        <button
          class="tool"
          title="Fit the scene"
          onClick={() => {
            setZoom(1);
            setPan([0, 0]);
          }}
        >
          <Icon name="maximize" size={15} />
        </button>
        <button class={"tool" + (grid ? " on" : "")} title="Grid (40 px)" onClick={() => setGrid(!grid)}>
          <Icon name="scan" size={15} />
        </button>
        <button class={"tool" + (showHidden ? " on" : "")} title="Show inactive and hidden objects (faded)" onClick={() => setShowHidden(!showHidden)}>
          <Icon name={showHidden ? "eye" : "eye-off"} size={15} />
        </button>
        <span class="muted small">
          {Math.round(zoom * 100)}%{cursor && ` · ${Math.round(cursor[0])}, ${Math.round(cursor[1])}`}
        </span>
      </div>
    </div>
  );
}

function SceneObject({ f, ghost, onPointerDown }: { f: Flat; ghost: boolean; onPointerDown: (e: PointerEvent) => void }) {
  const v = view(f.object);
  const [sw, sh] = v.size;
  const fill = rgb(v.color);
  const opacity = ghost ? 0.25 * Math.max(f.alpha, 0.4) : f.alpha;
  const box = { x: -sw / 2, y: -sh / 2, width: Math.max(sw, 0), height: Math.max(sh, 0) };
  return (
    <g
      class={"obj" + (ghost ? " ghost" : "")}
      transform={matrixAttr(f.matrix)}
      opacity={opacity}
      onPointerDown={(e) => onPointerDown(e as unknown as PointerEvent)}
    >
      {v.shape === "rect" && <rect {...box} fill={fill} />}
      {v.shape === "ellipse" && <ellipse cx={0} cy={0} rx={sw / 2} ry={sh / 2} fill={fill} />}
      {v.shape === "sprite" && (
        <g>
          <rect {...box} fill={fill} fill-opacity={0.25} stroke={fill} stroke-dasharray="6 4" vector-effect="non-scaling-stroke" />
          <text class="sprite-label" x={0} y={0} text-anchor="middle" dominant-baseline="middle" font-size={Math.max(10, Math.min(sh / 6, 16))}>
            {v.sprite ?? "(sprite)"}
          </text>
        </g>
      )}
      {v.shape === "none" && <rect {...box} fill="transparent" />}
      {ghost && <rect {...box} fill="none" stroke="#fff" stroke-dasharray="4 4" vector-effect="non-scaling-stroke" />}
      {v.text.length > 0 && (
        <foreignObject x={-Math.max(sw, 40) / 2} y={-Math.max(sh, v.textSize * 1.4) / 2} width={Math.max(sw, 40)} height={Math.max(sh, v.textSize * 1.4)} pointer-events="none">
          <div class="obj-text" style={{ color: rgb(v.textColor), fontSize: v.textSize + "px", opacity: v.textColor.length === 9 ? parseInt(v.textColor.slice(7), 16) / 255 : 1 }}>
            {v.text}
          </div>
        </foreignObject>
      )}
    </g>
  );
}

function Selection({ f }: { f: Flat }) {
  const [sw, sh] = view(f.object).size;
  const corners = [
    apply(f.matrix, -sw / 2, -sh / 2),
    apply(f.matrix, sw / 2, -sh / 2),
    apply(f.matrix, sw / 2, sh / 2),
    apply(f.matrix, -sw / 2, sh / 2),
  ];
  const center = apply(f.matrix, 0, 0);
  return (
    <g class="selection" pointer-events="none">
      <polygon points={corners.map((c) => c.join(",")).join(" ")} fill="none" vector-effect="non-scaling-stroke" />
      <circle cx={center[0]} cy={center[1]} r={3} vector-effect="non-scaling-stroke" />
    </g>
  );
}
