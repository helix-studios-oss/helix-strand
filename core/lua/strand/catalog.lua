-- Strand for Lua: node catalogs (spec/catalog-v0.md).
--
-- A descriptor holds a node's id, kind, title, parameters and presentation (icon, summary), plus
-- its behaviour:
--   Trigger      no behaviour; adapters fire it.
--   Instruction  instruction = { enter = fn(self, ctx), tick = fn(self, ctx), child = fn(self, ctx, outcome), cancel = fn(self, ctx) }
--                A fresh object whose metatable __index is that table is made each time the node
--                starts, so a node keeps its own state in self.
--   Condition    check = fn(ctx) -> boolean
--   Signal       get = fn(ctx) -> value, and returns (a parameter type name)
--
-- Descriptors can be built from catalog JSON (the format engines export, which keeps the C# and Lua
-- catalogs identical) with Catalog:addFromJson(data, behaviours).

local base = (...):match("^(.-)[^%.]+$")
local json = require(base .. "json")
local V = require(base .. "value")

local Catalog = {}
Catalog.__index = Catalog

local ID_PATTERN_PART = "^[a-z][a-z0-9-]*$"

-- True for a valid NodeId: dotted lowercase names and a version, like core.control.if@1.
function Catalog.isNodeId(id)
  if type(id) ~= "string" then return false end
  local name, version = id:match("^(.+)@(%d+)$")
  if not name then return false end
  local parts = 0
  for part in (name .. "."):gmatch("([^%.]*)%.") do
    if not part:match(ID_PATTERN_PART) then return false end
    parts = parts + 1
  end
  return parts >= 2
end

local PARAM_TYPES = {
  any = true, number = true, integer = true, string = true, bool = true, enum = true, values = true,
  instructions = true, conditions = true, vector2 = true, vector3 = true, color = true, object = true, asset = true,
}
Catalog.PARAM_TYPES = PARAM_TYPES

local KINDS = { trigger = true, instruction = true, condition = true, signal = true }

function Catalog.new()
  return setmetatable({ byId = {}, nodes = {} }, Catalog)
end

-- Turns a parameter's JSON description into a parameter descriptor.
local function paramFromJson(p)
  local param = {
    name = p.name,
    type = p.type,
    required = p.required == true,
    description = p.description,
    hint = p.hint,
    label = p.label,
    values = nil,
    optionLabels = nil,
  }
  if not PARAM_TYPES[param.type] then error("unknown parameter type " .. tostring(p.type), 3) end
  if not param.required then
    if p.default == nil then error("parameter " .. p.name .. " has neither a default nor required = true", 3) end
    param.default = p.default
  end
  if p.values then
    param.values = {}
    for i, v in ipairs(p.values) do param.values[i] = v end
  end
  if p.optionLabels then
    param.optionLabels = {}
    for k, v in json.pairs(p.optionLabels) do param.optionLabels[k] = v end
  end
  return param
end

