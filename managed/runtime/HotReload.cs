using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace ECS
{
    public static class HotReload
    {
        private sealed class GameLogicLoadContext : AssemblyLoadContext
        {
            private readonly string baseDir_;

            public GameLogicLoadContext(string baseDir)
                : base(isCollectible: true)
            {
                baseDir_ = baseDir;
            }

            protected override Assembly Load(AssemblyName assemblyName)
            {
                Assembly[] loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loadedAssemblies.Length; i++)
                {
                    Assembly loaded = loadedAssemblies[i];
                    string loadedName = loaded.GetName().Name;
                    if (string.Equals(loadedName, assemblyName.Name, StringComparison.OrdinalIgnoreCase))
                        return loaded;
                }

                string candidatePath = Path.Combine(baseDir_, assemblyName.Name + ".dll");
                if (File.Exists(candidatePath))
                    return LoadFromAssemblyPath(candidatePath);

                return null;
            }
        }

        private static FileSystemWatcher watcher_;
        private static volatile bool reloadRequested_;
        private static System.Threading.Timer debounceTimer_;
        private static int version_;
        private static GameLogicLoadContext currentLoadContext_;

        private static readonly string GameLogicDir =
            Path.GetFullPath("game_logic");
        private static readonly string BuildDir =
            Path.GetFullPath("build");

        // Path to the GameLogic .csproj (used for dotnet build)
        private static readonly string GameLogicCsproj =
            Path.GetFullPath(Path.Combine("game_logic", "GameLogic.csproj"));

        private static void UnloadContext(GameLogicLoadContext context)
        {
            if (context == null) return;

            var weakRef = new WeakReference(context);
            context.Unload();

            for (int i = 0; i < 5 && weakRef.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            if (weakRef.IsAlive)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("[HotReload] Warning: previous reload context is still alive");
                Console.ResetColor();
            }
        }

        public static void Start()
        {
            watcher_ = new FileSystemWatcher(GameLogicDir, "*.cs");
            watcher_.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size;
            watcher_.IncludeSubdirectories = true;
            watcher_.Changed += OnFileChanged;
            watcher_.Created += OnFileChanged;
            watcher_.EnableRaisingEvents = true;

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("[HotReload] Watching game_logic/ for changes");
            Console.ResetColor();
        }

        private static void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            if (debounceTimer_ != null)
                debounceTimer_.Dispose();
            debounceTimer_ = new System.Threading.Timer(_ =>
            {
                reloadRequested_ = true;
            }, null, 300, Timeout.Infinite);
        }

        public static void TryReload(World world)
        {
            if (!reloadRequested_) return;
            reloadRequested_ = false;

            version_++;
            string outputDir = Path.Combine(BuildDir, "hotreload_v" + version_);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("[HotReload] Recompiling v" + version_ + "...");
            Console.ResetColor();

            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "build \"" + GameLogicCsproj + "\" -c Release -o \"" + outputDir + "\" --no-restore",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            string stdout, stderr;
            int exitCode;
            try
            {
                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                        throw new InvalidOperationException("Process.Start returned null");
                    stdout = proc.StandardOutput.ReadToEnd();
                    stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();
                    exitCode = proc.ExitCode;
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] Failed to run dotnet build: " + ex.Message);
                Console.ResetColor();
                return;
            }

            if (exitCode != 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] Compile FAILED:");
                if (!string.IsNullOrEmpty(stderr))
                    Console.WriteLine(stderr.TrimEnd());
                if (!string.IsNullOrEmpty(stdout))
                    Console.WriteLine(stdout.TrimEnd());
                Console.ResetColor();
                return;
            }

            string dllPath = Path.Combine(outputDir, "GameLogic.dll");
            if (!File.Exists(dllPath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] GameLogic.dll not found at " + dllPath);
                Console.ResetColor();
                return;
            }

            // Load new assembly via collectible context
            GameLogicLoadContext newLoadContext = null;
            Assembly asm;
            try
            {
                newLoadContext = new GameLogicLoadContext(outputDir);
                asm = newLoadContext.LoadFromAssemblyPath(dllPath);
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] Load FAILED: " + ex.Message);
                Console.ResetColor();
                UnloadContext(newLoadContext);
                return;
            }

            // Find Systems class and extract public static void(World) methods
            Type systemsType = asm.GetType("ECS.Systems");
            if (systemsType == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] ECS.Systems type not found in assembly");
                Console.ResetColor();
                UnloadContext(newLoadContext);
                return;
            }

            var newMethods = new Dictionary<string, Action<World>>();
            foreach (var method in systemsType.GetMethods(
                BindingFlags.Public | BindingFlags.Static))
            {
                var parms = method.GetParameters();
                if (parms.Length == 1 && parms[0].ParameterType == typeof(World) &&
                    method.ReturnType == typeof(void))
                {
                    var del = (Action<World>)Delegate.CreateDelegate(
                        typeof(Action<World>), method);
                    newMethods[method.Name] = del;
                }
            }

            // Check if the new assembly has a Game.Setup method
            Type gameType = asm.GetType("Game");
            MethodInfo setupMethod = null;
            if (gameType != null)
            {
                setupMethod = gameType.GetMethod("Setup",
                    BindingFlags.Public | BindingFlags.Static,
                    null, new Type[] { typeof(World) }, null);
            }

            try
            {
                if (setupMethod != null)
                {
                    // Full scene re-init: reset world and re-run Game.Setup
                    world.Reset();
                    setupMethod.Invoke(null, new object[] { world });

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("[HotReload] OK v" + version_ +
                                      " - Scene re-initialized");
                }
                else
                {
                    // Systems-only swap (no Game class found)
                    int swapped = world.ReloadSystems(newMethods);

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("[HotReload] OK v" + version_ + " - " +
                                      swapped + " systems reloaded");
                }

                GameLogicLoadContext previousLoadContext = currentLoadContext_;
                currentLoadContext_ = newLoadContext;
                UnloadContext(previousLoadContext);
            }
            catch (Exception ex)
            {
                Exception root = ex;
                var invocationEx = ex as TargetInvocationException;
                if (invocationEx != null && invocationEx.InnerException != null)
                    root = invocationEx.InnerException;

                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[HotReload] Apply FAILED: " + root.Message);
                Console.ResetColor();
                UnloadContext(newLoadContext);
                return;
            }
            Console.ResetColor();
        }

        public static void Stop()
        {
            if (watcher_ != null)
            {
                watcher_.EnableRaisingEvents = false;
                watcher_.Dispose();
                watcher_ = null;
            }
            if (debounceTimer_ != null)
            {
                debounceTimer_.Dispose();
                debounceTimer_ = null;
            }
            if (currentLoadContext_ != null)
            {
                var oldContext = currentLoadContext_;
                currentLoadContext_ = null;
                UnloadContext(oldContext);
            }
        }
    }
}
