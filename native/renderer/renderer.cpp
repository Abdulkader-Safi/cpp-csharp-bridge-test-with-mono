#include "renderer.h"

#include <glm/gtc/matrix_transform.hpp>

#include <cstring>
#include <iostream>
#include <stdexcept>

static void checkVk(VkResult result, const char *msg) {
  if (result != VK_SUCCESS) {
    throw std::runtime_error(std::string(msg) + " (VkResult " +
                             std::to_string(result) + ")");
  }
}

// ---------------------------------------------------------------------------
// Static callbacks
// ---------------------------------------------------------------------------

void VulkanRenderer::framebufferResizeCallback(GLFWwindow *window, int /*w*/,
                                               int /*h*/) {
  auto *app =
      reinterpret_cast<VulkanRenderer *>(glfwGetWindowUserPointer(window));
  app->framebufferResized_ = true;
}

void VulkanRenderer::scrollCallback(GLFWwindow *window, double xoffset,
                                    double yoffset) {
  auto *app =
      reinterpret_cast<VulkanRenderer *>(glfwGetWindowUserPointer(window));
  app->scrollOffsetX_ += static_cast<float>(xoffset);
  app->scrollOffsetY_ += static_cast<float>(yoffset);
}

// ---------------------------------------------------------------------------
// Public API — init / cleanup
// ---------------------------------------------------------------------------

bool VulkanRenderer::init(int width, int height, const char *title) {
  width_ = width;
  height_ = height;

  if (!glfwInit())
    return false;

  glfwWindowHint(GLFW_CLIENT_API, GLFW_NO_API);
  glfwWindowHint(GLFW_RESIZABLE, GLFW_TRUE);
  window_ = glfwCreateWindow(width_, height_, title, nullptr, nullptr);
  if (!window_) {
    glfwTerminate();
    return false;
  }
  glfwSetWindowUserPointer(window_, this);
  glfwSetFramebufferSizeCallback(window_, framebufferResizeCallback);
  glfwSetScrollCallback(window_, scrollCallback);

  try {
    createInstance();
    createSurface();
    pickPhysicalDevice();
    createLogicalDevice();
    createSwapchain();
    createImageViews();
    createRenderPass();
    createDescriptorSetLayout();
    createMaterialDescriptorSetLayout();
    createGraphicsPipeline();
    createCommandPool();
    createDepthResources();
    createShadowRenderPass();
    createShadowResources();
    createShadowPipeline();
    createCubeShadowResources();
    createPointShadowPipeline();
    createFramebuffers();
    createUniformBuffers();
    createShadowUBOBuffers();
    createPointShadowUBOBuffers();
    createBoneSSBOs();
    createDescriptorPool();
    createDescriptorSets();
    createTextureSampler();
    createDefaultTexture();
    createMaterialDescriptorPool();
    defaultMaterialId_ = createMaterial(defaultTextureView_);
    createCommandBuffers();
    createSyncObjects();

    // UI overlay pipeline
    createUIDescriptorSetLayout();
    createUIPipeline();
    createUIVertexBuffers();
    createFontResources();
    createUIDescriptorPool();
    createUIDescriptorSets();
  } catch (const std::exception &e) {
    std::cerr << "Vulkan init failed: " << e.what() << std::endl;
    return false;
  }
  return true;
}

void VulkanRenderer::cleanup() {
  if (device_)
    vkDeviceWaitIdle(device_);

  cleanupUIResources();
  cleanupMaterialResources();
  cleanupBoneSSBOs();
  cleanupCubeShadowResources();
  cleanupShadowResources();
  cleanupSwapchain();

  for (size_t i = 0; i < MAX_FRAMES_IN_FLIGHT; i++) {
    if (uniformBuffers_.size() > i) {
      vkDestroyBuffer(device_, uniformBuffers_[i], nullptr);
      vkFreeMemory(device_, uniformBuffersMemory_[i], nullptr);
    }
    if (lightBuffers_.size() > i) {
      vkDestroyBuffer(device_, lightBuffers_[i], nullptr);
      vkFreeMemory(device_, lightBuffersMemory_[i], nullptr);
    }
    if (imageAvailableSemaphores_.size() > i)
      vkDestroySemaphore(device_, imageAvailableSemaphores_[i], nullptr);
    if (renderFinishedSemaphores_.size() > i)
      vkDestroySemaphore(device_, renderFinishedSemaphores_[i], nullptr);
    if (inFlightFences_.size() > i)
      vkDestroyFence(device_, inFlightFences_[i], nullptr);
  }

  if (indexBuffer_)
    vkDestroyBuffer(device_, indexBuffer_, nullptr);
  if (indexBufferMemory_)
    vkFreeMemory(device_, indexBufferMemory_, nullptr);
  if (vertexBuffer_)
    vkDestroyBuffer(device_, vertexBuffer_, nullptr);
  if (vertexBufferMemory_)
    vkFreeMemory(device_, vertexBufferMemory_, nullptr);

  if (descriptorPool_)
    vkDestroyDescriptorPool(device_, descriptorPool_, nullptr);
  if (descriptorSetLayout_)
    vkDestroyDescriptorSetLayout(device_, descriptorSetLayout_, nullptr);
  if (debugPipeline_)
    vkDestroyPipeline(device_, debugPipeline_, nullptr);
  if (graphicsPipeline_)
    vkDestroyPipeline(device_, graphicsPipeline_, nullptr);
  if (pipelineLayout_)
    vkDestroyPipelineLayout(device_, pipelineLayout_, nullptr);
  if (renderPass_)
    vkDestroyRenderPass(device_, renderPass_, nullptr);
  if (commandPool_)
    vkDestroyCommandPool(device_, commandPool_, nullptr);
  if (device_)
    vkDestroyDevice(device_, nullptr);
  if (surface_)
    vkDestroySurfaceKHR(instance_, surface_, nullptr);
  if (instance_)
    vkDestroyInstance(instance_, nullptr);

  if (window_)
    glfwDestroyWindow(window_);
  glfwTerminate();
}

