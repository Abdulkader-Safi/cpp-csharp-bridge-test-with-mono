#pragma once

#include <stdexcept>
#include <string>
#include <vulkan/vulkan.h>

inline void checkVk(VkResult result, const char *msg) {
  if (result != VK_SUCCESS) {
    throw std::runtime_error(std::string(msg) + " (VkResult " +
                             std::to_string(result) + ")");
  }
}
