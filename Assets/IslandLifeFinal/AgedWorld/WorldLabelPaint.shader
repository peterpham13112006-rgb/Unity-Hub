Shader "IslandLife/World Label Paint"
{
 Properties{_MainTex("Font atlas",2D)="white"{}}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent"}
 Pass{Tags{"LightMode"="UniversalForwardOnly"}Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off Offset -1,-1
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:COLOR;half3 n:TEXCOORD2;half fog:TEXCOORD3;};
 V Vert(A i){V o;VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.uv=i.uv;o.color=i.color;o.n=TransformObjectToWorldNormal(i.n);o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target{half alpha=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a*i.color.a;clip(alpha-.01);Light light=GetMainLight(TransformWorldToShadowCoord(i.w));half3 shade=clamp(SampleSH(normalize(i.n))+light.color*(.35+.65*abs(dot(normalize(i.n),light.direction)))*light.shadowAttenuation,.16,1.15);return half4(MixFog(i.color.rgb*shade,i.fog),alpha);}
 ENDHLSL}
 }
}
