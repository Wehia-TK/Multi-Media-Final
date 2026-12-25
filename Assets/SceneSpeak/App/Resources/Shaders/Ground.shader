// The ground: tessellated by distance and displaced by a height function, so cobbles, grass, sand and snow have real relief.
Shader "SceneSpeak/Ground"
{
    Properties { _Kind("Kind", Float) = 0 _Tess("Tessellation", Float) = 14 _Extent("Indoor floor half size", Float) = 20 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Spk.hlsl"
        #pragma target 4.6
        CBUFFER_START(UnityPerMaterial)
        float _Kind, _Tess, _Extent;
        CBUFFER_END
        #define KIND(n) (abs(_Kind - (n)) < .5)   // 0 grass, 1 wood floor, 2 paving, 3 sand, 4 snow

        struct A { float4 p : POSITION; };
        struct C { float3 P : INTERNALTESSPOS; };
        struct T { float e[3] : SV_TessFactor; float i : SV_InsideTessFactor; };
        struct V2F { float4 clip : SV_POSITION; float3 P : TEXCOORD0; float flatP : TEXCOORD1; };

        /// Same formula as Nature.Hills. The land opens up as the scene grows, and the hills around it get higher.
        float Hills(float2 p) { float r = length(p); return smoothstep(_Reach, _Reach + 54, r) * (2 + 15 * Fbm(p * .021 + 3.7)) * (1 + (_Reach - 44) * .006); }
        /// Height in metres, never above zero inside the build area, so objects always stand on y = 0.
        float Relief(float2 p, float mask)
        {
            float h = 0;
            if (KIND(2)) h = (smoothstep(0, .16, Cells(p * 1.7).x) - 1) * .035 + (Noise(p * 9) - 1) * .006;
            else if (KIND(3)) h = (sin(p.x * 3.2 + p.y * .8 + Fbm(p * .5) * 7) * .5 - .5) * .04 + (Fbm(p * .6) - 1) * .08;
            else if (KIND(4)) h = (Fbm(p * .8) - 1) * .10 + (Noise(p * 6) - 1) * .012;
            else if (KIND(0)) h = (Fbm(p * 1.1) - 1) * .09;
            if (_Snow > 0 && !KIND(1)) h = lerp(h, (Fbm(p * .8) - 1) * .07, _Snow * .8);
            return h * (1 - mask * .85);
        }
        float Mask(float2 p) { float2 uv = p / (2 * _PrintHalf) + .5; return any(uv != saturate(uv)) ? 0 : SAMPLE_TEXTURE2D_LOD(_Footprint, sampler_LinearClamp, uv, 0).r; }

        C Vert(A i) { C o; o.P = TransformObjectToWorld(i.p.xyz); return o; }
        float Edge(float3 a, float3 b) { float3 m = (a + b) * .5; float most = max(abs(m.x), abs(m.z)) > _Reach + 57 ? 2 : 64; return clamp(_Tess * distance(a, b) * 2.2 / max(distance(m, _WorldSpaceCameraPos), 1.5), 1, most); } // the far ground is only a backdrop
        T Patch(InputPatch<C, 3> p) { T o; o.e[0] = Edge(p[1].P, p[2].P); o.e[1] = Edge(p[2].P, p[0].P); o.e[2] = Edge(p[0].P, p[1].P); o.i = (o.e[0] + o.e[1] + o.e[2]) / 3; return o; }
        [domain("tri")][partitioning("fractional_odd")][outputtopology("triangle_cw")][patchconstantfunc("Patch")][outputcontrolpoints(3)]
        C Hull(InputPatch<C, 3> p, uint id : SV_OutputControlPointID) { return p[id]; }
        [domain("tri")]
        V2F Domain(T t, const OutputPatch<C, 3> p, float3 b : SV_DomainLocation)
        {
            V2F o; o.P = p[0].P * b.x + p[1].P * b.y + p[2].P * b.z; float far = saturate(distance(o.P, _WorldSpaceCameraPos) / 45);
            o.flatP = 0; o.P.y += Relief(o.P.xz, Mask(o.P.xz)) * (1 - far) + Hills(o.P.xz); o.clip = TransformWorldToHClip(o.P); return o;
        }
        float3 HillNormal(float2 p, float3 N)
        {
            const float E = .5; float x = Hills(p + float2(E, 0)) - Hills(p - float2(E, 0)), z = Hills(p + float2(0, E)) - Hills(p - float2(0, E));
            return normalize(float3(-x, 2 * E, -z) + float3(N.x, 0, N.z) * .4);
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma hull Hull
            #pragma domain Domain
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            float4 Frag(V2F i) : SV_Target
            {
                float2 p = i.P.xz; float3 P = i.P, N = Bump(float3(0, 1, 0), P, Relief(p, Mask(p)), 1); if (length(p) > _Reach - 1) N = HillNormal(p, N); Surf s; s.metal = 0; s.occ = 1; s.thin = 0; s.emission = 0; s.smooth = .12; float big = Fbm(p * .18), d = distance(P, _WorldSpaceCameraPos), near = saturate(1.3 - d / 26); float mirror = 0;
                float r = length(p); float3 grass = lerp(float3(.10, .17, .045), float3(.23, .27, .085), big) * (.75 + .5 * Fbm(p * 2.3)) * lerp(1, .7 + .6 * Noise(p * 26), near);
                s.albedo = grass;
                if (KIND(1) && r < _Reach + 2) // parquet
                {
                    float2 q = float2(p.x / 1.5, p.y / .19); float row = floor(q.y); q.x += Hash(float2(row, 5)); float2 id = float2(floor(q.x), row), f = frac(q); float v = Hash(id);
                    float grain = Noise(float2(p.x * 3 + v * 50, p.y * 55)) * .6 + Noise(float2(p.x * 12 + v * 9, p.y * 190)) * .4; float gap = smoothstep(0, .02, min(f.x, 1 - f.x) * 1.5 / .19) * smoothstep(0, .045, min(f.y, 1 - f.y)); gap = lerp(.75, gap, near);
                    s.albedo = lerp(float3(.30, .17, .085), float3(.52, .33, .18), v * .6 + grain * .4) * lerp(.35, 1, gap); s.smooth = .62 + .12 * grain; N = Bump(float3(0, 1, 0), P, gap * .0015 + grain * .0003, 1); mirror = .55 * gap;
                    float edge = smoothstep(_Extent + .6, _Extent, max(abs(p.x), abs(p.y))); s.albedo = lerp(grass, s.albedo, edge); s.smooth = lerp(.12, s.smooth, edge); mirror *= edge;
                }
                else if (KIND(2)) { float2 c = Cells(p * 1.7); float path = smoothstep(_Reach - 1, _Reach - 6, r); float stone = smoothstep(.02, .10, c.x); float3 k = lerp(float3(.17, .16, .11), float3(.36, .34, .31) * (.7 + .6 * c.y) * (.8 + .4 * Noise(p * 22)), stone); s.albedo = lerp(grass, k, path); s.occ = lerp(1, lerp(.45, 1, stone), path); s.smooth = .25; }
                else if (KIND(3)) { s.albedo = float3(.72, .57, .37) * (.82 + .3 * big) * lerp(1, .88 + .24 * Noise(p * 120), near); s.smooth = .1; }
                else if (KIND(4)) { s.albedo = float3(.86, .9, .96) * (.94 + .08 * big); s.smooth = .3 + .5 * step(.985, Hash(floor(p * 90))) * near; }
                if (KIND(0) || r > _Reach) { float bare = smoothstep(.62, .75, Fbm(p * .55 + 9)); s.albedo = lerp(s.albedo, float3(.20, .145, .085), bare * .5 * step(r, _Reach + 16)); s.occ *= .8 + .2 * Noise(p * 8); }
                float3 flatN = N; if (!KIND(1)) Weather(s, N, P);
                float puddle = KIND(1) ? 0 : _Wet * smoothstep(.55, .63, Fbm(p * .42 + 2)) * smoothstep(_Reach - 1, _Reach - 6, r) * (1 - _Snow);
                if (puddle > 0) { s.albedo *= 1 - .6 * puddle; s.smooth = lerp(s.smooth, .97, puddle); float2 w = Ripples(p * 1.6, _Time.y) * .12; N = normalize(lerp(N, float3(w.x, 1, w.y), puddle)); mirror = max(mirror, puddle); }
                float3 c = Shade(s, P, N, i.clip);
                if (mirror > 0 && _MirrorOn > .5 && _ScreenEffects > .5)
                {
                    float3 V = GetWorldSpaceNormalizeViewDir(P); float f = .04 + .96 * pow(1 - saturate(dot(N, V)), 5); float2 uv = GetNormalizedScreenSpaceUV(i.clip) + N.xz * .05; float blur = KIND(1) ? .0035 : .0008; float3 m = 0;
                    for (int k = 0; k < 5; k++) m += SAMPLE_TEXTURE2D_LOD(_SpkMirror, sampler_LinearClamp, uv + float2(cos(k * 1.257), sin(k * 1.257)) * blur, 0).rgb; m /= 5;
                    c += (m - SkyReflection(reflect(-V, N), 1 - s.smooth) * .5) * f * mirror * (KIND(1) ? 1.4 : 1);
                    c = max(c, 0);
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma hull Hull
            #pragma domain Domain
            #pragma fragment Frag
            float Frag(V2F i) : SV_Target { return i.clip.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma hull Hull
            #pragma domain Domain
            #pragma fragment Frag
            float4 Frag(V2F i) : SV_Target { return float4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
