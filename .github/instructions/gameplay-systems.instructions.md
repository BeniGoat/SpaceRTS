---
applyTo: "Assets/Scripts/**/*.cs"
---

# Gameplay and Simulation Guidelines

## Purpose and Evolution
This document records the game's current gameplay design, simulation architecture and the reasons behind important project-specific decisions. It complements the general coding, architecture and testing instructions rather than repeating them.

- Maintain this document alongside changes that introduce, modify or explicitly remove gameplay features or alter their architectural contracts.
- Describe implemented game concepts, player commands, system relationships and gameplay constraints based on verified code and agreed design decisions, not conventions assumed from other Unity games.
- For new or substantially changed mechanics, record their gameplay purpose, authoritative state owner, time semantics, interactions with existing systems and presentation boundary. Reference the relevant implementations where useful.
- Explain the gameplay rationale behind important constraints so future changes preserve their intent rather than merely their wording.
- Distinguish current implemented behavior from approved but unimplemented design and unresolved questions; do not present proposed features or infrastructure as existing functionality.
- Revise or remove obsolete guidance when an explicitly requested design change supersedes it, checking related sections for conflicting assumptions. Existing architecture is the current baseline, not a prohibition on intentional evolution.
- Keep this document focused on the current game and durable architectural decisions, not an exhaustive API inventory, development changelog or speculative roadmap.

## Simulation Architecture
- Treat SpaceRTS as a simulation-driven strategy game, not a conventional frame-driven Unity game.
- Unity components bridge input, lifecycle and presentation.
- Advance gameplay through the existing simulation clock, scheduled event queue and registered simulation systems; do not introduce parallel clocks, schedulers or gameplay loops.
- Unity frame callbacks may feed the clock or update presentation, but must not independently advance authoritative gameplay through `Update`, `FixedUpdate`, coroutines, animation callbacks or physics callbacks.
- Preserve the existing tick pipeline: advance the clock, execute due scheduled events, publish `SimulationTickEvent`, then execute registered simulation systems.
- Preserve deterministic system ordering by priority and registration order. Orbital body simulation executes before movement.
- Preserve scheduled event ordering by due simulation time and insertion sequence.
- Given the same initial state and ordered inputs, simulation outcomes must not depend on rendering frame rate, scene traversal order or presentation availability.
- Avoid wall-clock time, uncontrolled randomness and unordered iteration where they affect gameplay outcomes. Make randomness explicitly seeded and owned when required.

## Time Management
- Use `ISimulationClock` and `SimulationCalendar` as the authoritative sources of gameplay time.
- Express gameplay durations and deadlines in simulation units. Use descriptive names that distinguish simulation minutes from real-world seconds.
- Preserve fixed simulation-minute ticks. Game speed changes the amount of simulation work accumulated, not the duration of each tick.
- Keep real-time conversion at the Unity clock bridge, which currently supplies `Time.unscaledDeltaTime`.
- Do not use `Time.deltaTime`, `Time.time`, `Time.timeScale`, `WaitForSeconds` or real-time delays to determine authoritative gameplay progress.
- Schedule gameplay deadlines through the existing simulation event queue rather than Unity timers or coroutines.
- Pausing stops simulation-time accumulation and tick processing. Presentation and input may continue where appropriate.
- Preserve pending simulation work when the per-advance tick limit is reached. Do not silently discard backlog or skip ticks to improve frame rate.
- Preserve explicit fail-safe handling for excessive pending work; do not replace it with silent time clamping.
- Do not multiply gameplay rates by game speed inside simulation systems; the clock already applies the speed multiplier.
- Derive displayed dates and durations from simulation time rather than the machine's current date or local time zone.

## Game State
- Give each piece of authoritative mutable state one explicit owner.
- Distinguish shared configuration, runtime simulation state and derived presentation state.
- Route gameplay changes through the owning system's commands or explicit transitions, not arbitrary UI or view property writes.
- Views observe simulation state and submit gameplay requests to its owning systems; they must not directly modify authoritative state.
- Do not infer authoritative positions, travel progress or completion from `Transform`, `Rigidbody`, animation or interpolation, or write interpolated presentation values back into simulation state.
- Ship travel originates at the simulation-owned center of its current body, not its visual orbital slot.
- Treat orbital slot poses and system-body axial rotation as presentation. Do not add simulation-authoritative slot poses or axial rotation state unless explicitly required by gameplay.
- Distinguish slot occupancy or arrival-placement rules from visual slot geometry; preserve existing gameplay constraints.
- Orbital motion and orbital slot layout follow the right-hand rule.
- Simulation outcomes must not depend on camera mode, selection, visibility or whether a view is enabled.
- Do not silently remove existing state transitions, arrival handling or route termination behavior.

## Camera Presentation
- `CameraManager` owns a presentation-only focus at its rig root on the world X-Z plane, bounded by the exact generated system extent as a circle centered at world origin. Camera position itself may lie outside that circle.
- Pitch orbits the child camera around this focus with signed elevation limits of -80 to +80 degrees; yaw uses world up. Pan and target following move the bounded plane focus, not an independent camera aim point.
- Retain the focus when crossing horizontal elevation: the center ray then lies in the plane and has no unique intersection. Away from horizontal, the focus remains the forward center-view intersection.
- Keep zoom behavior in zoom strategies; perspective zoom preserves the current orbit direction and orthographic zoom changes view size without moving the focus.

## Selection and Ship Building
- `SelectionManager` exposes selection operations through `ISelectionService` and publishes `SelectionChangedEvent`; consumers do not require its concrete service registration.
- `ISelectionService.CurrentSelection` is a read-only snapshot owned by `SelectionManager`; views use it to initialize or recover after re-enabling, then observe selection events rather than owning selection state.
- `ShipSpawner` owns its `SelectionBodyResolver` locally because body resolution is a stateless collaborator used by the spawner, not a shared gameplay service.
- Preserve the ship-build event boundary: the spawner creates the ship and publishes `ShipBuiltEvent`, while `ShipBuildSelectionHandler` requests selection through `ISelectionService`.

## Extensibility
- Inspect existing simulation systems, state models and scheduling mechanisms before adding new functionality.
- Extend the existing `ISimulationSystem` pipeline for tick-driven mechanics and reuse scheduled events for simulation-time deadlines.
- Define each new mechanic's state owner, time units, execution order and presentation boundary explicitly.
- Use `SimulationPriorities` for meaningful ordering requirements rather than unexplained priority values.
- Prefer focused systems with explicit dependencies over expanding Unity managers with unrelated gameplay responsibilities.
- Keep simulation logic testable without a running Unity scene wherever practical.
- Add tests under `Assets/Scripts/Tests` in the matching domain namespace, such as `SpaceRTS.Tests.Simulation`.
- Test relevant pause/resume, speed changes, multi-tick advances, backlog retention, same-time event ordering and state transitions.
- Verify that equivalent processed ticks and ordered commands produce equivalent outcomes across different frame-time partitions.
- Do not assume replay, persistence or networking infrastructure already exists. Consider their implications without introducing speculative frameworks.
- Treat changes to tick ordering, time semantics or state ownership as architectural changes requiring explicit explanation and focused regression tests.