// ---------------------------------------------------------------------------
// Window / Input
// ---------------------------------------------------------------------------

bool VulkanRenderer::shouldClose() const {
  return glfwWindowShouldClose(window_);
}

void VulkanRenderer::pollEvents() { glfwPollEvents(); }

int VulkanRenderer::isKeyPressed(int glfwKey) const {
  return glfwGetKey(window_, glfwKey) == GLFW_PRESS ? 1 : 0;
}

// ---------------------------------------------------------------------------
// Render frame
// ---------------------------------------------------------------------------

void VulkanRenderer::renderFrame() {
  if (entities_.empty())
    return;

  // Rebuild geometry buffers if meshes were added
  if (buffersNeedRebuild_) {
    rebuildGeometryBuffers();
  }

  if (!vertexBuffer_ || !indexBuffer_)
    return;

  vkWaitForFences(device_, 1, &inFlightFences_[currentFrame_], VK_TRUE,
                  UINT64_MAX);

  uint32_t imageIndex;
  VkResult result = vkAcquireNextImageKHR(
      device_, swapchain_, UINT64_MAX, imageAvailableSemaphores_[currentFrame_],
      VK_NULL_HANDLE, &imageIndex);
  if (result == VK_ERROR_OUT_OF_DATE_KHR) {
    recreateSwapchain();
    return;
  }
  if (result != VK_SUCCESS && result != VK_SUBOPTIMAL_KHR) {
    throw std::runtime_error("Failed to acquire swap chain image");
  }

  vkResetFences(device_, 1, &inFlightFences_[currentFrame_]);

  updateUniformBuffer(currentFrame_);
  updateShadowData(currentFrame_);
  updatePointShadowData(currentFrame_);
  updateBoneSSBO(currentFrame_);

  if (debugOverlayEnabled_) {
    buildDebugOverlayGeometry();
  }

  vkResetCommandBuffer(commandBuffers_[currentFrame_], 0);
  recordCommandBuffer(commandBuffers_[currentFrame_], imageIndex);

  VkSubmitInfo submitInfo{};
  submitInfo.sType = VK_STRUCTURE_TYPE_SUBMIT_INFO;
  VkSemaphore waitSemaphores[] = {imageAvailableSemaphores_[currentFrame_]};
  VkPipelineStageFlags waitStages[] = {
      VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT};
  submitInfo.waitSemaphoreCount = 1;
  submitInfo.pWaitSemaphores = waitSemaphores;
  submitInfo.pWaitDstStageMask = waitStages;
  submitInfo.commandBufferCount = 1;
  submitInfo.pCommandBuffers = &commandBuffers_[currentFrame_];
  VkSemaphore signalSemaphores[] = {renderFinishedSemaphores_[currentFrame_]};
  submitInfo.signalSemaphoreCount = 1;
  submitInfo.pSignalSemaphores = signalSemaphores;

  checkVk(vkQueueSubmit(graphicsQueue_, 1, &submitInfo,
                        inFlightFences_[currentFrame_]),
          "Failed to submit draw command buffer");

  VkPresentInfoKHR presentInfo{};
  presentInfo.sType = VK_STRUCTURE_TYPE_PRESENT_INFO_KHR;
  presentInfo.waitSemaphoreCount = 1;
  presentInfo.pWaitSemaphores = signalSemaphores;
  VkSwapchainKHR swapchains[] = {swapchain_};
  presentInfo.swapchainCount = 1;
  presentInfo.pSwapchains = swapchains;
  presentInfo.pImageIndices = &imageIndex;

  result = vkQueuePresentKHR(presentQueue_, &presentInfo);
  if (result == VK_ERROR_OUT_OF_DATE_KHR || result == VK_SUBOPTIMAL_KHR ||
      framebufferResized_) {
    framebufferResized_ = false;
    recreateSwapchain();
  } else if (result != VK_SUCCESS) {
    throw std::runtime_error("Failed to present swap chain image");
  }

  currentFrame_ = (currentFrame_ + 1) % MAX_FRAMES_IN_FLIGHT;
}

