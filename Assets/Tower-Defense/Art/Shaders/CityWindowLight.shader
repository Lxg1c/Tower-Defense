Shader "Tower Defense/City Window Light"
{
    Properties
    {
        _BaseMap ("Original glazing", 2D) = "white" {}
        _LitFraction ("Lit windows", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "City Window Forward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half _LitFraction;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float3 paneCenterOS : TEXCOORD1;
                float3 pane : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                nointerpolation float seed : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 pane : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.pane = input.pane;
                output.fog = ComputeFogFactor(output.positionCS.z);
                float3 p = frac(TransformObjectToWorld(input.paneCenterOS) * float3(0.1031, 0.11369, 0.13787));
                p += dot(p, p.yzx + 33.33);
                output.seed = frac((p.x + p.y) * p.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 surface = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half detail = dot(surface, half3(0.2126h, 0.7152h, 0.0722h));
                half3 normal = normalize(input.normalWS);
                half3 glass = half3(0.043h, 0.062h, 0.08h) * (0.65h + 0.35h * detail);
                glass *= 0.7h + 0.3h * normal.y + 0.6h * SampleSH(normal);

                half lit = step(1.0h - _LitFraction, input.seed);
                half style = frac(input.seed * 13.0h);
                half3 warm = half3(1.0h, 0.68h, 0.38h);
                half3 cool = half3(0.53h, 0.79h, 1.0h);
                half3 interior = lerp(warm, cool, smoothstep(0.32h, 0.79h, style));
                half brightness = lerp(0.40h, 1.55h, frac(input.seed * 19.0h));
                float2 uv = saturate(input.pane.xy);
                float2 edge = min(uv, 1.0 - uv);
                float aa = max(fwidth(uv.x), fwidth(uv.y));
                float border = smoothstep(0.038, 0.066 + aa, min(edge.x, edge.y));
                float upright = smoothstep(0.012, 0.028 + aa, abs(uv.x - 0.5));
                float crossbar = smoothstep(0.008, 0.025 + aa, abs(uv.y - 0.71));
                float opening = lerp(1.0, border * upright * crossbar, input.pane.z);

                float blindDepth = lerp(0.26, 0.58, style);
                float shade = smoothstep(blindDepth - 0.025, blindDepth + 0.025, uv.y);
                float stripes = 0.94 + 0.06 * cos(uv.y * 78.0) * (1.0 - saturate(aa * 18.0));
                float roomLight = lerp(0.50 + uv.y * 0.30, stripes, shade);
                half3 reflection = half3(0.025h, 0.054h, 0.075h) *
                    smoothstep(0.15, 0.90, uv.y) * input.pane.z;
                half3 behindGlass = glass + reflection + lit * interior * brightness *
                    (0.72h + 0.28h * detail) * lerp(1.0, roomLight * 0.78, input.pane.z);
                half3 frame = half3(0.029h, 0.038h, 0.048h) + glass * 0.18h;
                half3 color = lerp(frame, behindGlass, opening);
                return half4(MixFog(color, input.fog), 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
