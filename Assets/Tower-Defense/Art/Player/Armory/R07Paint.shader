Shader "Tower Defense/R07 equipment"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V { float4 position:POSITION; half3 normal:NORMAL; half4 color:COLOR; };
            struct F { float4 position:SV_POSITION; half4 color:COLOR; half3 normal:TEXCOORD0; half3 eye:TEXCOORD1; half fog:TEXCOORD2; };
            F vert(V v)
            {
                F o;
                float3 p = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(p);
                o.eye = GetWorldSpaceNormalizeViewDir(p);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 frag(F f):SV_Target
            {
                Light sun = GetMainLight();
                half3 n = normalize(f.normal);
                half3 eye = normalize(f.eye);
                half rim = 1 - saturate(dot(eye,n));
                half3 tint = f.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = SRGBToLinear(tint);
                #endif
                half3 c = tint * (.37h + .16h * n.y + sun.color * saturate(dot(sun.direction,n)) * .64h);
                half shine = pow(saturate(dot(n,SafeNormalize(eye+sun.direction))),25);
                c += half3(.7,.78,1) * (rim*rim*.076h+shine*.13h);
                return half4(MixFog(lerp(c,tint*1.65h,f.color.a),f.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
