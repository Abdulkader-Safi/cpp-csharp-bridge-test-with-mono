#pragma once

// DLL export/import macro for Windows
#ifdef _WIN32
#ifdef RENDERER_EXPORTS
#define RENDERER_API __declspec(dllexport)
#else
#define RENDERER_API __declspec(dllimport)
#endif
#else
#define RENDERER_API
#endif

#define GLFW_INCLUDE_VULKAN
#include <GLFW/glfw3.h>

#define GLM_FORCE_DEPTH_ZERO_TO_ONE
#define GLM_ENABLE_EXPERIMENTAL
#include <glm/glm.hpp>
#include <glm/gtc/matrix_transform.hpp>
#include <glm/gtc/quaternion.hpp>

#include <array>
#include <optional>
#include <string>
#include <unordered_map>
#include <vector>

struct cgltf_data;

#define MAX_LIGHTS 8
#define MAX_SHADOW_LIGHTS 4
#define MAX_POINT_SHADOW_LIGHTS 2
#define SHADOW_MAP_SIZE 2048
#define MAX_BONES 128
#define MAX_SKINNED_ENTITIES 32

enum LightType {
  LIGHT_DIRECTIONAL = 0,
  LIGHT_POINT = 1,
  LIGHT_SPOT = 2,
};

struct GpuLight {
  alignas(16) glm::vec4 position;  // xyz = pos, w = unused
  alignas(16) glm::vec4 direction; // xyz = dir, w = unused
  alignas(16) glm::vec4 color;     // xyz = RGB, w = intensity
  alignas(4) float innerCone;      // cos(inner angle) for spot
  alignas(4) float outerCone;      // cos(outer angle) for spot
  alignas(4) float radius;         // attenuation radius (0 = infinite)
  alignas(4) int type;             // 0=directional, 1=point, 2=spot
};

struct LightUBO {
  alignas(16) glm::vec4 cameraPos; // xyz = eye position
  alignas(4) int numLights;
  alignas(4) float ambientIntensity;
  alignas(8) float _pad[2];    // pad to 16 before array
  GpuLight lights[MAX_LIGHTS]; // 8 × 64 = 512
};

struct Vertex {
  glm::vec3 pos;
  glm::vec3 normal;
  glm::vec3 color;
  glm::vec2 uv;
  glm::uvec4 joints;
  glm::vec4 weights;

  static VkVertexInputBindingDescription getBindingDescription() {
    VkVertexInputBindingDescription desc{};
    desc.binding = 0;
    desc.stride = sizeof(Vertex);
    desc.inputRate = VK_VERTEX_INPUT_RATE_VERTEX;
    return desc;
  }

  static std::array<VkVertexInputAttributeDescription, 6>
  getAttributeDescriptions() {
    std::array<VkVertexInputAttributeDescription, 6> attrs{};
    attrs[0].binding = 0;
    attrs[0].location = 0;
    attrs[0].format = VK_FORMAT_R32G32B32_SFLOAT;
    attrs[0].offset = offsetof(Vertex, pos);

    attrs[1].binding = 0;
    attrs[1].location = 1;
    attrs[1].format = VK_FORMAT_R32G32B32_SFLOAT;
    attrs[1].offset = offsetof(Vertex, normal);

    attrs[2].binding = 0;
    attrs[2].location = 2;
    attrs[2].format = VK_FORMAT_R32G32B32_SFLOAT;
    attrs[2].offset = offsetof(Vertex, color);

    attrs[3].binding = 0;
    attrs[3].location = 3;
    attrs[3].format = VK_FORMAT_R32G32_SFLOAT;
    attrs[3].offset = offsetof(Vertex, uv);

    attrs[4].binding = 0;
    attrs[4].location = 4;
    attrs[4].format = VK_FORMAT_R32G32B32A32_UINT;
    attrs[4].offset = offsetof(Vertex, joints);

    attrs[5].binding = 0;
    attrs[5].location = 5;
    attrs[5].format = VK_FORMAT_R32G32B32A32_SFLOAT;
    attrs[5].offset = offsetof(Vertex, weights);

    return attrs;
  }
};

struct UIVertex {
  glm::vec2 pos;
  glm::vec2 uv;
  glm::vec4 color;

  static VkVertexInputBindingDescription getBindingDescription() {
    VkVertexInputBindingDescription desc{};
    desc.binding = 0;
    desc.stride = sizeof(UIVertex);
    desc.inputRate = VK_VERTEX_INPUT_RATE_VERTEX;
    return desc;
  }

