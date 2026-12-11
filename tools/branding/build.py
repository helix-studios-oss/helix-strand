#!/usr/bin/env python3
"""Build the Strand brand files: logos (SVG, text outlined) and social media templates.

Usage: python3 tools/branding/build.py            # writes SVGs into branding/
       node tools/branding/render.js <jobs.json>  # build.py writes branding/.render-jobs.json for PNG export
Needs: fonttools, uharfbuzz, and the Inter / Inter Display fonts (OFL) at INTER_DIR.
"""
import json
import os
import sys
from xml.sax.saxutils import escape

sys.path.insert(0, os.path.dirname(__file__))
from mark import mark_group  # noqa: E402
from textpath import text_path  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "branding")
INTER_DIR = os.environ.get("INTER_DIR", "/usr/share/fonts/opentype/inter")
DISPLAY_BOLD = os.path.join(INTER_DIR, "InterDisplay-Bold.otf")
SEMIBOLD = os.path.join(INTER_DIR, "Inter-SemiBold.otf")
MEDIUM = os.path.join(INTER_DIR, "Inter-Medium.otf")

INK = "#1B1530"        # text on light
VIOLET = "#5B3FB0"     # brand violet
LAVENDER = "#A78BFA"   # brand light violet
NIGHT = "#120D22"      # dark background
MIST = "#F7F5FF"       # light background
TAGLINE_LIGHT = "#7C6FA8"
TAGLINE_DARK = "#B9A8F5"

FONT_STACK = "Inter, 'Inter Display', 'Segoe UI', Helvetica, Arial, sans-serif"
jobs = []


def svg_doc(w, h, body, title, display=None):
    dw, dh = display or (w, h)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w:g} {h:g}" width="{dw:g}" height="{dh:g}">'
            f'<title>{escape(title)}</title>{body}</svg>\n')


