# Scene Editor Design

## Goal

Add a visual scene editor to the engine using Dear ImGui (C++ side, rendered in the Vulkan window). The editor lets you place, select, transform, inspect, create, and delete entities — then save/load scenes as JSON files. Hot reload continues to work in editor mode.

## Architecture

```
C# (managed/)                          C++ (native/)
  EditorBridge.cs ──DllImport──>         editor/editor.cpp (ImGui panels, gizmos)
  SceneSerializer.cs                     editor/picking.cpp (mouse raycast)
  Game.Setup() calls                     editor/imgui_integration.cpp (ImGui + Vulkan)
    SceneLoader.Load(world, file)        imgui/ (Dear ImGui source, vendor)
```

The editor follows the same pattern as the renderer: C++ owns the UI rendering (ImGui), C# owns the data (ECS world) and logic (serialization, editor state). Communication is via P/Invoke bridge functions.

### What Lives Where

**C++ (native/editor/)**

- ImGui initialization, rendering, and Vulkan integration
- Editor panels: hierarchy, inspector, toolbar (ImGui draw calls)
- Transform gizmos (ImGuizmo library)
- Mouse picking via raycasting against entity AABBs
- Viewport rendering (scene camera vs editor camera)

**C# (managed/editor/ or game_logic/)**

- Editor state machine (Edit mode / Play mode)
- Scene serialization and deserialization (JSON)
- Command stack for undo/redo
- Bridge declarations for editor C++ functions

### Render Pipeline Change

Currently: 3D Scene -> Debug Wireframe -> UI Overlay

With editor: 3D Scene -> Debug Wireframe -> **Editor Gizmos** -> UI Overlay -> **ImGui**

ImGui gets its own render pass or draws at the end of the existing pass, after all other pipelines. Editor gizmos (selection outline, transform handles) draw between debug wireframes and UI.

## Editor Modes

### Edit Mode

- Editor camera (free orbit, not attached to any entity)
- Click to select entities, gizmos to transform
- Inspector panel shows selected entity's components
- Hierarchy panel shows all entities in a tree
- Toolbar: create entities (primitives, lights, empty)
- No systems run (physics paused, input systems skipped)

### Play Mode

- Switches to game camera
- All systems run normally
- Editor UI still visible (overlay) but read-only
- "Stop" returns to Edit Mode, restoring pre-play state

### Transition: Edit -> Play

1. Serialize current scene to a temporary snapshot (in memory)
2. Start running all registered systems
3. Switch camera to game camera

### Transition: Play -> Edit

1. Call `world.Reset()`
2. Deserialize the temporary snapshot back
3. Restore editor camera
4. Resume editor mode

## Scene File Format

JSON files with `.scene` extension. Example:

```json
{
  "name": "Level 1",
  "entities": [
    {
      "id": 0,
      "name": "Player",
      "components": {
        "Transform": {
          "position": [0, 2, 0],
          "rotation": [0, 45, 0],
          "scale": [1, 1, 1]
        },
        "MeshComponent": {
          "source": "file",
          "mesh": "models/Box.glb"
        },
        "Movable": {},
        "Camera": {
          "offset": [0, 0, 3],
          "fov": 45,
          "mode": "ThirdPerson"
        },
        "Rigidbody": {
          "motionType": "Dynamic",
          "mass": 1.0
        },
        "Collider": {
          "shape": "Box",
          "size": [1, 1, 1]
        }
      }
    },
    {
      "id": 1,
      "name": "Sun",
      "components": {
        "Transform": {
          "position": [0, 5, 0]
        },
        "Light": {
          "type": "Directional",
          "direction": [0.2, -1.0, 0.3],
          "intensity": 1.0,
          "color": [1, 1, 1]
        }
      }
    },
    {
      "id": 2,
      "name": "Ground",
      "parent": "Player",
      "components": {
        "Transform": {
          "position": [0, 0, 0]
        },
        "MeshComponent": {
          "source": "primitive",
          "primitive": "Plane",
          "width": 10,
          "height": 10,
          "color": [0.3, 0.8, 0.3]
        },
        "Rigidbody": {
          "motionType": "Static"
        },
        "Collider": {
          "shape": "Plane"
        }
      }
    }
  ],
  "systems": [
    "InputMovementSystem",
    "TimerSystem",
    "PhysicsSystem",
    "FreeCameraSystem",
    "CameraFollowSystem",
    "LightSyncSystem",
    "HierarchyTransformSystem",
    "DebugOverlaySystem",
    "DebugColliderRenderSystem",
    "RenderSyncSystem"
  ]
}
```

