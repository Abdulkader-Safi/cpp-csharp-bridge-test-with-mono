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
        const float IdleHorizontalSleepVelocityEpsilon = 0.05f;

        static readonly IMovementCapability movementCapability_ =
            new MoveSpeedModifierCapabilityDecorator(
                new CameraRelativeMovementCapability());

        static bool wasSpacePressed_ = false;

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (current < target)
                return Math.Min(current + maxDelta, target);
            if (current > target)
                return Math.Max(current - maxDelta, target);
            return current;
        }

        private static float NormalizeAngleDeg(float angleDeg)
        {
            float wrapped = angleDeg % 360f;
            if (wrapped > 180f) wrapped -= 360f;
            if (wrapped < -180f) wrapped += 360f;
            return wrapped;
        }

        private static float MoveTowardsAngleDeg(float currentDeg, float targetDeg, float maxDeltaDeg)
        {
            float delta = NormalizeAngleDeg(targetDeg - currentDeg);
            if (delta > maxDeltaDeg) delta = maxDeltaDeg;
            if (delta < -maxDeltaDeg) delta = -maxDeltaDeg;
            return currentDeg + delta;
        }

        public static void InputMovementSystem(World world)
        {
            if (FreeCameraState.IsActive) return;

            bool spaceDown = NativeBridge.IsKeyPressed(NativeBridge.KEY_SPACE);
            bool wantsJump = spaceDown && !wasSpacePressed_;
            wasSpacePressed_ = spaceDown;

            List<int> entities = world.Query(typeof(Movable), typeof(Transform), typeof(Rigidbody));
            foreach (int e in entities)
            {
                ref var movable = ref world.GetRef<Movable>(e);
                ref var tr = ref world.GetRef<Transform>(e);
                ref var rb = ref world.GetRef<Rigidbody>(e);
                if (!rb._BodyCreated)
                    continue;

                float currentVx, currentVy, currentVz;
                PhysicsWorld.Instance.GetLinearVelocity(e, out currentVx, out currentVy, out currentVz);

                bool hasCam = world.HasComponent<Camera>(e);
                Camera cam = hasCam ? world.GetRef<Camera>(e) : default;
                MovementCommand command = movementCapability_.Resolve(world, e, movable, hasCam ? cam : (Camera?)null);

                bool grounded = Math.Abs(currentVy) < JumpGroundedVelocityEpsilon;
                float accel = grounded
                    ? GroundAcceleration
                    : GroundAcceleration * AirControlFactor;
                float decel = grounded
                    ? GroundDeceleration
                    : GroundDeceleration * AirControlFactor;
                float maxDelta = (command.HasMoveInput ? accel : decel) * world.DeltaTime;

                float newVx = MoveTowards(currentVx, command.HasMoveInput ? command.DesiredVx : 0f, maxDelta);
                float newVz = MoveTowards(currentVz, command.HasMoveInput ? command.DesiredVz : 0f, maxDelta);

                // Jump (edge-detected).
                float finalVy = currentVy;
                if (wantsJump && grounded)
                {
                    finalVy = GameConstants.PlayerJumpVelocity;
                }

                // Face intended movement direction from input/camera mapping.
                if (command.HasFacing)
                {
                    float targetYawDeg = command.FacingYawDeg;
                    float maxTurnDelta = GameConstants.PlayerTurnSpeedDegPerSec * world.DeltaTime;
                    float nextYawDeg = MoveTowardsAngleDeg(tr.Rotation.Y, targetYawDeg, maxTurnDelta);
                    tr.Rotation.Y = NormalizeAngleDeg(nextYawDeg);
                }

                // Apply movement and jump velocity.
                bool shouldLetPhysicsSleep =
                    grounded &&
                    !command.HasMoveInput &&
                    !wantsJump &&
                    Math.Abs(newVx) < IdleHorizontalSleepVelocityEpsilon &&
                    Math.Abs(newVz) < IdleHorizontalSleepVelocityEpsilon &&
                    Math.Abs(finalVy) < JumpGroundedVelocityEpsilon;

                if (shouldLetPhysicsSleep)
                    continue;

                PhysicsWorld.Instance.SetLinearVelocity(e, newVx, finalVy, newVz);
            }
        }
    }
}
