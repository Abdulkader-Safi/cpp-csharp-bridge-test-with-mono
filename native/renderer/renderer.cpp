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
    createFramebuffers();
    createUniformBuffers();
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
                              float radius, float innerCone, float outerCone) {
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

  recalcNumLights();
}

void VulkanRenderer::clearLight(int index) {
  if (index < 0 || index >= MAX_LIGHTS)
    return;

  lightData_.lights[index] = GpuLight{};
  recalcNumLights();
}

void VulkanRenderer::setAmbientIntensity(float intensity) {
  lightData_.ambientIntensity = intensity;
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
