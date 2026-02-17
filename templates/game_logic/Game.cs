using System;
using ECS;

public static class Game
{
    public static void Setup(World world)
    {
        PhysicsWorld.Instance.Init();

        // Directional sun light
        world.Spawn(
            new Transform(),
            new Light
            {
                Type = LightType.Directional,
                Direction = new Vec3(-1f, -0.5f, -0.5f),
                Intensity = 1.0f,
                CastShadow = true
            }
        );

        NativeBridge.SetAmbient(0.15f);
        NativeBridge.SetShadowBias(0.0005f);
        NativeBridge.SetShadowMapSize(GameConstants.ShadowMapSize);

        // Ground plane (visual)
        int groundMesh = NativeBridge.CreatePlaneMesh(25f, 25f, new Color(0.3f, 0.3f, 0.3f));
        world.SpawnMeshEntity(groundMesh, new Transform { Position = new Vec3(0f, -1f, 0f) });

        // Ground plane (physics — static)
        world.Spawn(
            new Transform { Position = new Vec3(0f, -1f, 0f) },
            new Rigidbody { MotionType = JPH_MotionType.Static, Friction = 0.8f },
            new Collider { Shape = ShapeType.Plane, PlaneHalfExtent = 100f }
        );

        // A red box
        int boxMesh = NativeBridge.CreateBoxMesh(1f, 1f, 1f, new Color(0.8f, 0.2f, 0.2f));
        int box = world.SpawnMeshEntity(boxMesh, new Transform { Position = new Vec3(0f, -0.5f, -3f) });
        world.AddComponent(box, new Movable { Speed = 90f });
        world.AddComponent(box, new MoveSpeedModifier { Multiplier = 1f });
        world.AddComponent(box, new Camera());

        PhysicsWorld.Instance.OptimizeBroadPhase();

        // Register systems via feature modules (hybrid ECS composition).
        IFeatureModule[] modules = GameFeatureModules.CreateDefault();
        for (int i = 0; i < modules.Length; i++)
            modules[i].Register(world);
    }
}
