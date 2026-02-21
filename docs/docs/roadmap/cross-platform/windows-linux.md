# Windows & Linux Builds

## Windows Support

:::tip Available
Windows support is implemented. The engine builds and runs on Windows with native Vulkan, MSVC, and vcpkg for dependency management.
:::

### What Changed for Windows

- **CMakeLists.txt** — Platform-conditional linking (macOS frameworks only on Apple), `RENDERER_EXPORTS` define for DLL export, `_USE_MATH_DEFINES`/`NOMINMAX` for MSVC compatibility, vcpkg toolchain support
- **renderer.h** — `RENDERER_API` macro (`__declspec(dllexport)` on Windows, empty on macOS)
- **bridge.cpp** — All `extern "C"` functions annotated with `RENDERER_API` for DLL symbol export
- **vulkan_init.cpp** — MoltenVK portability extensions (`VK_KHR_portability_enumeration`, `VK_KHR_portability_subset`) wrapped in `#ifdef __APPLE__`
- **Makefile** — Platform detection (`OS=Windows_NT`), conditional library names (`.dll` vs `.dylib`), vcpkg toolchain flag, no `DYLD_LIBRARY_PATH` on Windows

### Windows Prerequisites

- .NET SDK 10.0
- Visual Studio 2022 with "Desktop development with C++" workload
- CMake (>= 3.20)
- Vulkan SDK (includes `glslc`)
- vcpkg with `glfw3:x64-windows` and `glm:x64-windows`

See [Prerequisites](../../getting-started/prerequisites.md) for full setup instructions.

## Linux Support

:::info Planned
Linux builds are not yet implemented.
:::

### Planned Scope

- Linux build (GCC/Clang, native Vulkan)
- Package manager integration (apt, pacman)
- CI builds for all three platforms
