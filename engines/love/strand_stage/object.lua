-- Strand Stage for Lua: scene objects. A port of the C# StageObject: pixels, y down, position =
-- center relative to the parent, rotation in degrees clockwise.

local Scene = require("strand_stage.scene")
local Color = Scene.Color

local Object = {}
Object.__index = Object

local RAD = math.pi / 180

local function copyVec(v) return { x = v.x, y = v.y } end

function Object.new(world, data, parent)
  local tags = {}
  for i, t in ipairs(data.tags) do tags[i] = t end
  return setmetatable({
    world = world, data = data, parent = parent, children = {}, events = {},
    name = data.name, position = copyVec(data.position), size = copyVec(data.size), rotation = data.rotation,
    scale = copyVec(data.scale), shape = data.shape, sprite = data.sprite, color = data.color, text = data.text,
    textColor = data.textColor, textSize = data.textSize, layer = data.layer, activeSelf = data.active,
    visible = data.visible, tags = tags, collider = data.collider, save = data.save, destroyed = false,
  }, Object)
end

function Object:__tostring() return self:path() end

function Object:activeInHierarchy()
  local o = self
  while o do
    if not o.activeSelf or o.destroyed then return false end
    o = o.parent
  end
  return true
end

function Object:visibleInHierarchy()
  local o = self
  while o do
    if not o.visible then return false end
    o = o.parent
  end
  return true
end

-- Turns the object on or off; its Events and those of its children follow.
function Object:setActive(value)
  if self.activeSelf == value or self.destroyed then return end
  local before = self:activeInHierarchy()
  self.activeSelf = value
  if self:activeInHierarchy() ~= before then self.world:activityChanged(self) end
end

function Object:path()
  if self.parent == nil then return self.name end
  return self.parent:path() .. "/" .. self.name
end

function Object:hasTag(tag)
  local lower = tag:lower()
  for _, t in ipairs(self.tags) do
    if t:lower() == lower then return true end
  end
  return false
end

-- ---- transforms (3x2 matrices with the System.Numerics layout: row vectors, p' = p * M)

local function multiply(a, b)
  return {
    a[1] * b[1] + a[2] * b[3], a[1] * b[2] + a[2] * b[4],
    a[3] * b[1] + a[4] * b[3], a[3] * b[2] + a[4] * b[4],
    a[5] * b[1] + a[6] * b[3] + b[5], a[5] * b[2] + a[6] * b[4] + b[6],
  }
end

local function transform(m, x, y)
  return x * m[1] + y * m[3] + m[5], x * m[2] + y * m[4] + m[6]
end

local function invert(m)
  local det = m[1] * m[4] - m[2] * m[3]
  if math.abs(det) < 1e-12 then return nil end
  local inv = 1 / det
  return {
    m[4] * inv, -m[2] * inv,
    -m[3] * inv, m[1] * inv,
    (m[3] * m[6] - m[5] * m[4]) * inv, (m[5] * m[2] - m[1] * m[6]) * inv,
  }
end

Object.multiply, Object.transform, Object.invert = multiply, transform, invert

function Object:localMatrix()
  local a = self.rotation * RAD
  local c, s = math.cos(a), math.sin(a)
  local sx, sy = self.scale.x, self.scale.y
  return { sx * c, sx * s, -sy * s, sy * c, self.position.x, self.position.y }
end

function Object:worldMatrix()
  local m = self:localMatrix()
  if self.parent == nil then return m end
  return multiply(m, self.parent:worldMatrix())
end

function Object:worldPosition()
  if self.parent == nil then return self.position.x, self.position.y end
  return transform(self.parent:worldMatrix(), self.position.x, self.position.y)
end

function Object:setWorldPosition(x, y)
  if self.parent == nil then
    self.position = { x = x, y = y }
    return
  end
  local inverse = invert(self.parent:worldMatrix())
  if inverse then x, y = transform(inverse, x, y) end
  self.position = { x = x, y = y }
end

function Object:worldRotation()
  if self.parent == nil then return self.rotation end
  return self.rotation + self.parent:worldRotation()
end

function Object:setWorldRotation(value)
  if self.parent == nil then self.rotation = value else self.rotation = value - self.parent:worldRotation() end
end

function Object:worldScale()
  if self.parent == nil then return self.scale.x, self.scale.y end
  local px, py = self.parent:worldScale()
  return self.scale.x * px, self.scale.y * py
end

function Object:worldSize()
  local sx, sy = self:worldScale()
  return math.abs(self.size.x * sx), math.abs(self.size.y * sy)
end

-- The axis-aligned box around the object: minX, minY, maxX, maxY (rotation is not applied).
function Object:bounds()
  local cx, cy = self:worldPosition()
  local w, h = self:worldSize()
  return cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2
end

function Object:worldAlpha()
  if self.parent == nil then return self.color.a end
  return self.color.a * self.parent:worldAlpha()
end

function Object:contains(px, py)
  local x0, y0, x1, y1 = self:bounds()
  if px < x0 or py < y0 or px > x1 or py > y1 then return false end
  if self.shape ~= "ellipse" then return true end
  local cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
  local rx, ry = (x1 - x0) / 2, (y1 - y0) / 2
  if rx <= 0 or ry <= 0 then return false end
  local dx, dy = (px - cx) / rx, (py - cy) / ry
  return dx * dx + dy * dy <= 1
end

function Object:overlaps(other, slack)
  slack = slack or 0
  local a0x, a0y, a1x, a1y = self:bounds()
  local b0x, b0y, b1x, b1y = other:bounds()
  return a0x < b1x + slack and b0x < a1x + slack and a0y < b1y + slack and b0y < a1y + slack
end

-- ---- hierarchy

function Object:isSelfOrChildOf(other)
  local o = self
  while o do
    if o == other then return true end
    o = o.parent
  end
  return false
end

-- Finds an object by a path relative to this one: "Child/Grandchild", ".." for the parent.
function Object:find(path)
  local at = self
  for part in (path .. "/"):gmatch("([^/]*)/") do
    if at == nil then return nil end
    if part ~= "" and part ~= "." then
      if part == ".." then at = at.parent else at = at:child(part) end
    end
  end
  if at == self then return nil end
  return at
end

function Object:child(name)
  for _, c in ipairs(self.children) do
    if not c.destroyed and c.name == name then return c end
  end
  return nil
end

function Object:addChild(child) self.children[#self.children + 1] = child end

function Object:removeChild(child)
  for i, c in ipairs(self.children) do
    if c == child then table.remove(self.children, i) return end
  end
end

-- This object and every descendant, parents first.
function Object:selfAndDescendants(into)
  into = into or {}
  into[#into + 1] = self
  local copy = {}
  for i, c in ipairs(self.children) do copy[i] = c end
  for _, c in ipairs(copy) do c:selfAndDescendants(into) end
  return into
end

Object.Color = Color

return Object