// ---------------------------------------------------------------------------
// Command buffer recording
// ---------------------------------------------------------------------------

void VulkanRenderer::recordCommandBuffer(VkCommandBuffer commandBuffer,
                                         uint32_t imageIndex) {
  VkCommandBufferBeginInfo beginInfo{};
  beginInfo.sType = VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO;
  checkVk(vkBeginCommandBuffer(commandBuffer, &beginInfo),
          "Failed to begin command buffer");

  // Shadow passes (before main render pass)
  recordShadowPass(commandBuffer);
  recordPointShadowPass(commandBuffer);

  VkRenderPassBeginInfo renderPassInfo{};
  renderPassInfo.sType = VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO;
  renderPassInfo.renderPass = renderPass_;
  renderPassInfo.framebuffer = swapchainFramebuffers_[imageIndex];
  renderPassInfo.renderArea.offset = {0, 0};
  renderPassInfo.renderArea.extent = swapchainExtent_;

  std::array<VkClearValue, 2> clearValues{};
  clearValues[0].color = {{0.1f, 0.1f, 0.12f, 1.0f}};
  clearValues[1].depthStencil = {1.0f, 0};
  renderPassInfo.clearValueCount = static_cast<uint32_t>(clearValues.size());
  renderPassInfo.pClearValues = clearValues.data();

  vkCmdBeginRenderPass(commandBuffer, &renderPassInfo,
                       VK_SUBPASS_CONTENTS_INLINE);

  vkCmdBindPipeline(commandBuffer, VK_PIPELINE_BIND_POINT_GRAPHICS,
                    graphicsPipeline_);

  VkViewport viewport{};
  viewport.x = 0.0f;
  viewport.y = 0.0f;
  viewport.width = static_cast<float>(swapchainExtent_.width);
  viewport.height = static_cast<float>(swapchainExtent_.height);
  viewport.minDepth = 0.0f;
  viewport.maxDepth = 1.0f;
  vkCmdSetViewport(commandBuffer, 0, 1, &viewport);

  VkRect2D scissor{};
  scissor.offset = {0, 0};
  scissor.extent = swapchainExtent_;
  vkCmdSetScissor(commandBuffer, 0, 1, &scissor);

  VkBuffer vertexBuffers[] = {vertexBuffer_};
  VkDeviceSize offsets[] = {0};
  vkCmdBindVertexBuffers(commandBuffer, 0, 1, vertexBuffers, offsets);
  vkCmdBindIndexBuffer(commandBuffer, indexBuffer_, 0, VK_INDEX_TYPE_UINT32);
  vkCmdBindDescriptorSets(commandBuffer, VK_PIPELINE_BIND_POINT_GRAPHICS,
                          pipelineLayout_, 0, 1,
                          &descriptorSets_[currentFrame_], 0, nullptr);

  // Draw all active entities in a pool using push-constant model matrices
  auto drawEntities = [&](const std::vector<EntityData> &pool) {
    for (size_t i = 0; i < pool.size(); i++) {
      const auto &ent = pool[i];
      if (!ent.active)
        continue;

      const MeshData &mesh = meshes_[ent.meshId];

      VkDescriptorSet matSet = materials_[mesh.materialId].descriptorSet;
      vkCmdBindDescriptorSets(commandBuffer, VK_PIPELINE_BIND_POINT_GRAPHICS,
                              pipelineLayout_, 1, 1, &matSet, 0, nullptr);

      PushConstantData pc{};
      pc.model = ent.transform;
      pc.boneCount = 0;
      pc.boneOffset = 0;
      auto bit = entityBoneOffset_.find(static_cast<int>(i));
      if (bit != entityBoneOffset_.end() && ent.animatorIndex >= 0) {
        const auto &animator = animators_[ent.animatorIndex];
        pc.boneCount = static_cast<int>(
            skeletons_[animator.skeletonIndex].joints.size());
        pc.boneOffset = bit->second;
      }
      vkCmdPushConstants(commandBuffer, pipelineLayout_,
                         VK_SHADER_STAGE_VERTEX_BIT, 0,
                         sizeof(PushConstantData), &pc);

      vkCmdDrawIndexed(commandBuffer, mesh.indexCount, 1, mesh.indexOffset,
                       mesh.vertexOffset, 0);
    }
  };

  drawEntities(entities_);

  // Debug wireframe overlay (rendered when debug is enabled)
  if (debugOverlayEnabled_ && !debugEntities_.empty()) {
    vkCmdBindPipeline(commandBuffer, VK_PIPELINE_BIND_POINT_GRAPHICS,
                      debugPipeline_);
    drawEntities(debugEntities_);
  }

  // UI overlay (rendered on top of 3D scene, within same render pass)
  if (debugOverlayEnabled_ && uiVertexCount_ > 0) {
    recordUICommands(commandBuffer);
  }

  vkCmdEndRenderPass(commandBuffer);

  checkVk(vkEndCommandBuffer(commandBuffer), "Failed to record command buffer");
}

