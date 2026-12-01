Shader "IslandSurvival/WaterfallCascade"
{
    Properties
    {
        _WaterColor ("Water Tint", Color) = (0.35, 0.88, 0.92, 0.85)
        _FoamColor ("Foam Tint", Color) = (0.95, 1.0, 1.0, 1.0)
        _FoamTex ("Foam Texture", 2D) = "white" {}
        _ScrollSpeed ("Scroll Speed Y", Float) = 2.4
        _TilingY ("Tiling Y", Float) = 3.0
        _Emission ("Glow Emission", Range(0.0, 1.5)) = 0.35
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float2 uv           : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor;
                float4 _FoamColor;
                float _ScrollSpeed;
                float _TilingY;
                float _Emission;
            CBUFFER_END

            TEXTURE2D(_FoamTex);
            SAMPLER(sampler_FoamTex);

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float2 uv1 = float2(input.uv.x * 2.0, input.uv.y * _TilingY - time * _ScrollSpeed);
                float2 uv2 = float2(input.uv.x * 3.5, input.uv.y * _TilingY * 1.5 - time * _ScrollSpeed * 1.35);

                half foam1 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uv1).r;
                half foam2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uv2).r;
                half foam = (foam1 + foam2) * 0.5;

                half4 col = lerp(_WaterColor, _FoamColor, smoothstep(0.3, 0.7, foam));
                col.rgb += _FoamColor.rgb * (_Emission * foam);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
