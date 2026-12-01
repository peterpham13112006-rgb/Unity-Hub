Shader "IslandLife/Survival Meadow"
{
 Properties{_BaseColor("Lá",Color)=(.25,.32,.12,1)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass{Tags{"LightMode"="UniversalForwardOnly"} Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)half4 _BaseColor;CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;};
 V Vert(A i){V o;float3 w=TransformObjectToWorld(i.p.xyz);w.xz+=float2(sin(w.x*1.9+w.z*.7+_Time.y*1.2),cos(w.z*1.6+_Time.y))*.025*i.uv.y*i.uv.y;o.w=w;o.p=TransformWorldToHClip(w);o.n=normalize(TransformObjectToWorldNormal(i.n)+float3(0,1,0));o.uv=i.uv;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target{Light l=GetMainLight(TransformWorldToShadowCoord(i.w));half lighting=saturate(dot(normalize(i.n),l.direction))*.65+.35;half3 c=_BaseColor.rgb*lerp(.45,1.25,i.uv.y)*(SampleSH(half3(0,1,0))+l.color*lighting*l.shadowAttenuation);return half4(MixFog(c,i.fog),1);}
 ENDHLSL}
 }
}
