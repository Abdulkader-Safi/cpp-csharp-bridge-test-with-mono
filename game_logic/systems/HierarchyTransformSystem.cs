using System;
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
                var tr = world.GetComponent<Transform>(e);
                var hier = world.GetComponent<Hierarchy>(e);

                float[] localMatrix = tr.ToMatrix();

                if (hier != null && hier.Parent >= 0 && world.IsAlive(hier.Parent))
                {
                    // Walk parent chain to get parent's world transform
                    float[] parentWorld = GetWorldMatrix(world, hier.Parent);
                    float[] worldMatrix = Transform.MultiplyMatrices(parentWorld, localMatrix);

                    var wt = world.GetComponent<WorldTransform>(e);
                    if (wt == null)
                    {
                        wt = new WorldTransform();
                        world.AddComponent(e, wt);
                    }
                    wt.Matrix = worldMatrix;
                }
                else
                {
                    // Root entity — world transform is local transform
                    var wt = world.GetComponent<WorldTransform>(e);
                    if (wt != null)
                    {
                        wt.Matrix = localMatrix;
                    }
                }
            }
        }

        private static float[] GetWorldMatrix(World world, int entity)
        {
            var tr = world.GetComponent<Transform>(entity);
            if (tr == null)
                return (float[])WorldTransform.Identity.Clone();

            float[] localMatrix = tr.ToMatrix();
            var hier = world.GetComponent<Hierarchy>(entity);

            if (hier != null && hier.Parent >= 0 && world.IsAlive(hier.Parent))
            {
                float[] parentWorld = GetWorldMatrix(world, hier.Parent);
                return Transform.MultiplyMatrices(parentWorld, localMatrix);
            }

            return localMatrix;
        }
    }
}
