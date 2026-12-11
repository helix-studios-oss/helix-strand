"""Events of the combat demo "Arena Trial": two waves of enemies in an arena. The player fights with a
sword and shield (Melee) and a spark wand (Shooter); goblins and a brute chase with the Behavior module and
swing with Melee; a crossbow tower shoots; everyone's health is Stats.

    python3 tools/guide/demo_arena.py modules/melee/unity/Editor/Demo/Data/arena-trial.json
"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

E = []
SELF = None

WAVES = [
    (("Wave 1: two goblins come through the gate!",), ["Goblin 1", "Goblin 2"], []),
    (("Wave 2: the brute, a goblin and the crossbow tower!",), ["Brute", "Goblin 3"], ["Crossbow"]),
]
# Through the gate (one point each, so they do not crowd it), then into the arena.
GATE = {"Goblin 1": [-0.7, 0, 13], "Goblin 2": [0.7, 0, 13], "Brute": [0, 0, 12.5], "Goblin 3": [-0.8, 0, 13.5]}
ENTRY = {"Goblin 1": [-2, 0, 9], "Goblin 2": [2, 0, 9], "Brute": [0, 0, 8], "Goblin 3": [-3, 0, 10]}
SPEED = {"Goblin 1": 3.3, "Goblin 2": 3.0, "Brute": 2.4, "Goblin 3": 3.4}
BODY = {"Crossbow": "Tower"}  # the object with the health of each shooter
PAUSE = {"Goblin 1": (0.5, 1.0), "Goblin 2": (0.6, 1.2), "Brute": (0.9, 1.5), "Goblin 3": (0.4, 0.9)}

def dead(target=None): return n("stats.damage.is-dead@1", **({"target": target} if target else {}))
def punch(): return [scale([1.15, 0.9, 1.15], 0.06), scale([1, 1, 1], 0.12)]

# ---------------------------------------------------------------- game
E.append(entry("Game", None, ev("Welcome", [on_start()], [
    msg("Survive two waves in the arena. WASD moves · left mouse attacks (press again for a combo) · hold the right mouse button to block, and block just before a hit to parry · F casts a spark · Space jumps · middle mouse turns the camera · Enter restarts", 10),
]), "arena-welcome"))
E.append(entry("Game", None, ev("Restart", [on_press("<Keyboard>/enter|<Gamepad>/start")], [
    n("unity.scene.reload@1"),
]), "arena-restart"))

r = Refs()
steps = [wait(4)]
for i, (text, fighters, guns) in enumerate(WAVES, start=1):
    if i > 1:
        steps += [
            wait(1.5),
            msg("Wave cleared! You catch your breath (+40 health).", 3),
            n("stats.attribute.change@1", target=r.o("Player"), attribute="health", amount=40),
            sound(r.a("Audio/PowerUp.wav")),
            wait(3.5),
        ]
    steps += [
        setv("wave", i, "global"),
        setv("enemies", len(fighters) + len(guns), "global"),
        msg(text[0], 3),
        sound(r.a("Audio/Horn.wav")),
        send("open", r.o("Gate")),
        wait(0.6),
    ]
    steps += [send("charge", r.o(name)) for name in fighters + guns]
    # The wave ends when every enemy of it is down (one can fall early: the gate is open in wave 1).
    steps += [wait_until(*[dead(r.o(BODY.get(name, name))) for name in fighters + guns])]
steps += [
    wait(1),
    setv("won", True, "global"),
    sound(r.a("Audio/Fanfare.wav")),
    msg("Victory! The arena is yours. Press Enter to fight again.", 15),
]
E.append(entry("Game", r, ev("Waves", [on_start()], steps), "arena-waves"))

E.append(entry("Gate", None, ev("Open", [on_command("open")], [
    n("tween.transform.move-by@1", offset=[0, -3.2, 0], duration=0.7, ease="out-cubic"),
    wait(4),
    n("tween.transform.move-by@1", offset=[0, 3.2, 0], duration=0.9, ease="in-out-sine"),
], reentry="ignore"), "arena-gate"))

# ---------------------------------------------------------------- the player
r = Refs()
E.append(entry("Player", r, ev("Swing", [n("melee.event.on-strike@1")], [
    sound(r.a("Audio/Swish.wav"), volume=0.6, pitch=rnd(0.9, 1.1)),
]), "arena-player-swing"))
r = Refs()
E.append(entry("Player", r, ev("Block", [n("melee.event.on-block@1")], [
    sound(r.a("Audio/Clang.wav"), volume=0.7),
]), "arena-player-block"))
r = Refs()
E.append(entry("Player", r, ev("Parry", [n("melee.event.on-parry@1")], [
    sound(r.a("Audio/Parry.wav")),
    msg("Parry!", 1),
]), "arena-player-parry"))
r = Refs()
E.append(entry("Player", r, ev("Hurt", [n("stats.damage.on-damage@1")], [
    sound(r.a("Audio/Hurt.wav"), volume=0.7),
    *punch(),
]), "arena-player-hurt"))
r = Refs()
E.append(entry("Player", r, ev("Defeat", [n("stats.attribute.on-empty@1", attribute="health")], [
    setv("over", True, "global"),
    n("character.control.set-player@1", on=False),
    set_active(False, r.o("Spark Wand")),
    sound(r.a("Audio/Defeat.wav")),
    scale([1, 0.3, 1], 0.4, ease="in-quad"),
    msg("You fell in the arena. Press Enter to try again.", 30),
]), "arena-player-defeat"))
r = Refs()
E.append(entry("Spark Wand", r, ev("Spark", [n("shooter.event.on-fire@1")], [
    sound(r.a("Audio/Spark.wav"), volume=0.5, pitch=rnd(0.95, 1.1)),
]), "arena-wand-spark"))
r = Refs()
E.append(entry("Spark Wand", r, ev("Recharge", [n("shooter.event.on-reload@1")], [
    sound(r.a("Audio/Recharge.wav"), volume=0.4),
]), "arena-wand-recharge"))

# ---------------------------------------------------------------- enemies that walk up and swing
for name in ("Goblin 1", "Goblin 2", "Goblin 3", "Brute"):
    slug = name.lower().replace(" ", "-")
    r = Refs()
    low, high = PAUSE[name]
    E.append(entry(name, r, ev("Charge", [on_command("charge")], [
        n("behavior.move.to-position@1", position=GATE[name], speed=SPEED[name] + 0.5, stop=0.4),
        n("behavior.move.to-position@1", position=ENTRY[name], speed=SPEED[name] + 0.5, stop=0.6),
        while_(None, [
            break_if(dead()),
            break_if(dead(r.o("Player"))),
            n("behavior.move.to@1", target=r.o("Player"), speed=SPEED[name], stop=1.3),
            n("behavior.move.face@1", target=r.o("Player"), speed=720),
            iff([n("melee.fighter.in-reach@1", target=r.o("Player"))], [
                n("melee.fighter.attack@1"),
                wait(rnd(low, high)),
            ]),
            frames(),
        ]),
    ], reentry="ignore"), f"arena-{slug}-charge"))
    r = Refs()
    E.append(entry(name, r, ev("Hurt", [n("stats.damage.on-damage@1")], [
        sound(r.a("Audio/Hit.wav"), volume=0.7, pitch=rnd(0.85, 1.15) if name != "Brute" else rnd(0.6, 0.75)),
        *punch(),
    ]), f"arena-{slug}-hurt"))
    r = Refs()
    E.append(entry(name, r, ev("Swing", [n("melee.event.on-strike@1")], [
        sound(r.a("Audio/Swish.wav"), volume=0.45, pitch=0.75 if name != "Brute" else 0.55),
    ]), f"arena-{slug}-swing"))
    r = Refs()
    E.append(entry(name, r, ev("Die", [n("stats.attribute.on-empty@1", attribute="health")], [
        n("behavior.move.stop@1"),
        setv("enemies", sub(var("enemies", "global"), 1), "global"),
        sound(r.a("Audio/Poof.wav")),
        scale([0.05, 0.05, 0.05], 0.35, ease="in-back"),
        set_active(False),
    ]), f"arena-{slug}-die"))

# The brute raises its guard after some hits: hit it again right away and the guard takes most of it.
r = Refs()
E.append(entry("Brute", r, ev("Guard", [n("stats.damage.on-damage@1")], [
    exit_if(dead()),
    exit_if(n("melee.fighter.is-attacking@1")),
    exit_if(neg(n("unity.random.chance@1", percent=45))),
    wait(0.25),
    n("melee.fighter.block@1", seconds=1.4),
], reentry="ignore"), "arena-brute-guard"))
r = Refs()
E.append(entry("Brute", r, ev("Clang", [n("melee.event.on-block@1")], [
    sound(r.a("Audio/Clang.wav"), volume=0.6, pitch=0.8),
]), "arena-brute-clang"))

# ---------------------------------------------------------------- the crossbow tower
r = Refs()
E.append(entry("Crossbow", r, ev("Shoot", [on_command("charge")], [
    n("shooter.gun.aim-at@1", at=r.o("Player")),
    wait(1.5),
    while_(None, [
        break_if(dead(r.o("Player"))),
        n("shooter.gun.fire@1"),
        wait(rnd(1.3, 2.1)),
    ]),
], reentry="ignore"), "arena-crossbow-shoot"))
r = Refs()
E.append(entry("Crossbow", r, ev("Twang", [n("shooter.event.on-fire@1")], [
    sound(r.a("Audio/Twang.wav"), volume=0.6),
]), "arena-crossbow-twang"))
r = Refs()
E.append(entry("Tower", r, ev("Hurt", [n("stats.damage.on-damage@1")], [
    sound(r.a("Audio/Hit.wav"), volume=0.6, pitch=0.5),
    *punch(),
]), "arena-tower-hurt"))
r = Refs()
E.append(entry("Tower", r, ev("Collapse", [n("stats.attribute.on-empty@1", attribute="health")], [
    setv("enemies", sub(var("enemies", "global"), 1), "global"),
    sound(r.a("Audio/Boom.wav")),
    scale([1.2, 0.05, 1.2], 0.4, ease="in-back"),
    set_active(False),
]), "arena-tower-collapse"))

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "modules", "melee", "unity", "Editor", "Demo", "Data", "arena-trial.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    write_demo(out, E)
    print(f"{len(E)} events written to {out}")
