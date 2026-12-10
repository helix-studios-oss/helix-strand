// Strand reference interpreter (spec v0).
// Purpose: validate the specification and the conformance suite. It favors clarity over speed and
// is not the product runtime (that is core/dotnet and the engine ports).

const BUDGET = 10000;
const EPS = 1e-9;

export class StrandError extends Error {
  constructor(code, message) { super(message || code); this.code = code; }
}

// ---------------------------------------------------------------------------------------------
// Values

export function toText(v) {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return String(v);              // ECMAScript Number::toString
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (Array.isArray(v)) return '(' + v.map(toText).join(', ') + ')';
  return String(v);
}

// Value equality for on-change: same type and same content.
function sameValue(a, b) {
  if (a === b) return true;
  if (a === null || b === null || typeof a !== 'object' || typeof b !== 'object') return false;
  return JSON.stringify(a) === JSON.stringify(b);
}

function typeOfValue(v) {
  if (v === null) return 'null';
  if (Array.isArray(v)) return 'vector' + v.length;
  return typeof v; // number | string | boolean
}

function isSignal(v) { return v !== null && typeof v === 'object' && !Array.isArray(v) && typeof v.signal === 'string'; }
function isReference(v) {
  if (v === null || typeof v !== 'object' || Array.isArray(v)) return false;
  const keys = Object.keys(v);
  return keys.length === 1 && (keys[0] === 'asset' || keys[0] === 'object') && typeof v[keys[0]] === 'string';
}

const CLOCK = { type: 'enum', default: 'game', values: ['game', 'real'] };
const SCOPE = { type: 'enum', default: 'global', values: ['global', 'local'] };

// ---------------------------------------------------------------------------------------------
// Catalog

const ok = (jump = 'next') => ({ ok: true, jump });
const fail = () => ({ ok: false, jump: 'next' });
const done = (result) => ({ status: 'done', result });
const suspend = () => ({ status: 'running' });
const push = (param) => ({ status: 'push', param });

function conditionalJump(jump) {
  return {
    params: { conditions: { type: 'conditions', default: [] } },
    enter(ctx, act) { return done(ctx.check(act, 'conditions') ? ok(jump) : ok()); },
  };
}