  static std::array<VkVertexInputAttributeDescription, 3>
  getAttributeDescriptions() {
    std::array<VkVertexInputAttributeDescription, 3> attrs{};
    attrs[0].binding = 0;
    attrs[0].location = 0;
    attrs[0].format = VK_FORMAT_R32G32_SFLOAT;
    attrs[0].offset = offsetof(UIVertex, pos);

    attrs[1].binding = 0;
    attrs[1].location = 1;
    attrs[1].format = VK_FORMAT_R32G32_SFLOAT;
    attrs[1].offset = offsetof(UIVertex, uv);

    attrs[2].binding = 0;
    attrs[2].location = 2;
    attrs[2].format = VK_FORMAT_R32G32B32A32_SFLOAT;
    attrs[2].offset = offsetof(UIVertex, color);

    return attrs;
  }
};

struct GlyphInfo {
  float x0, y0, x1, y1; // UV coordinates in atlas
  float xoff, yoff, xadvance;
  float width, height; // pixel dimensions
};

struct UIPushConstants {
  glm::vec2 screenSize;
};

struct UniformBufferObject {
  alignas(16) glm::mat4 view;
  alignas(16) glm::mat4 proj;
};

struct PushConstantData {
  glm::mat4 model;
  int boneCount;
  int boneOffset;
  int _pad[2];
};

struct ShadowPushConstants {
  glm::mat4 lightViewProj;
  glm::mat4 model;
  int boneCount;
  int boneOffset;
  int _pad[2];
};

struct ShadowUBO {
  alignas(16) glm::mat4 lightSpaceMatrices[MAX_SHADOW_LIGHTS];
  alignas(16) glm::ivec4 shadowLightIndices; // packed (x,y,z,w = indices 0-3)
  alignas(4) int numShadowLights;
  alignas(4) float shadowBias;
  alignas(8) float _pad[2];
};

struct ShadowMapData {
  VkImage image = VK_NULL_HANDLE;
  VkDeviceMemory memory = VK_NULL_HANDLE;
  VkImageView imageView = VK_NULL_HANDLE;
  VkFramebuffer framebuffer = VK_NULL_HANDLE;
};

struct CubeShadowMapData {
  VkImage image = VK_NULL_HANDLE;
  VkDeviceMemory memory = VK_NULL_HANDLE;
  VkImageView cubemapView = VK_NULL_HANDLE; // for sampling
  VkImageView faceViews[6] = {};            // for rendering
  VkFramebuffer framebuffers[6] = {};
};

struct PointShadowPushConstants {
  glm::mat4 lightViewProj;
  glm::mat4 model;
  alignas(16) glm::vec4 lightPosAndFar; // xyz = light pos, w = far plane
  int boneCount;
  int boneOffset;
  int _pad[2];
};

struct PointShadowUBO {
  alignas(16) glm::vec4
      pointLightPositions[MAX_POINT_SHADOW_LIGHTS]; // xyz=pos, w=farPlane
  alignas(16) glm::ivec4 pointShadowLightIndices;   // x,y = light indices
  alignas(4) int numPointShadowLights;
  alignas(4) float pointShadowBias;
  alignas(8) float _pad[2];
};

// ---------------------------------------------------------------------------
// Skeletal animation data
// ---------------------------------------------------------------------------

struct JointNode {
  int parentIndex = -1;
  glm::mat4 inverseBindMatrix = glm::mat4(1.0f);
  glm::vec3 restTranslation = glm::vec3(0.0f);
  glm::quat restRotation = glm::quat(1.0f, 0.0f, 0.0f, 0.0f);
  glm::vec3 restScale = glm::vec3(1.0f);
};

struct AnimationChannel {
  int jointIndex = 0;
  int pathType = 0;      // 0=translation, 1=rotation, 2=scale
  int interpolation = 1; // 0=step, 1=linear, 2=cubicspline
  std::vector<float> timestamps;
  std::vector<float> values; // vec3 for T/S (3 floats), quat for R (4 floats)
};

struct AnimationClip {
  std::string name;
  float duration = 0.0f;
  std::vector<AnimationChannel> channels;
};

struct SkeletonData {
  std::vector<JointNode> joints;
  std::vector<AnimationClip> clips;
};

struct AnimatorState {
  int skeletonIndex = -1;
  int entityIndex = -1;
  int currentClip = 0;
  float currentTime = 0.0f;
  float speed = 1.0f;
  bool loop = true;
  bool playing = true;
  bool active = false;
  std::vector<glm::mat4> localTransforms;
  std::vector<glm::mat4> finalMatrices;
};

