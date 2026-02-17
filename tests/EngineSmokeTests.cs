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
        Assert(world.GetComponent<Movable>(e1) == null, "Entity should not have Movable");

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
        Assert(world.GetComponent<Transform>(parent) == null, "Parent components should be removed");
        Assert(world.GetComponent<Transform>(child) == null, "Child components should be removed");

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

    static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }
}
