# Components

A component is a C# **struct** that holds data, not behavior. Components are value types stored in archetype chunks for cache-friendly iteration. All built-in components live in `managed/core/Components.cs`.

:::tip Struct Components
Because components are structs, you must use `ref` to mutate them in place. See [World API](./world.md) for the `GetRef<T>` pattern.
:::

## Utility Types

### Vec3

A 3D vector used for positions, rotations, directions, and sizes throughout the API.

```csharp
new Vec3()                // (0, 0, 0)
new Vec3(1f, 2f, 3f)     // (1, 2, 3)
```

| Field | Description         |
| ----- | ------------------- |
| `X`   | X component (float) |
| `Y`   | Y component (float) |
| `Z`   | Z component (float) |

### Color

A utility struct for representing RGBA colors. Used by `Light.LightColor`, `Collider.DebugColor`, and procedural mesh creation.

```csharp
// From float values (alpha defaults to 1.0)
new Color(1f, 0.5f, 0f)
new Color(1f, 0f, 0f, 0.5f)  // with alpha

// From hex string (#RRGGBB or #RRGGBBAA)
new Color("#ff6600")
new Color("#ff660080")  // with alpha

// Presets
Color.Green   // (0, 1, 0)
Color.Red     // (1, 0, 0)
Color.Blue    // (0, 0, 1)
Color.Yellow  // (1, 1, 0)
Color.Cyan    // (0, 1, 1)
Color.White   // (1, 1, 1)
```

| Field | Description               |
| ----- | ------------------------- |
| `R`   | Red channel (0.0 - 1.0)   |
| `G`   | Green channel (0.0 - 1.0) |
| `B`   | Blue channel (0.0 - 1.0)  |
| `A`   | Alpha channel (0.0 - 1.0) |

## Enums

### LightType

```csharp
LightType.Directional  // 0 — parallel light (sun)
LightType.Point        // 1 — omnidirectional light
LightType.Spot         // 2 — cone-shaped light
```

### ShapeType

```csharp
ShapeType.Box       // 0
ShapeType.Sphere    // 1
ShapeType.Capsule   // 2
ShapeType.Cylinder  // 3
ShapeType.Plane     // 4
```

### CameraMode

```csharp
CameraMode.ThirdPerson  // 0 — orbit camera (default)
CameraMode.FirstPerson  // 1 — eye-level camera
```

## Built-in Components

### Transform

Position, rotation (degrees), and scale in 3D space.

```csharp
world.AddComponent(entity, new Transform {
    Position = new Vec3(1f, 0f, -2f),
    Rotation = new Vec3(0f, 45f, 0f),
    Scale = new Vec3(1f, 1f, 1f)
});
```

| Field      | Type   | Default     | Description             |
| ---------- | ------ | ----------- | ----------------------- |
| `Position` | `Vec3` | `(0, 0, 0)` | World-space position    |
| `Rotation` | `Vec3` | `(0, 0, 0)` | Euler angles in degrees |
| `Scale`    | `Vec3` | `(1, 1, 1)` | Per-axis scale          |

`Transform.ToMatrix()` returns a column-major `float[16]` matching GLM's memory layout. The rotation order is Rz * Ry * Rx, matching a `glm::rotate` chain of X then Y then Z.

### MeshComponent

Links an ECS entity to a loaded mesh and a renderer-side entity. Both `_MeshId` and `_RendererEntityId` are engine-internal (prefixed with `_`) — use `world.SpawnMeshEntity()` instead of setting them directly.

```csharp
// Preferred: use SpawnMeshEntity
int entity = world.SpawnMeshEntity(meshId, new Transform());

// Set render offset for skinned meshes (align feet with capsule bottom)
ref var mc = ref world.GetRef<MeshComponent>(entity);
mc.RenderOffset = new Vec3(0f, -0.7f, 0f);
```

| Field               | Description                                                                       |
| ------------------- | --------------------------------------------------------------------------------- |
| `_MeshId`           | Returned by `NativeBridge.LoadMesh()`, identifies the geometry data on the GPU    |
| `_RendererEntityId` | Returned by `NativeBridge.CreateEntity()`, identifies a draw slot in the renderer |
| `RenderOffset`      | Visual offset (`Vec3`) applied to the transform matrix during render sync (default `0, 0, 0`). Useful for aligning skinned mesh origins with physics colliders |

You can create multiple entities sharing the same mesh (instancing the same geometry).

### Movable

A marker component that flags an entity as controllable by the player controller.

```csharp
world.AddComponent(entity, new Movable { Speed = 2.0f });
```

`Speed` controls horizontal move speed (units/second). The default `InputMovementSystem` uses camera-relative `WASD` movement and jump (`SPACE`) with physics.

### MoveSpeedModifier

Optional multiplier component consumed by movement capability decorators.

