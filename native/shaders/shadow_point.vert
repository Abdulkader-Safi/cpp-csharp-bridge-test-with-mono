#version 450

layout(set = 0, binding = 6) readonly buffer BoneMatrices {
    mat4 bones[];
};

layout(push_constant) uniform PointShadowPush {
    mat4 lightViewProj;
    mat4 model;
    vec4 lightPosAndFar; // xyz = light pos, w = far plane
    int boneCount;
    int boneOffset;
} pc;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec3 inColor;
layout(location = 3) in vec2 inUV;
layout(location = 4) in uvec4 inJoints;
layout(location = 5) in vec4 inWeights;

layout(location = 0) out vec3 fragWorldPos;

void main() {
    vec4 localPos;

    if (pc.boneCount > 0) {
        mat4 skin = inWeights.x * bones[pc.boneOffset + inJoints.x]
                  + inWeights.y * bones[pc.boneOffset + inJoints.y]
                  + inWeights.z * bones[pc.boneOffset + inJoints.z]
                  + inWeights.w * bones[pc.boneOffset + inJoints.w];
        localPos = skin * vec4(inPosition, 1.0);
    } else {
        localPos = vec4(inPosition, 1.0);
    }

    vec4 worldPos = pc.model * localPos;
    fragWorldPos = worldPos.xyz;
    gl_Position = pc.lightViewProj * worldPos;
}
