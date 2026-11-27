// Jet Rush Royale: Textureless procedural particle, contrail, and shield shader.
// Adapted from FoxGamePuzzle's Fox/Soft with dual URP + Built-in SubShader support.
Shader "RicochetRush/SoftParticle"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        [HDR] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Shape ("Shape", Float) = 0
        _Softness ("Softness", Range(0.01,1)) = 0.6
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }

    // 1. URP SubShader
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _BaseColor;
                half _Shape, _Softness, _SrcBlend, _DstBlend;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.color = i.color * _Color;
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                half a = 1.0;
                if (_Shape < 0.5)
                {
                    a = 1.0 - smoothstep(1.0 - _Softness, 1.0, length(p));
                }
                else if (_Shape < 2.5)
                {
                    float star = max(0, 1.0 - abs(p.x * p.y) * 18.0) * (1.0 - smoothstep(0.0, 1.0, length(p)));
                    a = saturate(star + (1.0 - smoothstep(0.0, 0.35, length(p))));
                }
                else if (_Shape < 3.5)
                {
                    float r = length(p);
                    a = 1.0 - smoothstep(0.08, 0.25, abs(r - 0.72));
                }
                else
                {
                    a = 1.0 - smoothstep(0.25, 1.0, abs(p.y));
                }

                half4 c = i.color;
                c.a *= a;
                c.rgb = MixFog(c.rgb, i.fog);
                if (_DstBlend < 1.5) c.rgb *= c.a;
                return c;
            }
            ENDHLSL
        }
    }

    // 2. Built-in Render Pipeline Fallback SubShader
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            half _Shape, _Softness, _DstBlend;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                half a = 1.0;
                if (_Shape < 0.5) a = 1.0 - smoothstep(1.0 - _Softness, 1.0, length(p));
                else if (_Shape < 3.5) a = 1.0 - smoothstep(0.08, 0.25, abs(length(p) - 0.72));
                else a = 1.0 - smoothstep(0.25, 1.0, abs(p.y));

                half4 c = i.color;
                c.a *= a;
                if (_DstBlend < 1.5) c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
