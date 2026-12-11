"""Events of the Behavior demo "The Night Watch": a guard with states, sight and hearing, and hens that decide.

    python3 tools/guide/demo_night_watch.py modules/behavior/unity/Editor/Demo/Data/night-watch.json
"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

E = []

def state(name, agent=None, again=False):
    p = {}
    if agent: p["agent"] = agent
    p["state"] = name
    if again: p["again"] = True
    return n("behavior.state.set@1", **p)
def on_state(name): return n("behavior.state.on-enter@1", state=name)
def state_is(name, agent=None): return n("behavior.state.is@1", **({"agent": agent} if agent else {}), state=name)
def near(target, distance): return n("behavior.sense.is-near@1", target=target, distance=distance)
def can_see(target): return n("behavior.sense.can-see@1", target=target)
def look_around(): return [n("unity.transform.rotate-by@1", angles=[0, 100, 0], duration=0.9),
                           n("unity.transform.rotate-by@1", angles=[0, -200, 0], duration=1.6),
                           n("unity.transform.rotate-by@1", angles=[0, 100, 0], duration=0.9)]
def mood(r, color): return set_color(color, target=r.o("Guard Mood"))
def has_idol(): return istrue(var("has_idol", "global"))

GREEN, YELLOW, RED = "#4ADE80", "#FACC15", "#EF4444"

# ---------------------------------------------------------------- game
E.append(entry("Game", None, ev("Welcome", [on_start()], [
    msg("Steal the idol from the altar and get out unseen. WASD moves · Q whistles to lure the guard · R restarts", 8),
]), "watch-welcome"))
E.append(entry("Game", None, ev("Restart", [on_press("<Keyboard>/r")], [
    n("unity.scene.reload@1"),
]), "watch-restart"))

# ---------------------------------------------------------------- player
E.append(entry("Player", None, ev("Walk", [on_start()], [
    n("input.move.with-input@1", binding="wasd|arrows|<Gamepad>/leftStick", speed=4.5, plane="xz"),
]), "watch-player-walk"))
r = Refs()
E.append(entry("Player", r, ev("Whistle", [on_press("<Keyboard>/q|<Gamepad>/buttonWest")], [
    sound(r.a("Audio/Whistle.wav")),
    n("behavior.sense.make-noise@1", radius=12, kind="whistle"),
    wait(1),
]), "watch-player-whistle"))

# ---------------------------------------------------------------- the idol and the way out
r = Refs()
E.append(entry("Idol", r, ev("Take the idol", [on_enter("Player")], [
    exit_if(has_idol()),
    setv("has_idol", True, "global"),
    sound(r.a("Audio/Pickup.wav")),
    set_active(False, target=r.o("Idol Gem")),
    msg("You have the idol! Now back to the gate, unseen.", 4),
]), "watch-idol-take"))
r = Refs()
E.append(entry("Way Out", r, ev("Escape", [on_enter("Player")], [
    iff([neg(has_idol())], [msg("The idol is on the altar at the far end of the courtyard.", 3), n("core.control.stop@1")]),
    state("off", agent=r.o("Guard")),
    sound(r.a("Audio/Fanfare.wav")),
    msg("You escaped with the idol! Press R to play again.", 8),
]), "watch-escape"))

# ---------------------------------------------------------------- the guard: states
r = Refs()
E.append(entry("Guard", r, ev("Patrol", [on_state("patrol")], [
    mood(r, GREEN),
    n("behavior.move.patrol@1", route=r.o("Guard Route"), speed=2.2, wait=1.2),
]), "watch-guard-patrol"))
r = Refs()
E.append(entry("Guard", r, ev("Investigate", [on_state("investigate")], [
    mood(r, YELLOW),
    msg("The guard heard something…", 2),
    n("behavior.move.to-position@1", position=sig("behavior.sense.last-heard@1"), speed=2.8, stop=0.8),
    *look_around(),
    wait(0.5),
    state("patrol"),
]), "watch-guard-investigate"))
r = Refs()
PLAYER = r.o("Player")
E.append(entry("Guard", r, ev("Chase", [on_state("chase")], [
    mood(r, RED),
    sound(r.a("Audio/Alarm.wav")),
    msg("Spotted! Run and break the line of sight.", 2),
    n("behavior.move.to@1", target=PLAYER, speed=4, stop=1.1),
    iff([near(PLAYER, 1.6)], [state("caught")]),
    else_([state("search")]),
]), "watch-guard-chase"))
r = Refs()
PLAYER = r.o("Player")
E.append(entry("Guard", r, ev("Search", [on_state("search")], [
    mood(r, YELLOW),
    n("behavior.move.to-position@1", position=sig("behavior.sense.last-seen@1", target=PLAYER), speed=3.2, stop=0.5),
    *look_around(),
    msg("The guard gave up the search.", 2),
    state("patrol"),
]), "watch-guard-search"))
r = Refs()
E.append(entry("Guard", r, ev("Caught", [on_state("caught")], [
    mood(r, RED),
    n("behavior.move.stop@1"),
    sound(r.a("Audio/Caught.wav")),
    msg("Caught! The guard throws you out. Restarting…", 2.5),
    wait(2.5),
    n("unity.scene.reload@1"),
]), "watch-guard-caught"))

# ---------------------------------------------------------------- the guard: senses
E.append(entry("Guard", None, ev("Spot the player", [n("behavior.sense.on-see@1", tag="Player")], [
    exit_if(state_is("chase")), exit_if(state_is("caught")), exit_if(state_is("off")),
    state("chase"),
]), "watch-guard-see"))
r = Refs()
PLAYER = r.o("Player")
E.append(entry("Guard", r, ev("Lose the player", [n("behavior.sense.on-lose-sight@1", tag="Player")], [
    wait(1.5),
    exit_if(neg(state_is("chase"))),
    exit_if(can_see(PLAYER)),
    state("search"),
]), "watch-guard-lose"))
E.append(entry("Guard", None, ev("Hear a noise", [n("behavior.sense.on-hear@1")], [
    iff([n("core.logic.any@1", conditions=[state_is("patrol"), state_is("investigate")])], [state("investigate", again=True)]),
]), "watch-guard-hear"))

# ---------------------------------------------------------------- hens
for i in (1, 2, 3):
    r = Refs()
    PLAYER = r.o("Player")
    E.append(entry(f"Hen {i}", r, ev("Live", [on_start()], [
        while_(None, [
            n("behavior.decide.best@1", options=[
                n("behavior.decide.option@1", name="flee", score=10, when=[near(PLAYER, 3.5)], then=[
                    sound(r.a("Audio/Cluck.wav")),
                    n("behavior.sense.make-noise@1", radius=9, kind="cluck"),
                    n("behavior.move.flee@1", threat=PLAYER, speed=5, distance=6),
                ]),
                n("behavior.decide.option@1", name="wander", score=1, then=[
                    n("behavior.move.wander@1", radius=2.5, speed=1.2, wait=1.5, seconds=3),
                ]),
            ]),
            wait(0.1),
        ]),
    ]), f"watch-hen-{i}-live"))

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "modules", "behavior", "unity", "Editor", "Demo", "Data", "night-watch.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    write_demo(out, E)
    print(f"{len(E)} events written to {out}")
