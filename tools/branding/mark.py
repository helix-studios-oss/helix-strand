"""The Strand mark: the Inspector list drawn as an S.

Three rows (the list you read in the Inspector) are joined by one strand into an S, and each
row carries one node kind, in the order a run flows:
  top row    = Event (circle): where a run starts.
  middle row = Condition (diamond): the check in the middle.
  bottom row = Instruction (rounded square): what the run does.
All geometry is on a 64 x 64 grid.
"""

# The strand that joins the rows (square turns with rounded corners) and the three rows on top of it.
STRAND = "M45 13H22Q16 13 16 19V26Q16 32 22 32H42Q48 32 48 38V45Q48 51 42 51H19"
ROWS = "M45 13H24M24 32H40M40 51H19"
EVENT, CONDITION, INSTRUCTION = (45, 13), (32, 32), (19, 51)
NODE_R = 5.4

PALETTES = {
    # name: background gradient, rows and nodes, strand, node centre
    "brand": dict(bg=("#7C5CF5", "#4A2CA8"), front="#FFFFFF", back="#C9BBFF", hole="#5A3BC4"),
    "on-light": dict(bg=None, front="#5B3FB0", back="#A78BFA", hole="#FFFFFF"),
    "on-dark": dict(bg=None, front="#FFFFFF", back="#8B6CF6", hole="#120D22"),
    "mono": dict(bg=None, front="currentColor", back="currentColor", hole="none"),
}


def _nodes(f, hole, r=NODE_R):
    out = []
    # Event: circle.
    x, y = EVENT
    out.append(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{f}"/>')
    # Condition: diamond.
    x, y = CONDITION
    a = round(r * 1.16, 2)
    out.append(f'<path d="M{x} {y - a}L{x + a} {y}L{x} {y + a}L{x - a} {y}Z" fill="{f}"/>')
    # Instruction: rounded square.
    x, y = INSTRUCTION
    s = round(r * 0.98, 2)
    out.append(f'<rect x="{x - s}" y="{y - s}" width="{2 * s}" height="{2 * s}" rx="{s * 0.53:.2f}" fill="{f}"/>')
    if hole != "none":
        # Every node is hollow, so the three read as one family.
        x, y = EVENT
        out.append(f'<circle cx="{x}" cy="{y}" r="{r * 0.43:.2f}" fill="{hole}"/>')
        x, y = CONDITION
        b = round(r * 0.52, 2)
        out.append(f'<path d="M{x} {y - b}L{x + b} {y}L{x} {y + b}L{x - b} {y}Z" fill="{hole}"/>')
        x, y = INSTRUCTION
        h = round(r * 0.38, 2)
        out.append(f'<rect x="{x - h}" y="{y - h}" width="{2 * h}" height="{2 * h}" rx="{h * 0.45:.2f}" fill="{hole}"/>')
    return "".join(out)


def mark_group(p="brand", uid="s", inner_scale=0.95):
    """SVG for the mark on a 64 x 64 box. `uid` keeps gradient ids unique when several marks share a file."""
    pal = PALETTES[p]
    f, b = pal["front"], pal["back"]
    back_op = ' stroke-opacity=".45"' if p == "mono" else ""
    glyph = (
        f'<path d="{STRAND}" fill="none" stroke="{b}"{back_op} stroke-width="6.2" stroke-linecap="round"/>'
        f'<path d="{ROWS}" fill="none" stroke="{f}" stroke-width="6.6" stroke-linecap="round"/>'
        + _nodes(f, pal["hole"])
    )
    if not pal["bg"]:
        return glyph
    a, c = pal["bg"]
    return (
        f'<defs><linearGradient id="{uid}-bg" x1="8" y1="2" x2="56" y2="62" gradientUnits="userSpaceOnUse">'
        f'<stop offset="0" stop-color="{a}"/><stop offset="1" stop-color="{c}"/></linearGradient>'
        f'<radialGradient id="{uid}-glow" cx="20" cy="10" r="40" gradientUnits="userSpaceOnUse">'
        f'<stop offset="0" stop-color="#fff" stop-opacity=".22"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient></defs>'
        f'<rect width="64" height="64" rx="15" fill="url(#{uid}-bg)"/>'
        f'<rect width="64" height="64" rx="15" fill="url(#{uid}-glow)"/>'
        f'<g transform="translate(32 32) scale({inner_scale}) translate(-32 -32)">{glyph}</g>'
    )