export const instructions = {
  'core.control.if@1': {
    params: { conditions: { type: 'conditions', default: [] }, then: { type: 'instructions', default: [] } },
    enter(ctx, act) { return ctx.check(act, 'conditions') ? push('then') : done(fail()); },
    child(ctx, act, outcome) { return done(outcome === 'done' ? ok() : ok(outcome)); },
  },
  'core.control.else-if@1': {
    params: { conditions: { type: 'conditions', default: [] }, then: { type: 'instructions', default: [] } },
    enter(ctx, act) {
      if (ctx.prev.ok) return done(ok());
      return ctx.check(act, 'conditions') ? push('then') : done(fail());
    },
    child(ctx, act, outcome) { return done(outcome === 'done' ? ok() : ok(outcome)); },
  },
  'core.control.else@1': {
    params: { then: { type: 'instructions', default: [] } },
    enter(ctx) { return ctx.prev.ok ? done(ok()) : push('then'); },
    child(ctx, act, outcome) { return done(outcome === 'done' ? ok() : ok(outcome)); },
  },
  'core.control.while@1': {
    params: { conditions: { type: 'conditions', default: [] }, body: { type: 'instructions', default: [] } },
    enter(ctx, act) { return ctx.check(act, 'conditions') ? push('body') : done(ok()); },
    child(ctx, act, outcome) {
      if (outcome === 'break') return done(ok());
      if (outcome === 'stop') return done(ok('stop'));
      return ctx.check(act, 'conditions') ? push('body') : done(ok());
    },
  },
  'core.control.repeat@1': {
    params: { count: { type: 'integer', default: 0 }, body: { type: 'instructions', default: [] } },
    enter(ctx, act) {
      act.state.left = ctx.param(act, 'count');
      if (act.state.left <= 0) return done(ok());
      act.state.left -= 1;
      return push('body');
    },
    child(ctx, act, outcome) {
      if (outcome === 'break') return done(ok());
      if (outcome === 'stop') return done(ok('stop'));
      if (act.state.left <= 0) return done(ok());
      act.state.left -= 1;
      return push('body');
    },
  },
  'core.control.exit@1': conditionalJump('exit'),
  'core.control.restart@1': conditionalJump('restart'),
  'core.control.break@1': conditionalJump('break'),
  'core.control.continue@1': conditionalJump('continue'),
  'core.control.stop@1': conditionalJump('stop'),
  'core.control.wait-seconds@1': {
    params: { seconds: { type: 'number', default: 0 }, clock: CLOCK },
    enter(ctx, act) {
      act.state.seconds = ctx.param(act, 'seconds');
      act.state.clock = ctx.param(act, 'clock');
      act.state.start = ctx.now(act.state.clock);
      return act.state.seconds <= 0 ? done(ok()) : suspend();
    },
    tick(ctx, act) {
      return ctx.now(act.state.clock) - act.state.start >= act.state.seconds - EPS ? done(ok()) : suspend();
    },
  },
  'core.control.wait-frames@1': {
    params: { frames: { type: 'integer', default: 1 } },
    enter(ctx, act) {
      act.state.frames = ctx.param(act, 'frames');
      act.state.start = ctx.host.frame;
      return act.state.frames <= 0 ? done(ok()) : suspend();
    },
    tick(ctx, act) { return ctx.host.frame - act.state.start >= act.state.frames ? done(ok()) : suspend(); },
  },
  'core.control.wait-until@1': {
    params: { conditions: { type: 'conditions', default: [] } },
    enter(ctx, act) { return ctx.check(act, 'conditions') ? done(ok()) : suspend(); },
    tick(ctx, act) { return ctx.check(act, 'conditions') ? done(ok()) : suspend(); },
  },
  'core.control.wait-while@1': {
    params: { conditions: { type: 'conditions', default: [] } },
    enter(ctx, act) { return ctx.check(act, 'conditions') ? suspend() : done(ok()); },
    tick(ctx, act) { return ctx.check(act, 'conditions') ? suspend() : done(ok()); },
  },
  'core.variables.set@1': {
    params: { scope: SCOPE, name: { type: 'string' }, value: { type: 'any', default: null } },
    enter(ctx, act) {
      ctx.host.setVar(ctx.param(act, 'scope'), ctx.param(act, 'name'), ctx.param(act, 'value'));
      return done(ok());
    },
  },
  'core.debug.log@1': {
    params: { text: { type: 'any', default: '' }, level: { type: 'enum', default: 'info', values: ['info', 'warning', 'error'] } },
    enter(ctx, act) {
      ctx.emit({ ev: 'log', text: toText(ctx.param(act, 'text')), level: ctx.param(act, 'level') });
      return done(ok());
    },
  },
};

function compare(a, op, b) {
  switch (op) {
    case 'eq': return a === b;
    case 'ne': return a !== b;
    case 'lt': return a < b;
    case 'le': return a <= b;
    case 'gt': return a > b;
    case 'ge': return a >= b;
    case 'contains': return a.includes(b);
    default: throw new StrandError('invalid-value', `unknown operator ${op}`);
  }
}

export const conditions = {
  'core.logic.true@1': { params: {}, check: () => true },
  'core.logic.false@1': { params: {}, check: () => false },
  'core.logic.is-true@1': { params: { value: { type: 'bool', default: false } }, check: (ctx, n) => ctx.param(n, 'value') === true },
  'core.logic.all@1': { params: { conditions: { type: 'conditions', default: [] } }, check: (ctx, n) => ctx.checkList(n.node.params?.conditions ?? []) },
  'core.logic.any@1': {
    params: { conditions: { type: 'conditions', default: [] } },
    check: (ctx, n) => (n.node.params?.conditions ?? []).some((c) => ctx.checkOne(c)),
  },
  'core.compare.number@1': {
    params: { a: { type: 'number', default: 0 }, op: { type: 'enum', default: 'eq', values: ['eq', 'ne', 'lt', 'le', 'gt', 'ge'] }, b: { type: 'number', default: 0 } },
    check: (ctx, n) => compare(ctx.param(n, 'a'), ctx.param(n, 'op'), ctx.param(n, 'b')),
  },
  'core.compare.text@1': {
    params: { a: { type: 'string', default: '' }, op: { type: 'enum', default: 'eq', values: ['eq', 'ne', 'contains'] }, b: { type: 'string', default: '' } },
    check: (ctx, n) => compare(ctx.param(n, 'a'), ctx.param(n, 'op'), ctx.param(n, 'b')),
  },
};

