# Smooth Interpolation

:::tip Implemented
Gameplay camera smoothing is now implemented in `CameraFollowSystem`.
:::

Smooth transitions are achieved with frame-rate-independent exponential damping on camera eye and look target.

## Current Behavior

- Applies to first-person and third-person gameplay camera
- Smooths TAB mode transitions naturally
- Uses configurable sharpness values in `GameConstants`
- Includes snap distance protection for large jumps/teleports
- Leaves debug free camera unsmoothed for precision

## Tunables

- `GameConstants.CameraSmoothEnabled`
- `GameConstants.CameraPositionSharpness`
- `GameConstants.CameraTargetSharpness`
- `GameConstants.CameraSnapDistance`
