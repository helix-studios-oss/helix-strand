# Strand Dev Tools (Unity)

A small Editor-only package for maintainers. It is not part of `com.helixstudios.strand`.

Copy `com.helixstudios.strand.devtools` into a test project's `Packages/` folder. It adds
**Tools > Strand Dev**:

- **Capture Inspector / Game View / Scene View / Console / Hierarchy** saves a PNG of that window to
  `<project>/StrandCaptures/`. The window is read from its own back buffer, so apps on top of
  Unity are never captured.
- **Capture Focused Window in 3 s** captures whatever window has focus three seconds later, such as
  the node picker.
- **Select Next Strand Event** cycles the selection through the Strand Events in the open scenes.

It uses internal Editor APIs through reflection, with a fallback to
`InternalEditorUtility.CaptureEditorWindow`. Delete the folder when you are done.