-- Adds a descriptor. def = { id, kind, title, params = { {name, type, default | required, values}... },
-- description, icon, summary, returns, instruction | check | get }.
function Catalog:add(def)
  if not Catalog.isNodeId(def.id) then error("invalid NodeId " .. tostring(def.id), 2) end
  if not KINDS[def.kind] then error(def.id .. ": unknown kind " .. tostring(def.kind), 2) end
  if self.byId[def.id] then error("duplicate node " .. def.id, 2) end
  def.params = def.params or {}
  def.index = {}
  for i, p in ipairs(def.params) do
    if def.index[p.name] then error(def.id .. ": duplicate parameter " .. p.name, 2) end
    def.index[p.name] = i
    if p.default == nil and not p.required then error(def.id .. "." .. p.name .. ": needs a default or required = true", 2) end
    if p.type == "enum" then
      local found = false
      for _, v in ipairs(p.values or {}) do if v == p.default then found = true end end
      if not found and not p.required then error(def.id .. "." .. p.name .. ": the default must be one of the values", 2) end
    end
  end
  if def.kind == "instruction" then
    if type(def.instruction) ~= "table" or type(def.instruction.enter) ~= "function" then
      error(def.id .. ": an instruction needs behaviour with enter", 2)
    end
    def.instructionMeta = { __index = def.instruction }
  end
  if def.kind == "condition" and type(def.check) ~= "function" then error(def.id .. ": a condition needs check", 2) end
  if def.kind == "signal" then
    if type(def.get) ~= "function" then error(def.id .. ": a signal needs get", 2) end
    def.returns = def.returns or "any"
  end
  self.byId[def.id] = def
  self.nodes[#self.nodes + 1] = def
  return def
end

-- Adds the nodes of catalog JSON (decoded, or as text) with their behaviour, given by id:
-- behaviours[id] = { instruction = {...} } | { check = fn } | { get = fn } | {} for Triggers.
-- Every node needs behaviour and every behaviour needs a node, so the two never drift apart.
function Catalog:addFromJson(data, behaviours)
  if type(data) == "string" then data = json.decode(data) end
  local seen = {}
  for _, n in ipairs(data.nodes) do
    local b = behaviours[n.id]
    if not b then error("no Lua behaviour for " .. n.id, 2) end
    seen[n.id] = true
    local params = {}
    for i, p in ipairs(n.params) do params[i] = paramFromJson(p) end
    self:add({
      id = n.id, kind = n.kind, title = n.title, description = n.description, icon = n.icon,
      summary = n.summary, returns = n.returns, params = params,
      instruction = b.instruction, check = b.check, get = b.get,
    })
  end
  for id in pairs(behaviours) do
    if not seen[id] then error("behaviour for " .. id .. ", which is not in the catalog data", 2) end
  end
  return self
end

function Catalog:get(id, kind)
  local d = self.byId[id]
  if d and (kind == nil or d.kind == kind) then return d end
  return nil
end

-- Writes the catalog in the strand.catalog/0 format (the same as the C# engines export).
function Catalog:toJson(info)
  info = info or {}
  local nodes = json.array()
  for _, d in ipairs(self.nodes) do
    local n = json.object({ "id", d.id, "kind", d.kind, "title", d.title })
    if d.description then json.set(n, "description", d.description) end
    if d.icon then json.set(n, "icon", d.icon) end
    if d.summary then json.set(n, "summary", d.summary) end
    if d.kind == "signal" then json.set(n, "returns", d.returns) end
    local params = json.array()
    for _, p in ipairs(d.params) do
      local pj = json.object({ "name", p.name, "type", p.type, "required", p.required == true })
      if not p.required then json.set(pj, "default", p.default) end
      if p.values then
        local values = json.array()
        for i, v in ipairs(p.values) do values[i] = v end
        json.set(pj, "values", values)
      end
      if p.description then json.set(pj, "description", p.description) end
      if p.label then json.set(pj, "label", p.label) end
      if p.hint then json.set(pj, "hint", p.hint) end
      if p.optionLabels then
        local labels = json.object()
        for _, v in ipairs(p.values or {}) do
          if p.optionLabels[v] then json.set(labels, v, p.optionLabels[v]) end
        end
        json.set(pj, "optionLabels", labels)
      end
      params[#params + 1] = pj
    end
    json.set(n, "params", params)
    nodes[#nodes + 1] = n
  end
  return json.object({
    "format", "strand.catalog/0",
    "engine", info.engine or "lua",
    "package", info.package or "strand-lua",
    "version", info.version or "0.1.0-preview.1",
    "nodes", nodes,
  })
end

-- ---------------------------------------------------------------------------------------------
-- Summary templates: {param} is a value; [ ... ] is shown only when a parameter inside it is not at
-- its default. Brackets do not nest; doubled characters ({{ }} [[ ]]) are literal.

function Catalog.renderSummary(template, display, isDefault)
  local out, optional, shown = {}, nil, false
  local i, n = 1, #template
  while i <= n do
    local c = template:sub(i, i)
    local doubled = template:sub(i + 1, i + 1) == c
    local target = optional or out
    if (c == "{" or c == "}" or c == "[" or c == "]") and doubled then
      target[#target + 1] = c
      i = i + 2
    elseif c == "{" then
      local close = template:find("}", i + 1, true)
      if not close then error("unclosed '{' in " .. template, 2) end
      local name = template:sub(i + 1, close - 1)
      target[#target + 1] = display(name)
      if optional and not isDefault(name) then shown = true end
      i = close + 1
    elseif c == "[" then
      if optional then error("nested '[' in " .. template, 2) end
      optional, shown = {}, false
      i = i + 1
    elseif c == "]" then
      if not optional then error("unopened ']' in " .. template, 2) end
      if shown then for _, part in ipairs(optional) do out[#out + 1] = part end end
      optional = nil
      i = i + 1
    else
      target[#target + 1] = c
      i = i + 1
    end
  end
  if optional then error("unclosed '[' in " .. template, 2) end
  return table.concat(out)
end

-- Value literal of a parameter default, as a runtime value.
function Catalog.defaultValue(param)
  if param.type == "instructions" or param.type == "conditions" or param.type == "values" then return nil end
  return V.fromJson(param.default)
end

return Catalog
