// Lit surface for all workshop models: base colour x vertex colour, normal map, ORM mask
// (occlusion, roughness, metallic), optional alpha test, wind and a build-up height for sites.
Shader "KINGDOMS/Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Base colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _MaskMap("Occlusion, roughness, metallic", 2D) = "white" {}
        _Roughness("Roughness", Range(0, 1)) = 1
        _Metallic("Metallic", Range(0, 1)) = 1
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 0)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha test", Float) = 0
        _Cutoff("Cutoff", Range(0, 1)) = 0.5
        _Wind("Wind sway in metres", Float) = 0
        [Toggle(_DETAIL)] _Detail("Ground detail", Float) = 0
        _DetailMap("Ground detail colour", 2D) = "grey" {}
        [Normal] _DetailNormal("Ground detail normal", 2D) = "bump" {}
        _DetailMean("Mean brightness of the detail", Float) = 0.2
        _DetailTile("Metres per repeat", Float) = 3
        _BuildHeight("Visible up to this world height", Float) = 100000
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        TEXTURE2D(_DetailNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _BumpScale;
            half _Roughness;
            half _Metallic;
            half _Cutoff;
            float _Wind;
            float _BuildHeight;
            float _AlphaClip;
            float _Detail;
            float _DetailMean;
            float _DetailTile;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 Sway(float3 positionWS, float heightOS)
        {
            float phase = dot(positionWS.xz, float2(0.13, 0.17));
            float gust = sin(_Time.y * 1.1 + phase) + 0.45 * sin(_Time.y * 2.7 + phase * 3.1);
            positionWS.xz += float2(0.8, 0.45) * gust * _Wind * saturate(heightOS * 0.12) * saturate(heightOS);
            return positionWS;
        }

        void ClipSurface(half alpha, float heightWS)
        {
            clip(_BuildHeight - heightWS);
            #if defined(_ALPHATEST_ON)
            clip(alpha - _Cutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _DETAIL
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half4 color : COLOR;
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.y);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                ClipSurface(base.a, input.positionWS.y);
                half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv).rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);

                #if defined(_DETAIL)
                // Two scales of a photographed lawn keep the ground crisp up close and hide the repeat.
                float2 ground = input.positionWS.xz / _DetailTile;
                half fade = saturate(1.15 - distance(input.positionWS, _WorldSpaceCameraPos) / 150);
                half fine = Luminance(SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, ground).rgb) / _DetailMean;
                half coarse = Luminance(SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, ground * 0.23 + 0.37).rgb) / _DetailMean;
                base.rgb *= lerp(1, clamp(fine * (0.55 + 0.45 * coarse), 0.35, 1.9), fade * 0.72);
                normalTS.xy += UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMap, ground), 1).xy * fade * 0.8;
                #endif

                half3 normalWS = normalize(input.normalWS);
                normalWS = IS_FRONT_VFACE(face, normalWS, -normalWS);
                half3 bitangent = input.tangentWS.w * cross(normalWS, input.tangentWS.xyz);
                half3 bent = normalTS.x * input.tangentWS.xyz + normalTS.y * bitangent + normalTS.z * normalWS;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = SafeNormalize(bent);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fog;
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = base.rgb * input.color.rgb;
                surface.metallic = mask.b * _Metallic;
                surface.smoothness = 1 - mask.g * _Roughness;
                surface.occlusion = mask.r;
                surface.emission = _EmissionColor.rgb;
                surface.normalTS = normalTS;
                surface.alpha = 1;

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float height : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.y);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                output.positionCS = ApplyShadowClamping(positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.height = positionWS.y;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                ClipSurface(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a, input.height);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float height : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.y);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.height = positionWS.y;
                return output;
            }

            half Fragment(Varyings input) : SV_Target
            {
                ClipSurface(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a, input.height);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float height : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.y);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.height = positionWS.y;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                ClipSurface(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a, input.height);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
