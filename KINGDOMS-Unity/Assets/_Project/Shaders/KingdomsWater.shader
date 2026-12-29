// River surface: moving ripples, sky reflection by view angle, sun glitter, soft shore.
Shader "KINGDOMS/Water"
{
    Properties
    {
        _Shallow("Shallow", Color) = (0.2, 0.36, 0.33, 0.62)
        _Deep("Deep", Color) = (0.05, 0.13, 0.15, 0.95)
        _Depth("Depth to full colour", Float) = 1.6
        _Flow("Flow", Vector) = (0.5, 0.06, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                float4 _Flow;
                float _Depth;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float2 Ripple(float2 p, float2 direction, float frequency, float speed)
            {
                return direction * cos(dot(p, direction) * frequency + _Time.y * speed) * 0.045;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz + _Flow.xy * _Time.y;
                float2 slope = Ripple(p, float2(0.8, 0.6), 1.7, 1.3) + Ripple(p, float2(-0.35, 0.94), 2.9, 1.9)
                    + Ripple(p, float2(0.97, -0.24), 4.7, 2.6) + Ripple(p, float2(-0.7, -0.71), 7.9, 3.1);
                half3 normal = normalize(half3(-slope.x, 1, -slope.y));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float behind = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float here = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half depth = saturate((behind - here) / max(_Depth, 0.01));

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half4 color = lerp(_Shallow, _Deep, depth);
                half fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(normal, view)), 5);
                half3 sky = SampleSH(half3(slope.x, 1, slope.y)) * 1.15;
                half3 lit = color.rgb * (SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * 0.55);
                lit = lerp(lit, sky, saturate(fresnel * 1.6));
                half glitter = pow(saturate(dot(normal, normalize(sun.direction + view))), 420);
                lit += sun.color * glitter * sun.shadowAttenuation * 0.8;
                half foam = smoothstep(0.16, 0.02, depth) * 0.22;
                lit += foam;
                return half4(MixFog(lit, input.fog), saturate(max(color.a, fresnel) * smoothstep(0, 0.08, depth) + foam));
            }
            ENDHLSL
        }
    }
}
