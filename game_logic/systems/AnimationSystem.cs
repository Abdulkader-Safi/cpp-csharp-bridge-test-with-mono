using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        public static void AnimationSystem(World world)
        {
            List<int> entities = world.Query(typeof(Animator), typeof(MeshComponent));
            foreach (int e in entities)
            {
                ref var anim = ref world.GetRef<Animator>(e);
                if (anim._AnimHandle < 0)
                {
                    ref var mc = ref world.GetRef<MeshComponent>(e);
                    if (mc._RendererEntityId >= 0)
                    {
                        anim._AnimHandle = NativeBridge.CreateAnimator(mc._RendererEntityId);
                        if (anim._AnimHandle >= 0 && !string.IsNullOrEmpty(anim.ClipName))
                        {
                            NativeBridge.SetAnimation(anim._AnimHandle, anim.ClipName);
                            anim._CurrentClipName = anim.ClipName;
                        }
                    }
                }
                if (anim._AnimHandle >= 0)
                {
                    // Switch between idle/move clips based on horizontal velocity
                    if (world.HasComponent<Rigidbody>(e)
                        && !string.IsNullOrEmpty(anim.IdleClip)
                        && !string.IsNullOrEmpty(anim.MoveClip))
                    {
                        PhysicsWorld.Instance.GetLinearVelocity(e, out float vx, out float vy, out float vz);
                        float hSpeed = MathF.Sqrt(vx * vx + vz * vz);
                        string targetClip = hSpeed > 0.5f ? anim.MoveClip : anim.IdleClip;
                        if (targetClip != anim._CurrentClipName)
                        {
                            NativeBridge.SetAnimation(anim._AnimHandle, targetClip);
                            anim._CurrentClipName = targetClip;
                        }
                    }

                    NativeBridge.SetAnimationSpeed(anim._AnimHandle, anim.Speed);
                    NativeBridge.SetAnimationLooping(anim._AnimHandle, anim.Loop);
                    NativeBridge.SetAnimationPlaying(anim._AnimHandle, anim.Playing);
                    NativeBridge.UpdateAnimator(anim._AnimHandle, world.DeltaTime);
                }
            }
        }
    }
}
