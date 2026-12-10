# Strand Dev Tools (Unity)

A small Editor-only package for maintainers. It is not part of `com.helixstudios.strand`.

Copy `com.helixstudios.strand.devtools` into a test project's `Packages/` folder. It adds
**Tools > Strand Dev**:

- **Capture Inspector / Game View / Scene View / Console / Hierarchy** saves a PNG of that window to
  `<project>/StrandCaptures/`. The window is read from its own back buffer, so apps on top of
  Unity are never captured.
- **Capture Focused Window in 3 s** captures whatever window has focus three seconds later, such as
  the node picker.
- **Capture Guide Window / Modules Window / Node Picker** do the same for Strand's windows.
- **Select Next Strand Event** cycles the selection through the Strand Events in the open scenes.
- **Demos**: open or rebuild the Basics, Trivia and Shooter demos (a modified demo scene is saved
  without asking; any other modified scene stops it).
- **Guide**: open a Guide page (home, glossary, a node, a topic, a lesson…), switch its language and
  scroll it.
- **Play / Stop** keep the game running while Unity is in the background, for this Play session only.
- **Press / Hold** hold keys through the Input module's `InputBinding.Simulated` (Press is 0.12 s);
  **Autopilot** holds Space and weaves left and right for the shooter.
- **Click** invokes a UI Button by object name (the Trivia answers and Play Again).
- **Log Demo State** logs the demo globals, panels and spawned copies; **Dump Console to File** writes
  the Console with stack traces to `Library/StrandInstall/console.txt`.

It uses internal Editor APIs through reflection, with a fallback to
`InternalEditorUtility.CaptureEditorWindow`. Delete the folder when you are done.
