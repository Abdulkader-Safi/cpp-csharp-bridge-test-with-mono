# Hot Reload

`make dev` enables live code reloading for all files in `game_logic/`. Edit any `.cs` file, save, and the changes take effect immediately — no restart required.

## How It Works

The engine uses `dotnet build` with collectible `AssemblyLoadContext` for true assembly unloading:

| Assembly          | Contents                                                                  | Reloadable? |
| ----------------- | ------------------------------------------------------------------------- | ----------- |
| `SaFiEngine.dll`  | World, Scripting contracts, Components, NativeBridge, FreeCameraState     | No          |
| `Arch.dll`        | Arch ECS library (NuGet dependency)                                       | No          |
| `GameLogic.dll`   | Game.cs, GameConstants.cs, feature modules, systems/\*.cs                 | Yes         |

A `FileSystemWatcher` monitors `game_logic/` for `.cs` changes. On save:

1. `dotnet build game_logic/GameLogic.csproj` recompiles `GameLogic.dll`
2. The new assembly is loaded into a fresh collectible `AssemblyLoadContext`
3. The world is **fully reset** — all entities despawned, systems cleared, and light slots cleared
4. `Game.Setup(world)` is re-invoked from the new assembly, rebuilding the entire scene
5. The previous `AssemblyLoadContext` is unloaded, freeing the old assembly

This means **any** game logic change takes effect immediately:

- New or removed entities in `Game.cs`
- Changed light types or positions
- Updated constants in `GameConstants.cs`
- Updated feature module wiring in `features/*.cs`
- Modified system logic in `systems/*.cs`
- Re-ordered system registration

## Usage

```bash
make dev
```

Then edit any file in `game_logic/` and save. The console will show:

```
[HotReload] Recompiling v1...
[HotReload] OK v1 - Scene re-initialized
```

## Limitations

- Only `game_logic/` files are hot-reloadable. Engine changes in `managed/` require a restart.
- Static fields in `systems/*.cs` and `GameConstants.cs` values reset on each reload.
- `make run` and `make app` are unaffected — they run without hot reload code.
