# Changelog

## [0.1.0-preview.1] - 2026-12-30

First version. Needs Strand 0.8 and Strand Character 0.3.

- A demo and its guided tour.
- **Strand Locomotion**, next to a Strand Character, set up in the Inspector in sections: **Gaits**
  (walk, run and sprint with top speeds forwards, sideways and backwards, standing, crouched and prone),
  **Rotation** (face where it goes or where the camera looks, with a toggle button), **Aiming** (a
  held button: faces the view, no sprint, a yaw limit), **Overlays** and **Animator Parameters**
  (gait, rotation mode, aiming, overlay, view yaw, aim pitch).
- **Locomotion Overlay** asset (Assets > Create > Strand > Locomotion Overlay): a pose laid over the
  legs region by region (head, arms, hands, spine), from a clip and from hand targets solved with IK,
  with a prop in the hand or on the body and an aimed pose; *no sprint* and *walk only* rules.
- Nodes: Set gait, Set rotation mode, Aim, Set overlay, Next overlay; Gait is, Rotation mode is, Is
  aiming, Overlay is; Gait, Overlay; When the gait changes, When it aims, When the overlay changes.
