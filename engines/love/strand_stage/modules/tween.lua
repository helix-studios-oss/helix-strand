-- Strand Stage for Lua: the Tween module (tween.*): moves, turns, scales, tints and fades objects
-- over time with easing.

local strand = require("strand")
local Step = strand.Step
local Easing = require("strand_stage.easing")
local Color = require("strand_stage.scene").Color

local M = {}

local SERVICE = "strand_stage.tweens"

local function World() return require("strand_stage.world") end

-- ---- tweens

local Handle = {}
Handle.__index = Handle

function Handle:complete()
  if self.done then return end
  if not self.target.destroyed and self.apply then self.apply(1) end
  self.done = true
end

function Handle:kill() self.done = true end

function Handle:step(dt, realDt)
  if self.done then return end
  if self.target.destroyed then self.done = true return end
  self.elapsed = self.elapsed + (self.realTime and realDt or dt)
  local k = self.duration <= 0 and 1 or math.min(1, self.elapsed / self.duration)
  if self.apply then self.apply(Easing.evaluate(self.ease, k)) end
  if k >= 1 then self.done = true end
end

local Tweens = {}
Tweens.__index = Tweens
M.Tweens = Tweens

function Tweens.new(world) return setmetatable({ world = world, active = {} }, Tweens) end

function Tweens.of(ctx)
  return ctx.host:service(SERVICE, function() return Tweens.new(World().of(ctx)) end)
end

function Tweens.ofWorld(world)
  return world.host:service(SERVICE, function() return Tweens.new(world) end)
end

