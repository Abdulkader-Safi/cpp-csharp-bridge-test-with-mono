using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void PhysicsSystem(World world)
        {
            // Phase 1: Create bodies for new Rigidbody+Collider+Transform entities
            List<int> physEntities = world.Query(typeof(Rigidbody), typeof(Collider), typeof(Transform));
            foreach (int e in physEntities)
            {
                var rb = world.GetComponent<Rigidbody>(e);
                if (rb._BodyCreated) continue;

                var col = world.GetComponent<Collider>(e);
                var tr = world.GetComponent<Transform>(e);

                IntPtr shape = CreateShape(col);
                if (shape == IntPtr.Zero) continue;
                try
                {
                    uint bodyId;
                    bool created = PhysicsWorld.Instance.TryCreateBody(
                        e, shape, tr.Position.X, tr.Position.Y, tr.Position.Z,
                        JPH_Quat.Identity, rb.MotionType,
                        rb.Friction, rb.Restitution, rb.LinearDamping,
                        rb.AngularDamping, rb.GravityFactor, out bodyId);
                    if (!created) continue;

                    rb._BodyId = bodyId;
                    rb._BodyCreated = true;
                }
                finally
                {
                    PhysicsBridge.JPH_Shape_Destroy(shape);
                }
            }

            // Phase 2: Step physics simulation
            PhysicsWorld.Instance.Step(world.DeltaTime);

            // Phase 3: Sync transforms back from Jolt for dynamic bodies
            foreach (int e in physEntities)
            {
                var rb = world.GetComponent<Rigidbody>(e);
                if (!rb._BodyCreated || rb.MotionType == JPH_MotionType.Static) continue;
                if (!PhysicsWorld.Instance.IsBodyActive(rb._BodyId)) continue;

                var tr = world.GetComponent<Transform>(e);
                bool isMovable = world.GetComponent<Movable>(e) != null;

                // Sync position from Jolt
                float px, py, pz;
                PhysicsWorld.Instance.GetBodyPosition(rb._BodyId, out px, out py, out pz);
                tr.Position.X = px;
                tr.Position.Y = py;
                tr.Position.Z = pz;

                if (isMovable)
                {
                    // Player: zero angular velocity to prevent tumbling,
                    // and don't sync rotation back (keep visual upright)
                    PhysicsWorld.Instance.SetAngularVelocity(e, 0f, 0f, 0f);
                }
                else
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
