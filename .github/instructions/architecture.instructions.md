---
applyTo: "Assets/Scripts/**/*.cs"
---

# Software Architecture Guidelines

## Separation of Concerns
- Separate domain logic, application logic and presentation logic; avoid mixing simulation, data management and rendering responsibilities.
- Domain classes should not depend directly on UnityEngine where practical.
- Keep UI components responsible for presentation and user interaction, not gameplay rules.
- Prefer composition over inheritance.
- Avoid creating additional classes when existing classes can reasonably accommodate the responsibility without compromising separation of concerns.

## Dependency Management
- Prefer constructor injection for ordinary C# classes.
- Use the established project dependency resolution mechanism for Unity components.
- Keep dependencies explicit and easy to understand; avoid unnecessary static dependencies or hidden global state.
- Avoid circular dependencies between systems.

## SOLID Principles
- Follow SOLID principles where they provide practical value, keeping classes focused on a clear responsibility.
- Extend existing functionality without unnecessarily modifying unrelated systems.
- Depend on abstractions where this improves flexibility or testability.
- Do not introduce interfaces, factories, managers, abstractions or extension points without a concrete current requirement. Avoid speculative frameworks and excessively generic interfaces with only one trivial implementation.

## Communication Between Systems
- Prefer event-driven communication for loosely coupled systems.
- Use direct method calls when a clear ownership relationship exists.
- Avoid systems reaching into the internal implementation of other systems.
- Events should represent meaningful domain or application occurrences.
- Prefer strongly typed event payloads over string-based event identifiers.
- Ensure event subscriptions are correctly cleaned up.
- Avoid creating hidden dependencies through event subscriptions.

## Data Ownership
- Every piece of mutable game state should have one clearly defined authoritative owner; other systems request changes through that owner's explicit operations rather than independently mutating the same state.
- Prefer explicit state transitions over arbitrary property modifications.
- Distinguish between configuration data, runtime state and presentation state.
- Avoid duplicating authoritative data across systems; any derived views or caches must have an explicit synchronization or invalidation mechanism and must not become competing sources of truth.
