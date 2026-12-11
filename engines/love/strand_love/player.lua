-- Plays a scene file in LÖVE: ticks a Strand Stage world, reads the keyboard, mouse and gamepad,
-- plays sounds and draws the scene, scaled to the window. main.lua uses it as it is; copy what it
-- does into your own game to mix Strand scenes with your code.

local World = require("strand_stage.world")
local Files = require("strand_love.files")
local Input = require("strand_love.input")
local Audio = require("strand_love.audio")
local Renderer = require("strand_love.renderer")

local Player = {}
Player.__index = Player

local FIXED_DT = 1 / 60

-- options:
--   scene          scene file: absolute (read with io) or relative to the game (love.filesystem)
--   fixed          frames of exactly 1/60 s, for repeatable runs and captures
--   frames         quit after this many frames
--   capture        absolute path of a PNG saved after the last frame (with frames) or at captureFrame
--   captureFrame   frame of the capture
--   presses        { {key, frame, frames} } keys held by code (binding key names, such as "k")
--   mute           no sound
--   modules        extra Strand Stage modules (gameplay modules, your own nodes)
--   saveFolder     folder of save slots inside LÖVE's save folder (default "saves")
--   logger         fn(level, text); default prints
function Player.new(options)
  options = options or {}
  local self = setmetatable({ options = options, frames = 0, errors = 0, done = false }, Player)
  local log = options.logger
  if log == nil then
    log = function(level, text)
      if level == "info" then print("[Strand] " .. text)
      else io.stderr:write("[Strand] " .. level .. ": " .. text .. "\n") end
    end
  end
  local function logger(level, text)
    if level == "error" then self.errors = self.errors + 1 end
    log(level, text)
  end
  self.input = Input.new()
  self.audio = Audio.new({ mute = options.mute, logger = logger })
  self.renderer = Renderer.new({ logger = logger })
  self.world = World.new({
    modules = options.modules, input = self.input, audio = self.audio, files = Files,
    saveStore = Files.saveStore(), saveFolder = options.saveFolder or "saves", logger = logger,
    -- Relative paths stay relative, so love.filesystem finds the game's own files.
    cwd = "",
  })
  self.world:onSceneLoaded(function(w)
    if love.window and love.window.isOpen() then
      love.window.setTitle("Strand · " .. (w.scene and w.scene.name or "Scene"))
    end
  end)
  return self
end

function Player:load()
  local ok, err = pcall(function() self.world:loadSceneFile(self.options.scene) end)
  if not ok then self.world:log("error", "Load scene: " .. tostring(self.options.scene) .. ": " .. tostring(err)) end
end

local function sceneSize(world)
  if world.scene then return world.scene.size.x, world.scene.size.y end
  return 960, 540
end

function Player:update(dt)
  self.frames = self.frames + 1
  local input = self.input
  input.clearHeldByCode()
  for _, p in ipairs(self.options.presses or {}) do
    if self.frames >= p[2] and self.frames < p[2] + p[3] then input.holdByCode(p[1]) end
  end
  local w, h = love.graphics.getDimensions()
  local sw, sh = sceneSize(self.world)
  input.update(function(x, y) return Renderer.toScene(x, y, w, h, sw, sh) end)
  local step = self.options.fixed and FIXED_DT or math.min(0.1, dt)
  self.world:step(step, step)
end

-- Draws the world into the window, and saves the capture on its frame.
function Player:draw()
  local w, h = love.graphics.getDimensions()
  self.renderer:draw(self.world, 0, 0, w, h)
  local o = self.options
  local last = o.frames ~= nil and self.frames >= o.frames
  if o.capture and (o.captureFrame == self.frames or (o.captureFrame == nil and last)) then
    self:capture(o.capture, w, h)
  end
  if last then self.done = true end
end

-- Saves a PNG of the world at a size (absolute path, or relative to the save folder).
function Player:capture(path, w, h)
  local limits = love.graphics.getSystemLimits()
  local msaa = math.min(4, limits.canvasmsaa or 0)
  local canvas = love.graphics.newCanvas(w, h, { msaa = msaa > 1 and msaa or nil })
  love.graphics.push("all")
  love.graphics.setCanvas(canvas)
  love.graphics.clear(0, 0, 0, 1)
  self.renderer:draw(self.world, 0, 0, w, h)
  love.graphics.pop()
  local png = canvas:newImageData():encode("png"):getString()
  canvas:release()
  if Files.isAbsolute(path) then
    local f, err = io.open(path, "wb")
    if not f then return self.world:log("error", "Capture " .. path .. ": " .. tostring(err)) end
    f:write(png)
    f:close()
  else
    love.filesystem.write(path, png)
  end
end

return Player
