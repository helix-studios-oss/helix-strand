"""Events of the modules demo "The Mushroom Gate" (Dialogue, Quest and Inventory together).

    python3 tools/guide/demo_village.py modules/quest/unity/Editor/Demo/Data/mushroom-gate.json
"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

QUEST = "mushrooms-for-the-healer"
SELF = None
TARGET = {"object": "target"}
INTERACT = "<Keyboard>/e|<Gamepad>/buttonWest"
E = []

# ---- small helpers for module nodes
def say(text, speaker=None, seconds=None):
    p = {}
    if speaker: p["speaker"] = speaker
    p["text"] = text
    if seconds: p["seconds"] = seconds
    return n("dialogue.line.say@1", **p)
def narrate(text): return n("dialogue.line.narrate@1", text=text)
def choice(*options): return n("dialogue.choice.menu@1", options=list(options))
def option(text, then, once=False, when=None):
    p = {"text": text}
    if when: p["when"] = when
    if once: p["repeat"] = "once"
    p["then"] = then
    return n("dialogue.choice.option@1", **p)
def talking(): return n("dialogue.conversation.is-open@1")
def quest_is(state): return n("quest.quest.is@1", quest=QUEST, state=state)
def task_is(task, state): return n("quest.task.is@1", quest=QUEST, task=task, state=state)
def count(item, bag): return sig("inventory.item.count@1", item=item, bag=bag)
def add_item(item, amount, bag=None):
    p = {"item": item, "amount": amount}
    if bag: p["bag"] = bag
    return n("inventory.item.add@1", **p)
def local(name): return var(name, "local")
def set_local(name, value): return setv(name, value, "local")
def on_exit(tag=None): return n("unity.physics.on-trigger-exit@1", **({"tag": tag} if tag else {}))

# ---------------------------------------------------------------- game
r = Refs()
E.append(entry("Game", r, ev("Welcome", [on_start()], [
    msg("WASD moves · E talks and opens · I backpack · J journal · F5 saves · F9 loads", 8),
]), "village-welcome"))
E.append(entry("Game", None, ev("Journal", [on_press("<Keyboard>/j")], [
    n("quest.ui.toggle-journal@1"),
]), "village-journal"))
r = Refs()
E.append(entry("Game", r, ev("Save", [on_press("<Keyboard>/f5")], [
    n("save.game.save@1", slot=4),
    sound(r.a("Audio/Saved.wav"), "ui"),
    msg("Game saved", 2),
]), "village-save"))
r = Refs()
E.append(entry("Game", r, ev("Load", [on_press("<Keyboard>/f9")], [
    iff([neg(n("save.game.exists@1", slot=4))], [msg("Nothing saved yet: press F5 first", 2), n("core.control.stop@1")]),
    n("save.game.load@1", slot=4),
    sound(r.a("Audio/Saved.wav"), "ui"),
    msg("Game loaded", 2),
]), "village-load"))

# ---------------------------------------------------------------- player
E.append(entry("Player", None, ev("Walk", [on_start(), n("dialogue.conversation.on-start@1"), n("dialogue.conversation.on-end@1")], [
    exit_if(talking()),
    n("input.move.with-input@1", binding="wasd|arrows|<Gamepad>/leftStick", speed=5, plane="xz"),
], reentry="restart"), "village-player-walk"))
E.append(entry("Player", None, ev("Backpack", [on_press("<Keyboard>/i|<Keyboard>/tab|<Gamepad>/buttonNorth")], [
    exit_if(talking()),
    n("inventory.ui.toggle@1", title="Backpack"),
]), "village-player-backpack"))
r = Refs()
E.append(entry("Player", r, ev("Drink a potion", [n("inventory.item.on-used@1", item="potion")], [
    sound(r.a("Audio/Potion.wav")),
    msg("You feel refreshed!", 2),
    color_to("#4ADE80", 0.15, target=r.o("Player Body")),
    color_to("#A78BFA", 0.6, target=r.o("Player Body")),
]), "village-player-potion"))

# ---------------------------------------------------------------- the guard
E.append(entry("Guard", None, ev("Come near", [on_enter("Player")], [
    set_local("near", True),
    iff([neg(talking())], [msg("E: talk to Bram", 2)]),
]), "village-guard-near"))
E.append(entry("Guard", None, ev("Walk away", [on_exit("Player")], [
    set_local("near", False),
]), "village-guard-away"))
r = Refs()
PLAYER = r.o("Player")
E.append(entry("Guard", r, ev("Talk", [on_press(INTERACT)], [
    exit_if(neg(istrue(local("near")))),
    iff([quest_is("completed")], [
        say("Safe travels, friend. The shrine up the hill is worth the walk."),
    ]),
    elif_([task_is("pick", "completed")], [
        say("I've got three red mushrooms.", speaker=PLAYER),
        say("Those are the ones! The healer will be glad."),
        n("inventory.item.remove@1", item="mushroom", amount=3, bag=PLAYER),
        add_item("coin", 5, PLAYER),
        narrate("Bram hands you 5 coins and pulls the gate lever."),
        n("quest.task.complete@1", quest=QUEST, task="bring"),
    ]),
    elif_([quest_is("active")], [
        say(join("Still looking? I need ", sub(3, count("mushroom", PLAYER)), " more. They grow under the old trees.")),
    ]),
    else_([
        say("Halt, traveler. The gate stays shut until the healer gets her red mushrooms."),
        set_local("decided", False),
        while_([neg(istrue(local("decided")))], [
            choice(
                option("I'll find them for her.", [
                    n("quest.quest.start@1", quest=QUEST),
                    iff([cmp(count("mushroom", PLAYER), "gt", 0)], [
                        n("quest.task.add-progress@1", quest=QUEST, task="pick", amount=count("mushroom", PLAYER)),
                    ]),
                    say("Three red ones. They grow under the old trees. Bring them to me."),
                    set_local("decided", True),
                ]),
                option("What's up in the hills?", [
                    say("An old shrine and the best view around. Not for you, not yet."),
                ], once=True),
                option("Not my problem.", [
                    say("Then the gate stays shut."),
                    set_local("decided", True),
                ]),
            ),
        ]),
    ]),
]), "village-guard-talk"))

# ---------------------------------------------------------------- mushrooms
for i in range(1, 6):
    r = Refs()
    E.append(entry(f"Mushroom {i}", r, ev("Pick", [on_enter("Player")], [
        add_item("mushroom", 1, TARGET),
        sound(r.a("Audio/Pickup.wav"), pitch=rnd(0.95, 1.1)),
        iff([quest_is("active")], [n("quest.task.add-progress@1", quest=QUEST, task="pick", amount=1)]),
        set_active(False),
    ]), f"village-mushroom-{i}"))

# ---------------------------------------------------------------- the chest
E.append(entry("Chest", None, ev("Come near", [on_enter("Player")], [
    set_local("near", True),
    iff([neg(n("inventory.bag.is-empty@1"))], [msg("E: open the chest", 2)]),
]), "village-chest-near"))
E.append(entry("Chest", None, ev("Walk away", [on_exit("Player")], [
    set_local("near", False),
]), "village-chest-away"))
r = Refs()
E.append(entry("Chest", r, ev("Open", [on_press(INTERACT)], [
    exit_if(neg(istrue(local("near")))),
    exit_if(talking()),
    iff([n("inventory.bag.is-empty@1")], [msg("The chest is empty.", 2), n("core.control.stop@1")]),
    sound(r.a("Audio/Chest.wav")),
    n("tween.transform.rotate-to@1", target=r.o("Lid"), angles=[110, 0, 0], space="local", duration=0.5, ease="out-back"),
    n("inventory.bag.move-all@1", to=r.o("Player")),
    msg("You found 2 Healing Potions and 10 coins. Press I to see them.", 4),
]), "village-chest-open"))

# ---------------------------------------------------------------- the gate and the shrine
r = Refs()
E.append(entry("Gate", r, ev("Open", [n("quest.quest.on-change@1", quest=QUEST, state="completed")], [
    wait(0.4),
    sound(r.a("Audio/Gate.wav")),
    n("tween.transform.move-by@1", offset=[0, -2.6, 0], duration=1.6, ease="in-out-sine"),
]), "village-gate-open"))
E.append(entry("Shrine Light", None, ev("Float", [on_start()], [
    while_(None, [n("tween.transform.move-by@1", offset=[0, 0.3, 0], duration=1.2, ease="in-out-sine"),
                  n("tween.transform.move-by@1", offset=[0, -0.3, 0], duration=1.2, ease="in-out-sine")]),
]), "village-shrine-float"))
r = Refs()
E.append(entry("Shrine", r, ev("Reach the shrine", [on_enter("Player")], [
    sound(r.a("Audio/Fanfare.wav")),
    msg("You reached the shrine. Thanks for playing!", 5),
]), "village-shrine-reach"))

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "modules", "quest", "unity", "Editor", "Demo", "Data", "mushroom-gate.json")
    write_demo(out, E)
    print(f"{len(E)} events written to {out}")
