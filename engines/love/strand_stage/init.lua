-- Strand Stage for Lua: an engine-free runtime of Strand scene files (strand.scene/0), a port of
-- the C# Strand.Stage. strand_love plays it with LÖVE.
--
--   local stage = require("strand_stage")
--   local world = stage.World.new({ input = ..., audio = ... })
--   world:loadSceneFile("demo/basics.scene.json")
--   world:step(dt)   -- once per frame

local World = require("strand_stage.world")

return {
  VERSION = "0.1.0-preview.1",
  ENGINE = "love",
  PACKAGE = "strand-love",
  World = World,
  Scene = require("strand_stage.scene"),
  Object = require("strand_stage.object"),
  Easing = require("strand_stage.easing"),
  createCatalog = World.createCatalog,
}
