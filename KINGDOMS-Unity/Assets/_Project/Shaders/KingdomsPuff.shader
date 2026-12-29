// Soft round particles for dust, smoke, sparks and fire. Colour and softness come per instance.
Shader "KINGDOMS/Puff"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Target("Destination blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Pass
        {
            Name "Puff"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_Target]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Target;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half seed : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 place = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(place);
                output.uv = input.uv * 2 - 1;
                output.color = UNITY_ACCESS_INSTANCED_PROP(Props, _BaseColor);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                output.seed = frac(origin.x * 0.37 + origin.z * 0.73);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float r = length(input.uv);
                float angle = atan2(input.uv.y, input.uv.x);
                r *= 1 + 0.16 * sin(angle * 3 + input.seed * 40) + 0.09 * sin(angle * 7 - input.seed * 60);
                half shape = saturate(1 - r);
                return half4(input.color.rgb, input.color.a * shape * shape * (3 - 2 * shape));
            }
            ENDHLSL
        }
    }
}
