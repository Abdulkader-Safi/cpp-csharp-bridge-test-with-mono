# Build & Run

## Quick Build

```bash
make clean && make run
```

This compiles shaders, builds the C++ shared library, builds the physics library, compiles all C# assemblies, and launches the viewer.

## Build Targets

| Command        | Description                                                        |
| -------------- | ------------------------------------------------------------------ |
| `make run`     | Build everything and run the Vulkan viewer                         |
| `make dev`     | Build and run with hot reload (edit C# game logic live)            |
| `make viewer`  | Build shaders + C++ dylib + physics dylib + C# assemblies (no run) |
| `make app`     | Build macOS `.app` bundle                                          |
| `make shaders` | Compile GLSL shaders to SPIR-V only                                |
| `make test`    | Run engine smoke tests                                             |
| `make install` | Build engine + install safi CLI to `~/.safi-engine/`               |
| `make clean`   | Remove all build artifacts (`build/`, `compile_commands.json`)     |

### `make run`

The primary development command. Builds all four stages (shaders, C++ renderer, physics library, C# assemblies) then launches.

**macOS:**

```bash
DYLD_LIBRARY_PATH=build:/opt/homebrew/lib \
VK_ICD_FILENAMES=/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json \
    dotnet run --project Viewer.csproj -c Release --no-build
```

- `DYLD_LIBRARY_PATH` — locates `librenderer.dylib` and `libjoltc.dylib` in `build/`, plus MoltenVK/GLFW in `/opt/homebrew/lib`
- `VK_ICD_FILENAMES` — tells the Vulkan loader where to find the MoltenVK ICD (note: `/etc/` not `/share/` on Homebrew)

**Windows:**

On Windows, DLLs are found by placing them next to the executable or on `PATH`. The Makefile auto-detects the platform and adjusts paths accordingly. No `DYLD_LIBRARY_PATH` or `VK_ICD_FILENAMES` is needed — Windows uses native Vulkan drivers directly.

### `make dev`

Live code reloading for `game_logic/`. Save any `.cs` file and the engine auto-recompiles and reloads your game code without restarting. Only `GameLogic.dll` is hot-reloadable; engine assemblies remain stable. See [Hot Reload](/features/hot-reload) for details.

### `make viewer`

Builds everything without running. Useful for checking compilation without launching the window:

```bash
make viewer  # build only
make run     # build + run
```

### `make app`

Creates a self-contained macOS `.app` bundle:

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

### `make test`

Runs the engine smoke tests:

```bash
make test
```

### `make clean`

Removes all build artifacts:

```bash
make clean  # removes build/ and compile_commands.json
```

## Build Pipeline

The build has four stages that run in dependency order:

| Stage       | macOS Output              | Windows Output        | Tool                                       |
| ----------- | ------------------------- | --------------------- | ------------------------------------------ |
| 1. Shaders  | `build/shaders/*.spv`     | `build/shaders/*.spv` | `glslc`                                    |
| 2. Renderer | `build/librenderer.dylib` | `build/renderer.dll`  | CMake + clang++/MSVC                       |
| 3. Physics  | `build/libjoltc.dylib`    | `build/joltc.dll`     | CMake (fetches JoltPhysics on first build) |
| 4. C#       | `.dll` assemblies         | `.dll` assemblies     | `dotnet build`                             |

Stage 3 only runs on first build or after `make clean`. Subsequent builds skip it if the physics library already exists.

### Windows Manual Build

If `make` is not available on Windows, you can build each stage manually:

```bash
# 1. Shaders
mkdir -p build/shaders
glslc native/shaders/shader.vert -o build/shaders/vert.spv
glslc native/shaders/shader.frag -o build/shaders/frag.spv
glslc native/shaders/ui.vert -o build/shaders/ui_vert.spv
glslc native/shaders/ui.frag -o build/shaders/ui_frag.spv
glslc native/shaders/shadow.vert -o build/shaders/shadow_vert.spv
glslc native/shaders/shadow_point.vert -o build/shaders/shadow_point_vert.spv
glslc native/shaders/shadow_point.frag -o build/shaders/shadow_point_frag.spv

# 2. Renderer DLL
cmake -S native -B build/native -DCMAKE_TOOLCHAIN_FILE=C:/vcpkg/scripts/buildsystems/vcpkg.cmake
cmake --build build/native --config Release --target renderer

# 3. Physics DLL
cmake -S native/joltc -B build/physics -DJPH_BUILD_SHARED=ON -DJPH_SAMPLES=OFF -DCMAKE_BUILD_TYPE=Release
cmake --build build/physics --config Release --target joltc
cp build/physics/bin/Release/joltc.dll build/

# 4. C# build and run
dotnet build Viewer.csproj -c Release
cp build/*.dll bin/Release/net10.0/
dotnet run --project Viewer.csproj -c Release --no-build
```

## What the Build Does

1. **Compiles shaders** — `glslc` compiles 7 GLSL files (scene, UI, shadow) to SPIR-V
2. **Builds C++ renderer** — CMake compiles renderer code into `build/librenderer.dylib` (macOS) or `build/renderer.dll` (Windows)
3. **Builds physics** — CMake compiles joltc into `build/libjoltc.dylib` (macOS) or `build/joltc.dll` (Windows)
4. **Compiles C#** — `dotnet build` compiles all `.csproj` projects (Engine, GameLogic, Viewer)
5. **Links at runtime** — the .NET runtime loads native libraries via P/Invoke
