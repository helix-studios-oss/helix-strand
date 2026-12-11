-- Strand for Lua: JSON reading and writing.
--
-- Objects and arrays decode to tables marked with the OBJECT and ARRAY metatables, so an empty
-- object and an empty array stay different. Objects remember their key order. JSON null decodes
-- to json.null, a unique value (Lua tables cannot hold nil).

local json = {}

local null = setmetatable({}, { __tostring = function() return "null" end, __name = "json.null" })
json.null = null

local OBJECT = { __name = "json.object" }
local ARRAY = { __name = "json.array" }
json.OBJECT = OBJECT
json.ARRAY = ARRAY

-- Key order of objects, by object. Weak keys: an object's order goes away with it.
local order = setmetatable({}, { __mode = "k" })

function json.object(keys_and_values)
  local o = setmetatable({}, OBJECT)
  order[o] = {}
  if keys_and_values then
    for i = 1, #keys_and_values, 2 do json.set(o, keys_and_values[i], keys_and_values[i + 1]) end
  end
  return o
end

function json.array(items)
  return setmetatable(items or {}, ARRAY)
end

function json.isObject(v) return type(v) == "table" and getmetatable(v) == OBJECT end
function json.isArray(v) return type(v) == "table" and getmetatable(v) == ARRAY end