struct MaterialData {
  VkImage textureImage = VK_NULL_HANDLE;
  VkDeviceMemory textureMemory = VK_NULL_HANDLE;
  VkImageView textureView = VK_NULL_HANDLE;
  VkDescriptorSet descriptorSet = VK_NULL_HANDLE;
  bool ownsTexture = true;
};

struct MeshData {
  int32_t vertexOffset;
  uint32_t indexOffset;
  uint32_t indexCount;
  int materialId = 0;
  int skeletonIndex = -1;
};

struct EntityData {
  int meshId;
  glm::mat4 transform;
  bool active;
  int animatorIndex = -1;
};

struct QueueFamilyIndices {
  std::optional<uint32_t> graphicsFamily;
  std::optional<uint32_t> presentFamily;

  bool isComplete() const {
    return graphicsFamily.has_value() && presentFamily.has_value();
  }
};

class VulkanRenderer {
public:
  bool init(int width, int height, const char *title);
  void cleanup();
  bool shouldClose() const;
  void pollEvents();
  int isKeyPressed(int glfwKey) const;
  void renderFrame();

  // Legacy API (backward compat)
  bool loadModel(const char *path);
  void setRotation(float rx, float ry, float rz);

  // Multi-entity API
  int loadMesh(const char *path);
  int createEntity(int meshId);

  // Procedural primitives
  int createBoxMesh(float width, float height, float length, float r, float g,
                    float b);
  int createSphereMesh(float radius, int segments, int rings, float r, float g,
                       float b);
  int createPlaneMesh(float width, float height, float r, float g, float b);
  int createCylinderMesh(float radius, float height, int segments, float r,
                         float g, float b);
  int createCapsuleMesh(float radius, float height, int segments, int rings,
                        float r, float g, float b);
  void setEntityTransform(int entityId, const float *mat4x4);
  void removeEntity(int entityId);

  // Camera
  void setCamera(float eyeX, float eyeY, float eyeZ, float targetX,
                 float targetY, float targetZ, float upX, float upY, float upZ,
                 float fovDegrees);

  // Cursor
  void getCursorPos(double &x, double &y) const;
  void setCursorLocked(bool locked);
  bool isCursorLocked() const;

  // Mouse buttons & scroll
  int isMouseButtonPressed(int button) const;
  void getScrollOffset(float &x, float &y) const;
  void resetScrollOffset();

  // Lighting
  void setLight(int index, int type, float posX, float posY, float posZ,
                float dirX, float dirY, float dirZ, float r, float g, float b,
                float intensity, float radius, float innerCone, float outerCone,
                int castShadow = 0);
  void clearLight(int index);
  void setAmbientIntensity(float intensity);
  void setShadowMapSize(int size);
  void setShadowBias(float bias);
  void setPointShadowBias(float bias);
  void setShadowBounds(float extent);

  // Time
  void updateTime();
  float getDeltaTime() const;
  float getTotalTime() const;

  // Debug overlay
  void setDebugOverlay(bool enabled);
  int getActiveEntityCount() const;

  // Skinned mesh / animation API
  int loadSkinnedMesh(const char *path);
  int createAnimator(int entityId);
  void destroyAnimator(int handle);
  void setAnimation(int handle, const char *name);
  void updateAnimator(int handle, float dt);
  int getAnimationCount(int meshId);
  const char *getAnimationName(int meshId, int index);
  float getAnimationDuration(int handle);
  float getAnimationTime(int handle);
  void setAnimationTime(int handle, float time);
  void setAnimationSpeed(int handle, float speed);
  void setAnimationLooping(int handle, bool loop);
  void setAnimationPlaying(int handle, bool playing);

  // Debug wireframe entities (rendered only when debug overlay is on)
  int createDebugEntity(int meshId);
  void setDebugEntityTransform(int entityId, const float *mat4x4);
  void removeDebugEntity(int entityId);
  void clearDebugEntities();

private:
  // Window
  GLFWwindow *window_ = nullptr;
  int width_ = 800;
  int height_ = 600;
  bool framebufferResized_ = false;

