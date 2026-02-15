#version 450

layout(push_constant) uniform PointShadowPush {
    mat4 lightViewProj;
    mat4 model;
    vec4 lightPosAndFar; // xyz = light pos, w = far plane
} pc;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec3 inColor;
layout(location = 3) in vec2 inUV;

layout(location = 0) out vec3 fragWorldPos;

void main() {
    vec4 worldPos = pc.model * vec4(inPosition, 1.0);
    fragWorldPos = worldPos.xyz;
    gl_Position = pc.lightViewProj * worldPos;
}
