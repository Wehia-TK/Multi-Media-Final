// Soft procedural particles. Mode 0 flame, 1 smoke, 2 drop streak, 3 snowflake or spray.
Shader "SceneSpeak/Particle"
{
    Properties { _Mode("Mode", Float) = 0 [Enum(One,1,SrcAlpha,5)] _Src("Src", Float) = 5 [Enum(One,1,OneMinusSrcAlpha,10)] _Dst("Dst", Float) = 10 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" } Blend [_Src] [_Dst] ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Spk.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Mode, _Src, _Dst;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; }; struct V2F { float4 clip : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 P : TEXCOORD1; };
            V2F Vert(A i) { V2F o; o.P = TransformObjectToWorld(i.p.xyz); o.clip = TransformWorldToHClip(o.P); o.c = i.c; o.uv = i.uv * 2 - 1; return o; }
            float4 Frag(V2F i) : SV_Target
            {
                float r = length(i.uv), a; float3 c = i.c.rgb;
                if (_Mode < .5) { float n = Fbm(i.uv * 1.6 + i.P.xz * 3 + float2(0, -_Time.y * 2.4)); a = saturate(1 - r - (n - .35) * .9) * i.c.a; return float4(c * a * a * 5, 1); }
                if (_Mode < 1.5) { float n = Fbm(i.uv * 1.3 + i.P.xy * .8 + _Time.y * .2); a = saturate(1 - r) * smoothstep(.2, .7, n + .25 * (1 - r)) * i.c.a; c *= SkyDiffuse(float3(0, 1, 0)) + _SunCol.rgb * .25; }
                else if (_Mode < 2.5) { a = saturate(1 - abs(i.uv.x)) * saturate(1 - abs(i.uv.y)) * i.c.a; c *= SkyDiffuse(float3(0, 1, 0)) * 1.6 + _SunCol.rgb * .15 + .05; }
                else { a = smoothstep(1, .3, r) * i.c.a; c *= SkyDiffuse(float3(0, 1, 0)) + _SunCol.rgb * .3 + .04; }
                if (_ScreenEffects > .5) { float scene = LinearEyeDepth(LoadSceneDepth(i.clip.xy), _ZBufferParams); a *= saturate((scene - i.clip.w) * (_Mode < 1.5 ? 2.5 : 12)); }
                return float4(c, a);
            }
            ENDHLSL
        }
    }
}
