#define CGLTF_IMPLEMENTATION
#include "vendor/cgltf.h"

#include "renderer.h"

#include <cmath>
#include <cstring>
#include <fstream>
#include <iostream>
#include <limits>
#include <queue>
#include <unordered_map>

// ---------------------------------------------------------------------------
// Mesh loading (glTF)
// ---------------------------------------------------------------------------

int VulkanRenderer::loadMesh(const char *path) {
  cgltf_options options = {};
  cgltf_data *data = nullptr;
  cgltf_result result = cgltf_parse_file(&options, path, &data);
  if (result != cgltf_result_success) {
    std::cerr << "Failed to parse glTF: " << path << std::endl;
    return -1;
  }

  result = cgltf_load_buffers(&options, data, path);
  if (result != cgltf_result_success) {
    std::cerr << "Failed to load glTF buffers" << std::endl;
    cgltf_free(data);
    return -1;
  }

  // Temporary buffers for this mesh (0-based indices)
  std::vector<Vertex> meshVertices;
  std::vector<uint32_t> meshIndices;

  for (cgltf_size mi = 0; mi < data->meshes_count; mi++) {
    cgltf_mesh &mesh = data->meshes[mi];
    for (cgltf_size pi = 0; pi < mesh.primitives_count; pi++) {
      cgltf_primitive &prim = mesh.primitives[pi];
      if (prim.type != cgltf_primitive_type_triangles)
        continue;

      uint32_t vertexOffset = static_cast<uint32_t>(meshVertices.size());

      cgltf_accessor *posAccessor = nullptr;
      cgltf_accessor *normAccessor = nullptr;
      cgltf_accessor *uvAccessor = nullptr;
      for (cgltf_size ai = 0; ai < prim.attributes_count; ai++) {
        if (prim.attributes[ai].type == cgltf_attribute_type_position)
          posAccessor = prim.attributes[ai].data;
        else if (prim.attributes[ai].type == cgltf_attribute_type_normal)
          normAccessor = prim.attributes[ai].data;
        else if (prim.attributes[ai].type == cgltf_attribute_type_texcoord)
          uvAccessor = prim.attributes[ai].data;
      }

      if (!posAccessor)
        continue;

      glm::vec3 baseColor(0.7f, 0.7f, 0.8f);
      if (prim.material && prim.material->has_pbr_metallic_roughness) {
        float *c = prim.material->pbr_metallic_roughness.base_color_factor;
        baseColor = glm::vec3(c[0], c[1], c[2]);
      }

      for (cgltf_size vi = 0; vi < posAccessor->count; vi++) {
        Vertex v{};
        cgltf_accessor_read_float(posAccessor, vi, &v.pos.x, 3);
        if (normAccessor)
          cgltf_accessor_read_float(normAccessor, vi, &v.normal.x, 3);
        else
          v.normal = glm::vec3(0.0f, 1.0f, 0.0f);
        v.color = baseColor;
        if (uvAccessor)
          cgltf_accessor_read_float(uvAccessor, vi, &v.uv.x, 2);
        else
          v.uv = glm::vec2(0.0f, 0.0f);
        v.joints = glm::uvec4(0);
        v.weights = glm::vec4(1.0f, 0.0f, 0.0f, 0.0f);
        meshVertices.push_back(v);
      }

      if (prim.indices) {
        for (cgltf_size ii = 0; ii < prim.indices->count; ii++) {
          uint32_t idx = static_cast<uint32_t>(
              cgltf_accessor_read_index(prim.indices, ii));
          meshIndices.push_back(vertexOffset + idx);
        }
      } else {
        for (uint32_t vi = 0; vi < static_cast<uint32_t>(posAccessor->count);
             vi++)
          meshIndices.push_back(vertexOffset + vi);
      }
    }
  }

  // Load base_color_texture from the first material that has one
  int meshMaterialId = defaultMaterialId_;
  for (cgltf_size mi = 0;
       mi < data->meshes_count && meshMaterialId == defaultMaterialId_; mi++) {
    cgltf_mesh &mesh = data->meshes[mi];
    for (cgltf_size pi = 0;
         pi < mesh.primitives_count && meshMaterialId == defaultMaterialId_;
         pi++) {
      cgltf_primitive &prim = mesh.primitives[pi];
      if (!prim.material || !prim.material->has_pbr_metallic_roughness)
        continue;

      cgltf_texture_view &texView =
          prim.material->pbr_metallic_roughness.base_color_texture;
      if (!texView.texture || !texView.texture->image)
        continue;

      cgltf_image *image = texView.texture->image;

      if (image->buffer_view && image->buffer_view->buffer) {
        // Embedded texture data (GLB)
        const uint8_t *texData = reinterpret_cast<const uint8_t *>(
                                     image->buffer_view->buffer->data) +
                                 image->buffer_view->offset;
        size_t texSize = image->buffer_view->size;
        meshMaterialId = loadTextureFromMemory(texData, texSize);
      } else if (image->uri) {
        // External file URI relative to glTF path
        std::string gltfPath(path);
        std::string dir = gltfPath.substr(0, gltfPath.find_last_of("/\\") + 1);
        std::string texPath = dir + image->uri;

        std::ifstream texFile(texPath, std::ios::ate | std::ios::binary);
        if (texFile.is_open()) {
          size_t fileSize = static_cast<size_t>(texFile.tellg());
          texFile.seekg(0);
          std::vector<uint8_t> texFileData(fileSize);
          texFile.read(reinterpret_cast<char *>(texFileData.data()),
                       static_cast<std::streamsize>(fileSize));
          texFile.close();
          meshMaterialId =
              loadTextureFromMemory(texFileData.data(), texFileData.size());
        } else {
          std::cerr << "Warning: Could not open texture file: " << texPath
                    << std::endl;
        }
      }
    }
  }

  cgltf_free(data);

  if (meshVertices.empty()) {
    std::cerr << "No geometry found in model" << std::endl;
    return -1;
  }

  // Auto-center and scale to fit
  glm::vec3 minB(std::numeric_limits<float>::max());
  glm::vec3 maxB(std::numeric_limits<float>::lowest());
  for (auto &v : meshVertices) {
    minB = glm::min(minB, v.pos);
    maxB = glm::max(maxB, v.pos);
  }
  glm::vec3 center = (minB + maxB) * 0.5f;
  float extent = glm::length(maxB - minB);
  float scale = (extent > 0.0f) ? 2.0f / extent : 1.0f;
  for (auto &v : meshVertices) {
    v.pos = (v.pos - center) * scale;
  }

  int meshId = addMesh(meshVertices, meshIndices);
  if (meshId >= 0) {
    meshes_[meshId].materialId = meshMaterialId;
  }
  return meshId;
}

