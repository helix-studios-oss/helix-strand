-- Strand for Lua: the runtime (spec/execution-v0.md). A port of the C# core's Host, EventInstance
-- and Run: the same tick order, reentry, budget, cancellation and trace events, so both pass the
-- same conformance suite.
--
-- Indexes that show up in paths and in Step.pushOne are 0-based, as in the spec; Lua lists stay
-- 1-based inside.

local base = (...):match("^(.-)[^%.]+$")
local json = require(base .. "json")
local V = require(base .. "value")
local Compiler = require(base .. "compiler")

local R = {}

R.BUDGET = 10000
R.EPSILON = 1e-9

-- ---------------------------------------------------------------------------------------------
-- Errors: a failure inside a run ends it with status error and the code.

local StrandError = { __name = "strand.error" }
StrandError.__tostring = function(e) return e.code .. ": " .. (e.message or e.code) end
R.StrandError = StrandError

R.codes = {
  invalidValue = "invalid-value",
  undefinedVariable = "undefined-variable",
  typeMismatch = "type-mismatch",
  budgetExceeded = "budget-exceeded",
  exception = "exception",
}

-- Raises a Strand error: the run ends with status error and this code.
function R.fail(code, message)
  error(setmetatable({ code = code, message = message or code }, StrandError), 0)
end

function R.isStrandError(e) return type(e) == "table" and getmetatable(e) == StrandError end

-- ---------------------------------------------------------------------------------------------
-- Results and steps (execution §6-7)

local Result = {}
R.Result = Result
Result.success = { ok = true, jump = "next" }
Result.failure = { ok = false, jump = "next" }
function Result.new(ok, jump) return { ok = ok, jump = jump } end
function Result.jumpTo(jump) return { ok = true, jump = jump } end

local Step = {}
R.Step = Step
function Step.done(result) return { kind = "done", result = result } end
Step.next = Step.done(Result.success)
Step.fail = Step.done(Result.failure)
-- Suspend until a later tick, when tick is called.
Step.running = { kind = "running" }
-- Run the node list held by a parameter; child is called when it ends.
function Step.push(param) return { kind = "push", list = param, index = -1 } end
-- Run only the node at a 0-based index of a nested list, as a list of one (execution §5.1).
function Step.pushOne(param, index)
  if index < 0 then error("index must be 0 or more", 2) end
  return { kind = "push", list = param, index = index }
end
function Step.jumpTo(jump) return Step.done(Result.jumpTo(jump)) end

-- The default child handling: a finished list goes on; break, continue and stop pass up.
function Step.propagate(outcome)
  if outcome == "done" then return Step.next end
  return Step.jumpTo(outcome)
end

R.cancelReasons = { disabled = "disabled", stopped = "stopped", destroyed = "destroyed", restart = "restart" }

R.ids = {
  onStart = "core.lifecycle.on-start@1",
  onTick = "core.lifecycle.on-tick@1",
  onCommand = "core.event.on-command@1",
  onChange = "core.variables.on-change@1",
}

local EMPTY = {}