  // Vulkan core
  VkInstance instance_ = VK_NULL_HANDLE;
  VkSurfaceKHR surface_ = VK_NULL_HANDLE;
  VkPhysicalDevice physicalDevice_ = VK_NULL_HANDLE;
  VkDevice device_ = VK_NULL_HANDLE;
  VkQueue graphicsQueue_ = VK_NULL_HANDLE;
  VkQueue presentQueue_ = VK_NULL_HANDLE;
  QueueFamilyIndices queueFamilies_;

  // Swapchain
  VkSwapchainKHR swapchain_ = VK_NULL_HANDLE;
  VkFormat swapchainFormat_;
  VkExtent2D swapchainExtent_;
  std::vector<VkImage> swapchainImages_;
  std::vector<VkImageView> swapchainImageViews_;
  std::vector<VkFramebuffer> swapchainFramebuffers_;

  // Depth
  VkImage depthImage_ = VK_NULL_HANDLE;
  VkDeviceMemory depthImageMemory_ = VK_NULL_HANDLE;
  VkImageView depthImageView_ = VK_NULL_HANDLE;

  // Pipeline
  VkRenderPass renderPass_ = VK_NULL_HANDLE;
  VkDescriptorSetLayout descriptorSetLayout_ = VK_NULL_HANDLE;
  VkPipelineLayout pipelineLayout_ = VK_NULL_HANDLE;
  VkPipeline graphicsPipeline_ = VK_NULL_HANDLE;

  // Buffers
  VkBuffer vertexBuffer_ = VK_NULL_HANDLE;
  VkDeviceMemory vertexBufferMemory_ = VK_NULL_HANDLE;
  VkBuffer indexBuffer_ = VK_NULL_HANDLE;
  VkDeviceMemory indexBufferMemory_ = VK_NULL_HANDLE;

  // Uniform buffers (per frame in flight)
  static const int MAX_FRAMES_IN_FLIGHT = 2;
  std::vector<VkBuffer> uniformBuffers_;
  std::vector<VkDeviceMemory> uniformBuffersMemory_;
  std::vector<void *> uniformBuffersMapped_;

  // Light uniform buffers (per frame in flight)
  std::vector<VkBuffer> lightBuffers_;
  std::vector<VkDeviceMemory> lightBuffersMemory_;
  std::vector<void *> lightBuffersMapped_;
  LightUBO lightData_{};

  // Shadow mapping
  uint32_t shadowMapSize_ = SHADOW_MAP_SIZE;
  float shadowOrthoExtent_ = 25.0f;
  bool castShadowFlags_[MAX_LIGHTS] = {};

  VkRenderPass shadowRenderPass_ = VK_NULL_HANDLE;
  VkPipeline shadowPipeline_ = VK_NULL_HANDLE;
  VkPipelineLayout shadowPipelineLayout_ = VK_NULL_HANDLE;
  ShadowMapData shadowMaps_[MAX_SHADOW_LIGHTS];
  VkSampler shadowSampler_ = VK_NULL_HANDLE;

  std::vector<VkBuffer> shadowBuffers_;
  std::vector<VkDeviceMemory> shadowBuffersMemory_;
  std::vector<void *> shadowBuffersMapped_;
  ShadowUBO shadowData_{};

  // Point light cubemap shadows
  CubeShadowMapData cubeShadowMaps_[MAX_POINT_SHADOW_LIGHTS];
  VkPipeline pointShadowPipeline_ = VK_NULL_HANDLE;
  VkPipelineLayout pointShadowPipelineLayout_ = VK_NULL_HANDLE;

  std::vector<VkBuffer> pointShadowBuffers_;
  std::vector<VkDeviceMemory> pointShadowBuffersMemory_;
  std::vector<void *> pointShadowBuffersMapped_;
  PointShadowUBO pointShadowData_{};

  // Descriptors
  VkDescriptorPool descriptorPool_ = VK_NULL_HANDLE;
  std::vector<VkDescriptorSet> descriptorSets_;

  // Commands
  VkCommandPool commandPool_ = VK_NULL_HANDLE;
  std::vector<VkCommandBuffer> commandBuffers_;

  // Sync
  std::vector<VkSemaphore> imageAvailableSemaphores_;
  std::vector<VkSemaphore> renderFinishedSemaphores_;
  std::vector<VkFence> inFlightFences_;
  uint32_t currentFrame_ = 0;

  // Multi-mesh geometry (combined buffer)
  std::vector<MeshData> meshes_;
  std::vector<Vertex> allVertices_;
  std::vector<uint32_t> allIndices_;
  bool buffersNeedRebuild_ = false;

  // Entities
  std::vector<EntityData> entities_;
  std::vector<int> freeEntitySlots_;

