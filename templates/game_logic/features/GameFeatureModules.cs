using System;

namespace ECS
{
    internal static class FeatureSystemFactory
    {
        public static IGameSystem Safe(string name, Action<World> action)
        {
            return new ExceptionShieldSystemDecorator(
                new DelegateGameSystem(name, action),
                ex => Console.WriteLine("[SystemError] " + name + ": " + ex.Message));
        }

        public static IGameSystem SafeWhen(string name, Action<World> action, Func<World, bool> condition)
        {
            return new ConditionalSystemDecorator(Safe(name, action), condition);
        }
    }

    public sealed class CoreGameplayFeatureModule : IFeatureModule
    {
        public string Name
        {
            get { return "CoreGameplay"; }
        }

        public void Register(World world)
        {
            world.AddSystem(FeatureSystemFactory.Safe("InputMovementSystem", Systems.InputMovementSystem));
            world.AddSystem(FeatureSystemFactory.Safe("TimerSystem", Systems.TimerSystem));
            world.AddSystem(FeatureSystemFactory.Safe("PhysicsSystem", Systems.PhysicsSystem));
            world.AddSystem(FeatureSystemFactory.Safe("AnimationSystem", Systems.AnimationSystem));
        }
    }

    public sealed class CameraFeatureModule : IFeatureModule
    {
        public string Name
        {
            get { return "Camera"; }
        }

        public void Register(World world)
        {
            world.AddSystem(FeatureSystemFactory.Safe("FreeCameraSystem", Systems.FreeCameraSystem));
            world.AddSystem(FeatureSystemFactory.Safe("CameraFollowSystem", Systems.CameraFollowSystem));
        }
    }

    public sealed class SceneSyncFeatureModule : IFeatureModule
    {
        public string Name
        {
            get { return "SceneSync"; }
        }

        public void Register(World world)
        {
            world.AddSystem(FeatureSystemFactory.Safe("LightSyncSystem", Systems.LightSyncSystem));
            world.AddSystem(FeatureSystemFactory.Safe("HierarchyTransformSystem", Systems.HierarchyTransformSystem));
        }
    }

    public sealed class DebugFeatureModule : IFeatureModule
    {
        public string Name
        {
            get { return "Debug"; }
        }

        public void Register(World world)
        {
            world.AddSystem(FeatureSystemFactory.Safe("DebugOverlaySystem", Systems.DebugOverlaySystem));
            world.AddSystem(FeatureSystemFactory.SafeWhen(
                "DebugColliderRenderSystem",
                Systems.DebugColliderRenderSystem,
                _ => GameConstants.Debug));
        }
    }

    public sealed class RenderFeatureModule : IFeatureModule
    {
        public string Name
        {
            get { return "Render"; }
        }

        public void Register(World world)
        {
            // Keep this last in the pipeline so transforms are final before renderer sync.
            world.AddSystem(FeatureSystemFactory.Safe("RenderSyncSystem", Systems.RenderSyncSystem));
        }
    }

    public static class GameFeatureModules
    {
        public static IFeatureModule[] CreateDefault()
        {
            return new IFeatureModule[]
            {
                new CoreGameplayFeatureModule(),
                new CameraFeatureModule(),
                new SceneSyncFeatureModule(),
                new DebugFeatureModule(),
                new RenderFeatureModule()
            };
        }
    }
}
