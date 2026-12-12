Shader "IslandLife/Weathered Architecture"
{
 Properties {
  _BaseMap("Original albedo",2D)="white"{} _BaseColor("Original tint",Color)=(1,1,1,1)
  _DetailMap("Weathered albedo",2D)="white"{} _BumpMap("Relief",2D)="bump"{} _MaskMap("Roughness AO height",2D)="white"{}
  _WoodMap("Atlas wood",2D)="white"{} _RoofMap("Atlas tiles",2D)="white"{} _StoneMap("Atlas stone",2D)="white"{}
  _WoodNormal("Wood relief",2D)="bump"{} _RoofNormal("Tile relief",2D)="bump"{} _StoneNormal("Stone relief",2D)="bump"{}
  _Atlas("Mixed architecture atlas",Float)=0
  _Tiling("Detail per metre",Float)=3 _HasSource("Original atlas",Float)=0 _Age("Weathering",Range(0,1))=.5
  _Metallic("Metal",Range(0,1))=0 _Cull("Cull",Float)=2
 }
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {Name "Aged surfaces" Tags{"LightMode"="UniversalForwardOnly"} Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_instancing
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile _ _ADDITIONAL_LIGHTS
 #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
 TEXTURE2D(_DetailMap);SAMPLER(sampler_DetailMap);
 TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
 TEXTURE2D(_MaskMap);SAMPLER(sampler_MaskMap);
 TEXTURE2D(_WoodMap);TEXTURE2D(_RoofMap);TEXTURE2D(_StoneMap);
 TEXTURE2D(_WoodNormal);TEXTURE2D(_RoofNormal);TEXTURE2D(_StoneNormal);
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST;half4 _BaseColor;float _Tiling,_HasSource,_Age,_Metallic,_Cull,_Atlas;
 CBUFFER_END
 float _IslandRainWet;
 struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
 V Vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_TRANSFER_INSTANCE_ID(i,o);VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.n=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);o.fog=ComputeFogFactor(o.p.z);return o;}
 half Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 half Noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(Hash(a),Hash(a+float2(1,0)),b.x),lerp(Hash(a+float2(0,1)),Hash(a+1),b.x),b.y);}
 half4 Frag(V i):SV_Target{
 UNITY_SETUP_INSTANCE_ID(i);
 half3 n=normalize(i.n),an=abs(n);float2 uv=an.y>an.x&&an.y>an.z?i.w.xz:an.x>an.z?i.w.zy:i.w.xy;uv*=_Tiling;
 half3 detail=SAMPLE_TEXTURE2D(_DetailMap,sampler_DetailMap,uv).rgb;
 half3 original=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 half3 albedo=lerp(detail*_BaseColor.rgb,original*lerp(.88,1.1,detail.g),_HasSource);
 half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),.52);
 if(_Atlas>.5){
  half3 reference=half3(.78,.74,.64);
  if(original.r>original.g*1.48&&original.r>original.b*1.7){
   detail=SAMPLE_TEXTURE2D(_RoofMap,sampler_DetailMap,uv*.62).rgb;reference=half3(.55,.26,.15);
   normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_RoofNormal,sampler_BumpMap,uv*.62),.40);
  }else if(original.r>original.g*1.14&&original.g>original.b*1.15&&original.g<.30){
   detail=SAMPLE_TEXTURE2D(_WoodMap,sampler_DetailMap,uv).rgb;reference=half3(.48,.38,.28);
   normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_WoodNormal,sampler_BumpMap,uv),.35);
  }else if(max(original.r,max(original.g,original.b))-min(original.r,min(original.g,original.b))<.10&&original.r<.48){
   detail=SAMPLE_TEXTURE2D(_StoneMap,sampler_DetailMap,uv*.80).rgb;reference=half3(.57,.58,.50);
   normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_StoneNormal,sampler_BumpMap,uv*.80),.40);
  }
  albedo=original*lerp(half3(1,1,1),clamp(detail/reference,.42,1.32),.80);
 }
 half3 tangent=normalize(abs(n.y)>.95?float3(1,0,0):cross(float3(0,1,0),n));
 half3 bitangent=cross(n,tangent);half3 normalWS=normalize(n+normalTS.x*tangent*.6+normalTS.y*bitangent*.6);
 half3 mask=SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,uv).rgb;
 half patches=Noise(i.w.xz*3.1+i.w.y*.3);
 half moss=smoothstep(.62,.88,patches)*_Age*saturate(.35+n.y*.65);
 half rain=saturate(_IslandRainWet)*saturate(.15+n.y*.85)*_Age;
 albedo=lerp(albedo,albedo*half3(.65,.80,.48),moss*.65);
 // Narrow runoff stains follow gravity on walls; broad patina remains different on each facade.
 half vertical=1-abs(n.y);
 float lateral=an.x>an.z?i.w.z:i.w.x;
 half streak=smoothstep(.57,.82,Noise(float2(lateral*8.3,i.w.y*.18)))*vertical*_Age*(1-_Metallic);
 half damp=saturate(1-smoothstep(.02,.34,i.w.y-GetObjectToWorldMatrix()[1].w))*vertical*_Age;
 albedo*=1-streak*(.07+rain*.10)-damp*.075;
 albedo=lerp(albedo,albedo*half3(.78,.87,.64),damp*patches*.16);
 albedo*=lerp(1,.82,rain);albedo*=lerp(.92,1.04,Noise(i.w.xz*.43))*lerp(.88,1,mask.g);
 InputData d=(InputData)0;d.positionWS=i.w;d.positionCS=i.p;d.normalWS=normalWS;d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);d.shadowCoord=TransformWorldToShadowCoord(i.w);d.bakedGI=SampleSH(normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=1;
 SurfaceData s=(SurfaceData)0;s.albedo=albedo;s.alpha=1;s.normalTS=normalTS;s.metallic=_Metallic;s.smoothness=lerp(clamp(1-mask.r,.035,.24),.35,rain);s.occlusion=mask.g;
 half4 c=UniversalFragmentPBR(d,s);c.rgb=MixFog(c.rgb,i.fog);return c;
 }
 ENDHLSL }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
