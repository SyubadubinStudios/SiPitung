#version 330

in vec3 fragPosition;
in vec2 fragTexCoord;
in vec3 fragNormal;
in vec4 fragColor;

uniform sampler2D texture0;
uniform vec4 colDiffuse;

uniform vec3 uViewPos;
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyAmbient;
uniform vec3 uGroundAmbient;
uniform vec3 uFogColor;
uniform float uFogDensity;
uniform float uTime;

// Material & Mythpunk overrides
uniform float uMetallic;
uniform float uRoughness;
uniform float uEmissiveBoost;
uniform float uBatikIntensity;
uniform float uGloryState; // 0=normal, 1=glory-killable pulse, 2=hit flash
uniform vec3 uEmissiveTint;
uniform float uTriplanarScale; // 0 = mesh UV, >0 = crisp world-space triplanar tiling

// 8 Dynamic Point Lights (xyz = pos, w = radius; color.rgb, color.w = intensity)
uniform vec4 uPointLightPos[8];
uniform vec4 uPointLightCol[8];

out vec4 finalColor;

const float PI = 3.14159265359;

float DistributionGGX(vec3 N, vec3 H, float roughness)
{
    float a = roughness * roughness;
    float a2 = a * a;
    float NdotH = max(dot(N, H), 0.0);
    float NdotH2 = NdotH * NdotH;
    float denom = (NdotH2 * (a2 - 1.0) + 1.0);
    return a2 / max(PI * denom * denom, 0.0001);
}

float GeometrySchlickGGX(float NdotV, float roughness)
{
    float r = (roughness + 1.0);
    float k = (r * r) / 8.0;
    return NdotV / max(NdotV * (1.0 - k) + k, 0.0001);
}

vec3 FresnelSchlick(float cosTheta, vec3 F0)
{
    return F0 + (1.0 - F0) * pow(clamp(1.0 - cosTheta, 0.0, 1.0), 5.0);
}

vec4 SampleWorldTriplanar(vec3 worldPos, vec3 N, float scale)
{
    vec3 w = abs(N);
    w = pow(max(w, vec3(0.0001)), vec3(4.0));
    w /= (w.x + w.y + w.z);
    vec4 sx = texture(texture0, worldPos.zy * scale);
    vec4 sy = texture(texture0, worldPos.xz * scale);
    vec4 sz = texture(texture0, worldPos.xy * scale);
    return sx * w.x + sy * w.y + sz * w.z;
}