export const signals = {
  'core.variables.get@1': {
    returns: 'any', params: { scope: SCOPE, name: { type: 'string' } },
    get: (ctx, n) => ctx.host.getVar(ctx.param(n, 'scope'), ctx.param(n, 'name')),
  },
  'core.math.add@1': { returns: 'number', params: { a: { type: 'number', default: 0 }, b: { type: 'number', default: 0 } }, get: (ctx, n) => ctx.param(n, 'a') + ctx.param(n, 'b') },
  'core.math.subtract@1': { returns: 'number', params: { a: { type: 'number', default: 0 }, b: { type: 'number', default: 0 } }, get: (ctx, n) => ctx.param(n, 'a') - ctx.param(n, 'b') },
  'core.math.multiply@1': { returns: 'number', params: { a: { type: 'number', default: 0 }, b: { type: 'number', default: 0 } }, get: (ctx, n) => ctx.param(n, 'a') * ctx.param(n, 'b') },
  'core.text.concat@1': { returns: 'string', params: { parts: { type: 'values', default: [] } }, get: (ctx, n) => ctx.param(n, 'parts').map(toText).join('') },
  'core.args.param@1': { returns: 'any', params: { name: { type: 'string' } }, get: (ctx, n) => { const v = ctx.run.args.params[ctx.param(n, 'name')]; return v === undefined ? null : v; } },
  'core.time.now@1': { returns: 'number', params: { clock: CLOCK }, get: (ctx, n) => ctx.now(ctx.param(n, 'clock')) },
  'core.time.frame@1': { returns: 'number', params: {}, get: (ctx) => ctx.host.frame },
};

export const triggers = {
  'core.lifecycle.on-start@1': { params: {} },
  'core.lifecycle.on-tick@1': { params: {} },
  'core.event.on-command@1': { params: { command: { type: 'string' } } },
  'core.variables.on-change@1': { params: { scope: SCOPE, name: { type: 'string' } } },
};

// ---------------------------------------------------------------------------------------------
// Validation (catalog level). Problems have a path, a code and a message.

const LITERAL_CHECK = {
  number: (v) => typeof v === 'number',
  integer: (v) => typeof v === 'number',
  string: (v) => typeof v === 'string',
  bool: (v) => typeof v === 'boolean',
};

function returnsCompatible(returns, type) {
  if (returns === 'any' || type === 'any') return true;
  if (type === 'number' || type === 'integer') return returns === 'number';
  if (type === 'enum') return returns === 'string';
  return returns === type;
}

