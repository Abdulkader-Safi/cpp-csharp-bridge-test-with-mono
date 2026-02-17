# Input

The engine provides keyboard and mouse input through GLFW, exposed to C# via `NativeBridge`.

## Keyboard Input

Poll individual keys each frame:

```csharp
if (NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
{
    // W is held down
}
```

### Available Key Constants

| Constant                 | Key                          |
| ------------------------ | ---------------------------- |
| `KEY_W/A/S/D`            | WASD movement                |
| `KEY_SPACE`              | Jump                         |
| `KEY_Q/E`                | Camera yaw                   |
| `KEY_R/F`                | Camera pitch                 |
| `KEY_ESCAPE`             | Toggle cursor lock           |
| `KEY_TAB`                | Toggle camera mode (FP/TP)   |
| `KEY_0`                  | Activate free camera (debug) |
| `KEY_1`                  | Deactivate free camera       |
| `KEY_UP/DOWN/LEFT/RIGHT` | Arrow keys                   |

For other keys, pass the [GLFW key code](https://www.glfw.org/docs/latest/group__keys.html) integer directly.

## Mouse Input

### Cursor Position

```csharp
double mx, my;
NativeBridge.GetCursorPos(out mx, out my);
```

Returns the cursor position in window coordinates.

### Cursor Lock

```csharp
NativeBridge.SetCursorLocked(true);   // capture + hide cursor
NativeBridge.SetCursorLocked(false);  // release cursor

bool locked = NativeBridge.IsCursorLocked();
```

When locked, the cursor is hidden and raw mouse input is enabled for camera look. The `CameraFollowSystem` uses ESC to toggle this automatically.

## Mouse Buttons

Poll individual mouse buttons each frame:

```csharp
if (NativeBridge.IsMouseButtonPressed(NativeBridge.GLFW_MOUSE_BUTTON_LEFT))
{
    // Left mouse button is held down
}
```

### Button Constants

| Constant                   | Value | Button                            |
| -------------------------- | ----- | --------------------------------- |
| `GLFW_MOUSE_BUTTON_LEFT`   | `0`   | Left click                        |
| `GLFW_MOUSE_BUTTON_RIGHT`  | `1`   | Right click                       |
| `GLFW_MOUSE_BUTTON_MIDDLE` | `2`   | Middle click (scroll wheel press) |

## Scroll Wheel

Read accumulated scroll delta and reset each frame:

```csharp
float scrollX, scrollY;
NativeBridge.GetScrollOffset(out scrollX, out scrollY);
NativeBridge.ResetScrollOffset();
```

| Method                                      | Description                                    |
| ------------------------------------------- | ---------------------------------------------- |
| `GetScrollOffset(out float x, out float y)` | Read accumulated scroll delta since last reset |
| `ResetScrollOffset()`                       | Reset the scroll accumulator to zero           |

The `CameraFollowSystem` uses scroll wheel for third-person camera zoom automatically.

:::note
When the free camera is active (press 0), `InputMovementSystem` is disabled — WASD controls only the free camera. Press 1 to return to normal controls.
:::

## Input in Systems

The `InputMovementSystem` uses input for a physics-based player controller:

```csharp
public static void InputMovementSystem(World world)
{
    var entities = world.Query(typeof(Movable), typeof(Transform), typeof(Rigidbody));
    foreach (int e in entities)
    {
        float inputX = 0f;
        float inputZ = 0f;
        if (NativeBridge.IsKeyPressed(NativeBridge.KEY_A)) inputX -= 1f;
        if (NativeBridge.IsKeyPressed(NativeBridge.KEY_D)) inputX += 1f;
        if (NativeBridge.IsKeyPressed(NativeBridge.KEY_W)) inputZ += 1f;
        if (NativeBridge.IsKeyPressed(NativeBridge.KEY_S)) inputZ -= 1f;

        // Convert input to camera-relative direction and set body velocity...

        bool jumpPressed = NativeBridge.IsKeyPressed(NativeBridge.KEY_SPACE);
        // Edge-detect space + grounded check, then apply jump vertical velocity...
    }
}
```

`WASD` movement is camera-relative when the entity has a `Camera` component. The player mesh rotates to face the move direction.