// ---------------------------------------------------------------------------
// Skinned mesh loading (glTF with skeleton + animations)
// ---------------------------------------------------------------------------

int VulkanRenderer::loadSkinnedMesh(const char *path) {
  cgltf_options options = {};
  cgltf_data *data = nullptr;
  cgltf_result result = cgltf_parse_file(&options, path, &data);
  if (result != cgltf_result_success) {
    std::cerr << "Failed to parse glTF: " << path << std::endl;
    return -1;
  }

  result = cgltf_load_buffers(&options, data, path);
  if (result != cgltf_result_success) {
    std::cerr << "Failed to load glTF buffers" << std::endl;
    cgltf_free(data);
    return -1;
  }

  if (data->skins_count == 0) {
    std::cerr << "No skin data in " << path << " — use loadMesh() instead"
              << std::endl;
    cgltf_free(data);
    return loadMesh(path);
  }

  cgltf_skin &skin = data->skins[0];

  // Build node-to-joint index map
  std::unordered_map<cgltf_node *, int> nodeToJoint;
  for (cgltf_size j = 0; j < skin.joints_count; j++) {
    nodeToJoint[skin.joints[j]] = static_cast<int>(j);
  }

  // Parse skeleton joints
  SkeletonData skeleton;
  int jointCount = static_cast<int>(skin.joints_count);
  skeleton.joints.resize(jointCount);

  // Read inverse bind matrices
  if (skin.inverse_bind_matrices) {
    for (int j = 0; j < jointCount; j++) {
      float m[16];
      cgltf_accessor_read_float(skin.inverse_bind_matrices, j, m, 16);
      // cgltf gives column-major, glm stores column-major — direct copy
      skeleton.joints[j].inverseBindMatrix =
          glm::mat4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8],
                    m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
    }
  }

  // Extract rest pose and parent indices
  for (int j = 0; j < jointCount; j++) {
    cgltf_node *node = skin.joints[j];
    JointNode &joint = skeleton.joints[j];

    if (node->has_translation) {
      joint.restTranslation =
          glm::vec3(node->translation[0], node->translation[1],
                    node->translation[2]);
    }
    if (node->has_rotation) {
      // glTF: [x,y,z,w], glm::quat constructor: (w,x,y,z)
      joint.restRotation =
          glm::quat(node->rotation[3], node->rotation[0], node->rotation[1],
                    node->rotation[2]);
    }
    if (node->has_scale) {
      joint.restScale =
          glm::vec3(node->scale[0], node->scale[1], node->scale[2]);
    }

    // Parent index
    if (node->parent) {
      auto it = nodeToJoint.find(node->parent);
      if (it != nodeToJoint.end()) {
        joint.parentIndex = it->second;
      }
    }
  }

  // Topological sort: ensure parent always has lower index than children
  std::vector<int> sortOrder;
  sortOrder.reserve(jointCount);
  std::vector<int> inDegree(jointCount, 0);
  std::vector<std::vector<int>> children(jointCount);

  for (int j = 0; j < jointCount; j++) {
    if (skeleton.joints[j].parentIndex >= 0) {
      children[skeleton.joints[j].parentIndex].push_back(j);
      inDegree[j]++;
    }
  }

  std::queue<int> q;
  for (int j = 0; j < jointCount; j++) {
    if (inDegree[j] == 0)
      q.push(j);
  }
  while (!q.empty()) {
    int j = q.front();
    q.pop();
    sortOrder.push_back(j);
    for (int child : children[j]) {
      if (--inDegree[child] == 0)
        q.push(child);
    }
  }

  // Build remap table: oldIndex -> newIndex
  std::vector<int> remap(jointCount, 0);
  bool needsRemap = false;
  for (int i = 0; i < jointCount; i++) {
    remap[sortOrder[i]] = i;
    if (sortOrder[i] != i)
      needsRemap = true;
  }

  if (needsRemap) {
    std::vector<JointNode> sorted(jointCount);
    for (int i = 0; i < jointCount; i++) {
      sorted[remap[i]] = skeleton.joints[i];
      if (sorted[remap[i]].parentIndex >= 0)
        sorted[remap[i]].parentIndex = remap[sorted[remap[i]].parentIndex];
    }
    skeleton.joints = std::move(sorted);
    // Also need to update nodeToJoint for animation channel mapping
    for (auto &kv : nodeToJoint) {
      kv.second = remap[kv.second];
    }
  }

  // Parse animations
  for (cgltf_size ai = 0; ai < data->animations_count; ai++) {
    cgltf_animation &anim = data->animations[ai];
    AnimationClip clip;
    clip.name = anim.name ? anim.name : "Animation_" + std::to_string(ai);

    for (cgltf_size ci = 0; ci < anim.channels_count; ci++) {
      cgltf_animation_channel &chan = anim.channels[ci];
      if (!chan.target_node)
        continue;

      auto it = nodeToJoint.find(chan.target_node);
      if (it == nodeToJoint.end())
        continue;

      AnimationChannel channel;
      channel.jointIndex = it->second;

      switch (chan.target_path) {
      case cgltf_animation_path_type_translation:
        channel.pathType = 0;
        break;
      case cgltf_animation_path_type_rotation:
        channel.pathType = 1;
        break;
      case cgltf_animation_path_type_scale:
        channel.pathType = 2;
        break;
      default:
        continue;
      }

      switch (chan.sampler->interpolation) {
      case cgltf_interpolation_type_step:
        channel.interpolation = 0;
        break;
      case cgltf_interpolation_type_linear:
        channel.interpolation = 1;
        break;
      case cgltf_interpolation_type_cubic_spline:
        channel.interpolation = 2;
        break;
      default:
        channel.interpolation = 1;
        break;
      }

      // Read timestamps
      cgltf_accessor *input = chan.sampler->input;
      channel.timestamps.resize(input->count);
      for (cgltf_size k = 0; k < input->count; k++) {
        cgltf_accessor_read_float(input, k, &channel.timestamps[k], 1);
      }

      // Read values
      cgltf_accessor *output = chan.sampler->output;
      int components = (channel.pathType == 1) ? 4 : 3; // quat vs vec3
      channel.values.resize(output->count * components);
      for (cgltf_size k = 0; k < output->count; k++) {
        cgltf_accessor_read_float(output, k,
                                  &channel.values[k * components], components);
      }

      // Update clip duration
      if (!channel.timestamps.empty()) {
        float maxT = channel.timestamps.back();
        if (maxT > clip.duration)
          clip.duration = maxT;
      }

      clip.channels.push_back(std::move(channel));
    }

    skeleton.clips.push_back(std::move(clip));
  }

  std::cout << "Loaded skeleton: " << jointCount << " joints, "
            << skeleton.clips.size() << " animations" << std::endl;
  for (size_t i = 0; i < skeleton.clips.size(); i++) {
    std::cout << "  Animation " << i << ": \"" << skeleton.clips[i].name
              << "\" (" << skeleton.clips[i].duration << "s)" << std::endl;
  }

  // Parse mesh geometry with skinning attributes
  std::vector<Vertex> meshVertices;
  std::vector<uint32_t> meshIndices;

  for (cgltf_size mi = 0; mi < data->meshes_count; mi++) {
    cgltf_mesh &mesh = data->meshes[mi];
    for (cgltf_size pi = 0; pi < mesh.primitives_count; pi++) {
      cgltf_primitive &prim = mesh.primitives[pi];
      if (prim.type != cgltf_primitive_type_triangles)
        continue;

      uint32_t vertexOffset = static_cast<uint32_t>(meshVertices.size());

      cgltf_accessor *posAccessor = nullptr;
      cgltf_accessor *normAccessor = nullptr;
      cgltf_accessor *uvAccessor = nullptr;
      cgltf_accessor *jointsAccessor = nullptr;
      cgltf_accessor *weightsAccessor = nullptr;

      for (cgltf_size ai2 = 0; ai2 < prim.attributes_count; ai2++) {
        if (prim.attributes[ai2].type == cgltf_attribute_type_position)
          posAccessor = prim.attributes[ai2].data;
        else if (prim.attributes[ai2].type == cgltf_attribute_type_normal)
          normAccessor = prim.attributes[ai2].data;
        else if (prim.attributes[ai2].type == cgltf_attribute_type_texcoord)
          uvAccessor = prim.attributes[ai2].data;
        else if (prim.attributes[ai2].type == cgltf_attribute_type_joints)
          jointsAccessor = prim.attributes[ai2].data;
        else if (prim.attributes[ai2].type == cgltf_attribute_type_weights)
          weightsAccessor = prim.attributes[ai2].data;
      }

      if (!posAccessor)
        continue;

      glm::vec3 baseColor(0.7f, 0.7f, 0.8f);
      if (prim.material && prim.material->has_pbr_metallic_roughness) {
        float *c = prim.material->pbr_metallic_roughness.base_color_factor;
        baseColor = glm::vec3(c[0], c[1], c[2]);
      }

      for (cgltf_size vi = 0; vi < posAccessor->count; vi++) {
        Vertex v{};
        cgltf_accessor_read_float(posAccessor, vi, &v.pos.x, 3);
        if (normAccessor)
          cgltf_accessor_read_float(normAccessor, vi, &v.normal.x, 3);
        else
          v.normal = glm::vec3(0.0f, 1.0f, 0.0f);
        v.color = baseColor;
        if (uvAccessor)
          cgltf_accessor_read_float(uvAccessor, vi, &v.uv.x, 2);
        else
          v.uv = glm::vec2(0.0f, 0.0f);

        if (jointsAccessor) {
          cgltf_uint jointIdx[4] = {};
          cgltf_accessor_read_uint(jointsAccessor, vi, jointIdx, 4);
          // Apply remap if joints were reordered
          if (needsRemap) {
            for (int k = 0; k < 4; k++)
              jointIdx[k] = static_cast<cgltf_uint>(
                  remap[static_cast<int>(jointIdx[k])]);
          }
          v.joints = glm::uvec4(jointIdx[0], jointIdx[1], jointIdx[2],
                                jointIdx[3]);
        } else {
          v.joints = glm::uvec4(0);
        }

        if (weightsAccessor) {
          float wt[4] = {};
          cgltf_accessor_read_float(weightsAccessor, vi, wt, 4);
          v.weights = glm::vec4(wt[0], wt[1], wt[2], wt[3]);
        } else {
          v.weights = glm::vec4(1.0f, 0.0f, 0.0f, 0.0f);
        }

        meshVertices.push_back(v);
      }

      if (prim.indices) {
        for (cgltf_size ii = 0; ii < prim.indices->count; ii++) {
          uint32_t idx = static_cast<uint32_t>(
              cgltf_accessor_read_index(prim.indices, ii));
          meshIndices.push_back(vertexOffset + idx);
        }
      } else {
        for (uint32_t vi = 0; vi < static_cast<uint32_t>(posAccessor->count);
             vi++)
          meshIndices.push_back(vertexOffset + vi);
      }
    }
  }

  // Load base_color_texture (same as loadMesh)
  int meshMaterialId = defaultMaterialId_;
  for (cgltf_size mi = 0;
       mi < data->meshes_count && meshMaterialId == defaultMaterialId_; mi++) {
    cgltf_mesh &mesh = data->meshes[mi];
    for (cgltf_size pi = 0;
         pi < mesh.primitives_count && meshMaterialId == defaultMaterialId_;
         pi++) {
      cgltf_primitive &prim = mesh.primitives[pi];
      if (!prim.material || !prim.material->has_pbr_metallic_roughness)
        continue;

      cgltf_texture_view &texView =
          prim.material->pbr_metallic_roughness.base_color_texture;
      if (!texView.texture || !texView.texture->image)
        continue;

      cgltf_image *image = texView.texture->image;

      if (image->buffer_view && image->buffer_view->buffer) {
        const uint8_t *texData = reinterpret_cast<const uint8_t *>(
                                     image->buffer_view->buffer->data) +
                                 image->buffer_view->offset;
        size_t texSize = image->buffer_view->size;
        meshMaterialId = loadTextureFromMemory(texData, texSize);
      } else if (image->uri) {
        std::string gltfPath(path);
        std::string dir = gltfPath.substr(0, gltfPath.find_last_of("/\\") + 1);
        std::string texPath = dir + image->uri;

        std::ifstream texFile(texPath, std::ios::ate | std::ios::binary);
        if (texFile.is_open()) {
          size_t fileSize = static_cast<size_t>(texFile.tellg());
          texFile.seekg(0);
          std::vector<uint8_t> texFileData(fileSize);
          texFile.read(reinterpret_cast<char *>(texFileData.data()),
                       static_cast<std::streamsize>(fileSize));
          texFile.close();
          meshMaterialId =
              loadTextureFromMemory(texFileData.data(), texFileData.size());
        }
      }
    }
  }

  cgltf_free(data);

  if (meshVertices.empty()) {
    std::cerr << "No geometry found in skinned model" << std::endl;
    return -1;
  }

  // NOTE: Do NOT auto-center/scale for skinned meshes — it would invalidate
  // the inverse bind matrices.

  // Store skeleton
  int skeletonIndex = static_cast<int>(skeletons_.size());
  skeletons_.push_back(std::move(skeleton));

  int meshId = addMesh(meshVertices, meshIndices);
  if (meshId >= 0) {
    meshes_[meshId].materialId = meshMaterialId;
    meshes_[meshId].skeletonIndex = skeletonIndex;
  }
  return meshId;
}

