using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        private static bool wasF3Pressed_ = false;

        public static void DebugOverlaySystem(World world)
        {
            bool f3 = NativeBridge.IsKeyPressed(GameConstants.GLFW_KEY_F3);
            if (f3 && !wasF3Pressed_)
            {
                GameConstants.Debug = !GameConstants.Debug;
            }
            wasF3Pressed_ = f3;

            NativeBridge.SetDebugOverlay(GameConstants.Debug);
        }

        // Debug collider visualization — tracks debug renderer entity IDs per ECS entity
        private static Dictionary<int, int> debugColliderEntities_ = new Dictionary<int, int>();
        private static Dictionary<int, int> debugColliderMeshes_ = new Dictionary<int, int>();
        private static bool wasDebugOn_ = false;

        public static void DebugColliderRenderSystem(World world)
        {
            bool debugOn = GameConstants.Debug;

            // Turning off: clear all debug entities
            if (!debugOn && wasDebugOn_)
            {
                NativeBridge.ClearDebugEntities();
                debugColliderEntities_.Clear();
                debugColliderMeshes_.Clear();
            }
            wasDebugOn_ = debugOn;

            if (!debugOn) return;

            List<int> entities = world.Query(typeof(Collider), typeof(Transform));

            // Remove debug entities for ECS entities that no longer exist
            List<int> toRemove = new List<int>();
            foreach (var kvp in debugColliderEntities_)
            {
                if (!world.IsAlive(kvp.Key))
                    toRemove.Add(kvp.Key);
            }
            foreach (int id in toRemove)
            {
                NativeBridge.RemoveDebugEntity(debugColliderEntities_[id]);
                debugColliderEntities_.Remove(id);
                debugColliderMeshes_.Remove(id);
            }

            foreach (int e in entities)
            {
                var col = world.GetComponent<Collider>(e);
                var tr = world.GetComponent<Transform>(e);

                // Skip planes (too large to render meaningfully)
                if (col.Shape == ShapeType.Plane) continue;

                // Create debug entity if not tracked
                if (!debugColliderEntities_.ContainsKey(e))
                {
                    int meshId = CreateColliderMesh(col, col.DebugColor);
                    if (meshId < 0) continue;

                    int debugId = NativeBridge.CreateDebugEntity(meshId);
                    if (debugId < 0) continue;

                    debugColliderEntities_[e] = debugId;
                    debugColliderMeshes_[e] = meshId;
                }

                // Compute transform: position from Transform, scale from collider dimensions
                float[] matrix = tr.ToMatrix();
                NativeBridge.SetDebugEntityTransform(debugColliderEntities_[e], matrix);
            }
        }

        private static int CreateColliderMesh(Collider col, Color c)
        {
            switch (col.Shape)
            {
                case ShapeType.Box:
                    return NativeBridge.CreateBoxMesh(
                        col.BoxHalfExtents.X * 2f, col.BoxHalfExtents.Y * 2f, col.BoxHalfExtents.Z * 2f,
                        c.R, c.G, c.B);
                case ShapeType.Sphere:
                    return NativeBridge.CreateSphereMesh(
                        col.SphereRadius, 16, 8, c.R, c.G, c.B);
                case ShapeType.Capsule:
                    return NativeBridge.CreateCapsuleMesh(
                        col.CapsuleRadius, col.CapsuleHalfHeight * 2f, 16, 8,
                        c.R, c.G, c.B);
                case ShapeType.Cylinder:
                    return NativeBridge.CreateCylinderMesh(
                        col.CylinderRadius, col.CylinderHalfHeight * 2f, 16,
                        c.R, c.G, c.B);
                default:
                    return -1;
            }
        }
    }
}
