Shader "Hidden/IslandLife/Minimap"
{
 Properties { _MainTex("Map",2D)="white"{} }
 SubShader {
  Tags {"Queue"="Overlay" "RenderType"="Transparent"}
  Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   HLSLPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex; float4 _View;
   fixed4 frag(v2f_img i):SV_Target {
    float2 p=(i.uv-.5)*2; float r=length(p);
    float2 uv=_View.xy+(i.uv-.5)*_View.z;
    fixed3 c=tex2D(_MainTex,saturate(uv)).rgb;
    float valid=step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1);
    c=lerp(float3(.055,.18,.23),c,valid);
    c*=1-.20*smoothstep(.64,1,r);
    return fixed4(c,1-smoothstep(.985,1,r));
   }
   ENDHLSL
  }
 }
}
