-- Tests of Strand Stage for Lua: the same checks as engines/stage/Strand.Stage.Tests (C#), so the
-- Lua port behaves like the C# Stage. They need no LÖVE: run them with tests/run.lua.

local strand = require("strand")
local json = strand.json
local V = strand.value
local World = require("strand_stage.world")
local Scene = require("strand_stage.scene")
local Color = Scene.Color

local T = {}
local tests = {}

local function test(name, fn) tests[#tests + 1] = { name = name, fn = fn } end

local function fail(msg, level) error(msg, (level or 1) + 1) end

local function assertTrue(cond, msg) if not cond then fail("expected true: " .. (msg or ""), 2) end end
local function assertEqual(expected, actual, msg)
  if expected ~= actual then fail(string.format("expected %s, got %s %s", tostring(expected), tostring(actual), msg or ""), 2) end
end
local function assertNear(expected, actual, digits, msg)
  local tol = 0.5 * 10 ^ -(digits or 3)
  if type(actual) ~= "number" or math.abs(expected - actual) > tol then
    fail(string.format("expected %s ± %s, got %s %s", tostring(expected), tostring(tol), tostring(actual), msg or ""), 2)
  end
end
local function assertList(expected, actual)
  local a, b = table.concat(expected, " | "), table.concat(actual, " | ")
  if a ~= b then fail("expected [" .. a .. "], got [" .. b .. "]", 2) end
end
local function assertError(fn, contains)
  local ok, err = pcall(fn)
  if ok then fail("expected an error", 2) end
  if contains and not tostring(err):find(contains, 1, true) then fail("error '" .. tostring(err) .. "' lacks '" .. contains .. "'", 2) end
end

-- ---- support (like Support.cs)

local function testInput()
  local input = { keys = {}, mouse = {}, pad = {}, axes = {}, px = 0, py = 0 }
  input.isKeyDown = function(k) return input.keys[k:lower()] == true end
  input.isMouseDown = function(b) return input.mouse[b:lower()] == true end
  input.isGamepadDown = function(c) return input.pad[c:lower()] == true end
  input.gamepadAxis = function(a) return input.axes[a] or 0 end
  input.pointer = function() return input.px, input.py end
  return input
end

local function testAudio()
  local audio = { voices = {} }
  audio.play = function(path, volume, pitch, loop)
    local v = { path = path, level = volume, loop = loop, playing = true }
    v.setVolume = function(x) v.level = x end
    v.isPlaying = function() return v.playing end
    v.stop = function() v.playing = false end
    audio.voices[#audio.voices + 1] = v
    return v
  end
  return audio
end

local tmpRoot = os.getenv("TMPDIR") or "/tmp"
local tmpCount = 0
-- LuaJIT's math.random is not seeded, so two runs in the same second (plain LuaJIT, then LÖVE)
-- would pick the same name. A marker file claims each folder; a taken name moves on.
local function tempFolder()
  local store = require("strand_stage.modules.save").fileStore()
  while true do
    tmpCount = tmpCount + 1
    local dir = string.format("%s/strand-love-tests/%d-%d-%d", tmpRoot, os.time(), math.random(1, 1e9), tmpCount)
    local marker = dir .. "/.claimed"
    local taken = io.open(marker, "rb")
    if taken then
      taken:close()
    else
      store.makeFolder(dir)
      local f = assert(io.open(marker, "wb"))
      f:close()
      return dir
    end
  end
end

local function writeFile(path, text)
  local f = assert(io.open(path, "wb"))
  f:write(text)
  f:close()
end

local function newWorld(input, audio)
  local log = {}
  local world = World.new({
    input = input or testInput(), audio = audio or testAudio(), random = World.newRandom(7),
    saveFolder = tempFolder(),
    logger = function(level, text) log[#log + 1] = level .. ": " .. text end,
  })
  return world, log
end

local function load(world, text) world:loadScene(Scene.read((text:gsub("'", '"')))) end

local function event(triggers, instructions, name, references)
  name = name or "Test"
  local s = "{'document': {'format': 'strand.event/0', 'id': '" .. name .. "', 'name': '" .. name ..
    "', 'triggers': [" .. triggers .. "], 'instructions': [" .. instructions .. "]}"
  if references and references ~= "" then s = s .. ", 'references': [" .. references .. "]" end
  return s .. "}"
end

local function steps(world, frames, dt)
  for _ = 1, frames do world:step(dt or 1 / 60) end
end

local function seconds(world, s, dt)
  dt = dt or 1 / 60
  steps(world, math.ceil(s / dt - 1e-9), dt)
end

local function noErrors(log)
  for _, l in ipairs(log) do
    if l:sub(1, 5) == "error" then fail("logged an error: " .. table.concat(log, "\n"), 2) end
  end
end

local function count(log, line)
  local n = 0
  for _, l in ipairs(log) do if l == line then n = n + 1 end end
  return n
end

-- The repository root: T.root when set (the LÖVE --test run sets it), else found from this file.
local function repoRoot()
  if T.root then return T.root end
  local here = debug.getinfo(1, "S").source:sub(2):match("^(.*)/tests/[^/]*$") or "."
  return Scene.fullPath(os.getenv("PWD") or ".", here .. "/../..")
end

-- ---- catalog

test("the catalog matches the C# Stage catalog snapshot", function()
  local catalog = World.createCatalog()
  local mine = catalog:toJson({ engine = "stage", package = "strand-stage", version = "0.1.0-preview.1" })
  local snapshot = json.decode(World.readFile(repoRoot() .. "/engines/stage/catalog/stage.catalog.json"))
  assertEqual(#snapshot.nodes, #mine.nodes, "node count")
  assertEqual(json.encode(snapshot), json.encode(mine))
end)

test("the conformance suite passes with the Stage catalog", function()
  local conformance = require("strand.conformance")
  local lines = {}
  local _, failed = conformance.runAll(repoRoot() .. "/conformance/cases", World.createCatalog(), function(l) lines[#lines + 1] = l end)
  if failed > 0 then fail(table.concat(lines, "\n")) end
end)

-- ---- scenes

test("scenes are checked when read", function()
  assertError(function() Scene.read('{"format": "strand.scene/9"}') end, "format")
  assertError(function() Scene.read('{"format": "strand.scene/0", "objects": [{"name": "A", "colour": "#FFF"}]}') end, "objects/0/colour")
  assertError(function() Scene.read('{"format": "strand.scene/0", "objects": [{"name": "A/B"}]}') end, "objects/0/name")
  assertError(function() Scene.read('{"format": "strand.scene/0", "objects": [{"name": "A", "events": [{}]}]}') end, "document or file")
  local ok = Scene.read('{"format": "strand.scene/0", "objects": [{"name": "A", "x-editor": {"folded": true}, "shape": "ellipse"}]}')
  assertEqual("ellipse", ok.objects[1].shape)
end)

test("children follow their parent's transform", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Arm', 'position': [100, 100], 'rotation': 90, 'scale': [2, 2], 'children': [
      {'name': 'Hand', 'position': [10, 0], 'size': [4, 6]}]}]}]])
  local hand = world:find("Arm/Hand")
  local x, y = hand:worldPosition()
  assertNear(100, x)
  assertNear(120, y) -- 90° clockwise on screen: +x becomes +y (down)
  assertNear(90, hand:worldRotation())
  local w, h = hand:worldSize()
  assertNear(8, w)
  assertNear(12, h)
  hand:setWorldPosition(100, 80)
  assertNear(-10, hand.position.x)
  assertNear(0, hand.position.y)
  assertEqual(hand, world:find("Hand"))
  assertEqual(hand, world:find("/Arm/Hand"))
  assertEqual(world:find("Arm"), world:find("..", hand))
  noErrors(log)
end)

