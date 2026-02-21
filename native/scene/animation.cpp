#include "renderer.h"

#include <glm/gtx/quaternion.hpp>

#include <algorithm>
#include <cstring>
#include <iostream>

// ---------------------------------------------------------------------------
// Bone SSBO management
// ---------------------------------------------------------------------------

void VulkanRenderer::createBoneSSBOs() {
  VkDeviceSize bufferSize =
      sizeof(glm::mat4) * MAX_SKINNED_ENTITIES * MAX_BONES;

  boneSSBOs_.resize(MAX_FRAMES_IN_FLIGHT);
  boneSSBOMemory_.resize(MAX_FRAMES_IN_FLIGHT);
  boneSSBOMapped_.resize(MAX_FRAMES_IN_FLIGHT);

  for (int i = 0; i < MAX_FRAMES_IN_FLIGHT; i++) {
    createBuffer(bufferSize,
                 VK_BUFFER_USAGE_STORAGE_BUFFER_BIT,
                 VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT |
                     VK_MEMORY_PROPERTY_HOST_COHERENT_BIT,
                 boneSSBOs_[i], boneSSBOMemory_[i]);
    vkMapMemory(device_, boneSSBOMemory_[i], 0, bufferSize, 0,
                &boneSSBOMapped_[i]);

    // Initialize all bone matrices to identity
    auto *matrices = static_cast<glm::mat4 *>(boneSSBOMapped_[i]);
    for (int j = 0; j < MAX_SKINNED_ENTITIES * MAX_BONES; j++) {
      matrices[j] = glm::mat4(1.0f);
    }
  }
}

void VulkanRenderer::cleanupBoneSSBOs() {
  for (int i = 0; i < MAX_FRAMES_IN_FLIGHT; i++) {
    if (i < static_cast<int>(boneSSBOs_.size()) && boneSSBOs_[i]) {
      vkUnmapMemory(device_, boneSSBOMemory_[i]);
      vkDestroyBuffer(device_, boneSSBOs_[i], nullptr);
      vkFreeMemory(device_, boneSSBOMemory_[i], nullptr);
    }
  }
  boneSSBOs_.clear();
  boneSSBOMemory_.clear();
  boneSSBOMapped_.clear();
}

// ---------------------------------------------------------------------------
// Animator lifecycle
// ---------------------------------------------------------------------------

int VulkanRenderer::createAnimator(int entityId) {
  if (entityId < 0 || entityId >= static_cast<int>(entities_.size()))
    return -1;

  const auto &ent = entities_[entityId];
  if (!ent.active)
    return -1;

  int skelIdx = meshes_[ent.meshId].skeletonIndex;
  if (skelIdx < 0)
    return -1;

  const auto &skeleton = skeletons_[skelIdx];
  int jointCount = static_cast<int>(skeleton.joints.size());

  AnimatorState state;
  state.skeletonIndex = skelIdx;
  state.entityIndex = entityId;
  state.active = true;
  state.localTransforms.resize(jointCount, glm::mat4(1.0f));
  state.finalMatrices.resize(jointCount, glm::mat4(1.0f));

  int handle;
  if (!freeAnimatorSlots_.empty()) {
    handle = freeAnimatorSlots_.back();
    freeAnimatorSlots_.pop_back();
    animators_[handle] = std::move(state);
  } else {
    handle = static_cast<int>(animators_.size());
    animators_.push_back(std::move(state));
  }

  entities_[entityId].animatorIndex = handle;

  // Auto-select first animation if available
  if (!skeleton.clips.empty()) {
    animators_[handle].currentClip = 0;
  }

  return handle;
}

void VulkanRenderer::destroyAnimator(int handle) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  if (!animators_[handle].active)
    return;

  int entityIdx = animators_[handle].entityIndex;
  if (entityIdx >= 0 && entityIdx < static_cast<int>(entities_.size())) {
    entities_[entityIdx].animatorIndex = -1;
  }

  animators_[handle].active = false;
  animators_[handle].localTransforms.clear();
  animators_[handle].finalMatrices.clear();
  freeAnimatorSlots_.push_back(handle);
}

// ---------------------------------------------------------------------------
// Animation playback control
// ---------------------------------------------------------------------------

void VulkanRenderer::setAnimation(int handle, const char *name) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  auto &animator = animators_[handle];
  if (!animator.active)
    return;

  const auto &skeleton = skeletons_[animator.skeletonIndex];
  for (size_t i = 0; i < skeleton.clips.size(); i++) {
    if (skeleton.clips[i].name == name) {
      animator.currentClip = static_cast<int>(i);
      animator.currentTime = 0.0f;
      return;
    }
  }
  std::cerr << "Animation not found: " << name << std::endl;
}

