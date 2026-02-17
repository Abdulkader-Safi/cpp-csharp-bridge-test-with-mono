#version 450

#define MAX_LIGHTS 8
#define MAX_SHADOW_LIGHTS 4
#define MAX_POINT_SHADOW_LIGHTS 2

#define LIGHT_DIRECTIONAL 0
#define LIGHT_POINT       1
#define LIGHT_SPOT        2

struct Light {
    vec4 position; // xyz = pos
    vec4 direction; // xyz = dir
    vec4 color; // xyz = RGB, w = intensity
    float innerCone; // cos(inner angle)
    float outerCone; // cos(outer angle)
    float radius; // attenuation radius (0 = infinite)
    int type; // 0=dir, 1=point, 2=spot
};

layout(set = 0, binding = 1) uniform LightData {
    vec4 cameraPos; // xyz = eye position
    int numLights;
    float ambientIntensity;
    // 8 bytes implicit std140 padding before array
    Light lights[MAX_LIGHTS];
} ld;

layout(set = 0, binding = 2) uniform ShadowData {
    mat4 lightSpaceMatrices[MAX_SHADOW_LIGHTS];
    ivec4 shadowLightIndices;
    int numShadowLights;
    float shadowBias;
} sd;

layout(set = 0, binding = 3) uniform sampler2D shadowMaps[MAX_SHADOW_LIGHTS];

layout(set = 0, binding = 4) uniform PointShadowData {
    vec4 pointLightPositions[MAX_POINT_SHADOW_LIGHTS]; // xyz=pos, w=farPlane
    ivec4 pointShadowLightIndices;
    int numPointShadowLights;
    float pointShadowBias;
} psd;

layout(set = 0, binding = 5) uniform samplerCube pointShadowMaps[MAX_POINT_SHADOW_LIGHTS];

layout(set = 1, binding = 0) uniform sampler2D baseColorTex;

layout(location = 0) in vec3 fragNormal;
layout(location = 1) in vec3 fragColor;
layout(location = 2) in vec3 fragWorldPos;
layout(location = 3) in vec2 fragUV;

layout(location = 0) out vec4 outColor;

float calcShadow(int shadowIdx, vec3 fragPos, float ndotl) {
    vec4 lsPos = sd.lightSpaceMatrices[shadowIdx] * vec4(fragPos, 1.0);
    vec3 proj = lsPos.xyz / lsPos.w;
    proj.xy = proj.xy * 0.5 + 0.5;

    if (proj.x < 0.0 || proj.x > 1.0 || proj.y < 0.0 || proj.y > 1.0 || proj.z > 1.0)
        return 0.0;

    // PCF 5x5 soft shadow filtering
    float shadow = 0.0;
    vec2 texelSize = 1.0 / textureSize(shadowMaps[shadowIdx], 0);
    float clampedNdotL = clamp(ndotl, 0.0, 1.0);
    float normalFactor = 1.0 - clampedNdotL;

    // Adaptive receiver bias:
    // - Small minimum bias to avoid constant peter-panning.
    // - Stronger bias at grazing angles where acne is most visible.
    // - Tiny texel-scaled term to reduce temporal acne shimmer.
    float bias = sd.shadowBias * 0.05;
    bias = max(bias, sd.shadowBias * 0.5 * normalFactor);
    bias += texelSize.x * 0.35 * normalFactor;

    for (int x = -2; x <= 2; x++) {
        for (int y = -2; y <= 2; y++) {
            float closest = texture(shadowMaps[shadowIdx], proj.xy + vec2(x, y) * texelSize).r;
            shadow += (proj.z - bias > closest) ? 1.0 : 0.0;
        }
    }
    return shadow / 25.0;
}

const vec3 pointShadowOffsets[20] = vec3[](
        vec3(1, 1, 1), vec3(1, -1, 1), vec3(-1, -1, 1), vec3(-1, 1, 1),
        vec3(1, 1, -1), vec3(1, -1, -1), vec3(-1, -1, -1), vec3(-1, 1, -1),
        vec3(1, 1, 0), vec3(1, -1, 0), vec3(-1, -1, 0), vec3(-1, 1, 0),
        vec3(1, 0, 1), vec3(-1, 0, 1), vec3(1, 0, -1), vec3(-1, 0, -1),
        vec3(0, 1, 1), vec3(0, -1, 1), vec3(0, -1, -1), vec3(0, 1, -1)
    );