export function validate(event) {
  const problems = [];
  const add = (path, code, message) => problems.push({ path, code, message });
  if (event.format !== 'strand.event/0') add('format', 'invalid-format', 'expected strand.event/0');
  if (event.reentry !== undefined) {
    const { policy, limit } = event.reentry;
    if (!['ignore', 'restart', 'queue', 'parallel'].includes(policy)) add('reentry/policy', 'invalid-value', 'expected ignore, restart, queue or parallel');
    if (limit !== undefined && !(Number.isInteger(limit) && limit >= 1)) add('reentry/limit', 'invalid-value', 'expected an integer of at least 1');
  }

  const checkValue = (v, pdef, path) => {
    const type = pdef.type;
    if (isSignal(v)) {
      const sdef = signals[v.signal];
      if (!sdef) { add(path, 'unknown-node', `unknown signal ${v.signal}`); return; }
      if (!returnsCompatible(sdef.returns, type)) add(path, 'invalid-value', `${v.signal} returns ${sdef.returns}, expected ${type}`);
      checkParams(sdef, v.params ?? {}, path);
      return;
    }
    switch (type) {
      case 'any':
        if (Array.isArray(v)) { if (!v.every((x) => typeof x === 'number')) add(path, 'invalid-value', 'expected a vector literal'); }
        else if (v !== null && typeof v === 'object' && !isReference(v)) add(path, 'invalid-value', 'expected a value');
        return;
      case 'values':
        if (!Array.isArray(v)) { add(path, 'invalid-value', 'expected a list of values'); return; }
        v.forEach((item, i) => checkValue(item, { type: 'any' }, `${path}/${i}`));
        return;
      case 'enum':
        if (!pdef.values.includes(v)) add(path, 'invalid-value', `expected one of ${pdef.values.join(', ')}`);
        return;
      default:
        if (LITERAL_CHECK[type] && !LITERAL_CHECK[type](v)) add(path, 'invalid-value', `expected ${type}`);
    }
  };

  const checkParams = (def, params, path) => {
    for (const [k, v] of Object.entries(params)) {
      if (k.startsWith('x-')) continue;
      const pdef = def.params[k];
      const p = `${path}/${k}`;
      if (!pdef) { add(p, 'unknown-parameter', `unknown parameter ${k}`); continue; }
      if (pdef.type === 'instructions' || pdef.type === 'conditions') {
        if (Array.isArray(v)) visitList(v, pdef.type, p); else add(p, 'invalid-value', 'expected a list of nodes');
      } else checkValue(v, pdef, p);
    }
    for (const [k, pdef] of Object.entries(def.params)) {
      if (!(k in params) && pdef.default === undefined) add(`${path}/${k}`, 'missing-parameter', `missing parameter ${k}`);
    }
  };

  const visitList = (list, kind, path) => {
    const table = kind === 'triggers' ? triggers : kind === 'conditions' ? conditions : instructions;
    list.forEach((node, i) => {
      const p = `${path}/${i}`;
      const def = table[node.type];
      if (!def) { add(p, 'unknown-node', `unknown ${kind.replace(/s$/, '')} ${node.type}`); return; }
      checkParams(def, node.params ?? {}, p);
    });
  };

  visitList(event.triggers ?? [], 'triggers', 'triggers');
  visitList(event.instructions ?? [], 'instructions', 'instructions');
  return problems;
}

// ---------------------------------------------------------------------------------------------
// Host

export class Host {
  constructor({ onTrace } = {}) {
    this.time = 0; this.realTime = 0; this.frame = 0;
    this.vars = { global: new Map(), local: new Map() };
    this.events = [];
    this.onTrace = onTrace ?? (() => {});
    this.runSeq = 0; // global creation order for resumption
    this.loadSeq = 0;
    this.pendingChanges = []; // execution §13.1
  }

  trace(e) { this.onTrace({ ...e, t: this.time, f: this.frame }); }

  setVar(scope, name, value) {
    const store = this.vars[scope];
    if (!store) throw new StrandError('invalid-value', `unknown scope ${scope}`);
    if (store.has(name) && typeOfValue(store.get(name)) !== typeOfValue(value)) {
      throw new StrandError('type-mismatch', `${scope}.${name}`);
    }
    const existed = store.has(name);
    const previous = existed ? store.get(name) : null;
    store.set(name, value);
    if (existed && sameValue(previous, value)) return;
    const pending = this.pendingChanges.find((c) => c.scope === scope && c.name === name);
    if (pending) { pending.value = value; pending.loadLimit = this.loadSeq; }
    else this.pendingChanges.push({ scope, name, previous, value, loadLimit: this.loadSeq });
  }

  dispatchChanges() {
    const changes = this.pendingChanges;
    this.pendingChanges = [];
    const events = [...this.events];
    for (const c of changes) {
      if (sameValue(c.previous, c.value)) continue;
      for (const ev of events) {
        if (ev.loadSeq > c.loadLimit) continue;
        ev.fireTriggers('core.variables.on-change@1', { params: { value: c.value, previous: c.previous }, scope: c.scope, name: c.name });
      }
    }
  }

