namespace ECS
{
    public sealed class RotationCommand
    {
        public float DeltaPitchDeg;
        public float DeltaYawDeg;
    }

    public interface IRotationCapability
    {
        RotationCommand Resolve(World world, int entity, Movable movable);
    }

    public sealed class ArrowKeyRotationCapability : IRotationCapability
    {
        public RotationCommand Resolve(World world, int entity, Movable movable)
        {
            float speed = movable != null ? movable.Speed : 90f;
            float moveStep = speed * world.DeltaTime;

            float deltaYaw = 0f;
            float deltaPitch = 0f;

            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_LEFT) ||
                NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
                deltaYaw -= moveStep;

            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_RIGHT) ||
                NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
                deltaYaw += moveStep;

            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_UP) ||
                NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
                deltaPitch -= moveStep;

            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_DOWN) ||
                NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
                deltaPitch += moveStep;

            return new RotationCommand
            {
                DeltaPitchDeg = deltaPitch,
                DeltaYawDeg = deltaYaw
            };
        }
    }

    public sealed class MoveSpeedRotationDecorator : IRotationCapability
    {
        private readonly IRotationCapability inner_;

        public MoveSpeedRotationDecorator(IRotationCapability inner)
        {
            inner_ = inner;
        }

        public RotationCommand Resolve(World world, int entity, Movable movable)
        {
            RotationCommand command = inner_.Resolve(world, entity, movable);
            var modifier = world.GetComponent<MoveSpeedModifier>(entity);
            if (modifier == null)
                return command;

            float multiplier = modifier.Multiplier;
            if (multiplier < 0f)
                multiplier = 0f;

            command.DeltaPitchDeg *= multiplier;
            command.DeltaYawDeg *= multiplier;
            return command;
        }
    }
}
