// Ricochet Rush: a cartoon ink line round a mesh (an "inverted hull"). Drawn as a second renderer with the same
// mesh: the back faces, pushed out along the normals by a fixed width in metres, in one flat colour with fog. The
// front faces of the real mesh cover the middle, so only a rim shows round the silhouette.
Shader "CannonCity/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (0.08, 0.09, 0.2, 1)
        _Width ("Width (metres)", Float) = 0.02
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END
            // Cannon City (CannonGame, CannonSettings.outlineMinPixels): the line is never thinner than this many
            // pixels, so far away it stays a steady line instead of a flickering sub-pixel one
            float _CCOutlineMinPixels;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                // Metres per pixel at this vertex: its view depth (clip w) over the projection's scale and the target's height
                float depth = TransformWorldToHClip(ws).w;
                float perPixel = 2.0 * depth / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                ws += normalize(TransformObjectToWorldNormal(i.normalOS)) * max(_Width, _CCOutlineMinPixels * perPixel);
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_Color.rgb, i.fog), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
