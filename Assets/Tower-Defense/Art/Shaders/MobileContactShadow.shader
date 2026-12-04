Shader "Tower Defense/Mobile Contact Shadow"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.52
        _FalloffStart ("Falloff Start", Range(0, 0.9)) = 0.12
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Name "ContactShadow"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
                half _FalloffStart;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half falloff = 1.0h - smoothstep(_FalloffStart, 1.0h, dot(input.uv, input.uv));
                return half4(0.025h, 0.035h, 0.055h, falloff * _Opacity);
            }
            ENDHLSL
        }
    }
}