def write(name, content):
    path = os.path.join(OUT, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return path


def png(svg_path, png_name, w, h, background=None):
    job = {"svg": svg_path, "png": os.path.join(OUT, png_name), "width": int(w), "height": int(h)}
    if background:
        job["background"] = background
    jobs.append(job)


def wordmark(x, baseline, size, color):
    d, w = text_path(DISPLAY_BOLD, "Strand", size, x, baseline, tracking=-0.025)
    return f'<path d="{d}" fill="{color}"/>', w


def byline(x, baseline, size, color, caps=True, anchor="start"):
    text = "BY HELIX STUDIOS" if caps else "by Helix Studios"
    track = 0.14 if caps else 0.0
    font = SEMIBOLD if caps else MEDIUM
    _, w = text_path(font, text, size, 0, 0, tracking=track)
    if anchor == "end":
        x -= w
    elif anchor == "middle":
        x -= w / 2
    d, w = text_path(font, text, size, x, baseline, tracking=track)
    return f'<path d="{d}" fill="{color}"/>', w


def logo_horizontal(theme):
    """Mark + 'Strand' + 'BY HELIX STUDIOS', 64 units tall."""
    dark = theme == "dark"
    m = mark_group("brand", uid=f"logo-{theme}")
    wm, ww = wordmark(80, 38, 40, "#FFFFFF" if dark else INK)
    by, bw = byline(81.5, 56, 9.6, TAGLINE_DARK if dark else TAGLINE_LIGHT)
    w = 80 + max(ww, bw) + 2
    return w, f'<g>{m}</g>{wm}{by}'


def logo_stacked(theme):
    dark = theme == "dark"
    _, ww = wordmark(0, 0, 40, "#000")
    _, bw = byline(0, 0, 9.6, "#000")
    w = max(ww, bw, 96) + 24
    cx = w / 2
    m = f'<g transform="translate({cx - 48:.2f} 0) scale(1.5)">{mark_group("brand", uid=f"stk-{theme}")}</g>'
    wm, _ = wordmark(cx - ww / 2, 136, 40, "#FFFFFF" if dark else INK)
    by, _ = byline(cx, 156, 9.6, TAGLINE_DARK if dark else TAGLINE_LIGHT, anchor="middle")
    return w, 164, m + wm + by


def build_logos():
    # Mark (app icon) and glyph-only versions.
    p = write("strand-mark.svg", svg_doc(64, 64, mark_group("brand", "mark"), "Strand", (256, 256)))
    for s in (32, 128, 512, 1024):
        png(p, f"png/strand-mark-{s}.png", s, s)
    p = write("strand-glyph.svg", svg_doc(64, 64, mark_group("on-light", "glyph"), "Strand", (256, 256)))
    png(p, "png/strand-glyph-512.png", 512, 512)
    p = write("strand-glyph-dark.svg", svg_doc(64, 64, mark_group("on-dark", "glyphd"), "Strand", (256, 256)))
    png(p, "png/strand-glyph-dark-512.png", 512, 512)
    write("strand-glyph-mono.svg", svg_doc(64, 64, mark_group("mono", "mono"), "Strand", (256, 256)))
    # Full-bleed square for avatars (GitHub organization, profiles): the site rounds or circles it itself.
    avatar = mark_group("brand", "avatar").replace(' rx="15"', "").replace("scale(0.95)", "scale(0.78)")
    p = write("strand-avatar.svg", svg_doc(64, 64, avatar, "Strand", (256, 256)))
    png(p, "png/strand-avatar-500.png", 500, 500)

    for theme in ("light", "dark"):
        w, body = logo_horizontal(theme)
        name = "strand-logo.svg" if theme == "light" else "strand-logo-dark.svg"
        p = write(name, svg_doc(w, 64, body, "Strand by Helix Studios", (w * 4, 256)))
        png(p, f"png/{name[:-4]}-1200.png", 1200, round(1200 * 64 / w))
        w, h, body = logo_stacked(theme)
        name = "strand-logo-stacked.svg" if theme == "light" else "strand-logo-stacked-dark.svg"
        p = write(name, svg_doc(w, h, body, "Strand by Helix Studios", (w * 3, h * 3)))
        png(p, f"png/{name[:-4]}-600.png", 600, round(600 * h / w))


# ---------------------------------------------------------------- social templates

CHIPS = [("event", "Event"), ("condition", "Conditions"), ("instruction", "Instructions")]


def chip_icon(kind, cx, cy, r, color):
    if kind == "event":
        return f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r:.1f}" fill="{color}"/>'
    if kind == "condition":
        return f'<path d="M{cx:.1f} {cy - r * 1.15:.1f}L{cx + r * 1.15:.1f} {cy:.1f}L{cx:.1f} {cy + r * 1.15:.1f}L{cx - r * 1.15:.1f} {cy:.1f}Z" fill="{color}"/>'
    s = r * 1.8
    return f'<rect x="{cx - s / 2:.1f}" y="{cy - s / 2:.1f}" width="{s:.1f}" height="{s:.1f}" rx="{s * 0.25:.1f}" fill="{color}"/>'


def chips(x, y, size, anchor="start"):
    """A row of node pills: Event > Conditions > Instructions. y is the pill's vertical centre."""
    h = size * 2.2
    pad = size * 0.9
    gap = size * 1.6
    items = []
    widths = []
    for _, label in CHIPS:
        _, tw = text_path(SEMIBOLD, label, size, 0, 0)
        widths.append(pad + size * 1.2 + size * 0.6 + tw + pad)
    total = sum(widths) + gap * (len(CHIPS) - 1)
    if anchor == "middle":
        x -= total / 2
    cx = x
    for i, ((kind, label), w) in enumerate(zip(CHIPS, widths)):
        items.append(f'<rect x="{cx:.1f}" y="{y - h / 2:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{h / 2:.1f}" '
                     f'fill="#FFFFFF" fill-opacity=".06" stroke="{LAVENDER}" stroke-opacity=".45" stroke-width="{size * 0.08:.2f}"/>')
        items.append(chip_icon(kind, cx + pad + size * 0.6, y, size * 0.45, LAVENDER))
        d, _ = text_path(SEMIBOLD, label, size, cx + pad + size * 1.8, y + size * 0.36)
        items.append(f'<path d="{d}" fill="#FFFFFF"/>')
        if i < len(CHIPS) - 1:
            ax = cx + w + gap / 2
            a = size * 0.3
            items.append(f'<path d="M{ax - a / 2:.1f} {y - a:.1f}L{ax + a / 2:.1f} {y:.1f}L{ax - a / 2:.1f} {y + a:.1f}" fill="none" '
                         f'stroke="{LAVENDER}" stroke-opacity=".7" stroke-width="{size * 0.12:.2f}" stroke-linecap="round" stroke-linejoin="round"/>')
        cx += w + gap
    return "".join(items), total


