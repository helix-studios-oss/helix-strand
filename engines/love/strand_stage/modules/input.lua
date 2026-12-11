-- Strand Stage for Lua: the Input module (input.*): bindings written like the Unity Input System's
-- paths ("<Keyboard>/space", "<Mouse>/leftButton", "<Gamepad>/buttonSouth"), plus "wasd", "arrows",
-- "<Gamepad>/leftStick" and several bindings joined with "|".

local strand = require("strand")
local V = strand.value
local Step = strand.Step

local M = {}

M.ON_PRESS = "input.button.on-press@1"
M.ON_RELEASE = "input.button.on-release@1"

local SERVICE = "strand_stage.input"
local ACTION_PREFIX = "action:"
local DEADZONE = 0.2

local function World() return require("strand_stage.world") end

local function split(text, sep)
  local parts = {}
  for part in (text .. sep):gmatch("(.-)" .. sep:gsub("%p", "%%%0")) do parts[#parts + 1] = part end
  return parts
end

local function trim(s) return (s:gsub("^%s+", ""):gsub("%s+$", "")) end

local function limit(x, y)
  local l2 = x * x + y * y
  if l2 > 1 then
    local l = math.sqrt(l2)
    return x / l, y / l
  end
  return x, y
end
M.limit = limit

local Binding = {}
Binding.__index = Binding
M.Binding = Binding

function Binding.new(world) return setmetatable({ world = world }, Binding) end

function Binding.of(ctx)
  return ctx.host:service(SERVICE, function() return Binding.new(World().of(ctx)) end)
end

function Binding.ofWorld(world)
  return world.host:service(SERVICE, function() return Binding.new(world) end)
end

function Binding:device() return self.world.input end

function Binding:isHeld(binding)
  if binding == nil or binding == "" then return false end
  if binding:find("|", 1, true) then
    for _, part in ipairs(split(binding, "|")) do
      if self:isHeld(trim(part)) then return true end
    end
    return false
  end
  if binding == "wasd" or binding == "arrows" then
    local x, y = self:vector(binding)
    return x * x + y * y > 0.01
  end
  local world = self.world
  if world:hasSimulated() and world:isSimulated(binding) then return true end
  if binding:sub(1, #ACTION_PREFIX) == ACTION_PREFIX then
    local action = binding:sub(#ACTION_PREFIX + 1)
    if not action:find(",", 1, true) then return false end
    local x, y = self:vector(binding)
    return x * x + y * y > 0.01
  end
  local slash = binding:find("/", 1, true)
  if not slash then return false end
  local device, name = binding:sub(1, slash - 1), binding:sub(slash + 1)
  local d = self:device()
  if device == "<Keyboard>" then return d.isKeyDown(name) end
  if device == "<Mouse>" then return d.isMouseDown(name) end
  if device == "<Gamepad>" then return self:gamepadHeld(name) end
  return false
end

-- A direction from a binding: x right, y up, length at most 1.
function Binding:vector(binding)
  if binding == nil or binding == "" then return 0, 0 end
  if binding:find("|", 1, true) then
    local sx, sy = 0, 0
    for _, part in ipairs(split(binding, "|")) do
      local x, y = self:vector(trim(part))
      sx, sy = sx + x, sy + y
    end
    return limit(sx, sy)
  end
  if binding == "wasd" then return self:keys("w", "s", "a", "d") end
  if binding == "arrows" then return self:keys("upArrow", "downArrow", "leftArrow", "rightArrow") end
  local world = self.world
  if binding:sub(1, #ACTION_PREFIX) == ACTION_PREFIX then
    local names = split(binding:sub(#ACTION_PREFIX + 1), ",")
    local function s(n) return world:isSimulated(ACTION_PREFIX .. trim(n)) and 1 or 0 end
    if #names == 4 then return limit(s(names[2]) - s(names[1]), s(names[4]) - s(names[3])) end
    return s(names[1]), 0
  end
  local d = self:device()
  if binding:sub(1, 10) == "<Gamepad>/" then
    local name = binding:sub(11)
    if name == "leftStick" then return self:stick("leftX", "leftY") end
    if name == "rightStick" then return self:stick("rightX", "rightY") end
    if name == "dpad" then
      local x = (self:gamepadHeld("dpad/right") and 1 or 0) - (self:gamepadHeld("dpad/left") and 1 or 0)
      local y = (self:gamepadHeld("dpad/up") and 1 or 0) - (self:gamepadHeld("dpad/down") and 1 or 0)
      return limit(x, y)
    end
    if name == "leftTrigger" then return d.gamepadAxis("leftTrigger"), 0 end
    if name == "rightTrigger" then return d.gamepadAxis("rightTrigger"), 0 end
  end
  return self:isHeld(binding) and 1 or 0, 0
end

function Binding:keys(up, down, left, right)
  local x = (self:isHeld("<Keyboard>/" .. right) and 1 or 0) - (self:isHeld("<Keyboard>/" .. left) and 1 or 0)
  local y = (self:isHeld("<Keyboard>/" .. up) and 1 or 0) - (self:isHeld("<Keyboard>/" .. down) and 1 or 0)
  return limit(x, y)
end

function Binding:stick(ax, ay)
  local d = self:device()
  local x, y = d.gamepadAxis(ax), d.gamepadAxis(ay)
  if math.sqrt(x * x + y * y) < DEADZONE then return 0, 0 end
  return limit(x, y)
end

function Binding:gamepadHeld(name)
  local d = self:device()
  if name == "leftTrigger" then return d.gamepadAxis("leftTrigger") > 0.5 end
  if name == "rightTrigger" then return d.gamepadAxis("rightTrigger") > 0.5 end
  if name == "leftStick" then
    local x, y = self:stick("leftX", "leftY")
    return x ~= 0 or y ~= 0
  end
  if name == "rightStick" then
    local x, y = self:stick("rightX", "rightY")
    return x ~= 0 or y ~= 0
  end
  return d.isGamepadDown(name)
end

-- ---- nodes

local B = {}
M.behaviours = B

B[M.ON_PRESS] = {}
B[M.ON_RELEASE] = {}

B["input.button.is-held@1"] = { check = function(ctx) return Binding.of(ctx):isHeld(ctx:text("binding")) end }

B["input.axis.vector@1"] = { get = function(ctx)
  local x, y = Binding.of(ctx):vector(ctx:text("binding"))
  return V.vector({ x, y })
end }

B["input.pointer.position@1"] = { get = function(ctx)
  local x, y = World().of(ctx).input.pointer()
  return V.vector({ x, y })
end }

local function clamp(v, min, max)
  if max < min then return (min + max) / 2 end
  return math.max(min, math.min(max, v))
end

B["input.move.with-input@1"] = { instruction = {
  enter = function(self, ctx)
    self.obj = World().of(ctx):object(ctx, "target")
    self.last = ctx:now("game")
    return Step.running
  end,
  tick = function(self, ctx)
    local obj = self.obj
    if obj == nil or obj.destroyed then return Step.next end
    local now = ctx:now("game")
    local dt = now - self.last
    self.last = now
    local x, y = limit(Binding.of(ctx):vector(ctx:text("binding")))
    local k = ctx:number("speed") * dt
    -- Screen y points down, so "up" subtracts.
    local world = obj.world
    world:move(obj, x * k, -y * k)
    if ctx:bool("onScreen") and world.scene then
      local margin = ctx:number("margin")
      local w, h = obj:worldSize()
      local size = world.scene.size
      local px, py = obj:worldPosition()
      obj:setWorldPosition(
        clamp(px, w / 2 + margin, size.x - w / 2 - margin),
        clamp(py, h / 2 + margin, size.y - h / 2 - margin))
    end
    return Step.running
  end,
} }

-- ---- On press and On release

local function bindingOf(trigger)
  local found, b = trigger:literal("binding")
  if found and type(b) == "string" then return b end
  return ""
end

function M.setUp(world)
  local binding = Binding.ofWorld(world)
  local held = {}
  world.host:on("ticked", function()
    local bindings, list = {}, {}
    for _, ev in ipairs(world.host.events) do
      if ev.enabled then
        for _, t in ipairs(ev.compiled.triggers) do
          if t.enabled and (t.desc.id == M.ON_PRESS or t.desc.id == M.ON_RELEASE) then
            local b = bindingOf(t)
            if not bindings[b] then
              bindings[b] = true
              list[#list + 1] = b
            end
          end
        end
      end
    end
    local pressed, released = {}, {}
    local anyPressed, anyReleased = false, false
    for _, b in ipairs(list) do
      local now = binding:isHeld(b)
      local before = held[b] == true
      held[b] = now
      if now and not before then pressed[b] = true anyPressed = true end
      if not now and before then released[b] = true anyReleased = true end
    end
    local empty = function() return strand.runtime.emptyArgs end
    if anyPressed then world.host:fireAll(M.ON_PRESS, function(_, t) return pressed[bindingOf(t)] == true end, empty) end
    if anyReleased then world.host:fireAll(M.ON_RELEASE, function(_, t) return released[bindingOf(t)] == true end, empty) end
  end)
end

return M