int VulkanRenderer::addMesh(const std::vector<Vertex> &vertices,
                            const std::vector<uint32_t> &indices) {
  if (vertices.empty() || indices.empty()) {
    std::cerr << "Cannot add empty mesh" << std::endl;
    return -1;
  }

  MeshData md{};
  md.vertexOffset = static_cast<int32_t>(allVertices_.size());
  md.indexOffset = static_cast<uint32_t>(allIndices_.size());
  md.indexCount = static_cast<uint32_t>(indices.size());
  md.materialId = defaultMaterialId_;

  allVertices_.insert(allVertices_.end(), vertices.begin(), vertices.end());
  allIndices_.insert(allIndices_.end(), indices.begin(), indices.end());

  int meshId = static_cast<int>(meshes_.size());
  meshes_.push_back(md);
  buffersNeedRebuild_ = true;

  std::cout << "Added mesh " << meshId << ": " << vertices.size()
            << " vertices, " << indices.size() << " indices" << std::endl;
  return meshId;
}

// ---------------------------------------------------------------------------
// Geometry buffer rebuild
// ---------------------------------------------------------------------------

void VulkanRenderer::rebuildGeometryBuffers() {
  if (allVertices_.empty() || allIndices_.empty())
    return;

  vkDeviceWaitIdle(device_);

  if (vertexBuffer_) {
    vkDestroyBuffer(device_, vertexBuffer_, nullptr);
    vertexBuffer_ = VK_NULL_HANDLE;
  }
  if (vertexBufferMemory_) {
    vkFreeMemory(device_, vertexBufferMemory_, nullptr);
    vertexBufferMemory_ = VK_NULL_HANDLE;
  }
  if (indexBuffer_) {
    vkDestroyBuffer(device_, indexBuffer_, nullptr);
    indexBuffer_ = VK_NULL_HANDLE;
  }
  if (indexBufferMemory_) {
    vkFreeMemory(device_, indexBufferMemory_, nullptr);
    indexBufferMemory_ = VK_NULL_HANDLE;
  }

  // Build vertex buffer from allVertices_
  {
    VkDeviceSize bufferSize = sizeof(Vertex) * allVertices_.size();
    VkBuffer stagingBuffer;
    VkDeviceMemory stagingBufferMemory;
    createBuffer(bufferSize, VK_BUFFER_USAGE_TRANSFER_SRC_BIT,
                 VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT |
                     VK_MEMORY_PROPERTY_HOST_COHERENT_BIT,
                 stagingBuffer, stagingBufferMemory);

    void *data;
    vkMapMemory(device_, stagingBufferMemory, 0, bufferSize, 0, &data);
    memcpy(data, allVertices_.data(), static_cast<size_t>(bufferSize));
    vkUnmapMemory(device_, stagingBufferMemory);

    createBuffer(bufferSize,
                 VK_BUFFER_USAGE_TRANSFER_DST_BIT |
                     VK_BUFFER_USAGE_VERTEX_BUFFER_BIT,
                 VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT, vertexBuffer_,
                 vertexBufferMemory_);
    copyBuffer(stagingBuffer, vertexBuffer_, bufferSize);

    vkDestroyBuffer(device_, stagingBuffer, nullptr);
    vkFreeMemory(device_, stagingBufferMemory, nullptr);
  }

  // Build index buffer from allIndices_
  {
    VkDeviceSize bufferSize = sizeof(uint32_t) * allIndices_.size();
    VkBuffer stagingBuffer;
    VkDeviceMemory stagingBufferMemory;
    createBuffer(bufferSize, VK_BUFFER_USAGE_TRANSFER_SRC_BIT,
                 VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT |
                     VK_MEMORY_PROPERTY_HOST_COHERENT_BIT,
                 stagingBuffer, stagingBufferMemory);

    void *data;
    vkMapMemory(device_, stagingBufferMemory, 0, bufferSize, 0, &data);
    memcpy(data, allIndices_.data(), static_cast<size_t>(bufferSize));
    vkUnmapMemory(device_, stagingBufferMemory);

    createBuffer(
        bufferSize,
        VK_BUFFER_USAGE_TRANSFER_DST_BIT | VK_BUFFER_USAGE_INDEX_BUFFER_BIT,
        VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT, indexBuffer_, indexBufferMemory_);
    copyBuffer(stagingBuffer, indexBuffer_, bufferSize);

    vkDestroyBuffer(device_, stagingBuffer, nullptr);
    vkFreeMemory(device_, stagingBufferMemory, nullptr);
  }

  buffersNeedRebuild_ = false;
}

