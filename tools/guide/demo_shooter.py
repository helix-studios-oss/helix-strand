import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

E = []
def name_of_target(): return sig("unity.gameobject.name@1", target=TARGET)
def contains(text): return cmpt(name_of_target(), "contains", text)
def vec(x, y, z=0): return sig("unity.math.vector@1", x=x, y=y, z=z)
def not_over(): return neg(istrue(var("gameOver")))

# ---------------------------------------------------------------- prefabs
E.append(entry("Laser", None, ev("Fly up", [on_start()], [
    n("unity.gameobject.destroy@1", delay=1.6),
    n("unity.transform.keep-moving@1", velocity=[0, 16, 0]),
]), "shooter-laser"))

E.append(entry("Enemy Shot", None, ev("Fly down", [on_start()], [
    n("unity.gameobject.destroy@1", delay=4),
    n("unity.transform.keep-moving@1", velocity=[0, -7, 0]),
]), "shooter-enemy-shot"))

E.append(entry("Explosion", None, ev("Burst", [on_start()], [
    color_to("#FF5A36", 0.35, mode="continue"),
    scale([1.8, 1.8, 1.8], 0.18, "out-quad"),
    scale([0, 0, 0], 0.25, "in-quad"),
    n("unity.gameobject.destroy@1"),
]), "shooter-explosion"))

r = Refs()
E.append(entry("Power Up", None, ev("Fall", [on_start()], [
    n("unity.gameobject.destroy@1", delay=9),
    n("unity.transform.keep-moving@1", velocity=[0, -2.2, 0]),
]), "shooter-power-fall"))
E.append(entry("Power Up", None, ev("Spin", [on_start()], [
    while_(None, [n("tween.transform.rotate-by@1", angles=[0, 180, 180], duration=1.2, ease="linear")]),
]), "shooter-power-spin"))
E.append(entry("Power Up", r, ev("Collect", [on_enter("Player")], [
    setv("power", 1),
    sound(r.a("Audio/Power Up.wav")),
    msg("Double laser!", 2),
    n("unity.gameobject.destroy@1"),
]), "shooter-power-collect"))

