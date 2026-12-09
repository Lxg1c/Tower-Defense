Shader "Tower Defense/Yard Power Conduit"
{
    Properties
    {
        [HDR] _RailColor ("Rail", Color) = (0.32, 0.14, 0.70, 1)
        [HDR] _PulseColor ("Pulse", Color) = (1.45, 0.64, 2.5, 1)
        [HideInInspector] _NetworkTime ("Network time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+8" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RailColor;
                half4 _PulseColor;
                float _NetworkTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 timing : TEXCOORD1;
                float2 retraction : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 timing : TEXCOORD1;
                float2 retraction : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.timing = v.timing;
                o.retraction = v.retraction;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float sinceArrival = _NetworkTime - (input.timing.x + input.timing.y * input.uv.y);
                float revealed = smoothstep(-0.02, 0.085, sinceArrival);
                float arrivalPulse = revealed * (1.0 - smoothstep(0.10, 0.28, sinceArrival));

                if (input.timing.w < 0.0)
                {
                    float radius = length(input.uv * 2.0 - 1.0);
                    float edge = 1.0 - smoothstep(0.05, 0.18 + fwidth(radius), abs(radius - 0.65));
                    float center = 1.0 - smoothstep(0.09, 0.41, radius);
                    half3 terminal = _RailColor.rgb * (edge * 1.1 + center * 1.05) * revealed +
                        _PulseColor.rgb * (edge * 0.9 + center) * arrivalPulse;
                    return half4(terminal, 0.0h);
                }

                float across = abs(input.uv.x * 2.0 - 1.0);
                float railDistance = abs(across - 0.44);
                float rail = 1.0 - smoothstep(0.10, 0.21 + fwidth(across), railDistance);
                float halo = 1.0 - smoothstep(0.15, 0.98, across);
                float travel = input.timing.z + input.uv.y * input.timing.w;
                float wave = frac((travel - _NetworkTime * 5.2) / 8.5);
                float packet = smoothstep(0.0, 0.045, wave) * (1.0 - smoothstep(0.07, 0.27, wave));
                if (input.retraction.y > 0.0)
                {
                    float untilOff = input.retraction.x + input.retraction.y * (1.0 - input.uv.y) - _NetworkTime;
                    float head = smoothstep(-0.02, 0.015, untilOff) * (1.0 - smoothstep(0.025, 0.10, untilOff));
                    revealed *= smoothstep(-0.09, 0.01, untilOff);
                    arrivalPulse = head * revealed;
                    packet = 0.0;
                }
                half3 lit = _RailColor.rgb * (rail * 0.85 + halo * 0.20) * revealed +
                    _PulseColor.rgb * (rail * 0.85 + halo * 0.28) * max(arrivalPulse, packet * revealed);
                return half4(lit, 0.0h);
            }
            ENDHLSL
        }
    }
}
