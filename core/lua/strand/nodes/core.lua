-- Strand for Lua: behaviour of the core catalog (spec/nodes/core-v0.md). Titles, parameters and
-- presentation come from core_catalog.lua, generated from the C# core's catalog, so every engine
-- shows the same nodes.

local base = (...):match("^(.-)nodes%.[^%.]+$")
local V = require(base .. "value")
local R = require(base .. "runtime")
local Step, Result = R.Step, R.Result

local EPSILON = R.EPSILON

local B = {}

-- Triggers: the runtime fires them.
B["core.lifecycle.on-start@1"] = {}
B["core.lifecycle.on-tick@1"] = {}
B["core.event.on-command@1"] = {}
B["core.variables.on-change@1"] = {}

-- ---- control flow

B["core.control.if@1"] = { instruction = {
  enter = function(_, ctx)
    if ctx:check("conditions") then return Step.push("then") end
    return Step.fail
  end,
} }

B["core.control.else-if@1"] = { instruction = {
  enter = function(_, ctx)
    if ctx.prev.ok then return Step.next end
    if ctx:check("conditions") then return Step.push("then") end
    return Step.fail
  end,
} }

B["core.control.else@1"] = { instruction = {
  enter = function(_, ctx)
    if ctx.prev.ok then return Step.next end
    return Step.push("then")
  end,
} }

local While = {}
function While.enter(_, ctx)
  if ctx:check("conditions") then return Step.push("body") end
  return Step.next
end
function While.child(self, ctx, outcome)
  if outcome == "break" then return Step.next end
  if outcome == "stop" then return Step.jumpTo("stop") end
  return While.enter(self, ctx)
end
B["core.control.while@1"] = { instruction = While }

local Repeat = {}
local function repeatNext(self)
  if self.left <= 0 then return Step.next end
  self.left = self.left - 1
  return Step.push("body")
end
function Repeat.enter(self, ctx)
  self.left = ctx:integer("count")
  return repeatNext(self)
end
function Repeat.child(self, _, outcome)
  if outcome == "break" then return Step.next end
  if outcome == "stop" then return Step.jumpTo("stop") end
  return repeatNext(self)
end
B["core.control.repeat@1"] = { instruction = Repeat }

for _, jump in ipairs({ "exit", "restart", "break", "continue", "stop" }) do
  local step = Step.jumpTo(jump)
  B["core.control." .. jump .. "@1"] = { instruction = {
    enter = function(_, ctx)
      if ctx:check("conditions") then return step end
      return Step.next
    end,
  } }
end

-- ---- waiting

B["core.control.wait-seconds@1"] = { instruction = {
  enter = function(self, ctx)
    self.seconds = ctx:number("seconds")
    self.clock = ctx:enum("clock")
    self.start = ctx:now(self.clock)
    if self.seconds <= 0 then return Step.next end
    return Step.running
  end,
  tick = function(self, ctx)
    if ctx:now(self.clock) - self.start >= self.seconds - EPSILON then return Step.next end
    return Step.running
  end,
} }

B["core.control.wait-frames@1"] = { instruction = {
  enter = function(self, ctx)
    self.frames = ctx:integer("frames")
    self.start = ctx.host.frame
    if self.frames <= 0 then return Step.next end
    return Step.running
  end,
  tick = function(self, ctx)
    if ctx.host.frame - self.start >= self.frames then return Step.next end
    return Step.running
  end,
} }

local function waitUntil(_, ctx)
  if ctx:check("conditions") then return Step.next end
  return Step.running
end
B["core.control.wait-until@1"] = { instruction = { enter = waitUntil, tick = waitUntil } }

local function waitWhile(_, ctx)
  if ctx:check("conditions") then return Step.running end
  return Step.next
end
B["core.control.wait-while@1"] = { instruction = { enter = waitWhile, tick = waitWhile } }

-- ---- data and debug

B["core.variables.set@1"] = { instruction = {
  enter = function(_, ctx)
    ctx.host.variables:set(R.parseScope(ctx:enum("scope")), ctx:text("name"), ctx:any("value"), ctx.event.localScope)
    return Step.next
  end,
} }

B["core.debug.log@1"] = { instruction = {
  enter = function(_, ctx)
    if ctx.host.tracer ~= nil or ctx.host.logHandler ~= nil then
      ctx:log(V.toText(ctx:any("text")), ctx:enum("level"))
    end
    return Step.next
  end,
} }

-- ---- conditions

B["core.logic.true@1"] = { check = function() return true end }
B["core.logic.false@1"] = { check = function() return false end }
B["core.logic.is-true@1"] = { check = function(ctx) return ctx:bool("value") end }
B["core.logic.all@1"] = { check = function(ctx) return ctx:check("conditions") end }
B["core.logic.any@1"] = { check = function(ctx) return ctx:checkAny("conditions") end }

B["core.compare.number@1"] = { check = function(ctx)
  local a, b = ctx:number("a"), ctx:number("b")
  local op = ctx:enum("op")
  if op == "eq" then return a == b end
  if op == "ne" then return a ~= b end
  if op == "lt" then return a < b end
  if op == "le" then return a <= b end
  if op == "gt" then return a > b end
  return a >= b
end }

B["core.compare.text@1"] = { check = function(ctx)
  local a, b = ctx:text("a"), ctx:text("b")
  local op = ctx:enum("op")
  if op == "eq" then return a == b end
  if op == "ne" then return a ~= b end
  return a:find(b, 1, true) ~= nil
end }

-- ---- signals

B["core.variables.get@1"] = { get = function(ctx)
  return ctx.host.variables:get(R.parseScope(ctx:enum("scope")), ctx:text("name"), ctx.event.localScope)
end }
B["core.math.add@1"] = { get = function(ctx) return ctx:number("a") + ctx:number("b") end }
B["core.math.subtract@1"] = { get = function(ctx) return ctx:number("a") - ctx:number("b") end }
B["core.math.multiply@1"] = { get = function(ctx) return ctx:number("a") * ctx:number("b") end }
B["core.text.concat@1"] = { get = function(ctx)
  local parts = ctx:values("parts")
  local out = {}
  for i = 1, #parts do out[i] = V.toText(parts[i]) end
  return table.concat(out)
end }
B["core.args.param@1"] = { get = function(ctx)
  local v = ctx.args.params[ctx:text("name")]
  if v == nil then return V.null end
  return v
end }
B["core.time.now@1"] = { get = function(ctx) return ctx:now(ctx:enum("clock")) end }
B["core.time.frame@1"] = { get = function(ctx) return ctx.host.frame end }

local M = {}

M.behaviours = B

-- Adds the core nodes to a catalog.
function M.addTo(catalog)
  return catalog:addFromJson(require(base .. "nodes.core_catalog"), B)
end

return M
