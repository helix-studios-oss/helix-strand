"""Puts the Strand Stage players in tools/editor/players/ for a release: the portable zip and the installer
put that folder next to strand-editor(.exe), where Play looks first:

  players/monogame/  strand-play, published self-contained (no .NET install needed)
  players/love/      LÖVE 11.5 for Windows and strand.love (Strand for LÖVE: engines/love)

python3 tools/editor/scripts/players.py [--rid win-x64] [--no-love]

Needs the .NET 8 SDK or later. LÖVE is downloaded from its GitHub release and checked against a pinned
SHA-256; it is only bundled for Windows (elsewhere Play finds an installed love).
"""
import argparse
import hashlib
import io
import platform
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
REPO = HERE.parent.parent
OUT = HERE / "players"

LOVE_VERSION = "11.5"
LOVE_ZIP = f"https://github.com/love2d/love/releases/download/{LOVE_VERSION}/love-{LOVE_VERSION}-win64.zip"
LOVE_SHA256 = "ba6e56be2685e53c817749c4a5007f51137136fe5a3ab64920508babc2e74369"
# What strand.love holds (the same as the strand-love .love in the releases).
LOVE_GAME = ["conf.lua", "main.lua", "README.md", "strand", "strand_stage", "strand_love", "demo"]

NOTICE = """Strand Stage players bundled with Strand Editor
================================================

monogame/  strand-play (engines/monogame in the Strand repository), MIT OR Apache-2.0.
           It is published self-contained, so it carries the .NET runtime (MIT, https://dotnet.microsoft.com)
           and MonoGame (Ms-PL, https://monogame.net), with SDL2 and OpenAL Soft (their own licenses).
love/      LÖVE {love} (zlib license, see love/license.txt, https://love2d.org) and strand.love,
           Strand for LÖVE (engines/love in the Strand repository), MIT OR Apache-2.0.
"""


def default_rid() -> str:
    machine = platform.machine().lower()
    arch = "arm64" if machine in ("arm64", "aarch64") else "x64"
    system = {"Windows": "win", "Darwin": "osx"}.get(platform.system(), "linux")
    return f"{system}-{arch}"


def publish_monogame(rid: str) -> None:
    dest = OUT / "monogame"
    project = REPO / "engines" / "monogame" / "Strand.MonoGame.Player"
    cmd = ["dotnet", "publish", str(project), "-c", "Release", "-r", rid, "--self-contained", "true", "-o", str(dest),
           "-p:DebugType=none", "-p:DebugSymbols=false", "-p:GenerateDocumentationFile=false", "-p:InvariantGlobalization=true"]
    print("+", " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True)
    for junk in list(dest.glob("*.xml")) + list(dest.glob("*.pdb")):
        junk.unlink()
    exe = dest / ("strand-play.exe" if rid.startswith("win") else "strand-play")
    if not exe.is_file():
        sys.exit(f"publish did not make {exe}")


def bundle_love() -> None:
    dest = OUT / "love"
    dest.mkdir(parents=True)
    print("downloading", LOVE_ZIP, flush=True)
    with urllib.request.urlopen(LOVE_ZIP, timeout=120) as r:
        data = r.read()
    digest = hashlib.sha256(data).hexdigest()
    if digest != LOVE_SHA256:
        sys.exit(f"LÖVE zip SHA-256 is {digest}, expected {LOVE_SHA256}")
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        for info in z.infolist():
            name = info.filename.split("/", 1)[1] if "/" in info.filename else info.filename
            if not name or info.is_dir() or name in ("changes.txt", "readme.txt", "game.ico"):
                continue
            (dest / name).write_bytes(z.read(info))
    game_root = REPO / "engines" / "love"
    with zipfile.ZipFile(dest / "strand.love", "w", zipfile.ZIP_DEFLATED) as z:
        for entry in LOVE_GAME:
            path = game_root / entry
            files = [path] if path.is_file() else sorted(p for p in path.rglob("*") if p.is_file())
            for f in files:
                z.write(f, f.relative_to(game_root).as_posix())


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--rid", default=default_rid(), help="the .NET runtime id to publish strand-play for (default: this machine)")
    parser.add_argument("--no-love", action="store_true", help="leave LÖVE out (it is only bundled for Windows anyway)")
    args = parser.parse_args()
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir()
    publish_monogame(args.rid)
    love = args.rid.startswith("win") and not args.no_love
    if love:
        bundle_love()
    (OUT / "NOTICE.txt").write_text(NOTICE.format(love=LOVE_VERSION), encoding="utf-8")
    size = sum(f.stat().st_size for f in OUT.rglob("*") if f.is_file())
    print(f"players ready in {OUT} ({size / 1e6:.1f} MB; MonoGame{', LÖVE' if love else ''})")


if __name__ == "__main__":
    main()
