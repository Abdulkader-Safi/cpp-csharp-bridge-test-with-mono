MCS = mcs

BUILD_DIR = build
NATIVE_BUILD = build/native

# Hello demo
NATIVE_SRC = native/hello.cpp
MANAGED_SRC = managed/Program.cs
DYLIB = $(BUILD_DIR)/libhello.dylib
EXE = $(BUILD_DIR)/Program.exe

# Viewer config
VIEWER_DYLIB = $(BUILD_DIR)/librenderer.dylib
VIEWER_EXE = $(BUILD_DIR)/Viewer.exe
NATIVE_TEST_EXE = $(BUILD_DIR)/renderer_smoke_tests
MANAGED_CS = managed/runtime/Viewer.cs managed/core/World.cs managed/core/Components.cs \
             managed/core/Scripting.cs \
             managed/rendering/NativeBridge.cs managed/core/FreeCameraState.cs \
             managed/physics/PhysicsBridge.cs managed/physics/PhysicsWorld.cs
GAMELOGIC_CS_FILES = game_logic/Game.cs game_logic/GameConstants.cs \
    game_logic/features/GameFeatureModules.cs \
    game_logic/systems/MovementCapabilities.cs \
    game_logic/systems/InputMovementSystem.cs \
    game_logic/systems/TimerSystem.cs \
    game_logic/systems/PhysicsSystem.cs \
    game_logic/systems/CameraSystems.cs \
    game_logic/systems/LightSyncSystem.cs \
    game_logic/systems/HierarchyTransformSystem.cs \
    game_logic/systems/DebugSystems.cs \
    game_logic/systems/RenderSyncSystem.cs
VIEWER_CS = $(MANAGED_CS) $(GAMELOGIC_CS_FILES)
SHADER_DIR = $(BUILD_DIR)/shaders
VERT_SPV = $(SHADER_DIR)/vert.spv
FRAG_SPV = $(SHADER_DIR)/frag.spv
UI_VERT_SPV = $(SHADER_DIR)/ui_vert.spv
UI_FRAG_SPV = $(SHADER_DIR)/ui_frag.spv
SHADOW_VERT_SPV = $(SHADER_DIR)/shadow_vert.spv
SHADOW_PT_VERT_SPV = $(SHADER_DIR)/shadow_point_vert.spv
SHADOW_PT_FRAG_SPV = $(SHADER_DIR)/shadow_point_frag.spv
VK_ICD = /opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json

# Physics (joltc)
PHYSICS_BUILD = build/physics
PHYSICS_DYLIB = $(BUILD_DIR)/libjoltc.dylib

# --- Hello demo (existing) ---

all: $(DYLIB) $(EXE)

$(DYLIB): $(NATIVE_SRC) | $(BUILD_DIR)
	g++ -shared -o $@ $<

$(EXE): $(MANAGED_SRC) | $(BUILD_DIR)
	$(MCS) -out:$@ $<

$(BUILD_DIR):
	mkdir -p $(BUILD_DIR)

# --- Viewer ---

shaders: $(VERT_SPV) $(FRAG_SPV) $(UI_VERT_SPV) $(UI_FRAG_SPV) $(SHADOW_VERT_SPV) $(SHADOW_PT_VERT_SPV) $(SHADOW_PT_FRAG_SPV)

$(SHADER_DIR):
	mkdir -p $(SHADER_DIR)

$(VERT_SPV): native/shaders/shader.vert | $(SHADER_DIR)
	glslc $< -o $@

$(FRAG_SPV): native/shaders/shader.frag | $(SHADER_DIR)
	glslc $< -o $@

$(UI_VERT_SPV): native/shaders/ui.vert | $(SHADER_DIR)
	glslc $< -o $@

$(UI_FRAG_SPV): native/shaders/ui.frag | $(SHADER_DIR)
	glslc $< -o $@

$(SHADOW_VERT_SPV): native/shaders/shadow.vert | $(SHADER_DIR)
	glslc $< -o $@

$(SHADOW_PT_VERT_SPV): native/shaders/shadow_point.vert | $(SHADER_DIR)
	glslc $< -o $@

