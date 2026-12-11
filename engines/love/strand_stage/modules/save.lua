-- Strand Stage for Lua: the Save module (save.*): saves global variables and the objects marked
-- with "save" in the scene (local variables, transform, active) to numbered slots, in the
-- strand.save/0 format the C# Stage writes.
--
-- Slots live in world.saveFolder through world.saveStore, a table with
--   exists(path), read(path), write(path, text), remove(path), makeFolder(path)
-- The default uses Lua's io and os; strand_love uses love.filesystem instead.

local strand = require("strand")
local json = strand.json
local V = strand.value
local R = strand.runtime
local Step = strand.Step

local M = {}

M.FORMAT = "strand.save/0"
M.ON_LOADED = "save.game.on-load@1"

local SERVICE = "strand_stage.saves"

local function World() return require("strand_stage.world") end

-- The default store: plain files.
local function fileStore()
  local windows = package.config:sub(1, 1) == "\\"
  return {
    exists = function(path)
      local f = io.open(path, "rb")
      if f then f:close() return true end
      return false
    end,
    read = function(path)
      local f = assert(io.open(path, "rb"))
      local text = f:read("*a")
      f:close()
      return text
    end,
    write = function(path, text)
      local f, err = io.open(path, "wb")
      if not f then error(err, 0) end
      f:write(text)
      f:close()
    end,
    remove = function(path) os.remove(path) end,
    makeFolder = function(path)
      if windows then os.execute('mkdir "' .. path:gsub("/", "\\") .. '" 2>NUL')
      else os.execute("mkdir -p '" .. path:gsub("'", "'\\''") .. "'") end
    end,
  }
end
M.fileStore = fileStore

local Saves = {}
Saves.__index = Saves
M.Saves = Saves

function Saves.new(world)
  return setmetatable({ world = world, objectParts = {}, objectOrder = {}, globalParts = {}, globalOrder = {} }, Saves)
end

function Saves.of(ctx)
  return ctx.host:service(SERVICE, function() return Saves.new(World().of(ctx)) end)
end

function Saves.ofWorld(world)
  return world.host:service(SERVICE, function() return Saves.new(world) end)
end

