-- File access for a world in LÖVE: absolute paths go through Lua's io (scene files given on the
-- command line), relative paths through love.filesystem (the game's own files, also inside a
-- .love archive or a fused build).

local Scene = require("strand_stage.scene")
local World = require("strand_stage.world")

local M = {}

local function isAbsolute(path) return Scene.isAbsolute(path) end
M.isAbsolute = isAbsolute

function M.read(path)
  if isAbsolute(path) then return World.readFile(path) end
  local text, err = love.filesystem.read(path)
  if not text then error(path .. ": " .. tostring(err), 0) end
  return text
end

function M.exists(path)
  if isAbsolute(path) then return World.fileExists(path) end
  local info = love.filesystem.getInfo(path)
  return info ~= nil and info.type == "file"
end

-- The bytes of a file as LÖVE FileData, for images and sounds.
function M.fileData(path)
  return love.filesystem.newFileData(M.read(path), Scene.fileName(path))
end

-- The working folder of the process, with forward slashes.
function M.workingDirectory()
  local cwd = love.filesystem.getWorkingDirectory() or os.getenv("PWD") or "."
  return (cwd:gsub("\\", "/"))
end

-- An absolute path for a path given on the command line.
function M.absolute(path)
  if isAbsolute(path) then return Scene.fullPath(nil, path) end
  return Scene.fullPath(M.workingDirectory(), path)
end

-- A save store (strand_stage.modules.save) in LÖVE's save folder: paths are relative to it.
function M.saveStore()
  return {
    exists = function(path)
      local info = love.filesystem.getInfo(path)
      return info ~= nil and info.type == "file"
    end,
    read = function(path)
      local text, err = love.filesystem.read(path)
      if not text then error(path .. ": " .. tostring(err), 0) end
      return text
    end,
    write = function(path, text)
      local ok, err = love.filesystem.write(path, text)
      if not ok then error(path .. ": " .. tostring(err), 0) end
    end,
    remove = function(path) love.filesystem.remove(path) end,
    makeFolder = function(path) love.filesystem.createDirectory(path) end,
  }
end

return M
