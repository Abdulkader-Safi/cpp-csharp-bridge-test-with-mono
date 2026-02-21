# NativeBridge Reference

`NativeBridge` (`managed/rendering/NativeBridge.cs`) provides all P/Invoke bindings to the C++ Vulkan renderer.

## Renderer Lifecycle

```csharp
NativeBridge.renderer_init(800, 600, "Window Title");  // create window + Vulkan
NativeBridge.renderer_cleanup();                        // destroy everything
```

## Main Loop

```csharp
NativeBridge.renderer_should_close();  // true when user closes window
NativeBridge.renderer_poll_events();   // process window/input events
NativeBridge.renderer_render_frame();  // draw all active entities
```

## Mesh & Entity Management

```csharp
int meshId = NativeBridge.LoadMesh("path/to/model.glb");
int entityId = NativeBridge.CreateEntity(meshId);
NativeBridge.SetEntityTransform(entityId, float[16] matrix);
NativeBridge.RemoveEntity(entityId);
```

| Method                           | Returns | Description                                      |
| -------------------------------- | ------- | ------------------------------------------------ |
| `LoadMesh(path)`                 | `int`   | Load a glTF file, returns mesh ID                |
| `CreateEntity(meshId)`           | `int`   | Create a draw slot for a mesh, returns entity ID |
| `SetEntityTransform(id, matrix)` | `void`  | Set 4x4 model matrix (column-major `float[16]`)  |
| `RemoveEntity(id)`               | `void`  | Destroy a draw slot                              |

## Procedural Primitives

Generate meshes for common 3D shapes without external model files. Each method returns a mesh ID usable with `CreateEntity()`.

### With Color

```csharp
int box  = NativeBridge.CreateBoxMesh(2f, 1f, 3f, new Color(0.8f, 0.2f, 0.2f));
int sph  = NativeBridge.CreateSphereMesh(0.5f, 32, 16, new Color(0.2f, 0.8f, 0.2f));
int pln  = NativeBridge.CreatePlaneMesh(10f, 10f, new Color(0.3f, 0.8f, 0.3f));
int cyl  = NativeBridge.CreateCylinderMesh(0.4f, 1f, 32, new Color(0.2f, 0.2f, 0.8f));
int cap  = NativeBridge.CreateCapsuleMesh(0.3f, 0.6f, 32, 16, new Color(0.9f, 0.8f, 0.2f));
```

| Method               | Parameters                               | Description                              |
| -------------------- | ---------------------------------------- | ---------------------------------------- |
| `CreateBoxMesh`      | `w, h, l, Color`                         | Axis-aligned box (width, height, length) |
| `CreateSphereMesh`   | `radius, segments, rings, Color`         | UV sphere                                |
| `CreatePlaneMesh`    | `w, h, Color`                            | Flat quad on XZ plane                    |
| `CreateCylinderMesh` | `radius, height, segments, Color`        | Capped cylinder along Y                  |
| `CreateCapsuleMesh`  | `radius, height, segments, rings, Color` | Cylinder with hemisphere caps            |

### Convenience (default grey)

All shapes have convenience overloads that use default grey color (`0.7`) and default tessellation (32 segments, 16 rings):

```csharp
int box = NativeBridge.CreateBoxMesh(1f, 1f, 1f);
int sph = NativeBridge.CreateSphereMesh(0.5f);
int pln = NativeBridge.CreatePlaneMesh(10f, 10f);
int cyl = NativeBridge.CreateCylinderMesh(0.4f, 1f);
int cap = NativeBridge.CreateCapsuleMesh(0.3f, 0.6f);
```

### Raw float overloads

The original `float r, float g, float b` signatures are still available for direct use:

```csharp
int box = NativeBridge.CreateBoxMesh(2f, 1f, 3f, 0.8f, 0.2f, 0.2f);
```

See [Primitive Shapes](../features/primitive-shapes.md) for full parameter tables and ECS usage examples.

## Camera

```csharp
NativeBridge.SetCamera(
    eyeX, eyeY, eyeZ,          // camera position
    targetX, targetY, targetZ,  // look-at point
    upX, upY, upZ,              // up vector
    fovDegrees                  // vertical FOV
);
```

Sets the view and projection matrices. If never called, defaults to eye `(0,0,3)`, target `(0,0,0)`, up `(0,1,0)`, FOV `45`. Typically called by `CameraFollowSystem` rather than directly.

## Input

```csharp
bool pressed = NativeBridge.IsKeyPressed(NativeBridge.KEY_W);
```

See [Input](../features/input.md) for the full list of key constants.

## Cursor

```csharp
NativeBridge.SetCursorLocked(true);   // capture cursor
NativeBridge.SetCursorLocked(false);  // release cursor
bool locked = NativeBridge.IsCursorLocked();

double mx, my;
NativeBridge.GetCursorPos(out mx, out my);
```

## Time

```csharp
NativeBridge.renderer_update_time();            // sample glfwGetTime, compute delta
float dt = NativeBridge.renderer_get_delta_time();   // seconds since last update
float total = NativeBridge.renderer_get_total_time(); // seconds since init
```

## Lighting

```csharp
NativeBridge.SetLight(index, type,
    posX, posY, posZ,
    dirX, dirY, dirZ,
    r, g, b, intensity,
    radius, innerCone, outerCone);

NativeBridge.ClearLight(index);     // disable a light slot
NativeBridge.SetAmbient(intensity); // set ambient light level
```