// ---------------------------------------------------------------------------
// Procedural primitives
// ---------------------------------------------------------------------------

int VulkanRenderer::createBoxMesh(float width, float height, float length,
                                  float r, float g, float b) {
  float hw = width * 0.5f, hh = height * 0.5f, hl = length * 0.5f;
  glm::vec3 color(r, g, b);

  std::vector<Vertex> verts;
  std::vector<uint32_t> inds;
  verts.reserve(24);
  inds.reserve(36);

  // Helper: add a face (4 verts + 6 indices)
  auto addFace = [&](glm::vec3 p0, glm::vec3 p1, glm::vec3 p2, glm::vec3 p3,
                     glm::vec3 n) {
    uint32_t base = static_cast<uint32_t>(verts.size());
    glm::uvec4 j(0);
    glm::vec4 w(1.0f, 0.0f, 0.0f, 0.0f);
    verts.push_back({p0, n, color, {0.0f, 1.0f}, j, w});
    verts.push_back({p1, n, color, {1.0f, 1.0f}, j, w});
    verts.push_back({p2, n, color, {1.0f, 0.0f}, j, w});
    verts.push_back({p3, n, color, {0.0f, 0.0f}, j, w});
    inds.push_back(base + 0);
    inds.push_back(base + 1);
    inds.push_back(base + 2);
    inds.push_back(base + 0);
    inds.push_back(base + 2);
    inds.push_back(base + 3);
  };

  // +Z face
  addFace({-hw, -hh, hl}, {hw, -hh, hl}, {hw, hh, hl}, {-hw, hh, hl},
          {0, 0, 1});
  // -Z face
  addFace({hw, -hh, -hl}, {-hw, -hh, -hl}, {-hw, hh, -hl}, {hw, hh, -hl},
          {0, 0, -1});
  // +Y face
  addFace({-hw, hh, hl}, {hw, hh, hl}, {hw, hh, -hl}, {-hw, hh, -hl},
          {0, 1, 0});
  // -Y face
  addFace({-hw, -hh, -hl}, {hw, -hh, -hl}, {hw, -hh, hl}, {-hw, -hh, hl},
          {0, -1, 0});
  // +X face
  addFace({hw, -hh, hl}, {hw, -hh, -hl}, {hw, hh, -hl}, {hw, hh, hl},
          {1, 0, 0});
  // -X face
  addFace({-hw, -hh, -hl}, {-hw, -hh, hl}, {-hw, hh, hl}, {-hw, hh, -hl},
          {-1, 0, 0});

  return addMesh(verts, inds);
}