float calcPointShadow(int psIdx, vec3 fragPos) {
    vec3 lightPos = psd.pointLightPositions[psIdx].xyz;
    float farPlane = psd.pointLightPositions[psIdx].w;
    vec3 fragToLight = fragPos - lightPos;
    float currentDist = length(fragToLight) / farPlane;

    float shadow = 0.0;
    float diskRadius = 0.03;
    for (int i = 0; i < 20; i++) {
        float closest = texture(pointShadowMaps[psIdx], fragToLight + pointShadowOffsets[i] * diskRadius).r;
        shadow += (currentDist - psd.pointShadowBias > closest) ? 1.0 : 0.0;
    }
    return shadow / 20.0;
}

vec3 calcLight(Light light, vec3 normal, vec3 fragPos, vec3 viewDir, float shadow) {
    float intensity = light.color.w;
    vec3 lightColor = light.color.rgb;
    vec3 lightDir;
    float attenuation = 1.0;

    if (light.type == LIGHT_DIRECTIONAL) {
        lightDir = normalize(-light.direction.xyz);
    } else {
        // Point or spot
        vec3 toLight = light.position.xyz - fragPos;
        float dist = length(toLight);
        lightDir = toLight / dist;

        if (light.radius > 0.0) {
            attenuation = clamp(1.0 - (dist * dist) / (light.radius * light.radius), 0.0, 1.0);
            attenuation *= attenuation;
        }

        if (light.type == LIGHT_SPOT) {
            float theta = dot(lightDir, normalize(-light.direction.xyz));
            float epsilon = light.innerCone - light.outerCone;
            float spotFactor = clamp((theta - light.outerCone) / epsilon, 0.0, 1.0);
            attenuation *= spotFactor;
        }
    }

    // Diffuse (Lambertian)
    float diff = max(dot(normal, lightDir), 0.0);

    // Specular (Blinn-Phong)
    vec3 halfDir = normalize(lightDir + viewDir);
    float spec = pow(max(dot(normal, halfDir), 0.0), 32.0);

    return (diff + spec) * lightColor * intensity * attenuation * (1.0 - shadow);
}

void main() {
    vec3 normal = normalize(fragNormal);
    vec4 texColor = texture(baseColorTex, fragUV);
    vec3 baseColor = texColor.rgb * fragColor;

    if (ld.numLights == 0) {
        // Fallback: original hardcoded lighting
        vec3 lightDir = normalize(vec3(1.0, 1.0, 1.0));
        float diffuse = max(dot(normal, lightDir), 0.0);
        float ambient = 0.15;
        outColor = vec4(baseColor * (ambient + diffuse), 1.0);
        return;
    }

    vec3 viewDir = normalize(ld.cameraPos.xyz - fragWorldPos);

    vec3 ambient = baseColor * ld.ambientIntensity;
    vec3 result = ambient;

    for (int i = 0; i < ld.numLights; i++) {
        float shadow = 0.0;
        vec3 shadowLightDir;
        if (ld.lights[i].type == LIGHT_DIRECTIONAL) {
            shadowLightDir = normalize(-ld.lights[i].direction.xyz);
        } else {
            shadowLightDir = normalize(ld.lights[i].position.xyz - fragWorldPos);
        }
        float ndotl = max(dot(normal, shadowLightDir), 0.0);

        // Check directional/spot shadow maps
        for (int s = 0; s < sd.numShadowLights; s++) {
            if (sd.shadowLightIndices[s] == i) {
                shadow = calcShadow(s, fragWorldPos, ndotl);
                break;
            }
        }

        // Check point shadow cubemaps
        if (shadow == 0.0) {
            for (int p = 0; p < psd.numPointShadowLights; p++) {
                if (psd.pointShadowLightIndices[p] == i) {
                    shadow = calcPointShadow(p, fragWorldPos);
                    break;
                }
            }
        }

        result += baseColor * calcLight(ld.lights[i], normal, fragWorldPos, viewDir, shadow);
    }

    outColor = vec4(result, 1.0);
}
