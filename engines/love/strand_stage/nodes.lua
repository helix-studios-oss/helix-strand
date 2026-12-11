-- Strand Stage for Lua: behaviour of the stage.* nodes. Titles, parameters and presentation come
-- from stage_catalog.lua, generated from the C# Stage catalog.

local strand = require("strand")
local V = strand.value
local R = strand.runtime
local Step = strand.Step
local Color = require("strand_stage.scene").Color

local function World() return require("strand_stage.world") end

local B = {}

B["stage.physics.on-enter@1"] = {}
B["stage.physics.on-exit@1"] = {}
B["stage.pointer.on-click@1"] = {}

local function v2(v) return v[1], (#v > 1 and v[2] or 0) end

B["stage.object.set-active@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  w:object(ctx, "target"):setActive(ctx:bool("active"))
  return Step.next
end } }

B["stage.object.set-visible@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  w:object(ctx, "target").visible = ctx:bool("visible")
  return Step.next
end } }

B["stage.object.destroy@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  w:destroy(w:object(ctx, "target"), ctx:number("delay"))
  return Step.next
end } }

B["stage.object.spawn@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  local template = w:object(ctx, "template")
  local at = w:object(ctx, "at")
  local x, y = at:worldPosition()
  local ox, oy = v2(ctx:vector("offset"))
  w:spawn(template, x + ox, y + oy, at:worldRotation())
  return Step.next
end } }

B["stage.object.set-color@1"] = { instruction = { enter = function(_, ctx)
  local obj = World().of(ctx):object(ctx, "target")
  obj.color = Color.parse(ctx:color("color"), obj.color)
  return Step.next
end } }

B["stage.ui.show-message@1"] = { instruction = { enter = function(_, ctx)
  World().of(ctx):showMessage(V.toText(ctx:any("text")), ctx:number("seconds"))
  return Step.next
end } }

B["stage.ui.set-text@1"] = { instruction = { enter = function(_, ctx)
  World().of(ctx):object(ctx, "target").text = V.toText(ctx:any("text"))
  return Step.next
end } }

local function collect(obj, children, into)
  for _, ev in ipairs(obj.events) do into[#into + 1] = ev end
  if not children then return end
  for _, child in ipairs(obj.children) do
    if not child.destroyed and child.activeSelf then collect(child, true, into) end
  end
end

B["stage.event.send-command@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  local target = w:object(ctx, "target")
  local command = ctx:text("command")
  local owner = ctx.event.owner
  local sender = getmetatable(owner) == World().StageEvent and owner.object or nil
  local events = {}
  collect(target, ctx:bool("children"), events)
  for _, ev in ipairs(events) do
    if ev.instance then ev.instance:sendCommand(command, sender) end
  end
  return Step.next
end } }

B["stage.scene.load@1"] = { instruction = { enter = function(_, ctx)
  local w = World().of(ctx)
  local path = ctx:text("scene")
  if not w.files.exists(w:assetPath(path)) then
    R.fail("invalid-value", "Load scene: there is no scene file at '" .. path .. "'")
  end
  w:requestScene(path)
  return Step.next
end } }

B["stage.scene.reload@1"] = { instruction = { enter = function(_, ctx)
  World().of(ctx):requestReload()
  return Step.next
end } }

B["stage.object.keep-moving@1"] = { instruction = {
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
    local vx, vy = v2(ctx:vector("velocity"))
    local sx, sy = vx * dt, vy * dt
    if ctx:enum("space") == "self" then
      local a = obj:worldRotation() * math.pi / 180
      local c, s = math.cos(a), math.sin(a)
      sx, sy = sx * c - sy * s, sx * s + sy * c
    end
    obj.world:move(obj, sx, sy)
    return Step.running
  end,
} }

B["stage.object.is-active@1"] = { check = function(ctx)
  return World().of(ctx):object(ctx, "target"):activeInHierarchy()
end }

B["stage.object.has-tag@1"] = { check = function(ctx)
  return World().of(ctx):object(ctx, "target"):hasTag(ctx:text("tag"))
end }

B["stage.physics.is-touching@1"] = { check = function(ctx)
  local w = World().of(ctx)
  local obj = w:object(ctx, "target")
  local tag = ctx:text("tag")
  for _, other in ipairs(w:overlapping(obj, 0.5)) do
    if tag == "" or other:hasTag(tag) then return true end
  end
  return false
end }

B["stage.random.chance@1"] = { check = function(ctx)
  return World().of(ctx).random() * 100 < ctx:number("percent")
end }

B["stage.object.position@1"] = { get = function(ctx)
  local x, y = World().of(ctx):object(ctx, "target"):worldPosition()
  return V.vector({ x, y, 0 })
end }

B["stage.object.name@1"] = { get = function(ctx)
  return World().of(ctx):object(ctx, "target").name
end }

B["stage.random.number@1"] = { get = function(ctx)
  local random = World().of(ctx).random
  local min, max = ctx:number("min"), ctx:number("max")
  if max < min then min, max = max, min end
  if ctx:bool("whole") then
    local lo, hi = math.ceil(min), math.floor(max)
    if hi < lo then return lo end
    return lo + math.floor(random() * (hi - lo + 1))
  end
  return min + (max - min) * random()
end }

B["stage.math.vector@1"] = { get = function(ctx)
  return V.vector({ ctx:number("x"), ctx:number("y"), ctx:number("z") })
end }

return { behaviours = B }
