using System;

namespace ECS
{
    public sealed class MovementCommand
    {
        public float DesiredVx;
        public float DesiredVz;
        public bool HasMoveInput;
        public bool HasFacing;
        public float FacingYawDeg;
    }

    public interface IMovementCapability
    {
        MovementCommand Resolve(World world, int entity, Movable movable, Camera cam);
    }

    public sealed class CameraRelativeMovementCapability : IMovementCapability
    {
        public MovementCommand Resolve(World world, int entity, Movable movable, Camera cam)
        {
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

            float inputMagSq = inputX * inputX + inputZ * inputZ;
            if (inputMagSq > 1f)
            {
                float invInputMag = 1f / (float)Math.Sqrt(inputMagSq);
                inputX *= invInputMag;
                inputZ *= invInputMag;
            }

            float moveDirX;
            float moveDirZ;
            if (cam != null)
            {
                double yawRad = cam.Yaw * Transform.DegToRad;
                float fwdX = -(float)Math.Sin(yawRad);
                float fwdZ = -(float)Math.Cos(yawRad);
                float rightX = -fwdZ;
                float rightZ = fwdX;

                moveDirX = rightX * inputX + fwdX * inputZ;
                moveDirZ = rightZ * inputX + fwdZ * inputZ;
            }
            else
            {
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

            var command = new MovementCommand();
            command.HasMoveInput = inputMagSq > 0.0001f;
            command.DesiredVx = moveDirX * speed;
            command.DesiredVz = moveDirZ * speed;
            command.HasFacing = command.HasMoveInput && moveDirMagSq > 0.0001f;
            command.FacingYawDeg = command.HasFacing
                ? (float)(Math.Atan2(moveDirX, moveDirZ) * (180.0 / Math.PI))
                : 0f;
            return command;
        }
    }

    public sealed class MoveSpeedModifierCapabilityDecorator : IMovementCapability
    {
        private readonly IMovementCapability inner_;

        public MoveSpeedModifierCapabilityDecorator(IMovementCapability inner)
        {
            inner_ = inner;
        }

        public MovementCommand Resolve(World world, int entity, Movable movable, Camera cam)
        {
            MovementCommand command = inner_.Resolve(world, entity, movable, cam);
            var modifier = world.GetComponent<MoveSpeedModifier>(entity);
            if (modifier == null)
                return command;

            float multiplier = Math.Max(0f, modifier.Multiplier);
            command.DesiredVx *= multiplier;
            command.DesiredVz *= multiplier;
            return command;
        }
    }
}
