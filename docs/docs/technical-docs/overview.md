# Architecture Overview

This page describes the high-level architecture of the Safi Engine: how C# game logic communicates with the C++ Vulkan renderer, what each file is responsible for, and how the build pipeline produces a running application.

## High-Level Architecture

The engine is split into two language domains. C# (running on .NET/CoreCLR) owns the main loop, ECS world, and all gameplay logic. C++ owns the Vulkan rendering backend. The two sides communicate exclusively through P/Invoke -- a foreign-function interface where C# calls `extern "C"` functions exported from a shared library.

```
C# Engine (managed/)            C++ VulkanRenderer (native/)
  World, Components, Bridge
C# Game (game_logic/)
  Scene setup, Systems       ──P/Invoke──>  GPU resources
  Per-frame logic            ──────────>    Draw calls
  NativeBridge.cs            ──DllImport──> bridge.cpp (extern "C")
```

Data flows **one direction**: C# tells C++ what to render. The native side never calls back into managed code. Every frame, C# systems iterate over ECS components and issue bridge calls to set transforms, update lights, submit UI vertices, and trigger the draw. The C++ side translates these into Vulkan command buffers.

A separate P/Invoke boundary exists for physics: `PhysicsBridge.cs` calls into `libjoltc.dylib` (built from the `native/joltc/` submodule). The `PhysicsWorld` singleton manages the Jolt lifecycle, and `PhysicsSystem` (in game logic) creates bodies, steps the simulation, and syncs transforms back to ECS.

## File Map

