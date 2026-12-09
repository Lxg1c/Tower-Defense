Shader "Tower Defense/Building Projection"
{
    Properties
    {
        [MainTexture] _ProjectionMap ("Original texture", 2D) = "white" {}
        [MainColor] _ProjectionTint ("Original tint", Color) = (1,1,1,1)
        [NoScaleOffset] _ProjectionMask ("Original surface mask", 2D) = "black" {}
        [HDR] _ProjectionEmission ("Original emission", Color) = (0,0,0,0)
        [HideInInspector] _ProjectionMaskWeight ("Use surface mask", Float) = 0
        _ProjectionCutoff ("Alpha cutoff", Range(0,1)) = 0
        [HideInInspector] _BuildFront ("Projection front", Float) = 0
        [HideInInspector] _BuildAssembly ("Materialization front", Float) = -0.18
        [HideInInspector] _BuildVolume ("Projection volume", Vector) = (0,1,0,1)
        [HideInInspector] _BuildAxis ("Wall axis", Vector) = (1,0,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ProjectionMap_ST;
                half4 _ProjectionTint;
                half4 _ProjectionEmission;
                half _ProjectionMaskWeight;
                half _ProjectionCutoff;
                float4 _BuildVolume;
                float4 _BuildAxis;
                float _BuildFront;
                float _BuildAssembly;
            CBUFFER_END

            TEXTURE2D(_ProjectionMap);
            SAMPLER(sampler_ProjectionMap);
            TEXTURE2D(_ProjectionMask);
            SAMPLER(sampler_ProjectionMask);

            float BuildCoordinate(float3 worldPosition)
            {
                float height = (worldPosition.y - _BuildVolume.x) / _BuildVolume.y;
                float acrossWall = abs(dot(worldPosition, _BuildAxis.xyz) - _BuildVolume.z) / _BuildVolume.w;
                return lerp(height, 0.88 * acrossWall + 0.12 * height, _BuildAxis.w);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _ProjectionMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float along = BuildCoordinate(input.positionWS);
                clip(_BuildFront - along);

                half4 source = SAMPLE_TEXTURE2D(_ProjectionMap, sampler_ProjectionMap, input.uv) * _ProjectionTint;
                clip(source.a - _ProjectionCutoff);
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight();
                half direct = saturate(dot(normal, sun.direction));
                half3 ambient = clamp(SampleSH(normal), 0.24h, 0.54h);
                half2 mask = SAMPLE_TEXTURE2D(_ProjectionMask, sampler_ProjectionMask, input.uv).gb;
                half occlusion = lerp(1.0h, mask.x, _ProjectionMaskWeight);
                half3 emissive = mask.y * _ProjectionEmission.rgb;
                half3 solid = source.rgb * (ambient * occlusion + 0.62h * sun.color * direct) + emissive;

                half rim = pow(1.0h - saturate(dot(normal, view)), 2.4h);
                float bands = 1.0 - smoothstep(0.10, 0.27, abs(frac(input.positionWS.y * 8.0 - _Time.y * 2.1) - 0.5));
                half3 projected = solid * half3(0.72h, 0.54h, 0.84h)
                    + half3(0.18h, 0.07h, 0.63h) * (0.24h + rim * 0.58h + bands * 0.34h);
                float assembled = smoothstep(-0.035, 0.065, _BuildAssembly - along);
                float leadingEdge = 1.0 - smoothstep(0.012, 0.046, abs(_BuildFront - along));
                float assemblyEdge = 1.0 - smoothstep(0.012, 0.052, abs(_BuildAssembly - along));
                half3 scan = half3(0.64h, 0.26h, 1.14h) * max(leadingEdge * 0.74h, assemblyEdge * 0.62h);
                half alpha = lerp(0.74h + rim * 0.22h, 1.0h, assembled);
                return half4(lerp(projected, solid, assembled) + scan, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction = normalize(_LightPosition - output.positionWS);
                #else
                    float3 direction = _LightDirection;
                #endif
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, normal, direction));
                output.positionCS = ApplyShadowClamping(output.positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _ProjectionMap);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                clip(_BuildFront - BuildCoordinate(input.positionWS));
                half alpha = SAMPLE_TEXTURE2D(_ProjectionMap, sampler_ProjectionMap, input.uv).a * _ProjectionTint.a;
                clip(alpha - max(_ProjectionCutoff, 0.001h));
                return 0;
            }
            ENDHLSL
        }
    }
}
