Shader "Hidden/IslandLife/QuestLiquidGlass"
{
    Properties { _MainTex("Mặt nạ",2D)="white"{} _SceneTex("Cảnh sau kính",2D)="black"{} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _SceneTex;
            float4 _Panel, _Size;
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Output Vert(Input input) { Output o; o.pos=UnityObjectToClipPos(input.vertex);o.uv=input.uv;return o; }
            float RoundDistance(float2 p,float2 halfSize,float radius)
            {
                float2 q=abs(p)-halfSize+radius;
                return length(max(q,0))+min(max(q.x,q.y),0)-radius;
            }
            half4 Frag(Output input):SV_Target
            {
                float2 uv=input.uv;
                float2 panelPoint=(uv-.5)*_Size.xy;
                float distance=RoundDistance(panelPoint,_Size.xy*.5,_Size.z);
                float mask=1-smoothstep(-.8,.6,distance);
                float edge=exp(-abs(distance+1.4)/max(1.0,1.6*_Size.w));
                float rim=exp(-abs(distance+4.0)/max(1.0,4.0*_Size.w));
                float2 direction=normalize(panelPoint/max(_Size.xy,.001)+.0001);
                // Khúc xạ nhẹ ở mép, không làm lệch hoặc làm mờ lớp chữ phía trên.
                float2 screenUV=_Panel.xy+float2(uv.x,1-uv.y)*_Panel.zw;
                screenUV+=direction*rim*float2(.0020,.0016);
                #if UNITY_UV_STARTS_AT_TOP
                    screenUV.y=1-screenUV.y;
                #endif
                half3 scene=tex2D(_SceneTex,saturate(screenUV)).rgb;
                half3 tint=half3(.052,.094,.125);
                half3 color=lerp(scene*half3(.38,.68,.90),tint,.76);
                float sheen=pow(saturate(uv.y*.7+(1-uv.x)*.3),4);
                color+=half3(.22,.33,.36)*sheen*.10;
                color+=half3(.57,.72,.75)*edge*(.18+.22*uv.y);
                color+=half3(.91,.66,.29)*rim*.017;
                return half4(color,mask*.97);
            }
            ENDHLSL
        }
    }
}