// ---------------------------------------------------------------------------
// Camera
// ---------------------------------------------------------------------------

void VulkanRenderer::setCamera(float eyeX, float eyeY, float eyeZ,
                               float targetX, float targetY, float targetZ,
                               float upX, float upY, float upZ,
                               float fovDegrees) {
  cameraEye_ = glm::vec3(eyeX, eyeY, eyeZ);
  cameraTarget_ = glm::vec3(targetX, targetY, targetZ);
  cameraUp_ = glm::vec3(upX, upY, upZ);
  cameraFov_ = fovDegrees;
}

void VulkanRenderer::getCursorPos(double &x, double &y) const {
  glfwGetCursorPos(window_, &x, &y);
}

void VulkanRenderer::setCursorLocked(bool locked) {
  cursorLocked_ = locked;
  glfwSetInputMode(window_, GLFW_CURSOR,
                   locked ? GLFW_CURSOR_DISABLED : GLFW_CURSOR_NORMAL);
}

bool VulkanRenderer::isCursorLocked() const { return cursorLocked_; }

int VulkanRenderer::isMouseButtonPressed(int button) const {
  return glfwGetMouseButton(window_, button) == GLFW_PRESS ? 1 : 0;
}

void VulkanRenderer::getScrollOffset(float &x, float &y) const {
  x = scrollOffsetX_;
  y = scrollOffsetY_;
}

void VulkanRenderer::resetScrollOffset() {
  scrollOffsetX_ = 0.0f;
  scrollOffsetY_ = 0.0f;
}

// ---------------------------------------------------------------------------
// Time
// ---------------------------------------------------------------------------

void VulkanRenderer::updateTime() {
  double now = glfwGetTime();
  if (lastFrameTime_ == 0.0) {
    lastFrameTime_ = now;
    return;
  }
  deltaTime_ = static_cast<float>(now - lastFrameTime_);
  lastFrameTime_ = now;
  totalTime_ += deltaTime_;
}

float VulkanRenderer::getDeltaTime() const { return deltaTime_; }
float VulkanRenderer::getTotalTime() const { return totalTime_; }

// ---------------------------------------------------------------------------
// Uniform buffer update
// ---------------------------------------------------------------------------

void VulkanRenderer::updateUniformBuffer(uint32_t currentImage) {
  float aspect = static_cast<float>(swapchainExtent_.width) /
                 static_cast<float>(swapchainExtent_.height);

  UniformBufferObject ubo{};
  ubo.view = glm::lookAt(cameraEye_, cameraTarget_, cameraUp_);
  ubo.proj = glm::perspective(glm::radians(cameraFov_), aspect, 0.1f, 100.0f);
  ubo.proj[1][1] *= -1; // Vulkan Y-flip

  memcpy(uniformBuffersMapped_[currentImage], &ubo, sizeof(ubo));

  // Upload light data
  lightData_.cameraPos = glm::vec4(cameraEye_, 1.0f);
  memcpy(lightBuffersMapped_[currentImage], &lightData_, sizeof(lightData_));
}

// ---------------------------------------------------------------------------
// Lighting API
// ---------------------------------------------------------------------------

void VulkanRenderer::recalcNumLights() {
  int maxActive = 0;
  for (int i = 0; i < MAX_LIGHTS; i++) {
    if (lightData_.lights[i].color.w > 0.0f)
      maxActive = i + 1;
  }
  lightData_.numLights = maxActive;
}

void VulkanRenderer::setLight(int index, int type, float posX, float posY,
                              float posZ, float dirX, float dirY, float dirZ,
                              float r, float g, float b, float intensity,
                              float radius, float innerCone, float outerCone,
                              int castShadow) {
  if (index < 0 || index >= MAX_LIGHTS)
    return;

  GpuLight &light = lightData_.lights[index];
  light.position = glm::vec4(posX, posY, posZ, 0.0f);
  light.direction = glm::vec4(dirX, dirY, dirZ, 0.0f);
  light.color = glm::vec4(r, g, b, intensity);
  light.innerCone = innerCone;
  light.outerCone = outerCone;
  light.radius = radius;
  light.type = type;

  castShadowFlags_[index] = (castShadow != 0);

  recalcNumLights();
}

void VulkanRenderer::clearLight(int index) {
  if (index < 0 || index >= MAX_LIGHTS)
    return;

  lightData_.lights[index] = GpuLight{};
  castShadowFlags_[index] = false;
  recalcNumLights();
}

void VulkanRenderer::setAmbientIntensity(float intensity) {
  lightData_.ambientIntensity = intensity;
}

// ---------------------------------------------------------------------------
// Shadow mapping
// ---------------------------------------------------------------------------