  getVar(scope, name) {
    const store = this.vars[scope];
    if (!store || !store.has(name)) throw new StrandError('undefined-variable', `${scope}.${name}`);
    return store.get(name);
  }

  load(doc) {
    const problems = validate(doc);
    if (problems.length) throw new StrandError('invalid-document', JSON.stringify(problems));
    const ev = new EventInstance(this, doc);
    ev.loadSeq = ++this.loadSeq;
    this.events.push(ev);
    if (doc.enabled !== false) ev.enable();
    return ev;
  }

  tick(dt, realDt = dt) {
    this.time += dt; this.realTime += realDt; this.frame += 1;
    const toResume = [];
    for (const ev of this.events) for (const run of ev.runs) if (run.suspendedFrame < this.frame) toResume.push(run);
    toResume.sort((a, b) => a.seq - b.seq);
    for (const run of toResume) if (run.active) run.drive(true);
    this.dispatchChanges();
    for (const ev of this.events) ev.fireTriggers('core.lifecycle.on-tick@1', {});
  }
}

class EventInstance {
  constructor(host, doc) {
    this.host = host; this.doc = doc;
    this.enabled = false; this.started = false;
    this.runs = []; this.queue = []; this.runNumber = 0;
    const r = doc.reentry ?? { policy: 'ignore' };
    this.policy = r.policy;
    this.limit = r.limit ?? (r.policy === 'parallel' ? 4 : 1);
  }

  enable() {
    if (this.enabled) return;
    this.enabled = true;
    if (!this.started) { this.started = true; this.fireTriggers('core.lifecycle.on-start@1', {}); }
  }

  disable() {
    if (!this.enabled) return;
    this.enabled = false; this.queue = [];
    for (const run of [...this.runs]) run.cancel('disabled');
  }

  stop() { this.queue = []; for (const run of [...this.runs]) run.cancel('stopped'); }

  fireTriggers(type, { target = null, params = {}, command, scope, name } = {}) {
    if (!this.enabled) return;
    for (const trig of this.doc.triggers) {
      if (trig.enabled === false || trig.type !== type) continue;
      if (type === 'core.event.on-command@1' && trig.params?.command !== command) continue;
      if (type === 'core.variables.on-change@1' && ((trig.params?.scope ?? 'global') !== scope || trig.params?.name !== name)) continue;
      this.request({ source: 'self', target, params });
    }
  }

  request(args) {
    if (!this.enabled) return;
    const active = this.runs.length;
    switch (this.policy) {
      case 'ignore':
        if (active > 0) { this.host.trace({ ev: 'request-dropped', reason: 'busy' }); return; }
        break;
      case 'restart':
        for (const run of [...this.runs]) run.cancel('restart');
        break;
      case 'queue':
        if (active > 0) {
          if (this.queue.length < this.limit) { this.queue.push(args); this.host.trace({ ev: 'request-queued' }); }
          else this.host.trace({ ev: 'request-dropped', reason: 'busy' });
          return;
        }
        break;
      case 'parallel':
        if (active >= this.limit) { this.host.trace({ ev: 'request-dropped', reason: 'busy' }); return; }
        break;
      default: throw new StrandError('invalid-document', `unknown reentry policy ${this.policy}`);
    }
    this.start(args);
  }

  start(args) {
    const run = new Run(this, ++this.runNumber, args);
    this.runs.push(run);
    this.host.trace({ ev: 'run-start', run: run.id });
    run.drive(false);
  }

  onRunEnded(run) {
    this.runs = this.runs.filter((r) => r !== run);
    if (this.policy === 'queue' && this.enabled && this.queue.length > 0 && this.runs.length === 0) {
      this.start(this.queue.shift());
    }
  }
}

class Run {
  constructor(event, id, args) {
    this.event = event; this.host = event.host; this.id = id; this.args = args;
    this.seq = ++event.host.runSeq;
    this.active = true; this.suspendedFrame = Infinity;
    this.stack = [{ list: event.doc.instructions, path: 'instructions', pc: 0, prev: ok(), current: null, parent: null }];
  }

  emit(e) { this.host.trace({ ...e, run: this.id }); }

