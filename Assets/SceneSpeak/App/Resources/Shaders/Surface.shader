// Everything that isn't ground, water or sky. The material is described by a procedural pattern instead of textures.
Shader "SceneSpeak/Surface"
{
    Properties
    {
        _BaseColor("Colour", Color) = (.6,.6,.6,1) _Second("Second colour", Color) = (.2,.2,.2,1)
        _Pattern("Pattern", Float) = 0 _Scale("Pattern scale", Float) = 1 _Bump("Relief", Float) = 1
        _Road("Road: lanes, cycle lanes, crossing road", Vector) = (2,0,0,0) _Smooth("Smoothness", Range(0,1)) = .3 _Metal("Metal", Range(0,1)) = 0
        [HDR] _Glow("Emission", Color) = (0,0,0,1) _LeafTex("Leaf mask", 2D) = "white" {} [Enum(Off,0,Back,2)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Spk.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Second, _Glow, _Road; float _Pattern, _Scale, _Bump, _Smooth, _Metal, _Cull;
        CBUFFER_END
        TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);
        #define LEAF 6
        #define PATTERN(n) (abs(_Pattern - (n)) < .5)
        #define CARD (PATTERN(LEAF) || PATTERN(14))   // alpha-masked

        struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float2 root : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V2F { float4 clip : SV_POSITION; float3 P : TEXCOORD0; float3 N : TEXCOORD1; float3 local : TEXCOORD2; float3 localN : TEXCOORD3; float4 c : COLOR; float2 uv : TEXCOORD4; };

        float3 WindShift(float3 P, float sway)
        {
            float t = _Time.y; float gust = sin(t * .9 + P.x * .25 + P.z * .2) * .6 + sin(t * 2.3 + P.x * .9) * .25;
            float3 d = float3(gust, 0, gust * .5) * .09 * sway; d += .018 * sway * sin(t * float3(5.1, 6.3, 4.7) + P.yzx * 7);
            return d * _Wind;
        }
        V2F Vert(A i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            V2F o; o.P = TransformObjectToWorld(i.p.xyz);
            // Vertex alpha below one marks how far a leaf or twig swings.
            if (PATTERN(LEAF) || PATTERN(7)) o.P += WindShift(o.P, 1 - i.c.a);
            if (PATTERN(14)) // grass: hidden where something stands and under snow
            {
                float2 root = i.root + UNITY_MATRIX_M._m03_m23; float2 uv = root / (2 * _PrintHalf) + .5; float taken = any(uv != saturate(uv)) ? 0 : SAMPLE_TEXTURE2D_LOD(_Footprint, sampler_LinearClamp, uv, 0).r;
                float keep = step(taken, .04) * (1 - .75 * _Snow); keep *= step(length(root), _Reach); float gone = length(root - _WorldSpaceCameraPos.xz); keep *= saturate((38 - gone * (.75 + .5 * i.c.r)) / 9); o.P = lerp(float3(root.x, -.2, root.y), o.P, keep); o.P += WindShift(o.P, 1 - i.c.a) * .6;
            }
            o.N = TransformObjectToWorldNormal(i.n); float s = length(UNITY_MATRIX_M._m00_m10_m20);
            o.local = i.p.xyz * s; o.localN = i.n; o.c = i.c; o.uv = i.uv; o.clip = TransformWorldToHClip(o.P); return o;
        }
        void Cut(V2F i)
        {
            if (!CARD) return;
            float a = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv).a;
            clip(a - .42);
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            /// A painted line of half width w, smoothed and faded when it gets thinner than a pixel.
            float Band(float d, float w) { float f = max(fwidth(d), 1e-4); f = min(f, .6); return saturate((w - abs(d)) / f + .5) * min(1, 2 * w / f); }
            /// Chooses the two axes that best face the surface, for bricks and tiles.
            float2 Planar(float3 p, float3 n) { n = abs(n); return n.y > .7 ? p.xz : n.x > n.z ? p.zy : p.xy; }

            /// Interior mapping: finds where the view ray meets a virtual room behind the glass, so every window has depth.
            float3 Room(float3 p, float3 dir, float3 n, out float lit)
            {
                float3 side = abs(n.x) > abs(n.z) ? float3(0, 0, 1) : float3(1, 0, 0);
                float2 cell = float2(1.5, 2.8); float2 uv = float2(dot(p, side), p.y - .6); float2 id = floor(uv / cell); float2 q = frac(uv / cell) * cell;
                float seed = Hash(id + dot(n, float3(3, 7, 11)) * 5 + floor(UNITY_MATRIX_M._m03_m23 * 3));
                float3 d = float3(dot(dir, side), dir.y, -dot(dir, n)); d.z = max(d.z, .05); const float depth = 2.4;
                // An almost level ray keeps its sign: flipping it would put the hit point far behind the viewer.
                float2 ray = d.xy > 0 ? max(d.xy, 1e-4) : min(d.xy, -1e-4);
                float tx = ((d.x > 0 ? cell.x : 0) - q.x) / ray.x, ty = ((d.y > 0 ? cell.y : 0) - q.y) / ray.y, tz = depth / d.z;
                float t = min(tz, min(tx, ty)); float3 h = float3(q, 0) + d * t;
                float3 wall = lerp(float3(.75, .68, .58), float3(.5, .62, .7), Hash(id + 3.1)); float3 c = t == ty ? (d.y > 0 ? .85 : float3(.35, .24, .16)) : wall * (t == tz ? .9 : .7);
                if (t == tz) { float2 b = h.xy; if (b.y < 1 && b.x > .25 && b.x < 1.05) c = lerp(float3(.25, .18, .14), float3(.2, .3, .36), Hash(id + 9)); if (abs(b.x - .75) < .28 && abs(b.y - 1.75) < .2) c = float3(.6, .3, .2); }
                c *= lerp(1, .45, saturate(h.z / depth));
                float curtain = step(.62, Hash(id + 21)) * smoothstep(.42, .40, abs(abs(q.x / cell.x - .5) - .45)); c = lerp(c, .8, curtain * .8);
                lit = step(1 - .62 * _Night, seed) ; return c;
            }

            float4 Frag(V2F i, bool front : SV_IsFrontFace) : SV_Target
            {
                Cut(i);
                float3 N = normalize(i.N) * (front || CARD ? 1 : -1), P = i.P, p = i.local * _Scale, ln = normalize(i.localN); Surf s;
                s.albedo = _BaseColor.rgb; s.metal = _Metal; s.smooth = _Smooth; s.occ = 1; s.thin = 0; s.emission = _Glow.rgb;
                float h = 0;
                if (PATTERN(1)) // wood: growth rings stretched along the longest direction, plus pores
                {
                    float3 q = p * float3(1.2, 9, 9); float ring = Noise3(q + Fbm3(p * 1.7) * 2.5); float grain = frac(ring * 5); grain = smoothstep(0, .5, grain) * smoothstep(1, .75, grain);
                    float pore = Noise3(p * float3(9, 160, 160)); s.albedo *= lerp(.62, 1.12, grain * .7 + pore * .3); s.smooth += (grain - .5) * .12; h = (grain * .5 + pore * .5) * .0007;
                }
                else if (PATTERN(2)) // woven cloth
                {
                    float2 q = Planar(p, ln) * 170; float weave = sin(q.x) * sin(q.y) * .5 + .5; float fade = saturate(1.4 - fwidth(q.x) * .7);
                    float fold = Fbm3(p * 4); s.albedo *= lerp(1, .72 + .5 * weave, fade) * (.85 + .3 * fold); h = weave * .0009 * fade + fold * .006; 
                    float3 V = GetWorldSpaceNormalizeViewDir(P); s.albedo += s.albedo * pow(1 - saturate(dot(N, V)), 3) * .7; // soft fuzz at grazing angles
                }
                else if (PATTERN(3)) { float b = Noise3(p * float3(4, 260, 260)); s.albedo *= .9 + .15 * b; s.smooth -= b * .15; h = b * .00015; } // brushed metal
                else if (PATTERN(4)) { float n = Fbm3(p * 5), g = Noise3(p * 90); s.albedo *= .8 + .32 * n + .08 * g; h = n * .006 + g * .0012; s.occ = .85 + .15 * n; } // concrete and plaster
                else if (PATTERN(5)) // brick facade with a weathered base
                {
                    float2 q = Planar(p, ln) / float2(.42, .16); q.x += floor(q.y) * .5; float2 f = abs(frac(q) - .5) * float2(.42, .16); float2 e = float2(.21, .08) - f; float mortar = smoothstep(.004, .012, min(e.x, e.y));
                    float n = Hash(floor(q)); float3 brick = s.albedo * (.72 + .5 * n) * (.85 + .3 * Noise3(p * 40)); float fade = saturate(1.6 - fwidth(q.y) * 1.6);
                    float3 mean = s.albedo * .97; float3 col = lerp(float3(.56, .54, .5) * (.6 + .4 * dot(s.albedo, .33)), brick, mortar); if (abs(ln.y) < .5) s.albedo = lerp(mean, col, fade);
                    s.albedo *= lerp(.75, 1, smoothstep(0, 1.6, P.y)) * (.85 + .25 * Fbm(P.xz * .7 + P.y * .5)); h = mortar * .006 * fade; s.smooth = .15 + .1 * n;
                }
                else if (CARD)
                {
                    float vein = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv).r; s.albedo *= (.55 + .6 * vein) * lerp(float3(.8, .95, .7), float3(1.25, 1.12, .8), i.c.r) * lerp(.45, 1.1, i.c.g); s.thin = .55; s.occ = lerp(.45, 1, i.c.g); s.smooth = .32;
                }
                else if (PATTERN(7)) { float q = Fbm3(p * float3(14, 2.5, 14)); float crack = abs(q - .45) * 6; s.albedo *= .45 + .8 * saturate(crack); h = saturate(crack) * .012; s.occ = .6 + .4 * saturate(crack); } // bark
                else if (PATTERN(8)) { float n = Fbm3(p * 3.5), v = Fbm3(p * 14); float moss = smoothstep(.45, .75, N.y * .7 + n * .5) * .75; s.albedo *= .6 + .8 * v; s.albedo = lerp(s.albedo, float3(.20, .27, .10), moss); h = n * .05 + v * .014; s.occ = .7 + .3 * v; } // mossy rock
                else if (PATTERN(9)) { float f = Noise3(p * 900); s.albedo *= .92 + .16 * f; } // car paint flakes, under a gloss coat
                else if (PATTERN(10)) // window with a room behind it
                {
                    float3 V = GetWorldSpaceNormalizeViewDir(P); float3x3 toLocal = (float3x3)UNITY_MATRIX_I_M; float lit; float3 room = Room(i.local, normalize(mul(toLocal, -V)), ln, lit);
                    s.albedo = .015; s.smooth = .96; s.metal = 0; float f = .9 * pow(1 - saturate(dot(N, V)), 4);
                    s.emission = room * (1 - f) * (.22 * (_SkyTop.rgb + _SkyHorizon.rgb) + lit * float3(2.1, 1.45, .8)) ;
                }
                else if (PATTERN(11)) // asphalt with painted lanes, cycle lanes and pavements; _Road: lanes, cycle lanes, and the same of the road that crosses it
                {
                    float2 q = i.local.xz / max(1e-4, length(UNITY_MATRIX_M._m00_m10_m20)), a = abs(q); float n = Noise(q * 70), wear = Fbm(q * 2.2); s.albedo = .055 + .05 * n + .03 * wear; h = n * .003; s.smooth = .22 + .2 * wear;
                    bool dirt = _Scale > 1.5 && _Scale < 2.5; if (_Scale > 2.5) s.albedo = _BaseColor.rgb * (.45 + .3 * n + .2 * wear); // _Scale 2 is a dirt track, 3 is painted
                    const float LANE = 3.4, BIKE = 1.6, WALK = 1.1; float hz = _Road.x * LANE * .5 + _Road.y * BIKE + WALK, mark = 0; bool walk;
                    if (_Road.z > .5)
                    {
                        float2 e = float2(_Road.z * LANE * .5 + _Road.w * BIKE + WALK, hz) - a; walk = e.x < WALK && e.y < WALK; // distance to the edges
                        mark = Band(e.x - .55, .4) * step(WALK + .15, e.y) * Band(frac(a.y / .95) * .95 - .475, .24) + Band(e.y - .55, .4) * step(WALK + .15, e.x) * Band(frac(a.x / .95) * .95 - .475, .24);
                    }
                    else
                    {
                        walk = a.y > hz - WALK; float side = _Road.x * LANE * .5, odd = fmod(_Road.x, 2) * .5, k = round(q.y / LANE + odd), at = abs(k - odd) * LANE, off = abs(q.y - (k - odd) * LANE), dash = step(.45, frac(q.x / 5 + .25));
                        if (at < side - .5) mark = at < .1 && _Road.x > 2.5 ? Band(abs(q.y) - .13, .05) : Band(off, .06) * dash;
                        mark += Band(a.y - side + .1, .05);
                        if (_Road.y > .5 && a.y > side && !walk)
                        {
                            s.albedo = lerp(s.albedo, float3(.10, .27, .16) * (.8 + .4 * n), .85); mark = Band(a.y - side - .07, .06);
                            float2 b = float2(a.y - side - BIKE * .5, (frac(q.x / 14 + .5) - .5) * 14 * (q.y > 0 ? 1 : -1)); float2 w = float2(abs(b.x) - .3, b.y); // a bicycle every 14 metres
                            mark += Band(length(w) - .19, .03) + Band(b.y - .26, .03) * step(abs(b.x), .2) + Band(abs(b.x) - .3 + b.y * .55, .03) * step(abs(b.y - .13), .14) + Band(b.y - .4, .025) * step(abs(b.x - .2), .1);
                        }
                    }
                    if (dirt)
                    {   // two wheel ruts in each lane, with grass growing where no wheel goes
                        float d = abs(frac(q.y / LANE + fmod(_Road.x, 2) * .5) - .5) * LANE, soil = Fbm(q * 1.3), rut = _Road.z > .5 ? .5 : smoothstep(.34, .06, abs(d - .78 + (Fbm(q * float2(.35, .8)) - .5) * .5));
                        float green = walk ? .85 : smoothstep(.5, .72, Fbm(q * 1.7 + 7) + .12 - rut * .5) * .75; s.albedo = lerp(float3(.27, .18, .105), float3(.42, .31, .19), soil) * (.8 + .35 * n) * lerp(1, .72, rut);
                        s.albedo = lerp(s.albedo, float3(.17, .22, .07) * (.7 + .6 * n), green); s.smooth = .1; h = n * .006 - rut * .02; mark = 0;
                    }
                    s.albedo = lerp(s.albedo, .72, saturate(mark) * smoothstep(.72, .5, wear * .8 + n * .25));
                    if (walk && !dirt) { float2 t = abs(frac(q / .55) - .5); s.albedo = (.34 + .12 * Hash(floor(q / .55)) + .06 * n) * lerp(1, smoothstep(.5, .475, max(t.x, t.y)), saturate(1.5 - fwidth(q.x) * 8)); s.smooth = .2; }
                }
                else if (PATTERN(15)) // falling water: two sheets of streaks sliding down at different speeds
                {
                    float2 q = float2(dot(i.local.xz, float2(1, .35)), i.local.y); float t = _Time.y; float u = Fbm(float2(q.x * 3.1, q.y * .55 + t * 2.3)), v = Fbm(float2(q.x * 7.3 + 5, q.y * .9 + t * 3.4)); float foam = smoothstep(.34, .62, u * .6 + v * .5);
                    s.albedo = lerp(float3(.16, .30, .36), .88, foam); s.smooth = .85 - .5 * foam; s.thin = .4; h = (u + v) * .05; s.emission += _SkyHorizon.rgb * .05 * foam;
                }
                else if (PATTERN(16)) // lava: dark crust over a glow that creeps downhill
                {
                    float3 q = p * .9 + float3(0, _Time.y * .06, 0); float n = Fbm3(q * 1.3), c = abs(Fbm3(q * 2.1 + n) - .45); float hot = smoothstep(.16, .0, c); s.albedo = .035; s.smooth = .3; h = c * .1; s.emission += float3(3.4, .62, .05) * (hot + .12) * (.75 + .25 * sin(_Time.y * 1.3 + n * 9));
                }
                else if (PATTERN(17)) // meadow on a hill, the same colours as the ground
                {
                    float2 q = P.xz; float big = Fbm(q * .18); s.albedo = lerp(float3(.10, .17, .045), float3(.23, .27, .085), big) * (.75 + .5 * Fbm(q * 2.3)) * (.7 + .6 * Noise(q * 26)); s.albedo = lerp(s.albedo, float3(.24, .21, .17) * (.7 + .5 * Fbm3(p * 1.4)), smoothstep(.72, .5, N.y)); h = Fbm(q * 1.1) * .05; s.smooth = .12;
                }
                else if (PATTERN(19)) // a mountainside: meadow at the foot, layered rock, snow on top. _Scale 2 is a volcano
                {
                    bool fire = _Scale > 1.5; float big = Fbm3(p * .33), fine = Fbm3(p * 1.7); float y = p.y + (big - .5) * 7 + (fine - .5) * 2.5; float layer = Fbm3(p * float3(.35, 2.4, .35));
                    float3 rock = lerp(float3(.17, .16, .15), float3(.40, .38, .35), layer) * (.65 + .6 * fine) * (fire ? .5 : .85); rock = lerp(rock, float3(.045, .04, .04) * (.6 + fine), fire ? smoothstep(5, 8, y) : 0);
                    float2 q = P.xz; float3 grass = lerp(float3(.10, .17, .045), float3(.23, .27, .085), Fbm(q * .18)) * (.75 + .5 * Fbm(q * 2.3)) * (.7 + .6 * Noise(q * 26));
                    float g = smoothstep(fire ? 4.5 : 6, fire ? 2.5 : 3.5, y) * smoothstep(.45, .62, N.y + (fine - .5) * .3), w = fire ? 0 : smoothstep(11, 12.5, y) * smoothstep(.32, .5, N.y + (fine - .5) * .35);
                    s.albedo = lerp(lerp(rock, grass, g), float3(.82, .86, .90) * (.9 + .15 * fine), w); s.smooth = lerp(.14, .45, w); h = lerp(layer * .16 + fine * .12, fine * .04, max(g, w)); s.occ = .75 + .25 * fine;
                }
                else if (PATTERN(18)) // a whole facade seen from far away: the windows are drawn instead of modelled. _Scale 2 is a glass tower
                {
                    float3 q = i.local / max(1e-4, length(UNITY_MATRIX_M._m00_m10_m20)); float x = abs(ln.x) > .5 ? q.z : q.x, y = (q.y - 3.4) / 2.8, fy = frac(y) * 2.8; float2 id = float2(floor(x / 1.5), floor(y)); float fx = abs(frac(x / 1.5) - .5) * 1.5; bool glass = _Scale > 1.5;
                    float win = glass ? step(fx, .70) * step(.5, fy) : y < 0 ? step(.35, q.y) * step(q.y, 2.5) * step(fx, .62) : step(fx, .47) * step(.9, fy) * step(fy, 2.6); float seed = Hash(id + dot(ln, float3(3, 7, 11)) * 5 + floor(UNITY_MATRIX_M._m03_m23 * 3)); float band = glass ? 0 : y < 0 ? step(3.1, q.y) : step(fy, .25);
                    s.albedo *= .84; s.albedo = lerp(s.albedo, .42, band); s.albedo = lerp(s.albedo, .03, win); s.smooth = lerp(.2, .93, win); s.emission = win * (step(1 - .62 * _Night, seed) * float3(1.0, .68, .38) + .06 * (_SkyTop.rgb + _SkyHorizon.rgb));
                }
                else if (PATTERN(12)) { float2 q = Planar(p, ln) * float2(3.2, 4.2); q.x += floor(q.y) * .5; float2 f = frac(q); float n = Hash(floor(q)); s.albedo *= (.65 + .5 * n) * lerp(.55, 1.05, saturate(f.y * 1.8)); h = f.y * .02; s.occ = .55 + .45 * saturate(f.y * 2); } // roof tiles
                else if (PATTERN(13)) { float flick = Noise(float2(_Time.y * 1.4, 3)) ; float2 q = Planar(p, ln) * 3; float3 g = .5 + .5 * cos(float3(0, 2, 4) + Fbm(q + _Time.y * .15) * 6 + _Time.y * .2); s.emission = g * (.25 + .5 * flick) * (.35 + .9 * _Night); s.albedo = .02; s.smooth = .9; } // screen
                else { float n = Fbm3(p * 6); s.albedo *= .94 + .1 * n; s.smooth += (n - .5) * .08; }
                if (_Bump > 0 && h != 0) N = Bump(N, P, h, _Bump);
                if (!PATTERN(10)) Weather(s, N, P); s.smooth = saturate(s.smooth);
                float3 c = Shade(s, P, N, i.clip);
                if (PATTERN(9)) { float3 V = GetWorldSpaceNormalizeViewDir(P); float f = .04 + .96 * pow(1 - saturate(dot(N, V)), 5); c = c * (1 - f) + SkyReflection(reflect(-V, N), .05) * f; }
                if (PATTERN(11) && _Wet > 0 && _MirrorOn > .5 && _ScreenEffects > .5)
                {
                    float puddle = smoothstep(.42, .58, Fbm(P.xz * .55)) * _Wet; float2 r = Ripples(P.xz * 2, _Time.y) * .02; float3 V = GetWorldSpaceNormalizeViewDir(P);
                    float f = .04 + .96 * pow(1 - saturate(V.y), 4); c = lerp(c, SAMPLE_TEXTURE2D_LOD(_SpkMirror, sampler_LinearClamp, GetNormalizedScreenSpaceUV(i.clip) + r, 0).rgb, puddle * saturate(f + .12));
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            V2F VertShadow(A i) { V2F o = Vert(i); o.clip = TransformWorldToHClip(ApplyShadowBias(o.P, PATTERN(LEAF) ? _LightDirection : o.N, _LightDirection)); o.clip.z = min(o.clip.z, o.clip.w * UNITY_NEAR_CLIP_VALUE); return o; }
            float4 Frag(V2F i) : SV_Target { Cut(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float Frag(V2F i) : SV_Target { Cut(i); return i.clip.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V2F i, bool front : SV_IsFrontFace) : SV_Target { Cut(i); return float4(normalize(i.N) * (front || CARD ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
