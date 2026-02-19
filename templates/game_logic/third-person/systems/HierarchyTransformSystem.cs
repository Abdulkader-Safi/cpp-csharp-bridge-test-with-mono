using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void HierarchyTransformSystem(World world)
        {
            List<int> entities = world.Query(typeof(Transform));
            foreach (int e in entities)
            {
                ref var tr = ref world.GetRef<Transform>(e);
                bool hasHier = world.HasComponent<Hierarchy>(e);

                float[] localMatrix = tr.ToMatrix();

                if (hasHier)
                {
                    ref var hier = ref world.GetRef<Hierarchy>(e);
                    if (hier.Parent >= 0 && world.IsAlive(hier.Parent))
                    {
                        // Walk parent chain to get parent's world transform
                        float[] parentWorld = GetWorldMatrix(world, hier.Parent);
                        float[] worldMatrix = Transform.MultiplyMatrices(parentWorld, localMatrix);

                        if (world.HasComponent<WorldTransform>(e))
                        {
                            ref var wt = ref world.GetRef<WorldTransform>(e);
                            wt.Matrix = worldMatrix;
                        }
                        else
                        {
                            world.AddComponent(e, new WorldTransform { Matrix = worldMatrix });
                        }
                        continue;
                    }
                }

                // Root entity — world transform is local transform
                if (world.HasComponent<WorldTransform>(e))
                {
                    ref var wt = ref world.GetRef<WorldTransform>(e);
                    wt.Matrix = localMatrix;
                }
            }
        }

        private static float[] GetWorldMatrix(World world, int entity)
        {
            if (!world.HasComponent<Transform>(entity))
                return (float[])WorldTransform.Identity.Clone();

            ref var tr = ref world.GetRef<Transform>(entity);
            float[] localMatrix = tr.ToMatrix();

            if (world.HasComponent<Hierarchy>(entity))
            {
                ref var hier = ref world.GetRef<Hierarchy>(entity);
                if (hier.Parent >= 0 && world.IsAlive(hier.Parent))
                {
                    float[] parentWorld = GetWorldMatrix(world, hier.Parent);
                    return Transform.MultiplyMatrices(parentWorld, localMatrix);
                }
            }

            return localMatrix;
        }
    }
}
