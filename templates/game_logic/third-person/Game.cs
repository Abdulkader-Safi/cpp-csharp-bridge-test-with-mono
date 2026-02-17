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
        // - Zoom: Mouse Wheel
        // - Toggle first/third person: TAB

        // Lighting
        world.Spawn(
            new Transform(),
            new Light
            {
                Type = LightType.Directional,
                Direction = new Vec3(-1f, -0.6f, -0.4f),
                Intensity = 1.0f,
                CastShadow = true
            }
        );

        NativeBridge.SetAmbient(0.18f);
        NativeBridge.SetShadowBias(0.003f);
        NativeBridge.SetShadowMapSize(GameConstants.ShadowMapSize);

        // Ground (visual + physics)
        int groundMesh = NativeBridge.CreatePlaneMesh(40f, 40f, new Color(0.30f, 0.33f, 0.36f));
        world.SpawnMeshEntity(groundMesh, new Transform { Position = new Vec3(0f, -1f, 0f) });
        world.Spawn(
            new Transform { Position = new Vec3(0f, -1f, 0f) },
            new Rigidbody { MotionType = JPH_MotionType.Static, Friction = 0.9f },
            new Collider { Shape = ShapeType.Plane, PlaneHalfExtent = 120f }
        );

        // Player (visible capsule)
        int playerMesh = NativeBridge.CreateCapsuleMesh(0.35f, 1.1f, 32, 16, new Color(0.18f, 0.45f, 0.95f));
        int player = world.SpawnMeshEntity(playerMesh, new Transform { Position = new Vec3(0f, 1.2f, 0f) });
        world.AddComponent(player, new Collider
        {
            Shape = ShapeType.Capsule,
            CapsuleHalfHeight = 0.55f,
            CapsuleRadius = 0.35f,
            DebugColor = Color.Blue
        });
        world.AddComponent(player, new Rigidbody
        {
            MotionType = JPH_MotionType.Dynamic,
            Friction = 0.8f,
            GravityFactor = 1.0f,
            LinearDamping = 0.08f,
            AngularDamping = 4.0f,
            LockRotation = true
        });
        world.AddComponent(player, new Movable { Speed = GameConstants.PlayerMoveSpeed });
        world.AddComponent(player, new Camera
        {
            Mode = CameraMode.ThirdPerson,
            Offset = new Vec3(0f, 0f, 5.5f),
            Pitch = 18f,
            Yaw = 0f,
            MinDistance = 2.0f,
            MaxDistance = 12.0f,
            ZoomSpeed = 1.8f,
            MouseSensitivity = 0.12f,
            Fov = 55f
        });

        // A few static obstacles for movement/collision testing
        int blockMesh = NativeBridge.CreateBoxMesh(1.4f, 1.4f, 1.4f, new Color(0.80f, 0.26f, 0.26f));
        float[] obstacleXs = { -4f, -2f, 0f, 2f, 4f };
        for (int i = 0; i < obstacleXs.Length; i++)
        {
            int block = world.SpawnMeshEntity(blockMesh, new Transform { Position = new Vec3(obstacleXs[i], -0.3f, -8f) });
            world.AddComponent(block, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.7f, 0.7f, 0.7f) });
            world.AddComponent(block, new Rigidbody { MotionType = JPH_MotionType.Static });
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
