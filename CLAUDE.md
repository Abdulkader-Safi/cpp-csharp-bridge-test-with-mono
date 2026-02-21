# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build Commands

```bash
make run             # Build everything and run the Vulkan viewer
make dev             # Build and run with hot reload (edit C# game logic live)
make viewer          # Build shaders + C++ dylib + physics dylib + C# assemblies (no run)
make app             # Build macOS .app bundle
make shaders         # Compile GLSL → SPIR-V only
make test            # Run engine smoke tests
make install         # Build engine + install safi CLI to ~/.safi-engine/
make clean           # Remove all build artifacts
```

The build pipeline has four stages: GLSL→SPIR-V (`glslc`), C++ renderer→`build/librenderer.dylib` (CMake), joltc→`build/libjoltc.dylib` (CMake), C#→assemblies (`dotnet build`). `make run` sets `DYLD_LIBRARY_PATH` and `VK_ICD_FILENAMES` automatically.

## Architecture

C# (.NET/CoreCLR) owns the main loop and all game logic. C++ owns Vulkan rendering. Jolt Physics runs via a separate C API (`joltc`). All cross-language communication is via P/Invoke.

```
C# Engine (managed/)              C++ Renderer (native/)        Physics (native/joltc/)
  World, Components, Systems         VulkanRenderer class          Jolt Physics C API
  NativeBridge.cs ──DllImport──>     bridge.cpp (extern "C")      libjoltc.dylib
  PhysicsBridge.cs ──DllImport──>                                  (git submodule)
```

Two-folder structure separates engine from game code:

