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
                var player = world.GetComponent<Transform>(e);

                // float moveStep = mov.Speed * world.DeltaTime;
                float moveStep = GameConstants.movSpeed * world.DeltaTime;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_LEFT) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
                    player.Position.X -= moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_RIGHT) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
                    player.Position.X += moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_UP) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
                    player.Position.Z -= moveStep;

                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_DOWN) ||
                    NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
                    player.Position.Z += moveStep;
            }
        }
    }
}