void VulkanRenderer::setShadowMapSize(int size) {
  uint32_t newSize = static_cast<uint32_t>(size);
  if (newSize == shadowMapSize_ || newSize == 0)
    return;

  vkDeviceWaitIdle(device_);
  shadowMapSize_ = newSize;

  // Recreate shadow map images/views/framebuffers at new resolution
  for (int i = 0; i < MAX_SHADOW_LIGHTS; i++) {
    if (shadowMaps_[i].framebuffer)
      vkDestroyFramebuffer(device_, shadowMaps_[i].framebuffer, nullptr);
    if (shadowMaps_[i].imageView)
      vkDestroyImageView(device_, shadowMaps_[i].imageView, nullptr);
    if (shadowMaps_[i].image)
      vkDestroyImage(device_, shadowMaps_[i].image, nullptr);
    if (shadowMaps_[i].memory)
      vkFreeMemory(device_, shadowMaps_[i].memory, nullptr);
    shadowMaps_[i] = {};
  }
  createShadowResources();

  // Recreate cubemap shadow images/views/framebuffers at new resolution
  for (int i = 0; i < MAX_POINT_SHADOW_LIGHTS; i++) {
    for (int f = 0; f < 6; f++) {
      if (cubeShadowMaps_[i].framebuffers[f])
        vkDestroyFramebuffer(device_, cubeShadowMaps_[i].framebuffers[f],
                             nullptr);
      if (cubeShadowMaps_[i].faceViews[f])
        vkDestroyImageView(device_, cubeShadowMaps_[i].faceViews[f], nullptr);
    }
    if (cubeShadowMaps_[i].cubemapView)
      vkDestroyImageView(device_, cubeShadowMaps_[i].cubemapView, nullptr);
    if (cubeShadowMaps_[i].image)
      vkDestroyImage(device_, cubeShadowMaps_[i].image, nullptr);
    if (cubeShadowMaps_[i].memory)
      vkFreeMemory(device_, cubeShadowMaps_[i].memory, nullptr);
    cubeShadowMaps_[i] = {};
  }
  createCubeShadowResources();

  // Update descriptor sets with new shadow map views
  for (size_t i = 0; i < descriptorSets_.size(); i++) {
    std::array<VkDescriptorImageInfo, MAX_SHADOW_LIGHTS> shadowImageInfos{};
    for (int s = 0; s < MAX_SHADOW_LIGHTS; s++) {
      shadowImageInfos[s].sampler = shadowSampler_;
      shadowImageInfos[s].imageView = shadowMaps_[s].imageView;
      shadowImageInfos[s].imageLayout =
          VK_IMAGE_LAYOUT_DEPTH_STENCIL_READ_ONLY_OPTIMAL;
    }

    std::array<VkDescriptorImageInfo, MAX_POINT_SHADOW_LIGHTS> cubeImageInfos{};
    for (int s = 0; s < MAX_POINT_SHADOW_LIGHTS; s++) {
      cubeImageInfos[s].sampler = shadowSampler_;
      cubeImageInfos[s].imageView = cubeShadowMaps_[s].cubemapView;
      cubeImageInfos[s].imageLayout =
          VK_IMAGE_LAYOUT_DEPTH_STENCIL_READ_ONLY_OPTIMAL;
    }

    std::array<VkWriteDescriptorSet, 2> writes{};
    writes[0].sType = VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET;
    writes[0].dstSet = descriptorSets_[i];
    writes[0].dstBinding = 3;
    writes[0].dstArrayElement = 0;
    writes[0].descriptorType = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
    writes[0].descriptorCount = MAX_SHADOW_LIGHTS;
    writes[0].pImageInfo = shadowImageInfos.data();

    writes[1].sType = VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET;
    writes[1].dstSet = descriptorSets_[i];
    writes[1].dstBinding = 5;
    writes[1].dstArrayElement = 0;
    writes[1].descriptorType = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
    writes[1].descriptorCount = MAX_POINT_SHADOW_LIGHTS;
    writes[1].pImageInfo = cubeImageInfos.data();

    vkUpdateDescriptorSets(device_, static_cast<uint32_t>(writes.size()),
                           writes.data(), 0, nullptr);
  }
}

void VulkanRenderer::setShadowBias(float bias) {
  shadowData_.shadowBias = bias;
}

void VulkanRenderer::setPointShadowBias(float bias) {
  pointShadowData_.pointShadowBias = bias;
}

void VulkanRenderer::setShadowBounds(float extent) {
  shadowOrthoExtent_ = extent;
}

