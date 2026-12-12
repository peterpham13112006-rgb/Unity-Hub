Shader "Hidden/IslandLife/AtlasBake"
{
 Properties { _BaseMap("Albedo",2D)="white"{} _BaseColor("Tint",Color)=(1,1,1,1) _Ground("Ground",Float)=0 _Dirt("Dirt",Float)=0 _VertexBlend("Blend",Float)=0 _VertexAlpha("Alpha",Float)=0 _Cutout("Cutout",Float)=0 _VertexColor("Vertex color",Float)=0 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass {
  Tags {"LightMode"="UniversalForwardOnly"} Cull Off ZWrite On
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
  float4 _BaseMap_ST,_BaseColor;float _Ground,_Dirt,_VertexBlend,_VertexAlpha,_Cutout,_VertexColor;
  struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 c:COLOR;};
  struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;float4 c:TEXCOORD2;float3 w:TEXCOORD3;};
  V vert(A i){V o;o.w=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);o.c=i.c;return o;}
  half4 frag(V i):SV_Target {
   half4 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
   clip(lerp(1,i.c.a,_VertexAlpha)-.15);clip(lerp(1,tex.a,_Cutout)-.4);
   half3 base=tex.rgb*_BaseColor.rgb*lerp(1,i.c.rgb,_VertexColor);
   if(_Ground>.5){float dirt=lerp(_Dirt,i.c.r,_VertexBlend);base=lerp(half3(.27,.39,.20),half3(.56,.43,.28),dirt);base*=.95+.05*sin(i.w.x*2.1+i.w.z*1.7);}
   float shade=.69+.31*saturate(dot(normalize(i.n),normalize(float3(-.3,1,.35))));
   return half4(base*shade,1);
  }
  ENDHLSL
 } }
}
