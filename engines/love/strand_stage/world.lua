-- Strand Stage for Lua: a running scene. A port of the C# StageWorld: it owns a Strand Host, loads
-- scene files, turns objects on and off with their Events, fires overlap and click Triggers, moves
-- solid objects and keeps on-screen messages. It is engine-free: an engine gives it an input device
-- and an audio device, and draws its objects (strand_love does that for LÖVE).
--
--   input  { isKeyDown(key), isMouseDown(button), isGamepadDown(control), gamepadAxis(axis), pointer() -> x, y }
--   audio  { play(path, volume, pitch, loop) -> voice | nil }, voice { setVolume(v), isPlaying(), stop() }

local strand = require("strand")
local json = strand.json
local V = strand.value
local R = strand.runtime
local Compiler = strand.compiler
local Scene = require("strand_stage.scene")
local Object = require("strand_stage.object")

local World = {}
World.__index = World

World.MAX_MESSAGES = 4
World.SERVICE = "strand_stage.world"

local NO_INPUT = {
  isKeyDown = function() return false end,
  isMouseDown = function() return false end,
  isGamepadDown = function() return false end,
  gamepadAxis = function() return 0 end,
  pointer = function() return 0, 0 end,
}
World.NO_INPUT = NO_INPUT

local function noAudio()
  local a = { played = 0, lastPath = nil }
  function a.play(path)
    a.played = a.played + 1
    a.lastPath = path
    return nil
  end
  return a
end

-- A small seeded random generator (Park-Miller), so tests and replays can repeat a run.
local function newRandom(seed)
  local state = math.floor(seed or os.time()) % 2147483646 + 1
  return function()
    state = (state * 16807) % 2147483647
    return (state - 1) / 2147483646
  end
end
World.newRandom = newRandom

local function defaultLogger(level, text)
  if level == "info" then print("[Strand] " .. text)
  else io.stderr:write("[Strand] " .. level .. ": " .. text .. "\n") end
end

local function readFile(path)
  local f, err = io.open(path, "rb")
  if not f then error(err, 0) end
  local text = f:read("*a")
  f:close()
  return text
end
World.readFile = readFile

local function fileExists(path)
  local f = io.open(path, "rb")
  if f then f:close() return true end
  return false
end
World.fileExists = fileExists

-- The default file access: Lua's io. strand_love also reads the game's own files through
-- love.filesystem.
World.IO_FILES = { read = readFile, exists = fileExists }

local function errorText(e)
  if type(e) == "table" and e.message then return e.message end
  return tostring(e)
end

-- Built-in modules: Tween, Input, Audio and Save, with the ids of the Unity modules.
function World.builtInModules()
  return {
    require("strand_stage.modules.tween"),
    require("strand_stage.modules.input"),
    require("strand_stage.modules.audio"),
    (require("strand_stage.modules.save")),
  }
end

-- The Stage catalog: core nodes, stage.* nodes and the modules. Extra modules may add nodes with
-- module.addNodes(catalog).
function World.createCatalog(extraModules)
  local catalog = strand.coreCatalog()
  local behaviours = {}
  for id, b in pairs(require("strand_stage.nodes").behaviours) do behaviours[id] = b end
  for _, m in ipairs(World.builtInModules()) do
    for id, b in pairs(m.behaviours) do behaviours[id] = b end
  end
  catalog:addFromJson(require("strand_stage.stage_catalog"), behaviours)
  for _, m in ipairs(extraModules or {}) do
    if m.addNodes then m.addNodes(catalog) end
  end
  return catalog
end

