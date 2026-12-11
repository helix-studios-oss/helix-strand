-- Strand for LÖVE: plays a Strand scene file (strand.scene/0).
--
--   love <this folder> [scene.json] [options]
--
-- With no scene it plays the bundled demo (demo/basics.scene.json). Options:
--   --size WxH          window size (default 1280x720)
--   --frames N          quit after N frames
--   --capture FILE.png  save a screenshot after the last frame (with --frames) or at --capture-frame
--   --capture-frame N   frame of the screenshot
--   --press KEY@N[:M]   hold a key from frame N for M frames (default 4), such as --press k@60
--   --fixed             frames of exactly 1/60 s (repeatable runs)
--   --mute              no sound
--   --strict            exit with code 1 when an error was logged (for CI)
--   --test              run the tests of Strand for LÖVE and quit

local Player = require("strand_love.player")
local Files = require("strand_love.files")

local DEMO = "demo/basics.scene.json"
local player
local strict = false

local function usage(message)
  io.stderr:write("strand-love: " .. message .. "\n")
  io.stderr:write("Usage: love <game folder> [scene.json] [--size WxH] [--frames N] [--capture FILE.png]\n" ..
    "       [--capture-frame N] [--press KEY@N[:M]] [--fixed] [--mute] [--strict] [--test]\n")
  love.event.quit(2)
end

local function parse(args)
  local o = { presses = {} }
  local i = 1
  local function nextValue(name)
    i = i + 1
    if args[i] == nil then error(name .. " needs a value", 0) end
    return args[i]
  end
  local function int(text, name)
    local n = tonumber(text)
    if not n or n ~= math.floor(n) then error(name .. " takes a whole number", 0) end
    return n
  end
  while i <= #args do
    local a = args[i]
    if a == "--size" then
      local w, h = nextValue(a):match("^(%d+)x(%d+)$")
      if not w then error("--size takes WxH, such as 1280x720", 0) end
      o.width, o.height = tonumber(w), tonumber(h)
    elseif a == "--frames" then o.frames = int(nextValue(a), a)
    elseif a == "--capture" then o.capture = Files.absolute(nextValue(a))
    elseif a == "--capture-frame" then o.captureFrame = int(nextValue(a), a)
    elseif a == "--fixed" then o.fixed = true
    elseif a == "--mute" then o.mute = true
    elseif a == "--strict" then o.strict = true
    elseif a == "--test" then o.test = true
    elseif a == "--press" then
      local key, from, count = nextValue(a):match("^(.+)@(%d+):?(%d*)$")
      if not key then error("--press takes KEY@FRAME[:FRAMES], such as k@60", 0) end
      o.presses[#o.presses + 1] = { key, tonumber(from), count ~= "" and tonumber(count) or 4 }
    elseif a:sub(1, 2) == "--" then error("unknown option " .. a, 0)
    elseif a ~= "" then o.scene = a
    end
    i = i + 1
  end
  return o
end

local function runTests()
  local found, tests = pcall(require, "tests.stage_tests")
  if not found then return usage("--test needs the repository (engines/love/tests): " .. tostring(tests)) end
  local source = love.filesystem.getSource():gsub("\\", "/")
  tests.root = require("strand_stage.scene").fullPath(nil, source .. "/../..")
  print("Strand for LÖVE tests in LÖVE " .. string.format("%d.%d", love.getVersion()) .. " (" .. (jit and jit.version or _VERSION) .. ")")
  local _, failed = tests.run(print)
  love.event.quit(failed == 0 and 0 or 1)
end

function love.load(args)
  local ok, o = pcall(parse, args or {})
  if not ok then return usage(o) end
  if o.test then return runTests() end
  strict = o.strict == true
  if o.scene then
    o.scene = Files.absolute(o.scene)
    if not Files.exists(o.scene) then return usage("there is no file at " .. o.scene) end
  else
    o.scene = DEMO
  end
  if o.width then love.window.updateMode(o.width, o.height, { resizable = true, msaa = 4, vsync = o.fixed and 0 or 1 })
  elseif o.fixed then love.window.setVSync(0) end
  player = Player.new(o)
  player:load()
end

function love.update(dt)
  if player then player:update(dt) end
end

function love.draw()
  if not player then return end
  player:draw()
  if player.done then
    if strict and player.errors > 0 then
      io.stderr:write(string.format("strand-love: %d error(s)\n", player.errors))
      love.event.quit(1)
    else
      love.event.quit(0)
    end
  end
end

function love.quit()
  if player and strict and player.errors > 0 and not player.done then
    io.stderr:write(string.format("strand-love: %d error(s)\n", player.errors))
  end
end