void main()
{
    vec3 N = normalize(fragNormal);
    vec4 texSample = (uTriplanarScale > 0.001)
        ? SampleWorldTriplanar(fragPosition, N, uTriplanarScale)
        : texture(texture0, fragTexCoord);

    vec3 baseSrgb = texSample.rgb * colDiffuse.rgb * fragColor.rgb;
    vec3 albedo = pow(max(baseSrgb, vec3(0.001)), vec3(2.2));
    float alpha = texSample.a * colDiffuse.a * fragColor.a;

    vec3 V = normalize(uViewPos - fragPosition);
    float NdotV = max(dot(N, V), 0.001);

    float metallic = clamp(uMetallic, 0.04, 0.96);
    float roughness = clamp(uRoughness, 0.12, 0.95);
    vec3 F0 = mix(vec3(0.04), albedo, metallic);

    // Directional Sun/Moon PBR
    vec3 L = normalize(-uSunDir);
    vec3 H = normalize(V + L);
    float NdotL = max(dot(N, L), 0.0);
    float ndf = DistributionGGX(N, H, roughness);
    float g = GeometrySchlickGGX(NdotV, roughness) * GeometrySchlickGGX(NdotL, roughness);
    vec3 f = FresnelSchlick(max(dot(H, V), 0.0), F0);
    vec3 kD = (vec3(1.0) - f) * (1.0 - metallic);
    vec3 spec = (ndf * g * f) / max(4.0 * NdotV * NdotL, 0.001);
    vec3 Lo = (kD * albedo / PI + spec) * uSunColor * NdotL;

    // 8 Dynamic Point Lights (weapon aura, central altar, north gate, boss/totem, + 4 live projectiles/explosions!)
    for (int i = 0; i < 8; i++)
    {
        float radius = uPointLightPos[i].w;
        if (radius <= 0.01) continue;
        vec3 toLight = uPointLightPos[i].xyz - fragPosition;
        float dist = length(toLight);
        if (dist >= radius) continue;

        vec3 Lp = toLight / max(dist, 0.001);
        vec3 Hp = normalize(V + Lp);
        float atten = pow(clamp(1.0 - dist / radius, 0.0, 1.0), 2.0) * uPointLightCol[i].w;
        float ndl = max(dot(N, Lp), 0.0);
        vec3 fp = FresnelSchlick(max(dot(Hp, V), 0.0), F0);
        float dp = DistributionGGX(N, Hp, roughness);
        vec3 specP = (dp * fp) * 0.22;
        Lo += ((1.0 - metallic) * albedo / PI + specP) * uPointLightCol[i].rgb * ndl * atten;
    }

    // Hemisphere Mythpunk Ambient + Crisp Fresnel Rim Light
    float hemi = N.y * 0.5 + 0.5;
    vec3 ambient = mix(uGroundAmbient, uSkyAmbient, hemi) * albedo * 1.15;
    float rim = pow(1.0 - NdotV, 3.6);
    ambient += rim * (uSkyAmbient * 0.45 + uEmissiveTint * 0.14);

    vec3 colorLinear = ambient + Lo;

    // Smart Texture-Driven Emissive Extraction:
    // Automatically illuminates vibrant cyan circuits & molten gold cracks painted inside Batik & Candi textures!
    float maxC = max(texSample.r, max(texSample.g, texSample.b));
    float minC = min(texSample.r, min(texSample.g, texSample.b));
    float sat = (maxC - minC) / max(maxC, 0.001);
    float veinMask = smoothstep(0.42, 0.85, maxC) * smoothstep(0.32, 0.72, sat);
    float energyPulse = 0.78 + 0.22 * sin(uTime * 2.8 + (fragPosition.x + fragPosition.z) * 0.35);

    if (uTriplanarScale > 0.001 && uBatikIntensity > 0.01)
    {
        colorLinear += albedo * veinMask * uBatikIntensity * 2.4 * energyPulse;
    }

    if (uEmissiveBoost > 0.01)
    {
        colorLinear += albedo * uEmissiveBoost * 0.85 + uEmissiveTint * (uEmissiveBoost * 0.18);
    }
    else if (maxC > 0.86 && sat > 0.38)
    {
        colorLinear += albedo * 0.95;
    }

    // Glory Killable Stagger Highlight (Flashing Golden-Crimson Aura!)
    if (uGloryState > 0.5 && uGloryState < 1.5)
    {
        float pulse = 0.55 + 0.45 * sin(uTime * 14.0);
        vec3 gloryCol = mix(vec3(1.0, 0.18, 0.06), vec3(1.0, 0.78, 0.12), pulse);
        colorLinear = mix(colorLinear, gloryCol * 2.1, 0.38 + rim * 0.52);
    }
    else if (uGloryState >= 1.5)
    {
        colorLinear += vec3(1.4, 1.05, 0.65);
    }

    // Atmospheric Mythpunk Distance Fog (preserve rich foreground & mid-ground obsidian contrast!)
    float camDist = length(uViewPos - fragPosition);
    float fogDist = max(0.0, camDist - 12.0);
    float fogFactor = 1.0 - exp(-pow(fogDist * uFogDensity * 0.72, 1.45));
    vec3 fogLinear = pow(max(uFogColor * 0.55, vec3(0.001)), vec3(2.2));
    colorLinear = mix(colorLinear, fogLinear, clamp(fogFactor, 0.0, 0.78));

    vec3 gammaOut = pow(max(colorLinear, vec3(0.0)), vec3(1.0 / 2.2));
    finalColor = vec4(gammaOut, alpha);
}