def background(w, h, uid):
    """Night background with violet glow, a faint node grid, and the big glyph as a watermark."""
    s = min(w, h)
    step = s / 13.5
    return (
        f'<defs>'
        f'<radialGradient id="{uid}-glow" cx="{w * 0.82:.0f}" cy="{h * 0.12:.0f}" r="{max(w, h) * 0.75:.0f}" gradientUnits="userSpaceOnUse">'
        f'<stop offset="0" stop-color="#6D4BE0" stop-opacity=".55"/><stop offset=".55" stop-color="#3A2391" stop-opacity=".18"/>'
        f'<stop offset="1" stop-color="{NIGHT}" stop-opacity="0"/></radialGradient>'
        f'<pattern id="{uid}-dots" width="{step:.2f}" height="{step:.2f}" patternUnits="userSpaceOnUse">'
        f'<circle cx="{step / 2:.2f}" cy="{step / 2:.2f}" r="{s / 900:.2f}" fill="#FFFFFF" fill-opacity=".09"/></pattern>'
        f'</defs>'
        f'<rect width="{w}" height="{h}" fill="{NIGHT}"/>'
        f'<rect width="{w}" height="{h}" fill="url(#{uid}-glow)"/>'
        f'<rect width="{w}" height="{h}" fill="url(#{uid}-dots)"/>'
    )


def watermark(x, y, size, uid):
    k = size / 64
    return (f'<g transform="translate({x:.1f} {y:.1f}) scale({k:.3f})" opacity=".08">'
            f'{mark_group("on-dark", uid=f"{uid}-wm", )}</g>')


def lockup(x, y, height, uid, anchor="start"):
    """Mark + 'Strand' wordmark, `height` tall, white text for dark backgrounds."""
    k = height / 64
    _, ww = wordmark(0, 0, 40, "#fff")
    total = (80 + ww) * k
    if anchor == "middle":
        x -= total / 2
    wm, _ = wordmark(80, 44, 44, "#FFFFFF")
    return (f'<g transform="translate({x:.1f} {y:.1f}) scale({k:.4f})">'
            f'{mark_group("brand", uid=f"{uid}-lk")}{wm}</g>'), total


def headline(lines, x, y, size, anchor="start", color="#FFFFFF", accent_last=True):
    """Editable text (kept as <text> so the template can be changed in Figma, Inkscape or a browser)."""
    out = [f'<text id="headline" x="{x:.0f}" y="{y:.0f}" font-family="{FONT_STACK}" font-weight="700" font-size="{size:.0f}" '
           f'letter-spacing="{-size * 0.02:.1f}" fill="{color}" text-anchor="{anchor}">']
    for i, line in enumerate(lines):
        fill = f' fill="{LAVENDER}"' if accent_last and i == len(lines) - 1 else ""
        dy = 0 if i == 0 else size * 1.08
        out.append(f'<tspan x="{x:.0f}" dy="{dy:.1f}"{fill}>{escape(line)}</tspan>')
    out.append('</text>')
    return "".join(out)


