# Systems

Systems are still authored as `static void SystemName(World world)` methods in `game_logic/systems/`, but the recommended registration style is now:

1. Wrap each system in an `IGameSystem` adapter/decorator.
2. Group registration in `IFeatureModule` classes.
3. Register modules from `Game.Setup`.

## Hybrid ECS Style

### 1) System Pipeline Core

Built-in frame pipeline:

1. `InputMovementSystem`
2. `TimerSystem`
3. `PhysicsSystem`
4. `CameraFollowSystem`
5. `LightSyncSystem`
6. `HierarchyTransformSystem`
7. `DebugOverlaySystem`
8. `DebugColliderRenderSystem`
9. `RenderSyncSystem` (always last)

### 2) Feature Modules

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

### 3) Decorated Capabilities

For complex gameplay rules, keep system bodies thin and move behavior into capabilities:

```csharp
public interface IMovementCapability
{
    MovementCommand Resolve(World world, int entity, Movable movable, Camera cam);
}
```

`InputMovementSystem` calls the capability chain, then applies resulting velocity/rotation.

## Registration

Register modules from `Game.Setup(world)`:

```csharp
IFeatureModule[] modules = GameFeatureModules.CreateDefault();
for (int i = 0; i < modules.Length; i++)
    modules[i].Register(world);
```

This replaces hand-writing a long `world.AddSystem(...)` list in `Game.cs`.

## Decorator Usage

Common decorators:

- `ExceptionShieldSystemDecorator`: isolates per-system failures.
- `ConditionalSystemDecorator`: runs systems only when conditions are true (for example debug-only systems).

Example:

```csharp
world.AddSystem(new ConditionalSystemDecorator(
    new ExceptionShieldSystemDecorator(
        new DelegateGameSystem("DebugColliderRenderSystem", Systems.DebugColliderRenderSystem),
        ex => Console.WriteLine(ex.Message)),
    _ => GameConstants.Debug));
```

## Writing Custom Systems

Keep custom systems as plain static functions, then register through modules:

```csharp
public static void GravitySystem(World world)
{
    var entities = world.Query(typeof(Transform), typeof(Velocity));
    foreach (int e in entities)
    {
        var vel = world.GetComponent<Velocity>(e);
        vel.Value.Y -= 9.8f * world.DeltaTime;
    }
}
```

Inside a module:

```csharp
world.AddSystem(FeatureSystemFactory.Safe("GravitySystem", GravitySystem));
```

:::tip
Keep `RenderSyncSystem` as the final system in your module order.
:::
