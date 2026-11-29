# Phase 03 — Propulsion and Orbital Transfers

## Status
Draft / Work in Progress

Scope, milestones, and acceptance criteria are provisional.
Refine this document after Phase 02 is complete.

## Objective
Build on the deterministic simulation foundation to introduce ship propulsion,
fuel constraints, and orbital-transfer planning.

Make travel decisions meaningful while keeping the flight model understandable,
testable, and appropriate for a space-strategy game.

## Relationship to Phase 02
Phase 02 establishes consistent simulation timing, authoritative travel state,
simulation-owned orbital motion, and reliable travel lifecycle handling.

Phase 03 replaces simplified travel with a propulsion-aware flight model.
Physically accurate transfers are not a prerequisite for completing Phase 02.

Before starting implementation, review Phase 02 outcomes and identify any
unfinished prerequisites. Do not silently carry unresolved correctness issues
into the new flight model.

## Prerequisites to Verify
- Ship state is independent of rendered Transforms.
- Orbital body state is available at simulation timestamps.
- Pause and speed behavior are consistent across authoritative systems.
- Departure, retargeting, cancellation, destruction, and arrival have defined
  lifecycle behavior.
- Reservations and occupancy do not leak on failure paths.
- Simulation units and world-scale assumptions are documented.
- Tests establish the Phase 02 baseline.

## Design Decisions Required

### Intended realism
Choose the initial flight model before implementing a transfer solver:

1. Simplified burn–coast–brake movement.
2. Two-body orbital transfers around a dominant gravitational body.
3. Multi-body trajectory planning.

The first two are initial candidates. Multi-body planning should normally be
deferred beyond this phase.

Decide whether transfers use instantaneous maneuver approximations, finite
burns, or an incremental progression from one to the other.

### Units and scale
- Define distance, time, mass, force, and fuel units.
- Define conversions between simulation units and rendered world scale.
- Keep clock pacing separate from physical parameters.
- Perform configuration conversions or migrations once, not per tick.
- Decide whether orbital body masses are gameplay values or physical quantities.
- Do not assume existing size-derived body mass is physically calibrated.

### Arrival definition
Choose what constitutes successful travel:
- Entering an arrival region.
- Matching a target's position and velocity.
- Entering a designated orbit.
- Completing a capture or docking maneuver.

Position alone is insufficient for physical rendezvous.

## Candidate Core Features

### 1) Propulsion and ship properties
- Authoritative position and velocity.
- Engine thrust and throttle.
- Acceleration derived from thrust divided by current mass.
- Dry mass, remaining fuel mass, and total mass.
- Fuel consumption related to thrust and effective exhaust velocity.
- Specific impulse or an equivalent explicitly defined propulsion parameter.
- Available velocity-change budget where appropriate.
- Defined behavior for depleted fuel and disabled propulsion.

Treat "engine efficiency" as a parameter requiring a precise definition, not
an independent multiplier that duplicates other propulsion properties.

Decide whether cargo and payload affect mass in the initial implementation.

### 2) Deterministic flight execution
- Apply propulsion through the simulation pipeline.
- Separate authoritative dynamics from visual position and orientation.
- Introduce gravitational acceleration if required by the selected flight model.
- Select an integration method appropriate to the intended accuracy.
- Use deterministic substeps if simulation ticks are too coarse.
- Define reference frames and transitions between them, if needed.
- Test numerical accuracy separately from repeatability.

Fixed ticks alone do not guarantee an accurate orbital trajectory or
cross-platform bitwise determinism.

### 3) Transfer planning
- Produce executable transfer plans rather than decorative path curves.
- Represent departure timing, maneuver sequence, and expected arrival.
- Estimate duration, fuel use, and velocity-change requirements.
- Reject infeasible routes with explicit reasons.
- Start with one validated transfer scenario.
- Extend to moving destinations after propulsion and execution are validated.
- Define how finite-burn execution relates to any idealized planning model.
- Preserve deterministic ordering and explicit inputs to planning.

### 4) Rendezvous and orbital capture
- Predict the destination's state at arrival time.
- Account for relative velocity.
- Execute braking, rendezvous, or capture as required.
- Integrate successful arrival with orbital slot occupancy.
- Distinguish arrival-region entry from completed travel.

### 5) Replanning and failure handling
- Define behavior when orders change during a maneuver.
- Handle destination destruction and unavailable arrival capacity.
- Handle insufficient fuel and unreachable destinations.
- Define whether cancellation means coasting, braking, or another maneuver.
- Ensure rejected replacement plans preserve the existing valid plan.
- Review when arrival reservations should be acquired for long journeys.

