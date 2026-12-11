-- Strand for LÖVE: window and modules. `love . --test` runs the tests without a window.

local testing, mute = false, false
for _, a in ipairs(arg or {}) do
  if a == "--test" then testing = true end
  if a == "--mute" then mute = true end
end

function love.conf(t)
  t.identity = "strand-love"
  t.version = "11.5"
  t.console = false
  t.window.title = "Strand for LÖVE"
  t.window.width = 1280
  t.window.height = 720
  t.window.resizable = true
  t.window.minwidth = 320
  t.window.minheight = 180
  t.window.msaa = 4
  t.window.vsync = 1
  t.modules.physics = false
  t.modules.video = false
  if mute then t.modules.audio = false end
  if testing then
    t.window = false
    t.modules.audio = false
    t.modules.sound = false
    t.modules.graphics = false
    t.modules.window = false
    t.modules.joystick = false
  end
end