$(SHADOW_PT_FRAG_SPV): native/shaders/shadow_point.frag | $(SHADER_DIR)
	glslc $< -o $@

$(VIEWER_DYLIB): native/renderer/renderer.cpp native/renderer/vulkan_init.cpp native/renderer/vulkan_util.cpp native/scene/mesh.cpp native/scene/entity.cpp native/scene/material.cpp native/ui/ui.cpp native/bridge.cpp native/renderer.h native/CMakeLists.txt
	cmake -S native -B $(NATIVE_BUILD) -DCMAKE_EXPORT_COMPILE_COMMANDS=ON
	cmake --build $(NATIVE_BUILD)
	@ln -sf $(NATIVE_BUILD)/compile_commands.json compile_commands.json

$(NATIVE_TEST_EXE): native/tests/renderer_smoke_tests.cpp native/CMakeLists.txt native/renderer.h native/scene/entity.cpp native/scene/mesh.cpp
	cmake -S native -B $(NATIVE_BUILD) -DCMAKE_EXPORT_COMPILE_COMMANDS=ON
	cmake --build $(NATIVE_BUILD) --target renderer_smoke_tests
	@ln -sf $(NATIVE_BUILD)/compile_commands.json compile_commands.json

$(PHYSICS_DYLIB): native/joltc/CMakeLists.txt
	cmake -S native/joltc -B $(PHYSICS_BUILD) \
		-DJPH_BUILD_SHARED=ON \
		-DJPH_BUILD_TESTS=OFF \
		-DJPH_SAMPLES=OFF \
		-DCMAKE_OSX_ARCHITECTURES=arm64 \
		-DCMAKE_BUILD_TYPE=Release
	cmake --build $(PHYSICS_BUILD) --config Release --target joltc
	cp $(PHYSICS_BUILD)/lib/libjoltc.dylib $(BUILD_DIR)/libjoltc.dylib

$(VIEWER_EXE): $(VIEWER_CS) | $(BUILD_DIR)
	$(MCS) -out:$@ $(VIEWER_CS)

viewer: shaders $(VIEWER_DYLIB) $(PHYSICS_DYLIB) $(VIEWER_EXE)

run: viewer
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib VK_ICD_FILENAMES=$(VK_ICD) \
		mono $(VIEWER_EXE)

# --- App bundle ---

app: viewer
	@./build-app.sh

# --- Dev mode (hot reload) ---

ENGINE_CS = managed/core/World.cs managed/core/Components.cs \
            managed/core/Scripting.cs \
            managed/rendering/NativeBridge.cs managed/core/FreeCameraState.cs \
            managed/physics/PhysicsBridge.cs managed/physics/PhysicsWorld.cs
ENGINE_DLL = $(BUILD_DIR)/Engine.dll

GAMELOGIC_CS = $(GAMELOGIC_CS_FILES)
GAMELOGIC_DLL = $(BUILD_DIR)/GameLogic.dll

VIEWERDEV_CS = managed/runtime/Viewer.cs managed/runtime/HotReload.cs
VIEWERDEV_EXE = $(BUILD_DIR)/ViewerDev.exe
TEST_CS = tests/EngineSmokeTests.cs $(ENGINE_CS)
TEST_EXE = $(BUILD_DIR)/EngineSmokeTests.exe

$(ENGINE_DLL): $(ENGINE_CS) | $(BUILD_DIR)
	$(MCS) -target:library -out:$@ $(ENGINE_CS)

$(GAMELOGIC_DLL): $(GAMELOGIC_CS) $(ENGINE_DLL) | $(BUILD_DIR)
	$(MCS) -target:library -r:$(ENGINE_DLL) -out:$@ $(GAMELOGIC_CS)

$(VIEWERDEV_EXE): $(VIEWERDEV_CS) $(ENGINE_DLL) $(GAMELOGIC_DLL) | $(BUILD_DIR)
	$(MCS) -define:HOT_RELOAD -r:$(ENGINE_DLL) -r:$(GAMELOGIC_DLL) -out:$@ $(VIEWERDEV_CS)

