# Copilot Instructions

## General Principles
- Prioritise maintainability, readability and extensibility over premature optimisation.
- Follow established project architecture and existing coding conventions.
- Prefer simple, explicit implementations over elaborate general-purpose frameworks; do not optimise for hypothetical requirements at the expense of current maintainability.
- Avoid introducing dependencies unless there is a clear justification.
- Do not introduce new architectural patterns without considering their impact on existing systems.
- Reuse existing project infrastructure, systems, services, utilities and abstractions wherever possible rather than duplicating functionality. If required infrastructure does not exist, explain the gap and concrete requirement before introducing a new abstraction.
- Before using a project service, manager, interface or utility, verify that it exists in the project. Verify referenced APIs, methods and properties against existing code, installed packages or documentation for the project's supported versions; do not invent them or assume they exist based on naming conventions alone.
- Make the smallest change that satisfies the request; avoid unrelated changes and opportunistic refactoring.

## Coding Guidelines
- Follow SOLID principles where they provide practical value.
- Use descriptive names for classes, methods, properties and variables.
- Limit tuples to small, local groupings whose element names and relationships are immediately clear. Prefer a named class or struct when the number of elements, nested structure, repeated types or positional construction makes the meaning difficult to follow, or when the grouping represents persistent state or a shared contract. Prefer a readonly struct for immutable value snapshots; do not retain a tuple solely to avoid defining an appropriate named type.
- Avoid deeply nested conditionals and unnecessarily complex methods.
- Prefer explicit dependencies over hidden global state.
- Avoid magic numbers and unexplained string literals.
- Do not hide invalid state, missing required dependencies or failures behind silent fallbacks or arbitrary defaults. Use established error handling; make intentional recovery explicit and observable.
- Use appropriate access modifiers; avoid unnecessarily public APIs.
- Document complex or non-obvious behaviour, not self-explanatory code.
- All new methods should be documented with XML doc comments, including a summary and any relevant parameter or return value descriptions.
- Summaries should be concise and written in the present tense, describing what the method does. The opening and closing tags should be on separate lines.
- Keep methods focused on a single responsibility; if a method exceeds 20 lines, consider refactoring it into smaller helper methods.
- Methods should, if possible, exit early to reduce nesting and improve readability.
- Conditional blocks should have a comment describing the purpose of the condition, especially if it is not immediately obvious. Followed by a brief comment on the action taken within the block.

## Unity Development
- Target Unity 6 and use its supported APIs.
- Use modern C# features supported by the project's configured Unity scripting runtime.
- Prefer Unity-supported solutions over custom implementations when appropriate.
- Avoid deprecated Unity APIs.
- Do not use MonoBehaviour as a default for every class.
- Use ScriptableObjects for suitable shared configuration and static game data.
- Keep game logic independent of Unity-specific APIs wherever practical.

## Changes and Refactoring
- Inspect existing implementations, relevant callers, tests and instruction files before modifying code; understand the established architecture and behavior first.
- Preserve existing behaviour and functionality unless a change is explicitly requested.
- Avoid large-scale refactoring when a focused change is sufficient.
- Identify potential side effects before changing shared systems.
- Explain assumptions that affect behavior, compatibility or scope, distinguishing verified facts from unverified expectations; seek clarification when an unresolved assumption determines the correct implementation.
- Preserve backwards compatibility for existing public contracts, Unity serialized fields, scene and prefab data, and save formats where applicable. When a breaking change is explicitly requested, explain its impact and provide an appropriate migration rather than silently invalidating existing data.
- Explain significant architectural decisions and trade-offs.
- Do not silently remove existing functionality.

## Post-Change Review and Reporting
- After implementing a change, review the affected code for consistency with existing architecture and project conventions.
- Check for broken references, missing dependencies and inconsistent state management; identify potential regressions in related systems and verify the affected behavior where practical.
- Verify compilation and relevant tests before claiming success; do not claim that code compiles or tests pass unless those checks were actually performed and succeeded.
- Report what was actually verified, including failures, tests not run and remaining validation steps; highlight assumptions and unresolved issues.

## Project Guidelines
- User prefers zoom strategy code to live inside zoom strategy classes and not in CameraManager.
- Orbital motion and orbital slot layout should follow the right-hand rule rather than the current clockwise convention.
- Treat orbital slot poses and system-body axial rotation as visual presentation, not gameplay physics. Ship travel should originate at the simulation-owned center of its current body rather than its visual orbital slot. Body rotation is not intended to drive game mechanics; avoid adding simulation-authoritative slot or rotation state unnecessarily.

## Testing Guidelines
- Organize tests by domain under Assets/Scripts/Tests (for example Simulation), using matching namespaces such as SpaceRTS.Tests.Simulation, so non-simulation test collections can be added alongside them.
- Tests in this Unity workspace can only be executed manually by the user through Unity Test Runner. Do not attempt automated test execution or repeatedly probe Visual Studio test execution. Validate builds and report which Unity test collections the user should run.