  // ---- context helpers used by node definitions
  ctx(frame) {
    const run = this;
    return {
      host: this.host, run, prev: frame.prev,
      emit: (e) => run.emit(e),
      now: (clock) => (clock === 'real' ? run.host.realTime : run.host.time),
      param: (act, name) => run.readParam(act, name),
      check: (act, name) => run.checkList(act.node.params?.[name] ?? []),
      checkList: (list) => run.checkList(list),
      checkOne: (c) => run.checkOne(c),
    };
  }

  defFor(node, table) {
    const def = table[node.type];
    if (!def) throw new StrandError('unknown-node', node.type);
    return def;
  }

  readParam(act, name) {
    const node = act.node; const def = act.def;
    const pdef = def.params[name];
    let raw = node.params && name in node.params ? node.params[name] : pdef?.default;
    if (raw === undefined) throw new StrandError('invalid-value', `missing parameter ${name}`);
    return this.coerce(this.evalValue(raw, pdef?.type), pdef);
  }

  evalValue(v, type) {
    if (isSignal(v)) {
      const def = this.defFor({ type: v.signal }, signals);
      return def.get(this.ctx(this.top()), { node: { type: v.signal, params: v.params ?? {} }, def });
    }
    if (type === 'values' && Array.isArray(v)) return v.map((item) => this.evalValue(item, 'any'));
    return v;
  }

  coerce(v, pdef) {
    const type = pdef?.type;
    if (type === 'enum' && !pdef.values.includes(v)) throw new StrandError('invalid-value', `expected one of ${pdef.values.join(', ')}`);
    if (type === 'values' && !Array.isArray(v)) throw new StrandError('invalid-value', 'expected a list of values');
    if (type === 'integer') { if (typeof v !== 'number') throw new StrandError('invalid-value', 'expected integer'); return Math.trunc(v); }
    if (type === 'number' && typeof v !== 'number') throw new StrandError('invalid-value', 'expected number');
    if (type === 'string' && typeof v !== 'string') throw new StrandError('invalid-value', 'expected string');
    if (type === 'bool' && typeof v !== 'boolean') throw new StrandError('invalid-value', 'expected bool');
    return v;
  }

  checkOne(c) {
    if (c.enabled === false) return true;
    const def = this.defFor(c, conditions);
    const r = !!def.check(this.ctx(this.top()), { node: c, def });
    return c.negate ? !r : r;
  }

  checkList(list) {
    for (const c of list) if (!this.checkOne(c)) return false;
    return true;
  }

  top() { return this.stack[this.stack.length - 1]; }

  // ---- driving
  // Counts node steps (an Enter, or a child list's outcome delivered to its node) in the current
  // synchronous stretch. Counting both catches loops whose body is empty or fully disabled.
  step() { if (--this.budget < 0) throw new StrandError('budget-exceeded'); }

  drive(resume) {
    this.budget = BUDGET;
    try {
      if (resume) {
        const frame = this.top();
        const act = frame.current;
        this.suspendedFrame = Infinity;
        const r = act.def.tick(this.ctx(frame), act);
        if (this.handle(frame, act, r) === 'yield') return;
      }
      while (this.active) {
        const frame = this.top();
        if (frame.current) { // a suspended node
          return;
        }
        if (frame.pc < 0 || frame.pc >= frame.list.length) { this.popFrame('done'); continue; }
        const node = frame.list[frame.pc];
        const path = `${frame.path}/${frame.pc}`;
        if (node.enabled === false) {
          this.emit({ ev: 'skip', path });
          frame.prev = { ok: frame.prev.ok, jump: 'next' };
          frame.pc += 1;
          continue;
        }
        this.step();
        const def = this.defFor(node, instructions);
        const act = { node, def, path, state: {} };
        frame.current = act;
        this.emit({ ev: 'enter', path, type: node.type });
        const r = def.enter(this.ctx(frame), act);
        if (this.handle(frame, act, r) === 'yield') return;
      }
    } catch (err) {
      if (!(err instanceof StrandError)) throw err; // interpreter bug: surface it
      if (!this.active) return;
      this.end('error', err.code);
    }
  }

