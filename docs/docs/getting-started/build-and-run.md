# Build & Run

## Quick Build

```bash
make clean && make run
```

This compiles shaders, builds the C++ shared library, builds the physics library, compiles all C# files, and launches the viewer.

## Build Targets

| Command        | Description                                                    |
| -------------- | -------------------------------------------------------------- |
| `make run`     | Build everything and run the Vulkan viewer                     |
| `make dev`     | Build and run with hot reload (edit C# game logic live)        |
| `make viewer`  | Build shaders + C++ dylib + physics dylib + C# exe (no run)    |
| `make app`     | Build macOS `.app` bundle                                      |
| `make shaders` | Compile GLSL shaders to SPIR-V only                            |
| `make clean`   | Remove all build artifacts (`build/`, `compile_commands.json`) |
| `make help`    | Show available targets                                         |

### `make run`

The primary development command. Builds all four stages (shaders, C++ renderer, physics library, C# executable) then launches:

```bash
DYLD_LIBRARY_PATH=build:/opt/homebrew/lib \
VK_ICD_FILENAMES=/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json \
    mono build/Viewer.exe
```

- `DYLD_LIBRARY_PATH` — locates `librenderer.dylib` and `libjoltc.dylib` in `build/`, plus MoltenVK/GLFW in `/opt/homebrew/lib`
- `VK_ICD_FILENAMES` — tells the Vulkan loader where to find the MoltenVK ICD (note: `/etc/` not `/share/` on Homebrew)

### `make dev`

Splits C# into three assemblies for live code reloading:

| Assembly        | Contents                        | Reloadable? |
| --------------- | ------------------------------- | ----------- |
| `Engine.dll`    | World, Components, NativeBridge | No          |
| `GameLogic.dll` | Game.cs, systems/\*.cs          | Yes         |
| `ViewerDev.exe` | Viewer + HotReload              | No          |

Save any file in `game_logic/` and the engine auto-recompiles and reloads your game code without restarting. See [Hot Reload](/features/hot-reload) for details.

### `make viewer`

Builds everything without running. Useful for checking compilation without launching the window:

```bash
make viewer  # build only
make run     # build + run
```

### `make app`

Creates a self-contained macOS `.app` bundle with all dylibs and the Mono runtime embedded:

```bash
make app
open build/Viewer.app
```

### `make shaders`

Compiles only GLSL shaders to SPIR-V. Useful during shader development:

```bash
make shaders
```

Compiles these shaders:

| Source                             | Output                                | Purpose                      |
| ---------------------------------- | ------------------------------------- | ---------------------------- |
| `native/shaders/shader.vert`       | `build/shaders/vert.spv`              | 3D scene vertex shader       |
| `native/shaders/shader.frag`       | `build/shaders/frag.spv`              | 3D scene fragment shader     |
| `native/shaders/ui.vert`           | `build/shaders/ui_vert.spv`           | UI overlay vertex shader     |
| `native/shaders/ui.frag`           | `build/shaders/ui_frag.spv`           | UI overlay fragment shader   |
| `native/shaders/shadow.vert`       | `build/shaders/shadow_vert.spv`       | Shadow map vertex shader     |
| `native/shaders/shadow_point.vert` | `build/shaders/shadow_point_vert.spv` | Point shadow vertex shader   |
| `native/shaders/shadow_point.frag` | `build/shaders/shadow_point_frag.spv` | Point shadow fragment shader |

### `make clean`

Removes all build artifacts:

```bash
make clean  # removes build/ and compile_commands.json
```

## Build Pipeline

The build has four stages that run in dependency order:

```
1. GLSL → SPIR-V        (glslc)
2. C++ → librenderer.dylib  (CMake + clang++)
3. Jolt → libjoltc.dylib    (CMake, first build fetches JoltPhysics ~1 min)
4. C# → Viewer.exe          (mcs)
```

Stage 3 only runs on first build or after `make clean`. Subsequent builds skip it if the physics library already exists.

## What the Build Does

1. **Compiles shaders** — `glslc` compiles 7 GLSL files (scene, UI, shadow) to SPIR-V
2. **Builds C++ renderer** — CMake compiles renderer code into `build/librenderer.dylib`
3. **Builds physics** — CMake compiles joltc into `build/libjoltc.dylib`
4. **Compiles C#** — `mcs` compiles all `.cs` files into `build/Viewer.exe`
5. **Links at runtime** — `mono Viewer.exe` loads both `.dylib` files via P/Invoke