glm::mat4 VulkanRenderer::computeDirectionalLightMatrix(int lightIndex) const {
  glm::vec3 lightDir = glm::vec3(lightData_.lights[lightIndex].direction);
  if (glm::length(lightDir) < 0.001f)
    lightDir = glm::vec3(0.0f, -1.0f, 0.0f);
  lightDir = glm::normalize(lightDir);

  float aspect = static_cast<float>(swapchainExtent_.width) /
                 static_cast<float>(swapchainExtent_.height);
  float shadowFar = shadowOrthoExtent_;
  float nearPlane = 0.1f;

  // Frustum center: midpoint along the camera view direction
  glm::vec3 viewDir = glm::normalize(cameraTarget_ - cameraEye_);
  glm::vec3 center = cameraEye_ + viewDir * ((nearPlane + shadowFar) * 0.5f);

  // Bounding sphere radius (analytical, constant for constant camera params)
  float halfFovTan = glm::tan(glm::radians(cameraFov_) * 0.5f);
  float hFar = shadowFar * halfFovTan;
  float wFar = hFar * aspect;
  float zHalf = (shadowFar - nearPlane) * 0.5f;
  float radius = glm::sqrt(wFar * wFar + hFar * hFar + zHalf * zHalf);

  // Quantize radius to texel boundary
  float texelsPerUnit = static_cast<float>(shadowMapSize_) / (2.0f * radius);
  radius =
      static_cast<float>(shadowMapSize_) / (2.0f * glm::floor(texelsPerUnit));

  // Up vector fallback when direction is near-vertical
  glm::vec3 up = glm::vec3(0.0f, 1.0f, 0.0f);
  if (glm::abs(glm::dot(lightDir, up)) > 0.99f)
    up = glm::vec3(0.0f, 0.0f, 1.0f);

  // Build a stable light-space coordinate frame from the constant light
  // direction. These vectors are the same every frame (no numerical jitter).
  glm::vec3 lightRight = glm::normalize(glm::cross(lightDir, up));
  glm::vec3 lightUp = glm::cross(lightRight, lightDir);

  // Snap center to texel grid in light space BEFORE building the matrix.
  float texelSize = (2.0f * radius) / static_cast<float>(shadowMapSize_);
  float cx = glm::dot(center, lightRight);
  float cy = glm::dot(center, lightUp);
  float cz = glm::dot(center, lightDir);
  cx = glm::floor(cx / texelSize) * texelSize;
  cy = glm::floor(cy / texelSize) * texelSize;
  // cz is NOT snapped — depth axis doesn't affect the texel grid

  // Build view matrix directly from our pre-computed axes.
  // Avoids glm::lookAt which internally re-normalizes vectors and can
  // introduce sub-texel floating-point jitter that defeats the snap.
  float zTranslation = cz - shadowOrthoExtent_;
  glm::mat4 lightView(1.0f);
  lightView[0][0] = lightRight.x;
  lightView[1][0] = lightRight.y;
  lightView[2][0] = lightRight.z;
  lightView[3][0] = -cx;
  lightView[0][1] = lightUp.x;
  lightView[1][1] = lightUp.y;
  lightView[2][1] = lightUp.z;
  lightView[3][1] = -cy;
  lightView[0][2] = -lightDir.x;
  lightView[1][2] = -lightDir.y;
  lightView[2][2] = -lightDir.z;
  lightView[3][2] = zTranslation;

  // Fixed Z range covers all shadow casters
  float zNear = 0.1f;
  float zFar = shadowOrthoExtent_ * 4.0f;

  glm::mat4 lightProj =
      glm::ortho(-radius, radius, -radius, radius, zNear, zFar);
  lightProj[1][1] *= -1; // Vulkan Y-flip

  return lightProj * lightView;
}

glm::mat4 VulkanRenderer::computeSpotLightMatrix(int lightIndex) const {
  const GpuLight &light = lightData_.lights[lightIndex];
  glm::vec3 pos = glm::vec3(light.position);
  glm::vec3 dir = glm::normalize(glm::vec3(light.direction));

  glm::vec3 up = glm::vec3(0.0f, 1.0f, 0.0f);
  if (glm::abs(glm::dot(dir, up)) > 0.99f)
    up = glm::vec3(0.0f, 0.0f, 1.0f);

  glm::mat4 lightView = glm::lookAt(pos, pos + dir, up);
  float fov = glm::acos(glm::clamp(light.outerCone, -1.0f, 1.0f)) * 2.0f;
  float farPlane = light.radius > 0.0f ? light.radius : 50.0f;
  glm::mat4 lightProj = glm::perspective(fov, 1.0f, 0.1f, farPlane);
  lightProj[1][1] *= -1; // Vulkan Y-flip

  return lightProj * lightView;
}

void VulkanRenderer::updateShadowData(uint32_t currentImage) {
  int shadowCount = 0;
  shadowData_.shadowLightIndices = glm::ivec4(-1);

  for (int i = 0; i < MAX_LIGHTS && shadowCount < MAX_SHADOW_LIGHTS; i++) {
    if (!castShadowFlags_[i])
      continue;
    if (lightData_.lights[i].color.w <= 0.0f)
      continue;

    if (lightData_.lights[i].type == LIGHT_DIRECTIONAL) {
      shadowData_.lightSpaceMatrices[shadowCount] =
          computeDirectionalLightMatrix(i);
    } else if (lightData_.lights[i].type == LIGHT_SPOT) {
      shadowData_.lightSpaceMatrices[shadowCount] = computeSpotLightMatrix(i);
    } else {
      // Point lights — skip for now (Phase 3)
      continue;
    }

    shadowData_.shadowLightIndices[shadowCount] = i;
    shadowCount++;
  }

  shadowData_.numShadowLights = shadowCount;

  memcpy(shadowBuffersMapped_[currentImage], &shadowData_, sizeof(shadowData_));
}

