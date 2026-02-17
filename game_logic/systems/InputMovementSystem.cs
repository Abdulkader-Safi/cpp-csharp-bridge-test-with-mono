using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        static bool _WasSpacePressed = false;

        public static void InputMovementSystem(World world)
        {
            if (FreeCameraState.IsActive) return;

            List<int> entities = world.Query(typeof(Movable), typeof(Transform), typeof(Rigidbody));
            foreach (int e in entities)
            {
                var rb = world.GetComponent<Rigidbody>(e);
                if (!rb._BodyCreated) continue;

                float vx, vy, vz;
                PhysicsWorld.Instance.GetLinearVelocity(e, out vx, out vy, out vz);

                float speed = GameConstants.PlayerMoveSpeed;
                float moveX = 0f, moveZ = 0f;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
                    moveX -= speed;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
                    moveX += speed;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
                    moveZ -= speed;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
                    moveZ += speed;

                // Set XZ velocity from input, preserve Y (gravity/jump)
                PhysicsWorld.Instance.SetLinearVelocity(e, moveX, vy, moveZ);

                // Jump (edge-detected, only when grounded)
                bool spaceDown = NativeBridge.IsKeyPressed(NativeBridge.KEY_SPACE);
                if (spaceDown && !_WasSpacePressed && Math.Abs(vy) < 0.5f)
                {
                    PhysicsWorld.Instance.AddImpulse(e, 0f, GameConstants.JumpForce, 0f);
                }
                _WasSpacePressed = spaceDown;
            }
        }
    }
}