int VulkanRenderer::createSphereMesh(float radius, int segments, int rings,
                                     float r, float g, float b) {
  glm::vec3 color(r, g, b);
  std::vector<Vertex> verts;
  std::vector<uint32_t> inds;

  for (int ring = 0; ring <= rings; ring++) {
    float phi = static_cast<float>(M_PI) * static_cast<float>(ring) /
                static_cast<float>(rings);
    float sinPhi = sinf(phi);
    float cosPhi = cosf(phi);

    for (int seg = 0; seg <= segments; seg++) {
      float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                    static_cast<float>(segments);
      float sinTheta = sinf(theta);
      float cosTheta = cosf(theta);

      glm::vec3 normal(sinPhi * cosTheta, cosPhi, sinPhi * sinTheta);
      glm::vec3 pos = normal * radius;
      float u = static_cast<float>(seg) / static_cast<float>(segments);
      float v = static_cast<float>(ring) / static_cast<float>(rings);
      verts.push_back({pos, normal, color, {u, v}, glm::uvec4(0), glm::vec4(1.0f, 0.0f, 0.0f, 0.0f)});
    }
  }

  for (int ring = 0; ring < rings; ring++) {
    for (int seg = 0; seg < segments; seg++) {
      uint32_t curr = static_cast<uint32_t>(ring * (segments + 1) + seg);
      uint32_t next = curr + static_cast<uint32_t>(segments + 1);

      inds.push_back(curr);
      inds.push_back(curr + 1);
      inds.push_back(next);

      inds.push_back(curr + 1);
      inds.push_back(next + 1);
      inds.push_back(next);
    }
  }

  return addMesh(verts, inds);
}

