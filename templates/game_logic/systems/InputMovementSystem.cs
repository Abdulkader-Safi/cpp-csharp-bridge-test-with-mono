using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void InputMovementSystem(World world)
        {
            if (FreeCameraState.IsActive) return;

            List<int> entities = world.Query(typeof(Movable), typeof(Transform));
            foreach (int e in entities)
            {
                var mov = world.GetComponent<Movable>(e);
                var tr = world.GetComponent<Transform>(e);

                float moveStep = mov.Speed * world.DeltaTime;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_LEFT) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
                    tr.Rotation.Y -= moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_RIGHT) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
                    tr.Rotation.Y += moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_UP) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
                    tr.Rotation.X -= moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_DOWN) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
                    tr.Rotation.X += moveStep;
            }
        }
    }
}
