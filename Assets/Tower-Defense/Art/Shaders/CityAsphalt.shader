Shader "Tower Defense/City Asphalt"
{
    Properties
    {
        [NoScaleOffset] _RoadAtlas ("Road surface atlas", 2D) = "white" {}
        [NoScaleOffset] [Normal] _RoadNormal ("Road normal atlas", 2D) = "bump" {}
        _AtlasPatch ("Unmarked asphalt patch", Vector) = (0.008, 0.016, 0.32, 0.19)
        _TileSize ("Tile size (m)", Float) = 4.2
        _BaseColor ("Tint", Color) = (0.92, 0.95, 1, 1)
        _BumpScale ("Surface relief", Range(0, 1)) = 0.26
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "Asphalt Forward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RoadAtlas);
            SAMPLER(sampler_RoadAtlas);
            TEXTURE2D(_RoadNormal);
            SAMPLER(sampler_RoadNormal);

            CBUFFER_START(UnityPerMaterial)
                float4 _AtlasPatch;
                float _TileSize;
                half4 _BaseColor;
                half _BumpScale;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 fogAndVertexLight : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogAndVertexLight = half4(ComputeFogFactor(position.positionCS.z),
                    VertexLighting(position.positionWS, output.normalWS));
                return output;
            }

            float Hash(float2 p)
            {
                float3 v = frac(float3(p.xyx) * 0.1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float Wear(float2 metres)
            {
                float2 cell = floor(metres);
                float2 f = frac(metres);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 tiles = input.positionWS.xz / _TileSize;
                float2 mirrored = 1.0 - abs(frac(tiles * 0.5) * 2.0 - 1.0);
                float2 uv = _AtlasPatch.xy + mirrored * _AtlasPatch.zw;
                float2 uvDx = ddx(tiles) * _AtlasPatch.zw;
                float2 uvDy = ddy(tiles) * _AtlasPatch.zw;
                half3 atlasColor = SAMPLE_TEXTURE2D_GRAD(_RoadAtlas, sampler_RoadAtlas, uv, uvDx, uvDy).rgb;
                half grain = dot(atlasColor, half3(0.2126h, 0.7152h, 0.0722h));
                half3 asphalt = lerp(half3(0.058h, 0.061h, 0.063h), grain.xxx, 0.55h);
                half3 relief = UnpackNormalScale(
                    SAMPLE_TEXTURE2D_GRAD(_RoadNormal, sampler_RoadNormal, uv, uvDx, uvDy), _BumpScale);
                half2 signOfTile = 1.0h - 2.0h * step(1.0, frac(tiles * 0.5) * 2.0);
                relief.xy *= signOfTile;

                half wear = lerp(0.945h, 1.045h, Wear(input.positionWS.xz * 0.33));
                half3 normal = normalize(input.normalWS +
                    half3(relief.x, 0.0h, relief.y) * saturate(input.normalWS.y));

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.normalWS = normal;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.fogCoord = input.fogAndVertexLight.x;
                lighting.vertexLighting = input.fogAndVertexLight.yzw;
                lighting.bakedGI = SampleSH(normal);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = asphalt * _BaseColor.rgb * wear;
                surface.normalTS = half3(0, 0, 1);
                surface.smoothness = 0.085h;
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, lighting.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