void VulkanRenderer::recordShadowPass(VkCommandBuffer cmd) {
  if (shadowData_.numShadowLights == 0)
    return;

  VkViewport viewport{};
  viewport.width = static_cast<float>(shadowMapSize_);
  viewport.height = static_cast<float>(shadowMapSize_);
  viewport.minDepth = 0.0f;
  viewport.maxDepth = 1.0f;

  VkRect2D scissor{};
  scissor.extent = {shadowMapSize_, shadowMapSize_};

  VkClearValue clearValue{};
  clearValue.depthStencil = {1.0f, 0};

  VkBuffer vertexBuffers[] = {vertexBuffer_};
  VkDeviceSize vbOffsets[] = {0};

  for (int s = 0; s < shadowData_.numShadowLights; s++) {
    VkRenderPassBeginInfo rpInfo{};
    rpInfo.sType = VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO;
    rpInfo.renderPass = shadowRenderPass_;
    rpInfo.framebuffer = shadowMaps_[s].framebuffer;
    rpInfo.renderArea.extent = {shadowMapSize_, shadowMapSize_};
    rpInfo.clearValueCount = 1;
    rpInfo.pClearValues = &clearValue;

    vkCmdBeginRenderPass(cmd, &rpInfo, VK_SUBPASS_CONTENTS_INLINE);
    vkCmdBindPipeline(cmd, VK_PIPELINE_BIND_POINT_GRAPHICS, shadowPipeline_);
    vkCmdSetViewport(cmd, 0, 1, &viewport);
    vkCmdSetScissor(cmd, 0, 1, &scissor);
    vkCmdBindVertexBuffers(cmd, 0, 1, vertexBuffers, vbOffsets);
    vkCmdBindIndexBuffer(cmd, indexBuffer_, 0, VK_INDEX_TYPE_UINT32);
    vkCmdBindDescriptorSets(cmd, VK_PIPELINE_BIND_POINT_GRAPHICS,
                            shadowPipelineLayout_, 0, 1,
                            &descriptorSets_[currentFrame_], 0, nullptr);

    for (size_t i = 0; i < entities_.size(); i++) {
      const auto &ent = entities_[i];
      if (!ent.active)
        continue;

      const MeshData &mesh = meshes_[ent.meshId];

      ShadowPushConstants pc{};
      pc.lightViewProj = shadowData_.lightSpaceMatrices[s];
      pc.model = ent.transform;
      pc.boneCount = 0;
      pc.boneOffset = 0;
      auto bit = entityBoneOffset_.find(static_cast<int>(i));
      if (bit != entityBoneOffset_.end() && ent.animatorIndex >= 0) {
        const auto &animator = animators_[ent.animatorIndex];
        pc.boneCount = static_cast<int>(
            skeletons_[animator.skeletonIndex].joints.size());
        pc.boneOffset = bit->second;
      }
      vkCmdPushConstants(cmd, shadowPipelineLayout_, VK_SHADER_STAGE_VERTEX_BIT,
                         0, sizeof(ShadowPushConstants), &pc);

      vkCmdDrawIndexed(cmd, mesh.indexCount, 1, mesh.indexOffset,
                       mesh.vertexOffset, 0);
    }

    vkCmdEndRenderPass(cmd);
  }
}

// ---------------------------------------------------------------------------
// Point light cubemap shadows
// ---------------------------------------------------------------------------

void VulkanRenderer::updatePointShadowData(uint32_t currentImage) {
  int count = 0;
  pointShadowData_.pointShadowLightIndices = glm::ivec4(-1);

  for (int i = 0; i < MAX_LIGHTS && count < MAX_POINT_SHADOW_LIGHTS; i++) {
    if (!castShadowFlags_[i])
      continue;
    if (lightData_.lights[i].color.w <= 0.0f)
      continue;
    if (lightData_.lights[i].type != LIGHT_POINT)
      continue;

    float farPlane = lightData_.lights[i].radius > 0.0f
                         ? lightData_.lights[i].radius
                         : 50.0f;
    pointShadowData_.pointLightPositions[count] =
        glm::vec4(glm::vec3(lightData_.lights[i].position), farPlane);
    pointShadowData_.pointShadowLightIndices[count] = i;
    count++;
  }

  pointShadowData_.numPointShadowLights = count;

  memcpy(pointShadowBuffersMapped_[currentImage], &pointShadowData_,
         sizeof(pointShadowData_));
}

