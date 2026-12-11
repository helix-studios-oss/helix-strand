-- Strand Stage for Lua: easing curves of the Tween module (the same names and formulas as the
-- Unity, Godot and C# Stage versions).

local M = {}

M.DEFAULT = "out-cubic"

local BACK_C1 = 1.70158
local BACK_C2 = BACK_C1 * 1.525
local BACK_C3 = BACK_C1 + 1
local ELASTIC_C4 = 2 * math.pi / 3
local ELASTIC_C5 = 2 * math.pi / 4.5

local pow, sin, cos, pi = math.pow or function(a, b) return a ^ b end, math.sin, math.cos, math.pi

local function outBounce(x)
  local n, d = 7.5625, 2.75
  if x < 1 / d then return n * x * x end
  if x < 2 / d then x = x - 1.5 / d return n * x * x + 0.75 end
  if x < 2.5 / d then x = x - 2.25 / d return n * x * x + 0.9375 end
  x = x - 2.625 / d
  return n * x * x + 0.984375
end

local curves = {
  ["linear"] = function(x) return x end,
  ["in-sine"] = function(x) return 1 - cos(x * pi / 2) end,
  ["out-sine"] = function(x) return sin(x * pi / 2) end,
  ["in-out-sine"] = function(x) return -(cos(pi * x) - 1) / 2 end,
  ["in-quad"] = function(x) return x * x end,
  ["out-quad"] = function(x) return 1 - (1 - x) * (1 - x) end,
  ["in-out-quad"] = function(x) if x < 0.5 then return 2 * x * x end return 1 - pow(-2 * x + 2, 2) / 2 end,
  ["in-cubic"] = function(x) return x * x * x end,
  ["out-cubic"] = function(x) return 1 - pow(1 - x, 3) end,
  ["in-out-cubic"] = function(x) if x < 0.5 then return 4 * x * x * x end return 1 - pow(-2 * x + 2, 3) / 2 end,
  ["in-quart"] = function(x) return x * x * x * x end,
  ["out-quart"] = function(x) return 1 - pow(1 - x, 4) end,
  ["in-out-quart"] = function(x) if x < 0.5 then return 8 * x * x * x * x end return 1 - pow(-2 * x + 2, 4) / 2 end,
  ["in-expo"] = function(x) return pow(2, 10 * x - 10) end,
  ["out-expo"] = function(x) return 1 - pow(2, -10 * x) end,
  ["in-out-expo"] = function(x)
    if x < 0.5 then return pow(2, 20 * x - 10) / 2 end
    return (2 - pow(2, -20 * x + 10)) / 2
  end,
  ["in-back"] = function(x) return BACK_C3 * x * x * x - BACK_C1 * x * x end,
  ["out-back"] = function(x) return 1 + BACK_C3 * pow(x - 1, 3) + BACK_C1 * pow(x - 1, 2) end,
  ["in-out-back"] = function(x)
    if x < 0.5 then return pow(2 * x, 2) * ((BACK_C2 + 1) * 2 * x - BACK_C2) / 2 end
    return (pow(2 * x - 2, 2) * ((BACK_C2 + 1) * (x * 2 - 2) + BACK_C2) + 2) / 2
  end,
  ["in-elastic"] = function(x) return -pow(2, 10 * x - 10) * sin((x * 10 - 10.75) * ELASTIC_C4) end,
  ["out-elastic"] = function(x) return pow(2, -10 * x) * sin((x * 10 - 0.75) * ELASTIC_C4) + 1 end,
  ["in-out-elastic"] = function(x)
    if x < 0.5 then return -(pow(2, 20 * x - 10) * sin((20 * x - 11.125) * ELASTIC_C5)) / 2 end
    return pow(2, -20 * x + 10) * sin((20 * x - 11.125) * ELASTIC_C5) / 2 + 1
  end,
  ["in-bounce"] = function(x) return 1 - outBounce(1 - x) end,
  ["out-bounce"] = outBounce,
  ["in-out-bounce"] = function(x)
    if x < 0.5 then return (1 - outBounce(1 - 2 * x)) / 2 end
    return (1 + outBounce(2 * x - 1)) / 2
  end,
}

-- The eased value of x in 0..1 (0 and 1 at the ends, whatever the curve).
function M.evaluate(name, x)
  if x <= 0 then return 0 end
  if x >= 1 then return 1 end
  local f = curves[name] or curves[M.DEFAULT]
  return f(x)
end

return M
