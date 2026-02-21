cmake_minimum_required(VERSION 3.20)
project(renderer LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_EXPORT_COMPILE_COMMANDS ON)

find_package(Vulkan REQUIRED)
find_package(glfw3 CONFIG REQUIRED)
find_package(glm CONFIG REQUIRED)

add_library(renderer SHARED
    renderer/renderer.cpp
    renderer/vulkan_init.cpp
    renderer/vulkan_util.cpp
    scene/mesh.cpp
    scene/entity.cpp
    scene/material.cpp
    scene/animation.cpp
    ui/ui.cpp
    bridge.cpp
)

target_compile_definitions(renderer PRIVATE RENDERER_EXPORTS=1)

if(WIN32)
    target_compile_definitions(renderer PRIVATE _USE_MATH_DEFINES NOMINMAX)
endif()

target_include_directories(renderer PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}
    ${CMAKE_CURRENT_SOURCE_DIR}/vendor
)

target_link_libraries(renderer PRIVATE
    Vulkan::Vulkan
    glfw
    glm::glm
)

if(APPLE)
    target_link_libraries(renderer PRIVATE
        "-framework Cocoa"
        "-framework IOKit"
    )
endif()

set_target_properties(renderer PROPERTIES
    LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../build"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../build"
    OUTPUT_NAME "renderer"
)

# MSVC multi-config generators put output in <dir>/<Config>/ subdirectories.
# Force all configs to output directly into build/.
foreach(CFG DEBUG RELEASE RELWITHDEBINFO MINSIZEREL)
    set_target_properties(renderer PROPERTIES
        LIBRARY_OUTPUT_DIRECTORY_${CFG} "${CMAKE_CURRENT_SOURCE_DIR}/../build"
        RUNTIME_OUTPUT_DIRECTORY_${CFG} "${CMAKE_CURRENT_SOURCE_DIR}/../build"
    )
endforeach()

add_executable(renderer_smoke_tests
    tests/renderer_smoke_tests.cpp
)

target_include_directories(renderer_smoke_tests PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}
)

target_link_libraries(renderer_smoke_tests PRIVATE
    renderer
    Vulkan::Vulkan
    glfw
    glm::glm
)

set_target_properties(renderer_smoke_tests PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../build"
)
