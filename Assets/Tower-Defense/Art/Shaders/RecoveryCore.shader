Shader "Tower Defense/Recovery Core" {

 SubShader {
 Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Input { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
 struct Interp { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };

 Interp vert(Input i) {
 Interp o;
 float3 ws=TransformObjectToWorld(i.positionOS.xyz);
 o.positionCS=TransformWorldToHClip(ws);
 o.n=TransformObjectToWorldNormal(i.normalOS);
 o.v=GetWorldSpaceViewDir(ws);
 return o;
 }
 float4 frag(Interp i):SV_Target {
 float3 n=normalize(i.n);
 float f=saturate(dot(n,normalize(i.v)));
 float t=_Time.y;
 float w=sin(n.z*5+t*2)+sin(n.x*8+n.y*3-t*4)*0.45;
 float a=sin(dot(n,float3(2,8,2))+t*3+w);
 float b=sin(dot(n,float3(9,-3,4))-t*2-w);
 float lace=pow(saturate(1-abs(a)*1.8),4)+pow(saturate(1-abs(b)*2.1),5);
 float3 base=lerp(float3(0.13,0.015,0.56),float3(0.012,0.41,0.98),f);
 float3 col=base+float3(0.03,0.68,0.87)*(lace+0.22*sin(w+t));
 col+=float3(0.43,1,1)*pow(1-f,2.1)*2.8;
 col+=float3(1.3,1.3,1.1)*pow(f,7.8+1.5*sin(t*4));
 return float4(col,1);
 }
 ENDHLSL
 }
 }
}
