Shader "IslandLife/Reference Ground PBR"
{
 Properties
 {
  _SoilTex("Đất albedo",2D)="white"{} _SoilNormal("Đất normal",2D)="bump"{}
  _RoughTex("Độ nhám",2D)="white"{} _AOTex("Khe tối",2D)="white"{}
  _GrassTex("Nền cỏ",2D)="white"{} _GrassNormal("Nền cỏ normal",2D)="bump"{}
  _SoilTint("Màu đất",Color)=(1,.90,.76,1) _GrassTint("Màu cỏ",Color)=(.65,.76,.44,1)
  _Tiling("Lặp theo mét",Float)=1.7 _BumpScale("Độ gồ nhỏ",Range(0,2))=.65
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5"}
  Pass
  {
   Name "Mặt đất có bóng" Tags {"LightMode"="UniversalForwardOnly"}
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
   TEXTURE2D(_SoilTex);SAMPLER(sampler_SoilTex);
   TEXTURE2D(_SoilNormal);SAMPLER(sampler_SoilNormal);
   TEXTURE2D(_RoughTex);SAMPLER(sampler_RoughTex);
   TEXTURE2D(_AOTex);SAMPLER(sampler_AOTex);
   TEXTURE2D(_GrassTex);SAMPLER(sampler_GrassTex);
   TEXTURE2D(_GrassNormal);SAMPLER(sampler_GrassNormal);
   CBUFFER_START(UnityPerMaterial)
    half4 _SoilTint,_GrassTint;float _Tiling,_BumpScale;
   CBUFFER_END
   struct Attributes{float4 p:POSITION;float3 n:NORMAL;float4 t:TANGENT;half4 color:COLOR;};
   struct Varyings{float4 p:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 t:TEXCOORD2;half4 color:COLOR;half fog:TEXCOORD3;};
   Varyings Vert(Attributes input){Varyings o;VertexPositionInputs p=GetVertexPositionInputs(input.p.xyz);VertexNormalInputs n=GetVertexNormalInputs(input.n,input.t);o.p=p.positionCS;o.world=p.positionWS;o.n=n.normalWS;o.t=half4(n.tangentWS,input.t.w*GetOddNegativeScale());o.color=input.color;o.fog=ComputeFogFactor(o.p.z);return o;}
   half4 Frag(Varyings input):SV_Target
   {
    float2 uv=input.world.xz*_Tiling;
    half dirt=saturate(input.color.r);
    half3 soil=SAMPLE_TEXTURE2D(_SoilTex,sampler_SoilTex,uv).rgb*_SoilTint.rgb;
    half3 grass=SAMPLE_TEXTURE2D(_GrassTex,sampler_GrassTex,uv*.6).rgb*_GrassTint.rgb;
    half3 soilN=UnpackNormalScale(SAMPLE_TEXTURE2D(_SoilNormal,sampler_SoilNormal,uv),_BumpScale);
    half3 grassN=UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal,sampler_GrassNormal,uv*.6),.6);
    half3 normalTS=normalize(lerp(grassN,soilN,dirt));
    half3 n=normalize(input.n),t=normalize(input.t.xyz),b=cross(n,t)*input.t.w;
    InputData data=(InputData)0;data.positionWS=input.world;data.positionCS=input.p;
    data.normalWS=NormalizeNormalPerPixel(mul(normalTS,half3x3(t,b,n)));
    data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.world);
    data.shadowCoord=TransformWorldToShadowCoord(input.world);data.bakedGI=SampleSH(data.normalWS);
    data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.p);data.shadowMask=half4(1,1,1,1);
    SurfaceData surface=(SurfaceData)0;surface.albedo=lerp(grass,soil,dirt);surface.alpha=1;
    surface.metallic=0;surface.smoothness=clamp(1-SAMPLE_TEXTURE2D(_RoughTex,sampler_RoughTex,uv).r,.02,.22);
    surface.occlusion=lerp(1,SAMPLE_TEXTURE2D(_AOTex,sampler_AOTex,uv).r,.8);surface.normalTS=normalTS;
    half4 color=UniversalFragmentPBR(data,surface);color.rgb=MixFog(color.rgb,input.fog);color.a=input.color.a;return color;
   }
   ENDHLSL
  }
 }
}
