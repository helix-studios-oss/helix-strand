-- Runs the tests of Strand for LÖVE without LÖVE: the conformance suite on the Lua core, the
-- catalog check and the Strand Stage tests.
-- Usage, from the repository root: luajit engines/love/tests/run.lua   (or lua5.1 / lua5.4)

local script = arg and arg[0] or "engines/love/tests/run.lua"
local here = script:match("^(.*)[/\\]tests[/\\][^/\\]*$") or "."
package.path = here .. "/?.lua;" .. here .. "/?/init.lua;" .. package.path

local tests = require("tests.stage_tests")
print(string.format("Strand for LÖVE tests on %s", jit and jit.version or _VERSION))
local _, failed = tests.run(print)
os.exit(failed == 0 and 0 or 1)
