# Safi Game Engine

A **Bevy-inspired Entity Component System** where C# owns the game logic (components, systems, queries) and C++ is the rendering backend (Vulkan, multi-entity draw calls). The ECS is powered by [Arch](https://github.com/genaray/Arch) — an archetype-based storage with struct components for cache-friendly iteration.

## Architecture

```
C# (.NET/CoreCLR)                  C++ (Vulkan)
┌─────────────────────┐            ┌──────────────────────┐
│  World (Arch ECS)   │            │  VulkanRenderer      │
│   ├─ Entities       │            │   ├─ Meshes (GPU)    │
│   ├─ Components     │  P/Invoke  │   ├─ Entities        │
│   ├─ Systems ───────┼───────────>│   ├─ Lights (UBO)    │
│   └─ Queries        │            │   └─ Push Constants  │
│                     │            │      (per-entity     │
│                     │            │       model matrix)  │
└─────────────────────┘            └──────────────────────┘
```

The C# `World` tracks entities and their components. Systems run each frame, querying for entities with specific component combinations. The `RenderSyncSystem` and `LightSyncSystem` push data to the C++ renderer via `NativeBridge`.

## What's Implemented

| Feature                                                       | Status |
| ------------------------------------------------------------- | ------ |
| ECS (World, Entities, Components, Systems, Queries)           | Done   |
| 3D Mesh loading (glTF)                                        | Done   |
| Multi-entity rendering (push constants)                       | Done   |
| Transform component (position, rotation, scale, matrix)       | Done   |
| Orbit camera (keyboard + mouse look, ESC toggle)              | Done   |
| Keyboard input (polling)                                      | Done   |
| Mouse input (position, cursor lock)                           | Done   |
| Depth testing / back-face culling                             | Done   |
| Multiple dynamic lights (directional/point/spot, max 8)       | Done   |
| Delta time (native C++ via glfwGetTime)                       | Done   |
| macOS .app bundle                                             | Done   |
| Windows support (native Vulkan, MSVC, vcpkg)                  | Done   |
| Mouse buttons + scroll wheel                                  | Done   |
| Timers (countdown/interval)                                   | Done   |
| Runtime spawn/despawn with cleanup                            | Done   |
| Parent-child entity hierarchy                                 | Done   |
| First-person / third-person camera                            | Done   |
| Procedural primitives (box, sphere, plane, cylinder, capsule) | Done   |
| Free camera (debug fly camera)                                | Done   |
| Debug overlay (FPS, delta time, entity count)                 | Done   |
| UI rendering pipeline (2D quads, alpha blending)              | Done   |
| Text rendering (stb_truetype font atlas)                      | Done   |
| Textures & UV mapping (glTF base color textures)              | Done   |
| Physics (Jolt Physics via joltc — rigid bodies, colliders)    | Done   |
| Fixed timestep (1/60s accumulator for physics)                | Done   |
| Real-time shadows (directional, point, spot with PCF)         | Done   |

## Next Steps

- [Getting Started](./getting-started/prerequisites.md) — install dependencies and build
- [Quick Start](./getting-started/quick-start.md) — build your first scene in 5 minutes
- [ECS Guide](./ecs/world.md) — learn the entity component system
- [Roadmap](./roadmap/rendering/textures.md) — planned features