## Supporting Feature Candidates
These may support the core flight model, but are not automatically committed.

### Travel information and command feedback
- Accepted/rejected order feedback with reasons.
- Travel ETA, fuel requirement, and current maneuver.
- Orbital capacity and reservation status.
- Transfer previews based on planned trajectories.
- Display uncertainty or invalidated estimates when appropriate.

### Rendering and camera usability
- Complete interpolation work if not finished in Phase 02.
- Ensure rendering never feeds back into authoritative simulation.
- Reconcile path visualization with actual transfer execution.
- Optional camera-follow mode rather than forced follow on selection.
- Complete outstanding camera controls where useful for testing transfers.
- Keep zoom behavior within zoom strategy classes.

### Ship configuration
- Consider shared ship and engine definitions once multiple variants exist.
- Validate compatible units and property ranges.
- Introduce versioned configuration migration when necessary.
- Keep a simple reference ship for repeatable test scenarios.

### Diagnostics and performance
- Record simulation inputs and maneuver events for debugging.
- Expose flight-state and trajectory diagnostics.
- Profile representative fleet sizes before adding complex solvers or
  optimization systems.
- Consider prediction caching only after profiling.

## Broader Follow-up Backlog
Previously discussed features retained for future scoping.
These should not expand Phase 03 without an explicit decision.

### Fleet control
- Drag selection and multi-selection.
- Control groups and fleet lists.
- Queued orders and stop/cancel commands.
- Fleet-level travel coordination.

### Economy and logistics
- Resource extraction, cargo transport, and timed ship production.
- Construction costs and fuel supply/refueling.
- Automated transport routes and supply priorities.
- Orbital stations, shipyards, and capacity upgrades.
- A small objective-driven single-system scenario.

### Persistence and reproducibility
- Save/load with stable world identifiers.
- Persist clock state, orders, maneuvers, and scheduled work.
- Seeded procedural generation.
- Replay foundations and configuration/save migrations.

### Exploration and expansion
- Sensors, scouting, and hidden resource information.
- Research and ship upgrades.
- Rival factions and AI.
- Combat and differentiated ship roles.
- Multiple star systems.

## Suggested Learning Milestones
Implement and review one small step at a time.

1. Review Phase 02 results and agree on a minimal Phase 03 scope.
2. Define units, realism, and a reference ship.
3. Test thrust, velocity changes, mass, and fuel in isolation.
4. Implement and validate deterministic flight execution.
5. Validate a simple transfer to a stationary target.
6. Introduce the selected orbital/gravitational model and moving-target transfer.
7. Validate rendezvous or capture and reservation integration.
8. Add minimal route previews and feasibility feedback.
9. Review accuracy, performance, and deferred work.

Milestones may be reordered to match the chosen flight model.

## Provisional Acceptance Criteria
Confirm numerical tolerances and scenario boundaries during scoping.

- Equal initial state and ordered simulation inputs produce repeatable results
  within the agreed execution environment.
- Pause produces no authoritative flight or fuel progression.
- Game speed changes pacing without changing physical behavior per unit of
  simulation time.
- Thrust, fuel consumption, and changing mass follow the selected model.
- Fuel remains non-negative and exhaustion has defined behavior.
- At least one reference transfer executes successfully.
- Arrival satisfies the selected position and velocity requirements.
- Predicted and executed transfer outcomes agree within documented tolerances.
- Failure, cancellation, and replanning preserve lifecycle invariants.
- Numerical convergence tests support the selected integration step size.
- Rendering does not affect authoritative outcomes.

## Scope Controls
Unless explicitly approved during refinement:
- Defer multi-body trajectory optimization.
- Defer multiplayer determinism guarantees.
- Defer advanced autonomous fleet strategy.
- Defer a complete economy, combat system, and multi-system campaign.
- Avoid speculative abstractions before a second implementation requires them.

## Risks
- Orbital physics may conflict with existing world scale and gameplay pacing.
- Idealized transfers may not be feasible with finite thrust.
- Coarse simulation ticks may require smaller internal integration steps.
- Prediction and trajectory rendering may become expensive at fleet scale.
- Long travel times may change reservation policy and player expectations.
- Added physical realism may reduce usability without good command feedback.

## Refinement Checklist After Phase 02
- Record Phase 02 completion date, outcomes, tests, and remaining risks.
- Select the flight model and initial transfer scenario.
- Separate committed features from supporting candidates and later backlog.
- Define required ship properties and units.
- Set numerical tolerances and performance targets.
- Confirm lifecycle and reservation policies.
- Select the minimum UI needed to understand and validate travel.
- Break committed milestones into small implementation tasks.
- Update the roadmap index without assigning an unsupported delivery date.