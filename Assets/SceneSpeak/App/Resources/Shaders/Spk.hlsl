// Shared by every SceneSpeak shader: noise, sky, weather and one physically based lighting model.
#ifndef SPK_INCLUDED
#define SPK_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set by Atmosphere.cs
float4 _SkyTop, _SkyHorizon, _SkyGround, _SunDir, _SunCol, _MoonDir;
float _Night, _Wet, _Snow, _Wind, _CloudAmount;
float _ScreenEffects;   // 1 for the main camera, 0 while drawing the mirrored image
TEXTURE2D(_SpkShadow); TEXTURE2D(_SpkAO); TEXTURE2D(_SpkMirror); TEXTURE2D(_Footprint);
float _MirrorOn;
float _Reach;       // how far from the middle the hills begin
float _PrintHalf;   // half the width of the area _Footprint covers

// ---- noise ----
float Hash(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Hash3(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float2 Hash22(float2 p) { float3 q = frac(float3(p.xyx) * float3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
// The random lattice is precomputed in a 256 x 256 table (Nature.Lattice). One gather reads the four corners, and
// the blend stays in full precision, so this equals hashing them but costs far less.
Texture2D<float> _SpkLattice; SamplerState spk_point_repeat_sampler;
float Noise(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); float4 c = _SpkLattice.GatherRed(spk_point_repeat_sampler, (i + 1) / 256); return lerp(lerp(c.w, c.z, f.x), lerp(c.x, c.y, f.x), f.y); }
float Noise3(float3 p)
{
    float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + 1), f.x), f.y), f.z);
}
float Fbm(float2 p) { float a = .5, s = 0; for (int i = 0; i < 4; i++) { s += a * Noise(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p); a *= .5; } return s; }
float Fbm3(float3 p) { float a = .5, s = 0; for (int i = 0; i < 3; i++) { s += a * Noise3(p); p = p * 2.03 + 7.1; a *= .5; } return s; }
/// Distance to the nearest cell edge (x), cell id (y), for cobbles and rocks.
float2 Cells(float2 p)
{
    float2 n = floor(p), f = frac(p), mr = 0, mg = 0; float md = 8; int x, y;
    for (y = -1; y <= 1; y++) for (x = -1; x <= 1; x++) { float2 g = float2(x, y), r = g + .5 + .32 * (Hash22(n + g) * 2 - 1) - f; float d = dot(r, r); if (d < md) { md = d; mr = r; mg = g; } }
    md = 8;
    for (y = -1; y <= 1; y++) for (x = -1; x <= 1; x++) { float2 g = mg + float2(x, y), r = g + .5 + .32 * (Hash22(n + g) * 2 - 1) - f; if (dot(mr - r, mr - r) > 1e-5) md = min(md, dot(.5 * (mr + r), normalize(r - mr))); }
    return float2(md, Hash(n + mg));
}

// ---- sky: also the source of ambient light and reflections, so everything agrees ----
float3 SkyGradient(float3 d)
{
    float up = saturate(d.y); float3 c = lerp(_SkyHorizon.rgb, _SkyTop.rgb, 1 - pow(1 - up, 2.6));
    float s = saturate(dot(d, _SunDir.xyz));
    c += _SunCol.rgb * (.10 * pow(s, 6) + .16 * pow(s, 60)) * (1 - .8 * _CloudAmount);
    return c;
}
float3 SkyReflection(float3 d, float rough)
{
    float3 sky = SkyGradient(normalize(float3(d.x, max(d.y, 0) + rough * .25, d.z)));
    return lerp(_SkyGround.rgb, sky, smoothstep(-.15 - rough, .1 + rough, d.y));
}
float3 SkyDiffuse(float3 n)
{
    float3 side = lerp(_SkyHorizon.rgb, _SkyTop.rgb, .35);
    return n.y > 0 ? lerp(side, _SkyTop.rgb * .55 + _SkyHorizon.rgb * .45, n.y) : lerp(side, _SkyGround.rgb, -n.y);
}

// ---- lighting ----
struct Surf { float3 albedo; float metal, smooth, occ, thin; float3 emission; };