-- Run arguments (execution §4): Source (the Event's owner), Target and named parameters.
function R.args(source, target, params)
  return { source = source, target = target, params = params or EMPTY }
end
R.emptyArgs = R.args(nil, nil, nil)

-- ---------------------------------------------------------------------------------------------
-- Variables (execution §13): created by their first assignment, which fixes their type.

local Variables = {}
Variables.__index = Variables
R.Variables = Variables

function Variables.new()
  return setmetatable({ global = {}, locals = {}, ownerless = {}, listeners = {} }, Variables)
end

function R.parseScope(scope)
  if scope == "global" or scope == "local" then return scope end
  R.fail("invalid-value", "unknown scope " .. tostring(scope))
end

function Variables:store(scope, owner, create)
  if scope == "global" then return self.global end
  if owner == nil then return self.ownerless end
  local s = self.locals[owner]
  if not s and create then
    s = {}
    self.locals[owner] = s
  end
  return s
end

-- Called after an assignment gives a variable a different value, including its first one:
-- fn(scope, name, owner, previous, value).
function Variables:onChanged(fn) self.listeners[#self.listeners + 1] = fn end

function Variables:set(scope, name, value, owner)
  if value == nil then value = V.null end
  local store = self:store(scope, owner, true)
  local current = store[name]
  if current ~= nil and V.typeName(current) ~= V.typeName(value) then
    R.fail("type-mismatch", scope .. "." .. name .. " is " .. V.typeName(current) .. ", not " .. V.typeName(value))
  end
  store[name] = value
  if current == nil or not V.equals(current, value) then
    local previous = current == nil and V.null or current
    for _, fn in ipairs(self.listeners) do fn(scope, name, owner, previous, value) end
  end
end

function Variables:tryGet(scope, name, owner)
  local store = self:store(scope, owner, false)
  if store then
    local v = store[name]
    if v ~= nil then return true, v end
  end
  return false, V.null
end

function Variables:get(scope, name, owner)
  local found, v = self:tryGet(scope, name, owner)
  if found then return v end
  R.fail("undefined-variable", scope .. "." .. name)
end

-- Removes a variable, so that its next assignment may give it another type.
function Variables:remove(scope, name, owner)
  local store = self:store(scope, owner, false)
  if store and store[name] ~= nil then
    store[name] = nil
    return true
  end
  return false
end

-- A copy of the variables of one scope (and owner, for local variables).
function Variables:snapshot(scope, owner)
  local copy = {}
  local store = self:store(scope, owner, false)
  if store then for k, v in pairs(store) do copy[k] = v end end
  return copy
end

-- Forgets the local variables of an owner, for example when it is destroyed.
function Variables:forgetOwner(owner) self.locals[owner] = nil end

-- ---------------------------------------------------------------------------------------------
-- Node contexts: what a node sees while it runs. Parameter readers evaluate Signals and check the
-- value against the parameter's type; a mismatch ends the run with error invalid-value. Contexts
-- are reused: do not keep them after the call.

local NodeContext = {}
NodeContext.__index = NodeContext
R.NodeContext = NodeContext

local function fits(v, pdesc)
  local t = pdesc.type
  local k = V.kind(v)
  if t == "number" or t == "integer" then return k == "number" end
  if t == "string" then return k == "text" end
  if t == "bool" then return k == "bool" end
  if t == "enum" then
    if k ~= "text" then return false end
    for _, allowed in ipairs(pdesc.values) do if allowed == v then return true end end
    return false
  end
  if t == "values" then return k == "list" or k == "vector" end
  if t == "vector2" then return k == "vector" and #v == 2 end
  if t == "vector3" then return k == "vector" and #v == 3 end
  if t == "color" then return k == "text" and V.isColor(v) end
  if t == "object" or t == "asset" then return k == "null" or k == "reference" end
  return true
end

function NodeContext:bind(run, node)
  self.run = run
  self.node = node
  self.host = run.host
  self.event = run.event
  self.args = run.args
  return self
end

function NodeContext:indexOf(name)
  local i = self.node.desc.index[name]
  if not i then error(self.node.desc.id .. " has no parameter '" .. tostring(name) .. "'", 3) end
  return i
end

function NodeContext:mismatch(name, expected, v)
  R.fail("invalid-value", self.node.desc.id .. "." .. name .. ": expected " .. expected .. ", got " .. V.typeName(v))
end

function NodeContext:read(name)
  local i = self:indexOf(name)
  local pdesc = self.node.desc.params[i]
  local v = self.run:evaluate(self.node:param(i))
  if not fits(v, pdesc) then self:mismatch(name, pdesc.type, v) end
  return v
end

-- The current time of a clock: game or real.
function NodeContext:now(clock)
  if clock == "real" then return self.host.realTime end
  return self.host.time
end

function NodeContext:any(name) return self:read(name) end

function NodeContext:number(name)
  local v = self:read(name)
  if type(v) ~= "number" then self:mismatch(name, "number", v) end
  return v
end

-- A number truncated toward zero (format §3).
function NodeContext:integer(name)
  local d = self:number(name)
  if d ~= d then return 0 end
  if d >= 0 then return math.floor(d) end
  return math.ceil(d)
end

function NodeContext:text(name)
  local v = self:read(name)
  if type(v) ~= "string" then self:mismatch(name, "string", v) end
  return v
end

function NodeContext:bool(name)
  local v = self:read(name)
  if type(v) ~= "boolean" then self:mismatch(name, "bool", v) end
  return v
end

NodeContext.enum = NodeContext.text
NodeContext.color = NodeContext.text

function NodeContext:vector(name)
  local v = self:read(name)
  if not V.isVector(v) then self:mismatch(name, "vector", v) end
  return v
end

-- An object or asset reference, or nil. Engine adapters resolve it.
function NodeContext:reference(name)
  local v = self:read(name)
  if V.isNull(v) then return nil end
  if not V.isReference(v) then self:mismatch(name, "reference", v) end
  return v
end

-- The engine object an Object parameter names (through host.objectResolver), or nil.
function NodeContext:resolveObject(name)
  return self.host:resolveObject(self.event, self.args, self:reference(name))
end

-- Like resolveObject, but ends the run with invalid-value when nothing is found.
function NodeContext:requireObject(name)
  local reference = self:reference(name)
  local found = self.host:resolveObject(self.event, self.args, reference)
  if found ~= nil then return found end
  local path = reference and reference.path or "self"
  local what
  if path == "target" then what = "this run has no Target object"
  elseif path == "self" then what = "this Event has no owner object"
  else what = "object '" .. path .. "' was not found" end
  R.fail("invalid-value", self.node.desc.title .. ": " .. what)
end

-- A list of values (a vector gives its numbers).
function NodeContext:values(name)
  local v = self:read(name)
  if V.isList(v) then return v end
  if V.isVector(v) then
    local items = {}
    for i = 1, #v do items[i] = v[i] end
    return V.list(items)
  end
  self:mismatch(name, "values", v)
end

function NodeContext:nodeList(name, expected)
  local i = self:indexOf(name)
  local pdesc = self.node.desc.params[i]
  if pdesc.type ~= expected then error(self.node.desc.id .. "." .. name .. " is not a " .. expected .. " list", 3) end
  return self.node:param(i).nodes
end

-- Evaluates a Conditions parameter with AND semantics (execution §8).
function NodeContext:check(name) return self.run:checkAll(self:nodeList(name, "conditions")) end

-- Evaluates a Conditions parameter with OR semantics.
function NodeContext:checkAny(name)
  for _, c in ipairs(self:nodeList(name, "conditions")) do
    if self.run:checkOne(c) then return true end
  end
  return false
end

-- How many nodes a nested Instructions parameter holds.
function NodeContext:childCount(name) return #self:nodeList(name, "instructions") end

-- A context for reading the parameters of one node (0-based index) of a nested Instructions list
-- without running it. Valid until the next call to child. Use Step.pushOne to run it.
function NodeContext:child(name, index)
  local nodes = self:nodeList(name, "instructions")
  if index < 0 or index >= #nodes then error("index out of range", 2) end
  self.childCtx = self.childCtx or setmetatable({}, NodeContext)
  return self.childCtx:bind(self.run, nodes[index + 1])
end

-- The context of an Instruction: adds the previous result, the child's ok and logging.
local InstructionContext = setmetatable({}, { __index = NodeContext })
InstructionContext.__index = InstructionContext
R.InstructionContext = InstructionContext

-- Sends a message to the Host's log handler and emits a log trace event.
function InstructionContext:log(text, level)
  level = level or "info"
  local host = self.host
  if host.logHandler then host.logHandler(self.run, text, level) end
  if self.event:tracing() then
    host:emit({ ev = "log", run = self.run.id, text = text, level = level }, self.event)
  end
end

-- ---------------------------------------------------------------------------------------------
-- Run: one execution of an Event's instruction list. A stack of lists, each with a program counter
-- and the previous result (execution §5).

local Run = {}
Run.__index = Run
R.Run = Run

local function newFrame(list, parent, paramName, start, finish)
  return {
    list = list, pc = start, start = start, finish = finish, prev = Result.success,
    current = nil, currentNode = nil, parent = parent, paramName = paramName, path = nil,
    ctx = setmetatable({ childOk = true }, InstructionContext),
  }
end

local function framePath(frame)
  local p = frame.path
  if not p then
    if frame.parent == nil then p = "instructions"
    else p = framePath(frame.parent) .. "/" .. frame.parent.pc .. "/" .. frame.paramName end
    frame.path = p
  end
  return p
end

local function currentPath(frame) return framePath(frame) .. "/" .. frame.pc end
R.currentPath = currentPath

local function bindFrame(frame, run)
  local ctx = frame.ctx
  ctx:bind(run, frame.currentNode)
  ctx.prev = frame.prev
  ctx.childOk = true
  return ctx
end

function Run.new(ev, id, args, seq)
  local run = setmetatable({
    event = ev, host = ev.host, id = id, args = args, seq = seq,
    active = true, status = nil, reason = nil, heldAt = nil, errorAt = nil, errorMessage = nil,
    suspendedFrame = math.huge, stack = {}, budget = R.BUDGET, passBreak = false, evalCtx = {}, evalDepth = 0,
  }, Run)
  local list = ev.compiled.instructions
  run.stack[1] = newFrame(list, nil, nil, 0, #list)
  return run
end

function Run:top() return self.stack[#self.stack] end

-- Lets a run held by the break handler go on: the node starts on the next tick.
function Run:resume()
  if not self.active or self.heldAt == nil then return end
  self.heldAt = nil
  self.passBreak = true
  self.suspendedFrame = self.host.frame
end

function Run:stepBudget()
  self.budget = self.budget - 1
  if self.budget < 0 then R.fail("budget-exceeded") end
end

function Run:emitPath(kind, path)
  self.host:emit({ ev = kind, run = self.id, path = path }, self.event)
end

local CONTINUE, YIELD = 1, 2

local function driveBody(self, resume)
  if resume then
    local frame = self:top()
    self.suspendedFrame = math.huge
    if frame.current then -- else it was held before a node: start that node now
      local impl = frame.current
      local step = impl.tick and impl:tick(bindFrame(frame, self))
      if not step then error(frame.currentNode.desc.id .. " suspended but has no tick", 0) end
      if self:handle(frame, step) == YIELD then return end
    end
  end
  while self.active do
    local frame = self:top()
    if frame.current then return end -- suspended
    if frame.pc < frame.start or frame.pc >= frame.finish then
      self:popFrame("done")
    else
      local node = frame.list[frame.pc + 1]
      if not node.enabled then
        if self.event:tracing() then self:emitPath("skip", currentPath(frame)) end
        frame.prev = Result.new(frame.prev.ok, "next")
        frame.pc = frame.pc + 1
      else
        local breakHandler = self.host.breakHandler
        if breakHandler and not self.passBreak and breakHandler(self, currentPath(frame), node) then
          self.heldAt = currentPath(frame)
          return
        end
        self.passBreak = false
        self:stepBudget()
        frame.currentNode = node
        frame.current = setmetatable({}, node.desc.instructionMeta)
        if self.event:tracing() then
          self.host:emit({ ev = "enter", run = self.id, path = currentPath(frame), type = node.desc.id }, self.event)
        end
        local step = frame.current:enter(bindFrame(frame, self))
        if self:handle(frame, step) == YIELD then return end
      end
    end
  end
end

local function errorHandler(e)
  if R.isStrandError(e) then return e end
  return { exception = true, message = tostring(e), traceback = debug.traceback(tostring(e), 2) }
end

function Run:drive(resume)
  self.budget = R.BUDGET
  local ok, err = xpcall(function() return driveBody(self, resume) end, errorHandler)
  self.evalDepth = 0
  if ok then return end
  if R.isStrandError(err) then
    self:noteError(err.message)
    self:finish("error", err.code)
  else
    self:noteError(err.message)
    self.host:raise("nodeException", self, err.message, err.traceback)
    self:finish("error", "exception")
  end
end

function Run:handle(frame, step)
  if not self.active then return YIELD end
  local kind = step.kind
  if kind == "running" then
    self.suspendedFrame = self.host.frame
    return YIELD
  end
  if kind == "push" then
    local owner = frame.currentNode
    local index = owner.desc.index[step.list]
    if not index or owner.desc.params[index].type ~= "instructions" then
      error(owner.desc.id .. " pushed '" .. tostring(step.list) .. "', which is not an instructions parameter", 0)
    end
    local nodes = owner:param(index).nodes
    if step.index < 0 then
      self.stack[#self.stack + 1] = newFrame(nodes, frame, step.list, 0, #nodes)
    elseif step.index < #nodes then
      self.stack[#self.stack + 1] = newFrame(nodes, frame, step.list, step.index, step.index + 1)
    else
      error(owner.desc.id .. " pushed node " .. step.index .. " of '" .. step.list .. "', which has " .. #nodes, 0)
    end
    return CONTINUE
  end
  if kind ~= "done" then error("a node returned something that is not a Step", 0) end

  local result = step.result
  if self.event:tracing() then
    self.host:emit({ ev = "exit", run = self.id, path = currentPath(frame), ok = result.ok, jump = result.jump }, self.event)
  end
  frame.current = nil
  frame.currentNode = nil
  frame.prev = result
  local jump = result.jump
  if jump == "next" then
    frame.pc = frame.pc + 1
    return CONTINUE
  elseif jump == "restart" then
    frame.pc = frame.start
    frame.prev = Result.success
    return CONTINUE
  elseif jump == "exit" then
    return self:popFrame("done")
  elseif jump == "break" or jump == "continue" or jump == "stop" then
    return self:popFrame(jump)
  end
  error("unknown jump " .. tostring(jump), 0)
end

function Run:popFrame(outcome)
  local frame = table.remove(self.stack)
  if #self.stack == 0 then
    self:finish(outcome == "stop" and "stopped" or "completed", nil)
    return YIELD
  end
  local childOk = frame.prev.ok
  local parent = self:top()
  self:stepBudget()
  local ctx = bindFrame(parent, self)
  ctx.childOk = childOk
  local impl = parent.current
  local step
  if impl.child then step = impl:child(ctx, outcome) else step = Step.propagate(outcome) end
  return self:handle(parent, step)
end

function Run:noteError(message)
  -- The innermost node that started and has not finished is the one that failed.
  for i = #self.stack, 1, -1 do
    if self.errorAt then break end
    if self.stack[i].current then self.errorAt = currentPath(self.stack[i]) end
  end
  self.errorMessage = message
end

-- The paths of the run's active nodes, outermost first (for debuggers and editors).
function Run:activePaths()
  local paths = {}
  for _, frame in ipairs(self.stack) do
    if frame.current then paths[#paths + 1] = currentPath(frame) end
  end
  return paths
end

-- Cancels the run (execution §9): active nodes from the innermost outward.
function Run:cancel(reason)
  if not self.active then return end
  for i = #self.stack, 1, -1 do
    local frame = self.stack[i]
    if frame.current then
      local impl = frame.current
      if impl.cancel then
        local ok, err = pcall(impl.cancel, impl, bindFrame(frame, self))
        if not ok then self.host:raise("nodeException", self, tostring(err)) end
      end
      if self.event:tracing() then self:emitPath("cancel", currentPath(frame)) end
    end
  end
  self:finish("canceled", reason)
end

function Run:finish(status, reason)
  if not self.active then return end
  self.active = false
  self.status = status
  self.reason = reason
  self.heldAt = nil
  if self.event:tracing() then
    self.host:emit({ ev = "run-end", run = self.id, status = status, reason = reason }, self.event)
  end
  self.stack = {}
  if status == "error" then self.host:raise("runFailed", self) end
  self.event:onRunEnded(self)
  self.host:raise("runEnded", self)
end

-- ---- evaluation of Signals and Conditions

function Run:rent(node)
  local depth = self.evalDepth + 1
  self.evalDepth = depth
  local ctx = self.evalCtx[depth]
  if not ctx then
    ctx = setmetatable({}, NodeContext)
    self.evalCtx[depth] = ctx
  end
  return ctx:bind(self, node)
end

function Run:evaluate(pv)
  local kind = pv.kind
  if kind == "literal" then return pv.value end
  if kind == "signal" then
    local node = pv.node
    local ctx = self:rent(node)
    local ok, v = pcall(node.desc.get, ctx)
    self.evalDepth = self.evalDepth - 1
    if not ok then error(v, 0) end
    if v == nil then v = V.null end
    return v
  end
  if kind == "list" then
    local items = {}
    for i, item in ipairs(pv.items) do items[i] = self:evaluate(item) end
    return V.list(items)
  end
  error("a node list is not a value", 2)
end

function Run:checkAll(conditions)
  for _, c in ipairs(conditions) do
    if not self:checkOne(c) then return false end
  end
  return true
end

function Run:checkOne(condition)
  if not condition.enabled then return true end
  local ctx = self:rent(condition)
  local ok, result = pcall(condition.desc.check, ctx)
  self.evalDepth = self.evalDepth - 1
  if not ok then error(result, 0) end
  result = result and true or false
  if condition.negate then result = not result end
  local host = self.host
  if host.traceConditions and self.event:tracing() then
    host:emit({ ev = "check", run = self.id, path = Compiler.pathOf(self.event.compiled, condition), type = condition.desc.id, ok = result }, self.event)
  end
  return result
end

-- ---------------------------------------------------------------------------------------------
-- EventInstance: a loaded Event, its lifecycle (execution §3) and run requests with reentry (§4).

local EventInstance = {}
EventInstance.__index = EventInstance
R.EventInstance = EventInstance

function EventInstance.new(host, compiled, owner, localScope)
  local doc = compiled.document
  local ev = setmetatable({
    host = host, compiled = compiled, document = doc, owner = owner,
    localScope = localScope == nil and owner or localScope,
    policy = doc.reentry.policy, limit = Compiler.effectiveLimit(doc.reentry),
    enabled = false, destroyed = false, started = false, traced = false,
    runs = {}, queue = {}, runNumber = 0, loadSeq = 0,
  }, EventInstance)
  return ev
end

function EventInstance:tracing()
  local host = self.host
  return host.tracer ~= nil and (host.traceAllEvents or self.traced)
end

function EventInstance:enable()
  if self.enabled or self.destroyed then return end
  self.enabled = true
  if not self.started then
    self.started = true
    self:fire(R.ids.onStart, R.emptyArgs)
  end
end

function EventInstance:disable() self:shutdown("disabled") end

-- Cancels every run and discards queued requests. The Event stays enabled.
function EventInstance:stop()
  self.queue = {}
  self:cancelAll("stopped")
end

function EventInstance:destroy()
  self:shutdown("destroyed")
  self.destroyed = true
end

function EventInstance:shutdown(reason)
  if not self.enabled then return end
  self.enabled = false
  self.queue = {}
  self:cancelAll(reason)
end

function EventInstance:cancelAll(reason)
  if #self.runs == 0 then return end
  local copy = {}
  for i, run in ipairs(self.runs) do copy[i] = run end
  for _, run in ipairs(copy) do run:cancel(reason) end
end

-- Fires every enabled Trigger of a type (that match accepts), in document order. Each one requests
-- a run. Returns the number of Triggers that fired.
function EventInstance:fire(triggerType, args, match)
  if not self.enabled then return 0 end
  local fired = 0
  for _, trigger in ipairs(self.compiled.triggers) do
    if trigger.enabled and trigger.desc.id == triggerType and (match == nil or match(trigger)) then
      fired = fired + 1
      if args.source == nil and self.owner ~= nil then
        self:request(R.args(self.owner, args.target, args.params))
      else
        self:request(args)
      end
    end
  end
  return fired
end

-- True when the Event has an enabled Trigger of this type.
function EventInstance:listens(triggerType)
  for _, trigger in ipairs(self.compiled.triggers) do
    if trigger.enabled and trigger.desc.id == triggerType then return true end
  end
  return false
end

local function commandOf(trigger)
  local found, v = trigger:literal("command")
  if found and type(v) == "string" then return v end
  return nil
end

-- Delivers a command to this Event's on-command Triggers.
function EventInstance:sendCommand(command, target, params)
  return self:fire(R.ids.onCommand, R.args(self.owner, target, params), function(t) return commandOf(t) == command end)
end

function EventInstance:trace(kind)
  if not self:tracing() then return end
  local e = { ev = kind }
  if kind == "request-dropped" then e.reason = "busy" end
  self.host:emit(e, self)
end

function EventInstance:request(args)
  if not self.enabled then return end
  local policy = self.policy
  if policy == "ignore" then
    if #self.runs > 0 then self:trace("request-dropped") return end
  elseif policy == "restart" then
    self:cancelAll("restart")
  elseif policy == "queue" then
    if #self.runs > 0 then
      if #self.queue < self.limit then
        self.queue[#self.queue + 1] = args
        self:trace("request-queued")
      else
        self:trace("request-dropped")
      end
      return
    end
  elseif policy == "parallel" then
    if #self.runs >= self.limit then self:trace("request-dropped") return end
  end
  self:start(args)
end

function EventInstance:start(args)
  self.runNumber = self.runNumber + 1
  local run = Run.new(self, self.runNumber, args, self.host:nextRunSeq())
  self.runs[#self.runs + 1] = run
  if self:tracing() then self.host:emit({ ev = "run-start", run = run.id }, self) end
  run:drive(false)
end

function EventInstance:onRunEnded(run)
  for i, r in ipairs(self.runs) do
    if r == run then table.remove(self.runs, i) break end
  end
  if self.policy == "queue" and self.enabled and #self.queue > 0 and #self.runs == 0 then
    self:start(table.remove(self.queue, 1))
  end
end

function EventInstance:collectSuspended(into, frame)
  for _, run in ipairs(self.runs) do
    if run.suspendedFrame < frame then into[#into + 1] = run end
  end
end

function EventInstance:queuedRequests() return #self.queue end

-- ---------------------------------------------------------------------------------------------
-- Host: loads Event documents and drives them with ticks (execution §2). An engine adapter owns one
-- Host per world and calls tick once per frame.
--
-- Settings (fields):
--   tracer(e, ev)        receives trace events (execution §11); nil turns tracing off at no cost
--   traceAllEvents       true (default) traces every Event; false only those with ev.traced
--   traceConditions      also trace each Condition checked (kind check)
--   breakHandler(run, path, node) -> true holds the run before that node until run:resume()
--   logHandler(run, text, level)  receives messages from log nodes
--   objectResolver(ev, args, reference) -> engine object
--   objectNamer(obj) -> short name
-- Notifications (host:on(name, fn)): nodeException(run, message, traceback), runFailed(run),
-- runEnded(run), ticked(dt).

local Host = {}
Host.__index = Host
R.Host = Host

function Host.new(catalog)
  local host = setmetatable({
    catalog = catalog, time = 0, realTime = 0, frame = 0,
    variables = Variables.new(), events = {}, tracer = nil, traceAllEvents = true, traceConditions = false,
    breakHandler = nil, logHandler = nil, objectResolver = nil, objectNamer = nil,
    listeners = {}, services = {}, runSeq = 0, loadSeq = 0, pendingChanges = {},
  }, Host)
  host.variables:onChanged(function(scope, name, owner, previous, value)
    host:onVariableChanged(scope, name, owner, previous, value)
  end)
  return host
end

function Host:on(name, fn)
  local list = self.listeners[name]
  if not list then
    list = {}
    self.listeners[name] = list
  end
  list[#list + 1] = fn
  return fn
end

function Host:off(name, fn)
  local list = self.listeners[name]
  if not list then return end
  for i = #list, 1, -1 do if list[i] == fn then table.remove(list, i) end end
end

function Host:raise(name, ...)
  local list = self.listeners[name]
  if not list then return end
  local copy = {}
  for i, fn in ipairs(list) do copy[i] = fn end
  for _, fn in ipairs(copy) do fn(...) end
end

function Host:emit(e, ev)
  local tracer = self.tracer
  if not tracer then return end
  e.t = self.time
  e.f = self.frame
  tracer(e, ev)
end

function Host:nextRunSeq()
  self.runSeq = self.runSeq + 1
  return self.runSeq
end

-- Variable changes wait for the next on-change dispatch (execution §13.1).
function Host:onVariableChanged(scope, name, owner, previous, value)
  if scope == "global" then owner = nil end
  for _, p in ipairs(self.pendingChanges) do
    if p.scope == scope and p.name == name and p.owner == owner then
      p.value = value
      p.loadLimit = self.loadSeq
      return
    end
  end
  self.pendingChanges[#self.pendingChanges + 1] = {
    scope = scope, name = name, owner = owner, previous = previous, value = value, loadLimit = self.loadSeq,
  }
end

function Host:dispatchChanges()
  if #self.pendingChanges == 0 then return end
  local changes = self.pendingChanges
  self.pendingChanges = {}
  local events = {}
  for i, ev in ipairs(self.events) do events[i] = ev end
  for _, change in ipairs(changes) do
    if not V.equals(change.previous, change.value) then
      local args = R.args(nil, nil, { value = change.value, previous = change.previous })
      local function match(t)
        local hasScope, s = t:literal("scope")
        local hasName, n = t:literal("name")
        return hasScope and V.toText(s) == change.scope and hasName and V.toText(n) == change.name
      end
      for _, ev in ipairs(events) do
        if ev.loadSeq <= change.loadLimit and not ev.destroyed
          and (change.scope ~= "local" or ev.localScope == change.owner) then
          ev:fire(R.ids.onChange, args, match)
        end
      end
    end
  end
end

-- The engine object a reference names for an Event and run arguments, or nil.
function Host:resolveObject(ev, args, reference)
  if self.objectResolver then return self.objectResolver(ev, args, reference) end
  local path = reference and reference.path or "self"
  if path == "self" then return ev.owner end
  if path == "target" then return args.target end
  return nil
end

-- A short name for an engine object, for logs and messages.
function Host:nameOf(obj)
  if obj == nil then return "nothing" end
  if self.objectNamer then return self.objectNamer(obj) or "?" end
  return tostring(obj)
end

-- The Host's instance of a module service (an inventory, a quest journal…), created on first use
-- by create(host). Each Host has its own, so state never leaks between Hosts.
function Host:service(key, create)
  local s = self.services[key]
  if s == nil then
    s = create(self)
    if s == nil then error("the service factory returned nil", 2) end
    self.services[key] = s
  end
  return s
end

function Host:tryService(key) return self.services[key] end

-- Fires a Trigger type on every loaded Event. match(ev, trigger) chooses which Triggers fire;
-- args(ev) builds the run's arguments. Returns how many Triggers fired.
function Host:fireAll(triggerType, match, args)
  local buffer = {}
  for i, ev in ipairs(self.events) do buffer[i] = ev end
  local fired = 0
  for _, ev in ipairs(buffer) do
    if ev.enabled and not ev.destroyed and ev:listens(triggerType) then
      local m = nil
      if match then m = function(t) return match(ev, t) end end
      fired = fired + ev:fire(triggerType, args(ev), m)
    end
  end
  return fired
end

function Host:validate(doc) return Compiler.validate(doc, self.catalog) end

-- Validates, compiles and adds an Event (a read document, decoded JSON or JSON text). If the
-- document is enabled, the Event is enabled now, which fires its on-start Triggers. Raises an error
-- listing the problems if the document is invalid. localScope keys the Event's local variables
-- (by default its owner).
function Host:load(doc, owner, localScope)
  local compiled, problems = Compiler.compile(doc, self.catalog)
  if not compiled then
    local lines = { "Invalid Event document:" }
    for _, p in ipairs(problems) do lines[#lines + 1] = p.path .. ": " .. p.code .. ": " .. p.message end
    error(setmetatable({ code = "invalid-document", message = table.concat(lines, "\n"), problems = problems }, StrandError), 2)
  end
  local ev = EventInstance.new(self, compiled, owner, localScope)
  self.loadSeq = self.loadSeq + 1
  ev.loadSeq = self.loadSeq
  self.events[#self.events + 1] = ev
  if compiled.document.enabled then ev:enable() end
  return ev
end

-- Destroys an Event: cancels its runs with reason destroyed and removes it.
function Host:unload(ev)
  ev:destroy()
  for i, e in ipairs(self.events) do
    if e == ev then table.remove(self.events, i) break end
  end
end

-- Delivers a command to every loaded Event, in load order.
function Host:sendCommand(command, target, params)
  local copy = {}
  for i, ev in ipairs(self.events) do copy[i] = ev end
  for _, ev in ipairs(copy) do ev:sendCommand(command, target, params) end
end

-- Advances the clocks, resumes the runs suspended before this tick in start order, fires on-change
-- Triggers for variables changed since the last tick, fires on-tick Triggers, then notifies
-- ticked listeners (execution §2).
function Host:tick(dt, realDt)
  if type(dt) ~= "number" or dt < 0 or dt ~= dt then error("tick: delta time must be 0 or more", 2) end
  self.time = self.time + dt
  self.realTime = self.realTime + (realDt or dt)
  self.frame = self.frame + 1

  local resume = {}
  for _, ev in ipairs(self.events) do ev:collectSuspended(resume, self.frame) end
  table.sort(resume, function(a, b) return a.seq < b.seq end)
  for _, run in ipairs(resume) do
    if run.active then run:drive(true) end
  end

  self:dispatchChanges()

  local events = {}
  for i, ev in ipairs(self.events) do events[i] = ev end
  for _, ev in ipairs(events) do ev:fire(R.ids.onTick, R.emptyArgs) end

  self:raise("ticked", dt)
end

R.json = json
return R
