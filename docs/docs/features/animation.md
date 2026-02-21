# Animation

The engine supports skeletal animation loaded from glTF files. Skinned meshes are driven by an `Animator` ECS component, with GPU skinning computed in the vertex shader. The `AnimationSystem` handles playback each frame and can automatically switch between animation clips based on movement velocity.

## Architecture

```
C# AnimationSystem (game_logic/)          C++ Renderer (native/)
  Animator component per entity              Skeleton + animation data from glTF
  Velocity-based clip switching              GPU skinning in vertex shader
  NativeBridge ──DllImport──>                bone transforms updated per frame
```

`AnimationSystem` runs each frame, creates animator handles for new entities, switches clips based on physics velocity, and advances playback via the C++ renderer.

## Components

### Animator

Attach to any entity with a `MeshComponent` pointing to a skinned mesh.

```csharp
world.AddComponent(entity, new Animator {
    ClipName = "Idle_Loop",      // initial clip to play
    IdleClip = "Idle_Loop",      // clip when standing still
    MoveClip = "Jog_Fwd_Loop",  // clip when moving
    Speed = 1f,
    Loop = true,
    Playing = true
});
```

| Field        | Type     | Default | Description                                            |
| ------------ | -------- | ------- | ------------------------------------------------------ |
| `ClipName`   | `string` | `""`    | Initial animation clip name (set before first frame)   |
| `IdleClip`   | `string` | `""`    | Clip to play when entity is stationary                 |
| `MoveClip`   | `string` | `""`    | Clip to play when entity is moving                     |
| `Speed`      | `float`  | `1`     | Playback speed multiplier                              |
| `Loop`       | `bool`   | `true`  | Whether the animation loops                            |
| `Playing`    | `bool`   | `true`  | Whether playback is active                             |
| `_AnimHandle`     | `int`    | `-1`    | C++ animator handle (engine-internal)             |
| `_CurrentClipName` | `string` | `""`   | Tracks the active clip to avoid redundant switches (engine-internal) |

### MeshComponent.RenderOffset

Skinned mesh origins are typically at the feet (glTF convention), but physics capsules are centered at the entity position. `RenderOffset` shifts the rendered mesh relative to the entity position so the model aligns with the collider.

```csharp
ref var mc = ref world.GetRef<MeshComponent>(entity);
mc.RenderOffset = new Vec3(0f, -0.7f, 0f);  // shift down to align feet with capsule bottom
```

| Field          | Type   | Default     | Description                                 |
| -------------- | ------ | ----------- | ------------------------------------------- |
| `RenderOffset` | `Vec3` | `(0, 0, 0)` | Visual offset applied during render sync   |

`RenderSyncSystem` applies this offset to the transform matrix translation before sending it to the renderer.

## Loading Skinned Meshes

Use `NativeBridge.LoadSkinnedMesh()` to load a glTF file with skeleton and animation data:

```csharp
int meshId = NativeBridge.LoadSkinnedMesh("models/character.glb");
```

After loading, you can query available animation clips:

```csharp
string[] clips = NativeBridge.GetAnimationNames(meshId);
// e.g. ["Idle_Loop", "Jog_Fwd_Loop", "Jump", ...]

int count = NativeBridge.GetAnimationCount(meshId);
```

## AnimationSystem

The system runs each frame and handles three responsibilities:

1. **Create animator handles** -- For entities with `Animator` + `MeshComponent` where the C++ handle hasn't been created yet, calls `NativeBridge.CreateAnimator()` and sets the initial clip.

2. **Velocity-based clip switching** -- For entities that also have a `Rigidbody` and both `IdleClip`/`MoveClip` configured, checks horizontal velocity via `PhysicsWorld`. Switches to `MoveClip` when speed exceeds 0.5 units/s, back to `IdleClip` when below. Only calls `SetAnimation` when the clip actually changes to avoid resetting playback mid-animation.

3. **Sync and advance** -- Sets speed, loop, and playing state on the C++ side, then calls `UpdateAnimator` to advance bone transforms by `DeltaTime`.

## Usage Example

```csharp
// Load a skinned mesh with animations
int playerMesh = NativeBridge.LoadSkinnedMesh("models/character.glb");

// Spawn entity with mesh
int player = world.SpawnMeshEntity(playerMesh, new Transform());

// Add animator with idle/move switching
world.AddComponent(player, new Animator {
    ClipName = "Idle_Loop",
    IdleClip = "Idle_Loop",
    MoveClip = "Jog_Fwd_Loop"
});

// Offset mesh down so feet align with capsule bottom
ref var mc = ref world.GetRef<MeshComponent>(player);
mc.RenderOffset = new Vec3(0f, -0.7f, 0f);

// Add physics for velocity-based animation switching
world.AddComponent(player, new Collider {
    Shape = ShapeType.Capsule,
    CapsuleHalfHeight = 0.58f,
    CapsuleRadius = 0.12f
});
world.AddComponent(player, new Rigidbody {
    MotionType = JPH_MotionType.Dynamic,
    LockRotation = true
});
world.AddComponent(player, new Movable { Speed = 5f });
```

With this setup:
- Standing still plays `Idle_Loop`
- Moving with WASD plays `Jog_Fwd_Loop`
- Stopping switches back to `Idle_Loop`

## Playback Control API

These `NativeBridge` methods control animation playback on an existing animator handle:

| Method                              | Description                                    |
| ----------------------------------- | ---------------------------------------------- |
| `CreateAnimator(entityId)`          | Create a C++ animator for a renderer entity    |
| `DestroyAnimator(handle)`           | Destroy an animator                            |
| `SetAnimation(handle, name)`        | Switch to a named animation clip               |
| `UpdateAnimator(handle, dt)`        | Advance bone transforms by delta time          |
| `SetAnimationSpeed(handle, speed)`  | Set playback speed multiplier                  |
| `SetAnimationLooping(handle, loop)` | Enable/disable looping                         |
| `SetAnimationPlaying(handle, play)` | Play or pause                                  |
| `GetAnimationDuration(handle)`      | Get clip duration in seconds                   |
| `GetAnimationTime(handle)`          | Get current playback time                      |
| `SetAnimationTime(handle, time)`    | Seek to a specific time                        |
| `GetAnimationCount(meshId)`         | Number of animation clips in a mesh            |
| `GetAnimationName(meshId, index)`   | Get clip name by index                         |
| `GetAnimationNames(meshId)`         | Get all clip names as `string[]`               |

## Render Offset

When a skinned mesh has its origin at the feet and is attached to a physics capsule (centered at entity position), the model will appear to float. Set `RenderOffset.Y` to shift it down:

```
Capsule center = entity position (Y = 0)
Capsule bottom = Y - halfHeight - radius

RenderOffset.Y = -(CapsuleHalfHeight + CapsuleRadius)
```

For a capsule with `HalfHeight = 0.58` and `Radius = 0.12`, use `RenderOffset.Y = -0.7`.

## System Registration

`AnimationSystem` should run before `RenderSyncSystem` so bone transforms are updated before the renderer reads them. It is typically registered in the animation feature module:

```csharp
world.AddSystem(FeatureSystemFactory.Safe("AnimationSystem", Systems.AnimationSystem));
```