test("Events start once every object exists", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'variables': {'score': 3}, 'objects': [
    {'name': 'First', 'events': []] .. event("{'type': 'core.lifecycle.on-start@1'}",
      "{'type': 'stage.ui.set-text@1', 'params': {'target': {'object': 'Second'}, 'text': 'hello'}}") .. [[]},
    {'name': 'Second', 'locals': {'hp': 5}}]}]])
  assertEqual("hello", world:find("Second").text)
  local found, score = world.host.variables:tryGet("global", "score")
  assertTrue(found)
  assertEqual(3, score)
  local foundHp, hp = world.host.variables:tryGet("local", "hp", world:find("Second"))
  assertTrue(foundHp)
  assertEqual(5, hp)
  noErrors(log)
end)

test("invalid Events are reported and skipped", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Broken', 'events': []] .. event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'nope.missing@1'}") .. "]}]}")
  local reported = false
  for _, l in ipairs(log) do if l:sub(1, #"error: Broken › Event 1") == "error: Broken › Event 1" then reported = true end end
  assertTrue(reported, table.concat(log, "\n"))
  assertEqual(nil, world:find("Broken").events[1].instance)
end)

test("turning an object off stops the Events of its children", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Panel', 'children': [{'name': 'Clock', 'events': []] ..
      event("{'type': 'core.lifecycle.on-tick@1'}", "{'type': 'core.variables.set@1', 'params': {'name': 'ticks', 'value': {'signal': 'core.math.add@1', 'params': {'a': {'signal': 'core.variables.get@1', 'params': {'name': 'ticks'}}, 'b': 1}}}}") .. "]}]}]}")
  world.host.variables:set("global", "ticks", 0)
  steps(world, 3)
  world:find("Panel"):setActive(false)
  steps(world, 3)
  assertTrue(not world:find("Clock"):activeInHierarchy())
  world:find("Panel"):setActive(true)
  steps(world, 2)
  local _, ticks = world.host.variables:tryGet("global", "ticks")
  assertEqual(5, ticks)
  noErrors(log)
end)

