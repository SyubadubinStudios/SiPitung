#version 330

in vec2 fragTexCoord;
in vec4 fragColor;

uniform sampler2D texture0;
uniform vec2 uResolution;
uniform float uTime;
uniform float uDamageFlash;
uniform float uDashAmount;
uniform float uGloryZoom;
uniform float uShieldHit;

out vec4 finalColor;

vec3 ACESFilm(vec3 x)
{
    float a = 2.51;
    float b = 0.03;
    float c = 2.43;
    float d = 0.59;
    float e = 0.14;
    return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
}

void main()
{
    vec2 uv = fragTexCoord;
    vec2 centered = uv - 0.5;
    float distCenter = length(centered);

    // Subtle kinetic FOV warp on Dash / Glory Kill
    float zoom = 1.0 - (uDashAmount * 0.032 + uGloryZoom * 0.048) * distCenter;
    vec2 sampleUv = 0.5 + centered * zoom;

    // Chromatic Aberration at edges during high-energy actions
    float ca = (0.0009 + uDamageFlash * 0.0055 + uDashAmount * 0.0038) * distCenter;
    float r = texture(texture0, sampleUv + centered * ca).r;
    float g = texture(texture0, sampleUv).g;
    float b = texture(texture0, sampleUv - centered * ca).b;
    vec3 baseCol = vec3(r, g, b);

    // Refined 8-tap Kawase HDR Bloom (crisp glowing edges without blowing out midtones!)
    vec2 texel = 1.0 / max(uResolution, vec2(1.0));
    vec3 bloom = vec3(0.0);
    vec2 offsets[8] = vec2[](
        vec2(-2.2, -2.2), vec2(2.2, -2.2), vec2(-2.2, 2.2), vec2(2.2, 2.2),
        vec2(-4.8, 0.0),  vec2(4.8, 0.0),  vec2(0.0, -4.8), vec2(0.0, 4.8)
    );
    for (int i = 0; i < 8; i++)
    {
        vec3 s = texture(texture0, clamp(sampleUv + offsets[i] * texel, 0.001, 0.999)).rgb;
        float bright = max(max(s.r, s.g), s.b);
        bloom += s * smoothstep(0.76, 1.02, bright);
    }
    bloom *= 0.058;

    vec3 hdr = (baseCol + bloom) * 1.12;
    vec3 mapped = ACESFilm(hdr);
    // Rich cinematic contrast & saturation
    mapped = mix(vec3(dot(mapped, vec3(0.299, 0.587, 0.114))), mapped, 1.16);

    // Silat Speed-Lines when dashing / grappling
    if (uDashAmount > 0.02)
    {
        float ang = atan(centered.y, centered.x);
        float streaks = smoothstep(0.86, 0.99, sin(ang * 38.0 + uTime * 28.0));
        float edgeMask = smoothstep(0.28, 0.68, distCenter);
        mapped += vec3(0.18, 0.92, 0.88) * streaks * edgeMask * uDashAmount * 0.50;
    }

    // Batik Cyan Shield Shimmer
    if (uShieldHit > 0.01)
    {
        float hexWave = 0.5 + 0.5 * sin(uv.x * 60.0 + uv.y * 40.0 + uTime * 18.0);
        float border = smoothstep(0.30, 0.72, distCenter);
        mapped += vec3(0.10, 0.90, 0.85) * border * hexWave * uShieldHit * 0.44;
    }

    // Glory Kill Golden Edge Aura
    if (uGloryZoom > 0.01)
    {
        float border = smoothstep(0.32, 0.76, distCenter);
        mapped += vec3(1.0, 0.72, 0.14) * border * uGloryZoom * 0.36;
    }

    // Damage Crimson Blood Vignette
    if (uDamageFlash > 0.01)
    {
        float border = smoothstep(0.24, 0.72, distCenter);
        mapped = mix(mapped, vec3(0.88, 0.06, 0.05), border * uDamageFlash * 0.62);
    }

    // Subtle cinematic vignette + ultra-faint Wayang visor scanline
    float vig = 1.0 - smoothstep(0.48, 0.95, distCenter) * 0.28;
    float scan = 0.99 + 0.01 * sin(uv.y * uResolution.y * 1.5);
    mapped *= vig * scan;

    finalColor = vec4(mapped, 1.0);
}