int VulkanRenderer::getAnimationCount(int meshId) {
  if (meshId < 0 || meshId >= static_cast<int>(meshes_.size()))
    return 0;
  int skelIdx = meshes_[meshId].skeletonIndex;
  if (skelIdx < 0)
    return 0;
  return static_cast<int>(skeletons_[skelIdx].clips.size());
}

const char *VulkanRenderer::getAnimationName(int meshId, int index) {
  if (meshId < 0 || meshId >= static_cast<int>(meshes_.size()))
    return "";
  int skelIdx = meshes_[meshId].skeletonIndex;
  if (skelIdx < 0)
    return "";
  const auto &clips = skeletons_[skelIdx].clips;
  if (index < 0 || index >= static_cast<int>(clips.size()))
    return "";
  return clips[index].name.c_str();
}

float VulkanRenderer::getAnimationDuration(int handle) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return 0.0f;
  const auto &a = animators_[handle];
  if (!a.active || a.skeletonIndex < 0)
    return 0.0f;
  const auto &clips = skeletons_[a.skeletonIndex].clips;
  if (a.currentClip < 0 || a.currentClip >= static_cast<int>(clips.size()))
    return 0.0f;
  return clips[a.currentClip].duration;
}

float VulkanRenderer::getAnimationTime(int handle) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return 0.0f;
  return animators_[handle].currentTime;
}

void VulkanRenderer::setAnimationTime(int handle, float time) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  animators_[handle].currentTime = time;
}

void VulkanRenderer::setAnimationSpeed(int handle, float speed) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  animators_[handle].speed = speed;
}

void VulkanRenderer::setAnimationLooping(int handle, bool loop) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  animators_[handle].loop = loop;
}

void VulkanRenderer::setAnimationPlaying(int handle, bool playing) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  animators_[handle].playing = playing;
}

// ---------------------------------------------------------------------------
// Animation sampling (keyframe interpolation)
// ---------------------------------------------------------------------------

void VulkanRenderer::sampleAnimation(AnimatorState &state,
                                     const SkeletonData &skeleton) {
  if (state.currentClip < 0 ||
      state.currentClip >= static_cast<int>(skeleton.clips.size()))
    return;

  const AnimationClip &clip = skeleton.clips[state.currentClip];
  int jointCount = static_cast<int>(skeleton.joints.size());

  // Start from rest pose
  std::vector<glm::vec3> translations(jointCount);
  std::vector<glm::quat> rotations(jointCount);
  std::vector<glm::vec3> scales(jointCount);
  for (int j = 0; j < jointCount; j++) {
    translations[j] = skeleton.joints[j].restTranslation;
    rotations[j] = skeleton.joints[j].restRotation;
    scales[j] = skeleton.joints[j].restScale;
  }

  float t = state.currentTime;

  for (const auto &channel : clip.channels) {
    if (channel.timestamps.empty())
      continue;

    int jIdx = channel.jointIndex;
    if (jIdx < 0 || jIdx >= jointCount)
      continue;

    // Clamp to keyframe range
    if (t <= channel.timestamps.front()) {
      if (channel.pathType == 0) { // translation
        translations[jIdx] =
            glm::vec3(channel.values[0], channel.values[1], channel.values[2]);
      } else if (channel.pathType == 1) { // rotation
        rotations[jIdx] = glm::quat(channel.values[3], channel.values[0],
                                    channel.values[1], channel.values[2]);
      } else { // scale
        scales[jIdx] =
            glm::vec3(channel.values[0], channel.values[1], channel.values[2]);
      }
      continue;
    }

    if (t >= channel.timestamps.back()) {
      size_t last;
      if (channel.pathType == 1) {
        last = (channel.values.size() / 4 - 1) * 4;
        rotations[jIdx] =
            glm::quat(channel.values[last + 3], channel.values[last],
                      channel.values[last + 1], channel.values[last + 2]);
      } else {
        last = (channel.values.size() / 3 - 1) * 3;
        glm::vec3 val(channel.values[last], channel.values[last + 1],
                      channel.values[last + 2]);
        if (channel.pathType == 0)
          translations[jIdx] = val;
        else
          scales[jIdx] = val;
      }
      continue;
    }

    // Binary search for keyframe interval
    auto it = std::upper_bound(channel.timestamps.begin(),
                               channel.timestamps.end(), t);
    int nextKey = static_cast<int>(it - channel.timestamps.begin());
    int prevKey = nextKey - 1;
    if (prevKey < 0)
      prevKey = 0;

    float t0 = channel.timestamps[prevKey];
    float t1 = channel.timestamps[nextKey];
    float factor = (t1 > t0) ? (t - t0) / (t1 - t0) : 0.0f;

    if (channel.interpolation == 0) // STEP
      factor = 0.0f;

    int components = (channel.pathType == 1) ? 4 : 3;

    if (channel.pathType == 1) { // rotation — slerp
      glm::quat q0(channel.values[prevKey * 4 + 3],
                    channel.values[prevKey * 4],
                    channel.values[prevKey * 4 + 1],
                    channel.values[prevKey * 4 + 2]);
      glm::quat q1(channel.values[nextKey * 4 + 3],
                    channel.values[nextKey * 4],
                    channel.values[nextKey * 4 + 1],
                    channel.values[nextKey * 4 + 2]);
      rotations[jIdx] = glm::slerp(q0, q1, factor);
    } else { // translation or scale — lerp
      glm::vec3 v0(channel.values[prevKey * 3],
                    channel.values[prevKey * 3 + 1],
                    channel.values[prevKey * 3 + 2]);
      glm::vec3 v1(channel.values[nextKey * 3],
                    channel.values[nextKey * 3 + 1],
                    channel.values[nextKey * 3 + 2]);
      glm::vec3 val = glm::mix(v0, v1, factor);
      if (channel.pathType == 0)
        translations[jIdx] = val;
      else
        scales[jIdx] = val;
    }
  }

  // Compose local transforms from T * R * S
  for (int j = 0; j < jointCount; j++) {
    glm::mat4 T = glm::translate(glm::mat4(1.0f), translations[j]);
    glm::mat4 R = glm::toMat4(rotations[j]);
    glm::mat4 S = glm::scale(glm::mat4(1.0f), scales[j]);
    state.localTransforms[j] = T * R * S;
  }
}