float3 Brdf(Surf s, float3 f0, float3 dif, float3 N, float3 V, float3 L, float3 light)
{
    float a = max((1 - s.smooth) * (1 - s.smooth), .003);
    float3 H = normalize(L + V); float nl = saturate(dot(N, L)), nv = abs(dot(N, V)) + 1e-4, nh = saturate(dot(N, H)), lh = saturate(dot(L, H));
    float d = nh * nh * (a * a - 1) + 1.00001, D = min(a * a / (d * d), 400);
    float vis = .5 / lerp(2 * nl * nv, nl + nv, a);
    float3 F = f0 + (1 - f0) * pow(1 - lh, 5);
    float3 c = (dif + D * vis * F) * nl;
    if (s.thin > 0) c += s.albedo * s.thin * (saturate(-dot(N, L)) * .6 + pow(saturate(dot(V, -L)), 4) * .8); // light through leaves
    return c * light;
}

float3 Shade(Surf s, float3 P, float3 N, float4 clip)
{
    float3 V = GetWorldSpaceNormalizeViewDir(P);
    if (dot(N, V) < 0) N = normalize(N - V * dot(N, V) * 1.02);
    float2 suv = GetNormalizedScreenSpaceUV(clip); float shadow = 1, ao = 1;
    if (_ScreenEffects > .5) { shadow = SAMPLE_TEXTURE2D_LOD(_SpkShadow, sampler_LinearClamp, suv, 0).r; ao = SAMPLE_TEXTURE2D_LOD(_SpkAO, sampler_LinearClamp, suv, 0).r; }
    float3 f0 = lerp(.04, s.albedo, s.metal), dif = s.albedo * (1 - s.metal);
    float3 c = Brdf(s, f0, dif, N, V, _SunDir.xyz, _SunCol.rgb * shadow);

    InputData inputData = (InputData)0; inputData.positionWS = P; inputData.normalizedScreenSpaceUV = suv; // names used by the URP loop below
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, P);
        c += Brdf(s, f0, dif, N, V, l.direction, l.color * l.distanceAttenuation);
    LIGHT_LOOP_END

    float occ = min(ao, s.occ);
    float3 bounced = max(occ, ((occ * (2.0404 * s.albedo - .3324) - (4.7951 * s.albedo - .6417)) * occ + (2.7552 * s.albedo + .6903)) * occ); // coloured multi-bounce fit from the GTAO paper
    c += dif * SkyDiffuse(N) * bounced;
    float rough = 1 - s.smooth, nv = saturate(dot(N, V)); float3 R = reflect(-V, N);
    float4 r = rough * float4(-1, -.0275, -.572, .022) + float4(1, .0425, 1.04, -.04); float a004 = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    float2 ab = float2(-1.04, 1.04) * a004 + r.zw;
    c += SkyReflection(R, rough) * (f0 * ab.x + ab.y) * saturate(pow(nv + occ, exp2(-16 * rough * rough - 1)) - 1 + occ);
    return c + s.emission;
}

/// Bends a normal by the slope of a height measured in metres, using screen derivatives, so no texture coordinates are needed.
float3 Bump(float3 N, float3 P, float h, float amount)
{
    float3 dx = ddx(P), dy = ddy(P), r1 = cross(dy, N), r2 = cross(N, dx); float det = dot(dx, r1);
    float3 g = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
    float fade = saturate(1.5 - length(dx) * 60);
    return normalize(abs(det) * N - g * amount * fade + 1e-9 * N);
}

/// Rings from raindrops: returns a small slope.
float2 Ripples(float2 p, float t)
{
    float2 sum = 0;
    for (int k = 0; k < 2; k++)
    {
        float2 q = p * (2.2 + k) + k * 17.3, id = floor(q), f = frac(q) - .5; float2 h = Hash22(id); f -= (h - .5) * .5;
        float age = frac(t * .9 + h.x * 7), d = length(f), w = d - age * .5;
        sum += f / max(d, .02) * sin(w * 45) * smoothstep(.09, 0, abs(w)) * (1 - age) * step(d, .5);
    }
    return sum;
}

/// Rain darkens and polishes a surface; snow settles on whatever faces up.
void Weather(inout Surf s, inout float3 N, float3 P)
{
    if (_Wet > 0) { float w = _Wet * saturate(N.y * .7 + .45); s.albedo *= lerp(1, .62, w * (1 - s.metal)); s.smooth = lerp(s.smooth, max(s.smooth, .78), w); }
    if (_Snow > 0)
    {
        float n = Fbm(P.xz * 3 + P.y); float k = smoothstep(.35, .7, N.y + (n - .5) * .5 + (_Snow - 1) * .6) * saturate(_Snow * 3); // melts away completely
        s.albedo = lerp(s.albedo, float3(.72, .77, .84), k); s.smooth = lerp(s.smooth, .35, k); s.metal *= 1 - k; s.emission *= 1 - k * .8; s.thin *= 1 - k;
    }
}
#endif
