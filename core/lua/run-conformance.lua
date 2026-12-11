-- Runs the conformance suite (conformance/cases) on Strand for Lua.
-- Usage, from the repository root: lua core/lua/run-conformance.lua [casesDir]
--                              or: luajit core/lua/run-conformance.lua [casesDir]

local script = arg and arg[0] or "core/lua/run-conformance.lua"
local here = script:match("^(.*)[/\\]") or "."
package.path = here .. "/?.lua;" .. here .. "/?/init.lua;" .. package.path

local strand = require("strand")
local conformance = require("strand.conformance")

local dir = arg[1] or (here .. "/../../conformance/cases")
local catalog = strand.coreCatalog()
print(string.format("Strand for Lua %s on %s", strand.VERSION, jit and jit.version or _VERSION))
local _, failed = conformance.runAll(dir, catalog)
os.exit(failed == 0 and 0 or 1)