-- Sets a key of an object, keeping the key order (new keys go last).
function json.set(o, key, value)
  local keys = order[o]
  if not keys then
    keys = {}
    order[o] = keys
  end
  if value == nil then
    if o[key] ~= nil then
      o[key] = nil
      for i = #keys, 1, -1 do if keys[i] == key then table.remove(keys, i) break end end
    end
    return
  end
  if o[key] == nil then keys[#keys + 1] = key end
  o[key] = value
end

-- The keys of an object in order. Plain tables give their string keys sorted.
function json.keys(o)
  local keys = order[o]
  if keys then
    local copy = {}
    for i = 1, #keys do if o[keys[i]] ~= nil then copy[#copy + 1] = keys[i] end end
    return copy
  end
  local sorted = {}
  for k in pairs(o) do if type(k) == "string" then sorted[#sorted + 1] = k end end
  table.sort(sorted)
  return sorted
end

-- Iterates an object's keys and values in order.
function json.pairs(o)
  local keys = json.keys(o)
  local i = 0
  return function()
    i = i + 1
    local k = keys[i]
    if k ~= nil then return k, o[k] end
  end
end

function json.count(o)
  return #json.keys(o)
end

-- ---------------------------------------------------------------------------------------------
-- Decoding

local escapes = { ['"'] = '"', ["\\"] = "\\", ["/"] = "/", b = "\b", f = "\f", n = "\n", r = "\r", t = "\t" }

local function utf8char(cp)
  if cp < 0x80 then return string.char(cp) end
  if cp < 0x800 then return string.char(0xC0 + math.floor(cp / 0x40), 0x80 + cp % 0x40) end
  if cp < 0x10000 then
    return string.char(0xE0 + math.floor(cp / 0x1000), 0x80 + math.floor(cp / 0x40) % 0x40, 0x80 + cp % 0x40)
  end
  return string.char(0xF0 + math.floor(cp / 0x40000), 0x80 + math.floor(cp / 0x1000) % 0x40,
    0x80 + math.floor(cp / 0x40) % 0x40, 0x80 + cp % 0x40)
end

local function decodeError(text, pos, what)
  local line, col = 1, 1
  for i = 1, pos - 1 do
    if text:sub(i, i) == "\n" then line = line + 1; col = 1 else col = col + 1 end
  end
  error(string.format("JSON: %s at line %d, column %d", what, line, col), 0)
end

local function skip(text, pos)
  local _, e = text:find("^[ \t\r\n]*", pos)
  return e + 1
end

local decodeValue

local function decodeString(text, pos)
  -- pos is at the opening quote
  local parts = {}
  local i = pos + 1
  while true do
    local s, e = text:find('^[^"\\]+', i)
    if s then
      parts[#parts + 1] = text:sub(s, e)
      i = e + 1
    end
    local c = text:sub(i, i)
    if c == '"' then return table.concat(parts), i + 1 end
    if c == "" then decodeError(text, pos, "unclosed string") end
    -- backslash
    local n = text:sub(i + 1, i + 1)
    if n == "u" then
      local hex = text:sub(i + 2, i + 5)
      if not hex:match("^%x%x%x%x$") then decodeError(text, i, "bad unicode escape") end
      local cp = tonumber(hex, 16)
      i = i + 6
      if cp >= 0xD800 and cp <= 0xDBFF and text:sub(i, i + 1) == "\\u" then
        local lo = tonumber(text:sub(i + 2, i + 5), 16)
        if lo and lo >= 0xDC00 and lo <= 0xDFFF then
          cp = 0x10000 + (cp - 0xD800) * 0x400 + (lo - 0xDC00)
          i = i + 6
        end
      end
      parts[#parts + 1] = utf8char(cp)
    else
      local r = escapes[n]
      if not r then decodeError(text, i, "bad escape") end
      parts[#parts + 1] = r
      i = i + 2
    end
  end
end

function decodeValue(text, pos)
  pos = skip(text, pos)
  local c = text:sub(pos, pos)
  if c == "{" then
    local o = json.object()
    pos = skip(text, pos + 1)
    if text:sub(pos, pos) == "}" then return o, pos + 1 end
    while true do
      pos = skip(text, pos)
      if text:sub(pos, pos) ~= '"' then decodeError(text, pos, "expected a key") end
      local key
      key, pos = decodeString(text, pos)
      pos = skip(text, pos)
      if text:sub(pos, pos) ~= ":" then decodeError(text, pos, "expected ':'") end
      local v
      v, pos = decodeValue(text, pos + 1)
      json.set(o, key, v)
      pos = skip(text, pos)
      local d = text:sub(pos, pos)
      if d == "}" then return o, pos + 1 end
      if d ~= "," then decodeError(text, pos, "expected ',' or '}'") end
      pos = pos + 1
    end
  elseif c == "[" then
    local a = json.array()
    pos = skip(text, pos + 1)
    if text:sub(pos, pos) == "]" then return a, pos + 1 end
    while true do
      local v
      v, pos = decodeValue(text, pos)
      a[#a + 1] = v
      pos = skip(text, pos)
      local d = text:sub(pos, pos)
      if d == "]" then return a, pos + 1 end
      if d ~= "," then decodeError(text, pos, "expected ',' or ']'") end
      pos = pos + 1
    end
  elseif c == '"' then
    return decodeString(text, pos)
  elseif text:sub(pos, pos + 3) == "true" then
    return true, pos + 4
  elseif text:sub(pos, pos + 4) == "false" then
    return false, pos + 5
  elseif text:sub(pos, pos + 3) == "null" then
    return null, pos + 4
  else
    local s, e = text:find("^-?%d+%.?%d*[eE]?[-+]?%d*", pos)
    if not s then decodeError(text, pos, "unexpected character") end
    local n = tonumber(text:sub(s, e))
    if not n then decodeError(text, pos, "bad number") end
    return n, e + 1
  end
end

-- Parses JSON text. Raises an error with a line and column on bad input.
function json.decode(text)
  if type(text) ~= "string" then error("JSON: expected text", 2) end
  local v, pos = decodeValue(text, 1)
  pos = skip(text, pos)
  if pos <= #text then decodeError(text, pos, "trailing characters") end
  return v
end

-- ---------------------------------------------------------------------------------------------
-- Encoding

local function encodeString(s)
  return '"' .. s:gsub('[%c"\\]', function(c)
    if c == '"' then return '\\"' end
    if c == "\\" then return "\\\\" end
    if c == "\n" then return "\\n" end
    if c == "\r" then return "\\r" end
    if c == "\t" then return "\\t" end
    if c == "\b" then return "\\b" end
    if c == "\f" then return "\\f" end
    return string.format("\\u%04x", c:byte())
  end) .. '"'
end

-- Number text: integers without a fraction, other numbers with the shortest round-trip digits.
local function encodeNumber(n)
  if n ~= n or n == math.huge or n == -math.huge then return "null" end
  if n == math.floor(n) and math.abs(n) < 1e15 then return string.format("%d", n) end
  for p = 1, 17 do
    local s = string.format("%." .. p .. "g", n)
    if tonumber(s) == n then return s end
  end
  return string.format("%.17g", n)
end
json.encodeNumber = encodeNumber

local function isArrayLike(t)
  local mt = getmetatable(t)
  if mt == ARRAY then return true end
  if mt == OBJECT then return false end
  if next(t) == nil then return false end
  local n = #t
  for k in pairs(t) do
    if type(k) ~= "number" or k < 1 or k > n or k ~= math.floor(k) then return false end
  end
  return true
end

local encodeValue

local function encodeInto(out, v, indent, level)
  local t = type(v)
  if v == nil or v == null then out[#out + 1] = "null"
  elseif t == "boolean" then out[#out + 1] = v and "true" or "false"
  elseif t == "number" then out[#out + 1] = encodeNumber(v)
  elseif t == "string" then out[#out + 1] = encodeString(v)
  elseif t == "table" then
    local nl, pad, padIn, colon = "", "", "", ":"
    if indent then
      nl = "\n"
      pad = string.rep(indent, level)
      padIn = string.rep(indent, level + 1)
      colon = ": "
    end
    if isArrayLike(v) then
      if #v == 0 then out[#out + 1] = "[]" return end
      out[#out + 1] = "[" .. nl
      for i = 1, #v do
        out[#out + 1] = padIn
        encodeInto(out, v[i], indent, level + 1)
        out[#out + 1] = (i < #v and "," or "") .. nl
      end
      out[#out + 1] = pad .. "]"
    else
      local keys = json.keys(v)
      if #keys == 0 then out[#out + 1] = "{}" return end
      out[#out + 1] = "{" .. nl
      for i, k in ipairs(keys) do
        out[#out + 1] = padIn .. encodeString(k) .. colon
        encodeInto(out, v[k], indent, level + 1)
        out[#out + 1] = (i < #keys and "," or "") .. nl
      end
      out[#out + 1] = pad .. "}"
    end
  else
    error("JSON: cannot encode a " .. t, 0)
  end
end

-- Writes a value as JSON. indent (for example "  ") turns on pretty printing.
function encodeValue(v, indent)
  local out = {}
  encodeInto(out, v, indent, 0)
  return table.concat(out)
end
json.encode = encodeValue

-- Deep equality of decoded JSON values (numbers by value, objects by keys, arrays by order).
function json.equal(a, b)
  if a == b then return true end
  if type(a) ~= "table" or type(b) ~= "table" or a == null or b == null then return false end
  local aa, ba = isArrayLike(a), isArrayLike(b)
  if next(a) == nil and next(b) == nil then
    local ma, mb = getmetatable(a), getmetatable(b)
    return not ((ma == OBJECT and mb == ARRAY) or (ma == ARRAY and mb == OBJECT))
  end
  if aa ~= ba then return false end
  if aa then
    if #a ~= #b then return false end
    for i = 1, #a do if not json.equal(a[i], b[i]) then return false end end
    return true
  end
  for k, v in pairs(a) do if not json.equal(v, b[k]) then return false end end
  for k in pairs(b) do if a[k] == nil then return false end end
  return true
end

return json
