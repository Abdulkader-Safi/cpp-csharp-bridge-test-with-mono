# Prerequisites

## Required Tools

- **.NET SDK 10.0** — `dotnet` CLI for building and running C# code
- **C++ compiler** — clang++ (macOS) or MSVC (Windows) with C++17 support
- **CMake** (>= 3.20) — cross-platform build system
- **Vulkan SDK** — Vulkan headers, validation layers, and `glslc` shader compiler
- **GLFW** — windowing and input library
- **GLM** — OpenGL Mathematics library

## macOS (Homebrew)

```bash
# Install .NET SDK
brew install dotnet

# Install Vulkan SDK (includes glslc, MoltenVK)
brew install --cask vulkan-sdk

# Install GLFW and GLM
brew install glfw glm
```

Verify everything is installed:

```bash
dotnet --version     # .NET SDK (10.0+)
cmake --version      # CMake (3.20+)
glslc --version      # Shader compiler
brew list glfw glm   # Libraries
```

## Windows

### 1. .NET SDK 10.0

Download from [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0).

### 2. Visual Studio 2022

Download [Visual Studio 2022 Community](https://visualstudio.microsoft.com/downloads/) (free). In the installer, select the **"Desktop development with C++"** workload. This provides the MSVC compiler, Windows SDK, and C++ toolchain.

### 3. CMake

```bash
winget install Kitware.CMake
```

### 4. Vulkan SDK

Download from [vulkan.lunarg.com](https://vulkan.lunarg.com/sdk/home) and run the installer with default options. This provides Vulkan headers/libs, `glslc`, and validation layers. No MoltenVK needed — Windows has native Vulkan drivers.

### 5. vcpkg (GLFW + GLM)

```bash
git clone https://github.com/microsoft/vcpkg.git C:/vcpkg
C:/vcpkg/bootstrap-vcpkg.bat
C:/vcpkg/vcpkg install glfw3:x64-windows glm:x64-windows
```

### Verify

```bash
dotnet --version     # .NET SDK (10.0+)
cmake --version      # CMake (3.20+)
glslc --version      # Shader compiler (from Vulkan SDK)
```

:::tip
After installing tools, restart your terminal so PATH changes take effect.
:::

## Linux

:::info Work in Progress
Linux builds are not yet supported. See the [cross-platform roadmap](../roadmap/cross-platform/windows-linux.md) for planned support.
:::

## Key Paths

### macOS (Homebrew)

| Dependency   | Headers                                            | Libraries            |
| ------------ | -------------------------------------------------- | -------------------- |
| Vulkan       | `/opt/homebrew/include/vulkan/`                    | `/opt/homebrew/lib/` |
| GLFW         | `/opt/homebrew/include/GLFW/`                      | `/opt/homebrew/lib/` |
| GLM          | `/opt/homebrew/include/glm/`                       | (header-only)        |
| MoltenVK ICD | `/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json` | —                    |

### Windows (vcpkg)

| Dependency | Location                                     |
| ---------- | -------------------------------------------- |
| Vulkan     | `%VULKAN_SDK%` (set by Vulkan SDK installer) |
| GLFW       | `C:/vcpkg/installed/x64-windows/`            |
| GLM        | `C:/vcpkg/installed/x64-windows/`            |
