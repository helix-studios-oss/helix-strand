-- Plays sounds with love.audio: files are decoded once (SoundData) and cached; each play gets its
-- own Source. Without an audio device (servers, CI) or with mute on, nothing plays and nothing fails.

local Files = require("strand_love.files")
local Scene = require("strand_stage.scene")

local M = {}

local function clamp01(v) return math.max(0, math.min(1, v)) end

-- options: { mute = bool, logger = fn(level, text) }
function M.new(options)
  options = options or {}
  local audio = { muted = options.mute == true, logger = options.logger, clips = {}, broken = false }

  local function warn(path, err)
    if audio.logger then audio.logger("warning", "Sound " .. Scene.fileName(path) .. ": " .. tostring(err)) end
  end

  local function clip(path)
    local cached = audio.clips[path]
    if cached ~= nil then return cached or nil end
    local ok, data = pcall(function() return love.sound.newSoundData(Files.fileData(path)) end)
    if not ok then
      warn(path, data)
      data = false
    end
    audio.clips[path] = data
    return data or nil
  end

  function audio.play(path, volume, pitch, loop)
    if audio.muted or audio.broken then return nil end
    if not love.audio or not love.sound then
      audio.broken = true
      return nil
    end
    local data = clip(path)
    if not data then return nil end
    local ok, source = pcall(love.audio.newSource, data)
    if not ok then
      warn(path, source)
      return nil
    end
    source:setLooping(loop == true)
    source:setVolume(clamp01(volume))
    -- LÖVE's pitch is a speed factor, like Strand's.
    if pitch and pitch > 0 then source:setPitch(pitch) end
    source:play()
    return {
      setVolume = function(v) source:setVolume(clamp01(v)) end,
      isPlaying = function() return source:isPlaying() end,
      stop = function() source:stop() end,
    }
  end

  return audio
end

return M
