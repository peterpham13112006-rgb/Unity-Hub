Shader "IslandLife/Natural Island Ground"
{
 Properties{
 _BaseMap("Soil albedo",2D)="white"{} _BumpMap("Soil normal",2D)="bump"{} _RoughMap("Roughness",2D)="white"{} _AOMap("AO",2D)="white"{}
 _GrassMap("Grass soil",2D)="white"{} _GrassNormal("Grass normal",2D)="bump"{}
 _BaseColor("Soil tint",Color)=(.95,.86,.73,1) _GrassColor("Meadow tint",Color)=(.82,.88,.65,1)
 _Tiling("Detail per unit",Float)=1.15 _BumpScale("Relief",Float)=.75 _UseColor("Vertex blend",Float)=0 _ZWrite("Depth",Float)=1 _GroundMode("0 Soil 1 Grass 2 Sand 3 Rock",Float)=0
 }
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15"}
 Pass{Tags{"LightMode"="UniversalForwardOnly"} Blend SrcAlpha OneMinusSrcAlpha ZWrite [_ZWrite] Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile _ _ADDITIONAL_LIGHTS
 #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);TEXTURE2D(_RoughMap);SAMPLER(sampler_RoughMap);TEXTURE2D(_AOMap);SAMPLER(sampler_AOMap);TEXTURE2D(_GrassMap);SAMPLER(sampler_GrassMap);TEXTURE2D(_GrassNormal);SAMPLER(sampler_GrassNormal);
 CBUFFER_START(UnityPerMaterial)half4 _BaseColor,_GrassColor;float _Tiling,_BumpScale,_UseColor,_ZWrite,_GroundMode;CBUFFER_END
 float _IslandRainWet;
 struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;half fog:TEXCOORD2;};
 V Vert(A i){V o;VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.n=TransformObjectToWorldNormal(i.n);o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float Noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(Hash(a),Hash(a+float2(1,0)),b.x),lerp(Hash(a+float2(0,1)),Hash(a+1),b.x),b.y);}
 half4 Frag(V i):SV_Target{
 clip(lerp(1,i.c.a,step(.5,_UseColor))-.001f);
 float2 uv=i.w.xz*_Tiling;float macro=Noise(i.w.xz*.39);float blend=smoothstep(.25,.75,Noise(i.w.xz*.73));float2 rotated=float2(-uv.y,uv.x)*.63+float2(3.1,7.4);
 half3 soil=lerp(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,rotated).rgb,blend*.4);
 half3 grass=SAMPLE_TEXTURE2D(_GrassMap,sampler_GrassMap,i.w.xz*.78).rgb;
 // The existing tropical texture is deliberately mixed with earth rather than painting a neon lawn.
 grass=lerp(soil*half3(.59,.69,.40),grass*.53,.35);
 float dirt=_GroundMode<.5?1:0;if(_UseColor>.5)dirt=saturate(i.c.r);
 half3 soilNormal=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),_BumpScale);
 half3 grassNormal=UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal,sampler_GrassNormal,i.w.xz*.78),.6);
 float meadow=_GroundMode>.5&&_GroundMode<1.5?1-dirt:(_UseColor>.5?1-dirt:0);
 half3 albedo=lerp(soil*_BaseColor.rgb,grass*_GrassColor.rgb,meadow)*lerp(.82,1.12,macro);
 float wet=smoothstep(.37,.72,Noise(i.w.xz*.92)+Noise(i.w.xz*2.2)*.16)*saturate(_IslandRainWet)*lerp(1,.24,meadow);
 half3 normalTS=normalize(lerp(soilNormal,grassNormal,meadow));normalTS.xy*=1-wet*.35;half3 n=normalize(i.n),t=normalize(float3(1,0,0)-n*n.x),b=cross(t,n);
 InputData d=(InputData)0;d.positionWS=i.w;d.positionCS=i.p;d.normalWS=NormalizeNormalPerPixel(mul(normalTS,half3x3(t,b,n)));d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);d.shadowCoord=TransformWorldToShadowCoord(i.w);d.bakedGI=SampleSH(d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=1;
 SurfaceData s=(SurfaceData)0;s.albedo=albedo*lerp(1,.67,wet);s.alpha=1;s.normalTS=normalTS;s.metallic=0;s.smoothness=lerp(clamp(1-SAMPLE_TEXTURE2D(_RoughMap,sampler_RoughMap,uv).r,.025,.16),.52,wet);s.occlusion=lerp(1,SAMPLE_TEXTURE2D(_AOMap,sampler_AOMap,uv).r,.6);
 half4 c=UniversalFragmentPBR(d,s);c.rgb=MixFog(c.rgb,i.fog);c.a=_UseColor>.5?i.c.a:1;return c;
 }
 ENDHLSL}
 Pass {
  Name "GroundDepth" Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R Cull Off
  HLSLPROGRAM
  #pragma vertex DepthVert
  #pragma fragment DepthFrag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor,_GrassColor;float _Tiling,_BumpScale,_UseColor,_ZWrite,_GroundMode;
  CBUFFER_END
  struct DIn {float4 p:POSITION;half4 c:COLOR;};
  struct DOut {float4 p:SV_POSITION;half alpha:TEXCOORD0;};
  DOut DepthVert(DIn i){DOut o;o.p=TransformObjectToHClip(i.p.xyz);o.alpha=lerp(1,i.c.a,step(.5,_UseColor));return o;}
  half4 DepthFrag(DOut i):SV_Target{clip(_ZWrite-.5);clip(i.alpha-.98);return 0;}
  ENDHLSL
 }

 }
}
