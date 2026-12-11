-- Strand for Lua: runtime values (format §3, execution §12-13).
--
--   null       value.null (the same object as json.null)
--   number     a Lua number
--   bool       a Lua boolean
--   text       a Lua string
--   vector     value.vector{1, 2, 3}: numbers only
--   list       value.list{...}: any values
--   reference  value.reference("object" | "asset", path)
--
-- Vectors and lists are immutable by convention: nodes must not change the tables they receive.

local base = (...):match("^(.-)[^%.]+$")
local json = require(base .. "json")

local V = {}

V.null = json.null

local VECTOR = { __name = "strand.vector" }
local LIST = { __name = "strand.list" }
local REFERENCE = { __name = "strand.reference" }
REFERENCE.__tostring = function(r) return r.kind .. ":" .. r.path end

function V.vector(components) return setmetatable(components, VECTOR) end
function V.list(items) return setmetatable(items, LIST) end
function V.reference(kind, path) return setmetatable({ kind = kind, path = path }, REFERENCE) end

function V.isNull(v) return v == nil or v == json.null end
function V.isVector(v) return type(v) == "table" and getmetatable(v) == VECTOR end
function V.isList(v) return type(v) == "table" and getmetatable(v) == LIST end
function V.isReference(v) return type(v) == "table" and getmetatable(v) == REFERENCE end

-- The kind of a value: null, number, bool, text, vector, list or reference.
function V.kind(v)
  local t = type(v)
  if v == nil or v == json.null then return "null" end
  if t == "number" then return "number" end
  if t == "boolean" then return "bool" end
  if t == "string" then return "text" end
  local mt = getmetatable(v)
  if mt == VECTOR then return "vector" end
  if mt == LIST then return "list" end
  if mt == REFERENCE then return "reference" end
  error("not a Strand value: " .. tostring(v), 2)
end

-- The type used by strict variables (execution §13): null, number, bool, string, vectorN, list, reference.
function V.typeName(v)
  local k = V.kind(v)
  if k == "text" then return "string" end
  if k == "vector" then return "vector" .. #v end
  return k
end

-- ---------------------------------------------------------------------------------------------
-- Number text: ECMAScript Number::toString (execution §12), so every engine prints 1, 0.5, 1e+21.

local function shortestDigits(x)
  -- x is positive and finite. Returns digits and n with x = 0.digits × 10^n.
  for p = 1, 17 do
    local s = string.format("%." .. (p - 1) .. "e", x)
    if tonumber(s) == x or p == 17 then
      local mantissa, exponent = s:match("^([%d%.]+)e([-+]%d+)$")
      local digits = mantissa:gsub("%.", ""):gsub("0+$", "")
      if digits == "" then digits = "0" end
      return digits, tonumber(exponent) + 1
    end
  end
end

function V.formatNumber(x)
  if x ~= x then return "NaN" end
  if x == math.huge then return "Infinity" end
  if x == -math.huge then return "-Infinity" end
  if x == 0 then return "0" end
  local sign = ""
  if x < 0 then sign = "-"; x = -x end
  local digits, n = shortestDigits(x)
  local k = #digits
  if k <= n and n <= 21 then
    return sign .. digits .. string.rep("0", n - k)
  elseif 0 < n and n <= 21 then
    return sign .. digits:sub(1, n) .. "." .. digits:sub(n + 1)
  elseif -6 < n and n <= 0 then
    return sign .. "0." .. string.rep("0", -n) .. digits
  end
  local e = n - 1
  local s = sign .. digits:sub(1, 1)
  if k > 1 then s = s .. "." .. digits:sub(2) end
  return s .. "e" .. (e < 0 and "-" or "+") .. tostring(math.abs(e))
end

-- Text conversion (execution §12).
function V.toText(v)
  local k = V.kind(v)
  if k == "null" then return "null" end
  if k == "number" then return V.formatNumber(v) end
  if k == "bool" then return v and "true" or "false" end
  if k == "text" then return v end
  if k == "vector" or k == "list" then
    local parts = {}
    for i = 1, #v do parts[i] = V.toText(v[i]) end
    return "(" .. table.concat(parts, ", ") .. ")"
  end
  return v.kind .. ":" .. v.path
end

-- Equality by content: same kind and same contents.
function V.equals(a, b)
  local ka, kb = V.kind(a), V.kind(b)
  if ka ~= kb then return false end
  if ka == "null" then return true end
  if ka == "vector" or ka == "list" then
    if #a ~= #b then return false end
    for i = 1, #a do if not V.equals(a[i], b[i]) then return false end end
    return true
  end
  if ka == "reference" then return a.kind == b.kind and a.path == b.path end
  return a == b
end

-- ---------------------------------------------------------------------------------------------
-- JSON

-- A reference literal: an object with one key, asset or object, whose value is a string.
function V.referenceFromJson(j)
  if not json.isObject(j) then return nil end
  local keys = json.keys(j)
  if #keys ~= 1 then return nil end
  local k = keys[1]
  if (k == "asset" or k == "object") and type(j[k]) == "string" then return V.reference(k, j[k]) end
  return nil
end

-- Converts a JSON literal to a value. Returns nil (not null) when the JSON is not a value literal.
function V.fromJson(j)
  local t = type(j)
  if j == json.null or t == "number" or t == "boolean" or t == "string" then return j end
  if json.isArray(j) then
    local allNumbers = true
    for i = 1, #j do if type(j[i]) ~= "number" then allNumbers = false break end end
    if allNumbers then
      local c = {}
      for i = 1, #j do c[i] = j[i] end
      return V.vector(c)
    end
    local items = {}
    for i = 1, #j do
      local item = V.fromJson(j[i])
      if item == nil then return nil end
      items[i] = item
    end
    return V.list(items)
  end
  return V.referenceFromJson(j)
end

function V.toJson(v)
  local k = V.kind(v)
  if k == "vector" or k == "list" then
    local a = json.array()
    for i = 1, #v do a[i] = V.toJson(v[i]) end
    return a
  end
  if k == "reference" then return json.object({ v.kind, v.path }) end
  if k == "null" then return json.null end
  return v
end

-- ---------------------------------------------------------------------------------------------
-- Colors: #RRGGBB or #RRGGBBAA (format §3).

function V.isColor(text)
  return type(text) == "string" and (text:match("^#%x%x%x%x%x%x$") ~= nil or text:match("^#%x%x%x%x%x%x%x%x$") ~= nil)
end

-- Red, green, blue and alpha in 0..1, or nil for text that is not a color.
function V.parseColor(text)
  if not V.isColor(text) then return nil end
  local function hex(i) return tonumber(text:sub(i, i + 1), 16) / 255 end
  local a = 1
  if #text == 9 then a = hex(8) end
  return hex(2), hex(4), hex(6), a
end

return V