// ---------------------------------------------------------------------------
// Bone matrix computation (global transform * inverse bind matrix)
// ---------------------------------------------------------------------------

void VulkanRenderer::computeBoneMatrices(AnimatorState &state,
                                         const SkeletonData &skeleton) {
  int jointCount = static_cast<int>(skeleton.joints.size());
  std::vector<glm::mat4> globalTransforms(jointCount);

  for (int j = 0; j < jointCount; j++) {
    if (skeleton.joints[j].parentIndex >= 0) {
      globalTransforms[j] =
          globalTransforms[skeleton.joints[j].parentIndex] *
          state.localTransforms[j];
    } else {
      globalTransforms[j] = state.localTransforms[j];
    }

    state.finalMatrices[j] =
        globalTransforms[j] * skeleton.joints[j].inverseBindMatrix;
  }
}

// ---------------------------------------------------------------------------
// Per-frame animator update
// ---------------------------------------------------------------------------

void VulkanRenderer::updateAnimator(int handle, float dt) {
  if (handle < 0 || handle >= static_cast<int>(animators_.size()))
    return;
  auto &state = animators_[handle];
  if (!state.active || !state.playing)
    return;
  if (state.skeletonIndex < 0)
    return;

  const auto &skeleton = skeletons_[state.skeletonIndex];
  if (state.currentClip < 0 ||
      state.currentClip >= static_cast<int>(skeleton.clips.size()))
    return;

  float duration = skeleton.clips[state.currentClip].duration;

  state.currentTime += dt * state.speed;

  if (state.currentTime > duration) {
    if (state.loop) {
      while (state.currentTime > duration && duration > 0.0f)
        state.currentTime -= duration;
    } else {
      state.currentTime = duration;
      state.playing = false;
    }
  }

  sampleAnimation(state, skeleton);
  computeBoneMatrices(state, skeleton);
}

// ---------------------------------------------------------------------------
// Upload bone matrices to SSBO
// ---------------------------------------------------------------------------

void VulkanRenderer::updateBoneSSBO(uint32_t currentFrame) {
  entityBoneOffset_.clear();

  if (boneSSBOs_.empty() || !boneSSBOMapped_[currentFrame])
    return;

  auto *dst = static_cast<glm::mat4 *>(boneSSBOMapped_[currentFrame]);
  int offset = 0;

  for (size_t i = 0; i < entities_.size(); i++) {
    const auto &ent = entities_[i];
    if (!ent.active || ent.animatorIndex < 0)
      continue;

    const auto &animator = animators_[ent.animatorIndex];
    if (!animator.active || animator.skeletonIndex < 0)
      continue;

    int jointCount = static_cast<int>(animator.finalMatrices.size());
    if (offset + jointCount > MAX_SKINNED_ENTITIES * MAX_BONES)
      break; // SSBO full

    entityBoneOffset_[static_cast<int>(i)] = offset;
    memcpy(&dst[offset], animator.finalMatrices.data(),
           jointCount * sizeof(glm::mat4));
    offset += jointCount;
  }
}
