"""Events of the Camera demo "Camera Tour": a walk through stations that each show one type of shot
(third person, fixed, follow track, group, anchor peek, lock-on, first person, over the shoulder), an
animation shot for the gate cutscene, and shake and kick. Shots change with camera.shot.change@1 and go
back with camera.shot.revert@1.

    python3 tools/guide/demo_camera_tour.py modules/camera/unity/Editor/Demo/Data/camera-tour.json
"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

E = []

def change(shot, blend=None, duration=None):
    p = {"shot": shot}
    if blend: p["blend"] = blend
    if duration is not None: p["duration"] = duration
    return n("camera.shot.change@1", **p)

def revert(blend=None, duration=None):
    p = {}
    if blend: p["blend"] = blend
    if duration is not None: p["duration"] = duration
    return n("camera.shot.revert@1", **p)

def shown(shot): return n("camera.shot.is-current@1", shot=shot)

# ---------------------------------------------------------------- game
E.append(entry("Game", None, ev("Welcome", [on_start()], [
    msg("Walk to each station to see a type of camera shot. WASD moves · Shift runs · Space jumps · right mouse turns the camera · "
        "scroll zooms · Q locks on to the dummy · F aims over the shoulder · X switches shoulder · V first person · K kicks · R restarts", 10),
]), "camera-welcome"))
E.append(entry("Game", None, ev("Restart", [on_press("<Keyboard>/r")], [
    n("unity.scene.reload@1"),
]), "camera-restart"))

# ---------------------------------------------------------------- the camera itself
E.append(entry("Main Camera", None, ev("Name the shot", [n("camera.event.on-shot-change@1")], [
    msg(join("Camera: ", param("to")), 1.5),
]), "camera-on-change"))

# ---------------------------------------------------------------- the player's camera buttons
r = Refs()
E.append(entry("Player", r, ev("Lock on", [on_press("<Keyboard>/q|<Gamepad>/rightStickPress")], [
    iff([shown(r.o("Lock Shot"))], [
        n("camera.shot.clear-look-at@1", shot=r.o("Lock Shot")),
        revert("ease-in-out", 0.35),
    ]),
    else_([
        n("camera.shot.set-look-at@1", shot=r.o("Lock Shot"), target=r.o("Target Dummy")),
        change(r.o("Lock Shot"), "ease-out", 0.35),
    ]),
]), "camera-lock-on"))
r = Refs()
E.append(entry("Player", r, ev("Aim", [on_press("<Keyboard>/f|<Gamepad>/leftTrigger")], [
    iff([shown(r.o("Aim Shot"))], [revert("ease-in-out", 0.25)]),
    else_([change(r.o("Aim Shot"), "ease-out", 0.2)]),
]), "camera-aim"))
r = Refs()
E.append(entry("Player", r, ev("Switch shoulder", [on_press("<Keyboard>/x")], [
    n("camera.shot.switch-shoulder@1", shot=r.o("Aim Shot")),
    n("camera.shot.switch-shoulder@1", shot=r.o("Player Shot")),
]), "camera-shoulder"))
r = Refs()
E.append(entry("Player", r, ev("First person", [on_press("<Keyboard>/v")], [
    iff([shown(r.o("Eyes Shot"))], [revert("cut")]),
    else_([change(r.o("Eyes Shot"), "cut")]),
]), "camera-first-person"))
r = Refs()
E.append(entry("Player", r, ev("Kick", [on_press("<Keyboard>/k")], [
    n("camera.effect.kick@1", pitch=3, yaw=sig("unity.random.number@1", min=-1, max=1), fov=3, recover=0.25),
    sound(r.a("Audio/Pop.wav")),
]), "camera-kick"))
r = Refs()
E.append(entry("Player", r, ev("Hard landing", [n("character.event.on-land@1", height=2)], [
    n("camera.effect.shake@1", preset="light"),
]), "camera-land"))

# ---------------------------------------------------------------- the boom pad
r = Refs()
E.append(entry("Boom Pad", r, ev("Boom", [on_enter("Player")], [
    n("camera.effect.shake@1", preset="explosion"),
    n("camera.effect.kick@1", pitch=4, fov=6, recover=0.5),
    sound(r.a("Audio/Boom.wav")),
    wait(1.5),
]), "camera-boom"))

# ---------------------------------------------------------------- the gate cutscene (an Animation shot)
r = Refs()
E.append(entry("Lever", r, ev("Open the gate", [on_enter("Player")], [
    exit_if(istrue(var("gateOpen", "global"))),
    setv("gateOpen", True, "global"),
    sound(r.a("Audio/Click.wav")),
    change(r.o("Gate Dolly"), "ease-in-out", 1),
    wait(1.4),
    n("tween.transform.move-by@1", target=r.o("Gate"), offset=[0, 3.4, 0], duration=1.6, ease="in-out-sine"),
    n("camera.effect.shake@1", preset="rumble"),
    n("camera.shot.zoom@1", shot=r.o("Gate Dolly"), fov=40, duration=1.5, curve="ease-in-out"),
]), "camera-gate"))
E.append(entry("Gate Dolly", None, ev("Give the camera back", [n("camera.event.on-animation-end@1")], [
    revert("ease-in-out", 1),
]), "camera-gate-end"))

# ---------------------------------------------------------------- the beacon at the end
r = Refs()
E.append(entry("Beacon", r, ev("Arrive", [on_enter("Player")], [
    exit_if(istrue(var("arrived", "global"))),
    setv("arrived", True, "global"),
    sound(r.a("Audio/Chime.wav")),
    n("camera.shot.orbit@1", shot=r.o("Player Shot"), yaw=180, pitch=10),
    msg("You saw every kind of shot. Press R to walk the tour again.", 8),
]), "camera-beacon"))

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "modules", "camera", "unity", "Editor", "Demo", "Data", "camera-tour.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    write_demo(out, E)
    print(f"{len(E)} events written to {out}")
