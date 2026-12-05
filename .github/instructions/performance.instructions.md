
---
applyTo: "Assets/Scripts/**/*.cs"
---

# Performance Guidelines

## General

- Consider performance implications when introducing new systems or data structures.
- Avoid premature optimisation, but do not introduce obviously inefficient patterns.
- Prefer efficient data access and predictable execution costs.
- Avoid unnecessary work in frequently executed methods.

## Simulation

- Avoid iterating over all game entities when only a subset requires processing.
- Prefer event-driven updates over constant polling where appropriate.
- Consider update frequency when designing simulation systems.
- Separate high-frequency simulation logic from low-frequency economic or strategic calculations.
- Avoid unnecessary allocations during simulation ticks.
- Consider batching calculations when processing large numbers of entities.

## Unity Runtime

- Avoid unnecessary GameObject and Component creation.
- Use object pooling for frequently reused visual objects.
- Avoid expensive scene searches during gameplay.
- Minimise unnecessary Update and FixedUpdate calls.
- Use profiling evidence before introducing complex optimisation techniques.

## Scalability

- Consider how implementations behave with hundreds or thousands of entities.
- Avoid algorithms with unnecessarily high computational complexity.
- Avoid excessive event dispatch or redundant recalculation.
- Consider caching derived data when its invalidation can be managed reliably.