- **`managed/`** — Engine (user doesn't edit), organized into subdirectories:
  - `core/` — World.cs (wraps Arch ECS), Components.cs, Scripting.cs, FreeCameraState.cs
  - `rendering/` — NativeBridge.cs
  - `physics/` — PhysicsBridge.cs, PhysicsWorld.cs
  - `runtime/` — Viewer.cs, HotReload.cs
- **`game_logic/`** — Game code (user edits): Game.cs, GameConstants.cs
  - `systems/` — One file per system (partial class pattern): InputMovementSystem.cs, TimerSystem.cs, PhysicsSystem.cs, AnimationSystem.cs, CameraSystems.cs, LightSyncSystem.cs, HierarchyTransformSystem.cs, DebugSystems.cs, RenderSyncSystem.cs, MovementCapabilities.cs
  - `features/` — GameFeatureModules.cs (system registration)
- **`native/`** — C++ renderer, organized into subdirectories:
  - `renderer.h` — Shared VulkanRenderer class declaration
  - `bridge.cpp` — `extern "C"` wrappers for P/Invoke
  - `renderer/` — Core Vulkan: renderer.cpp (init, cleanup, renderFrame, camera, lighting, shadows), vulkan_init.cpp (instance, device, swapchain, pipelines, descriptors), vulkan_util.cpp (buffers, images, shader modules)
  - `scene/` — Scene objects: mesh.cpp (glTF loading, procedural primitives), entity.cpp (entity pool, debug entities), material.cpp (textures, samplers), animation.cpp (skeletal animation, bone transforms)
  - `ui/` — UI overlay: ui.cpp (pipeline, font atlas, text rendering)

- **`cli/`** — `safi` CLI script for project scaffolding
- **`templates/`** — Starter `game_logic/` files copied by `safi new`
- **`tests/`** — Engine smoke tests (`tests/Tests.csproj`)

**Project structure (3 C# projects):**

```
managed/SaFiEngine.csproj      → Library (Engine DLLs) + Arch NuGet ref
game_logic/GameLogic.csproj    → Library (GameLogic.dll) refs Engine
Viewer.csproj (root)           → Exe, refs Engine + GameLogic, contains Viewer.cs
tests/Tests.csproj             → Exe, refs Engine, runs smoke tests
```

**Adding a new renderer function** requires changes in three places:

1. `native/renderer.h` + appropriate `.cpp` file in `renderer/`, `scene/`, or `ui/` — implementation
2. `native/bridge.cpp` — `extern "C"` wrapper
3. `managed/rendering/NativeBridge.cs` — `[DllImport("renderer")]` declaration

**Adding a new C# game file:** add to `game_logic/` or `game_logic/systems/`. Auto-discovered by `dotnet build` (default compile items) and by hot reload's recursive file discovery.

**Adding a new engine C# file:** add to the appropriate `managed/` subdirectory and include it in `managed/SaFiEngine.csproj` `<Compile>` items.

**Adding a new GLSL shader:** add compilation rules and SPV targets in the Makefile, then add to the `shaders:` dependency list.

## ECS Pattern (Arch ECS)

The engine uses [Arch ECS](https://github.com/genaray/Arch) for archetype-based entity storage with struct components.

- **Components** are C# structs (data only, no behavior) in `managed/core/Components.cs`
- **Systems** are `static void Name(World world)` methods in `game_logic/systems/` (one file per system, using `partial class Systems`)
- **System order matters:** register input systems first, `RenderSyncSystem` always last
- `world.Query(typeof(A), typeof(B))` returns entity IDs with ALL specified components
- Despawning cascade-deletes children (via `Hierarchy` component) and cleans up renderer + physics resources

**Component access patterns (struct components require `ref` for mutation):**

```csharp
// Reading + mutating a component (use ref to mutate in-place)
ref var tr = ref world.GetRef<Transform>(entityId);
tr.Position.X += 1f;  // mutates the actual component

// Checking if entity has a component (structs can't be null)
if (world.HasComponent<Camera>(entityId))
{
    ref var cam = ref world.GetRef<Camera>(entityId);
    // use cam...
}

// Adding a component
world.AddComponent(entityId, new Movable { Speed = 5f });

// Querying entities
List<int> entities = world.Query(typeof(Transform), typeof(Rigidbody));
```

**World.cs internals:** `ECS.World` wraps `Arch.Core.World` with a `Dictionary<int, Entity>` mapping. The public API uses `int` entity IDs. Arch is an implementation detail.

Built-in system chain (registered in `game_logic/Game.cs`):

```
InputMovement → Timer → Physics → Animation → FreeCamera → CameraFollow → LightSync → HierarchyTransform → DebugOverlay → DebugColliderRender → RenderSync
```

## Physics (Jolt via joltc)

Physics uses [joltc](https://github.com/amerkoleci/joltc) (C API for Jolt Physics) as a git submodule at `native/joltc/`. The integration follows the same P/Invoke pattern as the renderer.

- **`managed/physics/PhysicsBridge.cs`** — `[DllImport("joltc")]` declarations, blittable structs (`JPH_Vec3`, `JPH_RVec3`, `JPH_Quat`), enums (`JPH_MotionType`)
- **`managed/physics/PhysicsWorld.cs`** — Engine-layer singleton managing Jolt lifecycle, body tracking (`Dictionary<int, uint>` entityId→bodyId), fixed timestep (1/60s, max 4 steps/frame)
- **`game_logic/systems/PhysicsSystem.cs`** — Three-phase: create bodies → step simulation → sync transforms back to ECS
- **`Rigidbody`** + **`Collider`** components (in `managed/core/Components.cs`) — Separate dynamics properties from shape definition

Key details:

- `JPH_RVec3` uses `double` (positions), `JPH_Vec3` uses `float` (velocities/forces)
- No single `RemoveAndDestroyBody` — must call `RemoveBody` then `DestroyBody` separately
- Do NOT call `JPH_Shape_Destroy` after body creation — Jolt ref-counts shapes internally
- `PhysicsWorld` singleton survives hot reloads (engine layer); `PhysicsSystem` is hot-reloadable (game layer)
- `world.Reset()` calls `RemoveAllBodies()` before despawning; `world.Despawn()` calls `RemoveBody()`

## Vulkan Pipelines

The renderer runs five graphics pipelines across two render passes:

**Shadow pass** (runs first, depth-only):

1. **Shadow Pipeline** — Depth-only for directional/spot lights into 2D shadow maps. Shader: `shadow.vert`. No fragment shader (automatic depth write). `VK_CULL_MODE_NONE`, depth bias enabled.
2. **Point Shadow Pipeline** — Depth into cubemap faces (6 passes per point light). Shaders: `shadow_point.vert`, `shadow_point.frag`. Fragment writes linear distance for omnidirectional comparison.

**Main pass** (color + depth):

3. **3D Scene Pipeline** — Blinn-Phong shading with shadow map sampling. Shaders: `shader.vert`, `shader.frag`.
4. **Debug Wireframe Pipeline** — `VK_POLYGON_MODE_LINE`, only draws when debug overlay is enabled. Reuses 3D shaders/layout. Requires `fillModeNonSolid` device feature.
5. **UI Overlay Pipeline** — No depth test, alpha blending. Font atlas sampler. Shaders: `ui.vert`, `ui.frag`.

## Shadow Mapping

Real-time shadows for all light types with PCF soft filtering. Constants in `native/renderer.h`:

- `MAX_SHADOW_LIGHTS = 4` — max directional/spot shadow casters (2D depth maps)
- `MAX_POINT_SHADOW_LIGHTS = 2` — max point shadow casters (cubemap, 6 faces each)
- `SHADOW_MAP_SIZE = 2048` — default resolution (configurable at runtime)

Shadow-specific descriptor set bindings on the scene pipeline (set 0):

- Binding 2: `ShadowUBO` (light-space matrices, indices, bias)
- Binding 3: `sampler2D shadowMaps[4]` (directional/spot shadow maps)
- Binding 4: `PointShadowUBO` (point light positions, far planes, bias)
- Binding 5: `samplerCube pointShadowMaps[2]` (point cubemap shadow maps)

C# runtime configuration via `NativeBridge`:

- `SetShadowMapSize(int)` — recreates all shadow map resources at new resolution
- `SetShadowBias(float)` — directional/spot bias (default 0.003)
- `SetPointShadowBias(float)` — point light bias (default 0.002)
- `SetShadowBounds(float)` — directional shadow ortho half-extent (default 25.0)

Enable per-light via `Light.CastShadow = true` in C#.

## Skeletal Animation

The engine supports skeletal animation from glTF files with GPU skinning. Key components:

- **`Animator`** component (`managed/core/Components.cs`) — Drives animation playback per entity. Fields: `ClipName` (initial clip), `IdleClip`/`MoveClip` (for velocity-based switching), `Speed`, `Loop`, `Playing`. Internal: `_AnimHandle`, `_CurrentClipName`.
- **`MeshComponent.RenderOffset`** (`Vec3`) — Visual offset applied in `RenderSyncSystem` to align skinned mesh origin with physics collider (e.g., `Y = -(capsuleHalfHeight + capsuleRadius)` to place feet at capsule bottom).
- **`AnimationSystem`** (`game_logic/systems/AnimationSystem.cs`) — Creates animator handles, switches clips based on horizontal physics velocity (threshold 0.5 units/s), advances bone transforms each frame.
- **C++ animation** (`native/scene/animation.cpp`) — Skeleton parsing, keyframe interpolation, bone hierarchy, GPU skinning in vertex shader.

NativeBridge animation API: `LoadSkinnedMesh`, `CreateAnimator`, `DestroyAnimator`, `SetAnimation`, `UpdateAnimator`, `GetAnimationCount/Name/Names`, `GetAnimationDuration/Time`, `SetAnimationTime/Speed/Looping/Playing`.

## Hot Reload (Dev Mode)

`make dev` uses `dotnet build` with `AssemblyLoadContext` (collectible) for true assembly unloading.

- **Engine assemblies** (stable) — SaFiEngine.dll + Arch.dll
- **GameLogic.dll** (hot-reloadable) — all `game_logic/**/*.cs` files
- **Viewer** — loads both, passes `--hot-reload` flag at runtime

On save, `FileSystemWatcher` triggers `dotnet build game_logic/GameLogic.csproj`, loads the new assembly into a collectible `AssemblyLoadContext`, calls `world.Reset()` (removes all physics bodies, despawns entities, clears lights), then re-invokes `Game.Setup(world)` from the new assembly. The previous context is unloaded.

Limitations: only `game_logic/` is hot-reloadable; static fields reset on reload.

## C# Notes

- **`ECS.Timer` shadows `System.Threading.Timer`.** Always fully qualify as `System.Threading.Timer` inside the `ECS` namespace.
- The engine targets .NET 10.0 (`net10.0`). Modern C# features (records, pattern matching, ref returns, Span<T>) are available.
- Arch NuGet package (`Arch` v2.1.0) requires `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` in the engine `.csproj`.

## CLI Tool (`safi`)

The `safi` CLI (`cli/safi`) lets users create standalone game projects without cloning the engine repo. `make install` builds the engine and copies everything to `~/.safi-engine/`, then symlinks the CLI to `/usr/local/bin/safi`.

```bash
safi new my-game     # Scaffold a new game project from templates/
cd my-game
safi run             # Compile game_logic/ against Engine.dll and run
safi dev             # Hot reload mode
safi build           # macOS .app bundle
safi clean           # Remove build/
```

**Key mechanism:** The CLI symlinks engine resources (`Engine.dll`, `Arch.dll`, `*.dylib`, `*.spv`, fonts) into the game project's `build/` and `assets/` directories. The C++ renderer loads shaders/fonts from hardcoded relative paths, so symlinks make everything resolve with zero C++ changes.

- **`templates/`** — Starter game files copied by `safi new`: `game_logic/Game.cs`, `GameConstants.cs`, and all system files. Three template variants: base (rotation), first-person, third-person.
- **`cli/safi`** — The CLI script itself. Also installed to `~/.safi-engine/bin/safi`.
- **`.safi`** — Project marker file in generated projects (contains `project_name`, `engine_version`, `starter_template`).

## Documentation Site

Single Rspress 2.x site (user-facing docs + technical renderer docs):

```bash
cd docs && bun install && bun run dev    # Dev server
cd docs && bun run build                 # Build + verify no broken links
```

## Key Constraints

- MoltenVK ICD path: `/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json` (not under `/share/`)
- MoltenVK requires `VK_KHR_portability_enumeration` + `VK_KHR_portability_subset` extensions
- `cgltf.h` `#define` in `scene/mesh.cpp`, `stb_image.h` in `scene/material.cpp`, `stb_truetype.h` in `ui/ui.cpp` — each `*_IMPLEMENTATION` in exactly one `.cpp` file
- Fragment shader max 8 dynamic lights (`MAX_LIGHTS` in shader and C++)
- Font atlas requires `assets/fonts/RobotoMono-Regular.ttf` — falls back to 1x1 white placeholder if missing
- GLFW/Vulkan tests fail in headless/subprocess contexts (no window server) — expected on macOS
- First joltc build fetches JoltPhysics via CMake FetchContent (~1 min); subsequent builds are fast