int VulkanRenderer::createPlaneMesh(float width, float height, float r, float g,
                                    float b) {
  float hw = width * 0.5f, hh = height * 0.5f;
  glm::vec3 color(r, g, b);
  glm::vec3 normal(0.0f, 1.0f, 0.0f);

  glm::uvec4 j(0);
  glm::vec4 w(1.0f, 0.0f, 0.0f, 0.0f);
  std::vector<Vertex> verts = {
      {{-hw, 0.0f, hh}, normal, color, {0.0f, 0.0f}, j, w},
      {{hw, 0.0f, hh}, normal, color, {1.0f, 0.0f}, j, w},
      {{hw, 0.0f, -hh}, normal, color, {1.0f, 1.0f}, j, w},
      {{-hw, 0.0f, -hh}, normal, color, {0.0f, 1.0f}, j, w},
  };
  std::vector<uint32_t> inds = {0, 1, 2, 0, 2, 3};

  return addMesh(verts, inds);
}

int VulkanRenderer::createCylinderMesh(float radius, float height, int segments,
                                       float r, float g, float b) {
  glm::vec3 color(r, g, b);
  float halfH = height * 0.5f;

  std::vector<Vertex> verts;
  std::vector<uint32_t> inds;

  // Side vertices: 2 rings of (segments+1) vertices
  for (int seg = 0; seg <= segments; seg++) {
    float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                  static_cast<float>(segments);
    float cosT = cosf(theta);
    float sinT = sinf(theta);
    glm::vec3 normal(cosT, 0.0f, sinT);
    float u = static_cast<float>(seg) / static_cast<float>(segments);

    glm::uvec4 j(0);
    glm::vec4 w(1.0f, 0.0f, 0.0f, 0.0f);
    // Bottom ring
    verts.push_back(
        {{radius * cosT, -halfH, radius * sinT}, normal, color, {u, 1.0f}, j, w});
    // Top ring
    verts.push_back(
        {{radius * cosT, halfH, radius * sinT}, normal, color, {u, 0.0f}, j, w});
  }

  // Side indices
  for (int seg = 0; seg < segments; seg++) {
    uint32_t bl = static_cast<uint32_t>(seg * 2);
    uint32_t tl = bl + 1;
    uint32_t br = bl + 2;
    uint32_t tr = bl + 3;

    inds.push_back(bl);
    inds.push_back(tl);
    inds.push_back(br);
    inds.push_back(tl);
    inds.push_back(tr);
    inds.push_back(br);
  }

  // Top cap
  glm::uvec4 capJ(0);
  glm::vec4 capW(1.0f, 0.0f, 0.0f, 0.0f);
  uint32_t topCenter = static_cast<uint32_t>(verts.size());
  verts.push_back(
      {{0.0f, halfH, 0.0f}, {0.0f, 1.0f, 0.0f}, color, {0.5f, 0.5f}, capJ, capW});
  uint32_t topRimStart = static_cast<uint32_t>(verts.size());
  for (int seg = 0; seg < segments; seg++) {
    float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                  static_cast<float>(segments);
    float cu = 0.5f + cosf(theta) * 0.5f;
    float cv = 0.5f + sinf(theta) * 0.5f;
    verts.push_back({{radius * cosf(theta), halfH, radius * sinf(theta)},
                     {0.0f, 1.0f, 0.0f},
                     color,
                     {cu, cv},
                     capJ, capW});
  }
  for (int seg = 0; seg < segments; seg++) {
    uint32_t next = (seg + 1) % segments;
    inds.push_back(topCenter);
    inds.push_back(topRimStart + static_cast<uint32_t>(next));
    inds.push_back(topRimStart + static_cast<uint32_t>(seg));
  }

  // Bottom cap
  uint32_t botCenter = static_cast<uint32_t>(verts.size());
  verts.push_back(
      {{0.0f, -halfH, 0.0f}, {0.0f, -1.0f, 0.0f}, color, {0.5f, 0.5f}, capJ, capW});
  uint32_t botRimStart = static_cast<uint32_t>(verts.size());
  for (int seg = 0; seg < segments; seg++) {
    float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                  static_cast<float>(segments);
    float cu = 0.5f + cosf(theta) * 0.5f;
    float cv = 0.5f + sinf(theta) * 0.5f;
    verts.push_back({{radius * cosf(theta), -halfH, radius * sinf(theta)},
                     {0.0f, -1.0f, 0.0f},
                     color,
                     {cu, cv},
                     capJ, capW});
  }
  for (int seg = 0; seg < segments; seg++) {
    uint32_t next = (seg + 1) % segments;
    inds.push_back(botCenter);
    inds.push_back(botRimStart + static_cast<uint32_t>(seg));
    inds.push_back(botRimStart + static_cast<uint32_t>(next));
  }

  return addMesh(verts, inds);
}

