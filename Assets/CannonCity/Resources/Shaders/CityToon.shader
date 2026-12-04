// Cannon City: the whole city in one material (MapView merges it into a few vertex-coloured chunks). The colour
// comes from the vertex, the surface from a kind in UV1.x, so walls get windows, shop fronts and floor lines,
// roofs tiles, streets asphalt grain, paving slabs, grass mowing stripes and water ripples, all procedural (no
// textures, nothing to download). _CCCity.x (CannonSettings.neon) turns the sunny cartoon town into a futuristic
// toy city: glowing roof trims, lit windows and shop signs, for URP bloom. Toon sun with real shadows, a sky-tinted
// shade, a toy bevel on every box edge, contact shade at the foot of walls and a haze into the sky colour.
// UV0: metres across the face; UV1: x kind, y face width, z face height, w see-through (1: dithered hole round the
// followed fighter, as in ToonLit).
Shader "CannonCity/City"
{
    Properties
    {
        _ShadowTint ("Shadow Tint", Color) = (0.60,0.58,0.86,1)
        _Wrap ("Light Wrap", Range(0,1)) = 0.35
        _Rim ("Rim", Range(0,1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _ShadowTint;
            half _Wrap;
            half _Rim;
        CBUFFER_END
        // The followed fighter in view space (FollowCamera): xy = view-space x/z and y/z, z = their depth, w = hole radius / depth (0 = off)
        float4 _CCSeeThrough;
        // CannonGame: x neon 0..1, y haze start (m), z haze end (m), w detail fade (pixels: patterns smaller than this
        // fade to their average colour, CannonSettings.detailFadePixels; 0 never)
        float4 _CCCity;
        half4 _CCSkyHorizon;

        // The cutaway (MapView.Cutaway): up to 8 large buildings in the way of the camera, faded to a ghost. Rect xy =
        // footprint min (x, z), zw = max; keep x = the share of their pixels still drawn (a dithered screen). Only
        // see-through boxes fade
        float4 _CCCutRect[8];
        float4 _CCCutKeep[8];
        float _CCCutCount;

        void CutawayClip(float3 positionWS, float2 pixel)
        {
            const float bayer4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            int2 p = int2(fmod(floor(pixel), 4.0));
            float bayer = (bayer4[p.y * 4 + p.x] + 0.5) / 16.0;
            [unroll]
            for (int k = 0; k < 8; k++)
            {
                float4 r = _CCCutRect[k];
                if (k < (int)_CCCutCount && positionWS.x > r.x && positionWS.x < r.z && positionWS.z > r.y && positionWS.z < r.w)
                    clip(_CCCutKeep[k].x - bayer);
            }
        }

        void SeeThroughClip(float3 positionWS, float2 pixel, float on)
        {
            if (on < 0.5) return;
            CutawayClip(positionWS, pixel);
            if (_CCSeeThrough.w <= 0.0) return;
            float3 pv = TransformWorldToView(positionWS);
            float depth = -pv.z;
            if (depth <= 0.01 || depth > _CCSeeThrough.z - 0.6) return;
            float r = length(pv.xy / depth - _CCSeeThrough.xy) / _CCSeeThrough.w;
            if (r >= 1.0) return;
            const float bayer4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            int2 p = int2(fmod(floor(pixel), 4.0));
            float bayer = (bayer4[p.y * 4 + p.x] + 0.5) / 16.0;
            float keep = smoothstep(0.55, 1.0, r) * 0.85 + 0.1;
            clip(keep - bayer);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv0 : TEXCOORD3;
                float4 uv1 : TEXCOORD4;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.uv0 = i.uv0;
                o.uv1 = i.uv1;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // A band from a to b along x, anti-aliased by the screen-space rate of the unwrapped coordinate
            float Band(float x, float a, float b, float w)
            {
                return smoothstep(a - w, a + w, x) * (1.0 - smoothstep(b - w, b + w, x));
            }

            half3 NeonColor(float h)
            {
                half3 c = 0.5 + 0.5 * cos(6.28318 * (h + float3(0.0, 0.33, 0.67)));
                return normalize(c + 0.05) * 1.2;
            }

            // How much of a repeating pattern to keep, from its rate (repeats per pixel, fwidth of its coordinate): all
            // of it while one repeat spans at least _CCCity.w pixels, fading to its average colour as it shrinks to a
            // third of that. Far windows, tiles, grout and grain then settle into an even tone instead of crawling and
            // sparkling (session 10: "the far view is shown too much pixelated").
            float Keep(float rate)
            {
                float px = _CCCity.w;
                if (px <= 0.0) return 1.0;
                return 1.0 - smoothstep(1.0 / px, 3.0 / px, rate);
            }

            half4 frag(Varyings i) : SV_Target
            {
                SeeThroughClip(i.positionWS, i.positionCS.xy, i.uv1.w);
                float3 n = normalize(i.normalWS);
                float3 ws = i.positionWS;
                float2 uv = i.uv0;
                float2 face = i.uv1.yz;
                int kind = (int)(i.uv1.x + 0.5);
                // Vertex colours are stored as authored (sRGB); a linear project needs them converted like material colours
                #if UNITY_COLORSPACE_GAMMA
                    half3 albedo = i.color.rgb;
                #else
                    half3 albedo = SRGBToLinear(i.color.rgb);
                #endif
                half3 emission = 0;
                float neon = _CCCity.x;
                float bevel = 1.0;

                // Screen-space rates outside the branches (gradients inside varying flow control are undefined)
                const float margin = 0.9, colW = 3.0, floorH = 3.6, y0 = 4.0;
                float usable = max(0.1, face.x - 2.0 * margin);
                float cols = max(1.0, floor(usable / colW));
                float u = (uv.x - margin) / (usable / cols);
                float fy = (uv.y - y0) / floorH;
                float shopU = uv.x / 4.2;
                float wu = fwidth(u) + 1e-4, wv = fwidth(fy) + 1e-4, wy = fwidth(uv.y) + 1e-4, wsh = fwidth(shopU) + 1e-4;
                float wx = fwidth(uv.x) + 1e-4;
                float2 dxz = fwidth(ws.xz);
                float groundRate = max(dxz.x, dxz.y) + 1e-4; // metres of street per pixel
                // Faded patterns: windows once a storey or a column is under a few pixels, shop fronts likewise
                float keepWin = Keep(max(wu, wv)), keepShop = Keep(wsh);

                if (kind == 1)
                {
                    // Wall: contact shade at the foot, brighter up high, windows in a grid, a shop front at the street
                    albedo *= lerp(0.70, 1.0, saturate(ws.y / 3.0)) * lerp(0.97, 1.07, saturate(ws.y / 40.0));
                    half3 sign = NeonColor(dot(albedo, half3(0.9, 0.5, 0.2)) * 2.7);
                    float inside = Band(u, 0.0, cols, wu) * smoothstep(-0.05 - wv, -0.05 + wv, fy) * (1.0 - smoothstep(face.y - 1.4 - wy, face.y - 1.4 + wy, uv.y));
                    // Faded, a window cell is its average: a third glass, a ninth frame, a sliver of ledge
                    float win = inside * lerp(0.326, Band(frac(u), 0.16, 0.84, wu) * Band(frac(fy), 0.14, 0.62, wv), keepWin);
                    float frame = inside * lerp(0.437, Band(frac(u), 0.11, 0.89, wu) * Band(frac(fy), 0.10, 0.66, wv), keepWin) - win;
                    float hBlock = Hash21(floor(ws.xz / 31.0) * 7.0 + 0.5);
                    float h = lerp(hBlock, Hash21(floor(float2(u, fy)) + floor(ws.xz / 31.0) * 7.0), keepWin);
                    half3 glass = lerp(half3(0.18, 0.27, 0.45), half3(0.58, 0.76, 0.95), lerp(0.6, saturate(frac(fy) * 1.8), keepWin));
                    float litShare = 0.18 + 0.5 * neon;
                    float lit = lerp(litShare, step(h, litShare), keepWin);
                    half3 glow = lerp(half3(1.0, 0.80, 0.45), NeonColor(h * 3.7), 0.6 * neon);
                    albedo = lerp(albedo, albedo * 0.78, saturate(frame));
                    albedo = lerp(albedo, glass, win);
                    emission += win * lit * glow * (0.25 + 0.85 * neon);
                    // Floor lines between the storeys
                    float ledge = inside * lerp(0.04, Band(frac(fy), 0.80, 0.84, wv), keepWin);
                    albedo = lerp(albedo, albedo * 1.12 + 0.03, ledge);
                    // Shop front at street level, a sign strip over it
                    if (face.y > 6.0)
                    {
                        float shop = Band(uv.y, 0.35, 2.7, wy) * lerp(0.84, Band(frac(shopU), 0.08, 0.92, wsh), keepShop) * Band(uv.x, 0.6, face.x - 0.6, wx);
                        albedo = lerp(albedo, half3(0.16, 0.22, 0.36) + glass * 0.3, shop);
                        emission += shop * glow * (0.10 + 0.35 * neon);
                        float strip = Band(uv.y, 2.95, 3.4, wy) * Band(uv.x, 0.3, face.x - 0.3, wx);
                        albedo = lerp(albedo, sign * 0.6, strip * neon);
                        emission += strip * sign * (0.15 + 1.1 * neon);
                    }
                }
                else if (kind == 2)
                {
                    // Roof: big tiles, a lighter border
                    float tileRate = max(wx, wy) / 2.5;
                    float2 g = abs(frac(uv / 2.5) - 0.5);
                    float tileLine = smoothstep(0.475 - max(0.015, tileRate), 0.475 + max(0.015, tileRate), max(g.x, g.y));
                    albedo *= 1.0 - 0.07 * lerp(0.11, tileLine, Keep(tileRate));
                    float2 e = min(uv, face - uv);
                    albedo = lerp(albedo * 1.08, albedo, smoothstep(0.4, 0.8, min(e.x, e.y)));
                }
                else if (kind == 3)
                {
                    // Street: asphalt grain (each octave fades to its mean once its cells are a few pixels)
                    float grain = lerp(0.5, Noise(ws.xz * 1.9), Keep(groundRate * 1.9)) * 0.6 + lerp(0.5, Noise(ws.xz * 9.0), Keep(groundRate * 9.0)) * 0.4;
                    albedo *= 0.90 + 0.14 * grain;
                    bevel = 0.0;
                }
                else if (kind == 4)
                {
                    // Paving: slabs with grout, each a slightly different tone
                    float2 t = ws.xz / 1.6;
                    float slabRate = groundRate / 1.6;
                    float keepSlab = Keep(slabRate);
                    float2 g = abs(frac(t) - 0.5);
                    float grout = lerp(0.17, smoothstep(0.455 - max(0.025, slabRate), 0.455 + max(0.025, slabRate), max(g.x, g.y)), keepSlab);
                    albedo *= (0.94 + 0.08 * lerp(0.5, Hash21(floor(t)), keepSlab)) * (1.0 - 0.14 * grout);
                }
                else if (kind == 5)
                {
                    // Grass: mowing stripes and a soft mottle
                    float stripeRate = dxz.x / 7.0 * 2.0 + 1e-4;
                    float stripe = smoothstep(0.5 - max(0.05, stripeRate), 0.5 + max(0.05, stripeRate), abs(frac(ws.x / 7.0) - 0.5) * 2.0);
                    albedo *= 0.9 + 0.09 * lerp(0.5, stripe, Keep(dxz.x / 7.0)) + 0.12 * Noise(ws.xz * 0.8);
                    bevel = 0.0;
                }
                else if (kind == 6)
                {
                    // Water: drifting ripples and bright crests
                    float t = _Time.y;
                    float w = Noise(ws.xz * 0.30 + float2(t * 0.22, t * 0.12)) * 0.65 + Noise(ws.xz * 0.9 - float2(t * 0.30, -t * 0.18)) * 0.35;
                    albedo = lerp(albedo * 0.78, albedo * 1.12 + 0.04, w);
                    emission += smoothstep(0.70, 0.78, w) * half3(0.22, 0.30, 0.34);
                    bevel = 0.0;
                }
                else if (kind == 7)
                {
                    // Neon trim: a darker cap that glows in the futuristic look
                    emission += albedo * (0.12 + 1.5 * neon);
                    albedo = lerp(albedo, albedo * 0.45, neon);
                }
                else if (kind == 8)
                {
                    // Road marking
                    emission += albedo * (0.06 + 0.45 * neon);
                    bevel = 0.0;
                }

                // A toy bevel: every box edge catches a thin light line, at least a pixel wide and fainter once it would
                // be thinner than that (far away a sub-pixel line only flickered)
                float2 ed = min(uv, face - uv);
                float edgePx = max(wx, wy);
                float edge = 1.0 - smoothstep(0.0, max(0.08, edgePx), min(ed.x, ed.y));
                albedo = lerp(albedo, albedo * 1.2 + 0.05, edge * 0.55 * bevel * saturate(0.12 / edgePx));

                // Toon sun with shadows, a sky-tinted shade, a soft rim
                Light light = GetMainLight(TransformWorldToShadowCoord(ws));
                half ndl = dot(n, light.direction);
                half wrapped = (ndl + _Wrap) / (1.0 + _Wrap);
                half cel = 0.45 * smoothstep(0.05, 0.11, wrapped) + 0.55 * smoothstep(0.39, 0.45, wrapped);
                half lit = cel * light.shadowAttenuation;
                half3 ambient = SampleSH(n);
                half3 shade = lerp(_ShadowTint.rgb * max(ambient, half3(0.30, 0.32, 0.40)) * 1.4, max(ambient, half3(0.35, 0.38, 0.45)) * 0.4, lit);
                half3 col = albedo * (shade + light.color * lit);
                float3 v = normalize(GetWorldSpaceViewDir(ws));
                half rim = pow(1.0 - saturate(dot(n, v)), 4.0) * _Rim;
                col += rim * (albedo + 0.2) * light.color * (0.4 + 0.6 * lit);
                if (kind == 6)
                {
                    float3 hv = normalize(light.direction + v);
                    col += pow(saturate(dot(n, hv)), 90.0) * 0.9 * light.shadowAttenuation * light.color;
                }
                col += emission;

                // Haze into the horizon colour with distance
                float dist = length(ws - _WorldSpaceCameraPos);
                col = lerp(col, _CCSkyHorizon.rgb, smoothstep(_CCCity.y, _CCCity.z, dist) * 0.7);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert(Attributes i) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - ws);
                #else
                    float3 dir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, dir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct DepthAttributes { float4 positionOS : POSITION; float4 uv1 : TEXCOORD1; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float seeThrough : TEXCOORD1; };
            DepthVaryings vert(DepthAttributes i)
            {
                DepthVaryings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.seeThrough = i.uv1.w;
                return o;
            }
            // Clipped like the colour pass, so a depth prepass never leaves a wall's depth in the hole
            half4 frag(DepthVaryings i) : SV_Target
            {
                SeeThroughClip(i.positionWS, i.positionCS.xy, i.seeThrough);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
