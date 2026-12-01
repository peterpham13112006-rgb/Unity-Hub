Shader "IslandLife/Coastal Living Sky"
{
 Properties
 {
  _Zenith("Trời cao",Color)=(.09,.34,.69,1)
  _Horizon("Chân trời",Color)=(.57,.78,.94,1)
  _Ground("Sương phía dưới",Color)=(.48,.57,.60,1)
  _CloudColor("Mây",Color)=(1,1,1,1)
  _CloudCover("Độ phủ mây",Range(0,1))=0
  _Exposure("Độ sáng",Float)=1
  _SkyTint("Tương thích thời tiết cũ",Color)=(.5,.5,.5,1)
  _SunColor("Ánh mặt trời",Color)=(1,.96,.85,1)
  _SunDirection("Hướng mặt trời",Vector)=(0,.8,0,0)
  _SunStrength("Sức sáng mặt trời",Float)=1
  _Stars("Sao đêm",Range(0,1))=0
 }
 SubShader
 {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "UnityCG.cginc"
   struct App {float4 vertex:POSITION;};
   struct Varying {float4 position:SV_POSITION;float3 direction:TEXCOORD0;};
   float4 _Zenith,_Horizon,_Ground,_CloudColor,_SunColor,_SunDirection;
   float _CloudCover,_Exposure,_SunStrength,_Stars;
   Varying Vert(App input){Varying o;o.position=UnityObjectToClipPos(input.vertex);o.direction=input.vertex.xyz;return o;}
   float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float Noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);}
   half4 Frag(Varying input):SV_Target
   {
    float3 d=normalize(input.direction);
    float height=saturate(d.y);
    float3 color=lerp(_Horizon.rgb,_Zenith.rgb,pow(height,.45));
    color=lerp(color,_Ground.rgb,smoothstep(0,.28,-d.y));
    float2 uv=d.xz/(height+.23)*1.15+float2(_Time.y*.0035,_Time.y*.0018);
    float n=Noise(uv*2.2)*.58+Noise(uv*4.5)*.28+Noise(uv*9.2)*.14;
    float clouds=smoothstep(.66-_CloudCover*.24,.84-_CloudCover*.22,n)*smoothstep(.015,.22,d.y);
    color=lerp(color,_CloudColor.rgb,clouds*lerp(.55,.94,_CloudCover));
    float sun=saturate(dot(d,normalize(_SunDirection.xyz+float3(0,.00001,0))));
    color+=_SunColor.rgb*(smoothstep(.99965,.99994,sun)*2+pow(sun,120)*.14)*_SunStrength*(1-clouds*.9);
    float2 starUV=float2(atan2(d.z,d.x)*.159155,asin(clamp(d.y,-1,1))*.31831)*900;
    float spark=step(.998,Hash(floor(starUV)))*pow(saturate(1-length(frac(starUV)-.5)*1.6),4);
    color+=spark*_Stars*smoothstep(.05,.35,d.y)*(1-clouds)*.48;
    return half4(color*_Exposure,1);
   }
   ENDHLSL
  }
 }
 Fallback Off
}
