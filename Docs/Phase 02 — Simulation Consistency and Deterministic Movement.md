# Phase 02 — Simulation Consistency and Deterministic Movement

## Objective
Make simulation behavior consistent across frame rates and fully governed by the simulation clock, with ship movement as the first priority.

## Why this phase
Current behavior mixes frame-driven updates (`Time.deltaTime`) with clock-driven speed and pause state. This can cause drift and reduce determinism.

## Scope
- Ship travel
- Arrival and orbital slot transitions
- Pause/speed consistency across systems
- Deterministic simulation stepping and replayability foundations

## Features

### 1) Tick-driven ship movement
- Move ship travel progression from frame-based update loops to simulation tick processing.
- Represent travel as simulation state (origin, destination, progress, speed, ETA).
- Apply transform updates from simulation state (render interpolation allowed).

#### Travel progress and ETA
- Each route retains its authoritative origin and accumulates actual distance
  travelled. Retargeting creates a new route and resets this measurement.
- Progress is `travelled / (travelled + remaining)`, where remaining distance
  stops at the current target's arrival radius. Moving targets can reduce progress.
- Arrival eligibility reports 100% and zero remaining travel duration, not
  guaranteed orbital occupancy. A target moving away reopens travel normally.
- Estimated duration is `remaining / unitsPerSimulationMinute`; zero speed
  outside the arrival radius has no estimate. Target motion and insertion delays
  are deliberately excluded; this is not an interception prediction.
- The selected-ship HUD displays a progress bar, percentage, estimated simulation
  duration, and estimated simulation arrival timestamp. Both duration and date
  use minutes rounded up. Pause freezes simulation state; speed changes do not
  rescale simulation-duration estimates into real seconds.
- A compact panel is generated at runtime by the existing MainGame Canvas.
  Non-ship and cleared selections hide it; idle ships show no route estimates;
  pending insertion shows an unknown insertion time. Out-of-range timestamps
  and unavailable estimates display Unavailable rather than throwing.

### 2) Deterministic travel integration
- Advance authoritative travel state using simulation tick minutes only.
- Store ship speed in world units per simulation minute.
- Keep authoritative position separate from the rendered Transform.
- Keep visual smoothing separate from authoritative state.
- Use simulation-owned body centers for orbital departure and moving destinations.
- Refresh the destination center each tick and use simplified constant-speed
  pursuit; interception and velocity matching remain deferred to Phase 03.
- Orbital slot poses and body axial rotation are presentation-only, not travel inputs.

#### Speed configuration and migration
- Implement simulation-minute speed units during travel-state integration.
- Conversion belongs in configuration or a one-time migration, never in the
  per-tick movement loop.
- Preserve existing tuning using:
  `unitsPerSimulationMinute = legacyUnitsPerX1RealSecond / legacyBaseRate`.
- Example: at a legacy base rate of 60 simulation minutes per real second,
  a speed of 5 becomes approximately 0.0833333 units per simulation minute.
- Use the historical base rate when migrating, not the current game-speed
  multiplier. Once migrated, changing clock pacing must not change the distance
  traveled per simulation minute.
- Audit ship prefabs, prefab variants, and scene overrides before removing the
  legacy speed field. Renaming a serialized field alone does not convert values.
- Perform a manual configuration migration now. Defer a reusable migration
  framework until persistent saves or shared ship definitions require one.

#### Validation
- Verify migrated speed values preserve the intended x1 travel tuning.
- Verify equal tick inputs produce equal travel-state results.
- Verify arrival stops at the arrival-radius boundary.
- Verify retargeting starts from authoritative position, not rendered position.

### 3) Clock-authoritative speed + pause behavior
- Guarantee pause stops authoritative movement and system progression uniformly.
- Guarantee speed multipliers affect all simulation systems consistently.
- Visual rotation should respect pause and speed, but does not require identical
  angles across frame schedules or simulation-authoritative rotation state.

### 4) Robust arrival and reservation lifecycle
- Harden reservation-to-occupancy transitions for slot commits.
- Define deterministic handling for failures (placement failure, destroyed destination, cancellation).
- Ensure no leaked reservations/occupied slots on ship destruction.

### 5) Deterministic system execution policy
- Execute movement as a registered simulation system with explicit priority.
- Preserve deterministic order: clock -> scheduled events -> tick event -> systems.

