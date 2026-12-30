# Changelog

## [0.2.0-preview.1] - Unreleased

### Removed

- The Mushroom Gate game. The module demo stays.

### Added

- Task trees: a task's *Parent* makes it a step of an earlier task; *Subtasks* sets how its steps open.
- Two more orders: **Any** (the first task completed is enough) and **Manual** (only an Event completes it).
- Hidden quests and hidden tasks (shown once done; the journal counts the ones left), colors and icons.
- A task's *Variable*: its progress follows a global number variable while it is active.
- **Strand Quest Point** with a **compass**, **screen markers** and a **minimap**, which appear by themselves.
- Journal tabs (Active, Done, Failed, All), the task tree, and *Track only this*.
- Nodes: Set task progress, Restart task, Show point of interest, Quest is tracked, Task title,
  Quest count and When a quest is tracked. Track quest can show only one quest.
- The **Modules > Quests** demo and the guide topic *Task trees, markers and the journal*.

### Changed

- Completing a task leaves its unfinished subtasks; failing a required one fails its parent.
- The journal window is opaque, so the tracker no longer shows through it.

## [0.1.0-preview.1] - 2026-12-10

First preview. Quests with tasks, an on-screen tracker and a journal. See the [README](README.md).