int VulkanRenderer::createCapsuleMesh(float radius, float height, int segments,
                                      int rings, float r, float g, float b) {
  glm::vec3 color(r, g, b);
  float halfH = height * 0.5f;
  // rings must be even for hemisphere split
  int halfRings = rings / 2;

  std::vector<Vertex> verts;
  std::vector<uint32_t> inds;

  glm::uvec4 cj(0);
  glm::vec4 cw(1.0f, 0.0f, 0.0f, 0.0f);

  // Top hemisphere (rings 0..halfRings), offset up by halfH
  int totalRows = halfRings + 1 + halfRings;
  for (int ring = 0; ring <= halfRings; ring++) {
    float phi = static_cast<float>(M_PI) * 0.5f * static_cast<float>(ring) /
                static_cast<float>(halfRings);
    float sinPhi = sinf(phi);
    float cosPhi = cosf(phi);

    for (int seg = 0; seg <= segments; seg++) {
      float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                    static_cast<float>(segments);
      glm::vec3 normal(sinPhi * cosf(theta), cosPhi, sinPhi * sinf(theta));
      glm::vec3 pos = normal * radius + glm::vec3(0.0f, halfH, 0.0f);
      float u = static_cast<float>(seg) / static_cast<float>(segments);
      float v = static_cast<float>(ring) / static_cast<float>(totalRows);
      verts.push_back({pos, normal, color, {u, v}, cj, cw});
    }
  }

  // Cylinder body: bottom equator ring
  {
    int bodyRow = halfRings + 1;
    for (int seg = 0; seg <= segments; seg++) {
      float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                    static_cast<float>(segments);
      float cosT = cosf(theta);
      float sinT = sinf(theta);
      glm::vec3 normal(cosT, 0.0f, sinT);
      glm::vec3 pos(radius * cosT, -halfH, radius * sinT);
      float u = static_cast<float>(seg) / static_cast<float>(segments);
      float v = static_cast<float>(bodyRow) / static_cast<float>(totalRows);
      verts.push_back({pos, normal, color, {u, v}, cj, cw});
    }
  }

  // Bottom hemisphere (rings 1..halfRings), offset down by halfH
  for (int ring = 1; ring <= halfRings; ring++) {
    float phi = static_cast<float>(M_PI) * 0.5f +
                static_cast<float>(M_PI) * 0.5f * static_cast<float>(ring) /
                    static_cast<float>(halfRings);
    float sinPhi = sinf(phi);
    float cosPhi = cosf(phi);

    for (int seg = 0; seg <= segments; seg++) {
      float theta = 2.0f * static_cast<float>(M_PI) * static_cast<float>(seg) /
                    static_cast<float>(segments);
      glm::vec3 normal(sinPhi * cosf(theta), cosPhi, sinPhi * sinf(theta));
      glm::vec3 pos = normal * radius + glm::vec3(0.0f, -halfH, 0.0f);
      float u = static_cast<float>(seg) / static_cast<float>(segments);
      float v = static_cast<float>(halfRings + 1 + ring) /
                static_cast<float>(totalRows);
      verts.push_back({pos, normal, color, {u, v}, cj, cw});
    }
  }

  // Index generation
  for (int row = 0; row < totalRows; row++) {
    for (int seg = 0; seg < segments; seg++) {
      uint32_t curr = static_cast<uint32_t>(row * (segments + 1) + seg);
      uint32_t next = curr + static_cast<uint32_t>(segments + 1);

      inds.push_back(curr);
      inds.push_back(curr + 1);
      inds.push_back(next);

      inds.push_back(curr + 1);
      inds.push_back(next + 1);
      inds.push_back(next);
    }
  }

  return addMesh(verts, inds);
}
