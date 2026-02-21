#version 450

layout(set = 0, binding = 0) uniform UniformBufferObject {
    mat4 view;
    mat4 proj;
} ubo;

layout(set = 0, binding = 6) readonly buffer BoneMatrices {
    mat4 bones[];
};

layout(push_constant) uniform PushConstants {
    mat4 model;
    int boneCount;
    int boneOffset;
} pc;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec3 inColor;
layout(location = 3) in vec2 inUV;
layout(location = 4) in uvec4 inJoints;
layout(location = 5) in vec4 inWeights;

layout(location = 0) out vec3 fragNormal;
layout(location = 1) out vec3 fragColor;
layout(location = 2) out vec3 fragWorldPos;
layout(location = 3) out vec2 fragUV;

void main() {
    vec4 localPos;
    vec3 localNormal;

    if (pc.boneCount > 0) {
        mat4 skin = inWeights.x * bones[pc.boneOffset + inJoints.x]
                  + inWeights.y * bones[pc.boneOffset + inJoints.y]
                  + inWeights.z * bones[pc.boneOffset + inJoints.z]
                  + inWeights.w * bones[pc.boneOffset + inJoints.w];
        localPos = skin * vec4(inPosition, 1.0);
        localNormal = mat3(skin) * inNormal;
    } else {
        localPos = vec4(inPosition, 1.0);
        localNormal = inNormal;
    }

    vec4 worldPos = pc.model * localPos;
    gl_Position = ubo.proj * ubo.view * worldPos;
    fragNormal = mat3(transpose(inverse(pc.model))) * localNormal;
    fragColor = inColor;
    fragWorldPos = worldPos.xyz;
    fragUV = inUV;
}
