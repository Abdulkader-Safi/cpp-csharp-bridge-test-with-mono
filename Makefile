BUILD_DIR = build
NATIVE_BUILD = build/native

# --- Platform detection ---
UNAME_S := $(shell uname -s 2>/dev/null || echo Windows)

ifeq ($(OS),Windows_NT)
  PLATFORM = windows
  VIEWER_LIB = $(BUILD_DIR)/renderer.dll
  PHYSICS_LIB = $(BUILD_DIR)/joltc.dll
  EXE_EXT = .exe
  CMAKE_EXTRA = -DCMAKE_TOOLCHAIN_FILE=C:/vcpkg/scripts/buildsystems/vcpkg.cmake
  JOLTC_CMAKE_EXTRA =
  JOLTC_LIB_SRC = $(PHYSICS_BUILD)/bin/Release/joltc.dll
else
  PLATFORM = macos
  VIEWER_LIB = $(BUILD_DIR)/librenderer.dylib
  PHYSICS_LIB = $(BUILD_DIR)/libjoltc.dylib
  EXE_EXT =
  CMAKE_EXTRA =
  JOLTC_CMAKE_EXTRA = -DCMAKE_OSX_ARCHITECTURES=arm64
  JOLTC_LIB_SRC = $(PHYSICS_BUILD)/lib/libjoltc.dylib
  VK_ICD = /opt/homebrew/etc/vulkan/icd.d/MoltenVK_icd.json
endif

# Shader config
SHADER_DIR = $(BUILD_DIR)/shaders
VERT_SPV = $(SHADER_DIR)/vert.spv
FRAG_SPV = $(SHADER_DIR)/frag.spv
UI_VERT_SPV = $(SHADER_DIR)/ui_vert.spv
UI_FRAG_SPV = $(SHADER_DIR)/ui_frag.spv
SHADOW_VERT_SPV = $(SHADER_DIR)/shadow_vert.spv
SHADOW_PT_VERT_SPV = $(SHADER_DIR)/shadow_point_vert.spv
SHADOW_PT_FRAG_SPV = $(SHADER_DIR)/shadow_point_frag.spv

# Physics (joltc)
PHYSICS_BUILD = build/physics

# dotnet output directory
DOTNET_OUT = $(BUILD_DIR)/dotnet

# --- Viewer ---

shaders: $(VERT_SPV) $(FRAG_SPV) $(UI_VERT_SPV) $(UI_FRAG_SPV) $(SHADOW_VERT_SPV) $(SHADOW_PT_VERT_SPV) $(SHADOW_PT_FRAG_SPV)

$(BUILD_DIR):
	mkdir -p $(BUILD_DIR)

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

$(VIEWER_LIB): native/renderer/renderer.cpp native/renderer/vulkan_init.cpp native/renderer/vulkan_util.cpp native/scene/mesh.cpp native/scene/entity.cpp native/scene/material.cpp native/scene/animation.cpp native/ui/ui.cpp native/bridge.cpp native/renderer.h native/CMakeLists.txt
	cmake -S native -B $(NATIVE_BUILD) -DCMAKE_EXPORT_COMPILE_COMMANDS=ON $(CMAKE_EXTRA)
	cmake --build $(NATIVE_BUILD) --config Release
ifeq ($(PLATFORM),macos)
	@ln -sf $(NATIVE_BUILD)/compile_commands.json compile_commands.json
endif

$(PHYSICS_LIB): native/joltc/CMakeLists.txt
	cmake -S native/joltc -B $(PHYSICS_BUILD) \
		-DJPH_BUILD_SHARED=ON \
		-DJPH_BUILD_TESTS=OFF \
		-DJPH_SAMPLES=OFF \
		$(JOLTC_CMAKE_EXTRA) \
		-DCMAKE_BUILD_TYPE=Release
	cmake --build $(PHYSICS_BUILD) --config Release --target joltc
	cp $(JOLTC_LIB_SRC) $(PHYSICS_LIB)

viewer: shaders $(VIEWER_LIB) $(PHYSICS_LIB)
	dotnet build Viewer.csproj -c Release

ifeq ($(PLATFORM),windows)
run: viewer
	set "PATH=$(BUILD_DIR);%PATH%" && dotnet run --project Viewer.csproj -c Release --no-build
else
run: viewer
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib VK_ICD_FILENAMES=$(VK_ICD) \
		dotnet run --project Viewer.csproj -c Release --no-build
endif

# --- App bundle (macOS only) ---

app: viewer
	@./build-app.sh

# --- Dev mode (hot reload) ---

