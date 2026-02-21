---
pageType: home

hero:
  name: Safi Game Engine
  text: ECS Game Engine
  tagline: Arch ECS in C# with Vulkan rendering in C++
  actions:
    - theme: brand
      text: Quick Start
      link: /getting-started/quick-start
    - theme: alt
      text: GitHub
      link: https://github.com/Abdulkader-Safi/Safi-ECS-Game-Engine
features:
  - title: Entity Component System
    details: Arch ECS with struct components and ref returns. Data-oriented design with archetype chunk storage for cache-friendly iteration.
    icon: "\U0001F3AE"
  - title: Vulkan Rendering
    details: C++ rendering backend with native Vulkan (Windows) and MoltenVK (macOS). glTF loading, multi-entity draw calls, Blinn-Phong lighting, shadows, and texture mapping.
    icon: "\U0001F3A8"
  - title: P/Invoke Bridge
    details: Clean C#/C++ boundary via DllImport. Systems push transforms and lights to the GPU each frame.
    icon: "\U0001F517"
  - title: Procedural Primitives
    details: Generate box, sphere, plane, cylinder, and capsule meshes without external files — with UVs baked in.
    icon: "\U0001F4E6"
  - title: Camera System
    details: Third-person orbit, first-person, and debug free camera with mouse look and scroll wheel zoom.
    icon: "\U0001F4F7"
  - title: Debug Overlay
    details: GPU-rendered FPS, delta time, and entity count overlay with F3 toggle. Font atlas via stb_truetype.
    icon: "\U0001F50D"
---
