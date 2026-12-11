-- The keyboard, mouse and first gamepad for a world in LÖVE. Key names are those of bindings
-- (space, a, f5, leftShift, upArrow…, case ignored); keys are read by scancode, so they keep their
-- place on any keyboard layout, like Unity's Input System.

local M = {}

local KEYS = {
  space = "space", enter = "return", numpadenter = "kpenter", escape = "escape", tab = "tab",
  backspace = "backspace", delete = "delete", insert = "insert", home = "home", ["end"] = "end",
  pageup = "pageup", pagedown = "pagedown",
  leftshift = "lshift", rightshift = "rshift", leftctrl = "lctrl", rightctrl = "rctrl",
  leftalt = "lalt", rightalt = "ralt",
  uparrow = "up", downarrow = "down", leftarrow = "left", rightarrow = "right",
  minus = "-", equals = "=", comma = ",", period = ".", slash = "/", semicolon = ";", quote = "'",
  backquote = "`", leftbracket = "[", rightbracket = "]", backslash = "\\",
}

-- The LÖVE scancode of a binding key name, or nil.
function M.scancode(name)
  name = name:lower()
  local code = KEYS[name]
  if code then return code end
  if name:match("^[a-z]$") or name:match("^[0-9]$") then return name end
  local f = tonumber(name:match("^f(%d%d?)$"))
  if f and f >= 1 and f <= 12 then return "f" .. f end
  return nil
end

local MOUSE = { leftbutton = 1, rightbutton = 2, middlebutton = 3, backbutton = 4, forwardbutton = 5 }

local PAD = {
  buttonsouth = "a", buttoneast = "b", buttonwest = "x", buttonnorth = "y",
  leftshoulder = "leftshoulder", rightshoulder = "rightshoulder",
  leftstickpress = "leftstick", rightstickpress = "rightstick", start = "start", select = "back",
  ["dpad/up"] = "dpup", ["dpad/down"] = "dpdown", ["dpad/left"] = "dpleft", ["dpad/right"] = "dpright",
}

-- LÖVE sticks point down for positive y; Strand directions point up.
local AXES = {
  leftx = { "leftx", 1 }, lefty = { "lefty", -1 }, rightx = { "rightx", 1 }, righty = { "righty", -1 },
  lefttrigger = { "triggerleft", 1 }, righttrigger = { "triggerright", 1 },
}

-- A new input device. toScene(x, y) turns window pixels into scene pixels (set by the player).
function M.new()
  local input = { heldByCode = {}, focused = true, px = 0, py = 0 }

  -- Keys held by code (replays, tests, the player's --press), by binding key name.
  function input.holdByCode(name) input.heldByCode[name:lower()] = true end
  function input.clearHeldByCode() input.heldByCode = {} end

  local function pad()
    if not love.joystick then return nil end
    for _, j in ipairs(love.joystick.getJoysticks()) do
      if j:isConnected() and j:isGamepad() then return j end
    end
    return nil
  end

  -- Reads the mouse position once a frame.
  function input.update(toScene)
    input.focused = not love.window or love.window.hasFocus()
    if love.mouse then
      local mx, my = love.mouse.getPosition()
      input.px, input.py = toScene(mx, my)
    end
  end

  function input.isKeyDown(key)
    local name = key:lower()
    if input.heldByCode[name] then return true end
    if not input.focused or not love.keyboard then return false end
    if name == "shift" then return love.keyboard.isScancodeDown("lshift", "rshift") end
    if name == "ctrl" then return love.keyboard.isScancodeDown("lctrl", "rctrl") end
    if name == "alt" then return love.keyboard.isScancodeDown("lalt", "ralt") end
    local code = M.scancode(name)
    return code ~= nil and love.keyboard.isScancodeDown(code)
  end

  function input.isMouseDown(button)
    local name = button:lower()
    if input.heldByCode["mouse:" .. name] then return true end
    if not input.focused or not love.mouse then return false end
    local b = MOUSE[name]
    return b ~= nil and love.mouse.isDown(b)
  end

  function input.isGamepadDown(control)
    local j = pad()
    local b = PAD[control:lower()]
    return j ~= nil and b ~= nil and j:isGamepadDown(b)
  end

  function input.gamepadAxis(axis)
    local j = pad()
    local a = AXES[axis:lower()]
    if j == nil or a == nil then return 0 end
    return j:getGamepadAxis(a[1]) * a[2]
  end

  function input.pointer() return input.px, input.py end

  return input
end

return M
