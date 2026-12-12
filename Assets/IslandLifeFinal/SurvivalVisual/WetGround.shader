Shader "IslandLife/Survival Wet Ground"
{
 Properties {
 _BaseMap("Đất albedo",2D)="white"{} _BumpMap("Normal",2D)="bump"{} _RoughMap("Nhám",2D)="white"{} _AOMap("AO",2D)="white"{}
 _BaseColor("Màu đất",Color)=(.8,.76,.65,1) _GrassColor("Nền cỏ",Color)=(.32,.39,.18,1)
 _Tiling("Lặp / mét",Float)=1.8 _BumpScale("Gồ",Float)=.7 _UseColor("Dùng màu đỉnh",Float)=0 _ZWrite("Ghi depth",Float)=1
 }
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15"}
 Pass {Name "Đất ẩm" Tags{"LightMode"="UniversalForwardOnly"} Blend SrcAlpha OneMinusSrcAlpha ZWrite [_ZWrite] Cull Off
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
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);TEXTURE2D(_RoughMap);SAMPLER(sampler_RoughMap);TEXTURE2D(_AOMap);SAMPLER(sampler_AOMap);
 CBUFFER_START(UnityPerMaterial)
 half4 _BaseColor,_GrassColor;float _Tiling,_BumpScale,_UseColor,_ZWrite;
 CBUFFER_END
 float _IslandRainWet;
 struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;half fog:TEXCOORD2;};
 V Vert(A i){V o;VertexPositionInputs v=GetVertexPositionInputs(i.p.xyz);o.p=v.positionCS;o.w=v.positionWS;o.n=TransformObjectToWorldNormal(i.n);o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float Noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(Hash(a),Hash(a+float2(1,0)),b.x),lerp(Hash(a+float2(0,1)),Hash(a+1),b.x),b.y);}
 half4 Frag(V i):SV_Target{
 clip(lerp(1,i.c.a,step(.5,_UseColor))-.001f);
 float2 uv=i.w.xz*_Tiling;half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
 half dirt=lerp(1,saturate(i.c.r),_UseColor);half wet=smoothstep(.30,.72,Noise(i.w.xz*.83)+Noise(i.w.xz*2.1)*.18)*saturate(_IslandRainWet);wet*=(_BaseColor.g>_BaseColor.r?.14:lerp(.18,1,dirt));
 half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),_BumpScale*(1-wet*.45));half3 n=normalize(i.n);half3 axis=abs(n.x)>.9?half3(0,0,1):half3(1,0,0);half3 t=normalize(axis-n*dot(axis,n)),b=cross(t,n);
 InputData d=(InputData)0;d.positionWS=i.w;d.positionCS=i.p;d.normalWS=NormalizeNormalPerPixel(mul(normalTS,half3x3(t,b,n)));d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);d.shadowCoord=TransformWorldToShadowCoord(i.w);d.bakedGI=SampleSH(d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=1;
 SurfaceData s=(SurfaceData)0;s.albedo=base*lerp(_GrassColor.rgb,_BaseColor.rgb,dirt)*lerp(1,.64,wet)*lerp(.85,1.08,Noise(i.w.xz*.24));s.alpha=1;s.normalTS=normalTS;s.metallic=0;s.smoothness=lerp(clamp(1-SAMPLE_TEXTURE2D(_RoughMap,sampler_RoughMap,uv).r,.03,.18),.46,wet);s.occlusion=lerp(1,SAMPLE_TEXTURE2D(_AOMap,sampler_AOMap,uv).r,.65);
 half4 c=UniversalFragmentPBR(d,s);c.rgb=MixFog(c.rgb,i.fog);c.a=_UseColor>.5?i.c.a:1;return c;}
 ENDHLSL }
 Pass {
  Name "GroundDepth" Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R Cull Off
  HLSLPROGRAM
  #pragma vertex DepthVert
  #pragma fragment DepthFrag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor,_GrassColor;float _Tiling,_BumpScale,_UseColor,_ZWrite;
  CBUFFER_END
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
  CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor,_GrassColor;float _Tiling,_BumpScale,_UseColor,_ZWrite;
  CBUFFER_END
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
