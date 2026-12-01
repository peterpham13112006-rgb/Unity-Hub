Shader "IslandLife/Survival Puddles"
{
 Properties{_BaseColor("Nước đọng",Color)=(.18,.22,.20,.68)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30"}
 Pass{Tags{"LightMode"="UniversalForwardOnly"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
 CBUFFER_START(UnityPerMaterial) half4 _BaseColor;CBUFFER_END
 float _IslandRainWet,_IslandRainActive;
 struct A{float4 p:POSITION;half4 c:COLOR;};struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half4 c:COLOR;half fog:TEXCOORD1;};
 V Vert(A i){V o;VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 float Hash(float2 v){return frac(sin(dot(v,float2(12.9898,78.233)))*43758.5453);}
 half4 Frag(V i):SV_Target{
 float2 q=i.w.xz*6;float2 cell=floor(q),uv=frac(q)-.5;float phase=frac(_Time.y*1.7+Hash(cell));float radius=length(uv);float ring=sin((radius-phase*.65)*70)*exp(-abs(radius-phase*.65)*32)*(1-phase)*_IslandRainActive;
 half3 n=normalize(half3(sin(i.w.x*8+_Time.y)*.012+ring*.07,1,cos(i.w.z*7+_Time.y)*.012+ring*.07));
 InputData d=(InputData)0;d.positionWS=i.w;d.positionCS=i.p;d.normalWS=n;d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);d.shadowCoord=TransformWorldToShadowCoord(i.w);d.bakedGI=SampleSH(n);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=1;
 SurfaceData s=(SurfaceData)0;s.albedo=_BaseColor.rgb;s.alpha=1;s.smoothness=.94;s.metallic=0;s.occlusion=1;s.normalTS=half3(0,0,1);half4 c=UniversalFragmentPBR(d,s);half fres=pow(1-saturate(dot(n,d.viewDirectionWS)),4);c.rgb=MixFog(c.rgb+fres*half3(.16,.20,.22)+ring*.05,i.fog);c.a=i.c.a*_BaseColor.a*lerp(.18,1,saturate(_IslandRainWet));return c;}
 ENDHLSL}
 }
}