-- Starts a tween of one property of an object; a tween of the same property ends first.
function Tweens:start(target, property, duration, ease, realTime, apply)
  for _, t in ipairs(self.active) do
    if t.target == target and t.property == property then t:kill() end
  end
  local handle = setmetatable({
    target = target, property = property, elapsed = 0, duration = duration, ease = ease,
    realTime = realTime, apply = apply, done = false,
  }, Handle)
  self.active[#self.active + 1] = handle
  if duration <= 0 then handle:complete() end
  return handle
end

function Tweens:kill(target)
  local count = 0
  for _, t in ipairs(self.active) do
    if not t.done and t.target == target then
      t:kill()
      count = count + 1
    end
  end
  return count
end

function Tweens:isTweening(target)
  for _, t in ipairs(self.active) do
    if not t.done and t.target == target then return true end
  end
  return false
end

function Tweens:step(dt, realDt)
  local i = 1
  while i <= #self.active do
    local t = self.active[i]
    local ok, err = pcall(t.step, t, dt, realDt)
    if not ok then
      t:kill()
      self.world:log("error", "Tween: " .. tostring(err))
    end
    i = i + 1
  end
  local keep = {}
  for _, t in ipairs(self.active) do
    if not t.done then keep[#keep + 1] = t end
  end
  self.active = keep
end

-- ---- instructions

-- A tween instruction: begin(self, ctx, tweens, target, duration, ease, realTime) returns a handle.
local function tweenInstruction(begin)
  return {
    enter = function(self, ctx)
      local target = World().of(ctx):object(ctx, "target")
      self.handle = begin(self, ctx, Tweens.of(ctx), target, math.max(0, ctx:number("duration")), ctx:enum("ease"), ctx:enum("clock") == "real")
      if self.handle.done or ctx:enum("mode") == "continue" then return Step.next end
      return Step.running
    end,
    tick = function(self)
      if self.handle == nil or self.handle.done then return Step.next end
      return Step.running
    end,
    -- A canceled run stops the tween it was waiting for, so a restarted Event starts clean.
    cancel = function(self)
      if self.handle then self.handle:kill() end
    end,
  }
end

local function v2(v) return v[1], (#v > 1 and v[2] or 0) end

local function moveTo(absolute)
  return tweenInstruction(function(_, ctx, tweens, target, duration, ease, realTime)
    local isLocal = ctx:enum("space") == "local"
    local vx, vy = v2(ctx:vector(absolute and "position" or "offset"))
    if not absolute then
      -- Move by adds its offset bit by bit, so it combines with other movement on the same object.
      local applied = 0
      return tweens:start(target, "move-by", duration, ease, realTime, function(k)
        local sx, sy = vx * (k - applied), vy * (k - applied)
        applied = k
        if isLocal then
          target.position = { x = target.position.x + sx, y = target.position.y + sy }
        else
          local px, py = target:worldPosition()
          target:setWorldPosition(px + sx, py + sy)
        end
      end)
    end
    local fx, fy
    if isLocal then fx, fy = target.position.x, target.position.y else fx, fy = target:worldPosition() end
    return tweens:start(target, "position", duration, ease, realTime, function(k)
      local x, y = fx + (vx - fx) * k, fy + (vy - fy) * k
      if isLocal then target.position = { x = x, y = y } else target:setWorldPosition(x, y) end
    end)
  end)
end

local function shortestTurn(from, to)
  local d = math.fmod(to - from, 360)
  if d > 180 then d = d - 360 end
  if d < -180 then d = d + 360 end
  return d
end

local function rotateTo(absolute)
  return tweenInstruction(function(_, ctx, tweens, target, duration, ease, realTime)
    local angles = ctx:vector("angles")
    local z = #angles > 2 and angles[3] or 0
    local inWorld = ctx:enum("space") == "world"
    local from = inWorld and target:worldRotation() or target.rotation
    local to = absolute and (from + shortestTurn(from, z)) or (from + z)
    return tweens:start(target, "rotation", duration, ease, realTime, function(k)
      local a = from + (to - from) * k
      if inWorld then target:setWorldRotation(a) else target.rotation = a end
    end)
  end)
end

local B = {}
M.behaviours = B

B["tween.transform.move-to@1"] = { instruction = moveTo(true) }
B["tween.transform.move-by@1"] = { instruction = moveTo(false) }
B["tween.transform.rotate-to@1"] = { instruction = rotateTo(true) }
B["tween.transform.rotate-by@1"] = { instruction = rotateTo(false) }

B["tween.transform.scale-to@1"] = { instruction = tweenInstruction(function(_, ctx, tweens, target, duration, ease, realTime)
  local fx, fy = target.scale.x, target.scale.y
  local tx, ty = v2(ctx:vector("scale"))
  return tweens:start(target, "scale", duration, ease, realTime, function(k)
    target.scale = { x = fx + (tx - fx) * k, y = fy + (ty - fy) * k }
  end)
end) }

B["tween.renderer.color-to@1"] = { instruction = tweenInstruction(function(_, ctx, tweens, target, duration, ease, realTime)
  local from = target.color
  local to = Color.parse(ctx:color("color"), from)
  return tweens:start(target, "color", duration, ease, realTime, function(k)
    target.color = Color.lerp(from, to, k)
  end)
end) }

B["tween.renderer.fade@1"] = { instruction = tweenInstruction(function(_, ctx, tweens, target, duration, ease, realTime)
  local start = target.color.a
  local to = math.max(0, math.min(1, ctx:number("alpha")))
  return tweens:start(target, "color", duration, ease, realTime, function(k)
    target.color = Color.withAlpha(target.color, start + (to - start) * k)
  end)
end) }

B["tween.control.stop@1"] = { instruction = { enter = function(_, ctx)
  Tweens.of(ctx):kill(World().of(ctx):object(ctx, "target"))
  return Step.next
end } }

B["tween.control.is-tweening@1"] = { check = function(ctx)
  return Tweens.of(ctx):isTweening(World().of(ctx):object(ctx, "target"))
end }

function M.setUp(world)
  local tweens = Tweens.ofWorld(world)
  world.host:on("ticked", function() tweens:step(world.deltaTime, world.realDeltaTime) end)
end

return M
