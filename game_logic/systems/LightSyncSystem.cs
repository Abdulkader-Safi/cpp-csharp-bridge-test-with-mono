using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void LightSyncSystem(World world)
        {
            List<int> entities = world.Query(typeof(Light), typeof(Transform));
            int slot = 0;
            foreach (int e in entities)
            {
                if (slot >= NativeBridge.MAX_LIGHTS) break;
                ref var light = ref world.GetRef<Light>(e);
                ref var tr = ref world.GetRef<Transform>(e);

                light._LightIndex = slot;

                float innerCos = (float)Math.Cos(light.InnerConeDeg * Transform.DegToRad);
                float outerCos = (float)Math.Cos(light.OuterConeDeg * Transform.DegToRad);

                NativeBridge.SetLight(slot, (int)light.Type,
                    tr.Position.X, tr.Position.Y, tr.Position.Z,
                    light.Direction.X, light.Direction.Y, light.Direction.Z,
                    light.LightColor.R, light.LightColor.G, light.LightColor.B, light.Intensity,
                    light.Radius, innerCos, outerCos,
                    light.CastShadow ? 1 : 0);
                slot++;
            }

            // Clear unused slots
            for (int i = slot; i < NativeBridge.MAX_LIGHTS; i++)
                NativeBridge.ClearLight(i);
        }
    }
}
