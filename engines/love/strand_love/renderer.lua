-- Draws a world with love.graphics: rectangles, ellipses, sprites and text of every active, visible
-- object (by layer, then scene order), then the messages of Show message. The scene keeps its aspect
-- ratio inside the window; black bars fill the rest.

local Files = require("strand_love.files")

local M = {}
M.__index = M

-- The view of a scene inside a target rectangle: uniform scale, centered.
function M.view(tx, ty, tw, th, sw, sh)
  local scale = math.min(tw / math.max(1, sw), th / math.max(1, sh))
  return scale, tx + (tw - sw * scale) / 2, ty + (th - sh * scale) / 2
end

-- A point of the window (such as the mouse) in scene pixels.
function M.toScene(x, y, tw, th, sw, sh)
  local scale, ox, oy = M.view(0, 0, tw, th, sw, sh)
  if scale <= 0 then return 0, 0 end
  return (x - ox) / scale, (y - oy) / scale
end

-- options: { logger = fn(level, text) }
function M.new(options)
  options = options or {}
  return setmetatable({ logger = options.logger, sprites = {}, fonts = {}, scale = 1 }, M)
end

-- The default font at a size in window pixels (cached), and that size.
function M:font(pixels)
  local size = math.max(1, math.floor(pixels + 0.5))
  local font = self.fonts[size]
  if not font then
    font = love.graphics.newFont(size)
    self.fonts[size] = font
  end
  return font, size
end

function M:sprite(path)
  local cached = self.sprites[path]
  if cached ~= nil then return cached or nil end
  local ok, image = pcall(function() return love.graphics.newImage(love.image.newImageData(Files.fileData(path))) end)
  if not ok then
    if self.logger then self.logger("error", "Sprite " .. path .. ": " .. tostring(image)) end
    image = false
  end
  self.sprites[path] = image
  return image or nil
end

local function setColor(c, alpha)
  love.graphics.setColor(c.r, c.g, c.b, math.max(0, math.min(1, (c.a or 1) * alpha)))
end

-- Splits text into lines: at line breaks, and between words to fit a width (0: no wrapping).
local function wrap(font, text, width)
  text = text:gsub("\r", "")
  if width <= 0 then
    local lines = {}
    for line in (text .. "\n"):gmatch("(.-)\n") do lines[#lines + 1] = line end
    return lines
  end
  local _, lines = font:getWrap(text, width)
  if #lines == 0 then lines = { "" } end
  return lines
end

-- Draws text centered on a point of the scene, wrapped to a width (0: no wrapping), turned by a
-- rotation in radians. The font is made at the size the text has on screen, so it stays sharp.
function M:text(text, cx, cy, rotation, textSize, width, color, alpha)
  local font, size = self:font(textSize * self.scale)
  local k = textSize / size -- scene pixels per font pixel
  local lines = wrap(font, text, width > 0 and width / k or 0)
  local lineHeight = font:getHeight() * font:getLineHeight()
  love.graphics.push()
  love.graphics.translate(cx, cy)
  love.graphics.rotate(rotation)
  love.graphics.scale(k, k)
  love.graphics.setFont(font)
  setColor(color, alpha)
  local top = -#lines * lineHeight / 2
  for i, line in ipairs(lines) do
    local w = font:getWidth(line)
    love.graphics.print(line, math.floor(-w / 2 + 0.5), math.floor(top + (i - 1) * lineHeight + 0.5))
  end
  love.graphics.pop()
end

function M:object(world, obj)
  local alpha = obj:worldAlpha()
  if alpha <= 0.001 then return end
  local cx, cy = obj:worldPosition()
  local w, h = obj:worldSize()
  local rotation = math.rad(obj:worldRotation())
  local c = obj.color
  love.graphics.push()
  love.graphics.translate(cx, cy)
  love.graphics.rotate(rotation)
  love.graphics.setColor(c.r, c.g, c.b, alpha)
  local shape = obj.shape
  if shape == "none" then -- text only
  elseif shape == "ellipse" then
    love.graphics.ellipse("fill", 0, 0, w / 2, h / 2, math.max(24, math.floor(math.max(w, h) * self.scale / 2)))
  elseif shape == "sprite" and obj.sprite then
    local image = self:sprite(world:assetPath(obj.sprite))
    if image then
      local iw, ih = image:getDimensions()
      local sx, sy
      if w > 0 and h > 0 then sx, sy = w / iw, h / ih
      else
        local wx, wy = obj:worldScale()
        sx, sy = math.abs(wx), math.abs(wy)
      end
      love.graphics.draw(image, 0, 0, 0, sx, sy, iw / 2, ih / 2)
    else
      love.graphics.rectangle("fill", -w / 2, -h / 2, w, h)
    end
  else -- rect, or a sprite without a file
    love.graphics.rectangle("fill", -w / 2, -h / 2, w, h)
  end
  love.graphics.pop()
  if obj.text and #obj.text > 0 then
    local _, wy = obj:worldScale()
    self:text(obj.text, cx, cy, rotation, obj.textSize * math.abs(wy), w, obj.textColor, alpha)
  end
end

local BOX = { r = 0.08, g = 0.09, b = 0.13, a = 1 }
local BAR = { r = 0.65, g = 0.55, b = 0.98, a = 1 }
local WHITE = { r = 1, g = 1, b = 1, a = 1 }

function M:messages(world, sw, sh)
  local textSize, pad, gap = 20, 12, 8
  local maxWidth = sw * 0.8
  local bottom = sh - 24
  local font, size = self:font(textSize * self.scale)
  local k = textSize / size
  local lineHeight = font:getHeight() * font:getLineHeight() * k
  for i = #world.messages, 1, -1 do
    local m = world.messages[i]
    local fade = math.min(1, m.left / 0.3)
    local lines = wrap(font, m.text, maxWidth / k)
    local w = 0
    for _, line in ipairs(lines) do w = math.max(w, font:getWidth(line) * k) end
    local h = #lines * lineHeight
    local bx, by, bw, bh = sw / 2 - w / 2 - pad, bottom - h - pad * 2, w + pad * 2, h + pad * 2
    setColor(BOX, 0.82 * fade)
    love.graphics.rectangle("fill", bx, by, bw, bh)
    setColor(BAR, fade)
    love.graphics.rectangle("fill", bx, by, 4, bh)
    self:text(m.text, sw / 2, bottom - pad - h / 2, 0, textSize, maxWidth, WHITE, fade)
    bottom = by - gap
  end
end

-- Draws the world into the target rectangle of the current canvas or window.
function M:draw(world, tx, ty, tw, th)
  local scene = world.scene
  local sw, sh = 960, 540
  if scene then sw, sh = scene.size.x, scene.size.y end
  local scale, ox, oy = M.view(tx, ty, tw, th, sw, sh)
  self.scale = scale
  love.graphics.push("all")
  love.graphics.setColor(0, 0, 0, 1)
  love.graphics.rectangle("fill", tx, ty, tw, th)
  love.graphics.setScissor(math.floor(ox), math.floor(oy), math.ceil(sw * scale), math.ceil(sh * scale))
  love.graphics.translate(ox, oy)
  love.graphics.scale(scale, scale)
  local bg = scene and scene.background or { r = 0, g = 0, b = 0, a = 1 }
  love.graphics.setColor(bg.r, bg.g, bg.b, 1)
  love.graphics.rectangle("fill", 0, 0, sw, sh)
  for _, obj in ipairs(world:drawList()) do self:object(world, obj) end
  self:messages(world, sw, sh)
  love.graphics.pop()
end

return M