### 6) Test expansion for consistency
- Add tests for:
  - Ship movement under pause and all speeds
  - Travel progress invariance across variable frame rates
  - Reservation/arrival edge cases and cleanup
  - Deterministic system ordering including movement

## Deliverables
- New/updated simulation system(s) for ship movement.
- Refactored movement flow with clock-authoritative progression.
- Integration updates to ship/factory/orbital slot lifecycle handling.
- Automated tests covering deterministic travel and lifecycle consistency.

## Acceptance Criteria
- Ship travel outcomes are identical for equal simulation inputs, regardless of frame rate.
- Paused state produces zero authoritative movement progression.
- Speed changes produce expected deterministic progression ratios.
- No reservation or occupancy leaks after cancel/destroy/failure paths.
- Added tests pass and cover critical movement + lifecycle paths.

## Out of Scope (this phase)
- Combat simulation
- AI strategy behavior
- UI polish beyond minimal debugging/validation visibility

## Dependencies
- `SimulationClockManager`
- `SimulationClock`
- `MovementManager` (refactor target)
- `Ship`
- `ShipFactory`
- `OrbitalSlotRegistry`

## Suggested Milestones
1. Introduce tick-driven movement system and wire registration.
2. Migrate ship travel state updates to simulation ticks.
3. Add deterministic arrival lifecycle handling.
4. Add and pass consistency test suite.
5. Verify pause/speed integration end-to-end.

## Risk Notes
- Refactor touches core gameplay flow; regression risk is moderate.
- Visual smoothness may temporarily degrade until interpolation pass is added.

## Current lifecycle and position-authority boundary

- `ShipTravelState` owns movement data and authoritative travel position. Its
  destination center is refreshed from body simulation state each tick. Reaching
  its arrival radius makes insertion eligible; it does not
  establish orbital occupancy.
- `ShipRoutePhase` selects lifecycle behavior: idle, travelling, or awaiting
  orbital insertion. `ArrivalAttemptResult` describes an insertion attempt;
  `LastTerminationReason` records route history, not ship-lifetime status.
- Insertion is first attempted in the simulation tick that reaches the arrival
  radius. Pending insertion reevaluates the current center and resumes pursuit
  if outside the arrival radius; otherwise it retries at most once per ship per tick.
  Processing retains reverse active-list order, including when factory arrival
  capacity is limited.
- `lastPosition` is a fallback snapshot retained after travel ends and refreshed
  at placement. Occupied ships depart from their body's simulation-owned center,
  not this cache or their visual slot. In-flight retargeting preserves travel position.
- Body simulation runs before ship movement. Orders require initialized body
  simulation state; missing state is not replaced with a presentation Transform.
- Orbital slot placement and body axial rotation remain presentation-only.
  Arrival radius is configured from body size when an order is accepted; visual
  position and rotation do not affect travel calculations. Direct pursuit may fail
  to catch a faster body; no rendezvous feasibility guarantee is provided.
- Reservation and occupancy handles are runtime capabilities bound to their
  issuing registry and ownership generation. They reject stale or wrong-registry
  operations, but are not a persistence or replay serialization format.

## Boundary with Phase 03 — Propulsion and Orbital Transfers

Phase 02 establishes deterministic travel infrastructure using simplified
movement. Physically modeled propulsion and orbital-transfer planning are
deferred to Phase 03.

### Preparation completed in Phase 02
- Authoritative travel position, orbital departure centers, and destination
  centers are independent of rendered positions and rotations. Slot placement
  remains deliberately visual-only.
- Orbital bodies expose simulation-owned positions at simulation timestamps.
- Pause and speed changes affect simulation progression consistently.
- Travel execution remains separate from commands and slot reservations.
- Simulation units and world-scale assumptions are documented.

### Deferred to Phase 03
- Velocity, thrust-based acceleration, and braking.
- Dry mass, fuel mass, and changing total mass.
- Fuel consumption and exhaust velocity/specific impulse.
- Choice of gravitational model and trajectory integration method.
- Transfer planning, maneuver execution, and moving-target rendezvous.
- Arrival velocity matching or orbital capture.
- Route feasibility, fuel estimates, and transfer previews.

Phase 02 completion does not require physically accurate orbital transfers.
Phase 03 begins by defining the intended realism and validating the propulsion
model before implementing transfer planning.