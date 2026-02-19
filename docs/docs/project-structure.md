# Project Structure

## File Layout

The project uses a two-folder structure separating engine code from game code:

```
managed/                        ← ENGINE (stable, user doesn't edit)
  SaFiEngine.csproj               .NET library project + Arch NuGet ref
  core/
    World.cs                      ECS world: wraps Arch ECS, entities, components, systems, queries
    Scripting.cs                  IGameSystem, IFeatureModule, and system decorators
    Components.cs                 Built-in structs: Transform, MeshComponent, Movable, Camera, Light, Rigidbody, Collider
    FreeCameraState.cs            Static state for the debug free camera
  rendering/
    NativeBridge.cs               P/Invoke declarations for C++ renderer
  physics/
    PhysicsBridge.cs              P/Invoke declarations for joltc physics library
    PhysicsWorld.cs               Jolt Physics lifecycle, body tracking, fixed timestep
  runtime/
    Viewer.cs                     Entry point (Main), main loop
    HotReload.cs                  File watcher + recompiler (dev mode only)

game_logic/                     ← GAME CODE (user edits these)
  GameLogic.csproj                .NET library project, refs SaFiEngine
  Game.cs                         Scene setup + feature module registration (Game.Setup entry point)
  GameConstants.cs                Tunable config values (debug, sensitivity, speed)
  features/
    GameFeatureModules.cs         CoreGameplay/Camera/SceneSync/Debug/Render feature modules
  systems/                        Per-frame system logic (one file per system, partial class)
    MovementCapabilities.cs       IMovementCapability + decorators (e.g. speed modifiers)
    InputMovementSystem.cs        WASD input handling
    TimerSystem.cs                Countdown/interval timers
    PhysicsSystem.cs              Jolt physics step + body creation + transform sync
    CameraSystems.cs              FreeCameraSystem + CameraFollowSystem
    LightSyncSystem.cs            Push light data to GPU
    HierarchyTransformSystem.cs   Parent-child world transforms
    DebugSystems.cs               Debug overlay toggle + collider wireframes
    RenderSyncSystem.cs           Push entity transforms to GPU (always last)

Viewer.csproj                   ← Exe project (root), refs Engine + GameLogic
tests/
  Tests.csproj                    Engine smoke tests
  EngineSmokeTests.cs             ECS, spawn/despawn, struct ref mutation tests

native/
  joltc/                          Jolt Physics C API (git submodule)
  renderer.h                      VulkanRenderer class declaration
  bridge.cpp                      extern "C" bridge functions
  renderer/                       Core Vulkan renderer
    renderer.cpp                  Init, cleanup, renderFrame, camera, input, time, lighting
    vulkan_init.cpp               Instance, device, swapchain, pipelines, sync objects
    vulkan_util.cpp               Buffer/image/shader utilities
  scene/                          Scene objects
    mesh.cpp                      glTF loading + procedural primitives
    entity.cpp                    Entity pool management + debug entities
    material.cpp                  Textures, materials, samplers
  ui/                             UI overlay
    ui.cpp                        UI pipeline, font atlas, text rendering
  shaders/
    shader.vert                   Vertex shader (UBO for view/proj, push constant for model)
    shader.frag                   Fragment shader (Blinn-Phong, up to 8 lights, shadows)
    ui.vert                       UI vertex shader (pixel-to-NDC via push constant)
    ui.frag                       UI fragment shader (R8 font atlas sampling + alpha)
    shadow.vert                   Shadow map depth-only vertex shader
    shadow_point.vert             Point shadow cubemap vertex shader
    shadow_point.frag             Point shadow fragment shader (linear distance)
  vendor/
    cgltf.h                       glTF 2.0 parsing library
    stb_truetype.h                Font rasterization library
    stb_image.h                   Image decoding library (PNG, JPEG)

assets/
  fonts/
    RobotoMono-Regular.ttf        Monospace font for debug overlay

models/                           glTF model files (.glb)
```

## Project Structure (C#)

The engine uses three `.csproj` files that build with `dotnet build`:

```
managed/SaFiEngine.csproj      → Library (Engine DLLs) + Arch NuGet ref
game_logic/GameLogic.csproj    → Library (GameLogic.dll) refs Engine
Viewer.csproj (root)           → Exe, refs Engine + GameLogic, contains Viewer.cs
tests/Tests.csproj             → Exe, refs Engine, runs smoke tests
```

All projects target `net10.0`. The engine project includes the [Arch ECS](https://github.com/genaray/Arch) NuGet package (v2.1.0) for archetype-based entity storage.

## Adding New .cs Files

- **Game files** go in `game_logic/` (or `game_logic/systems/` for systems). They are auto-discovered by `dotnet build` (default compile items) and by hot reload's recursive file discovery.
- **Engine files** go in the appropriate `managed/` subdirectory (`core/`, `rendering/`, `physics/`, or `runtime/`) — add the path to the `<Compile Include="...">` list in `managed/SaFiEngine.csproj` (the engine uses explicit compile items).

## Adding New Components

1. Create a struct in `managed/core/Components.cs` (or a new file in the appropriate `managed/` subdirectory)
2. Add fields with default values in an explicit parameterless constructor
3. If in a new file, add it to `managed/SaFiEngine.csproj`

```csharp
public struct Health
{
    public float Current;
    public float Max;

    public Health()
    {
        Current = 100f;
        Max = 100f;
    }
}
```

## Adding New Systems

1. Create a new file in `game_logic/systems/` using the `partial class Systems` pattern (or add to an existing system file)
2. Register it inside a feature module (`game_logic/features/GameFeatureModules.cs`)
3. Keep `RenderSyncSystem` in the final render module so it runs last

```csharp
public static void MySystem(World world)
{
    List<int> entities = world.Query(typeof(MyComponent));
    foreach (int e in entities)
    {
        ref var mc = ref world.GetRef<MyComponent>(e);
        // mutate mc...
    }
}
```

## Scene Setup

`game_logic/Game.cs` is the entry point for all game-specific setup. The engine calls `Game.Setup(world)` after initializing the renderer. This is where you spawn entities, configure components, and register feature modules:

```csharp
public static class Game
{
    public static void Setup(World world)
    {
        // Spawn entities, add components, register modules here
    }
}
```

## Hot Reload (Dev Mode)

`make dev` watches `game_logic/` for `.cs` changes and live-reloads without restarting. Only `GameLogic.dll` is hot-reloadable; engine changes in `managed/` require a restart. See [Hot Reload](./features/hot-reload) for details.