ifeq ($(PLATFORM),windows)
dev: shaders $(VIEWER_LIB) $(PHYSICS_LIB)
	dotnet build Viewer.csproj -c Release
	set "PATH=$(BUILD_DIR);%PATH%" && dotnet run --project Viewer.csproj -c Release --no-build -- --hot-reload
else
dev: shaders $(VIEWER_LIB) $(PHYSICS_LIB)
	dotnet build Viewer.csproj -c Release
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib VK_ICD_FILENAMES=$(VK_ICD) \
		dotnet run --project Viewer.csproj -c Release --no-build -- --hot-reload
endif

# --- Tests ---

test:
	dotnet run --project tests/Tests.csproj -c Release

ifeq ($(PLATFORM),windows)
test-native: $(BUILD_DIR)/renderer_smoke_tests$(EXE_EXT)
	set "PATH=$(BUILD_DIR);%PATH%" && $(BUILD_DIR)/renderer_smoke_tests$(EXE_EXT)
else
test-native: $(BUILD_DIR)/renderer_smoke_tests
	DYLD_LIBRARY_PATH=$(BUILD_DIR):/opt/homebrew/lib $(BUILD_DIR)/renderer_smoke_tests
endif

$(BUILD_DIR)/renderer_smoke_tests$(EXE_EXT): native/tests/renderer_smoke_tests.cpp native/CMakeLists.txt native/renderer.h native/scene/entity.cpp native/scene/mesh.cpp
	cmake -S native -B $(NATIVE_BUILD) -DCMAKE_EXPORT_COMPILE_COMMANDS=ON $(CMAKE_EXTRA)
	cmake --build $(NATIVE_BUILD) --target renderer_smoke_tests --config Release
ifeq ($(PLATFORM),macos)
	@ln -sf $(NATIVE_BUILD)/compile_commands.json compile_commands.json
endif

# --- CLI install ---

SAFI_HOME = $(HOME)/.safi-engine

install: shaders $(VIEWER_LIB) $(PHYSICS_LIB)
	@echo "Building Engine.dll..."
	dotnet build managed/SaFiEngine.csproj -c Release -o $(BUILD_DIR)/install_tmp
	@echo "Installing SaFi Engine to $(SAFI_HOME)..."
	rm -rf $(SAFI_HOME)
	mkdir -p $(SAFI_HOME)/bin $(SAFI_HOME)/lib $(SAFI_HOME)/shaders \
		$(SAFI_HOME)/assets/fonts $(SAFI_HOME)/templates
	cp cli/safi $(SAFI_HOME)/bin/safi && chmod +x $(SAFI_HOME)/bin/safi
	cp $(BUILD_DIR)/install_tmp/SaFiEngine.dll $(SAFI_HOME)/lib/Engine.dll
	cp $(BUILD_DIR)/install_tmp/Arch.dll $(SAFI_HOME)/lib/Arch.dll
	cp $(VIEWER_LIB) $(PHYSICS_LIB) $(SAFI_HOME)/lib/
	cp $(SHADER_DIR)/*.spv $(SAFI_HOME)/shaders/
	@if [ -f assets/fonts/RobotoMono-Regular.ttf ]; then \
		cp assets/fonts/RobotoMono-Regular.ttf $(SAFI_HOME)/assets/fonts/; \
	fi
	cp managed/runtime/Viewer.cs managed/runtime/HotReload.cs $(SAFI_HOME)/templates/
	cp -r templates/game_logic $(SAFI_HOME)/templates/
	echo "0.1.0" > $(SAFI_HOME)/version
	rm -rf $(BUILD_DIR)/install_tmp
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
	dotnet clean Viewer.csproj -c Release 2>/dev/null || true
	dotnet clean tests/Tests.csproj -c Release 2>/dev/null || true

help:
	@echo "Usage: make [target]"
	@echo ""
	@echo "Targets:"
	@echo "  run          Build and run the viewer with a sample model"
	@echo "  viewer       Build Vulkan glTF viewer (shaders + native lib + C# exe)"
	@echo "  dev          Build and run with hot reload (edit C# game logic live)"
	@echo "  app          Build macOS .app bundle (macOS only)"
	@echo "  test         Run managed engine smoke tests"
	@echo "  test-native  Run native C++ renderer smoke tests"
	@echo "  shaders      Compile GLSL shaders to SPIR-V"
	@echo "  clean        Remove build artifacts"
	@echo "  install      Build engine and install safi CLI to ~/.safi-engine/"
	@echo "  help         Show this help message"

.PHONY: run clean help shaders viewer app dev install test test-native
