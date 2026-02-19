using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        sealed class PositionInterpolationState
        {
            public bool Initialized;
            public float PreviousX, PreviousY, PreviousZ;
            public float CurrentX, CurrentY, CurrentZ;
        }

        static readonly Dictionary<int, PositionInterpolationState> interpolationStates_ =
            new Dictionary<int, PositionInterpolationState>();
        static readonly List<int> staleInterpolationKeys_ = new List<int>();
        const float InterpolationSnapDistance = 3.0f;
        const float RawPositionEpsilonSq = 0.000001f;
        const float RestVelocityEpsilonSq = 0.01f * 0.01f;

        private static float LerpScalar(float from, float to, float t)
        {
            return from + (to - from) * t;
        }

        private static void RemoveStaleInterpolationStates(World world)
        {
            staleInterpolationKeys_.Clear();
            foreach (var kvp in interpolationStates_)
            {
                if (!world.IsAlive(kvp.Key))
                    staleInterpolationKeys_.Add(kvp.Key);
            }

            for (int i = 0; i < staleInterpolationKeys_.Count; i++)
                interpolationStates_.Remove(staleInterpolationKeys_[i]);
        }

        private static void ApplyInterpolatedPosition(World world, int entityId, ref Transform tr,
            float rawX, float rawY, float rawZ)
        {
            PositionInterpolationState state;
            if (!interpolationStates_.TryGetValue(entityId, out state))
            {
                state = new PositionInterpolationState();
                interpolationStates_[entityId] = state;
            }

            if (!state.Initialized)
            {
                state.Initialized = true;
                state.PreviousX = rawX;
                state.PreviousY = rawY;
                state.PreviousZ = rawZ;
                state.CurrentX = rawX;
                state.CurrentY = rawY;
                state.CurrentZ = rawZ;
                tr.Position.X = rawX;
                tr.Position.Y = rawY;
                tr.Position.Z = rawZ;
                return;
            }

            float dx = rawX - state.CurrentX;
            float dy = rawY - state.CurrentY;
            float dz = rawZ - state.CurrentZ;
            float distSq = dx * dx + dy * dy + dz * dz;
            if (distSq > InterpolationSnapDistance * InterpolationSnapDistance)
            {
                // Teleport or large correction: snap to avoid visible trailing.
                state.PreviousX = rawX;
                state.PreviousY = rawY;
                state.PreviousZ = rawZ;
                state.CurrentX = rawX;
                state.CurrentY = rawY;
                state.CurrentZ = rawZ;
                tr.Position.X = rawX;
                tr.Position.Y = rawY;
                tr.Position.Z = rawZ;
                return;
            }

            // Advance interpolation endpoints only when physics produced a new
            // transform sample. Updating every render frame causes visible snap.
            if (distSq > RawPositionEpsilonSq)
            {
                state.PreviousX = state.CurrentX;
                state.PreviousY = state.CurrentY;
                state.PreviousZ = state.CurrentZ;
                state.CurrentX = rawX;
                state.CurrentY = rawY;
                state.CurrentZ = rawZ;
            }
            else
            {
                // No new sample this frame.
                // Collapse only when body is effectively at rest to prevent idle
                // oscillation, but preserve interpolation while moving.
                float vx, vy, vz;
                PhysicsWorld.Instance.GetLinearVelocity(entityId, out vx, out vy, out vz);
                float speedSq = vx * vx + vy * vy + vz * vz;
                if (speedSq <= RestVelocityEpsilonSq)
                {
                    state.PreviousX = state.CurrentX;
                    state.PreviousY = state.CurrentY;
                    state.PreviousZ = state.CurrentZ;
                }
            }

            float alpha = PhysicsWorld.Instance.GetInterpolationAlpha();
            tr.Position.X = LerpScalar(state.PreviousX, state.CurrentX, alpha);
            tr.Position.Y = LerpScalar(state.PreviousY, state.CurrentY, alpha);
            tr.Position.Z = LerpScalar(state.PreviousZ, state.CurrentZ, alpha);
        }

        public static void PhysicsSystem(World world)
        {
            RemoveStaleInterpolationStates(world);

            // Phase 1: Create bodies for new Rigidbody+Collider+Transform entities
            List<int> physEntities = world.Query(typeof(Rigidbody), typeof(Collider), typeof(Transform));
            foreach (int e in physEntities)
            {
                ref var rb = ref world.GetRef<Rigidbody>(e);
                if (rb._BodyCreated) continue;

                ref var col = ref world.GetRef<Collider>(e);
                ref var tr = ref world.GetRef<Transform>(e);

                IntPtr shape = CreateShape(col);
                if (shape == IntPtr.Zero) continue;
                uint bodyId;
                bool created = PhysicsWorld.Instance.TryCreateBody(
                    e, shape, tr.Position.X, tr.Position.Y, tr.Position.Z,
                    JPH_Quat.Identity, rb.MotionType,
                    rb.Friction, rb.Restitution, rb.LinearDamping,
                    rb.AngularDamping, rb.GravityFactor, rb.LockRotation, out bodyId);
                if (!created)
                {
                    PhysicsBridge.JPH_Shape_Destroy(shape);
                    continue;
                }

                rb._BodyId = bodyId;
                rb._BodyCreated = true;
            }

            // Phase 2: Step physics simulation
            PhysicsWorld.Instance.Step(world.DeltaTime);

            // Phase 3: Sync transforms back from Jolt for dynamic bodies
            foreach (int e in physEntities)
            {
                ref var rb = ref world.GetRef<Rigidbody>(e);
                if (!rb._BodyCreated || rb.MotionType == JPH_MotionType.Static) continue;

                ref var tr = ref world.GetRef<Transform>(e);
                bool isMovable = world.HasComponent<Movable>(e);

                // Sync position from Jolt
                float px, py, pz;
                PhysicsWorld.Instance.GetBodyPosition(rb._BodyId, out px, out py, out pz);
                ApplyInterpolatedPosition(world, e, ref tr, px, py, pz);

                if (!isMovable)
                {
                    // Non-player: sync rotation normally
                    JPH_Quat rot;
                    PhysicsWorld.Instance.GetBodyRotation(rb._BodyId, out rot);
                    QuatToEulerDeg(rot, out tr.Rotation.X, out tr.Rotation.Y, out tr.Rotation.Z);
                }
            }
        }

        private static IntPtr CreateShape(Collider col)
        {
            switch (col.Shape)
            {
                case ShapeType.Box:
                    var halfExt = new JPH_Vec3(col.BoxHalfExtents.X, col.BoxHalfExtents.Y, col.BoxHalfExtents.Z);
                    return PhysicsBridge.JPH_BoxShape_Create(ref halfExt, 0.05f);
                case ShapeType.Sphere:
                    return PhysicsBridge.JPH_SphereShape_Create(col.SphereRadius);
                case ShapeType.Capsule:
                    return PhysicsBridge.JPH_CapsuleShape_Create(col.CapsuleHalfHeight, col.CapsuleRadius);
                case ShapeType.Cylinder:
                    return PhysicsBridge.JPH_CylinderShape_Create(col.CylinderHalfHeight, col.CylinderRadius);
                case ShapeType.Plane:
                    var normal = new JPH_Vec3(col.PlaneNormal.X, col.PlaneNormal.Y, col.PlaneNormal.Z);
                    var plane = new JPH_Plane(normal, col.PlaneDistance);
                    return PhysicsBridge.JPH_PlaneShape_Create(ref plane, IntPtr.Zero, col.PlaneHalfExtent);
                default:
                    return IntPtr.Zero;
            }
        }

        private static void QuatToEulerDeg(JPH_Quat q, out float rx, out float ry, out float rz)
        {
            const double RadToDeg = 180.0 / Math.PI;

            // Roll (X)
            double sinr = 2.0 * (q.w * q.x + q.y * q.z);
            double cosr = 1.0 - 2.0 * (q.x * q.x + q.y * q.y);
            rx = (float)(Math.Atan2(sinr, cosr) * RadToDeg);

            // Pitch (Y)
            double sinp = 2.0 * (q.w * q.y - q.z * q.x);
            if (Math.Abs(sinp) >= 1.0)
                ry = (float)(Math.Sign(sinp) * 90.0);
            else
                ry = (float)(Math.Asin(sinp) * RadToDeg);

            // Yaw (Z)
            double siny = 2.0 * (q.w * q.z + q.x * q.y);
            double cosy = 1.0 - 2.0 * (q.y * q.y + q.z * q.z);
            rz = (float)(Math.Atan2(siny, cosy) * RadToDeg);
        }
    }
}
