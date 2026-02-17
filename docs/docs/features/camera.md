# Camera

The engine provides a camera system with two modes: **third-person orbit** (default) and **first-person**. Toggle between them with TAB.

## Setup

Attach a `Camera` component to any entity with a `Transform`:

```csharp
world.AddComponent(player, new Camera {
    Offset = new Vec3(0f, 0f, 3f),
    Yaw = 0f, Pitch = 0f,
    Fov = 45f,
    LookSpeed = 90f,
    MouseSensitivity = 0.15f
});
```

The `CameraFollowSystem` handles all camera logic automatically.

## Player Movement Coupling

When an entity has both `Camera` and `Movable`, the `InputMovementSystem` uses the camera yaw to drive **camera-relative movement**:

- `W / S` move forward/back along camera-facing ground direction
- `A / D` strafe left/right relative to camera
- The player visual `Transform.Rotation.Y` is updated to face the movement direction

This gives third-person style controls where movement direction follows camera orientation.

## Camera Modes

### Third-Person (CameraMode.ThirdPerson, default)

The camera orbits around the entity at a configurable distance. Scroll wheel zooms in and out, clamped between `MinDistance` and `MaxDistance`.

### First-Person (CameraMode.FirstPerson)

The camera is placed at the entity's position plus `EyeHeight` on the Y axis. It looks in the direction defined by `Yaw` and `Pitch`. Scroll wheel zoom is not used in this mode.

### Switching Modes

Press **TAB** to toggle between modes. The toggle is edge-detected (fires once per press).

## Controls

| Input                        | Action                             |
| ---------------------------- | ---------------------------------- |
| Q / E                        | Orbit camera left / right (yaw)    |
| R / F                        | Orbit camera up / down (pitch)     |
| Mouse movement (when locked) | Free-look orbit                    |
| Scroll wheel                 | Zoom in / out (third-person only)  |
| TAB                          | Toggle first-person / third-person |
| ESC                          | Toggle cursor lock on/off          |

## How It Works

1. **Orbit distance** is calculated from the length of the `Offset` vector
2. **Yaw and Pitch** define the spherical coordinates around the entity
3. In third-person mode, the camera position is computed as: entity position + spherical offset
4. In first-person mode, the camera is at entity position + `EyeHeight`, looking along the yaw/pitch direction
5. Pitch is clamped to [-89, 89] degrees to prevent gimbal lock
6. Eye/target are smoothed with frame-rate-independent exponential damping
7. The view matrix is set via `NativeBridge.SetCamera()`

## Smooth Interpolation

`CameraFollowSystem` smooths gameplay camera movement using exponential damping (not fixed-per-frame lerp), so the feel stays consistent across different frame rates.

The smoothing runs for:

- third-person orbit camera follow
- first-person camera follow
- mode transitions when pressing TAB

Free camera (`FreeCameraSystem`) is intentionally not smoothed for debugging precision.

### Smoothing Configuration

Smoothing is controlled in `GameConstants`:

```csharp
public static bool CameraSmoothEnabled = true;
public const float CameraPositionSharpness = 12f;
public const float CameraTargetSharpness = 14f;
public const float CameraSnapDistance = 6f;
```

- `CameraSmoothEnabled`: turns smoothing on/off
- `CameraPositionSharpness`: responsiveness for eye position smoothing (higher = snappier)
- `CameraTargetSharpness`: responsiveness for look target smoothing
- `CameraSnapDistance`: if raw and smoothed eye diverge beyond this distance (teleports), camera snaps to prevent long catch-up lag

## Mouse Look

When the cursor is locked (press ESC to toggle):

- Mouse movement updates `Yaw` and `Pitch` based on `MouseSensitivity`
- The cursor is hidden and captured for raw input
- Press ESC again to release the cursor

When the cursor is free, only keyboard orbit (Q/E/R/F) works.

## Default Camera

If no `Camera` component is attached to any entity, the renderer uses its built-in default:

- Eye position: `(0, 0, 3)`
- Look-at target: `(0, 0, 0)`
- Up vector: `(0, 1, 0)`
- FOV: 45 degrees

## Free Camera (Debug)

The engine includes a debug fly camera for inspecting the scene freely. It is only available when `GameConstants.Debug` is `true`.

### Activating

| Input | Action                                 |
| ----- | -------------------------------------- |
| 0     | Activate free camera                   |
| 1     | Deactivate and return to player camera |

When the free camera is active, player input (`InputMovementSystem`) is disabled — WASD controls only the free camera.

:::note
`FreeCameraSystem` is optional. Add it in your camera feature module before `CameraFollowSystem` when you want debug fly-camera controls.
:::

### Controls

| Input               | Action                                   |
| ------------------- | ---------------------------------------- |
| WASD                | Fly forward / back / strafe left / right |
| Q / E               | Fly down / up                            |
| Mouse (when locked) | Look around (yaw/pitch)                  |
| ESC                 | Toggle cursor lock                       |

### Configuration

Sensitivity and speed are configured in `GameConstants`:

```csharp
GameConstants.FreeCamSensitivity = 0.15f;  // degrees per pixel
GameConstants.FreeCamSpeed = 5f;           // units per second
```

FOV is set in `FreeCameraState.Fov` (default `45`).

### How It Works

1. `FreeCameraSystem` runs before `CameraFollowSystem`
2. When active, it overrides the camera via `NativeBridge.SetCamera()` directly
3. `CameraFollowSystem` returns early when the free camera is active
4. `InputMovementSystem` returns early when the free camera is active
5. Pressing 1 deactivates the free camera and resets entity camera mouse state to avoid delta jumps

### State

Free camera state is stored in `FreeCameraState` (static class, not an ECS component):

| Field      | Type    | Default     | Description                                      |
| ---------- | ------- | ----------- | ------------------------------------------------ |
| `IsActive` | `bool`  | `false`     | Whether the free camera is currently active      |
| `Position` | `Vec3`  | `(0, 2, 5)` | World-space position                             |
| `Yaw`      | `float` | `0`         | Horizontal look angle (degrees); 0 = facing -Z   |
| `Pitch`    | `float` | `0`         | Vertical look angle (degrees), clamped [-89, 89] |
| `Fov`      | `float` | `45`        | Vertical field of view (degrees)                 |

## Camera Properties

| Field              | Type         | Default       | Description                                       |
| ------------------ | ------------ | ------------- | ------------------------------------------------- |
| `Offset`           | `Vec3`       | `(0, 0, 3)`   | Offset vector; length = orbit distance            |
| `Yaw`              | `float`      | `0`           | Horizontal orbit angle (degrees)                  |
| `Pitch`            | `float`      | `0`           | Vertical orbit angle (degrees), clamped [-89, 89] |
| `Fov`              | `float`      | `45`          | Vertical field of view (degrees)                  |
| `LookSpeed`        | `float`      | `90`          | Degrees/second for keyboard orbit                 |
| `MouseSensitivity` | `float`      | `0.15`        | Degrees/pixel for mouse look                      |
| `Mode`             | `CameraMode` | `ThirdPerson` | `ThirdPerson` (orbit) or `FirstPerson`            |
| `EyeHeight`        | `float`      | `0.8`         | Eye height offset for first-person mode           |
| `MinDistance`      | `float`      | `1`           | Minimum zoom distance (third-person)              |
| `MaxDistance`      | `float`      | `20`          | Maximum zoom distance (third-person)              |
| `ZoomSpeed`        | `float`      | `2`           | Scroll wheel zoom sensitivity                     |
