Shader "IslandLife/Pine Vertex PBR"
{
 Properties
 {
  _BaseColor("Màu tổng",Color)=(1,1,1,1)
  _BaseMap("Mặt đặc",2D)="white"{}
  _Smoothness("Độ bóng thấp",Range(0,1))=.1
  _WindStrength("Gió nhẹ ở ngọn",Range(0,.08))=.018
  _Cutoff("Ngưỡng",Range(0,1))=.5
  _Cull("Mặt sau",Float)=2
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Name "Thông màu đỉnh có bóng"
   Tags {"LightMode"="UniversalForwardOnly"}
   ZWrite On Cull Back
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;float _Smoothness,_WindStrength;
   CBUFFER_END
   struct Attributes{float4 p:POSITION;float3 n:NORMAL;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings{float4 p:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
   Varyings Vert(Attributes input)
   {
    UNITY_SETUP_INSTANCE_ID(input);
    Varyings o;VertexPositionInputs position=GetVertexPositionInputs(input.p.xyz);
    float weight=saturate(input.p.y);weight*=weight;
    // Chỉ lay ngọn vài centimet; chân cây ở y=0 luôn đứng yên.
    position.positionWS.x+=sin(_Time.y*.9+position.positionWS.x*.7+position.positionWS.z*.35)*_WindStrength*weight;
    o.p=TransformWorldToHClip(position.positionWS);o.world=position.positionWS;
    o.n=TransformObjectToWorldNormal(input.n);o.color=input.color*_BaseColor;o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 Frag(Varyings input):SV_Target
   {
    InputData data=(InputData)0;data.positionWS=input.world;data.positionCS=input.p;
    data.normalWS=NormalizeNormalPerPixel(input.n);data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.world);
    data.shadowCoord=TransformWorldToShadowCoord(input.world);data.bakedGI=SampleSH(data.normalWS);
    data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.p);data.shadowMask=half4(1,1,1,1);
    SurfaceData surface=(SurfaceData)0;surface.albedo=input.color.rgb;surface.alpha=1;
    surface.metallic=0;surface.smoothness=_Smoothness;surface.occlusion=1;surface.normalTS=half3(0,0,1);
    half4 color=UniversalFragmentPBR(data,surface);color.rgb=MixFog(color.rgb,input.fog);return color;
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