-- ---- objects

test("overlaps fire enter and exit with the other object as Target", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Coin', 'position': [100, 100], 'size': [20, 20], 'collider': 'area', 'events': []] ..
      event("{'type': 'stage.physics.on-enter@1', 'params': {'tag': 'player'}}",
        "{'type': 'core.debug.log@1', 'params': {'text': {'signal': 'stage.object.name@1', 'params': {'target': {'object': 'target'}}}}}") .. "," ..
      event("{'type': 'stage.physics.on-exit@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'left'}}") .. [[]},
    {'name': 'Rock', 'position': [100, 100], 'size': [10, 10], 'collider': 'solid'},
    {'name': 'Hero', 'position': [300, 100], 'size': [20, 20], 'collider': 'area', 'tags': ['Player']}]}]])
  steps(world, 1)
  assertEqual(0, count(log, "info: Hero"))
  world:find("Hero").position = { x = 105, y = 100 }
  steps(world, 2)
  assertEqual(1, count(log, "info: Hero"))
  world:find("Hero"):setActive(false)
  steps(world, 1)
  assertEqual(1, count(log, "info: left"))
  noErrors(log)
end)

test("solid objects stop moving solids", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Wall', 'position': [200, 100], 'size': [20, 200], 'collider': 'solid'},
    {'name': 'Box', 'position': [100, 100], 'size': [20, 20], 'collider': 'solid', 'events': []] ..
      event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.object.keep-moving@1', 'params': {'velocity': [100, 20, 0]}}") .. "]}]}")
  local box = world:find("Box")
  seconds(world, 2)
  local x, y = box:worldPosition()
  assertNear(180, x, 2) -- stopped by the wall's left edge (190 - 10)
  assertTrue(y > 130, "it slides along the wall")
  noErrors(log)
end)

test("Spawn copies a template with its Events and Destroy removes it", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Bullet', 'active': false, 'size': [4, 4], 'locals': {'damage': 2}, 'events': []] ..
      event("{'type': 'core.lifecycle.on-start@1'}",
        "{'type': 'stage.object.keep-moving@1', 'params': {'velocity': [0, -100, 0], 'space': 'self'}}") .. "," ..
      event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.object.destroy@1', 'params': {'delay': 0.5}}") .. [[]},
    {'name': 'Gun', 'position': [50, 300], 'rotation': 90, 'events': []] ..
      event("{'type': 'core.event.on-command@1', 'params': {'command': 'fire'}}",
        "{'type': 'stage.object.spawn@1', 'params': {'template': {'object': 'Bullet'}, 'at': {'object': 'self'}, 'offset': [10, 0, 0]}}") .. "]}]}")
  world:find("Gun").events[1].instance:sendCommand("fire")
  local bullets = {}
  for _, o in ipairs(world.roots) do if o.name == "Bullet" then bullets[#bullets + 1] = o end end
  assertEqual(2, #bullets)
  local copy = bullets[2]
  assertTrue(copy:activeInHierarchy())
  local x, y = copy:worldPosition()
  assertNear(60, x)
  assertNear(300, y)
  local found, damage = world.host.variables:tryGet("local", "damage", copy)
  assertTrue(found)
  assertEqual(2, damage)
  seconds(world, 0.25)
  assertTrue(copy:worldPosition() > 80, "rotated 90°, self space 'up' moves right")
  seconds(world, 0.3)
  assertTrue(copy.destroyed)
  local left = 0
  for _, o in ipairs(world.roots) do if o.name == "Bullet" then left = left + 1 end end
  assertEqual(1, left)
  noErrors(log)
end)

test("clicks go to the front-most object with an On click Trigger", function()
  local input = testInput()
  local world, log = newWorld(input)
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Back', 'position': [100, 100], 'size': [200, 200], 'events': []] .. event("{'type': 'stage.pointer.on-click@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'back'}}") .. [[]},
    {'name': 'Front', 'position': [100, 100], 'size': [50, 50], 'shape': 'ellipse', 'layer': 1, 'events': []] .. event("{'type': 'stage.pointer.on-click@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'front'}}") .. "]}]}")
  local function click(x, y)
    input.px, input.py = x, y
    input.mouse.leftbutton = true
    world:step(0.016)
    input.mouse = {}
    world:step(0.016)
  end
  click(100, 100)
  click(20, 20)
  click(122, 122) -- inside Front's box but outside its ellipse
  assertList({ "info: front", "info: back", "info: back" }, log)
