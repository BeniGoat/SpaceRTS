
---
applyTo: "Assets/Scripts/**/*.cs"
---

# Unity C# Development Standards

## MonoBehaviour Usage
- Use MonoBehaviour only when Unity lifecycle integration or scene integration is required.
- Avoid placing core business logic directly inside MonoBehaviour classes.
- Keep Awake, Start, Update and other lifecycle methods lightweight.
- Avoid unnecessary Update and FixedUpdate implementations.
- Prefer explicit initialization methods for non-Unity-dependent classes.
- Do not use FindObjectOfType, FindAnyObjectByType or GameObject.Find for routine dependency resolution.

## Memory Management
- Avoid unnecessary allocations in frequently executed methods.
- Minimise LINQ usage in performance-sensitive code.
- Avoid unnecessary string concatenation in frequently executed code.
- Be mindful of boxing and implicit allocations.
- Use object pooling for frequently created and destroyed runtime objects where appropriate.
- Cache component and service references rather than repeatedly querying them.

## Unity API Usage
- Use SerializeField with private fields for Inspector configuration.
- Prefer properties for controlled access to internal state.
- Use RequireComponent where component dependencies are mandatory.
- Use UnityEvents only where Inspector-driven event configuration is beneficial.
- Prefer C# events or the project's event system for code-driven communication.
- Be mindful of Unity's main-thread restrictions.
- Never assume Unity API calls are thread-safe.

## Serialization
- Use Unity serialization appropriately.
- Avoid exposing internal implementation details purely for Inspector access.
- Consider serialization compatibility when renaming or restructuring serialized fields.
- Use FormerlySerializedAs when renaming serialized fields that need to retain existing Inspector data.
