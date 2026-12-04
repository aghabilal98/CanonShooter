// Cannon City: a cheap gradient sky for the skybox (seen from the cannon and in flight): the top colour fading to a
// bright horizon, a warm glow round the sun and two soft bands of cartoon cloud. Colours come from CannonSettings.
Shader "CannonCity/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.36,0.62,1,1)
        _Horizon ("Horizon", Color) = (0.93,0.86,1,1)
        _Ground ("Below the horizon", Color) = (0.70,0.74,0.86,1)
        _SunDir ("Sun direction (towards the sun)", Vector) = (0.3,0.6,0.7,0)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Horizon, _Ground;
                float4 _SunDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 col = lerp(_Horizon.rgb, _Top.rgb, smoothstep(0.0, 0.55, d.y));
                col = lerp(col, _Ground.rgb, smoothstep(0.0, -0.15, d.y));
                float sun = saturate(dot(d, normalize(_SunDir.xyz)));
                col += half3(1.0, 0.85, 0.6) * (pow(sun, 8.0) * 0.18 + pow(sun, 600.0) * 1.2);
                // Two thin bands of cloud a little over the horizon
                float a = atan2(d.x, d.z);
                float band = smoothstep(0.03, 0.08, d.y) * (1.0 - smoothstep(0.10, 0.22, d.y));
                float puff = 0.5 + 0.5 * sin(a * 9.0) * sin(a * 4.0 + 1.3);
                col = lerp(col, half3(1.0, 0.98, 1.0), band * smoothstep(0.45, 0.8, puff) * 0.55);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
