#nullable enable
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Intermediate: Trivia Rush, an original five-round quiz with a timer, a score and a saved best
    /// score. Each question is an object with local variables that answers the "ask" command when the
    /// random pick is its id. Events: Editor/Demos/Data/quiz.json.
    /// </summary>
    internal static class DemoQuiz
    {
        const string Folder = DemoLayout.Root + "/2 Intermediate";
        const string Scene = DemoLayout.Scenes + "/2 Intermediate - Trivia Rush.unity";
        const int QuestionCount = 10;

        public static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = "quiz",
                Level = "intermediate",
                Icon = "message-circle-question",
                TitleEn = "Intermediate: Trivia Rush",
                TitleEs = "Intermedio: Trivia Rush",
                SummaryEn = "A five-round quiz with a timer, a score and a saved best score. Each question is an object that knows its text and its answer.",
                SummaryEs = "Un quiz de cinco rondas con timer, puntaje y mejor puntaje guardado. Cada pregunta es un objeto que sabe su texto y su respuesta.",
                ControlsEn = "Click an answer or press **1** to **4** · **Enter** plays again",
                ControlsEs = "Hacé click en una respuesta o apretá **1** a **4** · **Enter** juega de nuevo",
                ScenePath = Scene,
                Select = "Game",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "topic:recipe-quiz-question", "unity.ui.on-click@1", "unity.event.send-command@1", "unity.random.number@1",
                "core.control.wait-until@1", "core.control.else-if@1", "core.variables.on-change@1", "topic:reentry", "save.game.save@1",
            });
            foreach (var e in DemoData.Load("quiz.json")) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
