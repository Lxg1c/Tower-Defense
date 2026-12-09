Shader "Tower Defense/Enemy Route Preview"
{
    Properties
    {
        _Tint ("Signal tint", Color) = (0.32, 0.81, 0.88, 0.84)
        _RouteLength ("Route length", Float) = 1
        _RouteOpacity ("Route opacity", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _RouteLength;
                half _RouteOpacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 leg : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 leg : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.leg = input.leg;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float metres = input.uv.x;
                float across = input.uv.y * 2.0 - 1.0;
                float side = abs(across);
                float edge = min(fwidth(across), 0.22);
                float spine = 1.0 - smoothstep(0.025, 0.08 + edge, side);
                float halo = 1.0 - smoothstep(0.07, 0.42, side);

                float pulse = frac((metres - _Time.y * 2.1) / 3.8) * 3.8 - 1.9;
                float arrowClearance = min(input.leg.x - pulse, input.leg.y + pulse);
                float chevron = abs(pulse + side * 0.37);
                float arrow = (1.0 - smoothstep(0.038, 0.08 + min(fwidth(metres), 0.08), chevron)) *
                              (1.0 - smoothstep(0.68, 0.85, side)) *
                              smoothstep(0.44, 0.65, arrowClearance);
                float guide = spine * lerp(0.28, 0.06, 1.0 - smoothstep(0.16, 0.52, abs(pulse)));
                float envelope = smoothstep(0.25, 2.2, metres) *
                                 smoothstep(0.12, 2.0, _RouteLength - metres);

                half alpha = max(max(guide, arrow * 0.94), halo * 0.10) *
                             envelope * _Tint.a * _RouteOpacity;
                return half4(lerp(_Tint.rgb, half3(0.66h, 0.94h, 1.0h), arrow * 0.52h), alpha);
            }
            ENDHLSL
        }
    }
}
