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
                ref var tr = ref world.GetRef<Transform>(e);
                ref var mc = ref world.GetRef<MeshComponent>(e);

                if (mc._RendererEntityId >= 0)
                {
                    bool hasWt = world.HasComponent<WorldTransform>(e);
                    float[] matrix = hasWt ? world.GetRef<WorldTransform>(e).Matrix : tr.ToMatrix();
                    // Apply render offset (e.g. shift skinned mesh down to align feet with capsule bottom)
                    if (mc.RenderOffset.X != 0f || mc.RenderOffset.Y != 0f || mc.RenderOffset.Z != 0f)
                    {
                        matrix[12] += mc.RenderOffset.X;
                        matrix[13] += mc.RenderOffset.Y;
                        matrix[14] += mc.RenderOffset.Z;
                    }
                    NativeBridge.SetEntityTransform(mc._RendererEntityId, matrix);
                }
            }
        }
    }
}
