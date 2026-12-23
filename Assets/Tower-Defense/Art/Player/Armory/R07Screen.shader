Shader "Tower Defense/R07 barrier"
{
    Properties { _Charge("Charge",Range(0,1))=1 _Hit("Impact",Range(0,1))=0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Charge, _Hit;
            CBUFFER_END
            struct V { float4 position:POSITION; float2 uv:TEXCOORD0; };
            struct F { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            F vert(V v)
            {
                F o; o.position=TransformObjectToHClip(v.position.xyz); o.uv=v.uv; return o;
            }
            half4 frag(F i):SV_Target
            {
                float2 p = abs(i.uv*2-1);
                float edge = max(max(p.x,p.y),p.x*.55+p.y);
                edge = max(edge,p.x+p.y*.23);
                clip(1-edge);
                float rim = smoothstep(.925,.98,edge);
                float2 sampleUV = i.uv * float2(9,5);
                float2 spacing = float2(1,1.732);
                float2 a = abs(frac(sampleUV/spacing+.5)-.5)*spacing;
                float2 b = abs(frac(sampleUV/spacing)-.5)*spacing;
                float2 cell = dot(a,a)<dot(b,b)?a:b;
                float grid = smoothstep(.45,.5,max(cell.x,dot(cell,float2(.5,.866))));
                float ready = 1 - smoothstep(_Charge-.012,_Charge+.012,i.uv.y);
                float intensity = rim + .4*grid + _Hit*.55;
                float3 tint = lerp(float3(.025,.19,.4),float3(.025,.62,1.0),ready);
                return half4(tint + intensity * float3(.28,.65,.78),saturate(.07 + .23*ready + intensity));
            }
            ENDHLSL
        }
    }
}