ENEMIES = [
    # name, base speed, color, shoots (every s or None), zigzag, chance to shoot
    ("Enemy Drone", 3.0, "#F87171", None, False),
    ("Enemy Zigzag", 2.4, "#F5B040", None, True),
    ("Enemy Heavy", 1.3, "#F472B6", 1.5, False),
]
for name, speed, color, every, zigzag in ENEMIES:
    slug = name.lower().replace(" ", "-")
    E.append(entry(name, None, ev("Fly down", [on_start()], [
        n("unity.gameobject.destroy@1", delay=16),
        n("unity.transform.keep-moving@1", velocity=vec(0, sub(mul(var("level"), -0.3), speed))),
    ]), f"shooter-{slug}-move"))
    if zigzag:
        E.append(entry(name, None, ev("Zigzag", [on_start()], [
            n("tween.transform.move-by@1", offset=[0.9, 0, 0], duration=0.45, ease="out-sine"),
            while_(None, [n("tween.transform.move-by@1", offset=[-1.8, 0, 0], duration=0.9, ease="in-out-sine"),
                          n("tween.transform.move-by@1", offset=[1.8, 0, 0], duration=0.9, ease="in-out-sine")]),
        ]), f"shooter-{slug}-zigzag"))
    r = Refs()
    if every:
        E.append(entry(name, r, ev("Shoot", [on_start()], [
            wait(0.8),
            while_(None, [n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Enemy Shot.prefab"), offset=[0, -0.9, 0]),
                          sound(r.a("Audio/Enemy Shot.wav"), volume=0.6), wait(every)]),
        ]), f"shooter-{slug}-shoot"))
    else:
        E.append(entry(name, r, ev("Shoot sometimes", [on_start()], [
            while_(None, [wait(rnd(1.2, 2.6)),
                          iff([n("unity.random.chance@1", percent=30)], [
                              n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Enemy Shot.prefab"), offset=[0, -0.6, 0]),
                              sound(r.a("Audio/Enemy Shot.wav"), volume=0.5)])]),
        ]), f"shooter-{slug}-shoot"))
    r = Refs()
    E.append(entry(name, r, ev("Get hit", [on_enter()], [
        exit_if(cmp(var("hp", "local"), "le", 0)),
        exit_if(istrue(var("gameOver"))),
        iff([contains("Laser")], [
            n("unity.gameobject.destroy@1", target=TARGET),
            setv("hp", sub(var("hp", "local"), 1), "local"),
            sound(r.a("Audio/Hit.wav"), volume=0.7),
        ]),
        elif_([n("unity.gameobject.has-tag@1", target=TARGET, tag="Player")], [setv("hp", 0, "local")]),
        else_([n("core.control.stop@1")]),
        iff([cmp(var("hp", "local"), "gt", 0)], [
            set_color("#FFFFFF"), color_to(color, 0.15), n("core.control.stop@1"),
        ]),
        setv("score", add(var("score"), var("points", "local"))),
        n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Explosion.prefab")),
        sound(r.a("Audio/Explosion.wav"), volume=0.8, pitch=rnd(0.85, 1.1)),
        iff([n("unity.random.chance@1", percent=12)], [n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Power Up.prefab"))]),
        n("unity.gameobject.destroy@1"),
    ], reentry="parallel", limit=8), f"shooter-{slug}-hit"))

# ---------------------------------------------------------------- the ship
E.append(entry("Ship", None, ev("Fly", [on_start()], [
    n("input.move.with-input@1", speed=8, onScreen=True, margin=0.7),
]), "shooter-ship-fly"))
r = Refs()
FIRE = "<Keyboard>/space|<Gamepad>/buttonSouth"
E.append(entry("Ship", r, ev("Fire", [on_press(FIRE)], [
    while_([n("input.button.is-held@1", binding=FIRE)], [
        exit_if(istrue(var("gameOver"))),
        iff([cmp(var("power"), "ge", 1)], [
            n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Laser.prefab"), offset=[-0.42, 0.5, 0]),
            n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Laser.prefab"), offset=[0.42, 0.5, 0]),
        ]),
        else_([n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Laser.prefab"), offset=[0, 0.8, 0])]),
        sound(r.a("Audio/Laser.wav"), volume=0.5, pitch=rnd(0.95, 1.08)),
        wait(0.15),
    ]),
]), "shooter-ship-fire"))
r = Refs()
E.append(entry("Ship", r, ev("Get hit", [on_enter()], [
    exit_if(neg(contains("Enemy"))),
    exit_if(istrue(var("gameOver"))),
    iff([contains("Shot")], [n("unity.gameobject.destroy@1", target=TARGET)]),
    setv("lives", sub(var("lives"), 1)),
    sound(r.a("Audio/Hurt.wav")),
    iff([cmp(var("lives"), "le", 0)], [
        n("unity.gameobject.spawn@1", prefab=r.a("Prefabs/Explosion.prefab")),
        sound(r.a("Audio/Explosion.wav")),
        send("game-over", r.o("Game")),
        set_active(False, r.o("Ship Body")),
        n("core.control.stop@1"),
    ]),
    repeat(7, [set_active(False, r.o("Ship Body")), wait(0.08), set_active(True, r.o("Ship Body")), wait(0.08)]),
]), "shooter-ship-hit"))

# ---------------------------------------------------------------- background, spawner, game
for layer, seconds in (("Stars Near", 6), ("Stars Far", 14)):
    E.append(entry(layer, None, ev("Scroll", [on_start()], [
        while_(None, [n("tween.transform.move-to@1", position=[0, -12, 0], duration=seconds, ease="linear"),
                      n("tween.transform.move-to@1", position=[0, 0, 0], duration=0)]),
    ]), "shooter-" + layer.lower().replace(" ", "-")))

r = Refs()
def spawn_enemy(prefab, spread):
    return n("unity.gameobject.spawn@1", prefab=r.a(f"Prefabs/{prefab}.prefab"), offset=vec(rnd(-spread, spread), 0, 0))
E.append(entry("Spawner", r, ev("Waves", [on_start()], [
    wait(1.5),
    while_([not_over()], [
        repeat(6, [spawn_enemy("Enemy Drone", 8), wait(0.6)]),
        wait(0.8),
        repeat(3, [spawn_enemy("Enemy Zigzag", 6), wait(0.9)]),
        iff([n("unity.random.chance@1", percent=mul(var("level"), 25))], [spawn_enemy("Enemy Heavy", 5)]),
        wait(1.6),
    ]),
]), "shooter-waves"))

r = Refs()
E.append(entry("Game", r, ev("Start", [on_start()], [
    n("save.game.load@1", slot=3),
    setv("score", 0), setv("lives", 3), setv("level", 1), setv("power", 0), setv("gameOver", False),
    set_active(False, r.o("Game Over")),
    msg("Arrows or WASD to move · hold Space to fire", 4),
]), "shooter-start"))
E.append(entry("Game", None, ev("Level up", [on_start()], [
    while_([not_over()], [
        wait(20),
        exit_if(istrue(var("gameOver"))),
        setv("level", add(var("level"), 1)),
        msg(join("Level ", var("level"), "! Enemies are faster."), 2),
    ]),
]), "shooter-level-up"))
E.append(entry("Game", None, ev("Power runs out", [on_change("power")], [
    exit_if(cmp(param("value"), "lt", 1)),
    wait(8),
    setv("power", 0),
], reentry="restart"), "shooter-power-timer"))
r = Refs()
E.append(entry("Game", r, ev("Game over", [on_command("game-over")], [
    setv("gameOver", True),
    wait(1.2),
    iff([cmp(var("score"), "gt", var("hiScore"))], [setv("hiScore", var("score")), n("save.game.save@1", slot=3)]),
    set_text(join("Score ", var("score")), r.o("Final Score")),
    set_active(True, r.o("Game Over")),
    scale([1, 1, 1], 0.35, "out-back", target=r.o("Game Over")),
]), "shooter-game-over"))
E.append(entry("Game", None, ev("Play again", [on_press("<Keyboard>/enter|<Keyboard>/numpadEnter|<Gamepad>/start")], [
    exit_if(neg(istrue(var("gameOver")))),
    n("unity.scene.reload@1"),
]), "shooter-play-again"))

# ---------------------------------------------------------------- HUD
def hud(obj, var_name, text, eid):
    E.append(entry(obj, None, ev("Show " + var_name, [on_start(), on_change(var_name)], [set_text(text)]), eid))
hud("Score Label", "score", join("SCORE ", var("score")), "shooter-score-label")
hud("Hi Score Label", "hiScore", join("HI ", var("hiScore")), "shooter-hi-label")
hud("Lives Label", "lives", join("LIVES ", var("lives")), "shooter-lives-label")
hud("Level Label", "level", join("LEVEL ", var("level")), "shooter-level-label")
E.append(entry("Power Label", None, ev("Show power", [on_start(), on_change("power")], [
    iff([cmp(var("power"), "ge", 1)], [set_text("DOUBLE LASER")]), else_([set_text("")]),
]), "shooter-power-label"))

write_demo(sys.argv[1], E)
print(len(E), "events")
