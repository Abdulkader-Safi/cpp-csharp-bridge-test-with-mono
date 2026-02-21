using System;
using ECS;

public static class Game
{
    public static void Setup(World world)
    {
        PhysicsWorld.Instance.Init();

        int playerMesh = NativeBridge.LoadSkinnedMesh("models/AnimationLibrary_Godot_Standard.glb");
        if (playerMesh >= 0)
        {
            Console.WriteLine("[Game] Player mesh loaded (skinned).");
            string[] animNames = NativeBridge.GetAnimationNames(playerMesh);
            if (animNames.Length > 0)
            {
                Console.WriteLine("[Game] Found " + animNames.Length + " animations:");
                foreach (string name in animNames)
                    Console.WriteLine("  - " + name);
            }
        }
        else
        {
            Console.WriteLine("[Game] Player mesh load failed; using procedural capsule fallback.");
            playerMesh = NativeBridge.CreateCapsuleMesh(0.3f, 1.2f, 32, 16, new Color(0.2f, 0.4f, 1.0f));
        }
        int player = world.SpawnMeshEntity(
            playerMesh,
            new Transform
            {
                Position = new Vec3(0f, 0f, 0f)
            }
        );
        if (NativeBridge.GetAnimationCount(playerMesh) > 0)
        {
            world.AddComponent(player, new Animator
            {
                ClipName = "Idle_Loop",
                IdleClip = "Idle_Loop",
                MoveClip = "Jog_Fwd_Loop"
            });
            ref var mc = ref world.GetRef<MeshComponent>(player);
            mc.RenderOffset = new Vec3(0f, -0.7f, 0f);
        }
        world.AddComponent(player, new Collider
        {
            Shape = ShapeType.Capsule,
            CapsuleHalfHeight = 0.58f,
            CapsuleRadius = 0.12f,
            DebugColor = Color.Blue
        });
        world.AddComponent(player, new Rigidbody
        {
            MotionType = JPH_MotionType.Dynamic,
            Friction = 0.8f,
            GravityFactor = 1.0f,
            LinearDamping = 0.1f,
            AngularDamping = 4f,
            LockRotation = true
        });
        world.AddComponent(player, new Movable { Speed = GameConstants.PlayerMoveSpeed });
        world.AddComponent(player, new MoveSpeedModifier { Multiplier = 1f });
        world.AddComponent(player, new Camera());

        // Nearby static collision markers so movement/collision is easy to verify.
        int markerMesh = NativeBridge.CreateBoxMesh(1f, 1f, 1f, new Color(0.9f, 0.3f, 0.3f));
        int markerFront = world.SpawnMeshEntity(markerMesh, new Transform { Position = new Vec3(0f, -0.5f, -3f) });
        world.AddComponent(markerFront, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f) });
        world.AddComponent(markerFront, new Rigidbody { MotionType = JPH_MotionType.Static });

        int markerRight = world.SpawnMeshEntity(markerMesh, new Transform { Position = new Vec3(2f, -0.5f, 0f) });
        world.AddComponent(markerRight, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f) });
        world.AddComponent(markerRight, new Rigidbody { MotionType = JPH_MotionType.Static });

        int markerLeft = world.SpawnMeshEntity(markerMesh, new Transform { Position = new Vec3(-2f, -0.5f, 0f) });
        world.AddComponent(markerLeft, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f) });
        world.AddComponent(markerLeft, new Rigidbody { MotionType = JPH_MotionType.Static });

        // Directional sun light
        world.Spawn(
            new Transform(),
            new Light
            {
                Type = LightType.Directional,
                Direction = new Vec3(0.5f, -1f, -0.5f),
                Intensity = 1f,
                CastShadow = true
            }
        );

        NativeBridge.SetAmbient(0.15f);
        NativeBridge.SetShadowBias(0.001f);
        NativeBridge.SetShadowMapSize(GameConstants.ShadowMapSize);

        // --- Procedural primitives showcase ---
        int groundMesh = NativeBridge.CreatePlaneMesh(25f, 25f, new Color(0.3f, 0.3f, 0.3f));
        world.SpawnMeshEntity(groundMesh, new Transform { Position = new Vec3(0f, -1f, 0f) });

        int boxMesh = NativeBridge.CreateBoxMesh(1f, 1f, 1f, new Color(0.8f, 0.2f, 0.2f));
        int sphereMesh = NativeBridge.CreateSphereMesh(0.5f, 32, 16, new Color(0.2f, 0.8f, 0.2f));
        int cylMesh = NativeBridge.CreateCylinderMesh(0.4f, 1f, 32, new Color(0.2f, 0.2f, 0.8f));
        int capMesh = NativeBridge.CreateCapsuleMesh(0.3f, 0.6f, 32, 16, new Color(0.9f, 0.8f, 0.2f));
        foreach (var pos in new float[] { -12f, -8f, -4f, 0f, 4f, 8f, 12f })
        {
            int box = world.SpawnMeshEntity(boxMesh, new Transform { Position = new Vec3(-4f, -0.5f, pos) });
            world.AddComponent(box, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f) });
            world.AddComponent(box, new Rigidbody { MotionType = JPH_MotionType.Static });

            int sphere = world.SpawnMeshEntity(sphereMesh, new Transform { Position = new Vec3(-6f, -0.5f, pos) });
            world.AddComponent(sphere, new Collider { Shape = ShapeType.Sphere, SphereRadius = 0.5f });
            world.AddComponent(sphere, new Rigidbody { MotionType = JPH_MotionType.Static });

            int cyl = world.SpawnMeshEntity(cylMesh, new Transform { Position = new Vec3(-8f, -0.5f, pos) });
            world.AddComponent(cyl, new Collider { Shape = ShapeType.Cylinder, CylinderHalfHeight = 0.5f, CylinderRadius = 0.4f });
            world.AddComponent(cyl, new Rigidbody { MotionType = JPH_MotionType.Static });

            int cap = world.SpawnMeshEntity(capMesh, new Transform { Position = new Vec3(-10f, -0.5f, pos) });
            world.AddComponent(cap, new Collider { Shape = ShapeType.Capsule, CapsuleHalfHeight = 0.3f, CapsuleRadius = 0.3f });
            world.AddComponent(cap, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        // --- Physics demo entities ---

        // Physics ground plane (static)
        world.Spawn(
            new Transform { Position = new Vec3(0f, -1f, 0f) },
            new Rigidbody { MotionType = JPH_MotionType.Static, Friction = 0.8f },
            new Collider { Shape = ShapeType.Plane, PlaneHalfExtent = 100f }
        );

        PhysicsWorld.Instance.OptimizeBroadPhase();

        // Register systems via feature modules (hybrid ECS composition).
        IFeatureModule[] modules = GameFeatureModules.CreateDefault();
        for (int i = 0; i < modules.Length; i++)
            modules[i].Register(world);
    }
}
