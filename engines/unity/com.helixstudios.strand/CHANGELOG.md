# Changelog

## [0.1.0-preview.2] - 2026-12-10

Fixes found by running the MVP in Unity 6.7 (6000.7.0f1) with Fast Enter Play Mode.

- Fixed a compile error on Unity 6.7: the Inspector no longer uses `Object.GetInstanceID()`.
- Static fields carry `NoAutoStaticsCleanup` on Unity 6.7 and newer, so the statics analyzer reports nothing. State still resets between Play sessions without a domain reload.
- In the Editor, node providers are found through `TypeCache` instead of scanning `AppDomain` assemblies.
- Inspector: the reentry setting is labelled "If already running" so it fits, and an Else's list is captioned "Do".

## [0.1.0-preview.1] - 2026-12-10

First MVP.

- Strand core (spec v0) with the `core` node catalog.
- Strand Event component, edited in a custom Inspector with Triggers, Instructions, Conditions and Signals.
- Unity nodes: key and physics Triggers; move, rotate, set active, set color and show message Instructions; key, active and tag Conditions; position and name Signals.
- Demo scene builder and tutorials (English and Spanish).
- The conformance suite runs in the Unity Test Runner.