$(TEST_EXE): $(TEST_CS) | $(BUILD_DIR)
	$(MCS) -out:$@ $(TEST_CS)

dev: shaders $(VIEWER_DYLIB) $(PHYSICS_DYLIB) $(ENGINE_DLL) $(GAMELOGIC_DLL) $(VIEWERDEV_EXE)
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib VK_ICD_FILENAMES=$(VK_ICD) \
		MONO_PATH=$(BUILD_DIR) mono $(VIEWERDEV_EXE)

test: $(TEST_EXE)
	mono $(TEST_EXE)

test-native: $(NATIVE_TEST_EXE)
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib $(NATIVE_TEST_EXE)

# --- CLI install ---

SAFI_HOME = $(HOME)/.safi-engine

install: shaders $(VIEWER_DYLIB) $(PHYSICS_DYLIB) $(ENGINE_DLL)
	@echo "Installing SaFi Engine to $(SAFI_HOME)..."
	rm -rf $(SAFI_HOME)
	mkdir -p $(SAFI_HOME)/bin $(SAFI_HOME)/lib $(SAFI_HOME)/shaders \
		$(SAFI_HOME)/assets/fonts $(SAFI_HOME)/templates
	cp cli/safi $(SAFI_HOME)/bin/safi && chmod +x $(SAFI_HOME)/bin/safi
	cp $(ENGINE_DLL) $(VIEWER_DYLIB) $(PHYSICS_DYLIB) $(SAFI_HOME)/lib/
	cp $(SHADER_DIR)/*.spv $(SAFI_HOME)/shaders/
	@if [ -f assets/fonts/RobotoMono-Regular.ttf ]; then \
		cp assets/fonts/RobotoMono-Regular.ttf $(SAFI_HOME)/assets/fonts/; \
	fi
	cp managed/runtime/Viewer.cs managed/runtime/HotReload.cs $(SAFI_HOME)/templates/
	cp -r templates/game_logic $(SAFI_HOME)/templates/
	echo "0.1.0" > $(SAFI_HOME)/version
	@if mkdir -p /usr/local/bin >/dev/null 2>&1 && \
		ln -sf $(SAFI_HOME)/bin/safi /usr/local/bin/safi >/dev/null 2>&1; then \
		echo "Linked safi to /usr/local/bin/safi"; \
	elif mkdir -p $(HOME)/.local/bin >/dev/null 2>&1 && \
		ln -sf $(SAFI_HOME)/bin/safi $(HOME)/.local/bin/safi >/dev/null 2>&1; then \
		echo "Linked safi to $(HOME)/.local/bin/safi"; \
		echo "Note: Add $(HOME)/.local/bin to PATH if needed."; \
	else \
		echo "Warning: Could not create safi command symlink."; \
		echo "Run manually: mkdir -p $$HOME/.local/bin && ln -sf $(SAFI_HOME)/bin/safi $$HOME/.local/bin/safi"; \
	fi
	@echo "SaFi Engine installed! Run 'safi help' to get started."

# --- Shared ---

clean:
	rm -rf $(BUILD_DIR) compile_commands.json

help:
	@echo "Usage: make [target]"
	@echo ""
	@echo "Targets:"
	@echo "  all          Build native .dylib and C# .exe (default)"
	@echo "  run          Build and run the viewer with a sample model"
	@echo "  viewer       Build Vulkan glTF viewer (shaders + native lib + C# exe)"
	@echo "  dev          Build and run with hot reload (edit C# game logic live)"
	@echo "  app          Build macOS .app bundle (requires Mono installed)"
	@echo "  test         Run managed engine smoke tests"
	@echo "  test-native  Run native C++ renderer smoke tests"
	@echo "  shaders      Compile GLSL shaders to SPIR-V"
	@echo "  clean        Remove build artifacts"
	@echo "  install      Build engine and install safi CLI to ~/.safi-engine/"
	@echo "  help         Show this help message"

.PHONY: all run clean help shaders viewer app dev install test test-native
