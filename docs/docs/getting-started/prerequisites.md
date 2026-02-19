# Prerequisites

## Required Tools

- **.NET SDK 10.0** — `dotnet` CLI for building and running C# code
- **clang++** — C++ compiler with C++17 support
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
glslc --version      # Shader compiler
brew list glfw glm   # Libraries
```

## Windows & Linux

:::info Work in Progress
Windows and Linux builds are not yet supported. See the [cross-platform roadmap](../roadmap/cross-platform/windows-linux.md) for planned support.
:::

## Key Paths (macOS / Homebrew)

| Dependency   | Headers                                            | Libraries            |
| ------------ | -------------------------------------------------- | -------------------- |
| Vulkan       | `/opt/homebrew/include/vulkan/`                    | `/opt/homebrew/lib/` |
| GLFW         | `/opt/homebrew/include/GLFW/`                      | `/opt/homebrew/lib/` |
| GLM          | `/opt/homebrew/include/glm/`                       | (header-only)        |
| MoltenVK ICD | `/opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json` | —                    |