### Key Format Decisions

- **Entity references**: `"parent": "Player"` uses entity names for hierarchy. Names must be unique within a scene.
- **Mesh source**: `"source": "file"` vs `"source": "primitive"` distinguishes glTF files from procedural shapes.
- **Systems list**: Stored in order so scenes are self-contained. `Game.Setup()` registers systems from the file.
- **No code in scene files**: Scenes are pure data. Behavior comes from systems registered by name.

### JSON Parsing in Mono

Mono doesn't have `System.Text.Json`. Options:

- **SimpleJSON** (~300 lines, single file, no dependencies) — recommended
- **LitJSON** (lightweight, Mono-compatible)
- Hand-rolled recursive descent parser (overkill)

Add the JSON library as a single .cs file in `managed/core/`.

## Bridge Functions (C# <-> C++)

### Data Flow: C# pushes, C++ renders

C# serializes the entity list and selected entity's components into flat buffers, passes them to C++ via bridge calls each frame. C++ renders what it's given. This preserves the one-directional data flow.

```csharp
// Editor lifecycle
[DllImport("renderer")] static extern void editor_init();
[DllImport("renderer")] static extern void editor_shutdown();
[DllImport("renderer")] static extern void editor_begin_frame();
[DllImport("renderer")] static extern void editor_end_frame();

// Data push (C# -> C++)
[DllImport("renderer")] static extern void editor_set_entity_list(int[] ids, string[] names, int count);
[DllImport("renderer")] static extern void editor_set_selected(int entityId);
[DllImport("renderer")] static extern void editor_set_inspector_json(string json);
[DllImport("renderer")] static extern void editor_set_mode(int mode); // 0=edit, 1=play

// Results pull (C++ -> C# via return values)
[DllImport("renderer")] static extern int editor_get_clicked_entity();     // raycast pick
[DllImport("renderer")] static extern int editor_get_toolbar_action();     // create/delete
[DllImport("renderer")] static extern bool editor_get_gizmo_transform(float[] outMatrix);

// Editor camera
[DllImport("renderer")] static extern void editor_set_camera(/* same params as SetCamera */);
```

## Undo/Redo

Command pattern. Each editor action is a reversible command:

```csharp
interface IEditorCommand
{
    void Execute(World world);
    void Undo(World world);
    string Description { get; }  // "Move Player", "Delete Sun"
}

static class CommandHistory
{
    static Stack<IEditorCommand> undoStack;
    static Stack<IEditorCommand> redoStack;

    static void Execute(IEditorCommand cmd, World world) { ... }
    static void Undo(World world) { ... }
    static void Redo(World world) { ... }
}
```

V1 commands: MoveEntity, RotateEntity, ScaleEntity, CreateEntity, DeleteEntity, ModifyComponent.

Keyboard shortcuts: Ctrl+Z undo, Ctrl+Shift+Z redo.

## Mouse Picking

C++ side performs a raycast from the editor camera through the mouse cursor position against each entity's AABB.

```cpp
// In editor/picking.cpp
int pickEntity(float mouseX, float mouseY, float screenW, float screenH) {
    // 1. Unproject mouse to world ray using inverse view-proj
    // 2. Test ray against each entity's AABB
    // 3. Return closest hit entity ID, or -1
}
```

AABBs are computable from existing mesh vertex data. No GPU readback needed.

