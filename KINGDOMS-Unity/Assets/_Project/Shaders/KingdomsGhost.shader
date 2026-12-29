// Flat transparent colour for building previews, selection rings and arrows.
Shader "KINGDOMS/Ghost"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.4, 0.9, 0.5, 0.5)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half light : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.light = 0.72 + 0.28 * TransformObjectToWorldNormal(input.normalOS).y;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(_BaseColor.rgb * input.light, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
