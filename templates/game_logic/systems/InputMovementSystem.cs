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
                var mov = world.GetComponent<Movable>(e);
                var tr = world.GetComponent<Transform>(e);
                RotationCommand command = rotationCapability_.Resolve(world, e, mov);
                tr.Rotation.X += command.DeltaPitchDeg;
                tr.Rotation.Y += command.DeltaYawDeg;
            }
        }
    }
}
