// Jet Rush Royale: Dual-pipeline (URP + Built-in) stylized Toon-Lit shader with soft wrap lighting,
// sky ambient, warm rim highlight, crisp aircraft specular sheen, HDR emission (for URP Bloom), and fog.
Shader "CannonCity/ToonLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Color ("Legacy Color", Color) = (1,1,1,1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _ShadowTint ("Shadow Tint", Color) = (0.52,0.48,0.75,1)
        _Wrap ("Light Wrap", Range(0,1)) = 0.38
        _Rim ("Rim", Range(0,1)) = 0.28
        _SpecIntensity ("Specular Intensity", Range(0,2)) = 0.42
        _SpecPower ("Specular Power", Range(4,128)) = 28
        _Toon ("Cel Shading (0 smooth, 1 three crisp tones)", Range(0,1)) = 0
        _ToonEdge ("Cel Edge Softness", Range(0.005,0.2)) = 0.03
        _LitAmbient ("Sky Light On Lit Faces", Range(0,1)) = 1
        _NightMap ("Night Windows (lit by the global _RushNight)", 2D) = "black" {}
        _NightGlow ("Night Glow", Float) = 0
        _SeeThrough ("See-Through Near The Followed Fighter (0 off, 1 on)", Range(0,1)) = 0
        _VertexAO ("Vertex Colour Is Baked AO (0 paint, 1 ambient occlusion)", Range(0,1)) = 0
        // Cannon City, session 10 (Kadeo): recolour regions of the base map per fighter, and alpha-clipped face decals
        [Toggle(_REGIONS)] _Regions ("Recolour Regions", Float) = 0
        _RegionMap ("Regions (R top, G trousers, B skin, A hair)", 2D) = "black" {}
        _RegionRef ("Regions' Own Luminance (linear)", Vector) = (0.5, 0.5, 0.5, 0.5)
        _RegionMix ("Recolour (0 own colours, 1 the fighter's)", Range(0,1)) = 0
        _RegionTop ("Top", Color) = (1,1,1,1)
        _RegionPants ("Trousers", Color) = (1,1,1,1)
        _RegionSkin ("Skin", Color) = (1,1,1,1)
        _RegionHair ("Hair", Color) = (1,1,1,1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
    }

    // 1. Universal Render Pipeline (URP) SubShader
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Color;
            half4 _EmissionColor;
            half4 _ShadowTint;
            half _Wrap;
            half _Rim;
            half _SpecIntensity;
            half _SpecPower;
            half _Toon;
            half _ToonEdge;
            half _LitAmbient;
            half _NightGlow;
            half _SeeThrough;
            half _VertexAO;
            float4 _RegionRef;
            half _RegionMix;
            half4 _RegionTop;
            half4 _RegionPants;
            half4 _RegionSkin;
            half4 _RegionHair;
            half _Cutoff;
        CBUFFER_END
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_RegionMap);
        TEXTURE2D(_NightMap);
        // 0 by day, 1 at night: windows light up (set by CityBuilder.ApplyLighting)
        float _RushNight;
        // The followed fighter in view space (FollowCamera): xy = view-space x/z and y/z, z = their depth, w = hole radius / depth (0 = off)
        float4 _CCSeeThrough;
        // The cutaway (MapView.Cutaway): up to 8 large buildings in the way of the camera, faded to a ghost. Rect xy =
        // footprint min (x, z), zw = max (with a margin for what hangs on the walls); keep x = the share of their
        // pixels still drawn (1 whole, 0 gone), a dithered screen so the opaque city can fade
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

        // Cuts a dithered hole round the followed fighter in see-through materials that stand in front of them, and
        // fades the cutaway's buildings
        void SeeThroughClip(float3 positionWS, float2 pixel)
        {
            if (_SeeThrough < 0.5) return;
            CutawayClip(positionWS, pixel);
            if (_CCSeeThrough.w <= 0.0) return;
            float3 pv = TransformWorldToView(positionWS);
            float depth = -pv.z;
            if (depth <= 0.01 || depth > _CCSeeThrough.z - 0.6) return;
            float r = length(pv.xy / depth - _CCSeeThrough.xy) / _CCSeeThrough.w;
            if (r >= 1.0) return;
            // 4x4 ordered dither: most of the wall goes inside, a soft dotted edge at the rim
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
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _REGIONS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            // A fighter's own colours on the regions of the base map (the region map's channels): each texel keeps
            // its painted shading as its luminance over the region's own, times the new colour
            half3 Recolour(half3 c, float2 uv)
            {
                half4 m = SAMPLE_TEXTURE2D(_RegionMap, sampler_BaseMap, uv) * _RegionMix;
                half4 k = min(dot(c, half3(0.2126, 0.7152, 0.0722)) / max(_RegionRef, 0.02), 1.4);
                c = lerp(c, _RegionTop.rgb * k.x, m.r);
                c = lerp(c, _RegionPants.rgb * k.y, m.g);
                c = lerp(c, _RegionSkin.rgb * k.z, m.b);
                return lerp(c, _RegionHair.rgb * k.w, m.a);
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 vertColor : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.vertColor = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                SeeThroughClip(i.positionWS, i.positionCS.xy);
                float3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, light.direction);
                half wrapped = (ndl + _Wrap) / (1.0 + _Wrap);
                // Scenery uses three crisp tones (shade / half-lit / lit) with a thin soft edge; jets keep the smooth ramp
                half cel = 0.45 * smoothstep(0.08 - _ToonEdge, 0.08 + _ToonEdge, wrapped) + 0.55 * smoothstep(0.42 - _ToonEdge, 0.42 + _ToonEdge, wrapped);
                half diffuse = lerp(smoothstep(0.0, 0.55, wrapped), cel, _Toon);
                half lit = diffuse * light.shadowAttenuation;

                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                    clip(texel.a - _Cutoff);
                #endif
                half3 texCol = texel.rgb;
                #if defined(_REGIONS)
                    texCol = Recolour(texCol, i.uv);
                #endif
                half3 vCol = (i.vertColor.r + i.vertColor.g + i.vertColor.b > 0.01) ? i.vertColor.rgb : half3(1,1,1);
                // The vertex colour is paint (the outfits), or with _VertexAO ambient occlusion baked in Blender (the
                // props): it darkens the sky light fully and the sun partly, so creases go deep and lit faces stay crisp
                half ao = lerp(1.0, vCol.r, _VertexAO);
                half3 albedo = texCol * _BaseColor.rgb * lerp(vCol, half3(1,1,1), _VertexAO);

                half3 ambient = SampleSH(n);
                // Sunlit faces take only part of the sky light, so sun + sky no longer stack up to white on the tops
                half3 shade = lerp(_ShadowTint.rgb * max(ambient, half3(0.28, 0.30, 0.38)) * 1.45, max(ambient, half3(0.35, 0.38, 0.45)) * _LitAmbient, lit);
                half3 col = albedo * (shade * ao + light.color * lit * lerp(1.0, ao, 0.45));

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(light.direction + v);
                half spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecIntensity * lit;
                half rim = pow(1.0 - saturate(dot(n, v)), 3.6) * _Rim * (0.4 + 0.6 * lit);

                col += (rim * (albedo + 0.25) + spec) * light.color;
                col += _EmissionColor.rgb;
                col += SAMPLE_TEXTURE2D(_NightMap, sampler_BaseMap, i.uv).rgb * _NightGlow * _RushNight;
                col = MixFog(col, i.fog);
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
            struct DepthVaryings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            DepthVaryings vert(float4 positionOS : POSITION)
            {
                DepthVaryings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            // Clipped like the colour pass, so a depth prepass never leaves a wall's depth in the hole
            half4 frag(DepthVaryings i) : SV_Target
            {
                SeeThroughClip(i.positionWS, i.positionCS.xy);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }

    // 2. Built-in Render Pipeline Fallback SubShader
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _BaseMap;
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _ShadowTint;
            half _Wrap;
            half _Rim;
            half _SpecIntensity;
            half _SpecPower;
            half _Toon;
            half _ToonEdge;
            half _LitAmbient;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                half ndl = dot(n, l);
                half wrapped = (ndl + _Wrap) / (1.0 + _Wrap);
                // Scenery uses three crisp tones (shade / half-lit / lit) with a thin soft edge; jets keep the smooth ramp
                half cel = 0.45 * smoothstep(0.08 - _ToonEdge, 0.08 + _ToonEdge, wrapped) + 0.55 * smoothstep(0.42 - _ToonEdge, 0.42 + _ToonEdge, wrapped);
                half diffuse = lerp(smoothstep(0.0, 0.55, wrapped), cel, _Toon);
                half atten = SHADOW_ATTENUATION(i);
                half lit = diffuse * atten;

                half3 albedo = tex2D(_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 ambient = max(ShadeSH9(half4(n, 1.0)), half3(0.32, 0.35, 0.44));
                half3 shade = lerp(_ShadowTint.rgb * ambient * 1.4, ambient * _LitAmbient, lit);
                half3 col = albedo * (shade + _LightColor0.rgb * lit);

                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 h = normalize(l + v);
                half spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecIntensity * lit;
                half rim = pow(1.0 - saturate(dot(n, v)), 3.6) * _Rim * (0.4 + 0.6 * lit);

                col += (rim * (albedo + 0.25) + spec) * _LightColor0.rgb;
                col += _EmissionColor.rgb;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
