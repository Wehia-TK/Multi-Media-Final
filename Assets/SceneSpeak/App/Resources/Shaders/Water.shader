// Pond and fountain water. A flow map carries the ripples; two offset phases are blended so the pattern never visibly resets.
Shader "SceneSpeak/Water"
{
    Properties { _BaseColor("Colour", Color) = (.05,.2,.25,1) _Flow("Flow map", 2D) = "gray" {} _Size("Size", Vector) = (6,4.5,0,0) _Shore("Natural shore", Float) = 1 _Form("0 round, 1 lake, 2 river, 3 pool", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        HLSLINCLUDE
        #include "Spk.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Size; float _Shore, _Form;
        CBUFFER_END
        TEXTURE2D(_Flow); 
        struct A { float4 p : POSITION; }; struct V2F { float4 clip : SV_POSITION; float3 P : TEXCOORD0; float2 q : TEXCOORD1; };
        V2F Vert(A i) { V2F o; o.P = TransformObjectToWorld(i.p.xyz); o.q = i.p.xz; o.clip = TransformWorldToHClip(o.P); return o; }
        /// 1 in the middle, 0 at the waterline.
        float Depth(float2 q, float2 P)
        {
            if (_Form > 2.5) return .9;
            if (_Form > 1.5) return (1 - abs(q.y) / (_Size.y * .5) * (1.12 + .10 * sin(P.x * .55 + P.y * .4) + .06 * sin(P.x * 1.3 - P.y * 1.1 + 2))) * 1.2; // its banks go on from one piece to the next
            if (_Form < .5) return 1 - dot(q, q) / (_Size.x * _Size.x * .25); 
            float2 u = q / (_Size.xy * .5); return 1 - length(u) * (1 + .12 * sin(atan2(u.y, u.x) * 3 + 1) + .06 * sin(atan2(u.y, u.x) * 7)) * 1.14;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            float Waves(float2 p) { return Fbm(p * 1.5) * .7 + Noise(p * 5) * .10; }
            float2 Slope(float2 p) { const float e = .04; return float2(Waves(p + float2(e, 0)) - Waves(p - float2(e, 0)), Waves(p + float2(0, e)) - Waves(p - float2(0, e))) / (2 * e); }
            float4 Frag(V2F i) : SV_Target
            {
                float wide = min(_Size.x, _Size.y), edge = .09 * min(1, 4.5 / wide); float d = Depth(i.q, i.P.xz); clip(d + edge); d *= max(1, wide / 6);
                float2 flow = SAMPLE_TEXTURE2D(_Flow, sampler_LinearRepeat, i.q / 8 + .5).rg * 2 - 1; if (_Form > 1.5 && _Form < 2.5) flow = normalize(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0)).xz) * 1.4 + flow * .4;
                float dist = distance(i.P, _WorldSpaceCameraPos), calm = 1 / (1 + dist * dist * .012); float t = _Time.y * .22, a = frac(t), b = frac(t + .5), w = abs(a - .5) * 2;
                float2 n = lerp(Slope(i.P.xz - flow * a * 1.6), Slope(i.P.xz - flow * b * 1.6 + 5.3), w) * .13 * (.7 + _Wind * .4) * calm; if (_Wet > 0) n += Ripples(i.P.xz * 2, _Time.y) * .25 * _Wet;
                float3 N = normalize(float3(-n.x, 1, -n.y)), V = GetWorldSpaceNormalizeViewDir(i.P); float bank = smoothstep(.02, -.03, d) * _Shore;
                Surf s; s.metal = 0; s.occ = 1; s.thin = 0; s.emission = 0;
                float bed = Cells(i.P.xz * 5 + n * .4).x; float3 shallow = float3(.24, .22, .14) * (.6 + bed) , deep = _BaseColor.rgb * .55 + float3(.01, .035, .04);
                s.albedo = lerp(shallow, deep, saturate(d * 2.6)); float foam = smoothstep(.075, .0, d) * smoothstep(.35, .6, Noise(i.P.xz * 9 - flow * _Time.y * .4)); s.albedo = lerp(s.albedo, .75, foam * .6 * (1 - bank)); s.smooth = .97;
                if (_Snow > .5) { s.albedo = lerp(s.albedo, float3(.6, .72, .8), .7); N = normalize(lerp(N, float3(0, 1, 0), .85)); }
                float3 mud = float3(.16, .115, .07) * (.7 + .5 * Noise(i.P.xz * 14)); s.albedo = lerp(s.albedo, mud, bank); s.smooth = lerp(s.smooth, .45, bank);
                float3 c = Shade(s, i.P, N, i.clip);
                if (_MirrorOn > .5 && _ScreenEffects > .5)
                {
                    float f = .03 + .97 * pow(1 - saturate(dot(N, V)), 4); float2 uv = GetNormalizedScreenSpaceUV(i.clip) + N.xz * .09;
                    float3 m = SAMPLE_TEXTURE2D_LOD(_SpkMirror, sampler_LinearClamp, uv, 0).rgb; float3 H = normalize(V + _SunDir.xyz); float glint = pow(saturate(dot(N, H)), 700) * 14 * SAMPLE_TEXTURE2D_LOD(_SpkShadow, sampler_LinearClamp, GetNormalizedScreenSpaceUV(i.clip), 0).r;
                    c = lerp(c, lerp(s.albedo * SkyDiffuse(float3(0, 1, 0)), m, f) + glint * _SunCol.rgb, 1 - bank);
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass { Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            float Frag(V2F i) : SV_Target { clip(Depth(i.q, i.P.xz) + .09 * min(1, 4.5 / min(_Size.x, _Size.y))); return i.clip.z; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V2F i) : SV_Target { clip(Depth(i.q, i.P.xz) + .09 * min(1, 4.5 / min(_Size.x, _Size.y))); return float4(0, 1, 0, 0); }
            ENDHLSL }
    }
}
