import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from demo_common import *

QUESTIONS = [
  ("Science", "#38BDF8", "What gas do plants take in from the air to make food?", ["Oxygen", "Carbon dioxide", "Helium", "Nitrogen"], 2),
  ("Geography", "#4ADE80", "Which is the largest ocean on Earth?", ["Atlantic", "Indian", "Arctic", "Pacific"], 4),
  ("Space", "#A78BFA", "Which planet is the largest in the Solar System?", ["Saturn", "Jupiter", "Neptune", "Earth"], 2),
  ("Nature", "#F5B040", "How many legs does a spider have?", ["Six", "Eight", "Ten", "Twelve"], 2),
  ("Games", "#F472B6", "In game development, what does FPS usually measure?", ["Frames per second", "Files per save", "Fonts per screen", "Fights per stage"], 1),
  ("Science", "#38BDF8", "At sea level, water boils at…", ["80 °C", "90 °C", "100 °C", "120 °C"], 3),
  ("Geography", "#4ADE80", "Which river carries the most water in the world?", ["Nile", "Amazon", "Danube", "Mississippi"], 2),
  ("Space", "#A78BFA", "What is the closest star to Earth?", ["Sirius", "Polaris", "Proxima Centauri", "The Sun"], 4),
  ("Nature", "#F5B040", "Which of these animals is a mammal?", ["Shark", "Dolphin", "Octopus", "Salmon"], 2),
  ("Games", "#F472B6", "What does a tween do in a game?", ["Changes a value smoothly over time", "Saves the game", "Plays music", "Loads a scene"], 1),
]
ROUNDS = 5
NEUTRAL = "#2B2D42"
E = []

# ---- Game: the round loop
r = Refs()
E.append(entry("Game", r, ev("Play the quiz", [on_start()], [
    n("save.game.load@1", slot=2),
    setv("score", 0), setv("round", 0), setv("answered", False), setv("gameOver", False),
    set_active(False, r.o("Results")),
    frames(1),
    repeat(ROUNDS, [
        setv("round", add(var("round"), 1)),
        setv("shown", False),
        while_([neg(istrue(var("shown")))], [
            setv("pick", rnd(1, len(QUESTIONS), whole=True)),
            send("ask", r.o("Questions"), children=True),
        ]),
        setv("choice", 0), setv("answered", False),
        set_text("", r.o("Feedback")),
        send("new-question", r.o("Answers"), children=True),
        send("start", r.o("Timer")),
        wait_until(istrue(var("answered"))),
        send("stop", r.o("Timer")),
        iff([cmp(var("choice"), "eq", var("correct"))], [
            setv("score", add(var("score"), add(100, mul(var("timeLeft"), 10)))),
            set_text("Correct!", r.o("Feedback")), set_color("#4ADE80", r.o("Feedback")),
            sound(r.a("Audio/Correct.wav"), "ui"),
        ]),
        elif_([cmp(var("choice"), "eq", -1)], [
            set_text("Time's up!", r.o("Feedback")), set_color("#F5B040", r.o("Feedback")),
            sound(r.a("Audio/Wrong.wav"), "ui"),
        ]),
        else_([
            set_text("Not quite!", r.o("Feedback")), set_color("#F87171", r.o("Feedback")),
            sound(r.a("Audio/Wrong.wav"), "ui"),
        ]),
        send("reveal", r.o("Answers"), children=True),
        wait(2),
    ]),
    setv("gameOver", True),
    iff([cmp(var("score"), "gt", var("best"))], [setv("best", var("score")), n("save.game.save@1", slot=2)]),
    set_text(join("Score: ", var("score")), r.o("Final Score")),
    set_text(join("Best: ", var("best")), r.o("Best Score")),
    set_active(True, r.o("Results")),
    scale([1, 1, 1], 0.35, "out-back", target=r.o("Results")),
    sound(r.a("Audio/Win.wav"), "ui"),
]), "quiz-play"))