```csharp
world.AddComponent(entity, new MoveSpeedModifier { Multiplier = 0.5f }); // slow
world.AddComponent(entity, new MoveSpeedModifier { Multiplier = 1.5f }); // haste
```

| Field        | Description                                      |
| ------------ | ------------------------------------------------ |
| `Multiplier` | Scalar applied to resolved movement velocity      |

### Camera

Attaches an orbiting camera to an entity. See the [Camera feature page](../features/camera.md) for full details.

```csharp
world.AddComponent(entity, new Camera {
    Offset = new Vec3(0f, 0f, 3f),
    Yaw = 0f, Pitch = 0f,
    Fov = 45f,
    LookSpeed = 90f,
    MouseSensitivity = 0.15f
});
```

| Field              | Description                                                                              |
| ------------------ | ---------------------------------------------------------------------------------------- |
| `Offset`           | Initial offset vector (`Vec3`); its length determines orbit distance (default `0, 0, 3`) |
| `Yaw` / `Pitch`    | Orbit angles updated by keyboard and mouse input; pitch clamps to [-89, 89]              |
| `Fov`              | Vertical field of view in degrees                                                        |
| `LookSpeed`        | Degrees per second for keyboard orbit (Q/E/R/F)                                          |
| `MouseSensitivity` | Degrees per pixel of mouse movement (default `0.15`)                                     |
| `Mode`             | `CameraMode.ThirdPerson` (default) or `CameraMode.FirstPerson`                           |
| `EyeHeight`        | Vertical offset above entity position for first-person eye placement (default `0.8`)     |
| `MinDistance`      | Minimum zoom distance in third-person mode (default `1`)                                 |
| `MaxDistance`      | Maximum zoom distance in third-person mode (default `20`)                                |
| `ZoomSpeed`        | Scroll wheel zoom sensitivity (default `2`)                                              |

### Timer

A countdown or interval timer. Ticked automatically by `TimerSystem`.

```csharp
world.AddComponent(entity, new Timer {
    Duration = 2.0f,
    Repeat = true,
    Tag = "spawn"
});
```

| Field      | Description                                                             |
| ---------- | ----------------------------------------------------------------------- |
| `Duration` | Time in seconds until the timer fires (default `1`)                     |
| `Elapsed`  | Current elapsed time, managed by `TimerSystem`                          |
| `Repeat`   | If `true`, resets and fires again each interval; if `false`, fires once |
| `Finished` | Set to `true` when elapsed reaches duration                             |
| `Tag`      | Optional string label to identify the timer's purpose                   |

### Hierarchy

Links a child entity to its parent for transform inheritance and cascade despawn.

```csharp
world.AddComponent(child, new Hierarchy { Parent = parentEntity });
```

| Field    | Description                                           |
| -------- | ----------------------------------------------------- |
| `Parent` | Entity ID of the parent, or `-1` for root (no parent) |

### WorldTransform

Stores the computed world-space transform matrix for entities in a hierarchy. Managed automatically by `HierarchyTransformSystem`.

| Field    | Description                                               |
| -------- | --------------------------------------------------------- |
| `Matrix` | Column-major `float[16]` world-space 4x4 transform matrix |

### Light

A dynamic light source. See the [Lighting feature page](../features/lighting.md) for full details.

```csharp
world.AddComponent(entity, new Light {
    Type = LightType.Directional,
    LightColor = Color.White,
    Intensity = 1f,
    Direction = new Vec3(0f, -1f, 0f),
    CastShadow = true
});
```

| Field                           | Description                                                     |
| ------------------------------- | --------------------------------------------------------------- |
| `Type`                          | `LightType.Directional`, `LightType.Point`, or `LightType.Spot` |
| `LightColor`                    | Light color as a `Color` (default `Color.White`)                |
| `Intensity`                     | Brightness multiplier                                           |
| `Direction`                     | Direction vector as `Vec3` (for directional and spot lights)    |
| `Radius`                        | Attenuation radius (for point and spot lights)                  |
| `InnerConeDeg` / `OuterConeDeg` | Cone angles in degrees (for spot lights)                        |
| `CastShadow`                    | Enable real-time shadow casting for this light (default `false`) |
| `_LightIndex`                   | Assigned automatically by `LightSyncSystem` (engine-internal)   |

### Rigidbody

Defines the dynamics properties of a physics body. See the [Physics feature page](../features/physics.md) for full details.

```csharp
world.AddComponent(entity, new Rigidbody {
    MotionType = JPH_MotionType.Dynamic,
    Friction = 0.5f,
    Restitution = 0.3f,
    LinearDamping = 0.05f,
    AngularDamping = 0.05f,
    GravityFactor = 1.0f
});
```