#if STRAND_UGUI
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            var camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = StrandEditorStyles.Hex("#15131F");
            }

            b.Sound("Correct", DemoAudio.Chime());
            b.Sound("Wrong", DemoAudio.Locked());
            b.Sound("Click", DemoAudio.Click());
            b.Sound("Win", DemoAudio.Fanfare());
            b.Globals("Trivia Rush Globals",
                DemoBuilder.Number("round"), DemoBuilder.Number("score"), DemoBuilder.Number("best"), DemoBuilder.Number("pick"),
                DemoBuilder.Number("choice"), DemoBuilder.Number("correct"), DemoBuilder.Number("timeLeft", 10),
                DemoBuilder.Bool("shown"), DemoBuilder.Bool("answered"), DemoBuilder.Bool("gameOver"),
                DemoBuilder.Text("category"), DemoBuilder.Text("question"),
                DemoBuilder.Text("answer1"), DemoBuilder.Text("answer2"), DemoBuilder.Text("answer3"), DemoBuilder.Text("answer4"));

            new GameObject("Game");
            new GameObject("Timer");
            var questions = new GameObject("Questions");
            for (int i = 1; i <= QuestionCount; i++)
            {
                var q = new GameObject("Question " + i);
                q.transform.SetParent(questions.transform, false);
                DemoBuilder.Locals(q, DemoBuilder.Number("id", i), DemoBuilder.Bool("asked"));
            }

            var canvas = DemoUI.Canvas("Canvas").transform;
            DemoUI.EventSystem();
            DemoUI.Panel(DemoUI.Fill("Background", canvas), "#15131F");
            DemoUI.Panel(DemoUI.Rect("Header", canvas, new Vector2(0, 318), new Vector2(1280, 84)), "#1D1A2E");
            DemoUI.Label("Title", canvas, new Vector2(0, 318), new Vector2(600, 60), "TRIVIA RUSH", 36, "#A78BFA", bold: true);
            DemoUI.Label("Round Label", canvas, new Vector2(-460, 318), new Vector2(300, 40), "Question 1 / 5", 22, "#C9C6DA", TextAnchor.MiddleLeft);
            DemoUI.Label("Score Label", canvas, new Vector2(460, 318), new Vector2(300, 40), "Score 0", 24, "#FFFFFF", TextAnchor.MiddleRight, bold: true);

            var chip = DemoUI.Rect("Category Chip", canvas, new Vector2(0, 228), new Vector2(240, 42));
            DemoUI.Panel(chip, "#5B3FB0", DemoUI.Rounded);
            DemoUI.Text(DemoUI.Fill("Category Label", chip), "TRIVIA", 20, "#15131F", bold: true);

            var questionPanel = DemoUI.Rect("Question Panel", canvas, new Vector2(0, 125), new Vector2(1040, 150));
            DemoUI.Panel(questionPanel, "#24213A", DemoUI.Rounded);
            var questionText = DemoUI.Fill("Question Label", questionPanel);
            questionText.offsetMin = new Vector2(30, 10);
            questionText.offsetMax = new Vector2(-30, -10);
            DemoUI.Text(questionText, "Get ready…", 32, bold: true);

            // The timer: the Countdown Event lives on "Timer"; the bar is a fill that scales to 0.
            var timerBack = DemoUI.Rect("Timer Bar", canvas, new Vector2(-30, 25), new Vector2(980, 14));
            DemoUI.Panel(timerBack, "#2E2B45", DemoUI.Rounded);
            var fill = DemoUI.Fill("Timer Fill", timerBack);
            fill.pivot = new Vector2(0, 0.5f);
            DemoUI.Panel(fill, "#A78BFA", DemoUI.Rounded);
            DemoUI.Label("Time Label", canvas, new Vector2(500, 25), new Vector2(60, 32), "10", 22, "#C9C6DA", bold: true);

            var answers = DemoUI.Rect("Answers", canvas, new Vector2(0, -135), new Vector2(1040, 230)).transform;
            var positions = new[] { new Vector2(-262, 58), new Vector2(262, 58), new Vector2(-262, -58), new Vector2(262, -58) };
            for (int i = 1; i <= 4; i++)
            {
                var button = DemoUI.Button("Answer " + i, answers, positions[i - 1], new Vector2(508, 100), "#2B2D42", "", 24, $"Answer {i} Label");
                var label = (RectTransform)button.transform.Find($"Answer {i} Label");
                label.offsetMin = new Vector2(76, 6);
                label.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
                var key = DemoUI.Rect("Key", button.transform, Vector2.zero, new Vector2(44, 44));
                key.anchorMin = key.anchorMax = new Vector2(0, 0.5f);
                key.anchoredPosition = new Vector2(40, 0);
                DemoUI.Panel(key, "#3B3D5C", DemoUI.Circle);
                DemoUI.Text(DemoUI.Fill("Key Label", key), i.ToString(), 22, "#C9C6DA", bold: true);
                DemoBuilder.Locals(button.gameObject, DemoBuilder.Number("id", i));
            }
            DemoUI.Label("Feedback", canvas, new Vector2(0, -300), new Vector2(800, 56), "", 34, "#FFFFFF", bold: true);

            var results = DemoUI.Fill("Results", canvas);
            DemoUI.Panel(results, "#0B0A12F0");
            var card = DemoUI.Rect("Results Card", results, Vector2.zero, new Vector2(620, 420));
            DemoUI.Panel(card, "#221F36", DemoUI.Rounded);
            DemoUI.Label("Results Title", card, new Vector2(0, 140), new Vector2(560, 64), "Well played!", 46, "#A78BFA", bold: true);
            DemoUI.Label("Final Score", card, new Vector2(0, 55), new Vector2(560, 50), "Score: 0", 36, bold: true);
            DemoUI.Label("Best Score", card, new Vector2(0, 0), new Vector2(560, 40), "Best: 0", 24, "#C9C6DA");
            DemoUI.Button("Play Again", card, new Vector2(0, -110), new Vector2(320, 76), "#5B3FB0", "Play again (Enter)", 26);
            results.localScale = new Vector3(0.9f, 0.9f, 1f);

            var named = new Dictionary<string, GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) named[t.name] = t.gameObject;
            DemoData.Attach(DemoData.Load("quiz.json"), name => named.TryGetValue(name, out var go) ? go : null, Folder);
            results.gameObject.SetActive(false);

            b.SaveScene(scene, Scene);
            var game = named["Game"];
            Selection.activeGameObject = game;
            EditorGUIUtility.PingObject(game);
            Debug.Log("[Strand] Trivia demo created at " + Scene + ". Press Play and answer with the mouse or keys 1 to 4. Select Game, Timer, the answers or a question to read their Events.");
#else
            Debug.LogWarning("[Strand] The Trivia demo needs the Unity UI package (com.unity.ugui).");
#endif
        }
    }
}
