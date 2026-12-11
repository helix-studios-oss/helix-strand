-- Strand Stage for Lua: the Audio module (audio.*): sounds on channels, music with crossfades and
-- channel volumes. The world's audio device plays the files.

local strand = require("strand")
local R = strand.runtime
local Step = strand.Step

local M = {}

local SERVICE = "strand_stage.sounds"
local MASTER = "master"

local function World() return require("strand_stage.world") end

local Voice = {}
Voice.__index = Voice

function Voice:isPlaying()
  return not self.stopped and self.device ~= nil and self.device.isPlaying()
end

function Voice:stop()
  self.stopped = true
  if self.device then self.device.stop() end
end

local function newVoice(path, channel, volume, fade)
  return setmetatable({
    device = nil, path = path, channel = channel, volume = volume, fade = fade or 1,
    fadeFrom = 1, fadeTo = 1, fadeTime = 0, fadeLength = 0, stopAfterFade = false, stopped = false,
  }, Voice)
end

local Sounds = {}
Sounds.__index = Sounds
M.Sounds = Sounds

function Sounds.new(world) return setmetatable({ world = world, volumes = {}, voices = {}, music = nil }, Sounds) end

function Sounds.of(ctx)
  return ctx.host:service(SERVICE, function() return Sounds.new(World().of(ctx)) end)
end

function Sounds.ofWorld(world)
  return world.host:service(SERVICE, function() return Sounds.new(world) end)
end

function Sounds:getVolume(channel) return self.volumes[channel] or 1 end

function Sounds:effective(v) return v.volume * v.fade * self:getVolume(v.channel) * self:getVolume(MASTER) end

function Sounds:apply(v)
  if v.device and not v.stopped then v.device.setVolume(self:effective(v)) end
end

function Sounds:setVolume(channel, volume)
  self.volumes[channel] = math.max(0, math.min(1, volume))
  for _, v in ipairs(self.voices) do self:apply(v) end
end

function Sounds:play(path, channel, volume, pitch, loop)
  local voice = newVoice(path, channel or "sfx", volume or 1)
  voice.device = self.world.audio.play(path, self:effective(voice), pitch or 1, loop == true)
  self.voices[#self.voices + 1] = voice
  return voice
end

local function startFade(v, from, to, seconds, stop)
  v.fadeFrom = from
  v.fadeTo = to
  v.fadeTime = 0
  v.fadeLength = math.max(0.0001, seconds)
  v.stopAfterFade = stop
  v.fade = from
end

function Sounds:playMusic(path, fade, volume, loop)
  fade = fade or 1
  if loop == nil then loop = true end
  local music = self.music
  if music and music:isPlaying() and music.path == path and not music.stopAfterFade then return end
  if music then startFade(music, music.fade, 0, fade, true) end
  music = newVoice(path, "music", volume or 1, fade > 0 and 0 or 1)
  self.music = music
  music.device = self.world.audio.play(path, self:effective(music), 1, loop)
  self.voices[#self.voices + 1] = music
  if fade > 0 then startFade(music, 0, 1, fade, false) end
end

function Sounds:stopMusic(fade)
  fade = fade or 1
  local music = self.music
  if not music then return end
  if fade > 0 then startFade(music, music.fade, 0, fade, true) else music:stop() end
  self.music = nil
end

function Sounds:isMusicPlaying(path)
  local music = self.music
  return music ~= nil and music:isPlaying() and (path == nil or music.path == path)
end

function Sounds:stopChannel(channel, fade)
  fade = fade or 0
  local copy = {}
  for i, v in ipairs(self.voices) do copy[i] = v end
  for _, v in ipairs(copy) do
    if channel == "all" or v.channel == channel then
      if fade > 0 then startFade(v, v.fade, 0, fade, true) else v:stop() end
      if v == self.music then self.music = nil end
    end
  end
end

function Sounds:step(realDt)
  for i = #self.voices, 1, -1 do
    local v = self.voices[i]
    if v.fadeLength > 0 then
      v.fadeTime = v.fadeTime + realDt
      local k = math.min(1, v.fadeTime / v.fadeLength)
      v.fade = v.fadeFrom + (v.fadeTo - v.fadeFrom) * k
      self:apply(v)
      if k >= 1 then
        v.fadeLength = 0
        if v.stopAfterFade then v:stop() end
      end
    end
    if v.stopped or v.device == nil or not v.device.isPlaying() then table.remove(self.voices, i) end
  end
end

-- ---- nodes

local B = {}
M.behaviours = B

B["audio.sound.play@1"] = { instruction = {
  enter = function(self, ctx)
    local clip = World().of(ctx):asset(ctx, "clip")
    if not clip then R.fail("invalid-value", "Play sound: choose a clip") end
    self.voice = Sounds.of(ctx):play(clip, ctx:enum("channel"), ctx:number("volume"), ctx:number("pitch"))
    if ctx:enum("mode") == "wait" then return Step.running end
    return Step.next
  end,
  tick = function(self)
    if self.voice == nil or not self.voice:isPlaying() then return Step.next end
    return Step.running
  end,
} }

B["audio.music.play@1"] = { instruction = { enter = function(_, ctx)
  local clip = World().of(ctx):asset(ctx, "clip")
  if not clip then R.fail("invalid-value", "Play music: choose a clip") end
  Sounds.of(ctx):playMusic(clip, ctx:number("fade"), ctx:number("volume"), ctx:bool("loop"))
  return Step.next
end } }

B["audio.music.stop@1"] = { instruction = { enter = function(_, ctx)
  Sounds.of(ctx):stopMusic(ctx:number("fade"))
  return Step.next
end } }

B["audio.channel.set-volume@1"] = { instruction = { enter = function(_, ctx)
  Sounds.of(ctx):setVolume(ctx:enum("channel"), ctx:number("volume"))
  return Step.next
end } }

B["audio.channel.stop@1"] = { instruction = { enter = function(_, ctx)
  Sounds.of(ctx):stopChannel(ctx:enum("channel"), ctx:number("fade"))
  return Step.next
end } }

B["audio.music.is-playing@1"] = { check = function(ctx)
  return Sounds.of(ctx):isMusicPlaying(World().of(ctx):asset(ctx, "clip"))
end }

function M.setUp(world)
  local sounds = Sounds.ofWorld(world)
  world.host:on("ticked", function() sounds:step(world.realDeltaTime) end)
end

return M
