-- Strand for Lua: Event documents (format §1-2), validation against a catalog (format §6) and
-- compilation. A port of the C# core's EventDocument and Validator: the same problem paths, codes
-- and messages.

local base = (...):match("^(.-)[^%.]+$")
local json = require(base .. "json")
local V = require(base .. "value")

local M = {}

M.FORMAT = "strand.event/0"

local function str(j, key)
  local v = j[key]
  if type(v) == "string" then return v end
  return nil
end

local function bool(j, key, default)
  local v = j[key]
  if type(v) == "boolean" then return v end
  return default
end

-- ---------------------------------------------------------------------------------------------
-- Documents: read leniently. Problems surface during validation.

local function readNode(j)
  if not json.isObject(j) then return { type = "", params = {}, enabled = true, source = j } end
  local p = j.params
  local params = {}
  if json.isObject(p) then
    for k, v in json.pairs(p) do params[#params + 1] = { k, v } end
  end
  return {
    type = str(j, "type") or "",
    params = params,
    key = str(j, "key"),
    enabled = bool(j, "enabled", true),
    breakpoint = bool(j, "breakpoint", false),
    note = str(j, "note"),
    negate = bool(j, "negate", false),
    source = j,
  }
end
M.readNode = readNode

local function readList(j)
  local list = {}
  if json.isArray(j) then
    for i = 1, #j do list[i] = readNode(j[i]) end
  end
  return list
end

local POLICIES = { ignore = true, restart = true, queue = true, parallel = true }

local DOCUMENT = { __name = "strand.document" }

function M.isDocument(d) return type(d) == "table" and getmetatable(d) == DOCUMENT end

-- Reads an Event document from decoded JSON (or JSON text).
function M.readDocument(j)
  if type(j) == "string" then j = json.decode(j) end
  if not json.isObject(j) then error("An Event document must be a JSON object", 2) end
  local doc = {
    id = str(j, "id") or "",
    format = str(j, "format") or "",
    name = str(j, "name"),
    note = str(j, "note"),
    enabled = bool(j, "enabled", true),
    triggers = readList(j.triggers),
    instructions = readList(j.instructions),
    reentry = { policy = "ignore", limit = nil },
    source = j,
  }
  setmetatable(doc, DOCUMENT)
  local r = j.reentry
  if json.isObject(r) then
    local policy = str(r, "policy")
    doc.reentry.policy = POLICIES[policy] and policy or "ignore"
    local limit = r.limit
    if type(limit) == "number" and limit >= 1 and limit <= 2147483647 then
      doc.reentry.limit = limit >= 0 and math.floor(limit) or math.ceil(limit)
    end
  end
  return doc
end

-- The effective reentry limit: the document's, or the default (queue 1, parallel 4).
function M.effectiveLimit(reentry)
  if reentry.limit then return reentry.limit end
  return reentry.policy == "parallel" and 4 or 1
end

-- ---------------------------------------------------------------------------------------------
-- Compiled nodes and parameter values
--
--   compiled node  { desc, data, enabled, negate, breakpoint, params = { [i] = pv } }
--   pv             { kind = "literal", value } | { kind = "signal", node } |
--                  { kind = "list", items = { pv... } } | { kind = "nodes", nodes = { node... } }

local NO_NODES = {}
local NO_ITEMS = {}

local function defaultOf(pdesc)
  local cached = pdesc.defaultPv
  if cached then return cached end
  local pv
  if pdesc.type == "instructions" or pdesc.type == "conditions" then
    pv = { kind = "nodes", nodes = NO_NODES }
  elseif pdesc.type == "values" then
    pv = { kind = "list", items = NO_ITEMS }
  else
    local v = V.fromJson(pdesc.default)
    if v == nil then error("defaults must be literals: " .. pdesc.name, 2) end
    pv = { kind = "literal", value = v }
  end
  pdesc.defaultPv = pv
  return pv
end

local Node = {}
Node.__index = Node
M.Node = Node

-- The parameter value at an index: the document's, or the catalog default.
function Node:param(i)
  local pv = self.params[i]
  if pv then return pv end
  local pdesc = self.desc.params[i]
  if pdesc.required then error("missing required parameter " .. pdesc.name, 2) end
  return defaultOf(pdesc)
end

-- A parameter written as a literal (or left at its default): true and the value. Signals give
-- false, as they only have a value inside a run. Adapters use it to match Triggers (a key, a tag…).
function Node:literal(name)
  local i = self.desc.index[name]
  if not i then return false, V.null end
  local pv = self:param(i)
  if pv.kind == "literal" then return true, pv.value end
  return false, V.null
end

-- ---------------------------------------------------------------------------------------------
-- Validation and compilation

local KIND_NAMES = { trigger = "trigger", instruction = "instruction", condition = "condition", signal = "signal" }

local function returnsCompatible(returns, t)
  if returns == "any" or t == "any" then return true end
  if t == "number" or t == "integer" then return returns == "number" end
  if t == "enum" then return returns == "string" end
  return returns == t
end

local Compilation = {}
Compilation.__index = Compilation

function Compilation:add(path, code, message)
  self.problems[#self.problems + 1] = { path = path, code = code, message = message }
end

function Compilation:invalid(path, t)
  self:add(path, "invalid-value", "expected " .. t)
  return nil
end

function Compilation:compileEvent(doc)
  if doc.format ~= M.FORMAT then self:add("format", "invalid-format", "expected " .. M.FORMAT) end
  self:checkReentry(doc)
  local triggers = self:compileList(doc.triggers, "trigger", "triggers")
  local instructions = self:compileList(doc.instructions, "instruction", "instructions")
  return { document = doc, triggers = triggers, instructions = instructions }
end

function Compilation:checkReentry(doc)
  local source = doc.source
  local r = source and json.isObject(source) and source.reentry
  if r == nil or r == json.null then return end
  local policy = json.isObject(r) and str(r, "policy") or nil
  if not POLICIES[policy] then
    self:add("reentry/policy", "invalid-value", "expected ignore, restart, queue or parallel")
  end
  local limit = json.isObject(r) and r.limit or nil
  if limit ~= nil and not (type(limit) == "number" and limit >= 1 and limit <= 2147483647 and math.floor(limit) == limit) then
    self:add("reentry/limit", "invalid-value", "expected an integer of at least 1")
  end
end

function Compilation:compileList(list, kind, path)
  local result = {}
  for i, data in ipairs(list) do
    local p = path .. "/" .. (i - 1)
    local desc = self.catalog:get(data.type, kind)
    if not desc then
      self:add(p, "unknown-node", "unknown " .. KIND_NAMES[kind] .. " " .. data.type)
    else
      result[#result + 1] = setmetatable({
        desc = desc, data = data, enabled = data.enabled, negate = data.negate, breakpoint = data.breakpoint,
        params = self:compileParams(desc, data.params, p),
      }, Node)
    end
  end
  return result
end

function Compilation:compileParams(desc, raw, path)
  local values = {}
  local present = {}
  for _, pair in ipairs(raw) do
    local key, v = pair[1], pair[2]
    present[key] = true
    if key:sub(1, 2) ~= "x-" then
      local p = path .. "/" .. key
      local index = desc.index[key]
      if not index then
        self:add(p, "unknown-parameter", "unknown parameter " .. key)
      else
        local pdesc = desc.params[index]
        if pdesc.type == "instructions" or pdesc.type == "conditions" then
          if not json.isArray(v) then
            self:add(p, "invalid-value", "expected a list of nodes")
          else
            local nodes = {}
            for i = 1, #v do nodes[i] = readNode(v[i]) end
            local kind = pdesc.type == "instructions" and "instruction" or "condition"
            values[index] = { kind = "nodes", nodes = self:compileList(nodes, kind, p) }
          end
        else
          values[index] = self:compileValue(v, pdesc.type, pdesc, p)
        end
      end
    end
  end
  for _, pdesc in ipairs(desc.params) do
    if pdesc.required and not present[pdesc.name] then
      self:add(path .. "/" .. pdesc.name, "missing-parameter", "missing parameter " .. pdesc.name)
    end
  end
  return values
end

function Compilation:compileValue(v, t, pdesc, path)
  local signalId = json.isObject(v) and str(v, "signal") or nil
  if signalId then
    local sdesc = self.catalog:get(signalId, "signal")
    if not sdesc then
      self:add(path, "unknown-node", "unknown signal " .. signalId)
      return nil
    end
    if not returnsCompatible(sdesc.returns, t) then
      self:add(path, "invalid-value", signalId .. " returns " .. sdesc.returns .. ", expected " .. t)
    end
    local raw = {}
    if json.isObject(v.params) then
      for k, pv in json.pairs(v.params) do raw[#raw + 1] = { k, pv } end
    end
    local data = { type = signalId, params = raw, enabled = true, negate = false, breakpoint = false, source = v }
    return { kind = "signal", node = setmetatable({
      desc = sdesc, data = data, enabled = true, negate = false, breakpoint = false,
      params = self:compileParams(sdesc, raw, path),
    }, Node) }
  end

  if t == "any" then
    if json.isArray(v) then
      for i = 1, #v do
        if type(v[i]) ~= "number" then
          self:add(path, "invalid-value", "expected a vector literal")
          return nil
        end
      end
    elseif json.isObject(v) and not V.referenceFromJson(v) then
      self:add(path, "invalid-value", "expected a value")
      return nil
    end
    return { kind = "literal", value = V.fromJson(v) }
  elseif t == "values" then
    if not json.isArray(v) then
      self:add(path, "invalid-value", "expected a list of values")
      return nil
    end
    local items, ok = {}, true
    for i = 1, #v do
      local item = self:compileValue(v[i], "any", nil, path .. "/" .. (i - 1))
      if item == nil then ok = false else items[i] = item end
    end
    if ok then return { kind = "list", items = items } end
    return nil
  elseif t == "enum" then
    local found = false
    if type(v) == "string" and pdesc then
      for _, allowed in ipairs(pdesc.values) do if allowed == v then found = true break end end
    end
    if not found then
      self:add(path, "invalid-value", "expected one of " .. table.concat(pdesc and pdesc.values or {}, ", "))
      return nil
    end
    return { kind = "literal", value = v }
  elseif t == "number" or t == "integer" then
    if type(v) ~= "number" then return self:invalid(path, t) end
    return { kind = "literal", value = v }
  elseif t == "string" then
    if type(v) ~= "string" then return self:invalid(path, t) end
    return { kind = "literal", value = v }
  elseif t == "bool" then
    if type(v) ~= "boolean" then return self:invalid(path, t) end
    return { kind = "literal", value = v }
  elseif t == "vector2" or t == "vector3" then
    local size = t == "vector2" and 2 or 3
    if not json.isArray(v) or #v ~= size then return self:invalid(path, t) end
    local c = {}
    for i = 1, size do
      if type(v[i]) ~= "number" then return self:invalid(path, t) end
      c[i] = v[i]
    end
    return { kind = "literal", value = V.vector(c) }
  elseif t == "color" then
    if not V.isColor(v) then return self:invalid(path, t) end
    return { kind = "literal", value = v }
  elseif t == "object" or t == "asset" then
    if v == json.null then return { kind = "literal", value = V.null } end
    local r = V.referenceFromJson(v)
    if not r or r.kind ~= t then return self:invalid(path, t) end
    return { kind = "literal", value = r }
  end
  return self:invalid(path, t)
end

-- Validates a document (decoded JSON, text, or a read document). Returns the list of problems.
function M.validate(doc, catalog)
  if not M.isDocument(doc) then doc = M.readDocument(doc) end
  local c = setmetatable({ catalog = catalog, problems = {} }, Compilation)
  c:compileEvent(doc)
  return c.problems
end

-- Compiles a document. Returns the compiled Event, or nil and the problems.
function M.compile(doc, catalog)
  if not M.isDocument(doc) then doc = M.readDocument(doc) end
  local c = setmetatable({ catalog = catalog, problems = {} }, Compilation)
  local compiled = c:compileEvent(doc)
  if #c.problems > 0 then return nil, c.problems end
  return compiled
end

-- The document path of every node of a compiled Event, for debuggers.
function M.pathOf(compiled, node)
  if not compiled.paths then
    local index = {}
    local addList, addValue
    local function addNode(n, path)
      index[n] = path
      for i, pdesc in ipairs(n.desc.params) do
        local pv = n.params[i]
        if pv then addValue(pv, path .. "/" .. pdesc.name) end
      end
    end
    function addValue(pv, path)
      if pv.kind == "nodes" then addList(pv.nodes, path)
      elseif pv.kind == "signal" then addNode(pv.node, path)
      elseif pv.kind == "list" then
        for i, item in ipairs(pv.items) do addValue(item, path .. "/" .. (i - 1)) end
      end
    end
    function addList(list, path)
      for i, n in ipairs(list) do addNode(n, path .. "/" .. (i - 1)) end
    end
    addList(compiled.triggers, "triggers")
    addList(compiled.instructions, "instructions")
    compiled.paths = index
  end
  return compiled.paths[node]
end

M.defaultOf = defaultOf

return M
