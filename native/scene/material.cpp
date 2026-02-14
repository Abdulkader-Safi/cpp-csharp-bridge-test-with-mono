#define STB_IMAGE_IMPLEMENTATION
#include "vendor/stb_image.h"

#include "renderer.h"

#include <cstring>
#include <fstream>
#include <iostream>
#include <stdexcept>

static void checkVk(VkResult result, const char *msg) {
  if (result != VK_SUCCESS) {
    throw std::runtime_error(std::string(msg) + " (VkResult " +
                             std::to_string(result) + ")");
  }
}

// ---------------------------------------------------------------------------
// Material descriptor set layout & pool
// ---------------------------------------------------------------------------

void VulkanRenderer::createMaterialDescriptorSetLayout() {
  VkDescriptorSetLayoutBinding samplerBinding{};
  samplerBinding.binding = 0;
  samplerBinding.descriptorType = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
  samplerBinding.descriptorCount = 1;
  samplerBinding.stageFlags = VK_SHADER_STAGE_FRAGMENT_BIT;

  VkDescriptorSetLayoutCreateInfo layoutInfo{};
  layoutInfo.sType = VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO;
  layoutInfo.bindingCount = 1;
  layoutInfo.pBindings = &samplerBinding;

  checkVk(vkCreateDescriptorSetLayout(device_, &layoutInfo, nullptr,
                                      &materialDescriptorSetLayout_),
          "Failed to create material descriptor set layout");
}

void VulkanRenderer::createMaterialDescriptorPool() {
  VkDescriptorPoolSize poolSize{};
  poolSize.type = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
  poolSize.descriptorCount = static_cast<uint32_t>(MAX_MATERIALS);

  VkDescriptorPoolCreateInfo poolInfo{};
  poolInfo.sType = VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO;
  poolInfo.poolSizeCount = 1;
  poolInfo.pPoolSizes = &poolSize;
  poolInfo.maxSets = static_cast<uint32_t>(MAX_MATERIALS);
  poolInfo.flags = VK_DESCRIPTOR_POOL_CREATE_FREE_DESCRIPTOR_SET_BIT;

  checkVk(vkCreateDescriptorPool(device_, &poolInfo, nullptr,
                                 &materialDescriptorPool_),
          "Failed to create material descriptor pool");
}

// ---------------------------------------------------------------------------
// Texture sampler
// ---------------------------------------------------------------------------

void VulkanRenderer::createTextureSampler() {
  VkSamplerCreateInfo samplerInfo{};
  samplerInfo.sType = VK_STRUCTURE_TYPE_SAMPLER_CREATE_INFO;
  samplerInfo.magFilter = VK_FILTER_LINEAR;
  samplerInfo.minFilter = VK_FILTER_LINEAR;
  samplerInfo.addressModeU = VK_SAMPLER_ADDRESS_MODE_REPEAT;
  samplerInfo.addressModeV = VK_SAMPLER_ADDRESS_MODE_REPEAT;
  samplerInfo.addressModeW = VK_SAMPLER_ADDRESS_MODE_REPEAT;
  samplerInfo.anisotropyEnable = VK_FALSE;
  samplerInfo.maxAnisotropy = 1.0f;
  samplerInfo.borderColor = VK_BORDER_COLOR_INT_OPAQUE_BLACK;
  samplerInfo.unnormalizedCoordinates = VK_FALSE;
  samplerInfo.compareEnable = VK_FALSE;
  samplerInfo.mipmapMode = VK_SAMPLER_MIPMAP_MODE_LINEAR;

  checkVk(vkCreateSampler(device_, &samplerInfo, nullptr, &textureSampler_),
          "Failed to create texture sampler");
}

// ---------------------------------------------------------------------------
// Default texture (1x1 white)
// ---------------------------------------------------------------------------

void VulkanRenderer::createDefaultTexture() {
  // 1x1 white RGBA pixel
  uint8_t pixel[] = {255, 255, 255, 255};

  createImage(1, 1, VK_FORMAT_R8G8B8A8_SRGB, VK_IMAGE_TILING_OPTIMAL,
              VK_IMAGE_USAGE_TRANSFER_DST_BIT | VK_IMAGE_USAGE_SAMPLED_BIT,
              VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT, defaultTextureImage_,
              defaultTextureMemory_);

  // Upload via staging buffer
  VkBuffer stagingBuffer;
  VkDeviceMemory stagingMemory;
  createBuffer(4, VK_BUFFER_USAGE_TRANSFER_SRC_BIT,
               VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT |
                   VK_MEMORY_PROPERTY_HOST_COHERENT_BIT,
               stagingBuffer, stagingMemory);

  void *data;
  vkMapMemory(device_, stagingMemory, 0, 4, 0, &data);
  memcpy(data, pixel, 4);
  vkUnmapMemory(device_, stagingMemory);

  transitionImageLayout(defaultTextureImage_, VK_IMAGE_LAYOUT_UNDEFINED,
                        VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL);
  copyBufferToImage(stagingBuffer, defaultTextureImage_, 1, 1);
  transitionImageLayout(defaultTextureImage_,
                        VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                        VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);

  vkDestroyBuffer(device_, stagingBuffer, nullptr);
  vkFreeMemory(device_, stagingMemory, nullptr);

  defaultTextureView_ = createImageView(
      defaultTextureImage_, VK_FORMAT_R8G8B8A8_SRGB, VK_IMAGE_ASPECT_COLOR_BIT);
}

// ---------------------------------------------------------------------------
// Material creation
// ---------------------------------------------------------------------------

