# Copilot Instructions

## Coding Guidelines
- All new methods should be documented with XML doc comments, including a summary and any relevant parameter or return value descriptions.
- Methods should be kept small and focused; if a method exceeds 20 lines, consider refactoring it into smaller helper methods.
- Methods should, if possible, exit early to reduce nesting and improve readability.

## Project Guidelines
- User prefers zoom strategy code to live inside zoom strategy classes and not in CameraManager.
- Orbital motion and orbital slot layout should follow the right-hand rule rather than the current clockwise convention.
- Treat orbital slot poses and system-body axial rotation as visual presentation, not gameplay physics. Ship travel should originate at the simulation-owned center of its current body rather than its visual orbital slot. Body rotation is not intended to drive game mechanics; avoid adding simulation-authoritative slot or rotation state unnecessarily.

## Testing Guidelines
- Organize tests by domain under Assets/Scripts/Tests (for example Simulation), using matching namespaces such as SpaceRTS.Tests.Simulation, so non-simulation test collections can be added alongside them.