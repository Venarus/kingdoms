// Slow stream of molten rock: drifting dark crust, glowing cracks, hotter in the middle of the stream.
Shader "KINGDOMS/Lava"
{
    Properties
    {
        _Crust("Crust", Color) = (0.03, 0.018, 0.015, 1)
        _Glow("Glow", Color) = (1.5, 0.3, 0.035, 1)
        _Heat("Hottest", Color) = (2.6, 1.05, 0.2, 1)
        _Flow("Flow", Vector) = (0.05, 0.22, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Crust;
                half4 _Glow;
                half4 _Heat;
                float4 _Flow;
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

            float2 Hash(float2 cell)
            {
                float2 mixed = float2(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)));
                return frac(sin(mixed) * 43758.5453);
            }

            // Distance to the border between two plates of crust.
            float Cracks(float2 p, float time)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                float nearest = 8;
                float second = 8;
                for (int j = -1; j <= 1; j += 1)
                {
                    for (int i = -1; i <= 1; i += 1)
                    {
                        float2 offset = float2(i, j);
                        float2 seed = 0.5 + 0.42 * sin(time + 6.2831 * Hash(cell + offset));
                        float d = length(offset + seed - local);
                        if (d < nearest)
                        {
                            second = nearest;
                            nearest = d;
                        }
                        else second = min(second, d);
                    }
                }
                return second - nearest;
            }

            float Smooth(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3 - 2 * t);
                float a = Hash(cell).x;
                float b = Hash(cell + float2(1, 0)).x;
                float c = Hash(cell + float2(0, 1)).x;
                float d = Hash(cell + float2(1, 1)).x;
                return lerp(lerp(a, b, t.x), lerp(c, d, t.x), t.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz + _Flow.xy * _Time.y;
                p += (Smooth(p * 0.35) - 0.5) * 2.2;
                float large = Cracks(p * 0.27, _Time.y * 0.12);
                float small = Cracks(p * 0.85 + 13, _Time.y * 0.2);
                float broad = Smooth(p * 0.11 + 5) * 0.65 + Smooth(p * 0.31) * 0.35;
                half open = smoothstep(0.2, 0.02, large);
                half thin = smoothstep(0.13, 0.01, small) * 0.55;
                half molten = smoothstep(0.5, 0.78, broad);
                half heat = saturate(max(open, max(thin, molten * (0.55 + 0.45 * smoothstep(0.3, 0.05, small)))));
                half3 crust = _Crust.rgb * (0.7 + 0.8 * Smooth(p * 2.7));
                crust *= 1 + SampleSH(half3(0, 1, 0)) * 2;
                half3 color = crust + _Glow.rgb * heat * (0.35 + 0.65 * heat) + _Heat.rgb * pow(heat, 5) * 0.35;
                color += _Glow.rgb * 0.05;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
