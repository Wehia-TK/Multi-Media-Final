// Full-screen passes used by ScreenEffects.cs: PCSS shadows, GTAO, a depth-aware blur and volumetric light.
Shader "Hidden/SceneSpeak/Effects"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #include "Spk.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _BlurDir; float _AoRadius, _LightSize, _Haze, _HazeSun; int _Taps, _Steps; int _LampCount; float4 _LampPos[16], _LampCol[16];
        float Ign(float2 p) { return frac(52.9829189 * frac(dot(p, float2(.06711056, .00583715)))); }
        float RawDepth(float2 uv) { return SampleSceneDepth(uv); }
        bool IsSky(float d) { return d < 1e-7; }
        float3 WorldAt(float2 uv, float d) { return ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP); }
        float2 Vogel(int i, int n, float phi) { float r = sqrt((i + .5) / n), a = i * 2.39996323 + phi; float s, c; sincos(a, s, c); return float2(c, s) * r; }
        int Cascade(float3 P)
        {
        #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
            return (int)ComputeCascadeIndex(P);
        #else
            return 0;
        #endif
        }
        ENDHLSL
        Pass // 0: percentage-closer soft shadows
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float d = RawDepth(uv); if (IsSky(d)) return 1;
                float3 P = WorldAt(uv, d), N = normalize(SampleSceneNormals(uv)); if (dot(N, _SunDir.xyz) < -.3) return dot(N, _SunDir.xyz) < -.6 ? 0 : 1;
                float fade = GetMainLightShadowFade(P); if (fade >= 1) return 1;
                int k = Cascade(P); float4x4 M = _MainLightWorldToShadow[k]; float3 q = mul(M, float4(P + N * (.012 + .012 * k), 1)).xyz;
                float perMetre = length(M[0].xyz), zPerMetre = length(M[2].xyz), phi = Ign(i.positionCS.xy) * 6.2831853;
                // 1. Average the depth of whatever blocks the light nearby.
                float search = .16 * perMetre, sum = 0, hits = 0; int n = _Taps;
                for (int a = 0; a < n; a++) { float z = SAMPLE_TEXTURE2D_LOD(_MainLightShadowmapTexture, sampler_PointClamp, q.xy + Vogel(a, n, phi) * search, 0).r; if (z > q.z + .02 * zPerMetre) { sum += z; hits++; } }
                if (hits < .5) return 1;
                // 2. The further the blocker, the wider the penumbra. 3. Filter over that width.
                float gap = max(sum / hits - q.z, 0) / zPerMetre, width = clamp(gap * _LightSize, .010, .34), lit = 0;
                for (int b = 0; b < _Taps; b++) lit += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(q.xy + Vogel(b, _Taps, phi) * width * perMetre, q.z + width * .12 * zPerMetre)).r;
                return lerp(lit / _Taps, 1, fade);
            }
            ENDHLSL
        }
        Pass // 1: ground-truth ambient occlusion (Jimenez et al. 2016), two slices
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            float3 ViewAt(float2 uv) { return mul(UNITY_MATRIX_V, float4(WorldAt(uv, RawDepth(uv)), 1)).xyz; }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float d = RawDepth(uv); if (IsSky(d)) return 1;
                float3 P = mul(UNITY_MATRIX_V, float4(WorldAt(uv, d), 1)).xyz, V = normalize(-P), N = normalize(mul((float3x3)UNITY_MATRIX_V, SampleSceneNormals(uv)));
                float noise = Ign(i.positionCS.xy), jitter = Hash(i.positionCS.xy); float2 proj = float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11)) * .5;
                float2 radius = min(_AoRadius * proj / -P.z, .16); float total = 0; const int SL = 2, ST = 5;
                for (int s = 0; s < SL; s++)
                {
                    float phi = (s + noise) * 3.14159265 / SL; float2 w; sincos(phi, w.y, w.x);
                    float3 D = float3(w, 0), O = D - dot(D, V) * V, A = normalize(cross(D, V)), pn = N - A * dot(N, A); float len = max(length(pn), 1e-4), cn = saturate(dot(pn, V) / len), g = sign(dot(O, pn)) * acos(cn);
                    float2 horizon = -1;
                    for (int side = 0; side < 2; side++) for (int t = 0; t < ST; t++)
                    {
                        float f = (t + jitter) / ST; f = f * f + .015; float2 at = uv + (side ? 1 : -1) * w * float2(1, 1) * f * radius; if (any(at != saturate(at))) break;
                        float3 delta = ViewAt(at) - P; float l = length(delta); float c = dot(delta / max(l, 1e-5), V); c = lerp(-1, c, saturate(1.6 - l / _AoRadius * 1.3)); horizon[side] = max(horizon[side], c);
                    }
                    float h1 = g + max(-acos(horizon.x) - g, -1.5707963), h2 = g + min(acos(horizon.y) - g, 1.5707963), sg = sin(g);
                    total += len * .25 * ((cn + 2 * h1 * sg - cos(2 * h1 - g)) + (cn + 2 * h2 * sg - cos(2 * h2 - g)));
                }
                float ao = saturate(total / SL); return pow(lerp(1, ao, saturate(3 - -P.z / 20)), 1.25);
            }
            ENDHLSL
        }
        Pass // 2: blur along one axis without crossing depth edges
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float z = LinearEyeDepth(RawDepth(uv), _ZBufferParams); float4 sum = 0; float w = 0;
                for (int k = -3; k <= 3; k++) { float2 at = uv + _BlurDir.xy * k; float dz = abs(LinearEyeDepth(RawDepth(at), _ZBufferParams) - z); float x = exp(-k * k * .16) * saturate(1 - dz / (z * _BlurDir.z)); sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, at, 0) * x; w += x; }
                return sum / max(w, 1e-4);
            }
            ENDHLSL
        }
        Pass // 3: volumetric light, marched through the shadow map; rgb is scattered light, a is what remains of the background
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float raw = RawDepth(uv); float3 O = _WorldSpaceCameraPos, E = WorldAt(uv, IsSky(raw) ? 1e-6 : raw), D = E - O; float L = length(D); D /= L; float len = min(L, 70), dt = len / _Steps, t = dt * Ign(i.positionCS.xy);
                float g = .62, mu = dot(D, _SunDir.xyz), phase = (1 - g * g) / (12.566 * pow(1 + g * g - 2 * g * mu, 1.5)) + .03; float3 light = 0; float T = 1;
                for (int s = 0; s < _Steps; s++, t += dt)
                {
                    float3 P = O + D * t; float dens = _Haze * exp(-max(P.y, 0) * .13); float3 q = mul(_MainLightWorldToShadow[Cascade(P)], float4(P, 1)).xyz;
                    float lit = any(q.xy != saturate(q.xy)) || t > _MainLightShadowParams.z + 200 ? 1 : SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, q).r;
                    float a = exp(-dens * dt); light += T * (1 - a) * (_SunCol.rgb * lit * phase * _HazeSun + (_SkyHorizon.rgb * .75 + _SkyTop.rgb * .25)); T *= a;
                }
                // Lamps: the light scattered along a ray from a point source has a closed form.
                for (int k = 0; k < _LampCount; k++) { float3 to = _LampPos[k].xyz - O; float b = dot(to, D), h = max(sqrt(max(dot(to, to) - b * b, 0)), .06); light += _LampCol[k].rgb * (atan((len - b) / h) - atan(-b / h)) / h * (.010 + _Haze * .25) * saturate(1 - h / _LampPos[k].w); }
                if (IsSky(raw)) T = lerp(T, 1, .6 * saturate(D.y * 4)); return float4(light * (IsSky(raw) ? saturate(1 - D.y * 1.5) * .8 + .2 : 1), T);
            }
            ENDHLSL
        }
        Pass // 4: add the volumetric result
        {
            Blend One SrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0); }
            ENDHLSL
        }
    }
}
