using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        private struct DebugMeshKey : IEquatable<DebugMeshKey>
        {
            public int Shape;
            public int P1;
            public int P2;
            public int P3;
            public int P4;
            public int R;
            public int G;
            public int B;

            public bool Equals(DebugMeshKey other)
            {
                return Shape == other.Shape &&
                       P1 == other.P1 && P2 == other.P2 &&
                       P3 == other.P3 && P4 == other.P4 &&
                       R == other.R && G == other.G && B == other.B;
            }

            public override bool Equals(object obj)
            {
                return obj is DebugMeshKey && Equals((DebugMeshKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Shape;
                    hash = hash * 397 ^ P1;
                    hash = hash * 397 ^ P2;
                    hash = hash * 397 ^ P3;
                    hash = hash * 397 ^ P4;
                    hash = hash * 397 ^ R;
                    hash = hash * 397 ^ G;
                    hash = hash * 397 ^ B;
                    return hash;
                }
            }
        }

        private static bool wasF3Pressed_ = false;

        public static void DebugOverlaySystem(World world)
        {
            bool f3 = NativeBridge.IsKeyPressed(GameConstants.KEY_F3);
            if (f3 && !wasF3Pressed_)
            {
                GameConstants.Debug = !GameConstants.Debug;
            }
            wasF3Pressed_ = f3;

            NativeBridge.SetDebugOverlay(GameConstants.Debug);
        }

        // Debug collider visualization — tracks debug renderer entity IDs per ECS entity
        private static readonly Dictionary<int, int> debugColliderEntities_ = new Dictionary<int, int>();
        private static readonly Dictionary<DebugMeshKey, int> debugMeshCache_ = new Dictionary<DebugMeshKey, int>();
        private static readonly List<int> staleDebugKeys_ = new List<int>();
        private static bool wasDebugOn_ = false;

        public static void DebugColliderRenderSystem(World world)
        {
            bool debugOn = GameConstants.Debug;

            // Turning off: clear all debug entities
            if (!debugOn && wasDebugOn_)
            {
                NativeBridge.ClearDebugEntities();
                debugColliderEntities_.Clear();
            }
            wasDebugOn_ = debugOn;

            if (!debugOn) return;

            List<int> entities = world.Query(typeof(Collider), typeof(Transform));

            // Remove debug entities for ECS entities that no longer exist
            staleDebugKeys_.Clear();
            foreach (var kvp in debugColliderEntities_)
            {
                if (!world.IsAlive(kvp.Key))
                    staleDebugKeys_.Add(kvp.Key);
            }
            foreach (int id in staleDebugKeys_)
            {
                NativeBridge.RemoveDebugEntity(debugColliderEntities_[id]);
                debugColliderEntities_.Remove(id);
            }

            foreach (int e in entities)
            {
                ref var col = ref world.GetRef<Collider>(e);
                ref var tr = ref world.GetRef<Transform>(e);

                // Skip planes (too large to render meaningfully)
                if (col.Shape == ShapeType.Plane) continue;

                // Create debug entity if not tracked
                if (!debugColliderEntities_.ContainsKey(e))
                {
                    DebugMeshKey key = BuildDebugMeshKey(col, col.DebugColor);
                    int meshId;
                    if (!debugMeshCache_.TryGetValue(key, out meshId))
                    {
                        meshId = CreateColliderMesh(col, col.DebugColor);
                        if (meshId < 0) continue;
                        debugMeshCache_[key] = meshId;
                    }

                    int debugId = NativeBridge.CreateDebugEntity(meshId);
                    if (debugId < 0) continue;

                    debugColliderEntities_[e] = debugId;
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
                        col.BoxHalfExtents.X * 2f, col.BoxHalfExtents.Y * 2f, col.BoxHalfExtents.Z * 2f, c);
                case ShapeType.Sphere:
                    return NativeBridge.CreateSphereMesh(col.SphereRadius, 16, 8, c);
                case ShapeType.Capsule:
                    return NativeBridge.CreateCapsuleMesh(
                        col.CapsuleRadius, col.CapsuleHalfHeight * 2f, 16, 8, c);
                case ShapeType.Cylinder:
                    return NativeBridge.CreateCylinderMesh(
                        col.CylinderRadius, col.CylinderHalfHeight * 2f, 16, c);
                default:
                    return -1;
            }
        }

        private static int Quantize(float value)
        {
            return (int)Math.Round(value * 10000f, MidpointRounding.AwayFromZero);
        }

        private static DebugMeshKey BuildDebugMeshKey(Collider col, Color color)
        {
            var key = new DebugMeshKey();
            key.Shape = (int)col.Shape;
            key.R = Quantize(color.R);
            key.G = Quantize(color.G);
            key.B = Quantize(color.B);

            switch (col.Shape)
            {
                case ShapeType.Box:
                    key.P1 = Quantize(col.BoxHalfExtents.X * 2f);
                    key.P2 = Quantize(col.BoxHalfExtents.Y * 2f);
                    key.P3 = Quantize(col.BoxHalfExtents.Z * 2f);
                    break;
                case ShapeType.Sphere:
                    key.P1 = Quantize(col.SphereRadius);
                    key.P2 = 16;
                    key.P3 = 8;
                    break;
                case ShapeType.Capsule:
                    key.P1 = Quantize(col.CapsuleRadius);
                    key.P2 = Quantize(col.CapsuleHalfHeight * 2f);
                    key.P3 = 16;
                    key.P4 = 8;
                    break;
                case ShapeType.Cylinder:
                    key.P1 = Quantize(col.CylinderRadius);
                    key.P2 = Quantize(col.CylinderHalfHeight * 2f);
                    key.P3 = 16;
                    break;
            }

            return key;
        }
    }
}
