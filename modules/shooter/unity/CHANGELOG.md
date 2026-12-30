# Changelog

## [Unreleased]

### Added

- Guided tours in the Guide for the Shooter and Shooting Range demos.
- The Shooter demo's id is now `shooter-module`: `shooter` is Nebula Run, the base package's Advanced demo, which it hid.
- Sights on Strand Gun: down the sights, scope, laser and grenade arc, each with its own zoom,
  camera distance and spread. Switch sight, Sight, When it changes sight.
- Lean out of cover (Q/E, d-pad left/right) and the Lean Instruction; the camera and the upper body follow.
- Streams, spin-up barrels, toggle guns, pierce, homing, fuses, projectile drag and wind
  (Set wind, Wind strength). Hold the trigger for turrets and enemies.
- Is aiming, Is jammed and When it jams.
- Strand Surface and Surface Type: per-material impacts; When a shot hits gets a `surface` arg.
- Strand Turret.
- Aim modes Mouse and Side for top-down and side views, and Set gun aim; the cursor stays free while
  a gun aims at it.
- The Shooter demo scene.

### Fixed

- Holding the trigger of a semi-automatic gun no longer fires it again after the hands come back up.
- The *Fall High* and *Land Hard* states of an Animator count as being in the air, like *Fall* and *Land*.

## [0.1.0-preview.1] - 2026-12-11

First preview. Guns with ammo, reloading, spread and pellets, hitscan and flying bullets with
blasts, player aiming with the camera or the mouse, and Triggers for shots, hits, reloads and empty
guns. See the [README](README.md).
