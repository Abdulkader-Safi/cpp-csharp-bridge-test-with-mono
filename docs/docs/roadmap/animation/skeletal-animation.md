# Skeletal Animation

:::tip Implemented
This feature is implemented. See [Animation](../../features/animation.md) for usage.
:::

Bone hierarchy, skinning weights, and joint transforms from glTF skins.

## What's Implemented

- Parse skeleton data from glTF (joints, inverse bind matrices)
- Skinning weights per vertex (up to 4 joints)
- Joint transform hierarchy (parent-child bones)
- GPU skinning in the vertex shader
- Load skinned meshes via `NativeBridge.LoadSkinnedMesh()`