  // Returns 'yield' when the run must wait for a later tick.
  handle(frame, act, r) {
    for (;;) {
      if (!this.active) return 'yield';
      if (r.status === 'running') { this.suspendedFrame = this.host.frame; return 'yield'; }
      if (r.status === 'push') {
        const list = act.node.params?.[r.param] ?? [];
        this.stack.push({ list, path: `${act.path}/${r.param}`, pc: 0, prev: ok(), current: null, parent: act });
        return 'continue';
      }
      // done
      const result = r.result;
      this.emit({ ev: 'exit', path: act.path, ok: result.ok, jump: result.jump });
      frame.current = null;
      frame.prev = result;
      switch (result.jump) {
        case 'next': frame.pc += 1; return 'continue';
        case 'restart': frame.pc = 0; frame.prev = ok(); return 'continue';
        case 'exit': return this.popFrame('done');
        default: return this.popFrame(result.jump); // break | continue | stop
      }
    }
  }

  popFrame(outcome) {
    const frame = this.stack.pop();
    if (this.stack.length === 0) {
      this.end(outcome === 'stop' ? 'stopped' : 'completed');
      return 'yield';
    }
    const parentFrame = this.top();
    const act = frame.parent;
    this.step();
    const r = act.def.child(this.ctx(parentFrame), act, outcome);
    return this.handle(parentFrame, act, r);
  }

  cancel(reason) {
    if (!this.active) return;
    for (let i = this.stack.length - 1; i >= 0; i--) {
      const act = this.stack[i].current;
      if (act) { act.def.cancel?.(this.ctx(this.stack[i]), act); this.emit({ ev: 'cancel', path: act.path }); }
    }
    this.end('canceled', reason);
  }

  end(status, reason) {
    if (!this.active) return;
    this.active = false;
    const e = { ev: 'run-end', status };
    if (reason) e.reason = reason;
    this.emit(e);
    this.event.onRunEnded(this);
  }
}

// ---------------------------------------------------------------------------------------------
// Conformance harness

function matches(expected, actual) {
  return Object.entries(expected).every(([k, v]) => JSON.stringify(actual[k]) === JSON.stringify(v));
}

export function runCase(c) {
  if (c.expectProblems) {
    // Validation case: the document must be rejected with exactly these problems (any order).
    const problems = validate(c.event);
    const left = [...problems];
    const failures = [];
    for (const exp of c.expectProblems) {
      const i = left.findIndex((p) => matches(exp, p));
      if (i < 0) failures.push({ expected: exp, actual: null }); else left.splice(i, 1);
    }
    for (const extra of left) failures.push({ expected: null, actual: extra });
    return { pass: failures.length === 0, failures, observed: problems };
  }
  const trace = [];
  const host = new Host({ onTrace: (e) => trace.push(e) });
  for (const [scope, vars] of Object.entries(c.vars ?? {})) for (const [k, v] of Object.entries(vars)) host.setVar(scope, k, v);
  const ev = host.load(c.event);
  for (const step of c.steps) {
    if ('command' in step) ev.fireTriggers('core.event.on-command@1', { command: step.command, target: step.target ?? null, params: step.params ?? {} });
    else if ('tick' in step) { const n = step.times ?? 1; for (let i = 0; i < n; i++) host.tick(step.tick, step.real ?? step.tick); }
    else if ('enable' in step) ev.enable();
    else if ('disable' in step) ev.disable();
    else if ('stop' in step) ev.stop();
    else if ('set' in step) host.setVar(step.set.scope ?? 'global', step.set.name, step.set.value);
    else throw new Error(`unknown step ${JSON.stringify(step)}`);
  }
  const observed = trace.filter((e) => c.observe.includes(e.ev));
  const failures = [];
  const n = Math.max(observed.length, c.expect.length);
  for (let i = 0; i < n; i++) {
    const exp = c.expect[i]; const act = observed[i];
    if (!exp || !act) { failures.push({ index: i, expected: exp ?? null, actual: act ?? null }); continue; }
    if (!matches(exp, act)) failures.push({ index: i, expected: exp, actual: act });
  }
  return { pass: failures.length === 0, failures, observed };
}
