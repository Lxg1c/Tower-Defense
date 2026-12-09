Shader "Tower Defense/City Surface Detail"
{
    Properties
    {
        _BaseMap ("Original surface", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.5, 0.53, 0.56, 1)
        [NoScaleOffset] _GrainMap ("Surface grain", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _ReliefMap ("Surface relief", 2D) = "bump" {}
        _GrainSize ("Texture repeat (m)", Float) = 2.8
        _WorldBase ("Project the base map in world space", Range(0, 1)) = 0
        _GrainAmount ("Grain contrast", Range(0, 1)) = 0.5
        _ReliefStrength ("Relief strength", Range(0, 1)) = 0.4
        _PanelJoints ("Facade joints", Range(0, 1)) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _YardGrid ("Powered yard", Range(0, 1)) = 0
        _YardSeamStrength ("Yard panel seam", Range(0, 1)) = 0.22
        _YardPowered ("Node is online", Range(0, 1)) = 0
        _YardPowerProgress ("Conduit startup progress", Range(0, 1)) = 1
        [HideInInspector] _FixedYardChannels ("Fixed floor conduits", Float) = 1
        [HideInInspector] _ConduitGrid ("Conduit grid origin and cell size", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ConduitGridAxes ("Conduit grid axes", Vector) = (1, 0, 0, 1)
        _YardBounds ("Yard XZ bounds", Vector) = (-36, -36, 34, 1)
        _YardCore ("Power source XZ", Vector) = (-0.6, -28.68, 0, 0)
        [HDR] _YardRailColor ("Power conduit", Color) = (0.32, 0.13, 0.66, 1)
        [HDR] _YardPulseColor ("Power pulse", Color) = (1.45, 0.65, 2.45, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "City Surface Forward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_GrainMap);
            SAMPLER(sampler_GrainMap);
            TEXTURE2D(_ReliefMap);
            SAMPLER(sampler_ReliefMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _GrainSize;
                half _WorldBase;
                half4 _BaseColor;
                half _GrainAmount;
                half _ReliefStrength;
                half _PanelJoints;
                half _Metallic;
                half _Smoothness;
                half _YardGrid;
                half _YardSeamStrength;
                half _YardPowered;
                float _YardPowerProgress;
                half _FixedYardChannels;
                float4 _ConduitGrid;
                float4 _ConduitGridAxes;
                float4 _YardBounds;
                float4 _YardCore;
                half4 _YardRailColor;
                half4 _YardPulseColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 fogAndVertexLight : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogAndVertexLight = half4(ComputeFogFactor(position.positionCS.z),
                    VertexLighting(position.positionWS, output.normalWS));
                return output;
            }

            half2 PowerChannel(float offset, float travel, float pixelWidth)
            {
                float twin = abs(abs(offset) - 0.13);
                half rail = 1.0h - smoothstep(0.038, 0.072 + pixelWidth, twin);
                float phase = frac((travel - _Time.y * 5.2) / 8.5);
                half packet = smoothstep(0.0, 0.035, phase) * (1.0h - smoothstep(0.05, 0.29, phase));
                half glimmer = 1.0h - smoothstep(0.13, 0.48 + pixelWidth, abs(offset));
                return half2(max(rail, glimmer * 0.17h), packet * max(rail, glimmer * 0.25h));
            }

            half3 PowerSegment(float along, float offset, float length, float startDistance, float aa,
                bool startingUp, float front)
            {
                float ends = smoothstep(-0.19 - aa, -0.10, along) *
                    (1.0 - smoothstep(length + 0.10, length + 0.19 + aa, along));
                float travel = startDistance + clamp(along, 0.0, length);
                half2 channel = PowerChannel(offset, travel, aa);
                half lit = 1.0h;
                half leadingPulse = 0.0h;
                if (startingUp)
                {
                    float behindFront = front - travel;
                    lit = smoothstep(-0.35, 0.85, behindFront);
                    leadingPulse = smoothstep(-0.45, 0.05, behindFront) *
                        (1.0h - smoothstep(0.15, 1.55, behindFront));
                }
                return half3(channel.x, channel.x * lit, max(channel.y * lit, channel.x * leadingPulse)) * ends;
            }

            half3 PowerBranch(float2 fromCore, float branchZ, float turnX, float turnLength, float endX, float aa,
                bool startingUp, float front)
            {
                float z = fromCore.y - branchZ;
                float x = fromCore.x - turnX;
                half3 feed = PowerSegment(fromCore.x, z, turnX, branchZ, aa, startingUp, front);
                half3 turn = PowerSegment(z, x, turnLength, branchZ + turnX, aa, startingUp, front);
                half3 tail = PowerSegment(x, z - turnLength, endX - turnX, branchZ + turnX + turnLength,
                    aa, startingUp, front);
                return max(max(feed, turn), tail);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 axis = abs(normal);
                bool top = axis.y >= max(axis.x, axis.z);
                bool side = axis.x > axis.z;
                float2 face = top ? input.positionWS.xz :
                    float2(side ? input.positionWS.z : input.positionWS.x, input.positionWS.y);
                float2 grainUV = face / _GrainSize;
                bool yardTop = top && _YardGrid > 0.5h;
                float2 panelPosition = face - _YardBounds.xy;
                float2 tileSize = 5.2;
                float2 surfaceUV = grainUV;
                if (yardTop && _ConduitGrid.z > 0.1 && _ConduitGrid.w > 0.1)
                {
                    float2 relative = face - _ConduitGrid.xy;
                    panelPosition = float2(dot(relative, _ConduitGridAxes.xy), dot(relative, _ConduitGridAxes.zw));
                    tileSize = _ConduitGrid.zw;
                    // The steel texture repeats its plate seams at half-height.
                    surfaceUV = panelPosition / (2.0 * tileSize);
                }
                half3 grainColor = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, grainUV).rgb;
                half grain = dot(grainColor, half3(0.2126h, 0.7152h, 0.0722h));
                half3 relief = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, surfaceUV), _ReliefStrength);
                half3 tilt = top ? half3(relief.x, 0, relief.y) :
                    (side ? half3(0, relief.y, relief.x) : half3(relief.x, relief.y, 0));
                normal = normalize(normal + tilt);

                float course = face.y / 2.35;
                float panel = (face.x + frac(floor(course) * 0.5) * 1.8) / 3.6;
                float2 joints = abs(frac(float2(panel, course) + 0.5) - 0.5);
                float2 jointAA = max(fwidth(float2(panel, course)) * 0.85, 0.001);
                float2 seams = smoothstep(float2(0.003, 0.004), float2(0.003, 0.004) + jointAA, joints);
                half recess = top ? 0.0h : _PanelJoints * (1.0h - min(seams.x, seams.y));
                half weather = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, grainUV * 0.34 + 0.37).g;
                half variation = lerp(1.0h, 0.67h + 0.95h * grain + 0.45h * weather, _GrainAmount);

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
                half3 original = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, lerp(input.uv, surfaceUV, _WorldBase)).rgb;
                surface.albedo = original * _BaseColor.rgb * variation * (1.0h - recess);
                surface.normalTS = half3(0, 0, 1);
                surface.metallic = _Metallic;
                surface.smoothness = saturate(_Smoothness + (grain - 0.35h) * 0.22h);
                if (yardTop)
                {
                    float2 seam = abs(frac(panelPosition / tileSize + 0.5) - 0.5) * tileSize;
                    float aa = max(fwidth(face.x), fwidth(face.y)) * 0.75;
                    float panelSeam = 1.0 - smoothstep(0.018, 0.046 + aa, min(seam.x, seam.y));
                    surface.albedo *= 1.0h - _YardSeamStrength * panelSeam;
                }
                if (yardTop && _FixedYardChannels > 0.5h)
                {
                    float aa = max(fwidth(face.x), fwidth(face.y)) * 0.75;
                    float2 fromCore = face - _YardCore.xy;
                    bool left = fromCore.x < 0.0;
                    float leftWidth = _YardCore.x - _YardBounds.x;
                    float rightWidth = _YardBounds.z - _YardCore.x;
                    float sideWidth = left ? leftWidth : rightWidth;
                    float spineLength = max(0.1, _YardBounds.w - _YardCore.y - 3.2);
                    float firstBranch = spineLength * (left ? 0.14 : 0.21);
                    float branchSpacing = spineLength * 0.26;
                    float turnLength = spineLength * 0.13;
                    float branchIndex = clamp(round((fromCore.y - firstBranch - turnLength * 0.5) / branchSpacing), 0.0, 2.0);
                    float branchZ = firstBranch + branchIndex * branchSpacing;
                    float middleBranch = 1.0 - abs(branchIndex - 1.0);
                    float turnX = sideWidth * lerp(0.37, 0.24, middleBranch);
                    float endX = sideWidth * lerp(0.77, 0.59, middleBranch);
                    bool startingUp = _YardPowered > 0.5h && _YardPowerProgress < 1.0;
                    float lastBranchEnd = spineLength * (0.21 + 2.0 * 0.26) + turnLength +
                        max(leftWidth, rightWidth) * 0.77;
                    float front = lerp(-1.7, max(spineLength, lastBranchEnd) + 2.0, _YardPowerProgress);
                    half3 spine = PowerSegment(fromCore.y, fromCore.x, spineLength, 0.0, aa, startingUp, front);
                    half3 branch = PowerBranch(float2(abs(fromCore.x), fromCore.y), branchZ, turnX, turnLength,
                        endX, aa, startingUp, front);
                    half3 energy = max(spine, branch);
                    surface.albedo *= 1.0h - 0.36h * energy.x;
                    surface.emission = (_YardRailColor.rgb * energy.y + _YardPulseColor.rgb * energy.z) * _YardPowered;
                }
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, lighting.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
