# Build & Compilation

## Makefile Targets

| Target         | Description                                                    |
| -------------- | -------------------------------------------------------------- |
| `make viewer`  | Build shaders + C++ dylib + physics dylib + C# assemblies      |
| `make run`     | Build everything and run the viewer                            |
| `make dev`     | Build and run with hot reload (edit game logic live)           |
| `make app`     | Build macOS .app bundle                                        |
| `make shaders` | Compile GLSL shaders to SPIR-V only                            |
| `make test`    | Run engine smoke tests                                         |
| `make install` | Build engine + install safi CLI to `~/.safi-engine/`           |
| `make clean`   | Remove all build artifacts (`build/`, `compile_commands.json`) |

`make run` is the primary development command. `make dev` enables hot reload for game logic.

## Shader Compilation

GLSL shaders are compiled to SPIR-V using `glslc` (Vulkan SDK tool):

```makefile
$(VERT_SPV): native/shaders/shader.vert | $(SHADER_DIR)
    glslc $< -o $@

$(FRAG_SPV): native/shaders/shader.frag | $(SHADER_DIR)
    glslc $< -o $@

$(UI_VERT_SPV): native/shaders/ui.vert | $(SHADER_DIR)
    glslc $< -o $@

$(UI_FRAG_SPV): native/shaders/ui.frag | $(SHADER_DIR)
    glslc $< -o $@
```

Input files in `native/shaders/`, output in `build/shaders/`:
| Source | Output | Purpose |
|--------|--------|---------|
| `shader.vert` | `build/shaders/vert.spv` | 3D scene vertex shader |
| `shader.frag` | `build/shaders/frag.spv` | 3D scene fragment shader (Blinn-Phong + shadows) |
| `ui.vert` | `build/shaders/ui_vert.spv` | UI overlay vertex shader |
| `ui.frag` | `build/shaders/ui_frag.spv` | UI overlay fragment shader |
| `shadow.vert` | `build/shaders/shadow_vert.spv` | Shadow map depth-only vertex shader |
| `shadow_point.vert` | `build/shaders/shadow_point_vert.spv` | Point light cubemap shadow vertex shader |
| `shadow_point.frag` | `build/shaders/shadow_point_frag.spv` | Point light cubemap shadow fragment shader |

## CMake Configuration

`native/CMakeLists.txt` builds the shared library:

```cmake
cmake_minimum_required(VERSION 3.20)
project(renderer LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 17)

find_package(Vulkan REQUIRED)
find_package(glfw3 REQUIRED)
find_package(glm REQUIRED)

add_library(renderer SHARED
    renderer/renderer.cpp
    renderer/vulkan_init.cpp
    renderer/vulkan_util.cpp
    scene/mesh.cpp
    scene/entity.cpp
    scene/material.cpp
    ui/ui.cpp
    bridge.cpp
)

target_include_directories(renderer PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/vendor)

target_link_libraries(renderer PRIVATE
    Vulkan::Vulkan
    glfw
    glm::glm
    "-framework Cocoa"
    "-framework IOKit"
)
```

Output: `build/librenderer.dylib`

The Makefile runs CMake with `CMAKE_EXPORT_COMPILE_COMMANDS=ON` and symlinks `compile_commands.json` to the repo root for IDE intellisense.

**Dependencies** (installed via Homebrew):

- Vulkan SDK (includes `glslc`, Vulkan headers, MoltenVK)
- GLFW 3
- GLM

**Vendor headers** (in `native/vendor/`, no separate build):

- `cgltf.h` — glTF 2.0 parser (single-header, needs `#define CGLTF_IMPLEMENTATION` in one .cpp)
- `stb_truetype.h` — TrueType font rasterizer (needs `#define STB_TRUETYPE_IMPLEMENTATION`)
- `stb_image.h` — Image decoder (needs `#define STB_IMAGE_IMPLEMENTATION`)

Each `#define` lives in a separate `.cpp` file: `CGLTF_IMPLEMENTATION` in `scene/mesh.cpp`, `STB_IMAGE_IMPLEMENTATION` in `scene/material.cpp`, `STB_TRUETYPE_IMPLEMENTATION` in `ui/ui.cpp`.

## C# Compilation

The project uses `dotnet build` with three `.csproj` files:

```
managed/SaFiEngine.csproj      → Library (Engine DLLs) + Arch NuGet ref
game_logic/GameLogic.csproj    → Library (GameLogic.dll) refs Engine
Viewer.csproj (root)           → Exe, refs Engine + GameLogic
tests/Tests.csproj             → Exe, refs Engine (smoke tests)
```

The Makefile runs:

```makefile
viewer: shaders dylib joltc
    dotnet build Viewer.csproj -c Release
```

Game logic files in `game_logic/` are auto-discovered by `dotnet build` (default compile items). Engine files in `managed/` use explicit `<Compile Include="...">` entries in `managed/SaFiEngine.csproj`.

## Dev Mode (Hot Reload)

`make dev` uses collectible `AssemblyLoadContext` for true assembly unloading. Only `GameLogic.dll` is hot-reloadable; engine assemblies (`SaFiEngine.dll`, `Arch.dll`) are stable. A `FileSystemWatcher` monitors `game_logic/` for `.cs` changes, recompiles, loads the new assembly, resets the world, and re-invokes `Game.Setup(world)`. See [Hot Reload](../features/hot-reload) for details.

## Runtime Environment

`make run` sets environment variables before executing:

```bash
DYLD_LIBRARY_PATH=build:/opt/homebrew/lib \
VK_ICD_FILENAMES=/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json \
    dotnet run --project Viewer.csproj -c Release --no-build
```

- `DYLD_LIBRARY_PATH` — locates `librenderer.dylib` and `libjoltc.dylib` (in `build/`) and MoltenVK/GLFW (in `/opt/homebrew/lib`)
- `VK_ICD_FILENAMES` — tells the Vulkan loader where to find the MoltenVK ICD. Note: the path is under `/etc/` not `/share/` (Homebrew-specific)

:::tip Where to Edit
**Adding a new shader**: Create the `.vert`/`.frag` file in `native/shaders/`. In the `Makefile`, add a new SPV variable (e.g., `NEW_VERT_SPV`), add a compilation rule, and add it to the `shaders:` dependency list.

**Adding a new C++ source file**: Add it to `add_library(renderer SHARED ...)` in `native/CMakeLists.txt`. CMake will pick it up on next build.

**Adding a new C# game file**: Add to `game_logic/` or `game_logic/systems/`. Auto-discovered by `dotnet build` and hot reload.

**Adding a new C# engine file**: Add to the appropriate `managed/` subdirectory and include it in `managed/SaFiEngine.csproj` `<Compile>` items.
:::
