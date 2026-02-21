# Safi ECS Game Engine

A Vulkan-based ECS game engine built with C# and C++. C# drives the main loop and all game logic through an Entity Component System, while a C++ shared library handles Vulkan rendering — connected via Mono P/Invoke.

![Safi ECS Game Engine](assets/img6.png)

## Features

- **Entity Component System** — Bevy-inspired ECS with entity spawning/despawning, component queries, and ordered system execution
- **Vulkan Renderer** — C++ rendering backend with swapchain management, depth testing, and automatic window resize handling
- **glTF Model Loading** — Load `.glb`/`.gltf` models via cgltf with vertex positions, normals, and colors
- **Multi-Entity Rendering** — Spawn multiple entities with independent transforms using per-entity push constants
- **Procedural Primitives** — Generate box, sphere, plane, cylinder, and capsule meshes without external files
- **Dynamic Lighting** — Up to 8 simultaneous lights (directional, point, spot) with Blinn-Phong shading
- **Shadow Mapping** — Real-time shadows for all light types: directional (orthographic depth map), spot (perspective depth map), and point (cubemap, 6-pass). 5x5 PCF soft filtering, stable frustum fitting (no shimmering), configurable resolution/bias/bounds from C#. Max 4 directional/spot + 2 point shadow casters
- **Textures** — Image-based texturing with stb_image loading and Vulkan sampler support
- **Camera System** — Orbit (third-person), first-person, and free debug fly camera with mouse look, zoom, and mode switching
- **Keyboard & Mouse Input** — Camera-relative WASD movement, jump, mouse look, scroll wheel zoom, mouse buttons, cursor lock toggle
- **Parent-Child Hierarchy** — Entity relationships with automatic world-space transform propagation
- **Debug Overlay** — FPS counter, delta time, and entity count rendered as GPU text via a second Vulkan pipeline with stb_truetype font atlas; toggled with F3. When enabled, wireframe outlines are drawn around all physics colliders using a dedicated wireframe pipeline (`VK_POLYGON_MODE_LINE`) with per-collider configurable colors via `DebugColor`
- **Timers** — Countdown and interval timers for cooldowns, spawning, and delays
- **Delta Time** — Frame-independent movement via native-side GLFW timing
- **Runtime Spawn/Despawn** — Create and destroy entities at runtime with automatic native resource cleanup
- **Physics** — Jolt Physics integration via [joltc](https://github.com/amerkoleci/joltc) C API. Rigid body dynamics (static/kinematic/dynamic), collider shapes (box, sphere, capsule, cylinder, plane), gravity, friction, restitution, and damping. Fixed timestep (1/60s) with accumulator pattern
- **Hot Reload** — `make dev` watches `game_logic/` and live-reloads on save without restarting. Editing any file re-runs `Game.Setup`, so scene changes (new entities, lights, system registration) take effect immediately
- **CLI Tool (`safi`)** — Install the engine once, then scaffold standalone game projects with `safi new`. Each project contains only game code — `safi run`, `safi dev`, and `safi build` compile against the installed engine
- **Cross-Platform** — Runs on macOS (MoltenVK) and Windows (native Vulkan). Packageable as a macOS `.app` bundle

## Quick Start

### Prerequisites

#### macOS (Homebrew)

- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)
- [CMake](https://cmake.org/) (>= 3.20)
- [Vulkan SDK](https://vulkan.lunarg.com/) (includes MoltenVK and `glslc`)
- [GLFW](https://www.glfw.org/) and [GLM](https://github.com/g-truc/glm) — `brew install glfw glm`

#### Windows

- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) with **"Desktop development with C++"** workload
- [CMake](https://cmake.org/) (>= 3.20) — `winget install Kitware.CMake`
- [Vulkan SDK](https://vulkan.lunarg.com/) (includes `glslc`)
- [vcpkg](https://github.com/microsoft/vcpkg) with GLFW and GLM:
  ```sh
  git clone https://github.com/microsoft/vcpkg.git C:/vcpkg
  C:/vcpkg/bootstrap-vcpkg.bat
  C:/vcpkg/vcpkg install glfw3:x64-windows glm:x64-windows
  ```

### Option A: Create a Game Project (Recommended)

Install the engine once, then create standalone game projects:

```sh
git clone --recursive https://github.com/Abdulkader-Safi/Safi-ECS-Game-Engine.git
cd Safi-ECS-Game-Engine
make install          # Builds engine, installs to ~/.safi-engine/, adds safi to PATH
```

The installer links `safi` into `/usr/local/bin` when writable, and falls back to `~/.local/bin` otherwise.

Then create and run a game from anywhere:

```sh
safi new my-game       # prompts for starter template
# or: safi new my-fps --template first-person
cd my-game
safi run              # Compile and run
safi dev              # Hot reload mode
safi build            # macOS .app bundle
```

### Option B: Develop in the Engine Repo

For working on the engine itself or running the built-in demo:

```sh
git clone --recursive https://github.com/Abdulkader-Safi/Safi-ECS-Game-Engine.git
cd Safi-ECS-Game-Engine
```

If you already cloned without `--recursive`, fetch the submodules separately:

```sh
git submodule update --init --recursive
```

#### macOS

```sh
make run
```

#### Windows (manual build)

```sh
# Shaders
mkdir -p build/shaders
glslc native/shaders/shader.vert -o build/shaders/vert.spv
glslc native/shaders/shader.frag -o build/shaders/frag.spv
glslc native/shaders/ui.vert -o build/shaders/ui_vert.spv
glslc native/shaders/ui.frag -o build/shaders/ui_frag.spv
glslc native/shaders/shadow.vert -o build/shaders/shadow_vert.spv
glslc native/shaders/shadow_point.vert -o build/shaders/shadow_point_vert.spv
glslc native/shaders/shadow_point.frag -o build/shaders/shadow_point_frag.spv

# Renderer DLL
cmake -S native -B build/native -DCMAKE_TOOLCHAIN_FILE=C:/vcpkg/scripts/buildsystems/vcpkg.cmake
cmake --build build/native --config Release --target renderer

# Physics DLL
cmake -S native/joltc -B build/physics -DJPH_BUILD_SHARED=ON -DJPH_SAMPLES=OFF -DCMAKE_BUILD_TYPE=Release
cmake --build build/physics --config Release --target joltc
cp build/physics/bin/Release/joltc.dll build/

# C# build and run
dotnet build Viewer.csproj -c Release
cp build/*.dll bin/Release/net10.0/
dotnet run --project Viewer.csproj -c Release --no-build
```

This compiles GLSL shaders to SPIR-V, builds the C++ shared library via CMake, builds the Jolt Physics library, compiles all C# assemblies, and launches the viewer.

### Controls

#### Player Camera (default)

| Input               | Action                             |
| ------------------- | ---------------------------------- |
| WASD                | Move player (camera-relative)      |
| SPACE               | Jump                               |
| ESC                 | Toggle cursor lock for mouse look  |
| Mouse (when locked) | Orbit camera yaw/pitch             |
| Q / E               | Camera yaw                         |
| R / F               | Camera pitch                       |
| Scroll wheel        | Zoom in/out (third-person)         |
| TAB                 | Toggle first-person / third-person |

The player rotates automatically to face the move direction.

#### Free Camera (debug, optional)

| Input               | Action                                          |
| ------------------- | ----------------------------------------------- |
| 0                   | Activate free camera (debug mode only)          |
| 1                   | Deactivate free camera, return to player camera |
| WASD                | Fly forward/back/left/right                     |
| Q / E               | Fly down / up                                   |
| Mouse (when locked) | Look around                                     |
| ESC                 | Toggle cursor lock                              |

To enable free camera, register `Systems.FreeCameraSystem` in `game_logic/Game.cs` (it is disabled by default).

#### Global

| Input | Action                                                            |
| ----- | ----------------------------------------------------------------- |
| F3    | Toggle debug overlay (FPS, DT, entity count, collider wireframes) |

## Architecture

```
C# Engine (managed/)                C++ Renderer (native/)         Physics (native/joltc/)
  core/       World, Components       renderer/  Vulkan core          Jolt Physics C API
  rendering/  NativeBridge             scene/     Mesh, Entity         libjoltc.dylib/.dll
  physics/    PhysicsBridge, World     ui/        Text overlay         (git submodule)
  runtime/    Viewer, HotReload        shaders/   GLSL → SPIR-V
C# Game (game_logic/)                  bridge.cpp (extern "C")
  Game.cs, systems/*.cs
       └──── P/Invoke (DllImport) ────→
```

The C# side owns the game loop and all ECS logic. Each frame it queries entities, runs systems in order, and pushes transforms and light data to the native renderer. The C++ side manages all GPU resources, shader pipelines, and draw calls.

### ECS Pattern

- **Components** — Plain C# classes (data only): `Color`, `Transform`, `MeshComponent`, `Movable`, `Light`, `Camera`, `Rigidbody`, `Collider`, `Hierarchy`, `DebugColor`
- **Systems** — Static methods in `game_logic/systems/` (one file per system, `partial class Systems` pattern):
  `InputMovement` → `Timer` → `Physics` → `CameraFollow` → `LightSync` → `HierarchyTransform` → `DebugOverlay` → `DebugColliderRender` → `RenderSync`
- `FreeCameraSystem` is optional and can be inserted before `CameraFollowSystem`
- **World** — Manages entity lifecycles, component storage, system registration, and delta time

System execution order matters — `RenderSyncSystem` must always run last. Systems are registered in `game_logic/Game.cs`.

### Adding a New Native Function

Changes are required in three places:

1. `native/renderer.h` + appropriate `.cpp` in `renderer/`, `scene/`, or `ui/` — Implementation
2. `native/bridge.cpp` — `extern "C"` wrapper
3. `managed/rendering/NativeBridge.cs` — `[DllImport("renderer")]` declaration

New engine C# files go in the appropriate `managed/` subdirectory (add to `MANAGED_CS` and `ENGINE_CS` in the Makefile). New game system files go in `game_logic/systems/` (add to `GAMELOGIC_CS_FILES` and `GAMELOGIC_CS` in the Makefile).

### IDE Setup

The repo includes `SaFiEngine.sln` and `.csproj` files for C# IntelliSense (autocomplete, go-to-definition). These are used by the IDE only — the actual build uses `mcs` via the Makefile. Run `dotnet restore` once after cloning to generate the project assets the language server needs.

## Make Targets

| Target         | Description                                             |
| -------------- | ------------------------------------------------------- |
| `make run`     | Build everything and run the viewer                     |
| `make dev`     | Build and run with hot reload                           |
| `make viewer`  | Build shaders + C++ dylib + physics dylib + C# exe      |
| `make app`     | Build macOS `.app` bundle                               |
| `make shaders` | Compile GLSL shaders to SPIR-V only                     |
| `make install` | Build engine and install `safi` CLI to `~/.safi-engine` |
| `make clean`   | Remove all build artifacts                              |
| `make help`    | Show available targets                                  |

## CLI Commands (`safi`)

| Command                                                   | Description                                       |
| --------------------------------------------------------- | ------------------------------------------------- |
| `safi install`                                            | Build engine and install (same as `make install`) |
| `safi new <name> [--template first-person\|third-person]` | Scaffold a new game project                       |
| `safi run`                                                | Compile and run the game                          |
| `safi dev`                                                | Hot reload mode                                   |
| `safi build`                                              | Build macOS `.app` bundle                         |
| `safi clean`                                              | Remove `build/`                                   |
| `safi help`                                               | Show available commands                           |

## Project Structure

```
.
├── Makefile                             # Build automation
├── SaFiEngine.sln                       # Solution file (IDE IntelliSense only)
├── build-app.sh                         # macOS .app packaging script
├── native/
│   ├── renderer.h                       # VulkanRenderer class declaration
│   ├── bridge.cpp                       # C-linkage P/Invoke bridge
│   ├── CMakeLists.txt                   # CMake config for shared library
│   ├── renderer/                        # Core Vulkan implementation
│   │   ├── renderer.cpp                 #   Init, cleanup, renderFrame, camera, lighting, shadows
│   │   ├── vulkan_init.cpp              #   Instance, device, swapchain, pipelines, descriptors
│   │   └── vulkan_util.cpp              #   Buffers, images, shader modules
│   ├── scene/                           # Scene objects
│   │   ├── mesh.cpp                     #   glTF loading, procedural primitives
│   │   ├── entity.cpp                   #   Entity pool, debug entities
│   │   └── material.cpp                 #   Textures, samplers
│   ├── ui/                              # UI overlay
│   │   └── ui.cpp                       #   Pipeline, font atlas, text rendering
│   ├── shaders/
│   │   ├── shader.vert                  # 3D scene vertex shader
│   │   ├── shader.frag                  # 3D scene fragment shader (Blinn-Phong + shadows)
│   │   ├── shadow.vert                  # Shadow map vertex shader (directional/spot)
│   │   ├── shadow_point.vert            # Point shadow cubemap vertex shader
│   │   ├── shadow_point.frag            # Point shadow cubemap fragment shader
│   │   ├── ui.vert                      # UI vertex shader (2D pixel-to-NDC)
│   │   └── ui.frag                      # UI fragment shader (font atlas sampling)
│   ├── joltc/                           # Jolt Physics C API (git submodule)
│   └── vendor/
│       ├── cgltf.h                      # glTF 2.0 parsing library
│       ├── stb_truetype.h               # Font rasterization library
│       └── stb_image.h                  # Image decoding library
├── managed/                             # ENGINE (stable, user doesn't edit)
│   ├── SaFiEngine.csproj               # Project file (IDE IntelliSense only)
│   ├── core/
│   │   ├── World.cs                     # ECS world: entities, components, systems
│   │   ├── Components.cs                # Transform, MeshComponent, Light, Camera, Rigidbody, Collider, etc.
│   │   └── FreeCameraState.cs           # Static state for the debug free camera
│   ├── rendering/
│   │   └── NativeBridge.cs              # P/Invoke bindings to C++ renderer
│   ├── physics/
│   │   ├── PhysicsBridge.cs             # P/Invoke bindings to joltc physics library
│   │   └── PhysicsWorld.cs              # Jolt Physics lifecycle, body tracking, fixed timestep
│   └── runtime/
│       ├── Viewer.cs                    # Entry point — calls Game.Setup(), runs game loop
│       └── HotReload.cs                 # File watcher + recompiler (dev mode)
├── game_logic/                          # GAME CODE (user edits these)
│   ├── GameLogic.csproj                 # Project file (IDE IntelliSense only)
│   ├── Game.cs                          # Scene setup + system registration
│   ├── GameConstants.cs                 # Tunable config values (debug, sensitivity, speed)
│   └── systems/                         # One file per system (partial class pattern)
│       ├── InputMovementSystem.cs
│       ├── TimerSystem.cs
│       ├── PhysicsSystem.cs
│       ├── CameraSystems.cs
│       ├── LightSyncSystem.cs
│       ├── HierarchyTransformSystem.cs
│       ├── DebugSystems.cs
│       └── RenderSyncSystem.cs
├── cli/
│   └── safi                             # CLI script (safi new/run/dev/build)
├── templates/                           # Starter files for safi new
│   └── game_logic/                      #   first-person/ and third-person/ templates
├── assets/
│   └── fonts/
│       └── RobotoMono-Regular.ttf       # Monospace font for debug overlay
├── models/                              # glTF models (.glb)
├── docs/                                # Rspress documentation site
├── plans/                               # Roadmap and planning docs
└── build/                               # Generated build artifacts
```

## Documentation

The project includes an [Rspress](https://rspress.dev/) documentation site covering architecture, ECS usage, features, and the roadmap:

```sh
cd docs && bun install && bun run dev    # Dev server
cd docs && bun run build                 # Production build
```

## Roadmap

The [full roadmap](plans/features.md) tracks 100+ planned features across rendering (PBR, post-processing), animation (skeletal, blending), physics (collision callbacks), scene management, audio, UI, AI, and cross-platform support including web export.

## Support

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/J3J11RP7T5)
