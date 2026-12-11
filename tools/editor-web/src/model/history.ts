// Undo and redo of whole documents. Typing in one field within a short time is one step.

export interface History<T> {
  present: T;
  past: T[];
  future: T[];
  /** Key and time of the last commit, to merge quick edits of the same field. */
  key?: string;
  time: number;
}

export const LIMIT = 200;
export const MERGE_MS = 1200;

export function start<T>(present: T): History<T> {
  return { present, past: [], future: [], time: 0 };
}

export function commit<T>(h: History<T>, next: T, key?: string, now = Date.now()): History<T> {
  if (next === h.present) return h;
  if (key !== undefined && key === h.key && now - h.time < MERGE_MS) return { ...h, present: next, future: [], time: now };
  return { present: next, past: [...h.past, h.present].slice(-LIMIT), future: [], key, time: now };
}

/** Shows a state without making an undo step (a drag in progress). */
export function replace<T>(h: History<T>, next: T): History<T> {
  return { ...h, present: next };
}

/** One undo step from `before` (shown before a drag started) to `next`. */
export function commitFrom<T>(h: History<T>, before: T, next: T, now = Date.now()): History<T> {
  if (before === next) return { ...h, present: next };
  return { present: next, past: [...h.past, before].slice(-LIMIT), future: [], key: undefined, time: now };
}

export function undo<T>(h: History<T>): History<T> {
  if (h.past.length === 0) return h;
  return { present: h.past[h.past.length - 1], past: h.past.slice(0, -1), future: [h.present, ...h.future], time: 0 };
}

export function redo<T>(h: History<T>): History<T> {
  if (h.future.length === 0) return h;
  return { present: h.future[0], past: [...h.past, h.present], future: h.future.slice(1), time: 0 };
}
