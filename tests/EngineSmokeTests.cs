using System;
using System.Collections.Generic;
using ECS;

public static class EngineSmokeTests
{
    static int testsRun;

    public static int Main()
    {
        try
        {
            TestSpawnAndQuery();
            TestDespawnCascadesHierarchy();
            TestSystemsRunInOrderAndReload();
            TestStructComponentRefMutation();

            Console.WriteLine("[PASS] All tests passed (" + testsRun + " total)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[FAIL] " + ex.Message);
            return 1;
        }
    }

    static void TestSpawnAndQuery()
    {
        var world = new World();

        int e1 = world.Spawn(new Transform());
        int e2 = world.Spawn(new Transform(), new Movable());
        int e3 = world.Spawn(new Movable());

        Assert(world.IsAlive(e1), "Spawn should mark entity as alive");
        Assert(world.IsAlive(e3), "All spawned entities should be alive");
        Assert(world.HasComponent<Transform>(e1), "Entity should have Transform");
        Assert(!world.HasComponent<Movable>(e1), "Entity should not have Movable");

        var movingTransforms = world.Query(typeof(Transform), typeof(Movable));
        Assert(movingTransforms.Count == 1, "Query should return exactly one entity");
        Assert(movingTransforms[0] == e2, "Query should return the entity with both components");

        testsRun++;
    }

    static void TestDespawnCascadesHierarchy()
    {
        var world = new World();

        int parent = world.Spawn(new Transform());
        int child = world.Spawn(new Transform(), new Hierarchy { Parent = parent });

        world.Despawn(parent);

        Assert(!world.IsAlive(parent), "Parent should be despawned");
        Assert(!world.IsAlive(child), "Child should be cascade-despawned");
        Assert(!world.HasComponent<Transform>(parent), "Parent components should be removed");
        Assert(!world.HasComponent<Transform>(child), "Child components should be removed");

        testsRun++;
    }

    static void TestSystemsRunInOrderAndReload()
    {
        var world = new World();
        var calls = new List<string>();

        world.AddSystem("A", _ => calls.Add("A1"));
        world.AddSystem("B", _ => calls.Add("B1"));
        world.RunSystems();

        Assert(calls.Count == 2, "Both systems should run");
        Assert(calls[0] == "A1" && calls[1] == "B1", "Systems should run in registration order");

        var replacements = new Dictionary<string, Action<World>>
        {
            ["A"] = _ => calls.Add("A2")
        };
        int swapped = world.ReloadSystems(replacements);
        Assert(swapped == 1, "Exactly one system should be swapped");

        calls.Clear();
        world.RunSystems();
        Assert(calls.Count == 2, "Both systems should run after reload");
        Assert(calls[0] == "A2" && calls[1] == "B1", "Reloaded system should use replacement action");

        testsRun++;
    }

    static void TestStructComponentRefMutation()
    {
        var world = new World();

        int e = world.Spawn(new Transform { Position = new Vec3(1f, 2f, 3f) });

        // Mutate via ref
        ref var tr = ref world.GetRef<Transform>(e);
        tr.Position.X = 10f;

        // Read back — should reflect mutation
        ref var tr2 = ref world.GetRef<Transform>(e);
        Assert(tr2.Position.X == 10f, "Struct ref mutation should persist (got " + tr2.Position.X + ")");

        // Add component after creation
        world.AddComponent(e, new Movable { Speed = 42f });
        Assert(world.HasComponent<Movable>(e), "AddComponent should add component");
        ref var m = ref world.GetRef<Movable>(e);
        Assert(m.Speed == 42f, "Added component should have correct value");

        testsRun++;
    }

    static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }
}
