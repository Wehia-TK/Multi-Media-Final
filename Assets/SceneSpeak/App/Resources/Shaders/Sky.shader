// Procedural sky: gradient, sun, drifting clouds lit by the sun, stars and a moon.
Shader "SceneSpeak/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Spk.hlsl"
            struct V2F { float4 clip : SV_POSITION; float3 d : TEXCOORD0; };
            V2F Vert(float4 p : POSITION) { V2F o; o.clip = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float4 Frag(V2F i) : SV_Target
            {
                float3 d = normalize(i.d); float3 c = SkyGradient(float3(d.x, max(d.y, 0), d.z)); float s = dot(d, _SunDir.xyz);
                c += _SunCol.rgb * (1 - _Night) * smoothstep(.99955, .99975, s) * 25 * (1 - _CloudAmount);
                if (d.y > 0)
                {
                    if (_Night > 0)
                    {
                        float3 a = abs(d); float2 uv = a.y > max(a.x, a.z) ? d.xz / a.y : a.x > a.z ? d.zy / a.x + 3 : d.xy / a.z + 7; float2 q = uv * 95, id = floor(q); float2 h = Hash22(id); float star = step(.93, h.x) * smoothstep(.11, 0, length(frac(q) - .3 - .4 * h.yx));
                        c += star * (.5 + .8 * h.y) * (.75 + .25 * sin(_Time.y * 3 + h.x * 90)) * _Night * smoothstep(0, .3, d.y);
                        float m = dot(d, _MoonDir.xyz); float disc = smoothstep(.9993, .99945, m); c = lerp(c, float3(1.5, 1.5, 1.35) * (.75 + .4 * Fbm(d.xy * 60)), disc * _Night); c += float3(.35, .42, .6) * pow(saturate(m), 220) * .5 * _Night;
                    }
                    float2 p = d.xz / (d.y + .13) * 1.3 + _Time.y * .006 * float2(1, .4); float n = Fbm(p + Fbm(p * 2.1) * .35); float lo = lerp(.52, .22, _CloudAmount); float cloud = smoothstep(lo, lo + .28, n) * smoothstep(.01, .16, d.y);
                    float2 toSun = _SunDir.xz * .16; float shade = saturate((n - Fbm(p + toSun + Fbm((p + toSun) * 2.1) * .35)) * 2.2 + .55);
                    float3 lit = lerp(_SkyHorizon.rgb * .55, _SkyHorizon.rgb * .7 + _SunCol.rgb * .34, shade); lit += _SunCol.rgb * pow(saturate(s), 14) * .4 * (1 - cloud); lit = lerp(lit, _SkyHorizon.rgb * (.5 + .35 * shade), _CloudAmount * .8);
                    c = lerp(c, lit, cloud * .92);
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
