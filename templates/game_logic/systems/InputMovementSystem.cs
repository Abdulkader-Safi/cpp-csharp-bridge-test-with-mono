using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        static readonly IRotationCapability rotationCapability_ =
            new MoveSpeedRotationDecorator(new ArrowKeyRotationCapability());

        public static void InputMovementSystem(World world)
        {
            if (FreeCameraState.IsActive) return;

            List<int> entities = world.Query(typeof(Movable), typeof(Transform));
            foreach (int e in entities)
            {
                ref var mov = ref world.GetRef<Movable>(e);
                ref var tr = ref world.GetRef<Transform>(e);
                RotationCommand command = rotationCapability_.Resolve(world, e, mov);
                tr.Rotation.X += command.DeltaPitchDeg;
                tr.Rotation.Y += command.DeltaYawDeg;
            }
        }
    }
}
