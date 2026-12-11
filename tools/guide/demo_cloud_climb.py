"""Events of the Character and Traversal demo "Cloud Climb": a platform course with jumps, a lift, a ladder,
a ledge, a double-jump feather and a zip line.

    python3 tools/guide/demo_cloud_climb.py modules/traversal/unity/Editor/Demo/Data/cloud-climb.json
"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

E = []
TARGET = {"object": "target"}
COINS = 8

def traversing(): return n("traversal.state.is@1", kind="any")
def teleport(to): return n("character.action.teleport@1", character=TARGET, to=to)
def spin(seconds=1.6): return while_(None, [n("tween.transform.rotate-by@1", angles=[0, 360, 0], duration=seconds, ease="linear")])

# ---------------------------------------------------------------- game
E.append(entry("Game", None, ev("Welcome", [on_start()], [
    msg("Climb to the island in the clouds and grab the coins. WASD moves · Space jumps (hold it to go higher) · Shift runs · C crouches · Q dashes · hold the right mouse button to turn the camera · R restarts", 9),
]), "cloud-welcome"))
E.append(entry("Game", None, ev("Restart", [on_press("<Keyboard>/r")], [
    n("unity.scene.reload@1"),
]), "cloud-restart"))

# ---------------------------------------------------------------- the player
E.append(entry("Player", None, ev("Dash", [on_press("<Keyboard>/q|<Gamepad>/buttonWest")], [
    exit_if(traversing()),
    n("character.action.dash@1", distance=4, seconds=0.18, direction="input"),
    wait(0.6),
]), "cloud-player-dash"))
r = Refs()
E.append(entry("Player", r, ev("Footsteps", [n("character.event.on-step@1")], [
    sound(r.a("Audio/Step.wav"), volume=0.35, pitch=rnd(0.85, 1.15)),
]), "cloud-player-step"))
r = Refs()
E.append(entry("Player", r, ev("Jump sound", [n("character.event.on-jump@1")], [
    iff([istrue(param("air"))], [sound(r.a("Audio/Jump.wav"), pitch=1.35)]),
    else_([sound(r.a("Audio/Jump.wav"))]),
]), "cloud-player-jump"))
r = Refs()
E.append(entry("Player", r, ev("Hard landing", [n("character.event.on-land@1", height=2.5)], [
    sound(r.a("Audio/Thud.wav")),
]), "cloud-player-land"))
r = Refs()
E.append(entry("Player", r, ev("Grab", [n("traversal.event.on-start@1")], [
    sound(r.a("Audio/Grab.wav")),
]), "cloud-player-grab"))
r = Refs()
E.append(entry("Player", r, ev("Zip", [n("traversal.event.on-start@1", kind="zipline")], [
    sound(r.a("Audio/Zip.wav"), volume=0.6),
]), "cloud-player-zip"))

# ---------------------------------------------------------------- coins, the feather, the jump pad, the lift
for i in range(1, COINS + 1):
    E.append(entry(f"Coin {i}", None, ev("Spin", [on_start()], [spin()]), f"cloud-coin-{i}-spin"))
    r = Refs()
    E.append(entry(f"Coin {i}", r, ev("Take", [on_enter("Player")], [
        setv("coins", add(var("coins", "global"), 1), "global"),
        sound(r.a("Audio/Coin.wav")),
        set_active(False),
    ]), f"cloud-coin-{i}-take"))

E.append(entry("Feather", None, ev("Spin", [on_start()], [spin(2.4)]), "cloud-feather-spin"))
r = Refs()
E.append(entry("Feather", r, ev("Take", [on_enter("Player")], [
    n("character.settings.jump@1", character=TARGET, height=1.5, airJumps=1),
    sound(r.a("Audio/PowerUp.wav")),
    msg("Double jump! Press Space again in the air.", 4),
    set_active(False),
]), "cloud-feather-take"))

r = Refs()
E.append(entry("Jump Pad", r, ev("Bounce", [on_enter("Player")], [
    n("character.action.launch@1", character=TARGET, height=6),
    sound(r.a("Audio/Boing.wav")),
]), "cloud-jump-pad"))

E.append(entry("Lift", None, ev("Move", [on_start()], [
    while_(None, [
        wait(1),
        n("tween.transform.move-by@1", offset=[0, 0, 10], duration=3, ease="in-out-sine"),
        wait(1),
        n("tween.transform.move-by@1", offset=[0, 0, -10], duration=3, ease="in-out-sine"),
    ]),
]), "cloud-lift"))

# ---------------------------------------------------------------- checkpoints, falling, the goal
for number, name in ((2, "Checkpoint 2"), (3, "Checkpoint 3")):
    r = Refs()
    E.append(entry(name, r, ev("Reach", [on_enter("Player")], [
        exit_if(cmp(var("checkpoint", "global"), "ge", number)),
        setv("checkpoint", number, "global"),
        sound(r.a("Audio/Chime.wav")),
        msg("Checkpoint!", 2),
    ]), f"cloud-checkpoint-{number}"))

r = Refs()
E.append(entry("Kill Zone", r, ev("Fall", [on_enter("Player")], [
    msg("Whoops! Back to the last checkpoint.", 2),
    iff([cmp(var("checkpoint", "global"), "eq", 3)], [teleport(r.o("Checkpoint 3"))]),
    elif_([cmp(var("checkpoint", "global"), "eq", 2)], [teleport(r.o("Checkpoint 2"))]),
    else_([teleport(r.o("Spawn"))]),
]), "cloud-fall"))

r = Refs()
E.append(entry("Goal", r, ev("Win", [on_enter("Player")], [
    exit_if(istrue(var("won", "global"))),
    setv("won", True, "global"),
    n("character.control.set-player@1", character=TARGET, on=False),
    sound(r.a("Audio/Fanfare.wav")),
    msg(join("You reached the cloud island with ", var("coins", "global"), f" of {COINS} coins! Press R to play again."), 12),
]), "cloud-goal"))

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "modules", "traversal", "unity", "Editor", "Demo", "Data", "cloud-climb.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    write_demo(out, E)
    print(f"{len(E)} events written to {out}")
