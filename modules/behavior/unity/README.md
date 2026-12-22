# Strand Behavior

Agents with states, sight, hearing, movement and decisions, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.6.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/maxshdev/helix-strand.git?path=/modules/behavior/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **States**: Change state, Go back, and the Triggers *When a state starts*, *When a state ends* and
  *While in state*. Leaving a state stops the runs it started, so each state is just the Events that
  listen to it: no state graph to draw.
- **Senses**: Can see (range, field of view, line of sight), Is near, Distance, Last seen and Last
  heard positions, Make a noise, and the Triggers *When it sees*, *When it loses sight* and *When it
  hears*.
- **Movement**: Move to an object or a point, Flee, Patrol a route, Wander, Face, Stop. With a NavMesh
  Agent it uses the navigation mesh (needs the AI Navigation module); otherwise a Character
  Controller, a Rigidbody or the transform.
- **Decisions**: *Do the best option* scores Options and runs the best one; *Try in order* runs its
  Instructions until one works.
- **Behavior trees**: *Do in order* (stops at the first step that fails), *Try in random order*,
  *Do at the same time* (parallel branches, until all or the first finish), and the decorators
  *Invert*, *Finish with*, *Repeat until*, *Cooldown*, *Time limit* and *Only while*, which stops a
  long action the moment its Conditions turn false.
- **Goals and plans** (GOAP): *Plan and act* picks the most wanted Goal and the cheapest chain of
  Actions (needs, gives, cost) from the agent's beliefs, acts it out and plans again when the world
  changes. *Believes* and *Set belief* read and write beliefs, which are the agent's local variables.
- **Thinking and sub-behaviors**: *Think every* on Strand Agent sets how often "While in state" runs
  (every frame, every few seconds, or only with *Think now*); *Run behavior* calls a routine kept in
  its own Event (*When told to run*) and waits for it. Events on a child object act for the agent
  above it.
- **Strand Agent** (senses, start state, think rate, a state label and the sight cone in the Scene
  view; while playing its Inspector shows the goal, the plan, the chain of nodes each run is in, and
  the blackboard) and **Strand Route** (patrol stops drawn as a path).
- Demo: **Tools > Strand > Demos > Behavior: The Night Watch**. A guard patrols a courtyard at night,
  hears your whistle, chases you when it sees you and searches where it lost you; hens run from you.
  Take the idol and get out.
- Module demo: **Tools > Strand > Demos > Modules > Behavior**. Four agents, one per style: a guard
  with states, a courier with a behavior tree, a villager with scores and a builder that plans how
  to keep its fire lit. Stand by the tree and it finds another way to get wood.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `behavior.state.set@1`, `behavior.state.on-enter@1`, `behavior.sense.on-see@1`, `behavior.move.patrol@1`,
`behavior.tree.only-while@1` and `behavior.plan.make@1`.

## Spec

The rules every engine follows and the node list: [`spec/behavior-v0.md`](../spec/behavior-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