-- options: { modules = {extra modules}, input, audio, random = fn, saveFolder, saveStore, files,
--            logger = fn(level, text), cwd }
function World.new(options)
  options = options or {}
  local modules = World.builtInModules()
  for _, m in ipairs(options.modules or {}) do modules[#modules + 1] = m end
  local world = setmetatable({
    modules = modules, roots = {}, destroyQueue = {}, delayedDestroys = {}, contacts = {}, messages = {},
    fileCache = {}, pendingScene = nil, pendingReload = false, pointerWasDown = false, pressed = nil,
    input = options.input or NO_INPUT, audio = options.audio or noAudio(), simulated = {},
    random = options.random or newRandom(), saveFolder = options.saveFolder or "saves",
    saveStore = options.saveStore, files = options.files or World.IO_FILES,
    logger = options.logger == nil and defaultLogger or options.logger, sceneLoadedListeners = {},
    scene = nil, scenePath = nil, cwd = options.cwd or os.getenv("PWD") or ".",
    deltaTime = 0, realDeltaTime = 0, frame = 0,
  }, World)
  world.folder = world.cwd
  world.catalog = World.createCatalog(options.modules)
  local host = strand.newHost(world.catalog)
  world.host = host
  host.objectResolver = function(ev, args, reference) return world:resolve(ev, args, reference) end
  host.objectNamer = World.nameOf
  host.logHandler = function(_, text, level) world:log(level, text) end
  host:on("nodeException", function(run, message) world:log("error", World.describe(run) .. ": " .. message) end)
  host:on("runFailed", function(run) world:onRunFailed(run) end)
  host:service(World.SERVICE, function() return world end)
  for _, m in ipairs(modules) do
    if m.setUp then m.setUp(world) end
  end
  return world
end

-- The world of a Host, or nil.
function World.ofHost(host) return host:tryService(World.SERVICE) end

-- The world of a node's run; ends the run with invalid-value when the Host has none.
function World.of(ctx)
  local w = ctx.host:tryService(World.SERVICE)
  if not w then R.fail("invalid-value", ctx.node.desc.title .. ": this Host has no Stage world") end
  return w
end

function World:onSceneLoaded(fn) self.sceneLoadedListeners[#self.sceneLoadedListeners + 1] = fn end

-- ---------------------------------------------------------------- simulated input

-- Bindings held by code (tests, demos, players with --press), such as "<Keyboard>/space". Case
-- does not matter.
function World:simulate(binding, held)
  self.simulated[binding:lower()] = held and true or nil
end

function World:clearSimulated() self.simulated = {} end

function World:isSimulated(binding) return self.simulated[binding:lower()] == true end

function World:hasSimulated() return next(self.simulated) ~= nil end

-- ---------------------------------------------------------------- scenes

-- Loads a scene file; relative Event files and assets are found next to it.
function World:loadSceneFile(path)
  local full = Scene.fullPath(self.cwd, path)
  local scene = Scene.read(self.files.read(full))
  self:loadScene(scene, full)
end

-- Loads a scene (read with strand_stage.scene.read). Global variables that already exist keep
-- their values, so they carry from one scene to the next.
function World:loadScene(scene, path)
  self:clear()
  self.fileCache = {}
  self.scene = scene
  self.scenePath = path and Scene.fullPath(self.cwd, path) or nil
  if self.scenePath then self.folder = Scene.dirName(self.scenePath) end
  local vars = self.host.variables
  for _, pair in ipairs(scene.variables) do
    local value = V.fromJson(pair[2])
    if not vars:tryGet("global", pair[1]) and value ~= nil then vars:set("global", pair[1], value) end
  end
  local created = {}
  for _, data in ipairs(scene.objects) do self:create(data, nil, created) end
  self:startEvents(created)
  for _, fn in ipairs(self.sceneLoadedListeners) do fn(self) end
end

-- Switches to another scene at the end of the frame.
function World:requestScene(path) self.pendingScene = self:assetPath(path) end

-- Loads the current scene again at the end of the frame.
function World:requestReload() self.pendingReload = true end

function World:clear()
  local roots = {}
  for i, r in ipairs(self.roots) do roots[i] = r end
  for _, root in ipairs(roots) do self:destroyNow(root) end
  self.roots = {}
  self.destroyQueue = {}
  self.delayedDestroys = {}
  self.contacts = {}
  self.pressed = nil
end

-- ---------------------------------------------------------------- objects

-- Every object, parents before children.
function World:allObjects()
  local list = {}
  local roots = {}
  for i, r in ipairs(self.roots) do roots[i] = r end
  for _, root in ipairs(roots) do root:selfAndDescendants(list) end
  return list
end

-- The objects to draw, back to front: active and visible, by layer, then scene order.
function World:drawList()
  local list = {}
  for _, o in ipairs(self:allObjects()) do
    if not o.destroyed and o:activeInHierarchy() and o:visibleInHierarchy() then list[#list + 1] = o end
  end
  local order = {}
  for i, o in ipairs(list) do order[o] = i end
  table.sort(list, function(a, b)
    if a.layer ~= b.layer then return a.layer < b.layer end
    return order[a] < order[b]
  end)
  return list
end

function World:findFromRoot(path)
  local slash = path:find("/", 1, true)
  local first = slash and path:sub(1, slash - 1) or path
  for _, root in ipairs(self.roots) do
    if not root.destroyed and root.name == first then
      if not slash then return root end
      local found = root:find(path:sub(slash + 1))
      if found then return found end
    end
  end
  return nil
end

-- Finds an object: "/Root/Child" from the scene root, a path relative to `from`, a path from the
-- root, or else the first object with that name.
function World:find(path, from)
  if path == nil or path == "" then return nil end
  if path:sub(1, 1) == "/" then return self:findFromRoot(path:sub(2)) end
  if from and not from.destroyed then
    local found = from:find(path)
    if found then return found end
  end
  local absolute = self:findFromRoot(path)
  if absolute or path:find("/", 1, true) then return absolute end
  for _, o in ipairs(self:allObjects()) do
    if not o.destroyed and o.name == path then return o end
  end
  return nil
end

-- Adds an object (and its children) from a description and starts its Events.
function World:add(data, parent)
  local created = {}
  local obj = self:create(data, parent, created)
  self:startEvents(created)
  return obj
end

local function snapshot(o, root)
  local data = Scene.newObjectData(o.name)
  if root then
    local x, y = o:worldPosition()
    local sx, sy = o:worldScale()
    data.position = { x = x, y = y }
    data.rotation = o:worldRotation()
    data.scale = { x = sx, y = sy }
  else
    data.position = { x = o.position.x, y = o.position.y }
    data.rotation = o.rotation
    data.scale = { x = o.scale.x, y = o.scale.y }
  end
  data.size = { x = o.size.x, y = o.size.y }
  data.shape, data.sprite, data.color, data.text = o.shape, o.sprite, o.color, o.text
  data.textColor, data.textSize, data.layer = o.textColor, o.textSize, o.layer
  data.active, data.visible, data.collider = o.activeSelf, o.visible, o.collider
  data.locals = o.data.locals
  for i, t in ipairs(o.tags) do data.tags[i] = t end
  for i, e in ipairs(o.data.events) do data.events[i] = e end
  for _, child in ipairs(o.children) do
    if not child.destroyed then data.children[#data.children + 1] = snapshot(child, false) end
  end
  return data
end

-- Adds an active copy of an object (its children and Events too) at a position and rotation.
function World:spawn(template, x, y, rotation)
  local data = snapshot(template, true)
  data.position = { x = x, y = y }
  data.rotation = rotation
  data.active = true
  return self:add(data)
end

function World:create(data, parent, created)
  local obj = Object.new(self, data, parent)
  if parent == nil then self.roots[#self.roots + 1] = obj else parent:addChild(obj) end
  created[#created + 1] = obj
  for _, pair in ipairs(data.locals) do
    local value = V.fromJson(pair[2])
    if value ~= nil then self.host.variables:set("local", pair[1], value, obj) end
  end
  for i, e in ipairs(data.events) do self:loadEvent(obj, e, i) end
  for _, child in ipairs(data.children) do self:create(child, obj, created) end
  return obj
end

local StageEvent = {}
StageEvent.__index = StageEvent
World.StageEvent = StageEvent

-- The scene path of the n-th reference (0-based, as in {"object": "#0"}), or nil.
function StageEvent:reference(index)
  return self.references[index + 1]
end

function StageEvent:__tostring()
  return self.object:path() .. " › " .. (self.document.name or self.document.id)
end

function World:loadEvent(obj, data, index)
  local where = obj:path() .. " › Event " .. index
  local ok, document = pcall(function()
    local j = data.document or self:readJsonFile(data.file)
    return Compiler.readDocument(j)
  end)
  if not ok then
    self:log("error", where .. ": " .. errorText(document))
    return
  end
  local enabled = document.enabled
  -- Events load off and start together once every object of the scene exists.
  document.enabled = false
  local ev = setmetatable({ object = obj, document = document, documentEnabled = enabled, references = data.references, data = data }, StageEvent)
  obj.events[#obj.events + 1] = ev
  local loaded, instance = pcall(self.host.load, self.host, document, ev, obj)
  if loaded then
    ev.instance = instance
  else
    self:log("error", where .. " (" .. (document.name or document.id) .. "): " .. errorText(instance))
  end
end

function World:readJsonFile(file)
  local full = self:assetPath(file)
  local j = self.fileCache[full]
  if not j then
    j = json.decode(self.files.read(full))
    self.fileCache[full] = j
  end
  return j
end

function World:startEvents(objects)
  for _, o in ipairs(objects) do
    if not o.destroyed and o:activeInHierarchy() then
      for _, ev in ipairs(o.events) do
        if ev.documentEnabled and ev.instance then ev.instance:enable() end
      end
    end
  end
end

function World:activityChanged(obj)
  for _, o in ipairs(obj:selfAndDescendants()) do
    local on = o:activeInHierarchy()
    for _, ev in ipairs(o.events) do
      if ev.instance then
        if on and ev.documentEnabled then ev.instance:enable() else ev.instance:disable() end
      end
    end
  end
end

-- Removes an object and its children at the end of the frame, or after a delay in seconds.
function World:destroy(obj, delay)
  if obj.destroyed then return end
  if delay and delay > 0 then
    self.delayedDestroys[#self.delayedDestroys + 1] = { obj, self.host.time + delay }
  else
    for _, o in ipairs(self.destroyQueue) do if o == obj then return end end
    self.destroyQueue[#self.destroyQueue + 1] = obj
  end
end

function World:destroyNow(obj)
  if obj.destroyed then return end
  for _, o in ipairs(obj:selfAndDescendants()) do
    o.destroyed = true
    for _, ev in ipairs(o.events) do
      if ev.instance then self.host:unload(ev.instance) end
    end
    self.host.variables:forgetOwner(o)
    self.contacts[o] = nil
    if self.pressed == o then self.pressed = nil end
  end
  if obj.parent then
    obj.parent:removeChild(obj)
  else
    for i, r in ipairs(self.roots) do
      if r == obj then table.remove(self.roots, i) break end
    end
  end
end

-- ---------------------------------------------------------------- frames

-- Advances the world by one frame: the Host's tick, clicks, messages, delayed destroys, overlaps,
-- destroys at the end of the frame and scene changes.
function World:step(dt, realDt)
  self.deltaTime = dt
  self.realDeltaTime = realDt or dt
  self.frame = self.frame + 1
  self.host:tick(dt, self.realDeltaTime)
  self:clicks()
  self:stepMessages(self.realDeltaTime)
  for i = #self.delayedDestroys, 1, -1 do
    local d = self.delayedDestroys[i]
    if d[2] <= self.host.time then
      self:destroy(d[1])
      table.remove(self.delayedDestroys, i)
    end
  end
  self:updateContacts()
  local queue = self.destroyQueue
  self.destroyQueue = {}
  for _, obj in ipairs(queue) do self:destroyNow(obj) end
  if self.pendingReload or self.pendingScene then
    local nextScene = self.pendingScene or self.scenePath
    self.pendingScene = nil
    self.pendingReload = false
    local ok, err = pcall(function()
      if nextScene then self:loadSceneFile(nextScene)
      elseif self.scene then self:loadScene(self.scene) end
    end)
    if not ok then self:log("error", "Load scene: " .. tostring(nextScene) .. ": " .. errorText(err)) end
  end
end

-- ---------------------------------------------------------------- clicks

local function listens(o, trigger)
  for _, ev in ipairs(o.events) do
    if ev.instance and ev.instance.enabled and ev.instance:listens(trigger) then return true end
  end
  return false
end
World.listens = listens

local ON_CLICK = "stage.pointer.on-click@1"
local ON_ENTER = "stage.physics.on-enter@1"
local ON_EXIT = "stage.physics.on-exit@1"
World.ON_CLICK, World.ON_ENTER, World.ON_EXIT = ON_CLICK, ON_ENTER, ON_EXIT

function World:clicks()
  local down = self.input.isMouseDown("leftButton") or self:isSimulated("<Mouse>/leftButton")
  if down and not self.pointerWasDown then
    self.pressed = self:clickable(self.input.pointer())
  elseif not down and self.pointerWasDown then
    local over = self:clickable(self.input.pointer())
    if over and over == self.pressed then self:fire(over, ON_CLICK, nil, nil) end
    self.pressed = nil
  end
  self.pointerWasDown = down
end

-- The front-most object under a point with an On click Trigger, or nil.
function World:clickable(x, y)
  local list = self:drawList()
  for i = #list, 1, -1 do
    if list[i]:contains(x, y) and listens(list[i], ON_CLICK) then return list[i] end
  end
  return nil
end

-- ---------------------------------------------------------------- overlaps

-- The objects whose colliders overlap this object's collider (slack widens the test).
function World:overlapping(obj, slack)
  local list = {}
  if obj.destroyed or obj.collider == "none" or not obj:activeInHierarchy() then return list end
  for _, other in ipairs(self:allObjects()) do
    if other ~= obj and other.collider ~= "none" and not other.destroyed and other:activeInHierarchy()
      and not other:isSelfOrChildOf(obj) and not obj:isSelfOrChildOf(other) and obj:overlaps(other, slack or 0) then
      list[#list + 1] = other
    end
  end
  return list
end

function World:updateContacts()
  local listeners, isListener = {}, {}
  for _, o in ipairs(self:allObjects()) do
    if not o.destroyed and o.collider ~= "none" and o:activeInHierarchy() and (listens(o, ON_ENTER) or listens(o, ON_EXIT)) then
      listeners[#listeners + 1] = o
      isListener[o] = true
    end
  end
  for key in pairs(self.contacts) do
    if not isListener[key] then self.contacts[key] = nil end
  end
  for _, obj in ipairs(listeners) do
    if not obj.destroyed then
      local before = self.contacts[obj]
      local touching = self:overlapping(obj)
      local now = {}
      for _, other in ipairs(touching) do now[other] = true end
      self.contacts[obj] = { set = now, list = touching }
      for _, other in ipairs(touching) do
        if before == nil or not before.set[other] then self:fire(obj, ON_ENTER, other, "tag") end
      end
      if before then
        for _, other in ipairs(before.list) do
          if not now[other] then self:fire(obj, ON_EXIT, other, "tag") end
        end
      end
    end
  end
end

-- Fires a Trigger type on an object's Events, with another object as the Target. tagParam names a
-- Trigger parameter that, when not empty, must be one of the other object's tags.
function World:fire(obj, trigger, other, tagParam)
  local fired = 0
  local events = {}
  for i, ev in ipairs(obj.events) do events[i] = ev end
  for _, ev in ipairs(events) do
    if ev.instance and ev.instance.enabled then
      fired = fired + ev.instance:fire(trigger, R.args(nil, other, nil), function(t)
        if tagParam == nil or other == nil then return true end
        local found, v = t:literal(tagParam)
        local tag = (found and type(v) == "string") and v or ""
        return tag == "" or other:hasTag(tag)
      end)
    end
  end
  return fired
end

-- Moves an object by an offset in world pixels. Solid objects stop at other solid objects, one
-- axis at a time, so they slide along walls. Returns the offset actually moved.
function World:move(obj, dx, dy)
  if dx == 0 and dy == 0 then return 0, 0 end
  local sx, sy = obj:worldPosition()
  if obj.collider ~= "solid" or not obj:activeInHierarchy() then
    obj:setWorldPosition(sx + dx, sy + dy)
    return dx, dy
  end
  obj:setWorldPosition(sx + dx, sy)
  local x = self:block(obj, dx, 1)
  obj:setWorldPosition(sx + x, sy + dy)
  local y = self:block(obj, dy, 2)
  obj:setWorldPosition(sx + x, sy + y)
  return x, y
end

function World:block(obj, moved, axis)
  if moved == 0 then return 0 end
  for _, other in ipairs(self:overlapping(obj)) do
    if other.collider == "solid" then
      local a0x, a0y, a1x, a1y = obj:bounds()
      local b0x, b0y, b1x, b1y = other:bounds()
      local push
      if axis == 1 then
        if moved > 0 then push = b0x - a1x else push = b1x - a0x end
      else
        if moved > 0 then push = b0y - a1y else push = b1y - a0y end
      end
      -- Only push back as far as this frame's move: deeper overlaps were there before.
      if math.abs(push) <= math.abs(moved) + 0.01 then
        moved = moved + push
        local px, py = obj:worldPosition()
        if axis == 1 then obj:setWorldPosition(px + push, py) else obj:setWorldPosition(px, py + push) end
      end
    end
  end
  return moved
end

-- ---------------------------------------------------------------- messages

-- Shows a message at the bottom of the screen for some seconds (the same text only restarts its time).
function World:showMessage(text, seconds)
  seconds = math.max(0.1, seconds)
  for _, m in ipairs(self.messages) do
    if m.text == text then
      m.left = seconds
      return
    end
  end
  self.messages[#self.messages + 1] = { text = text, left = seconds }
  while #self.messages > World.MAX_MESSAGES do table.remove(self.messages, 1) end
end

function World:stepMessages(real)
  for i = #self.messages, 1, -1 do
    local m = self.messages[i]
    m.left = m.left - real
    if m.left <= 0 then table.remove(self.messages, i) end
  end
end

-- ---------------------------------------------------------------- params

-- The full path of a file next to the scene.
function World:assetPath(path) return Scene.fullPath(self.folder, path) end

function World:resolve(ev, args, reference)
  local owner = ev.owner
  if getmetatable(owner) ~= StageEvent then owner = nil end
  local path = reference and reference.path or "self"
  if path == "" or path == "self" then
    if owner and not owner.object.destroyed then return owner.object end
    return nil
  end
  if path == "target" then
    local t = args.target
    if getmetatable(t) == Object and not t.destroyed then return t end
    return nil
  end
  local index = path:match("^#(%d+)$")
  if index then
    local at = owner and owner:reference(tonumber(index))
    if at == nil then return nil end
    return self:find(at, owner.object)
  end
  return self:find(path, owner and owner.object)
end

-- The object an Object parameter names; ends the run with invalid-value when it is not found.
function World:object(ctx, param)
  local reference = ctx:reference(param)
  local found = self:resolve(ctx.event, ctx.args, reference)
  if found then return found end
  local path = reference and reference.path or "self"
  local what = path == "target" and "this run has no Target object" or ("object '" .. path .. "' was not found")
  R.fail("invalid-value", ctx.node.desc.title .. ": " .. what)
end

-- The full path of the file an Asset parameter names, or nil when it is empty.
function World:asset(ctx, param)
  local reference = ctx:reference(param)
  if reference == nil or reference.path == "" then return nil end
  local path = reference.path
  local index = path:match("^#(%d+)$")
  if index then
    local owner = ctx.event.owner
    path = getmetatable(owner) == StageEvent and owner:reference(tonumber(index)) or nil
    if not path then R.fail("invalid-value", ctx.node.desc.title .. ": the Event has no reference " .. reference.path) end
  end
  local full = self:assetPath(path)
  if not self.files.exists(full) then R.fail("invalid-value", ctx.node.desc.title .. ": there is no file at '" .. path .. "'") end
  return full
end

function World.nameOf(obj)
  if getmetatable(obj) == Object then
    if obj.destroyed then return obj.name .. " (destroyed)" end
    return obj.name
  end
  if getmetatable(obj) == StageEvent then return obj.object.name end
  return tostring(obj)
end

-- ---------------------------------------------------------------- logs

function World:log(level, text)
  if self.logger then self.logger(level, text) end
end

function World.describe(run)
  local owner = run.event.owner
  if getmetatable(owner) == StageEvent then return tostring(owner) end
  return run.event.document.name or "Event"
end

function World:onRunFailed(run)
  if run.reason == "exception" then return end
  local where = run.errorAt and (" at " .. run.errorAt) or ""
  local why = run.errorMessage and (" " .. run.errorMessage) or ""
  self:log("error", World.describe(run) .. ": run " .. run.id .. " stopped" .. where .. " (" .. tostring(run.reason) .. ")." .. why)
end

World.Object = Object
World.Scene = Scene

return World
