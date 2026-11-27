// Ricochet Rush: an energy-field hologram for the boss's shield. Additive, double sided, no lighting: a bright
// fresnel rim, a hex grid, thin scan lines rising up it, a wide band sweeping over it, a gentle pulse, and a flash
// the game drives when something hits it. HDR colour so URP Bloom makes it glow.
Shader "RicochetRush/Hologram"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.7, 0.32, 0.3, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.4
        _HexScale ("Hex Cells Around", Float) = 14
        _ScanDensity ("Scan Lines per Metre", Float) = 7
        _ScanSpeed ("Scan Speed", Float) = 1.1
        _Fill ("Fill", Range(0, 1)) = 0.05
        _Flash ("Flash", Range(0, 2)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RimPower;
                half _HexScale;
                half _ScanDensity;
                half _ScanSpeed;
                half _Fill;
                half _Flash;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionOS = i.positionOS.xyz;
                return o;
            }

            // 0 in the middle of a hex cell, 1 on its edge
            float HexEdge(float2 p)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = p - r * floor(p / r) - h;
                float2 b = (p - h) - r * floor((p - h) / r) - h;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                float2 q = abs(g);
                float d = max(dot(q, float2(0.5, 0.8660254)), q.x);
                return smoothstep(0.40, 0.5, d);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1.0 - abs(dot(n, v)), _RimPower);
                float t = _Time.y;

                // The sphere's own poles are on its local Z (a lathed mesh): longitude round Z, latitude along it
                float3 p = normalize(i.positionOS);
                float lon = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float lat = asin(clamp(p.z, -1.0, 1.0)) / 3.1415927 + 0.5;
                float hex = HexEdge(float2(lon * _HexScale, lat * _HexScale * 0.55));

                float centreY = TransformObjectToWorld(float3(0, 0, 0)).y;
                float y = i.positionWS.y - centreY;
                float scan = frac(y * _ScanDensity - t * _ScanSpeed);
                scan = smoothstep(0.0, 0.08, scan) * (1.0 - smoothstep(0.08, 0.22, scan));
                float sweep = frac(y * 0.35 + 0.5 - t * 0.45);
                sweep = pow(saturate(1.0 - abs(sweep * 2.0 - 1.0)), 10.0);
                float pulse = 0.85 + 0.15 * sin(t * 5.0);

                float a = (_Fill + rim * 0.9 + hex * (0.22 + rim * 0.7) + scan * 0.2 + sweep * 0.4) * pulse + _Flash * (0.35 + rim);
                a *= _Fade;
                return half4(_Color.rgb * a, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
