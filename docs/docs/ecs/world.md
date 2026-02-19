# World

The `World` is the container for all ECS state. It stores entities, their components, and the registered systems. Internally it wraps [Arch ECS](https://github.com/genaray/Arch) for high-performance archetype-based storage. Create one at startup.

```csharp
var world = new World();
```

## API

| Method                                                 | Description                                                                                              |
| ------------------------------------------------------ | -------------------------------------------------------------------------------------------------------- |
| `int Spawn()`                                          | Create a new entity, returns its ID                                                                      |
| `int Spawn(params object[] components)`                | Create a new entity with components attached, returns its ID                                             |
| `void Despawn(int entity)`                             | Destroy an entity, remove all components, auto-clean native renderer entity, and cascade-delete children |
| `bool IsAlive(int entity)`                             | Check if an entity ID is still alive                                                                     |
| `int SpawnMeshEntity(int meshId, Transform transform)` | Convenience: spawn entity with `Transform` + `MeshComponent` + native renderer registration in one call  |
| `void AddComponent<T>(int entity, T component)`        | Attach a component to an entity (generic)                                                                |
| `void AddComponent(int entity, object component)`      | Attach a component to an entity (non-generic, used by variadic Spawn)                                    |
| `ref T GetRef<T>(int entity)`                          | Get a **ref** to a component for reading or mutation                                                     |
| `bool HasComponent<T>(int entity)`                     | Check if an entity has a component (use instead of null checks)                                          |
| `List<int> Query(params Type[] types)`                 | Find all entities with **all** given component types                                                     |
| `void AddSystem(Action<World> system)`                 | Register a system function                                                                               |
| `void AddSystem(string name, Action<World> system)`    | Register a named system function                                                                         |
| `void AddSystem(IGameSystem system)`                   | Register an `IGameSystem` instance (supports decorators)                                                 |
| `void RunSystems()`                                    | Execute all registered systems in order                                                                  |

## Properties

| Property    | Type    | Description                                                                                           |
| ----------- | ------- | ----------------------------------------------------------------------------------------------------- |
| `DeltaTime` | `float` | Time elapsed since last frame (seconds). Set each frame from `NativeBridge.renderer_get_delta_time()` |

## Component Access Patterns

Since components are structs, you need `ref` to mutate them in place:

```csharp
// Read + mutate a component
ref var tr = ref world.GetRef<Transform>(entity);
tr.Position.X += 1f;  // modifies the actual stored component

// Check if entity has a component (structs can't be null)
if (world.HasComponent<Camera>(entity))
{
    ref var cam = ref world.GetRef<Camera>(entity);
    cam.Yaw += 10f;
}

// Add a component
world.AddComponent(entity, new Movable { Speed = 5f });

// Query entities with specific components
List<int> entities = world.Query(typeof(Transform), typeof(Rigidbody));
```

:::warning
Without `ref`, you get a copy of the struct. Changes to the copy won't affect the actual component.
:::

## Example

```csharp
var world = new World();

// Spawn entities with components in one call
int player = world.Spawn(
    new Transform(),
    new Movable { Speed = 90f }
);

int enemy = world.Spawn(
    new Transform { Position = new Vec3(5f, 0f, 0f) }
);

// Query
List<int> movers = world.Query(typeof(Transform), typeof(Movable));

// Access components via ref
foreach (int e in movers)
{
    ref var tr = ref world.GetRef<Transform>(e);
    tr.Position.Y += 1f;
}

// Run all systems
world.RunSystems();

// Destroy
world.Despawn(enemy);
```

## Recommended Style

Use `IFeatureModule` to group registration and `IGameSystem` decorators for cross-cutting behavior:

```csharp
IFeatureModule[] modules = GameFeatureModules.CreateDefault();
for (int i = 0; i < modules.Length; i++)
    modules[i].Register(world);
```

## Internals

`ECS.World` wraps `Arch.Core.World` with a `Dictionary<int, Entity>` mapping. The public API uses `int` entity IDs — Arch's `Entity` struct is an internal implementation detail. Arch provides archetype-based chunk storage for cache-friendly iteration.
