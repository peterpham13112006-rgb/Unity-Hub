Shader "IslandSurvival/WildlifeFishSwim"
{
    Properties
    {
        _BaseMap ("Original Fish Texture",2D)="white" {}
        _BaseColor ("Original Fish Color",Color)=(.2,.7,.8,1)
        _FishBounds ("Tail Min Z, Length, Phase",Vector)=(-.5,1,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _FishBounds;
            CBUFFER_END
            struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;};
            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                float3 p=input.positionOS.xyz;
                float tail=1-saturate((p.z-_FishBounds.x)/max(.01,_FishBounds.y)*1.8);
                float phase=_Time.y*9+_FishBounds.z-p.z*8;
                p.x+=sin(phase)*tail*tail*_FishBounds.y*.12;
                o.positionWS=TransformObjectToWorld(p);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(input.normalOS);
                o.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return o;
            }
            half4 frag(Varyings input):SV_Target
            {
                half3 n=normalize(input.normalWS);
                Light light=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lighting=SampleSH(n)+light.color*(saturate(dot(n,light.direction))*.7+.15)*light.shadowAttenuation;
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;
                return half4(albedo*max(lighting,half3(.12,.16,.18)),1);
            }
            ENDHLSL
        }
    }
}
