-- Strand for LÖVE: plays Strand Stage scenes (strand.scene/0) with LÖVE 11.
--   local strand_love = require("strand_love")
--   local player = strand_love.Player.new({ scene = "scenes/level.scene.json" })

return {
  VERSION = "0.1.0-preview.1",
  Player = require("strand_love.player"),
  Renderer = require("strand_love.renderer"),
  Input = require("strand_love.input"),
  Audio = require("strand_love.audio"),
  Files = require("strand_love.files"),
  Stage = require("strand_stage"),
}
