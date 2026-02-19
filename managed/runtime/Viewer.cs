using System;
using System.Linq;
using ECS;

class Viewer
{
    static void Main(string[] args)
    {
        if (!NativeBridge.renderer_init(800, 600, "Vulkan glTF Viewer"))
        {
            Console.WriteLine("Failed to initialize renderer");
            return;
        }

        var world = new World();
        Game.Setup(world);

        bool hotReload = args.Contains("--hot-reload");
        if (hotReload)
            HotReload.Start();

        while (!NativeBridge.renderer_should_close())
        {
            NativeBridge.renderer_poll_events();
            world.UpdateTime();
            if (hotReload)
                HotReload.TryReload(world);
            world.RunSystems();
            NativeBridge.renderer_render_frame();
        }

        if (hotReload)
            HotReload.Stop();
        PhysicsWorld.Instance.Shutdown();
        NativeBridge.renderer_cleanup();
    }
}
