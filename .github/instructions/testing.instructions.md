---
applyTo: "Assets/Scripts/Tests/**/*.cs"
---

# Testing and Debugging Guidelines

## Test Organization
- Organize tests by domain under `Assets/Scripts/Tests`, using matching namespaces such as `SpaceRTS.Tests.Simulation` and `SpaceRTS.Tests.UI`.
- Use the existing NUnit framework and `SpaceRTS.Tests.EditMode` assembly for tests that do not require Play Mode.
- Use Play Mode tests only when actual Unity lifecycle, rendering or physics behavior is necessary.
- Inspect existing tests and helpers before adding new fixtures or test infrastructure.
- Reuse `SimulationIntegrationWorld` where appropriate for integration tests involving the production simulation pipeline.
- Do not manually edit Unity-generated solution or project files to include tests.

## Test Design
- Use descriptive test names identifying the behavior, relevant condition and expected outcome.
- Keep tests focused on one behavior, with clear arrange, act and assert sections.
- Test observable behavior and state transitions rather than incidental implementation details.
- Use parameterized tests for related input variations where they improve clarity.
- Include relevant normal cases, boundaries, invalid inputs and failure paths.
- Assert exact values for discrete state, tick sequences, event ordering and simulation-minute timestamps.
- Use explicit, justified tolerances for floating-point calculations. Do not loosen tolerances merely to make a failing test pass.
- Keep fixtures small and deterministic; avoid unnecessary scenes, assets and dependencies.
- Document new test methods and helpers with XML comments following the project's coding guidelines.

## Simulation Testing
- Advance simulation time explicitly through the clock or controlled ticks, not sleeps, real-time delays or Unity frame counts.
- Use fixed epochs, explicit starting state and seeded randomness where applicable.
- Unit-test pure simulation logic without a running Unity scene wherever practical.
- Use integration tests to verify interactions between real systems through the production tick pipeline, preserving its execution order.
- Cover relevant pause/resume behavior, speed changes, fractional accumulation, multi-tick advances and tick sequence ordering.
- Verify that catch-up limits retain backlog and that subsequent advances process it without silently skipping ticks.
- Test fail-safe limits and invalid time inputs where relevant.
- Verify scheduled events execute at the first processed tick whose simulation time reaches their deadline, with insertion order preserved for equal deadlines.
- Compare equivalent processed ticks and ordered commands across different real-time partitions. Drain retained backlog before comparing final states when catch-up limits differ.
- Verify ship movement uses simulation-owned body centers rather than visual orbital slot positions.
- Cover relevant arrival placement, slot ownership, route cancellation and termination behavior.
- Test that presentation changes do not alter authoritative simulation outcomes.
- Keep visual orbital layout and axial rotation assertions separate from gameplay-state assertions.

## Isolation and Cleanup
- Each test must run independently and must not rely on execution order.
- Restore modified static state, service registrations and event subscriptions after each test.
- Clean up created Unity objects and other resources, including when setup or assertions fail.
- Use deterministic Edit Mode cleanup, such as `DestroyImmediate` for test-owned Unity objects where appropriate.
- Do not destroy or reset resources owned by unrelated fixtures or the editor.
- Avoid parallel execution for fixtures that mutate shared global state unless isolation is explicitly guaranteed.
- Prefer existing test seams and explicit dependencies over reflection. Keep necessary reflection localized to test helpers rather than widening production APIs solely for tests.

## Debugging Workflow
- Reproduce the issue and gather the relevant exception, stack trace, logs and failing test before changing code.
- Distinguish compilation errors, simulation defects, Unity lifecycle issues and presentation defects.
- For simulation defects, record the initial state, ordered commands, clock configuration, speed, elapsed simulation minutes and tick sequence.
- Inspect authoritative state before diagnosing a defect from visual transforms or animations.
- Trace the existing tick pipeline and system priorities when investigating ordering problems.
- Reduce the failure to a focused, deterministic reproduction where practical.
- Identify the root cause before applying a fix.
- Do not mask defects by swallowing exceptions, adding arbitrary delays, changing script execution order or introducing a second gameplay loop.
- Preserve established time semantics, state ownership and existing functionality.
- Add a regression test for a fixed defect whenever practical.

## Diagnostics
- Include actionable context in diagnostics, such as entity identity, tick sequence, simulation time, route phase and relevant state transitions.
- Avoid unnecessary logging in frequently executed paths; gate any intentionally retained verbose diagnostics.
- Do not introduce Unity logging dependencies into pure simulation classes solely for debugging.
- Ensure diagnostic code does not mutate gameplay state, consume gameplay randomness or affect execution order.
- Remove temporary debugging code before completing a change unless it is intentionally retained and documented.

## Verification and Reporting
- Run focused tests first, then relevant integration tests and broader affected test collections.
- Verify compilation separately; a successful build is not evidence that tests pass.
- Do not delete, disable or weaken failing tests to hide a regression.
- Change existing expectations only when the intended behavior explicitly changes, and explain why.
