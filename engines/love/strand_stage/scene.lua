-- Strand Stage for Lua: scene files (spec/scene-v0.md) and colors. A port of the C# SceneDocument:
-- the same checks and the same error paths.

local json = require("strand.json")
local V = require("strand.value")

local M = {}

M.FORMAT = "strand.scene/0"

-- ---------------------------------------------------------------------------------------------
-- Colors: r, g, b, a in 0..1

local Color = {}
M.Color = Color

function Color.new(r, g, b, a) return { r = r, g = g, b = b, a = a or 1 } end
Color.WHITE = Color.new(1, 1, 1, 1)
Color.BLACK = Color.new(0, 0, 0, 1)

function Color.parse(text, fallback)
  local r, g, b, a = V.parseColor(text)
  if not r then return fallback end
  return Color.new(r, g, b, a)
end

function Color.withAlpha(c, a) return Color.new(c.r, c.g, c.b, a) end

function Color.lerp(a, b, k)
  return Color.new(a.r + (b.r - a.r) * k, a.g + (b.g - a.g) * k, a.b + (b.b - a.b) * k, a.a + (b.a - a.a) * k)
end

-- Round half to even, like .NET's Math.Round.
local function roundEven(x)
  local f = math.floor(x)
  local d = x - f
  if d > 0.5 then return f + 1 end
  if d < 0.5 then return f end
  if f % 2 == 0 then return f end
  return f + 1
end
M.roundEven = roundEven

function Color.toHex(c)
  local function h(v) return string.format("%02X", roundEven(math.max(0, math.min(1, v)) * 255)) end
  return "#" .. h(c.r) .. h(c.g) .. h(c.b) .. (c.a >= 0.999 and "" or h(c.a))
end

function Color.equals(a, b) return a.r == b.r and a.g == b.g and a.b == b.b and a.a == b.a end

-- ---------------------------------------------------------------------------------------------
-- Reading scenes. Errors are raised as text: "path: what is wrong".

local SHAPES = { rect = true, ellipse = true, sprite = true, none = true }
local SHAPE_LIST = "rect, ellipse, sprite, none"
local COLLIDERS = { none = true, area = true, solid = true }
local COLLIDER_LIST = "none, area, solid"

local function fail(text) error(text, 0) end

local function vec2(v, path)
  if not json.isArray(v) or #v ~= 2 or type(v[1]) ~= "number" or type(v[2]) ~= "number" then
    fail(path .. ": expected [x, y]")
  end
  return { x = v[1], y = v[2] }
end

local function color(v, path)
  local c = type(v) == "string" and Color.parse(v, nil) or nil
  if not c then fail(path .. ': expected a color like "#FF8800"') end
  return c
end

local function number(v, path)
  if type(v) ~= "number" then fail(path .. ": expected a number") end
  return v
end

local function bool(v, path)
  if type(v) ~= "boolean" then fail(path .. ": expected true or false") end
  return v
end

local function text(v, path)
  if type(v) ~= "string" then fail(path .. ": expected text") end
  return v
end

local function oneOf(v, path, values, list)
  local s = text(v, path)
  if not values[s] then fail(path .. ": expected one of " .. list) end
  return s
end

