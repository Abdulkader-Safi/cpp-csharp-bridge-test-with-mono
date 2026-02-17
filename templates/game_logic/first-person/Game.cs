using ECS;

public static class Game
{
    public static void Setup(World world)
    {
        PhysicsWorld.Instance.Init();

        // Controls:
        // - Move: WASD
        // - Jump: SPACE
        // - Look: Mouse (lock/unlock with ESC)
        // - Toggle first/third person: TAB

        // Lighting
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

        NativeBridge.SetAmbient(0.16f);
        NativeBridge.SetShadowBias(0.003f);
        NativeBridge.SetShadowMapSize(GameConstants.ShadowMapSize);

        // Ground (visual + physics)
        int groundMesh = NativeBridge.CreatePlaneMesh(40f, 40f, new Color(0.26f, 0.30f, 0.34f));
        world.SpawnMeshEntity(groundMesh, new Transform { Position = new Vec3(0f, -1f, 0f) });
        world.Spawn(
            new Transform { Position = new Vec3(0f, -1f, 0f) },
            new Rigidbody { MotionType = JPH_MotionType.Static, Friction = 0.9f },
            new Collider { Shape = ShapeType.Plane, PlaneHalfExtent = 120f }
        );

        // Player body (physics-only, no visible mesh) for a cleaner FPS view
        world.Spawn(
            new Transform { Position = new Vec3(0f, 1.2f, 0f) },
            new Collider
            {
                Shape = ShapeType.Capsule,
                CapsuleHalfHeight = 0.55f,
                CapsuleRadius = 0.35f,
                DebugColor = Color.Cyan
            },
            new Rigidbody
            {
                MotionType = JPH_MotionType.Dynamic,
                Friction = 0.8f,
                GravityFactor = 1.0f,
                LinearDamping = 0.08f,
                AngularDamping = 4.0f,
                LockRotation = true
            },
            new Movable { Speed = GameConstants.PlayerMoveSpeed },
            new Camera
            {
                Mode = CameraMode.FirstPerson,
                EyeHeight = 0.75f,
                Pitch = 0f,
                Yaw = 180f,
                Fov = 75f,
                MouseSensitivity = 0.10f
            }
        );

        // Corridor-style target blocks
        int blockMesh = NativeBridge.CreateBoxMesh(1f, 2f, 1f, new Color(0.78f, 0.28f, 0.20f));
        float[] zValues = { -4f, -8f, -12f, -16f, -20f };
        for (int i = 0; i < zValues.Length; i++)
        {
            int left = world.SpawnMeshEntity(blockMesh, new Transform { Position = new Vec3(-2.5f, 0f, zValues[i]) });
            world.AddComponent(left, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 1.0f, 0.5f) });
            world.AddComponent(left, new Rigidbody { MotionType = JPH_MotionType.Static });

            int right = world.SpawnMeshEntity(blockMesh, new Transform { Position = new Vec3(2.5f, 0f, zValues[i]) });
            world.AddComponent(right, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 1.0f, 0.5f) });
            world.AddComponent(right, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        PhysicsWorld.Instance.OptimizeBroadPhase();

        // Register systems (RenderSync must stay last)
        world.AddSystem(Systems.InputMovementSystem);
        world.AddSystem(Systems.TimerSystem);
        world.AddSystem(Systems.PhysicsSystem);
        // world.AddSystem(Systems.FreeCameraSystem); // Optional debug fly camera (0/1)
        world.AddSystem(Systems.CameraFollowSystem);
        world.AddSystem(Systems.LightSyncSystem);
        world.AddSystem(Systems.HierarchyTransformSystem);
        world.AddSystem(Systems.DebugOverlaySystem);
        world.AddSystem(Systems.DebugColliderRenderSystem);
        world.AddSystem(Systems.RenderSyncSystem);
    }
}
