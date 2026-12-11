-- Strand for Lua: the runtime of the Strand visual scripting convention
-- (Event > Triggers > Instructions > Conditions), for Lua 5.1 to 5.4 and LuaJIT.
--
--   local strand = require("strand")
--   local host = strand.newHost()                -- a Host with the core catalog
--   local ev = host:load(jsonText, owner)       -- validates, compiles and enables an Event
--   host:sendCommand("open")
--   host:tick(dt)                               -- once per frame
--
-- Engine adapters add their own nodes to a catalog (catalog:add or catalog:addFromJson) and set
-- host.objectResolver. See core/lua/README.md.

local name = ...
local prefix = name:gsub("%.init$", "") .. "."

local json = require(prefix .. "json")
local V = require(prefix .. "value")
local Catalog = require(prefix .. "catalog")
local Compiler = require(prefix .. "compiler")
local R = require(prefix .. "runtime")
local CoreNodes = require(prefix .. "nodes.core")

local strand = {
  VERSION = "0.1.0-preview.1",
  SPEC = "0",
  json = json,
  value = V,
  Catalog = Catalog,
  compiler = Compiler,
  runtime = R,
  Host = R.Host,
  Step = R.Step,
  Result = R.Result,
  null = V.null,
  fail = R.fail,
  args = R.args,
  ids = R.ids,
}

-- A catalog with the core nodes.
function strand.coreCatalog()
  return CoreNodes.addTo(Catalog.new())
end

-- A Host; with no catalog, it gets the core catalog.
function strand.newHost(catalog)
  return R.Host.new(catalog or strand.coreCatalog())
end

-- Reads an Event document from JSON text or decoded JSON.
function strand.readDocument(j) return Compiler.readDocument(j) end

-- Validates a document against a catalog (the core catalog by default). Returns the problems.
function strand.validate(doc, catalog)
  return Compiler.validate(doc, catalog or strand.coreCatalog())
end

return strand