| File                                        | Purpose                                                                                                                                                                                                                                        |
| ------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `native/renderer.h`                         | `VulkanRenderer` class declaration and all GPU-facing struct definitions (`Vertex`, `UIVertex`, `GpuLight`, `LightUBO`, etc.). Also defines `MAX_LIGHTS` (8) and light type constants.                                                         |
| `native/renderer/renderer.cpp`              | Core Vulkan renderer: init, cleanup, renderFrame, camera, input, time, lighting UBO updates, and the per-frame render loop.                                                                                                                    |
| `native/renderer/vulkan_init.cpp`           | Vulkan setup: instance/device/swapchain creation, render passes, all five graphics pipelines, sync objects.                                                                                                                                    |
| `native/renderer/vulkan_util.cpp`           | Vulkan utilities: buffer/image creation, layout transitions, shader module loading.                                                                                                                                                            |
| `native/scene/mesh.cpp`                     | Mesh loading (glTF via cgltf), procedural primitives (box, sphere, plane, cylinder, capsule), combined vertex/index buffer management. `#define CGLTF_IMPLEMENTATION` lives here.                                                              |
| `native/scene/entity.cpp`                   | Entity pool management and debug entity tracking.                                                                                                                                                                                              |
| `native/scene/material.cpp`                 | Texture loading (stb_image), material/descriptor management, default texture, sampler. `#define STB_IMAGE_IMPLEMENTATION` lives here.                                                                                                          |
| `native/ui/ui.cpp`                          | UI overlay pipeline, font atlas baking (stb_truetype), UI vertex buffer management, text rendering. `#define STB_TRUETYPE_IMPLEMENTATION` lives here.                                                                                          |
| `native/bridge.cpp`                         | `extern "C"` wrappers that delegate to a file-static `g_renderer` instance of `VulkanRenderer`. Each function is a thin try/catch shell around the corresponding method. This is the only translation unit that C# can see.                    |
| `native/shaders/shader.vert`                | 3D vertex shader. Reads a UBO containing `view` and `proj` matrices, receives the per-entity `model` matrix via push constant. Outputs world-space position, normal, vertex color, and UV coordinates to the fragment stage.                   |
| `native/shaders/shader.frag`                | 3D fragment shader. Implements Blinn-Phong shading with support for up to 8 dynamic lights (directional, point, spot). Samples a base color texture and combines it with per-vertex color and lighting.                                        |
| `native/shaders/ui.vert`                    | UI vertex shader. Converts pixel coordinates to NDC using a `screenSize` vec2 push constant. Passes through UV and vertex color.                                                                                                               |
| `native/shaders/ui.frag`                    | UI fragment shader. Samples an `R8_UNORM` font atlas texture, multiplies the single-channel alpha by the vertex color, and outputs for alpha blending.                                                                                         |
| `native/shaders/shadow.vert`                | Shadow map vertex shader. Depth-only for directional/spot lights into 2D shadow maps. No fragment shader (automatic depth write).                                                                                                              |
| `native/shaders/shadow_point.vert`          | Point shadow vertex shader. Transforms vertices for cubemap face rendering.                                                                                                                                                                    |
| `native/shaders/shadow_point.frag`          | Point shadow fragment shader. Writes linear distance from the light for omnidirectional shadow comparison.                                                                                                                                     |
| `native/CMakeLists.txt`                     | CMake configuration. Links against Vulkan, GLFW, and GLM. Produces `librenderer.dylib`. Enables `VK_KHR_portability_enumeration` for MoltenVK compatibility. Generates `compile_commands.json` for IDE intellisense.                           |
| `native/vendor/`                            | Header-only third-party libraries: `cgltf.h` (glTF 2.0 parsing), `stb_truetype.h` (TrueType font rasterization), `stb_image.h` (image decoding for textures). Each requires a `#define *_IMPLEMENTATION` in exactly one `.cpp` file.           |
| `managed/runtime/Viewer.cs`                 | Application entry point. Creates the ECS `World`, calls `Game.Setup(world)`, and runs the main loop.                                                                                                                                           |
| `managed/core/World.cs`                     | ECS world: wraps Arch ECS for entity creation/despawning, component storage, `Query()`, and system registration (`IGameSystem`).                                                                                                               |
| `managed/core/Scripting.cs`                 | Scripting contracts and decorators: `IGameSystem`, `IFeatureModule`, `DelegateGameSystem`, `ConditionalSystemDecorator`, `ExceptionShieldSystemDecorator`.                                                                                     |
| `managed/core/Components.cs`                | All component definitions (C# structs, data only). Includes `Color` (RGBA with hex string support), `Transform`, `MeshComponent`, `Camera`, `Light`, `Hierarchy`, `Rigidbody`, `Collider` (with `DebugColor`), `MoveSpeedModifier`, etc.       |
| `managed/rendering/NativeBridge.cs`         | C# P/Invoke declarations (`[DllImport("renderer")]`) for every function exported by `bridge.cpp`. Also defines GLFW key/mouse constants used by input systems.                                                                                 |
| `managed/physics/PhysicsBridge.cs`          | C# P/Invoke declarations (`[DllImport("joltc")]`) for the Jolt Physics C API. Defines blittable structs (`JPH_Vec3`, `JPH_RVec3`, `JPH_Quat`, `JPH_Plane`, `JPH_PhysicsSystemSettings`) and enums (`JPH_MotionType`, `JPH_Activation`).        |
| `managed/physics/PhysicsWorld.cs`           | Singleton managing the Jolt Physics lifecycle: init, fixed-timestep stepping, body creation/removal, position/rotation readback, and shutdown. Survives hot reloads (engine layer).                                                            |
| `managed/core/FreeCameraState.cs`           | Static state for the debug free camera.                                                                                                                                                                                                        |
| `managed/runtime/HotReload.cs`              | File watcher + recompiler for dev mode. Watches `game_logic/` for changes, recompiles `GameLogic.dll`, then resets the world and re-runs `Game.Setup` for full scene re-initialization.                                                        |
| `game_logic/Game.cs`                        | Scene setup entry point. `Game.Setup(world)` spawns entities, configures components, and registers feature modules.                                                                                                                            |
| `game_logic/features/GameFeatureModules.cs` | Feature module composition for the runtime system pipeline (core gameplay, camera, scene sync, debug, render).                                                                                                                                 |
| `game_logic/systems/*.cs`                   | System implementations (`static void` methods on `partial class Systems`). One file per system, invoked through decorated module registration.                                                                                                 |
| `game_logic/GameConstants.cs`               | Tunable config values (debug mode, camera sensitivity, movement speed).                                                                                                                                                                        |
| `Makefile`                                  | Top-level build orchestration: shader compilation, CMake invocation, `dotnet build`, and the `run` target that sets environment variables and launches the application.                                                                         |
| `SaFiEngine.sln`                            | Solution file at repo root. Used by IDEs (VS Code C# Dev Kit, OmniSharp) to discover the C# projects and by `dotnet build`.                                                                                                                    |
| `managed/SaFiEngine.csproj`                 | .NET library project for the engine. Targets `net10.0`, includes the Arch ECS NuGet package. Used by `dotnet build` and IDE IntelliSense.                                                                                                       |

## Build Pipeline

Running `make run` executes four steps in sequence:

### 1. Shader Compilation

```
glslc native/shaders/shader.vert       → build/shaders/vert.spv
glslc native/shaders/shader.frag       → build/shaders/frag.spv
glslc native/shaders/ui.vert           → build/shaders/ui_vert.spv
glslc native/shaders/ui.frag           → build/shaders/ui_frag.spv
glslc native/shaders/shadow.vert       → build/shaders/shadow_vert.spv
glslc native/shaders/shadow_point.vert → build/shaders/shadow_point_vert.spv
glslc native/shaders/shadow_point.frag → build/shaders/shadow_point_frag.spv
```

`glslc` compiles each GLSL file to SPIR-V. The binaries land in `build/shaders/` where the renderer loads them at init.

### 2. Native Library Build

```
cmake -S native -B build/native -DCMAKE_EXPORT_COMPILE_COMMANDS=ON
cmake --build build/native
```

CMake configures and builds the C++ code into `build/librenderer.dylib`. A symlink to `compile_commands.json` is placed at the repo root for IDE support.

### 3. C# Compilation

```
dotnet build Viewer.csproj -c Release
```

This builds three projects via `dotnet build`:

| Project | Output | Description |
|---------|--------|-------------|
| `managed/SaFiEngine.csproj` | `SaFiEngine.dll` | Engine library + Arch ECS NuGet |
| `game_logic/GameLogic.csproj` | `GameLogic.dll` | Game code (auto-discovers all `.cs` files) |
| `Viewer.csproj` | Executable | Entry point, references both libraries |

Engine files in `managed/` use explicit `<Compile Include="...">` entries. Game files in `game_logic/` are auto-discovered by `dotnet build` (default compile items).

### 4. Run

```bash
DYLD_LIBRARY_PATH=build:/opt/homebrew/lib \
VK_ICD_FILENAMES=/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json \
    dotnet run --project Viewer.csproj -c Release --no-build
```

`DYLD_LIBRARY_PATH` tells the runtime where to find `librenderer.dylib` and `libjoltc.dylib` (in `build/`) and GLFW/MoltenVK (from Homebrew). `VK_ICD_FILENAMES` points Vulkan's loader to the MoltenVK ICD so that Vulkan runs on top of Metal.

## Pipeline Architecture

The renderer runs **five graphics pipelines** across **two render passes** with different pipeline states.

### Shadow Pass (runs first, depth-only)

#### Shadow Pipeline

Depth-only rendering for directional and spot lights into 2D shadow maps.

| Setting        | Value                                              |
| -------------- | -------------------------------------------------- |
| Shader         | `shadow.vert` (no fragment shader, auto depth)     |
| Face culling   | None (`VK_CULL_MODE_NONE`)                         |
| Depth bias     | Enabled                                            |

#### Point Shadow Pipeline

Depth into cubemap faces (6 passes per point light) for omnidirectional shadows.

| Setting        | Value                                                          |
| -------------- | -------------------------------------------------------------- |
| Shaders        | `shadow_point.vert`, `shadow_point.frag`                       |
| Output         | Fragment writes linear distance for omnidirectional comparison  |

### Main Pass (color + depth)

#### 3D Scene Pipeline

| Setting        | Value                                                                      |
| -------------- | -------------------------------------------------------------------------- |
| Depth test     | Enabled (`VK_COMPARE_OP_LESS`)                                             |
| Face culling   | Back-face culling                                                          |
| Shading        | Blinn-Phong with up to 8 dynamic lights + shadow sampling                  |
| Vertex format  | `Vertex` -- position, normal, color, UV                                    |
| Descriptors    | Set 0: view/proj UBO, shadow UBOs, shadow map samplers. Set 1: light UBO. Set 2: base color texture sampler. |
| Push constants | `mat4 model` -- per-entity model matrix                                    |

#### Debug Wireframe Pipeline

| Setting        | Value                                                               |
| -------------- | ------------------------------------------------------------------- |
| Depth test     | Enabled (`VK_COMPARE_OP_LESS_OR_EQUAL`)                             |
| Depth write    | Disabled (wireframes don't occlude other objects)                   |
| Face culling   | None                                                                |
| Polygon mode   | `VK_POLYGON_MODE_LINE` (requires `fillModeNonSolid` device feature) |
| Vertex format  | Same `Vertex` as 3D pipeline                                        |
| Push constants | Same `mat4 model` as 3D pipeline                                    |

Renders only when the debug overlay is enabled. Debug entities are stored in a separate `debugEntities_` list and use meshes from the shared combined vertex/index buffers.

#### UI Overlay Pipeline

| Setting        | Value                                                                 |
| -------------- | --------------------------------------------------------------------- |
| Depth test     | Disabled                                                              |
| Face culling   | None                                                                  |
| Blending       | `SRC_ALPHA / ONE_MINUS_SRC_ALPHA` alpha blending                      |
| Vertex format  | `UIVertex` -- position, UV, color                                     |
| Descriptors    | `COMBINED_IMAGE_SAMPLER` bound to the font atlas (512x512 `R8_UNORM`) |
| Push constants | `vec2 screenSize` -- for pixel-to-NDC conversion                      |

Uses host-visible, persistently-mapped vertex buffers (one per frame-in-flight, max 4096 vertices) so C# can write UI vertices directly without staging copies. The font atlas is baked once at init from `assets/fonts/RobotoMono-Regular.ttf` using stb_truetype.

## Where to Edit

:::tip Where to Edit -- Adding a New Native Function
Every new function exposed to C# requires changes in **three files**:

1. **`native/renderer.h`** + the appropriate `.cpp` file in **`native/renderer/`**, **`native/scene/`**, or **`native/ui/`** -- Add the method to the `VulkanRenderer` class and implement it.
2. **`native/bridge.cpp`** -- Add an `extern "C"` wrapper that calls the new method on `g_renderer`, wrapped in a try/catch.
3. **`managed/rendering/NativeBridge.cs`** -- Add a `[DllImport("renderer")]` static extern declaration matching the C function signature.
   :::

:::tip Where to Edit -- Adding a New Shader

1. Create the `.vert` and/or `.frag` file in `native/shaders/`.
2. In the `Makefile`, add a new SPV variable (e.g., `MY_VERT_SPV = $(SHADER_DIR)/my_vert.spv`) and a corresponding compilation rule (`glslc $< -o $@`).
3. Add the new SPV target to the `shaders:` dependency list so it gets built automatically.
4. In the appropriate `.cpp` file (e.g., `renderer/vulkan_init.cpp` for pipelines, `renderer/renderer.cpp` for loading), load the new SPIR-V binary and create the pipeline that uses it.
   :::

:::tip Where to Edit -- Adding a New C# File
The project uses two folders for C# code:

- **Engine files** (`managed/`) -- Add to the appropriate subdirectory (`core/`, `rendering/`, `physics/`, or `runtime/`) and add the path to `managed/SaFiEngine.csproj` `<Compile Include="...">` entries. These are stable engine internals.
- **Game files** (`game_logic/`) -- Just create the file. `dotnet build` auto-discovers all `.cs` files via default compile items. Feature modules go in `game_logic/features/` and systems go in `game_logic/systems/` using the `partial class Systems` pattern. These are user-editable game logic files and are hot-reloadable with `make dev`.
:::
