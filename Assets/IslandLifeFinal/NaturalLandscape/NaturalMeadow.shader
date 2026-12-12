Shader "IslandLife/Natural Patch Meadow"
{
 Properties{_BaseColor("Grass",Color)=(.35,.42,.17,1)}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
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
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half4 c:COLOR;half fog:TEXCOORD3;};
 V Vert(A i){V o;float3 w=TransformObjectToWorld(i.p.xyz);float tip=saturate(i.uv.y);w.xz+=float2(sin(w.x*1.7+w.z*.8+_Time.y*1.25),cos(w.z*1.4+_Time.y))*.018*tip*tip;o.w=w;o.p=TransformWorldToHClip(w);o.n=normalize(TransformObjectToWorldNormal(i.n)+float3(0,.7,0));o.uv=i.uv;o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target{Light l=GetMainLight(TransformWorldToShadowCoord(i.w));half direct=saturate(dot(normalize(i.n),l.direction))*.62+.38;half transmission=pow(saturate(dot(-GetWorldSpaceNormalizeViewDir(i.w),l.direction)),3)*.14;half3 c=_BaseColor.rgb*i.c.rgb*lerp(.43,1.23,saturate(i.uv.y))*(SampleSH(half3(0,1,0))+l.color*(direct+transmission)*l.shadowAttenuation);return half4(MixFog(c,i.fog),1);}
 ENDHLSL}
 }
}