| Parameter             | Description                             |
| --------------------- | --------------------------------------- |
| `index`               | Light slot (0-7)                        |
| `type`                | 0 = directional, 1 = point, 2 = spot    |
| `pos`                 | World position (point and spot lights)  |
| `dir`                 | Direction vector (directional and spot) |
| `r, g, b`             | Light color                             |
| `intensity`           | Brightness multiplier                   |
| `radius`              | Attenuation distance (point and spot)   |
| `innerCone/outerCone` | Cosine of cone angles (spot only)       |

:::note
The `innerCone` and `outerCone` parameters expect **cosine values**, not degrees. The `LightSyncSystem` handles this conversion automatically from the `Light` component's degree fields.
:::

## Debug Overlay

```csharp
NativeBridge.SetDebugOverlay(true);   // show overlay
NativeBridge.SetDebugOverlay(false);  // hide overlay
int count = NativeBridge.GetEntityCount();  // active entities in renderer
```

| Method                  | Returns | Description                                              |
| ----------------------- | ------- | -------------------------------------------------------- |
| `SetDebugOverlay(bool)` | `void`  | Enable/disable the debug overlay (FPS, DT, entity count) |
| `GetEntityCount()`      | `int`   | Number of active entities in the C++ renderer            |

The overlay is managed by `DebugOverlaySystem` which toggles it via the F3 key. See [Debug Overlay](../features/debug-overlay.md) for details.

## Debug Wireframe Entities

Debug entities are rendered as wireframes using a separate Vulkan pipeline (`VK_POLYGON_MODE_LINE`). They are only drawn when the debug overlay is enabled.

```csharp
int debugId = NativeBridge.CreateDebugEntity(meshId);
NativeBridge.SetDebugEntityTransform(debugId, float[16] matrix);
NativeBridge.RemoveDebugEntity(debugId);
NativeBridge.ClearDebugEntities();  // remove all debug entities
```

| Method                                | Returns | Description                                     |
| ------------------------------------- | ------- | ----------------------------------------------- |
| `CreateDebugEntity(meshId)`           | `int`   | Create a wireframe draw slot for a mesh         |
| `SetDebugEntityTransform(id, matrix)` | `void`  | Set 4x4 model matrix (column-major `float[16]`) |
| `RemoveDebugEntity(id)`               | `void`  | Destroy a single debug draw slot                |
| `ClearDebugEntities()`                | `void`  | Destroy all debug draw slots at once            |

These are used by `DebugColliderRenderSystem` to visualize physics collider shapes. See [Debug Overlay](../features/debug-overlay.md) for details.

## Skeletal Animation

### Loading Skinned Meshes

```csharp
int meshId = NativeBridge.LoadSkinnedMesh("models/character.glb");
string[] clips = NativeBridge.GetAnimationNames(meshId);
int count = NativeBridge.GetAnimationCount(meshId);
string name = NativeBridge.GetAnimationName(meshId, 0);
```

| Method                         | Returns    | Description                                 |
| ------------------------------ | ---------- | ------------------------------------------- |
| `LoadSkinnedMesh(path)`        | `int`      | Load a glTF with skeleton/animation data    |
| `GetAnimationCount(meshId)`    | `int`      | Number of animation clips in a mesh         |
| `GetAnimationName(meshId, i)`  | `string`   | Get clip name by index                      |
| `GetAnimationNames(meshId)`    | `string[]` | Get all clip names                          |

### Animator Lifecycle

```csharp
int handle = NativeBridge.CreateAnimator(rendererEntityId);
NativeBridge.SetAnimation(handle, "Idle_Loop");
NativeBridge.UpdateAnimator(handle, deltaTime);
NativeBridge.DestroyAnimator(handle);
```

| Method                              | Returns | Description                                 |
| ----------------------------------- | ------- | ------------------------------------------- |
| `CreateAnimator(entityId)`          | `int`   | Create a C++ animator for a renderer entity |
| `DestroyAnimator(handle)`           | `void`  | Destroy an animator                         |
| `SetAnimation(handle, name)`        | `void`  | Switch to a named animation clip            |
| `UpdateAnimator(handle, dt)`        | `void`  | Advance bone transforms by delta time       |

### Playback Control

```csharp
NativeBridge.SetAnimationSpeed(handle, 1.5f);
NativeBridge.SetAnimationLooping(handle, true);
NativeBridge.SetAnimationPlaying(handle, true);
float duration = NativeBridge.GetAnimationDuration(handle);
float time = NativeBridge.GetAnimationTime(handle);
NativeBridge.SetAnimationTime(handle, 0f);  // seek to start
```

| Method                              | Returns | Description                    |
| ----------------------------------- | ------- | ------------------------------ |
| `SetAnimationSpeed(handle, speed)`  | `void`  | Set playback speed multiplier  |
| `SetAnimationLooping(handle, loop)` | `void`  | Enable/disable looping         |
| `SetAnimationPlaying(handle, play)` | `void`  | Play or pause                  |
| `GetAnimationDuration(handle)`      | `float` | Get clip duration in seconds   |
| `GetAnimationTime(handle)`          | `float` | Get current playback time      |
| `SetAnimationTime(handle, time)`    | `void`  | Seek to a specific time        |

See [Animation](../features/animation.md) for ECS-level usage with the `Animator` component.
