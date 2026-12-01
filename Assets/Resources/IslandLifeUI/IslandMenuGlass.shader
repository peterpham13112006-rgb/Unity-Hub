Shader "Hidden/IslandLife/IslandMenuGlass"
{
 Properties{_MainTex("Mặt nạ",2D)="white"{} _SceneTex("Cảnh mờ",2D)="black"{}}
 SubShader
 {
  Tags{"Queue"="Overlay" "RenderType"="Transparent"}
  Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "UnityCG.cginc"
   sampler2D _SceneTex;float4 _Panel,_Size,_Tint;float _Lift;
   struct Input{float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct Output{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   Output Vert(Input v){Output o;o.p=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   half4 Frag(Output input):SV_Target
   {
    float2 uv=input.uv,p=(uv-.5)*_Size.xy;
    float2 q=abs(p)-_Size.xy*.5+_Size.z;
    float d=length(max(q,0))+min(max(q.x,q.y),0)-_Size.z;
    float mask=1-smoothstep(-.8,.7,d);
    float rim=exp(-abs(d+1.4)/max(1.1,1.4*_Size.w));
    float inner=exp(-abs(d+4)/max(1.7,3*_Size.w));
    float2 sampleUV=_Panel.xy+float2(uv.x,1-uv.y)*_Panel.zw;
    sampleUV+=normalize(p/_Size.xy+.0001)*inner*.0025;
    #if UNITY_UV_STARTS_AT_TOP
      sampleUV.y=1-sampleUV.y;
    #endif
    half3 scene=tex2D(_SceneTex,saturate(sampleUV)).rgb;
    half3 color=lerp(scene*.78,_Tint.rgb,_Tint.a);
    color+=pow(saturate(uv.y*.65+(1-uv.x)*.35),6)*.10;
    color+=rim*half3(.72,.84,.90)*(.34+.28*uv.y);
    color+=inner*.045+_Lift;
    return half4(color,mask*.94);
   }
   ENDHLSL
  }
 }
}