def subline(text, x, y, size, anchor="start"):
    return (f'<text id="subline" x="{x:.0f}" y="{y:.0f}" font-family="{FONT_STACK}" font-weight="500" font-size="{size:.0f}" '
            f'fill="#D9D0FF" fill-opacity=".85" text-anchor="{anchor}">{escape(text)}</text>')


def footer(x0, x1, y, size, anchor_split=True):
    """'by Helix Studios' on the left (outlined, fixed), the repo link on the right (editable)."""
    rule = f'<rect x="{x0:.0f}" y="{y - size * 2.1:.0f}" width="{x1 - x0:.0f}" height="{max(1, size / 14):.1f}" fill="#FFFFFF" fill-opacity=".12"/>'
    by, _ = byline(x0, y, size * 0.9, TAGLINE_DARK)
    link = (f'<text id="link" x="{x1:.0f}" y="{y:.0f}" font-family="{FONT_STACK}" font-weight="500" font-size="{size:.0f}" '
            f'fill="#FFFFFF" fill-opacity=".7" text-anchor="end">github.com/helix-studios-oss/helix-strand</text>')
    return rule + by + link


TAGLINE = "Open-source visual scripting for Unity, Godot, Unreal and more."


def post_square(w, h, uid):
    """Instagram / LinkedIn / Facebook square and portrait posts."""
    pad = w * 0.074
    body = background(w, h, uid)
    body += watermark(w * 0.426, h - w * 0.63, w * 0.7, uid)
    body += lockup(pad, pad, w * 0.074, uid)[0]
    top = h * 0.42 if h > w else h * 0.36
    body += headline(["Logic you can read", "in the Inspector."], pad, top, w * 0.083)
    sub = top + w * 0.083 * 1.08 + w * 0.08
    body += subline("Open-source visual scripting", pad, sub, w * 0.034)
    body += subline("for Unity, Godot, Unreal and more.", pad, sub + w * 0.048, w * 0.034)
    body += chips(pad, sub + w * 0.15, w * 0.027)[0]
    body += footer(pad, w - pad, h - pad, w * 0.026)
    return body


def post_story(w, h, uid):
    """Instagram / Facebook story, 9:16. Keeps 250 px clear at the top and bottom for the app UI."""
    pad = w * 0.083
    body = background(w, h, uid)
    body += watermark(w * 0.262, h - w * 0.81 - 120, w * 0.9, uid)
    body += lockup(w / 2, 290, w * 0.09, uid, anchor="middle")[0]
    body += headline(["Logic you", "can read in", "the Inspector."], w / 2, h * 0.40, w * 0.105, anchor="middle")
    body += subline("Open-source visual scripting", w / 2, h * 0.40 + w * 0.105 * 2.16 + w * 0.1, w * 0.04, anchor="middle")
    body += subline("for Unity, Godot, Unreal and more.", w / 2, h * 0.40 + w * 0.105 * 2.16 + w * 0.16, w * 0.04, anchor="middle")
    body += chips(w / 2, h * 0.71, w * 0.029, anchor="middle")[0]
    by, _ = byline(w / 2, h - 360, w * 0.034, TAGLINE_DARK, anchor="middle")
    body += by
    body += (f'<text id="link" x="{w / 2:.0f}" y="{h - 300:.0f}" font-family="{FONT_STACK}" font-weight="500" font-size="{w * 0.03:.0f}" '
             f'fill="#FFFFFF" fill-opacity=".7" text-anchor="middle">github.com/helix-studios-oss/helix-strand</text>')
    return body


def post_landscape(w, h, uid):
    """Link / feed images, about 1.91:1 (LinkedIn 1200x627, Facebook 1200x630)."""
    pad = h * 0.1
    body = background(w, h, uid)
    body += watermark(w - h * 0.9, -h * 0.05, h * 1.1, uid)
    body += lockup(pad, pad, h * 0.085, uid)[0]
    body += headline(["Logic you can read", "in the Inspector."], pad, h * 0.42, h * 0.1)
    body += subline(TAGLINE, pad, h * 0.42 + h * 0.108 + h * 0.09, h * 0.038)
    body += chips(pad, h * 0.74, h * 0.032)[0]
    body += footer(pad, w - pad, h - pad * 0.75, h * 0.032)
    return body


