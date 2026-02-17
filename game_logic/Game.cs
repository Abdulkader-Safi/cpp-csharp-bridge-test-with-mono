using System;
using ECS;

public static class Game
{
    static readonly string ModelPath = "models/AnimationLibrary_Godot_Standard.glb";

    public static void Setup(World world)
    {
        PhysicsWorld.Instance.Init();

        int meshId = NativeBridge.LoadMesh(ModelPath);
        if (meshId < 0)
        {
            Console.WriteLine("Failed to load model: " + ModelPath);
            return;
        }

        // Spawn movable entity (controlled by WASD)
        int player = world.SpawnMeshEntity(meshId, new Transform { Position = new Vec3(0f, 1f, 0f) });
        world.AddComponent(player, new Collider { Shape = ShapeType.Capsule, CapsuleHalfHeight = 0.6f, CapsuleRadius = 0.1f, DebugColor = Color.Blue });
        world.AddComponent(player, new Rigidbody
        {
            MotionType = JPH_MotionType.Dynamic,
            Friction = 0.5f,
            GravityFactor = 1.0f,
            AngularDamping = 100f
        });
        world.AddComponent(player, new Movable { Speed = 90f });
        world.AddComponent(player, new Camera());

        // Static prop entity offset to the right
        int prop = world.SpawnMeshEntity(meshId, new Transform { Position = new Vec3(2.5f, -0.32f, 0f) });
        world.AddComponent(prop, new Collider { Shape = ShapeType.Capsule, CapsuleHalfHeight = 0.4f, CapsuleRadius = 0.2f });
        world.AddComponent(prop, new Rigidbody { MotionType = JPH_MotionType.Static });

        // Directional sun light
        world.Spawn(
            new Transform(),
            new Light
            {
                Type = LightType.Directional,
                Direction = new Vec3(-1f, -0.5f, -0.5f),
                Intensity = 1f,
                CastShadow = true
            }
        );

        NativeBridge.SetAmbient(0.15f);
        NativeBridge.SetShadowBias(0.003f);
        NativeBridge.SetShadowMapSize(GameConstants.ShadowMapSize);

        // --- Procedural primitives showcase ---
        int groundMesh = NativeBridge.CreatePlaneMesh(25f, 25f, new Color(0.3f, 0.3f, 0.3f));
        world.SpawnMeshEntity(groundMesh, new Transform { Position = new Vec3(0f, -1f, 0f) });

        int boxMesh = NativeBridge.CreateBoxMesh(1f, 1f, 1f, new Color(0.8f, 0.2f, 0.2f));
        foreach (var pos in new Vec3[] { new Vec3(-4f, -0.5f, -8f), new Vec3(-4f, -0.5f, -4f), new Vec3(-4f, -0.5f, 0f), new Vec3(-4f, -0.5f, 4f), new Vec3(-4f, -0.5f, 8f) })
        {
            int id = world.SpawnMeshEntity(boxMesh, new Transform { Position = pos });
            world.AddComponent(id, new Collider { Shape = ShapeType.Box, BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f) });
            world.AddComponent(id, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        int sphereMesh = NativeBridge.CreateSphereMesh(0.5f, 32, 16, new Color(0.2f, 0.8f, 0.2f));
        foreach (var pos in new Vec3[] { new Vec3(-6f, -0.5f, -8f), new Vec3(-6f, -0.5f, -4f), new Vec3(-6f, -0.5f, 0f), new Vec3(-6f, -0.5f, 4f), new Vec3(-6f, -0.5f, 8f) })
        {
            int id = world.SpawnMeshEntity(sphereMesh, new Transform { Position = pos });
            world.AddComponent(id, new Collider { Shape = ShapeType.Sphere, SphereRadius = 0.5f });
            world.AddComponent(id, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        int cylMesh = NativeBridge.CreateCylinderMesh(0.4f, 1f, 32, new Color(0.2f, 0.2f, 0.8f));
        foreach (var pos in new Vec3[] { new Vec3(-8f, -0.5f, -8f), new Vec3(-8f, -0.5f, -4f), new Vec3(-8f, -0.5f, 0f), new Vec3(-8f, -0.5f, 4f), new Vec3(-8f, -0.5f, 8f) })
        {
            int id = world.SpawnMeshEntity(cylMesh, new Transform { Position = pos });
            world.AddComponent(id, new Collider { Shape = ShapeType.Cylinder, CylinderHalfHeight = 0.5f, CylinderRadius = 0.4f });
            world.AddComponent(id, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        int capMesh = NativeBridge.CreateCapsuleMesh(0.3f, 0.6f, 32, 16, new Color(0.9f, 0.8f, 0.2f));
        foreach (var pos in new Vec3[] { new Vec3(-10f, -0.5f, -8f), new Vec3(-10f, -0.5f, -4f), new Vec3(-10f, -0.5f, 0f), new Vec3(-10f, -0.5f, 4f), new Vec3(-10f, -0.5f, 8f) })
        {
            int id = world.SpawnMeshEntity(capMesh, new Transform { Position = pos });
            world.AddComponent(id, new Collider { Shape = ShapeType.Capsule, CapsuleHalfHeight = 0.3f, CapsuleRadius = 0.3f });
            world.AddComponent(id, new Rigidbody { MotionType = JPH_MotionType.Static });
        }

        // --- Physics demo entities ---

        // Physics ground plane (static)
        world.Spawn(
            new Transform { Position = new Vec3(0f, -1f, 0f) },
            new Rigidbody { MotionType = JPH_MotionType.Static, Friction = 0.8f },
            new Collider { Shape = ShapeType.Plane, PlaneHalfExtent = 100f }
        );

        PhysicsWorld.Instance.OptimizeBroadPhase();

        // Register systems (order matters - RenderSync always last)
        world.AddSystem(Systems.InputMovementSystem);
        world.AddSystem(Systems.TimerSystem);
        world.AddSystem(Systems.PhysicsSystem);
        // world.AddSystem(Systems.FreeCameraSystem);
        world.AddSystem(Systems.CameraFollowSystem);
        world.AddSystem(Systems.LightSyncSystem);
        world.AddSystem(Systems.HierarchyTransformSystem);
        world.AddSystem(Systems.DebugOverlaySystem);
        world.AddSystem(Systems.DebugColliderRenderSystem);
        world.AddSystem(Systems.RenderSyncSystem);
    }
}