# ---- Timer
r = Refs()
E.append(entry("Timer", r, ev("Countdown", [on_command("start"), on_command("stop")], [
    stop_tweens(r.o("Timer Fill")),
    exit_if(istrue(var("answered"))),
    setv("timeLeft", 10),
    scale([1, 1, 1], 0.15, target=r.o("Timer Fill")),
    scale([0, 1, 1], 10, "linear", "continue", target=r.o("Timer Fill")),
    while_([cmp(var("timeLeft"), "gt", 0)], [
        wait(1),
        setv("timeLeft", sub(var("timeLeft"), 1)),
    ]),
    setv("choice", -1), setv("answered", True),
], reentry="restart"), "quiz-timer"))

# ---- Labels that follow variables
def label(obj, var_name, text, eid, start=True, name=None):
    E.append(entry(obj, None, ev(name or ("Show " + var_name), ([on_start()] if start else []) + [on_change(var_name)], [set_text(text)]), eid))
label("Round Label", "round", join("Question ", var("round"), " / " + str(ROUNDS)), "quiz-round-label", start=False)
label("Score Label", "score", join("Score ", var("score")), "quiz-score-label")
label("Time Label", "timeLeft", param("value"), "quiz-time-label", start=False)
label("Category Label", "category", param("value"), "quiz-category-label", start=False)
label("Question Label", "question", param("value"), "quiz-question-label", start=False)

# ---- Answer buttons
for i in range(1, 5):
    r = Refs()
    E.append(entry(f"Answer {i}", r, ev("Choose", [n("unity.ui.on-click@1"), on_press(f"<Keyboard>/{i}|<Keyboard>/numpad{i}")], [
        exit_if(istrue(var("answered"))),
        exit_if(istrue(var("gameOver"))),
        setv("choice", var("id", "local")),
        setv("answered", True),
        sound(r.a("Audio/Click.wav"), "ui"),
        scale([0.94, 0.94, 1], 0.06, "out-quad"),
        scale([1, 1, 1], 0.12, "out-back"),
    ]), f"quiz-answer-{i}-choose"))
    E.append(entry(f"Answer {i}", None, ev("New question", [on_command("new-question")], [
        stop_tweens(),
        set_color(NEUTRAL),
        scale([0.9, 0.9, 1], 0.01),
        scale([1, 1, 1], 0.25, "out-back"),
    ]), f"quiz-answer-{i}-new"))
    E.append(entry(f"Answer {i}", None, ev("Reveal", [on_command("reveal")], [
        iff([cmp(var("id", "local"), "eq", var("correct"))], [color_to("#22C55E", 0.2), scale([1.04, 1.04, 1], 0.15, "out-back")]),
        elif_([cmp(var("id", "local"), "eq", var("choice"))], [color_to("#EF4444", 0.2)]),
        else_([color_to("#1E1F2E", 0.2)]),
    ]), f"quiz-answer-{i}-reveal"))
    label(f"Answer {i} Label", f"answer{i}", param("value"), f"quiz-answer-{i}-label", start=False, name="Show answer")

# ---- Questions
for k, (cat, color, q, answers, correct) in enumerate(QUESTIONS, 1):
    r = Refs()
    E.append(entry(f"Question {k}", r, ev("Ask", [on_command("ask")], [
        exit_if(n("core.compare.number@1", a=var("id", "local"), op="ne", b=var("pick"))),
        exit_if(istrue(var("asked", "local"))),
        setv("asked", True, "local"),
        setv("shown", True),
        setv("category", cat.upper()),
        set_color(color, r.o("Category Chip")),
        setv("question", q),
        setv("answer1", answers[0]), setv("answer2", answers[1]), setv("answer3", answers[2]), setv("answer4", answers[3]),
        setv("correct", correct),
    ]), f"quiz-question-{k}"))

# ---- Play again
E.append(entry("Play Again", None, ev("Play again", [n("unity.ui.on-click@1"), on_press("<Keyboard>/enter|<Keyboard>/numpadEnter")],
    [exit_if(neg(istrue(var("gameOver")))), n("unity.scene.reload@1")]), "quiz-play-again"))

write_demo(sys.argv[1], E)
print(len(E), "events")