  // Skeletal animation
  std::vector<SkeletonData> skeletons_;
  std::vector<AnimatorState> animators_;
  std::vector<int> freeAnimatorSlots_;
  std::vector<VkBuffer> boneSSBOs_;
  std::vector<VkDeviceMemory> boneSSBOMemory_;
  std::vector<void *> boneSSBOMapped_;
  std::unordered_map<int, int> entityBoneOffset_; // entity index → SSBO offset

  // Debug wireframe pipeline + entities
  VkPipeline debugPipeline_ = VK_NULL_HANDLE;
  std::vector<EntityData> debugEntities_;
  std::vector<int> freeDebugEntitySlots_;

  // Legacy compat
  float rotX_ = 0.0f, rotY_ = 0.0f, rotZ_ = 0.0f;
  int legacyMeshId_ = -1;
  int legacyEntityId_ = -1;

  // Camera state
  glm::vec3 cameraEye_ = glm::vec3(0.0f, 0.0f, 3.0f);
  glm::vec3 cameraTarget_ = glm::vec3(0.0f, 0.0f, 0.0f);
  glm::vec3 cameraUp_ = glm::vec3(0.0f, 1.0f, 0.0f);
  float cameraFov_ = 45.0f;
  bool cursorLocked_ = false;

  // Scroll accumulator
  float scrollOffsetX_ = 0.0f;
  float scrollOffsetY_ = 0.0f;

  // Time
  double lastFrameTime_ = 0.0;
  float deltaTime_ = 0.016f;
  float totalTime_ = 0.0f;

  // Init helpers
  void createInstance();
  void createSurface();
  void pickPhysicalDevice();
  void createLogicalDevice();
  void createSwapchain();
  void createImageViews();
  void createRenderPass();
  void createDescriptorSetLayout();
  void createGraphicsPipeline();
  void createFramebuffers();
  void createCommandPool();
  void createDepthResources();
  void createUniformBuffers();
  void createDescriptorPool();
  void createDescriptorSets();
  void createCommandBuffers();
  void createSyncObjects();

  // Shadow mapping
  void createShadowRenderPass();
  void createShadowResources();
  void createShadowPipeline();
  void createShadowUBOBuffers();
  void cleanupShadowResources();
  void recordShadowPass(VkCommandBuffer cmd);
  void updateShadowData(uint32_t currentImage);
  glm::mat4 computeDirectionalLightMatrix(int lightIndex) const;
  glm::mat4 computeSpotLightMatrix(int lightIndex) const;

  // Point light cubemap shadows
  void createCubeShadowResources();
  void createPointShadowPipeline();
  void createPointShadowUBOBuffers();
  void cleanupCubeShadowResources();
  void recordPointShadowPass(VkCommandBuffer cmd);
  void updatePointShadowData(uint32_t currentImage);

  // Swapchain recreation
  void recreateSwapchain();
  void cleanupSwapchain();

  // Multi-entity
  void rebuildGeometryBuffers();
  int addMesh(const std::vector<Vertex> &vertices,
              const std::vector<uint32_t> &indices);

  // One-time command buffer helpers
  VkCommandBuffer beginOneTimeCommands();
  void endOneTimeCommands(VkCommandBuffer commandBuffer);

  // Entity pool helpers
  int allocateEntity(std::vector<EntityData> &pool, std::vector<int> &freeSlots,
                     int meshId);
  void recalcNumLights();

  // Bone SSBO
  void createBoneSSBOs();
  void cleanupBoneSSBOs();
  void updateBoneSSBO(uint32_t currentFrame);

  // Bone offset lookup helper
  void lookupBoneInfo(int entityIndex, int animatorIndex, int &boneCount,
                      int &boneOffset) const;

  // Animation helpers (implemented in scene/animation.cpp)
  void sampleAnimation(AnimatorState &state, const SkeletonData &skeleton);
  void computeBoneMatrices(AnimatorState &state, const SkeletonData &skeleton);

