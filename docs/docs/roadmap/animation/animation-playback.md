# Animation Playback

:::tip Implemented
This feature is implemented. See [Animation](../../features/animation.md) for usage.
:::

Play, pause, and loop animation clips from glTF files.

## What's Implemented

- Parse animation data from glTF (keyframes, interpolation)
- Play/pause/stop controls via `Animator` component
- Looping and one-shot modes
- Animation speed control
- Velocity-based clip switching (idle/move)
- `Animator` component for ECS integration
