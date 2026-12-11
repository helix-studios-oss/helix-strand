-- Strand for Lua: the conformance harness (conformance/README.md). Runs one case against a
-- catalog and compares the trace (or the validation problems) with what the case expects.

local base = (...):match("^(.-)[^%.]+$")
local json = require(base .. "json")
local V = require(base .. "value")
local Compiler = require(base .. "compiler")
local R = require(base .. "runtime")

local M = {}

local TRACE_FIELDS = { "ev", "run", "path", "type", "ok", "jump", "status", "reason", "text", "level", "t", "f" }

-- A trace event as JSON, with the fields in the order of the C# and JS harnesses.
function M.traceJson(e)
  local o = json.object()
  for _, k in ipairs(TRACE_FIELDS) do
    if e[k] ~= nil then json.set(o, k, e[k]) end
  end
  return o
end

local function matches(expected, actual)
  for k, v in json.pairs(expected) do
    local a = actual[k]
    if a == nil or not json.equal(v, a) then return false end
  end
  return true
end

local function toValue(j)
  local v = V.fromJson(j)
  if v == nil then error("not a value: " .. json.encode(j), 0) end
  return v
end

local function runValidation(c, catalog)
  local problems = Compiler.validate(c.event, catalog)
  local left = {}
  for i, p in ipairs(problems) do left[i] = p end
  local failures = {}
  for _, exp in ipairs(c.expectProblems) do
    local found = nil
    for i, p in ipairs(left) do
      if matches(exp, p) then found = i break end
    end
    if found then table.remove(left, found)
    else failures[#failures + 1] = "missing problem " .. json.encode(exp) end
  end
  for _, extra in ipairs(left) do
    failures[#failures + 1] = "unexpected problem " .. json.encode(json.object({ "path", extra.path, "code", extra.code, "message", extra.message }))
  end
  return failures, problems
end

local function runTrace(c, catalog)
  local trace = {}
  local host = R.Host.new(catalog)
  host.tracer = function(e) trace[#trace + 1] = e end
  if c.vars then
    for scope, vars in json.pairs(c.vars) do
      for k, v in json.pairs(vars) do host.variables:set(R.parseScope(scope), k, toValue(v)) end
    end
  end
  local ev = host:load(c.event)
  for _, step in ipairs(c.steps) do
    if step.command ~= nil then
      local params = nil
      if step.params then
        params = {}
        for k, v in json.pairs(step.params) do params[k] = toValue(v) end
      end
      local target = type(step.target) == "string" and step.target or nil
      ev:sendCommand(step.command, target, params)
    elseif step.tick ~= nil then
      local times = step.times or 1
      for _ = 1, times do host:tick(step.tick, step.real) end
    elseif step.enable ~= nil then ev:enable()
    elseif step.disable ~= nil then ev:disable()
    elseif step.stop ~= nil then ev:stop()
    elseif step.set ~= nil then
      local set = step.set
      host.variables:set(R.parseScope(set.scope or "global"), set.name, toValue(set.value))
    else
      error("unknown step " .. json.encode(step), 0)
    end
  end
  local observe = {}
  for _, name in ipairs(c.observe) do observe[name] = true end
  local observed = {}
  for _, e in ipairs(trace) do
    if observe[e.ev] then observed[#observed + 1] = e end
  end
  local failures = {}
  local n = math.max(#observed, #c.expect)
  for i = 1, n do
    local exp, act = c.expect[i], observed[i]
    if not exp then failures[#failures + 1] = string.format("[%d] unexpected %s", i - 1, json.encode(M.traceJson(act)))
    elseif not act then failures[#failures + 1] = string.format("[%d] missing %s", i - 1, json.encode(exp))
    elseif not matches(exp, act) then
      failures[#failures + 1] = string.format("[%d] expected %s, got %s", i - 1, json.encode(exp), json.encode(M.traceJson(act)))
    end
  end
  return failures, observed
end

-- Runs a case (decoded JSON or text). Returns passed, failures (list of text), observed.
function M.runCase(c, catalog)
  if type(c) == "string" then c = json.decode(c) end
  local ok, failures, observed = pcall(function()
    if c.expectProblems ~= nil then return runValidation(c, catalog) end
    return runTrace(c, catalog)
  end)
  if not ok then return false, { "runner error: " .. tostring(failures) }, {} end
  return #failures == 0, failures, observed
end

-- The case files under a directory, sorted (uses the shell: find on Unix, dir on Windows).
function M.findCases(dir)
  local files = {}
  local windows = package.config:sub(1, 1) == "\\"
  local cmd = windows and ('dir /s /b "' .. dir .. '\\*.json"') or ('find "' .. dir .. '" -name "*.json" -type f')
  local p = io.popen(cmd)
  if not p then error("cannot list " .. dir, 2) end
  for line in p:lines() do
    line = line:gsub("\r$", "")
    if line ~= "" then files[#files + 1] = line end
  end
  p:close()
  table.sort(files)
  return files
end

function M.readFile(path)
  local f, err = io.open(path, "rb")
  if not f then error(err, 2) end
  local text = f:read("*a")
  f:close()
  return text
end

-- Runs every case under a directory. Prints PASS/FAIL lines through out (print by default) and
-- returns passed, failed.
function M.runAll(dir, catalog, out)
  out = out or print
  local passed, failed = 0, 0
  for _, file in ipairs(M.findCases(dir)) do
    local c = json.decode(M.readFile(file))
    local ok, failures = M.runCase(c, catalog)
    if ok then
      passed = passed + 1
      out("PASS " .. tostring(c.id))
    else
      failed = failed + 1
      out("FAIL " .. tostring(c.id) .. " (" .. file .. ")")
      for i = 1, math.min(#failures, 5) do out("   " .. failures[i]) end
    end
  end
  out(string.format("\n%d passed, %d failed", passed, failed))
  return passed, failed
end

return M