| Field            | Description                                                          |
| ---------------- | -------------------------------------------------------------------- |
| `MotionType`     | `JPH_MotionType.Static`, `Kinematic`, or `Dynamic` (default Dynamic) |
| `Friction`       | Surface friction coefficient (default `0.5`)                         |
| `Restitution`    | Bounciness (default `0.3`)                                           |
| `LinearDamping`  | Velocity decay per second (default `0.05`)                           |
| `AngularDamping` | Angular velocity decay per second (default `0.05`)                   |
| `GravityFactor`  | Gravity multiplier (default `1.0`)                                   |
| `_BodyId`        | Assigned by Jolt after body creation (engine-internal)               |
| `_BodyCreated`   | Set to `true` once the physics body exists (engine-internal)         |

### Collider

Defines the collision shape. Used together with `Rigidbody` and `Transform`.

```csharp
world.AddComponent(entity, new Collider {
    Shape = ShapeType.Box,
    BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f),
    DebugColor = Color.Red
});
```

| Field                       | Description                                                                                                      |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `Shape`                     | `ShapeType.Box`, `Sphere`, `Capsule`, `Cylinder`, or `Plane`                                                     |
| `BoxHalfExtents`            | Half-extents for box shape as `Vec3` (default `0.5, 0.5, 0.5`)                                                   |
| `SphereRadius`              | Radius for sphere shape (default `0.5`)                                                                          |
| `CapsuleHalfHeight/Radius`  | Capsule dimensions (default `0.5` / `0.3`)                                                                       |
| `CylinderHalfHeight/Radius` | Cylinder dimensions (default `0.5` / `0.5`)                                                                      |
| `PlaneNormal`               | Plane normal direction as `Vec3` (default `0, 1, 0`)                                                             |
| `PlaneDistance`             | Plane offset along normal (default `0`)                                                                          |
| `PlaneHalfExtent`           | Plane size (default `100`)                                                                                       |
| `DebugColor`                | Wireframe color for debug overlay (default `Color.Green`). Accepts `Color` presets, float values, or hex strings |

### Animator

Drives skeletal animation playback on an entity with a skinned mesh. See [Animation](../features/animation.md) for full details.

```csharp
world.AddComponent(entity, new Animator {
    ClipName = "Idle_Loop",
    IdleClip = "Idle_Loop",
    MoveClip = "Jog_Fwd_Loop",
    Speed = 1f,
    Loop = true,
    Playing = true
});
```

| Field        | Type     | Default | Description                                          |
| ------------ | -------- | ------- | ---------------------------------------------------- |
| `ClipName`   | `string` | `""`    | Initial animation clip name (set before first frame) |
| `IdleClip`   | `string` | `""`    | Clip to play when entity is stationary               |
| `MoveClip`   | `string` | `""`    | Clip to play when entity is moving                   |
| `Speed`      | `float`  | `1`     | Playback speed multiplier                            |
| `Loop`       | `bool`   | `true`  | Whether the animation loops                          |
| `Playing`    | `bool`   | `true`  | Whether playback is active                           |

## Internal Fields (Underscore Convention)

Fields prefixed with `_` are engine-managed and should not be set directly by game code:

| Component       | Internal Fields                                                                              |
| --------------- | -------------------------------------------------------------------------------------------- |
| `Rigidbody`     | `_BodyId`, `_BodyCreated`                                                                    |
| `MeshComponent` | `_MeshId`, `_RendererEntityId`                                                               |
| `Light`         | `_LightIndex`                                                                                |
| `Camera`        | `_LastMouseX`, `_LastMouseY`, `_MouseInitialized`, `_WasEscPressed`, `_WasModeTogglePressed` |
| `Animator`      | `_AnimHandle`, `_CurrentClipName`                                                            |

## Writing Custom Components

Define a struct — components are plain data holders with no behavior:

```csharp
namespace ECS
{
    public struct Health
    {
        public float Current;
        public float Max;

        public Health()
        {
            Current = 100f;
            Max = 100f;
        }
    }

    public struct Velocity
    {
        public Vec3 Value;
    }

    public struct Enemy
    {
        public float AggroRange;

        public Enemy()
        {
            AggroRange = 5f;
        }
    }
}
```

Then attach them to entities:

```csharp
int goblin = world.Spawn(
    new Transform { Position = new Vec3(5f, 0f, 0f) },
    new Health { Current = 50f, Max = 50f },
    new Enemy { AggroRange = 3f }
);
```

### Accessing Struct Components

Because components are value types, you must use `ref` when you want to mutate them:

```csharp
// Read + mutate (ref required for changes to persist)
ref var health = ref world.GetRef<Health>(goblin);
health.Current -= 10f;  // actually modifies the stored component

// Check existence (structs can't be null)
if (world.HasComponent<Enemy>(entity))
{
    ref var enemy = ref world.GetRef<Enemy>(entity);
    // use enemy...
}
```

:::warning
Without `ref`, you get a copy of the struct. Mutations on the copy won't affect the stored component.
:::
