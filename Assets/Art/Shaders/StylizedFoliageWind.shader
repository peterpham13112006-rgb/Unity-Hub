Shader "IslandSurvival/StylizedFoliageWind"
{
    Properties
    {
        _BaseMap ("Base Texture (Albedo)", 2D) = "white" {}
        _BaseColor ("Base Color Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.35

        [Header(Wind Animation)]
        _WindStrength ("Wind Strength", Range(0.0, 1.5)) = 0.25
        _WindSpeed ("Wind Speed", Range(0.1, 5.0)) = 1.4
        _WindFrequency ("Wind Frequency", Range(0.1, 3.0)) = 0.8
        _BranchSway ("Branch Flutter", Range(0.0, 1.0)) = 0.35

        [Header(Lighting and Translucency)]
        _Transmission ("Foliage Backlight Translucency", Range(0.0, 1.0)) = 0.35
        _TranslucencyColor ("Translucency Color", Color) = (0.75, 0.95, 0.45, 1.0)
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.15
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "TransparentCutout" 
            "Queue" = "AlphaTest" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float2 uv           : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Cutoff;
                float _WindStrength;
                float _WindSpeed;
                float _WindFrequency;
                float _BranchSway;
                float _Transmission;
                float4 _TranslucencyColor;
                float _Smoothness;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Wind sway increases with local height (Y above pivot)
                float heightFactor = saturate(input.positionOS.y * 0.25);
                float time = _Time.y * _WindSpeed;

                // Main directional tropical gust
                float gust = sin(posWS.x * _WindFrequency + time) * cos(posWS.z * _WindFrequency * 0.8 + time * 0.7);
                float3 windDir = normalize(float3(1.0, 0.05, 0.5));
                posWS += windDir * (gust * _WindStrength * heightFactor);

                // High-frequency leaf/branch flutter
                float flutter = sin((posWS.x + posWS.y + posWS.z) * 4.0 + time * 3.0) * _BranchSway * 0.06 * heightFactor;
                posWS += float3(flutter, flutter * 0.5, flutter);

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(texCol.a - _Cutoff);

                half3 N = normalize(input.normalWS);
                half3 V = normalize(GetCameraPositionWS() - input.positionWS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 L = normalize(mainLight.direction);

                // Stylized Two-Tone Diffuse Lighting (warm sun lit vs pastel ambient shadow)
                float NdotL = dot(N, L);
                float halfLambert = NdotL * 0.5 + 0.5;
                float stylizedDiffuse = smoothstep(0.35, 0.65, halfLambert);

                // Sun transmission (glowing leaves when backlit)
                float backLight = saturate(dot(-V, L)) * _Transmission;
                half3 subsurface = mainLight.color * _TranslucencyColor.rgb * backLight;

                half3 ambient = half3(0.42, 0.54, 0.62) * 0.65; // Tropical sky-blue ambient shadow
                half3 direct = mainLight.color * (stylizedDiffuse * mainLight.shadowAttenuation);

                half3 finalColor = texCol.rgb * (ambient + direct) + subsurface * texCol.rgb;

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // Shadow Caster Pass
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct AttributesShadow
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsShadow
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Cutoff;
                float _WindStrength;
                float _WindSpeed;
                float _WindFrequency;
                float _BranchSway;
                float _Transmission;
                float4 _TranslucencyColor;
                float _Smoothness;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            VaryingsShadow vertShadow(AttributesShadow input)
            {
                VaryingsShadow output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _MainLightPosition.xyz));
                output.uv = input.uv;

                return output;
            }

            half4 fragShadow(VaryingsShadow input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(col.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