end)

test("Conditions and Signals read objects", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Floor', 'position': [100, 200], 'size': [200, 20], 'collider': 'solid', 'tags': ['ground']},
    {'name': 'Hero', 'position': [100, 180], 'size': [20, 20], 'collider': 'solid', 'tags': ['player'], 'events': []] ..
      event("{'type': 'core.event.on-command@1', 'params': {'command': 'check'}}",
        [[{'type': 'core.control.if@1', 'params': {'conditions': [
            {'type': 'stage.physics.is-touching@1', 'params': {'tag': 'ground'}},
            {'type': 'stage.object.has-tag@1', 'params': {'tag': 'PLAYER'}},
            {'type': 'stage.object.is-active@1'}],
          'then': [{'type': 'core.debug.log@1', 'params': {'text': {'signal': 'stage.object.position@1'}}}]}}]]) .. "]}]}")
  world:find("Hero").events[1].instance:sendCommand("check")
  assertList({ "info: (100, 180, 0)" }, log)
end)

-- ---- modules

test("tweens move, turn, scale and color objects", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'objects': [
    {'name': 'Box', 'position': [0, 0], 'color': '#FF0000', 'events': []] .. event("{'type': 'core.lifecycle.on-start@1'}", [[
      {'type': 'tween.transform.move-by@1', 'params': {'offset': [100, 50, 0], 'duration': 1, 'ease': 'linear', 'mode': 'continue'}},
      {'type': 'tween.transform.rotate-by@1', 'params': {'angles': [0, 0, 720], 'duration': 1, 'mode': 'continue'}},
      {'type': 'tween.transform.scale-to@1', 'params': {'scale': [2, 3, 1], 'duration': 1, 'mode': 'continue'}},
      {'type': 'tween.renderer.color-to@1', 'params': {'color': '#0000FF', 'duration': 1}},
      {'type': 'tween.renderer.fade@1', 'params': {'alpha': 0.5, 'duration': 0}}]]) .. "]}]}")
  local box = world:find("Box")
  seconds(world, 0.5)
  assertNear(50, box.position.x, 1)
  assertEqual(1, #world.host.events[1].runs)
  seconds(world, 0.6)
  assertNear(100, box.position.x)
  assertNear(50, box.position.y)
  assertNear(720, box.rotation)
  assertNear(2, box.scale.x)
  assertNear(3, box.scale.y)
  assertEqual("#0000FF80", Color.toHex(box.color))
  noErrors(log)
end)

test("input bindings fire Triggers and move objects", function()
  local input = testInput()
  local world, log = newWorld(input)
  load(world, [[{'format': 'strand.scene/0', 'size': [400, 300], 'objects': [
    {'name': 'Ship', 'position': [200, 150], 'size': [20, 20], 'events': []] ..
      event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'input.move.with-input@1', 'params': {'speed': 100, 'onScreen': true, 'margin': 0}}") .. "," ..
      event("{'type': 'input.button.on-press@1', 'params': {'binding': '<Keyboard>/space|<Gamepad>/buttonSouth'}}", "{'type': 'core.debug.log@1', 'params': {'text': 'press'}}") .. "," ..
      event("{'type': 'input.button.on-release@1', 'params': {'binding': '<Keyboard>/space|<Gamepad>/buttonSouth'}}", "{'type': 'core.debug.log@1', 'params': {'text': 'release'}}") .. "]}]}")
  local ship = world:find("Ship")
  input.keys.d, input.keys.w = true, true
  seconds(world, 0.5)
  local x, y = ship:worldPosition()
  assertTrue(x > 230 and y < 120, "moved right and up: " .. x .. ", " .. y)
  input.keys = { leftarrow = true }
  seconds(world, 5)
  assertNear(10, (ship:worldPosition()), 2) -- stays on screen
  input.keys = {}
  world:simulate("<Keyboard>/space", true)
  steps(world, 2)
  world:clearSimulated()
  steps(world, 2)
  input.pad.buttonsouth = true
  steps(world, 2)
  input.pad = {}
  steps(world, 2)
  assertList({ "info: press", "info: release", "info: press", "info: release" }, log)
end)

test("sounds play on channels and music crossfades", function()
  local audio = testAudio()
  local world, log = newWorld(nil, audio)
  local folder = tempFolder()
  writeFile(folder .. "/a.wav", "")
  writeFile(folder .. "/b.wav", "")
  local scenePath = folder .. "/music.scene.json"
  writeFile(scenePath, ([[{'format': 'strand.scene/0', 'objects': [{'name': 'Jukebox', 'events': [ ]] .. event("{'type': 'core.event.on-command@1', 'params': {'command': 'go'}}", [[
    {'type': 'audio.channel.set-volume@1', 'params': {'channel': 'sfx', 'volume': 0.5}},
    {'type': 'audio.sound.play@1', 'params': {'clip': {'asset': 'a.wav'}, 'volume': 0.8}},
    {'type': 'audio.music.play@1', 'params': {'clip': {'asset': '#0'}, 'fade': 0}},
    {'type': 'audio.music.play@1', 'params': {'clip': {'asset': 'a.wav'}, 'fade': 1}}]], "Test", "'b.wav'") .. "]}]}"):gsub("'", '"'))
  world:loadSceneFile(scenePath)
  world:find("Jukebox").events[1].instance:sendCommand("go")
  assertEqual(3, #audio.voices)
  assertNear(0.4, audio.voices[1].level)
  assertTrue(audio.voices[2].path:sub(-5) == "b.wav", audio.voices[2].path)
  seconds(world, 0.5)
  assertTrue(audio.voices[2].level >= 0.45 and audio.voices[2].level <= 0.55, tostring(audio.voices[2].level))
  assertTrue(audio.voices[3].level >= 0.45 and audio.voices[3].level <= 0.55, tostring(audio.voices[3].level))
  seconds(world, 0.6)
  assertTrue(not audio.voices[2].playing)
  assertNear(1, audio.voices[3].level)
  noErrors(log)
end)

test("save and load restore variables and objects", function()
  local world, log = newWorld()
  load(world, [[{'format': 'strand.scene/0', 'variables': {'coins': 0}, 'objects': [
    {'name': 'Chest', 'position': [10, 20], 'locals': {'open': false}, 'save': {'id': 'chest', 'transform': true, 'active': true}},
    {'name': 'Game', 'events': []] ..
      event("{'type': 'core.event.on-command@1', 'params': {'command': 'save'}}", "{'type': 'save.game.save@1', 'params': {'slot': 2}}") .. "," ..
      event("{'type': 'core.event.on-command@1', 'params': {'command': 'load'}}", "{'type': 'save.game.load@1', 'params': {'slot': 2}}, {'type': 'core.control.else@1', 'params': {'then': [{'type': 'core.debug.log@1', 'params': {'text': 'empty'}}]}}") .. "," ..
      event("{'type': 'save.game.on-load@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'loaded'}}") .. "]}]}")
  local chest, game = world:find("Chest"), world:find("Game")
  local vars = world.host.variables
  game.events[2].instance:sendCommand("load")
  vars:set("global", "coins", 7)
  vars:set("local", "open", true, chest)
  game.events[1].instance:sendCommand("save")
  vars:set("global", "coins", 1)
  vars:set("local", "open", false, chest)
  chest.position = { x = 99, y = 99 }
  chest:setActive(false)
  game.events[2].instance:sendCommand("load")
  local _, coins = vars:tryGet("global", "coins")
  local _, open = vars:tryGet("local", "open", chest)
  assertEqual(7, coins)
  assertEqual(true, open)
  assertNear(10, chest.position.x)
  assertNear(20, chest.position.y)
  assertTrue(chest.activeSelf)
  assertList({ "info: empty", "info: loaded" }, log)
  local saved = World.readFile(require("strand_stage.modules.save").Saves.ofWorld(world):pathOf(2))
  assertTrue(saved:gsub(" ", ""):find('"format":"strand.save/0"', 1, true) ~= nil, saved)
end)

test("loading another scene keeps globals", function()
  local world, log = newWorld()
  local folder = tempFolder()
  writeFile(folder .. "/one.scene.json", ([[{'format': 'strand.scene/0', 'variables': {'level': 1}, 'objects': [{'name': 'Exit', 'events': [ ]] ..
    event("{'type': 'core.event.on-command@1', 'params': {'command': 'next'}}",
      "{'type': 'core.variables.set@1', 'params': {'name': 'level', 'value': 2}}, {'type': 'stage.scene.load@1', 'params': {'scene': 'two.scene.json'}}") .. "]}]}"):gsub("'", '"'))
  writeFile(folder .. "/two.scene.json", ([[{'format': 'strand.scene/0', 'variables': {'level': 0}, 'objects': [{'name': 'Sign', 'events': [ ]] ..
    event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.ui.set-text@1', 'params': {'text': {'signal': 'core.variables.get@1', 'params': {'name': 'level'}}}}") .. "]}]}"):gsub("'", '"'))
  world:loadSceneFile(folder .. "/one.scene.json")
  world:find("Exit").events[1].instance:sendCommand("next")
  assertTrue(world:find("Exit") ~= nil)
  world:step(0.016)
  assertEqual(nil, world:find("Exit"))
  assertEqual("2", world:find("Sign").text)
  assertTrue(world.scenePath:sub(-#"two.scene.json") == "two.scene.json")
  noErrors(log)
end)

-- ---- demo

local function hasMessage(world, prefix)
  for _, m in ipairs(world.messages) do
    if m.text:sub(1, #prefix) == prefix then return true end
  end
  return false
end

test("the Basics demo plays", function()
  local input, audio = testInput(), testAudio()
  local world, log = newWorld(input, audio)
  world:loadSceneFile(repoRoot() .. "/engines/stage/demo/basics.scene.json")
  seconds(world, 0.5) -- the lamp's first color tween
  assertTrue(hasMessage(world, "Welcome to Strand!"), "welcome message")
  assertTrue(count(log, "info: Strand demo started") == 1, table.concat(log, "\n"))
  local door, key, lamp = world:find("Door"), world:find("Key"), world:find("Lamp")
  local _, doorY = door:worldPosition()
  local function press(k)
    input.keys[k:lower()] = true
    steps(world, 2)
    input.keys[k:lower()] = nil
    steps(world, 2)
  end
  press("space") -- locked
  assertTrue(hasMessage(world, "Locked."), "locked message")
  assertTrue(audio.voices[#audio.voices].path:sub(-#"locked.wav") == "locked.wav", "locked sound")
  press("f5")
  press("k")
  seconds(world, 0.6)
  assertTrue(not key.activeSelf, "the key is taken")
  assertEqual("#3BD16F", Color.toHex(lamp.color))
  press("space")
  seconds(world, 1.3)
  local _, y = door:worldPosition()
  assertTrue(y < doorY - 150, "the door slides up")
  seconds(world, 3) -- waits 2 s, then falls back for 1 s
  _, y = door:worldPosition()
  assertNear(doorY, y, 1)
  press("f9")
  seconds(world, 0.5)
  assertTrue(key.activeSelf, "the key is back")
  assertNear(1, key.scale.x)
  assertNear(1, key.scale.y)
  assertEqual("#E5383B", Color.toHex(lamp.color))
  local loaded = false
  for _, m in ipairs(world.messages) do if m.text == "Game loaded." then loaded = true end end
  assertTrue(loaded, "Game loaded. message")
  noErrors(log)
end)

-- Runs every test; out(line) prints. Returns passed, failed.
function T.run(out)
  out = out or print
  local passed, failed = 0, 0
  for _, t in ipairs(tests) do
    local ok, err = xpcall(t.fn, debug.traceback)
    if ok then
      passed = passed + 1
      out("PASS " .. t.name)
    else
      failed = failed + 1
      out("FAIL " .. t.name .. "\n   " .. tostring(err):gsub("\n", "\n   "))
    end
  end
  out(string.format("\n%d passed, %d failed", passed, failed))
  return passed, failed
end

return T