void VulkanRenderer::recordPointShadowPass(VkCommandBuffer cmd) {
  if (pointShadowData_.numPointShadowLights == 0)
    return;

  VkViewport viewport{};
  viewport.width = static_cast<float>(shadowMapSize_);
  viewport.height = static_cast<float>(shadowMapSize_);
  viewport.minDepth = 0.0f;
  viewport.maxDepth = 1.0f;

  VkRect2D scissor{};
  scissor.extent = {shadowMapSize_, shadowMapSize_};

  VkClearValue clearValue{};
  clearValue.depthStencil = {1.0f, 0};

  // 6 face directions: +X, -X, +Y, -Y, +Z, -Z
  static const glm::vec3 faceTargets[6] = {{1, 0, 0},  {-1, 0, 0}, {0, 1, 0},
                                           {0, -1, 0}, {0, 0, 1},  {0, 0, -1}};
  static const glm::vec3 faceUps[6] = {{0, -1, 0}, {0, -1, 0}, {0, 0, 1},
                                       {0, 0, -1}, {0, -1, 0}, {0, -1, 0}};

  for (int p = 0; p < pointShadowData_.numPointShadowLights; p++) {
    glm::vec3 lightPos = glm::vec3(pointShadowData_.pointLightPositions[p]);
    float farPlane = pointShadowData_.pointLightPositions[p].w;
    glm::mat4 proj =
        glm::perspective(glm::radians(90.0f), 1.0f, 0.1f, farPlane);
    proj[1][1] *= -1; // Vulkan Y-flip

    for (int face = 0; face < 6; face++) {
      glm::mat4 view =
          glm::lookAt(lightPos, lightPos + faceTargets[face], faceUps[face]);
      glm::mat4 lightViewProj = proj * view;

      VkRenderPassBeginInfo rpInfo{};
      rpInfo.sType = VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO;
      rpInfo.renderPass = shadowRenderPass_;
      rpInfo.framebuffer = cubeShadowMaps_[p].framebuffers[face];
      rpInfo.renderArea.extent = {shadowMapSize_, shadowMapSize_};
      rpInfo.clearValueCount = 1;
      rpInfo.pClearValues = &clearValue;

      vkCmdBeginRenderPass(cmd, &rpInfo, VK_SUBPASS_CONTENTS_INLINE);
      vkCmdBindPipeline(cmd, VK_PIPELINE_BIND_POINT_GRAPHICS,
                        pointShadowPipeline_);
      vkCmdSetViewport(cmd, 0, 1, &viewport);
      vkCmdSetScissor(cmd, 0, 1, &scissor);

      VkBuffer vbs[] = {vertexBuffer_};
      VkDeviceSize vbOff[] = {0};
      vkCmdBindVertexBuffers(cmd, 0, 1, vbs, vbOff);
      vkCmdBindIndexBuffer(cmd, indexBuffer_, 0, VK_INDEX_TYPE_UINT32);
      vkCmdBindDescriptorSets(cmd, VK_PIPELINE_BIND_POINT_GRAPHICS,
                              pointShadowPipelineLayout_, 0, 1,
                              &descriptorSets_[currentFrame_], 0, nullptr);

      for (size_t e = 0; e < entities_.size(); e++) {
        const auto &ent = entities_[e];
        if (!ent.active)
          continue;

        const MeshData &mesh = meshes_[ent.meshId];

        PointShadowPushConstants pc{};
        pc.lightViewProj = lightViewProj;
        pc.model = ent.transform;
        pc.lightPosAndFar = glm::vec4(lightPos, farPlane);
        pc.boneCount = 0;
        pc.boneOffset = 0;
        auto bit = entityBoneOffset_.find(static_cast<int>(e));
        if (bit != entityBoneOffset_.end() && ent.animatorIndex >= 0) {
          const auto &animator = animators_[ent.animatorIndex];
          pc.boneCount = static_cast<int>(
              skeletons_[animator.skeletonIndex].joints.size());
          pc.boneOffset = bit->second;
        }
        vkCmdPushConstants(cmd, pointShadowPipelineLayout_,
                           VK_SHADER_STAGE_VERTEX_BIT |
                               VK_SHADER_STAGE_FRAGMENT_BIT,
                           0, sizeof(PointShadowPushConstants), &pc);

        vkCmdDrawIndexed(cmd, mesh.indexCount, 1, mesh.indexOffset,
                         mesh.vertexOffset, 0);
      }

      vkCmdEndRenderPass(cmd);
    }
  }
}

// ---------------------------------------------------------------------------
// Debug overlay public API
// ---------------------------------------------------------------------------

void VulkanRenderer::setDebugOverlay(bool enabled) {
  debugOverlayEnabled_ = enabled;
}

int VulkanRenderer::getActiveEntityCount() const {
  int count = 0;
  for (const auto &ent : entities_) {
    if (ent.active)
      count++;
  }
  return count;
}
