# Changelog

## [0.2.0-preview.1] - Unreleased

- Removed: the The Night Watch game. The module demo stays.
- Movement Instructions (Move to, Move to position, Patrol, Wander, Flee) walk agents that are Strand Characters
  through the Character module, with their animations and turn speed, when that module is installed.
- Turn to face position (`behavior.move.face-position@1`): turn toward a point, such as where a noise came from.
- Behavior trees: Do in order (`behavior.tree.sequence@1`), Try in random order (`behavior.tree.random@1`),
  Do at the same time (`behavior.tree.parallel@1`), Invert, Finish with, Repeat until, Cooldown, Time limit
  and Only while (`behavior.tree.*`).
- Goals and plans: Plan and act (`behavior.plan.make@1`) with Goals and Actions, the Signals Current goal and
  Current plan, and beliefs (`behavior.belief.is@1`, `behavior.belief.set@1`) kept as the agent's local variables.
- Think every on Strand Agent, Think now (`behavior.agent.think@1`), and sub-behaviors: When told to run
  (`behavior.agent.on-run@1`) and Run behavior (`behavior.agent.run@1`). Events on a child object act for the
  nearest agent above them.
- The Strand Agent Inspector shows, while playing, the goal and the plan, the chain of nodes each run is in, and
  the blackboard (the agent's local variables).
- Module demo **Behavior** (Tools > Strand > Demos > Modules > Behavior): states, a tree, scores and a planner
  side by side.

## [0.1.0-preview.1] - 2026-12-11

First preview. Agents with states, sight, hearing, movement and decisions, written as Strand Events,
and the demo The Night Watch. See the [README](README.md).