def cover(w, h, uid, safe_w):
    """Page or profile cover. Content stays in a centred box `safe_w` wide (phones crop the sides)."""
    body = background(w, h, uid)
    body += watermark(w - h * 0.93, -h * 0.05, h * 1.1, uid)
    body += watermark(-h * 0.17, -h * 0.05, h * 1.1, uid + "b")
    lk, _ = lockup(w / 2, h * 0.2, h * 0.2, uid, anchor="middle")
    body += lk
    body += subline(TAGLINE, w / 2, h * 0.58, h * 0.06, anchor="middle")
    body += chips(w / 2, h * 0.73, h * 0.042, anchor="middle")[0]
    by, _ = byline(w / 2, h * 0.9, h * 0.045, TAGLINE_DARK, anchor="middle")
    body += by
    return body


def banner(w, h, uid):
    """LinkedIn profile banner 1584x396: the profile photo covers the lower left, so content sits right."""
    body = background(w, h, uid)
    body += watermark(w - h * 0.95, -h * 0.05, h * 1.1, uid)
    x = w * 0.36
    body += lockup(x, h * 0.2, h * 0.2, uid)[0]
    body += subline(TAGLINE, x, h * 0.58, h * 0.058)
    body += chips(x, h * 0.75, h * 0.04)[0]
    by, _ = byline(x, h * 0.93, h * 0.042, TAGLINE_DARK)
    body += by
    return body


SOCIAL = [
    # file name, width, height, builder, where it is used
    ("instagram-post", 1080, 1080, post_square, "Instagram feed post, square 1:1 (also LinkedIn and Facebook square posts)"),
    ("instagram-portrait", 1080, 1350, post_square, "Instagram and Facebook feed post, portrait 4:5"),
    ("instagram-story", 1080, 1920, post_story, "Instagram and Facebook story or reel cover, 9:16"),
    ("linkedin-post", 1200, 627, post_landscape, "LinkedIn feed and link image, 1.91:1"),
    ("linkedin-banner", 1584, 396, banner, "LinkedIn personal profile banner"),
    ("facebook-post", 1200, 630, post_landscape, "Facebook feed and link image, 1.91:1"),
    ("facebook-cover", 1702, 630, None, "Facebook page cover (851x315 at 2x; phones crop the sides)"),
    ("github-social", 1280, 640, None, "GitHub repository social preview (Settings > General > Social preview)"),
]


def build_social():
    for name, w, h, fn, _ in SOCIAL:
        uid = name.replace("-", "")
        body = cover(w, h, uid, safe_w=w * 0.75) if fn is None else fn(w, h, uid)
        p = write(f"social/{name}.svg", svg_doc(w, h, body, f"Strand by Helix Studios - {name}"))
        png(p, f"social/{name}.png", w, h)
    lines = ["# Social media templates", "",
             "Each template is an SVG you can open in Figma, Inkscape or a browser. The headline, subline and link are",
             "plain `<text>` elements (ids `headline`, `subline`, `link`) set in Inter, so change them there; the logo and",
             "the \"by Helix Studios\" line are outlined and should stay as they are. The PNG next to each SVG is the",
             "ready-to-post export (`python3 tools/branding/build.py && node tools/branding/render.js branding/.render-jobs.json`).",
             "", "| File | Size (px) | Use |", "| --- | --- | --- |"]
    for name, w, h, _, use in SOCIAL:
        lines.append(f"| `{name}.svg` | {w} x {h} | {use} |")
    lines += ["", "Install Inter (https://rsms.me/inter, SIL Open Font License) before editing, or the text falls back to a system font."]
    write("social/README.md", "\n".join(lines) + "\n")


if __name__ == "__main__":
    build_logos()
    build_social()
    write(".render-jobs.json", json.dumps(jobs, indent=1))
    print(f"wrote {len(jobs)} render jobs")
