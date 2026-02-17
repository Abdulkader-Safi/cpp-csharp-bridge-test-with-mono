using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        const float GroundAcceleration = 40f;
        const float GroundDeceleration = 60f;
        const float AirControlFactor = 0.35f;
        const float JumpGroundedVelocityEpsilon = 0.75f;

        static bool wasSpacePressed_ = false;

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (current < target)
                return Math.Min(current + maxDelta, target);
            if (current > target)
                return Math.Max(current - maxDelta, target);
            return current;
        }

        public static void InputMovementSystem(World world)
        {
            if (FreeCameraState.IsActive) return;

            List<int> entities = world.Query(typeof(Movable), typeof(Transform), typeof(Rigidbody));
            foreach (int e in entities)
            {
                var movable = world.GetComponent<Movable>(e);
                var tr = world.GetComponent<Transform>(e);
                var rb = world.GetComponent<Rigidbody>(e);
                if (!rb._BodyCreated)
                    continue;

                float currentVx, currentVy, currentVz;
                PhysicsWorld.Instance.GetLinearVelocity(e, out currentVx, out currentVy, out currentVz);

                float speed = movable != null ? movable.Speed : GameConstants.PlayerMoveSpeed;
                float inputX = 0f;
                float inputZ = 0f;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
                    inputX -= 1f;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
                    inputX += 1f;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
                    inputZ += 1f;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
                    inputZ -= 1f;

                // Normalize input to prevent faster diagonal speed.
                float inputMagSq = inputX * inputX + inputZ * inputZ;
                if (inputMagSq > 1f)
                {
                    float invInputMag = 1f / (float)Math.Sqrt(inputMagSq);
                    inputX *= invInputMag;
                    inputZ *= invInputMag;
                }

                // Camera-relative movement on XZ plane.
                float moveDirX = 0f;
                float moveDirZ = 0f;
                var cam = world.GetComponent<Camera>(e);
                if (cam != null)
                {
                    double yawRad = cam.Yaw * Transform.DegToRad;

                    // Camera forward projected to XZ (toward look direction in third-person).
                    float fwdX = -(float)Math.Sin(yawRad);
                    float fwdZ = -(float)Math.Cos(yawRad);
                    float rightX = -fwdZ;
                    float rightZ = fwdX;

                    moveDirX = rightX * inputX + fwdX * inputZ;
                    moveDirZ = rightZ * inputX + fwdZ * inputZ;
                }
                else
                {
                    // Fallback to world-space axes if no camera is attached.
                    moveDirX = inputX;
                    moveDirZ = -inputZ;
                }

                float moveDirMagSq = moveDirX * moveDirX + moveDirZ * moveDirZ;
                if (moveDirMagSq > 1f)
                {
                    float invMoveDirMag = 1f / (float)Math.Sqrt(moveDirMagSq);
                    moveDirX *= invMoveDirMag;
                    moveDirZ *= invMoveDirMag;
                }

                float desiredVx = moveDirX * speed;
                float desiredVz = moveDirZ * speed;

                bool hasMoveInput = inputMagSq > 0.0001f;
                bool grounded = Math.Abs(currentVy) < JumpGroundedVelocityEpsilon;
                float accel = grounded ? GroundAcceleration : GroundAcceleration * AirControlFactor;
                float decel = grounded ? GroundDeceleration : GroundDeceleration * AirControlFactor;
                float maxDelta = (hasMoveInput ? accel : decel) * world.DeltaTime;

                float newVx = MoveTowards(currentVx, hasMoveInput ? desiredVx : 0f, maxDelta);
                float newVz = MoveTowards(currentVz, hasMoveInput ? desiredVz : 0f, maxDelta);

                // Jump (edge-detected).
                bool spaceDown = NativeBridge.IsKeyPressed(NativeBridge.KEY_SPACE);
                float finalVy = currentVy;
                if (spaceDown && !wasSpacePressed_ && grounded)
                {
                    finalVy = GameConstants.PlayerJumpVelocity;
                }
                wasSpacePressed_ = spaceDown;

                // Face the direction of travel.
                if (hasMoveInput && tr != null && moveDirMagSq > 0.0001f)
                {
                    tr.Rotation.Y = (float)(Math.Atan2(moveDirX, moveDirZ) * (180.0 / Math.PI));
                }

                // Apply movement and jump velocity.
                PhysicsWorld.Instance.SetLinearVelocity(e, newVx, finalVy, newVz);
            }
        }
    }
}
