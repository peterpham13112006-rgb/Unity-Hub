Shader "IslandLife/Natural Island Ground"
{
 Properties{
 _BaseMap("Soil albedo",2D)="white"{} _BumpMap("Soil normal",2D)="bump"{} _RoughMap("Roughness",2D)="white"{} _AOMap("AO",2D)="white"{}
 _GrassMap("Grass soil",2D)="white"{} _GrassNormal("Grass normal",2D)="bump"{}
 _BaseColor("Soil tint",Color)=(.95,.86,.73,1) _GrassColor("Meadow tint",Color)=(.82,.88,.65,1)
 _Tiling("Detail per unit",Float)=1.15 _BumpScale("Relief",Float)=.75 _UseColor("Vertex blend",Float)=0 _ZWrite("Depth",Float)=1 _GroundMode("0 Soil 1 Grass 2 Sand 3 Rock",Float)=0
 _ZoneTex("Authored dirt zones",2D)="black"{} _ZoneWorld("Zone min X/Z and inverse size",Vector)=(0,0,0,0) _UseZones("Use coherent world zones",Float)=0
 _ShoreBand("Blend low shore into inland ground",Float)=0 _SandMap("Shore sand albedo",2D)="white"{} _SandNormal("Shore sand normal",2D)="bump"{}
 _CliffBand("Blend steep rock into ordinary ground",Float)=0 _CliffMap("Cliff rock albedo",2D)="white"{} _CliffNormal("Cliff rock normal",2D)="bump"{}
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
 #define ISLAND_GROUND_FORWARD 1
 #include "Assets/IslandLifeFinal/NaturalLandscape/CleanGroundSurface.hlsl"
 struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;half fog:TEXCOORD2;};
 V Vert(A i){V o;VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.n=TransformObjectToWorldNormal(i.n);o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target{
 clip(lerp(1,i.c.a,step(.5,_UseColor))-.001f);
 IslandGroundSurface ground=IslandEvaluateGround(i.w,i.n,i.c,false);
 half3 normalTS=ground.normalTS;half3 n=normalize(i.n);half3 axis=abs(n.x)>.9?half3(0,0,1):half3(1,0,0);half3 t=normalize(axis-n*dot(axis,n)),b=cross(t,n);
 InputData d=(InputData)0;d.positionWS=i.w;d.positionCS=i.p;d.normalWS=NormalizeNormalPerPixel(mul(normalTS,half3x3(t,b,n)));d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);d.shadowCoord=TransformWorldToShadowCoord(i.w);d.bakedGI=SampleSH(d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=1;
 SurfaceData s=(SurfaceData)0;s.albedo=ground.albedo;s.alpha=1;s.normalTS=normalTS;s.metallic=0;s.smoothness=ground.smoothness;s.occlusion=ground.occlusion;
 half4 c=UniversalFragmentPBR(d,s);c.rgb=MixFog(c.rgb,i.fog);c.a=_UseColor>.5?i.c.a:1;return c;
 }
 ENDHLSL}
 Pass {
  Name "GroundDepth" Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R Cull Off
  HLSLPROGRAM
  #pragma vertex DepthVert
  #pragma fragment DepthFrag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Assets/IslandLifeFinal/NaturalLandscape/CleanGroundSurface.hlsl"
  struct DIn {float4 p:POSITION;half4 c:COLOR;};
  struct DOut {float4 p:SV_POSITION;half alpha:TEXCOORD0;};
  DOut DepthVert(DIn i){DOut o;o.p=TransformObjectToHClip(i.p.xyz);o.alpha=lerp(1,i.c.a,step(.5,_UseColor));return o;}
  half4 DepthFrag(DOut i):SV_Target{clip(_ZWrite-.5);clip(i.alpha-.98);return 0;}
  ENDHLSL
 }

 Pass {
  // Deferred SSAO needs normals from forward-only ground, using the same solid-alpha mask.
  Name "GroundDepthNormals" Tags {"LightMode"="DepthNormalsOnly"} ZWrite On Cull Off
  HLSLPROGRAM
  #pragma vertex GroundNormalsVert
  #pragma fragment GroundNormalsFrag
  #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
 #include "Assets/IslandLifeFinal/NaturalLandscape/CleanGroundSurface.hlsl"
  struct NIn {float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};
  struct NOut {float4 p:SV_POSITION;half3 n:TEXCOORD0;half alpha:TEXCOORD1;};
  NOut GroundNormalsVert(NIn i){NOut o;o.p=TransformObjectToHClip(i.p.xyz);o.n=TransformObjectToWorldNormal(i.n);o.alpha=lerp(1,i.c.a,step(.5,_UseColor));return o;}
  half4 GroundNormalsFrag(NOut i):SV_Target {
   clip(_ZWrite-.5);clip(i.alpha-.98);
   float3 normalWS=normalize(i.n);
   #if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS=PackNormalOctQuadEncode(normalWS);
    return half4(PackFloat2To888(saturate(octNormalWS*.5+.5)),0);
   #else
    return half4(normalWS,0);
   #endif
  }
  ENDHLSL
 }

 }
}
