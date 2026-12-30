# Changelog

## [0.2.0-preview.1] - 2026-12-30

### Added
- Say: Expression, Gesture, Until (input, voice, gesture), Camera and Tag. Narrate: Until and Tag.
- Text markup: **bold**, *italic*, <color> and {variables} (local, else global; {{ and }} for braces).
- Choice: Timer with a timeout pick, unavailable options greyed out, Hide picked ones, Pick a lone
  option, Shuffle. Option: Show when, Repeat once, Tag.
- Random line (any, not twice in a row, each once), Bubble, Mark visited, Forget visited, Was visited,
  Dialogue style and When a line shows.
- Strand Dialogue Actor asset: name, color, portraits per expression, babble voice.
- Strand Speaker: actor, camera shot, gesture layer, bubble height.
- Strand Dialogue UI: four styles (classic, chat, pixel, neon), the history (H), voice and babble,
  gestures, bubbles over heads, the choice timer bar.
- The camera changes to a line's or a speaker's shot and back (with the Camera module).
- Visited tags, picked options and the style are saved (with the Save module).
- The Dialogue demo (Tools > Strand > Demos > Modules > Dialogue).

## [0.1.0-preview.1] - 2026-12-10

First preview. Conversations written as Strand Events, with choices and a dialogue box. See the [README](README.md).
