# Systems

Systems are static methods that operate on entities each frame. They query for entities with specific components, then read and mutate component data using `ref` returns.

## Writing a System

Systems follow the signature `static void SystemName(World world)`:

```csharp
public static void GravitySystem(World world)
{
    List<int> entities = world.Query(typeof(Transform), typeof(Rigidbody));
    foreach (int e in entities)
    {
        ref var tr = ref world.GetRef<Transform>(e);
        tr.Position.Y -= 9.8f * world.DeltaTime;
    }
}
```

Key patterns:
- Use `world.Query(typeof(A), typeof(B))` to find entities with required components
- Use `ref var x = ref world.GetRef<T>(e)` to read and mutate struct components
- Use `world.HasComponent<T>(e)` to check for optional components (structs can't be null)

### Checking for Optional Components

```csharp
// Struct components can't be null — use HasComponent instead
if (world.HasComponent<MoveSpeedModifier>(entity))
{
    ref var mod = ref world.GetRef<MoveSpeedModifier>(entity);
    speed *= mod.Multiplier;
}
```

## System Pipeline

Built-in frame pipeline (registered in `game_logic/Game.cs`):

1. `InputMovementSystem`
2. `TimerSystem`
3. `PhysicsSystem`
4. `AnimationSystem`
5. `FreeCameraSystem`
6. `CameraFollowSystem`
7. `LightSyncSystem`
8. `HierarchyTransformSystem`
9. `DebugOverlaySystem`
10. `DebugColliderRenderSystem`
11. `RenderSyncSystem` (always last)

## Feature Modules

Use modules to own ordering and keep `Game.cs` small:

```csharp
public sealed class CoreGameplayFeatureModule : IFeatureModule
{
    public string Name { get { return "CoreGameplay"; } }

    public void Register(World world)
    {
        world.AddSystem(FeatureSystemFactory.Safe("InputMovementSystem", Systems.InputMovementSystem));
        world.AddSystem(FeatureSystemFactory.Safe("TimerSystem", Systems.TimerSystem));
        world.AddSystem(FeatureSystemFactory.Safe("PhysicsSystem", Systems.PhysicsSystem));
    }
}
```

Register modules from `Game.Setup(world)`:

```csharp
IFeatureModule[] modules = GameFeatureModules.CreateDefault();
for (int i = 0; i < modules.Length; i++)
    modules[i].Register(world);
```

## Decorated Capabilities

For complex gameplay rules, keep system bodies thin and move behavior into capabilities:

```csharp
public interface IMovementCapability
{
    MovementCommand Resolve(World world, int entity, Movable movable, Camera? cam);
}
```

`InputMovementSystem` calls the capability chain, then applies the resulting velocity/rotation. `Camera?` is nullable -- it is `null` when the entity has no camera.

## Decorator Usage

- `ExceptionShieldSystemDecorator` -- isolates per-system failures
- `ConditionalSystemDecorator` -- runs systems only when a condition is true (e.g., debug-only systems)

Example wrapping a debug system with both:

```csharp
world.AddSystem(new ConditionalSystemDecorator(
    new ExceptionShieldSystemDecorator(
        new DelegateGameSystem("DebugColliderRenderSystem", Systems.DebugColliderRenderSystem),
        ex => Console.WriteLine(ex.Message)),
    _ => GameConstants.Debug));
```

## Custom System Registration

Keep custom systems as plain static functions, then register through modules:

```csharp
public static void HealthSystem(World world)
{
    List<int> entities = world.Query(typeof(Health));
    foreach (int e in entities)
    {
        ref var health = ref world.GetRef<Health>(e);
        if (health.Current <= 0f)
            world.Despawn(e);
    }
}
```

Inside a module:

```csharp
world.AddSystem(FeatureSystemFactory.Safe("HealthSystem", HealthSystem));
```

:::tip
Keep `RenderSyncSystem` as the final system in your module order.
:::
