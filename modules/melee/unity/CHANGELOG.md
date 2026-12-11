# Changelog

## [Unreleased]

### Fixed
- The editor assembly did not reference Stats, so the Melee inspector failed to compile (CS0234)
  and Unity kept the previous scripts.
- Arena Trial: a wave ends when every enemy of it is down. An enemy killed early (the gate is open
  during wave 1) left the second wave waiting forever.

## [0.1.0-preview.1] - 2026-12-11

First preview. Attacks with wind-up, strike and recovery, combos, blocks and parries, staggers that
interrupt attacks, reach and angle checks, player buttons, and a weapon and shield that move without
animations. The combat demo Arena Trial (with Character, Shooter and Behavior). See the
[README](README.md).