int VulkanRenderer::createMaterial(VkImageView textureView) {
  VkDescriptorSetAllocateInfo allocInfo{};
  allocInfo.sType = VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO;
  allocInfo.descriptorPool = materialDescriptorPool_;
  allocInfo.descriptorSetCount = 1;
  allocInfo.pSetLayouts = &materialDescriptorSetLayout_;

  MaterialData mat{};
  mat.textureView = textureView;
  mat.ownsTexture =
      false; // caller manages texture lifetime unless loaded from file

  checkVk(vkAllocateDescriptorSets(device_, &allocInfo, &mat.descriptorSet),
          "Failed to allocate material descriptor set");

  VkDescriptorImageInfo imageInfo{};
  imageInfo.imageLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
  imageInfo.imageView = textureView;
  imageInfo.sampler = textureSampler_;

  VkWriteDescriptorSet write{};
  write.sType = VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET;
  write.dstSet = mat.descriptorSet;
  write.dstBinding = 0;
  write.dstArrayElement = 0;
  write.descriptorType = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
  write.descriptorCount = 1;
  write.pImageInfo = &imageInfo;

  vkUpdateDescriptorSets(device_, 1, &write, 0, nullptr);

  int materialId = static_cast<int>(materials_.size());
  materials_.push_back(mat);
  return materialId;
}

// ---------------------------------------------------------------------------
// Texture loading from memory
// ---------------------------------------------------------------------------

int VulkanRenderer::loadTextureFromMemory(const uint8_t *data, size_t size) {
  int texWidth, texHeight, texChannels;
  stbi_uc *pixels =
      stbi_load_from_memory(data, static_cast<int>(size), &texWidth, &texHeight,
                            &texChannels, STBI_rgb_alpha);
  if (!pixels) {
    std::cerr << "Warning: Failed to decode texture, using default material"
              << std::endl;
    return defaultMaterialId_;
  }

  VkDeviceSize imageSize = static_cast<VkDeviceSize>(texWidth) * texHeight * 4;

  // Staging buffer
  VkBuffer stagingBuffer;
  VkDeviceMemory stagingMemory;
  createBuffer(imageSize, VK_BUFFER_USAGE_TRANSFER_SRC_BIT,
               VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT |
                   VK_MEMORY_PROPERTY_HOST_COHERENT_BIT,
               stagingBuffer, stagingMemory);

  void *mapped;
  vkMapMemory(device_, stagingMemory, 0, imageSize, 0, &mapped);
  memcpy(mapped, pixels, static_cast<size_t>(imageSize));
  vkUnmapMemory(device_, stagingMemory);

  stbi_image_free(pixels);

  // Create VkImage
  VkImage textureImage;
  VkDeviceMemory textureMemory;
  createImage(static_cast<uint32_t>(texWidth), static_cast<uint32_t>(texHeight),
              VK_FORMAT_R8G8B8A8_SRGB, VK_IMAGE_TILING_OPTIMAL,
              VK_IMAGE_USAGE_TRANSFER_DST_BIT | VK_IMAGE_USAGE_SAMPLED_BIT,
              VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT, textureImage, textureMemory);

  transitionImageLayout(textureImage, VK_IMAGE_LAYOUT_UNDEFINED,
                        VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL);
  copyBufferToImage(stagingBuffer, textureImage,
                    static_cast<uint32_t>(texWidth),
                    static_cast<uint32_t>(texHeight));
  transitionImageLayout(textureImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                        VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);

  vkDestroyBuffer(device_, stagingBuffer, nullptr);
  vkFreeMemory(device_, stagingMemory, nullptr);

  VkImageView textureView = createImageView(
      textureImage, VK_FORMAT_R8G8B8A8_SRGB, VK_IMAGE_ASPECT_COLOR_BIT);

  int materialId = createMaterial(textureView);
  materials_[materialId].textureImage = textureImage;
  materials_[materialId].textureMemory = textureMemory;
  materials_[materialId].ownsTexture = true;

  std::cout << "Loaded texture: " << texWidth << "x" << texHeight
            << " (material " << materialId << ")" << std::endl;
  return materialId;
}

// ---------------------------------------------------------------------------
// Material cleanup
// ---------------------------------------------------------------------------

void VulkanRenderer::cleanupMaterialResources() {
  for (auto &mat : materials_) {
    if (mat.ownsTexture) {
      if (mat.textureView)
        vkDestroyImageView(device_, mat.textureView, nullptr);
      if (mat.textureImage)
        vkDestroyImage(device_, mat.textureImage, nullptr);
      if (mat.textureMemory)
        vkFreeMemory(device_, mat.textureMemory, nullptr);
    }
  }
  materials_.clear();

  if (defaultTextureView_)
    vkDestroyImageView(device_, defaultTextureView_, nullptr);
  defaultTextureView_ = VK_NULL_HANDLE;
  if (defaultTextureImage_)
    vkDestroyImage(device_, defaultTextureImage_, nullptr);
  defaultTextureImage_ = VK_NULL_HANDLE;
  if (defaultTextureMemory_)
    vkFreeMemory(device_, defaultTextureMemory_, nullptr);
  defaultTextureMemory_ = VK_NULL_HANDLE;

  if (materialDescriptorPool_)
    vkDestroyDescriptorPool(device_, materialDescriptorPool_, nullptr);
  materialDescriptorPool_ = VK_NULL_HANDLE;
  if (materialDescriptorSetLayout_)
    vkDestroyDescriptorSetLayout(device_, materialDescriptorSetLayout_,
                                 nullptr);
  materialDescriptorSetLayout_ = VK_NULL_HANDLE;
  if (textureSampler_)
    vkDestroySampler(device_, textureSampler_, nullptr);
  textureSampler_ = VK_NULL_HANDLE;
}