-- Lets a module save its own data per object: write(obj) -> JSON or nil, read(obj, json).
function Saves:registerObjectPart(key, write, read)
  if not self.objectParts[key] then self.objectOrder[#self.objectOrder + 1] = key end
  self.objectParts[key] = { write = write, read = read }
end

-- Lets a module save its own global data: write() -> JSON or nil, read(json).
function Saves:registerGlobalPart(key, write, read)
  if not self.globalParts[key] then self.globalOrder[#self.globalOrder + 1] = key end
  self.globalParts[key] = { write = write, read = read }
end

function Saves:store()
  local w = self.world
  w.saveStore = w.saveStore or fileStore()
  return w.saveStore
end

function Saves:pathOf(slot) return self.world.saveFolder .. "/slot-" .. string.format("%d", slot) .. ".json" end
function Saves:exists(slot) return self:store().exists(self:pathOf(slot)) end
function Saves:delete(slot)
  if self:exists(slot) then self:store().remove(self:pathOf(slot)) end
end

-- The save key of an object: its save id, or its path. Nil when it is not saved.
function M.keyOf(obj)
  if obj.save == nil then return nil end
  if obj.save.id ~= "" then return obj.save.id end
  return obj:path()
end

local function round5(d)
  local m = d * 100000
  local r = m >= 0 and math.floor(m + 0.5) or math.ceil(m - 0.5)
  return r / 100000
end

local function vectorJson(c)
  local a = json.array()
  for i = 1, #c do a[i] = round5(c[i]) end
  return a
end

local function toJson(v)
  local k = V.kind(v)
  if k == "number" or k == "text" or k == "bool" then return v end
  if k == "vector" then return vectorJson(v) end
  return nil -- references and lists are not saved in v0
end

local function writeValues(values)
  local names = {}
  for name in pairs(values) do names[#names + 1] = name end
  table.sort(names)
  local o = json.object()
  for _, name in ipairs(names) do
    local j = toJson(values[name])
    if j ~= nil then json.set(o, name, j) end
  end
  return o
end

local function toValue(j)
  local t = type(j)
  if t == "number" or t == "string" or t == "boolean" then return j end
  if json.isArray(j) then
    local c = {}
    for i = 1, #j do c[i] = type(j[i]) == "number" and j[i] or 0 end
    return V.vector(c)
  end
  return V.null
end

local function utcNow()
  return os.date("!%Y-%m-%dT%H:%M:%SZ")
end

function Saves:save(slot, includeGlobals)
  local world, host = self.world, self.world.host
  local root = json.object({
    "format", M.FORMAT,
    "savedAt", utcNow(),
    "scene", world.scenePath and require("strand_stage.scene").fileName(world.scenePath) or (world.scene and world.scene.name or ""),
  })
  if includeGlobals ~= false then json.set(root, "globals", writeValues(host.variables:snapshot("global"))) end
  local objects = json.object()
  local seen = {}
  for _, obj in ipairs(world:allObjects()) do
    local key = M.keyOf(obj)
    if key and not obj.destroyed and not seen[key] then
      seen[key] = true
      local save = obj.save
      local entry = json.object()
      if save.locals then json.set(entry, "locals", writeValues(host.variables:snapshot("local", obj))) end
      if save.transform then
        local x, y = obj:worldPosition()
        json.set(entry, "position", vectorJson({ x, y, 0 }))
        json.set(entry, "rotation", vectorJson({ 0, 0, obj:worldRotation() }))
        json.set(entry, "scale", vectorJson({ obj.scale.x, obj.scale.y, 1 }))
      end
      if save.active then json.set(entry, "active", obj.activeSelf) end
      for _, partKey in ipairs(self.objectOrder) do
        local ok, data = pcall(self.objectParts[partKey].write, obj)
        if not ok then world:log("error", "Save part " .. partKey .. ": " .. tostring(data))
        elseif data ~= nil then json.set(entry, partKey, data) end
      end
      json.set(objects, key, entry)
    end
  end
  json.set(root, "objects", objects)
  local modules = json.object()
  local any = false
  for _, partKey in ipairs(self.globalOrder) do
    local ok, data = pcall(self.globalParts[partKey].write)
    if not ok then world:log("error", "Save part " .. partKey .. ": " .. tostring(data))
    elseif data ~= nil then
      json.set(modules, partKey, data)
      any = true
    end
  end
  if any then json.set(root, "modules", modules) end
  local store = self:store()
  local ok, err = pcall(function()
    store.makeFolder(world.saveFolder)
    store.write(self:pathOf(slot), json.encode(root))
  end)
  if not ok then
    R.fail("invalid-value", "Save game: " .. self:pathOf(slot) .. " could not be written (" .. tostring(err) .. ")")
  end
end

local function v3(data, key)
  local v = data[key]
  if not json.isArray(v) or #v ~= 3 then return nil end
  for i = 1, 3 do if type(v[i]) ~= "number" then return nil end end
  return v
end

function Saves:readValues(values, scope, owner)
  local vars = self.world.host.variables
  for name, j in json.pairs(values) do
    local value = toValue(j)
    if value ~= V.null then
      local found, current = vars:tryGet(scope, name, owner)
      if found and V.typeName(current) ~= V.typeName(value) then vars:remove(scope, name, owner) end
      vars:set(scope, name, value, owner)
    end
  end
end

function Saves:load(slot)
  if not self:exists(slot) then return false end
  local world = self.world
  local root = json.decode(self:store().read(self:pathOf(slot)))
  if not json.isObject(root) or root.format ~= M.FORMAT then
    R.fail("invalid-value", "Slot " .. slot .. " is not a Strand save file")
  end
  if json.isObject(root.globals) then self:readValues(root.globals, "global", nil) end
  if json.isObject(root.objects) then
    local byKey = {}
    for _, obj in ipairs(world:allObjects()) do
      local key = M.keyOf(obj)
      if key and not obj.destroyed and not byKey[key] then byKey[key] = obj end
    end
    for key, data in json.pairs(root.objects) do
      local obj = byKey[key]
      if obj and json.isObject(data) then
        if json.isObject(data.locals) then self:readValues(data.locals, "local", obj) end
        local p = v3(data, "position")
        if p then obj:setWorldPosition(p[1], p[2]) end
        local r = v3(data, "rotation")
        if r then obj:setWorldRotation(r[3]) end
        local s = v3(data, "scale")
        if s then obj.scale = { x = s[1], y = s[2] } end
        if type(data.active) == "boolean" then obj:setActive(data.active) end
        for _, partKey in ipairs(self.objectOrder) do
          if data[partKey] ~= nil then
            local ok, err = pcall(self.objectParts[partKey].read, obj, data[partKey])
            if not ok then world:log("error", "Save part " .. partKey .. ": " .. tostring(err)) end
          end
        end
      end
    end
  end
  if json.isObject(root.modules) then
    for _, partKey in ipairs(self.globalOrder) do
      if root.modules[partKey] ~= nil then
        local ok, err = pcall(self.globalParts[partKey].read, root.modules[partKey])
        if not ok then world:log("error", "Save part " .. partKey .. ": " .. tostring(err)) end
      end
    end
  end
  return true
end

-- ---- nodes

local B = {}
M.behaviours = B

B["save.game.save@1"] = { instruction = { enter = function(_, ctx)
  Saves.of(ctx):save(ctx:integer("slot"), ctx:bool("globals"))
  return Step.next
end } }

B["save.game.load@1"] = { instruction = { enter = function(_, ctx)
  if not Saves.of(ctx):load(ctx:integer("slot")) then return Step.fail end
  ctx.host:fireAll(M.ON_LOADED, nil, function() return R.emptyArgs end)
  return Step.next
end } }

B["save.game.delete@1"] = { instruction = { enter = function(_, ctx)
  Saves.of(ctx):delete(ctx:integer("slot"))
  return Step.next
end } }

B["save.game.exists@1"] = { check = function(ctx) return Saves.of(ctx):exists(ctx:integer("slot")) end }

B[M.ON_LOADED] = {}

function M.setUp(world) Saves.ofWorld(world) end

return M