## New Files

### C++ (native/editor/)

```
native/editor/
  editor.cpp              ImGui panel rendering (hierarchy, inspector, toolbar)
  editor_gizmos.cpp       Transform gizmos via ImGuizmo
  picking.cpp             Mouse raycast picking
  imgui_integration.cpp   ImGui + Vulkan/GLFW setup and per-frame calls
```

### C# (managed/editor/)

```
managed/editor/
  EditorBridge.cs         [DllImport] declarations for editor functions
  EditorState.cs          Edit/Play mode state machine
  CommandHistory.cs       Undo/redo command stack
  IEditorCommand.cs       Command interface + built-in commands
```

### C# (managed/core/)

```
managed/core/
  SceneSerializer.cs      Save world to JSON
  SceneLoader.cs          Load JSON into world
  SimpleJSON.cs           Lightweight JSON parser
```

### Vendor dependencies

```
native/vendor/
  imgui/                  Dear ImGui source (imgui.cpp, imgui_draw.cpp, etc.)
  imgui/backends/         imgui_impl_vulkan.cpp, imgui_impl_glfw.cpp
  ImGuizmo/               Transform gizmo library (single header)
```

### Build changes

- Add `native/editor/*.cpp` to CMakeLists.txt
- Add managed/editor/_.cs and managed/core/Scene_.cs to `MANAGED_CS` + `ENGINE_CS`
- New target: `make editor` (builds with `-define:EDITOR`)
- `#ifdef EDITOR` guards in C++ so non-editor builds are unaffected

## Game.Setup() Evolution

Before (hardcoded):

```csharp
public static void Setup(World world)
{
    int mesh = NativeBridge.LoadMesh("models/Box.glb");
    int player = world.SpawnMeshEntity(mesh, new Transform { ... });
    // ... hardcoded entities and systems
}
```

After (scene-driven):

```csharp
public static void Setup(World world)
{
    SceneLoader.Load(world, "levels/level1.scene");
}
```

Hot reload still works: `world.Reset()` -> `Game.Setup()` -> `SceneLoader.Load()` -> scene restored.

## Implementation Phases

### Phase 1: ImGui Integration

- Add Dear ImGui as a vendor dependency
- Integrate with Vulkan render pass (imgui_impl_vulkan + imgui_impl_glfw)
- Render a test ImGui window on top of the scene
- Guard behind `#ifdef EDITOR` / `-define:EDITOR`
- Verify non-editor builds (`make run`) still work

### Phase 2: Scene Serialization

- Add SimpleJSON to managed/core/
- Implement SceneSerializer (world -> JSON)
- Implement SceneLoader (JSON -> world)
- Update Game.Setup() to load from .scene file
- Test round-trip: save, load, verify identical world state

### Phase 3: Editor Panels

- Hierarchy panel (entity list with names)
- Inspector panel (selected entity's components, read-only first)
- Editor camera (free orbit, independent of game camera)
- Bridge functions to push entity data from C# to C++

### Phase 4: Entity Selection + Transform Gizmos

- Mouse picking (raycast in C++)
- Selection highlighting (outline or tint)
- ImGuizmo for translate/rotate/scale gizmos
- Bridge to return pick results and gizmo transforms to C#

### Phase 5: Entity Creation + Deletion + Editable Inspector

- Toolbar: create box, sphere, plane, cylinder, capsule, light, empty
- Delete selected entity
- Inspector becomes editable (modify component fields)
- Undo/redo command stack (Ctrl+Z / Ctrl+Shift+Z)

### Phase 6: Edit/Play Mode

- Toggle between edit and play modes
- Snapshot scene before play, restore on stop
- Editor UI visible but read-only during play

## Out of Scope (v1)

- Multi-selection (single entity only)
- Prefabs / templates
- Asset browser (mesh paths typed manually)
- Scene hierarchy drag-drop (parent set via inspector)
- Multi-scene editing
- Terrain editing
- Particle system editor
