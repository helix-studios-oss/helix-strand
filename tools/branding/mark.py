"""The Strand mark: an S drawn as one strand of a helix, carrying the three node kinds.

Top end   = Event (circle): where a run starts.
Center    = Condition (diamond): the check in the middle.
Bottom end= Instruction (rounded square): what the run does.
The paler back strand is the other half of the helix; the front strand weaves over it.
All geometry is on a 64 x 64 grid.
"""

FRONT = "M44.5 17.5C41 11.2 19.5 10.8 19.5 23C19.5 33 44.5 31 44.5 41C44.5 53.2 23 52.8 19.5 46.5"
BACK = "M44.5 24.5C44.5 33 19.5 31 19.5 39.5"

PALETTES = {
    # name: background gradient, front strand, back strand, back opacity, node fill (diamond centre)
    "brand": dict(bg=("#7C5CF5", "#4A2CA8"), front="#FFFFFF", back="#C4B5FD", back_op=0.62, hole="#5A3BC4"),
    "on-light": dict(bg=None, front="#5B3FB0", back="#A78BFA", back_op=0.75, hole="#FFFFFF"),
    "on-dark": dict(bg=None, front="#FFFFFF", back="#A78BFA", back_op=0.75, hole="#16121F"),
    "mono": dict(bg=None, front="currentColor", back="currentColor", back_op=0.4, hole="none"),
}


def mark_group(p="brand", uid="s", front_w=6.2, back_w=4.6, inner_scale=0.86):
    pal = PALETTES[p]
    out = []
    defs = []
    # Weave: the back strand gets a gap where the front strand crosses it (masked out).
    defs.append(
        f'<mask id="{uid}-weave" maskUnits="userSpaceOnUse" x="0" y="0" width="64" height="64">'
        f'<rect width="64" height="64" fill="#fff"/>'
        f'<path d="{FRONT}" fill="none" stroke="#000" stroke-width="{front_w + 3.6}" stroke-linecap="round"/>'
        f'</mask>'
    )
    if pal["bg"]:
        a, b = pal["bg"]
        defs.append(
            f'<linearGradient id="{uid}-bg" x1="8" y1="2" x2="56" y2="62" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient>'
            f'<radialGradient id="{uid}-glow" cx="20" cy="10" r="40" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="#fff" stop-opacity=".22"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>'
        )
        out.append(f'<rect width="64" height="64" rx="15" fill="url(#{uid}-bg)"/>')
        out.append(f'<rect width="64" height="64" rx="15" fill="url(#{uid}-glow)"/>')
    out.append(
        f'<g mask="url(#{uid}-weave)">'
        f'<path d="{BACK}" fill="none" stroke="{pal["back"]}" stroke-opacity="{pal["back_op"]}" stroke-width="{back_w}" stroke-linecap="round"/>'
        f'</g>'
    )
    f = pal["front"]
    out.append(f'<path d="{FRONT}" fill="none" stroke="{f}" stroke-width="{front_w}" stroke-linecap="round"/>')
    # Event: circle at the start.
    out.append(f'<circle cx="44.5" cy="17.5" r="5" fill="{f}"/>')
    # Condition: diamond in the middle, hollow.
    hole = pal["hole"]
    out.append(f'<path d="M32 26.2L37.8 32L32 37.8L26.2 32Z" fill="{f}"/>')
    if hole != "none":
        out.append(f'<path d="M32 29.4L34.6 32L32 34.6L29.4 32Z" fill="{hole}"/>')
    # Instruction: rounded square at the end.
    out.append(f'<rect x="14.6" y="41.6" width="9.8" height="9.8" rx="2.6" fill="{f}"/>')
    if hole != "none":
        out.append(f'<rect x="17.6" y="44.6" width="3.8" height="3.8" rx=".9" fill="{hole}"/>')
    body = "".join(out[2:]) if pal["bg"] else "".join(out)
    if pal["bg"]:
        body = "".join(out[:2]) + f'<g transform="translate(32 32) scale({inner_scale}) translate(-32 -32)">{body}</g>'
    return "<defs>" + "".join(defs) + "</defs>" + body
