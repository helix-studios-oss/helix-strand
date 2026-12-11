// Small inputs that keep what the person is typing until it parses.
import { useEffect, useState } from "preact/hooks";
import { formatNumber } from "../model/summary";

export function NumberField({ value, onChange, integer, title, label }: {
  value: number;
  onChange: (n: number) => void;
  integer?: boolean;
  title?: string;
  label?: string;
}) {
  const [text, setText] = useState(formatNumber(value));
  useEffect(() => {
    if (Number(text) !== value) setText(formatNumber(value));
  }, [value]);
  return (
    <label class="num" title={title}>
      {label && <span class="axis">{label}</span>}
      <input
        type="text"
        inputMode="decimal"
        spellcheck={false}
        value={text}
        onInput={(e) => {
          const t = e.currentTarget.value;
          setText(t);
          const n = Number(t.replace(",", "."));
          if (t.trim() !== "" && Number.isFinite(n)) onChange(integer ? Math.trunc(n) : n);
        }}
        onBlur={() => setText(formatNumber(value))}
        onKeyDown={(e) => {
          if (e.key !== "ArrowUp" && e.key !== "ArrowDown") return;
          e.preventDefault();
          const step = (e.shiftKey ? 10 : 1) * (e.key === "ArrowUp" ? 1 : -1);
          onChange(value + step);
        }}
      />
    </label>
  );
}

export function TextField({ value, onChange, placeholder, list, multiline, title, mono }: {
  value: string;
  onChange: (s: string) => void;
  placeholder?: string;
  list?: string;
  multiline?: boolean;
  title?: string;
  mono?: boolean;
}) {
  if (multiline)
    return (
      <textarea
        class={mono ? "mono" : undefined}
        rows={3}
        value={value}
        placeholder={placeholder}
        title={title}
        spellcheck={false}
        onInput={(e) => onChange(e.currentTarget.value)}
      />
    );
  return (
    <input
      type="text"
      class={mono ? "mono" : undefined}
      value={value}
      placeholder={placeholder}
      list={list}
      title={title}
      spellcheck={false}
      onInput={(e) => onChange(e.currentTarget.value)}
    />
  );
}

export function Check({ value, onChange, label, title }: { value: boolean; onChange: (b: boolean) => void; label?: string; title?: string }) {
  return (
    <label class="check" title={title}>
      <input type="checkbox" checked={value} onChange={(e) => onChange(e.currentTarget.checked)} />
      {label && <span>{label}</span>}
    </label>
  );
}

export function ColorField({ value, onChange }: { value: string; onChange: (c: string) => void }) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const rgb = /^#[0-9a-fA-F]{6}/.test(value) ? value.slice(0, 7) : "#FFFFFF";
  const alpha = value.length === 9 ? value.slice(7) : "";
  return (
    <span class="color">
      <input type="color" value={rgb} onInput={(e) => onChange(e.currentTarget.value.toUpperCase() + alpha)} />
      <input
        type="text"
        class="mono"
        value={text}
        spellcheck={false}
        onInput={(e) => {
          const t = e.currentTarget.value;
          setText(t);
          if (/^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$/.test(t)) onChange(t.toUpperCase());
        }}
        onBlur={() => setText(value)}
      />
    </span>
  );
}

export function VectorField({ value, size, onChange }: { value: number[]; size: number; onChange: (v: number[]) => void }) {
  const axes = ["X", "Y", "Z", "W"];
  const v = Array.from({ length: size }, (_, i) => (typeof value[i] === "number" ? value[i] : 0));
  return (
    <span class="vector">
      {v.map((n, i) => (
        <NumberField key={i} label={axes[i]} value={n} onChange={(x) => onChange(v.map((old, j) => (j === i ? x : old)))} />
      ))}
    </span>
  );
}
