# Audio module

Plays sounds and music by **channel**, with volumes and fades. Node ids start with `audio.`.

Channels: **sfx** (effects), **ambient**, **voice**, **ui** and **music**, plus **master** for all of
them. Volumes multiply: a sound at 0.5 on a channel at 0.5 with master at 1 plays at 0.25.

## Instructions

| Node | Use it for | Notes |
|---|---|---|
| **Play sound** | One-shot clips: hits, pickups, clicks, footsteps, lines of voice | `channel`, `volume`, `pitch`; **in 3D** plays at the `at` object so it fades with distance; **and wait** waits for the end |
| **Play music** | Background music | Crossfades from the current track (`fade` seconds). Playing the track already on does nothing, so it is safe to call from several places |
| **Stop music** | Silence, before a cutscene | With a fade |
| **Set volume** | Options menus, ducking music during dialogue | 0 to 1, per channel or master |
| **Stop sounds** | Cut a channel (all voices when skipping a dialogue) | With an optional fade |

| **Play ambient** | Wind, rain, a room tone, a fire | Loops on the ambient channel with a fade in; in 3D at the `at` object up to `range` meters. The same clip twice plays once |
| **Stop ambient** | Leaving a zone | One clip, or all ambient loops, with a fade |
| **Play voice** | Lines of dialogue and barks | On the voice channel, one line per **speaker**: a new line cuts the old one. **and wait** waits for the end |
| **Fade channel volume** | Ducking music while someone speaks | Eases a channel's volume over some seconds |
| **Change mixer snapshot** | A muffled sound under water, a pause menu | Moves to an Audio Mixer Snapshot over some seconds |

To send each channel through an **Audio Mixer**, add **Strand Audio Mixer Routing** (Add Component
> Strand > Audio Mixer Routing) and pick a Mixer Group per channel.

## Condition

**Music is playing**: true while music plays; choose a clip to ask about a specific track.

## Tips

- Sounds come from a small pool, so many quick sounds do not create objects every time.
- For an options menu, keep the volume in a **global variable** and apply it with **On variable
  change** → **Set volume** (guide, recipe 10.8). It is then saved with the game.
- Use **Run in parallel** reentry for Events that only play a sound, such as footsteps.
