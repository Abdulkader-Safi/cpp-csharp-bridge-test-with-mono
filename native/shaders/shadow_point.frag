#version 450

layout(push_constant) uniform PointShadowPush {
    mat4 lightViewProj;
    mat4 model;
    vec4 lightPosAndFar; // xyz = light pos, w = far plane
    int boneCount;
    int boneOffset;
} pc;

layout(location = 0) in vec3 fragWorldPos;

void main() {
    float dist = length(fragWorldPos - pc.lightPosAndFar.xyz);
    gl_FragDepth = dist / pc.lightPosAndFar.w;
}