local function pairsOf(o)
  local list = {}
  for k, v in json.pairs(o) do list[#list + 1] = { k, v } end
  return list
end

local readObjects

local function readEvent(e, path)
  if not json.isObject(e) then fail(path .. ": expected an object") end
  local data = { references = {} }
  if e.document ~= nil then
    if not json.isObject(e.document) then fail(path .. "/document: expected an Event document") end
    data.document = e.document
  end
  if e.file ~= nil then data.file = text(e.file, path .. "/file") end
  if (data.document == nil) == (data.file == nil) then fail(path .. ": give either document or file") end
  if e.references ~= nil then
    if not json.isArray(e.references) then fail(path .. "/references: expected a list") end
    for i, r in ipairs(e.references) do data.references[i] = text(r, path .. "/references") end
  end
  return data
end

-- A new object description with the defaults of the format.
function M.newObjectData(name)
  return {
    name = name or "", position = { x = 0, y = 0 }, size = { x = 0, y = 0 }, rotation = 0, scale = { x = 1, y = 1 },
    shape = "rect", sprite = nil, color = Color.WHITE, text = "", textColor = Color.BLACK, textSize = 20,
    layer = 0, active = true, visible = true, tags = {}, collider = "none", locals = {}, save = nil,
    events = {}, children = {},
  }
end

local function readObject(o, path)
  if not json.isObject(o) then fail(path .. ": expected an object") end
  local name = type(o.name) == "string" and o.name or ""
  if name == "" or name:find("/", 1, true) then fail(path .. "/name: expected a name without '/'") end
  local data = M.newObjectData(name)
  for key, v in json.pairs(o) do
    local at = path .. "/" .. key
    if key == "name" then -- read above
    elseif key == "position" then data.position = vec2(v, at)
    elseif key == "size" then data.size = vec2(v, at)
    elseif key == "rotation" then data.rotation = number(v, at)
    elseif key == "scale" then data.scale = vec2(v, at)
    elseif key == "shape" then data.shape = oneOf(v, at, SHAPES, SHAPE_LIST)
    elseif key == "sprite" then data.sprite = text(v, at)
    elseif key == "color" then data.color = color(v, at)
    elseif key == "text" then data.text = text(v, at)
    elseif key == "textColor" then data.textColor = color(v, at)
    elseif key == "textSize" then data.textSize = number(v, at)
    elseif key == "layer" then
      local n = number(v, at)
      data.layer = n >= 0 and math.floor(n) or math.ceil(n)
    elseif key == "active" then data.active = bool(v, at)
    elseif key == "visible" then data.visible = bool(v, at)
    elseif key == "tags" then
      if not json.isArray(v) then fail(at .. ": expected a list of tags") end
      for i, t in ipairs(v) do data.tags[i] = text(t, at) end
    elseif key == "collider" then data.collider = oneOf(v, at, COLLIDERS, COLLIDER_LIST)
    elseif key == "locals" then
      if not json.isObject(v) then fail(at .. ": expected an object") end
      data.locals = pairsOf(v)
    elseif key == "save" then
      if not json.isObject(v) then fail(at .. ": expected an object") end
      data.save = {
        id = type(v.id) == "string" and v.id or "",
        locals = type(v.locals) ~= "boolean" or v.locals,
        transform = v.transform == true,
        active = v.active == true,
      }
    elseif key == "events" then
      if not json.isArray(v) then fail(at .. ": expected a list of Events") end
      for i, e in ipairs(v) do data.events[i] = readEvent(e, at .. "/" .. (i - 1)) end
    elseif key == "children" then
      readObjects(v, at, data.children)
    elseif key:sub(1, 2) ~= "x-" then
      fail(at .. ": unknown field")
    end
  end
  return data
end

function readObjects(list, path, into)
  if not json.isArray(list) then fail(path .. ": expected a list of objects") end
  for i, o in ipairs(list) do into[#into + 1] = readObject(o, path .. "/" .. (i - 1)) end
end

-- Reads a scene from JSON text or decoded JSON. Raises an error naming the path on bad input.
function M.read(j)
  if type(j) == "string" then j = json.decode(j) end
  if not json.isObject(j) then fail("A scene must be a JSON object") end
  if j.format ~= M.FORMAT then fail("format: expected " .. M.FORMAT) end
  local scene = {
    name = type(j.name) == "string" and j.name or "Scene",
    size = { x = 960, y = 540 },
    background = Color.new(0.12, 0.12, 0.14, 1),
    variables = {},
    objects = {},
  }
  if j.size ~= nil then scene.size = vec2(j.size, "size") end
  if j.background ~= nil then scene.background = color(j.background, "background") end
  if j.variables ~= nil then
    if not json.isObject(j.variables) then fail("variables: expected an object") end
    scene.variables = pairsOf(j.variables)
  end
  if j.objects ~= nil then readObjects(j.objects, "objects", scene.objects) end
  return scene
end

-- ---------------------------------------------------------------------------------------------
-- Paths

local function isAbsolute(p) return p:sub(1, 1) == "/" or p:sub(1, 1) == "\\" or p:match("^%a:[/\\]") ~= nil end
M.isAbsolute = isAbsolute

-- Joins and normalizes a path (forward slashes; keeps a Windows drive).
function M.fullPath(folder, path)
  local p = path
  if not isAbsolute(p) and folder ~= nil and folder ~= "" then p = folder .. "/" .. p end
  p = p:gsub("\\", "/")
  local absolute = isAbsolute(p)
  local drive = p:match("^(%a:)/") or ""
  if drive ~= "" then p = p:sub(3) end
  local parts = {}
  for part in p:gmatch("[^/]+") do
    if part == ".." then
      if #parts > 0 and parts[#parts] ~= ".." then table.remove(parts) end
    elseif part ~= "." then
      parts[#parts + 1] = part
    end
  end
  local prefix = drive ~= "" and (drive .. "/") or (absolute and "/" or "")
  return prefix .. table.concat(parts, "/")
end

function M.dirName(path)
  return path:match("^(.*)/[^/]*$") or ""
end

function M.fileName(path)
  return path:match("([^/\\]*)$")
end

return M
