using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void RenderSyncSystem(World world)
        {
            List<int> entities = world.Query(typeof(Transform), typeof(MeshComponent));
            foreach (int e in entities)
            {
                var tr = world.GetComponent<Transform>(e);
                var mc = world.GetComponent<MeshComponent>(e);

                if (mc._RendererEntityId >= 0)
                {
                    var wt = world.GetComponent<WorldTransform>(e);
                    float[] matrix = (wt != null) ? wt.Matrix : tr.ToMatrix();
                    NativeBridge.SetEntityTransform(mc._RendererEntityId, matrix);
                }
            }
        }
    }
}