  // Helpers
  QueueFamilyIndices findQueueFamilies(VkPhysicalDevice device) const;
  bool isDeviceSuitable(VkPhysicalDevice device) const;
  VkShaderModule createShaderModule(const std::vector<char> &code) const;
  uint32_t findMemoryType(uint32_t typeFilter,
                          VkMemoryPropertyFlags properties) const;
  void createBuffer(VkDeviceSize size, VkBufferUsageFlags usage,
                    VkMemoryPropertyFlags properties, VkBuffer &buffer,
                    VkDeviceMemory &memory) const;
  void copyBuffer(VkBuffer srcBuffer, VkBuffer dstBuffer, VkDeviceSize size);
  void createImage(uint32_t w, uint32_t h, VkFormat format,
                   VkImageTiling tiling, VkImageUsageFlags usage,
                   VkMemoryPropertyFlags properties, VkImage &image,
                   VkDeviceMemory &memory) const;
  VkImageView createImageView(VkImage image, VkFormat format,
                              VkImageAspectFlags aspectFlags) const;
  VkFormat findDepthFormat() const;
  void recordCommandBuffer(VkCommandBuffer commandBuffer, uint32_t imageIndex);
  void updateUniformBuffer(uint32_t currentImage);

  // UI pipeline
  VkPipeline uiPipeline_ = VK_NULL_HANDLE;
  VkPipelineLayout uiPipelineLayout_ = VK_NULL_HANDLE;
  VkDescriptorSetLayout uiDescriptorSetLayout_ = VK_NULL_HANDLE;
  VkDescriptorPool uiDescriptorPool_ = VK_NULL_HANDLE;
  std::vector<VkDescriptorSet> uiDescriptorSets_;

  // Font atlas
  VkImage fontImage_ = VK_NULL_HANDLE;
  VkDeviceMemory fontImageMemory_ = VK_NULL_HANDLE;
  VkImageView fontImageView_ = VK_NULL_HANDLE;
  VkSampler fontSampler_ = VK_NULL_HANDLE;
  bool fontLoaded_ = false;

  // UI vertex buffers (per frame, host-visible, persistently mapped)
  static const int UI_MAX_VERTICES = 4096;
  std::vector<VkBuffer> uiVertexBuffers_;
  std::vector<VkDeviceMemory> uiVertexBuffersMemory_;
  std::vector<void *> uiVertexBuffersMapped_;
  uint32_t uiVertexCount_ = 0;
  std::vector<UIVertex> uiVertices_;

  // Debug overlay state
  bool debugOverlayEnabled_ = false;
  float smoothedFps_ = 60.0f;

  // Glyph data
  static const int FONT_ATLAS_SIZE = 512;
  static const int GLYPH_FIRST = 32;
  static const int GLYPH_COUNT = 95; // ASCII 32-126
  GlyphInfo glyphs_[95];
  float fontPixelHeight_ = 20.0f;

  // UI init helpers
  void createUIPipeline();
  void createUIDescriptorSetLayout();
  void createUIDescriptorPool();
  void createUIDescriptorSets();
  void createUIVertexBuffers();
  void createFontResources();
  void cleanupUIResources();

  // UI rendering
  void recordUICommands(VkCommandBuffer commandBuffer);
  void buildDebugOverlayGeometry();
  void appendText(const char *text, float x, float y, glm::vec4 color);
  void appendQuad(float x, float y, float w, float h, glm::vec4 color);

  // Image layout transition helper
  void transitionImageLayout(VkImage image, VkImageLayout oldLayout,
                             VkImageLayout newLayout);

  // Material/texture system
  static const int MAX_MATERIALS = 64;
  VkDescriptorSetLayout materialDescriptorSetLayout_ = VK_NULL_HANDLE;
  VkDescriptorPool materialDescriptorPool_ = VK_NULL_HANDLE;
  VkSampler textureSampler_ = VK_NULL_HANDLE;
  std::vector<MaterialData> materials_;
  VkImage defaultTextureImage_ = VK_NULL_HANDLE;
  VkDeviceMemory defaultTextureMemory_ = VK_NULL_HANDLE;
  VkImageView defaultTextureView_ = VK_NULL_HANDLE;
  int defaultMaterialId_ = 0;

  void createMaterialDescriptorSetLayout();
  void createMaterialDescriptorPool();
  void createTextureSampler();
  void createDefaultTexture();
  int createMaterial(VkImageView textureView);
  void cleanupMaterialResources();
  void copyBufferToImage(VkBuffer buffer, VkImage image, uint32_t width,
                         uint32_t height);
  int loadTextureFromMemory(const uint8_t *data, size_t size);
  int loadMaterialTextureFromGltf(cgltf_data *data, const char *path);

  static void framebufferResizeCallback(GLFWwindow *window, int w, int h);
  static void scrollCallback(GLFWwindow *window, double xoffset,
                             double yoffset);
  static std::vector<char> readFile(const std::string &filename);
};
