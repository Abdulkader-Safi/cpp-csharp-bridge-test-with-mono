#include "renderer.h"

#include <cstring>
#include <iostream>

#include <glm/gtc/matrix_transform.hpp>

// ---------------------------------------------------------------------------
// Entity pool allocator
// ---------------------------------------------------------------------------

int VulkanRenderer::allocateEntity(std::vector<EntityData> &pool,
                                   std::vector<int> &freeSlots, int meshId) {
  if (meshId < 0 || meshId >= static_cast<int>(meshes_.size())) {
    std::cerr << "Invalid mesh ID: " << meshId << std::endl;
    return -1;
  }

  EntityData ent{};
  ent.meshId = meshId;
  ent.transform = glm::mat4(1.0f);
  ent.active = true;

  int entityId;
  if (!freeSlots.empty()) {
    entityId = freeSlots.back();
    freeSlots.pop_back();
    pool[entityId] = ent;
  } else {
    entityId = static_cast<int>(pool.size());
    pool.push_back(ent);
  }

  return entityId;
}

int VulkanRenderer::createEntity(int meshId) {
  return allocateEntity(entities_, freeEntitySlots_, meshId);
}

void VulkanRenderer::setEntityTransform(int entityId, const float *mat4x4) {
  if (entityId < 0 || entityId >= static_cast<int>(entities_.size()) ||
      !entities_[entityId].active) {
    return;
  }
  memcpy(&entities_[entityId].transform, mat4x4, sizeof(float) * 16);
}

void VulkanRenderer::removeEntity(int entityId) {
  if (entityId < 0 || entityId >= static_cast<int>(entities_.size()))
    return;
  entities_[entityId].active = false;
  freeEntitySlots_.push_back(entityId);
}

// ---------------------------------------------------------------------------
// Debug wireframe entity API
// ---------------------------------------------------------------------------

int VulkanRenderer::createDebugEntity(int meshId) {
  return allocateEntity(debugEntities_, freeDebugEntitySlots_, meshId);
}

void VulkanRenderer::setDebugEntityTransform(int entityId,
                                             const float *mat4x4) {
  if (entityId < 0 || entityId >= static_cast<int>(debugEntities_.size()) ||
      !debugEntities_[entityId].active) {
    return;
  }
  memcpy(&debugEntities_[entityId].transform, mat4x4, sizeof(float) * 16);
}

void VulkanRenderer::removeDebugEntity(int entityId) {
  if (entityId < 0 || entityId >= static_cast<int>(debugEntities_.size()))
    return;
  debugEntities_[entityId].active = false;
  freeDebugEntitySlots_.push_back(entityId);
}

void VulkanRenderer::clearDebugEntities() {
  debugEntities_.clear();
  freeDebugEntitySlots_.clear();
}

// ---------------------------------------------------------------------------
// Legacy API (backward compat shims)
// ---------------------------------------------------------------------------

bool VulkanRenderer::loadModel(const char *path) {
  int meshId = loadMesh(path);
  if (meshId < 0)
    return false;

  legacyMeshId_ = meshId;
  legacyEntityId_ = createEntity(meshId);
  return legacyEntityId_ >= 0;
}

void VulkanRenderer::setRotation(float rx, float ry, float rz) {
  rotX_ = rx;
  rotY_ = ry;
  rotZ_ = rz;

  if (legacyEntityId_ >= 0) {
    glm::mat4 model(1.0f);
    model =
        glm::rotate(model, glm::radians(rotX_), glm::vec3(1.0f, 0.0f, 0.0f));
    model =
        glm::rotate(model, glm::radians(rotY_), glm::vec3(0.0f, 1.0f, 0.0f));
    model =
        glm::rotate(model, glm::radians(rotZ_), glm::vec3(0.0f, 0.0f, 1.0f));
    setEntityTransform(legacyEntityId_, &model[0][0]);
  }
}
