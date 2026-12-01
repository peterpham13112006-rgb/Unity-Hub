Shader "IslandSurvival/StylizedTropicalWater"
{
    Properties
    {
        [Header(Shallow and Deep Water)]
        _ShallowColor ("Shallow Color (Shore/Lagoon)", Color) = (0.48, 0.92, 0.86, 0.75)
        _DeepColor ("Deep Color (Ocean)", Color) = (0.05, 0.38, 0.48, 0.95)
        _DepthDistance ("Depth Fade Distance", Range(0.5, 30.0)) = 5.5

        [Header(Shoreline and Object Foam)]
        _FoamColor ("Foam Color", Color) = (0.98, 1.0, 1.0, 0.90)
        _BioluminescentFoamColor ("Night Bioluminescent Foam Color", Color) = (0.15, 0.95, 1.0, 1.0)
        _NightBioluminescence ("Night Bioluminescence Factor", Range(0.0, 1.0)) = 0.0
        _FoamDistance ("Foam Shore Distance", Range(0.05, 2.0)) = 0.22
        [HideInInspector] _FoamFeatherCap ("Foam Edge Feather Cap", Float) = 10000
        _FoamTex ("Cellular Foam Texture", 2D) = "white" {}
        _FoamTiling ("Foam Tiling", Float) = 18.0
        _FoamSpeed ("Foam Scroll Speed", Vector) = (0.04, 0.03, -0.03, 0.04)

        [HideInInspector] _TerrainHeightMap ("Seabed Height", 2D) = "black" {}
        [HideInInspector] _HasTerrainHeightMap ("Has Seabed Height", Float) = 0
        [HideInInspector] _TerrainOriginSize ("Terrain XZ Bounds", Vector) = (0,0,800,800)
        [HideInInspector] _TerrainHeightRange ("Terrain Height Range", Vector) = (0,120,0,0)

        [Header(Surface Waves)]
        _WaveNormalMap ("Wave Normal Map", 2D) = "bump" {}
        _WaveNormalScale ("Wave Normal Scale", Range(0.0, 1.5)) = 0.45
        _WaveTiling ("Wave Tiling", Float) = 14.0
        _WaveSpeed ("Wave Speed (XY, ZW)", Vector) = (0.05, 0.02, -0.03, 0.04)
        _WaveHeight ("Wave Vertex Height", Range(0.0, 0.8)) = 0.08
        _WaveFrequency ("Wave Frequency", Range(0.1, 3.0)) = 0.85

        [Header(Sun Specular and Smoothness)]
        _Smoothness ("Water Smoothness", Range(0.5, 1.0)) = 0.96
        _SpecularTint ("Specular Sun Tint", Color) = (1.0, 0.98, 0.92, 1.0)
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent-100" 
            "RenderPipeline" = "UniversalPipeline" 
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float4 screenPos    : TEXCOORD2;
                float2 uv           : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float _HasTerrainHeightMap;
                float4 _TerrainOriginSize;
                float4 _TerrainHeightRange;
                float _DepthDistance;

                float4 _FoamColor;
                float4 _BioluminescentFoamColor;
                float _NightBioluminescence;
                float _FoamDistance;
                float _FoamFeatherCap;
                float _FoamTiling;
                float4 _FoamSpeed;

                float _WaveNormalScale;
                float _WaveTiling;
                float4 _WaveSpeed;
                float _WaveHeight;
                float _WaveFrequency;

                float _Smoothness;
                float4 _SpecularTint;
            CBUFFER_END

            TEXTURE2D(_TerrainHeightMap);
            SAMPLER(sampler_TerrainHeightMap);
            TEXTURE2D(_FoamTex);
            SAMPLER(sampler_FoamTex);

            TEXTURE2D(_WaveNormalMap);
            SAMPLER(sampler_WaveNormalMap);

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Gentle tropical wave ripple displacement
                float time = _Time.y;
                float w1 = sin((posWS.x * _WaveFrequency + time * 1.5)) * cos((posWS.z * _WaveFrequency * 0.8 + time * 1.2));
                float w2 = sin((posWS.x * 0.5 - posWS.z * 0.7 + time * 0.9));
                posWS.y += (w1 * 0.65 + w2 * 0.35) * _WaveHeight;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.uv = input.uv;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.00001);

                // Sample Scene Depth for crystal clear shallow-water depth transition
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeDepth = -TransformWorldToView(input.positionWS).z;
                float contactDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);
                float2 bedUV = (input.positionWS.xz - _TerrainOriginSize.xy) / max(_TerrainOriginSize.zw, float2(1,1));
                float inside = step(0,bedUV.x) * step(0,bedUV.y) * step(bedUV.x,1) * step(bedUV.y,1) * _HasTerrainHeightMap;
                float bedHeight = _TerrainHeightRange.x + SAMPLE_TEXTURE2D(_TerrainHeightMap,sampler_TerrainHeightMap,saturate(bedUV)).r * _TerrainHeightRange.y;
                float bedDepth = input.positionWS.y - bedHeight;
                if (inside > .5) clip(bedDepth + .02);
                float waterDepth = lerp(contactDepth,max(0,bedDepth),inside);
                float depthFactor = saturate(waterDepth / max(.1,_DepthDistance));
                half4 curShallow = lerp(_ShallowColor,half4(.025,.18,.29,.30),_NightBioluminescence);
                half4 curDeep = lerp(_DeepColor,half4(.006,.035,.09,.82),_NightBioluminescence);
                half4 waterCol = lerp(curShallow,curDeep,depthFactor);
                float time = _Time.y;
                float2 foamUV1 = input.positionWS.xz * (_FoamTiling * .02) + _FoamSpeed.xy * time;
                float2 foamUV2 = input.positionWS.xz * (_FoamTiling * .03) + _FoamSpeed.zw * time;
                float foamNoise = (SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,foamUV1).r + SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,foamUV2).r) * .5;
                // Mép lưới đáy làm depth thay đổi đột ngột. Không để bước nhảy đó tạo bọt xa bờ.
                float edgeWidth = min(max(fwidth(waterDepth),.025),_FoamFeatherCap);
                float shore = 1 - smoothstep(0,max(_FoamDistance,edgeWidth),waterDepth);
                float contacts = 1 - smoothstep(0,max(_FoamDistance * .5,edgeWidth),contactDepth);
                float waveLace = .5 + .5 * sin(waterDepth * 14 - time * 1.7 + foamNoise * 4);
                float foamMask = saturate(max(shore,contacts) * (.35 + .65 * smoothstep(.3,.8,foamNoise + waveLace * .35)));
                half4 activeFoamColor = lerp(_FoamColor,_BioluminescentFoamColor,_NightBioluminescence);
                waterCol.rgb = lerp(waterCol.rgb,activeFoamColor.rgb,foamMask);
                waterCol.rgb += _BioluminescentFoamColor.rgb * foamMask * _NightBioluminescence * 2.4;
                waterCol.a = max(waterCol.a,foamMask * .9);

                // Moving caustic lines remain visible over the transparent shallows.
                float2 p = input.positionWS.xz;
                float caustic = pow(saturate(1 - abs(sin(p.x * 1.7 + sin(p.y * 1.3 + time * .35)) * .6 + sin(p.y * 2.1 - time * .45) * .4)),18);
                waterCol.rgb += half3(.45,.8,.68) * caustic * (1 - depthFactor) * (1 - _NightBioluminescence * .9) * .24;
                float2 cells = p * 2.5;
                float2 cellId = floor(cells);
                float hash = frac(sin(dot(cellId,float2(12.9898,78.233))) * 43758.5453);
                float pointGlow = (1 - smoothstep(.02,.10,length(frac(cells) - .5))) * step(.985,hash);
                pointGlow *= .35 + .65 * pow(.5 + .5 * sin(time * 1.8 + hash * 50),2);
                waterCol.rgb += half3(.08,.85,1) * pointGlow * _NightBioluminescence * (1 - depthFactor) * 2;

                // Sample animated wave normals
                float2 waveUV1 = input.positionWS.xz * (_WaveTiling * 0.015) + _WaveSpeed.xy * time;
                float2 waveUV2 = input.positionWS.xz * (_WaveTiling * 0.025) + _WaveSpeed.zw * time;
                half4 normSamp1 = SAMPLE_TEXTURE2D(_WaveNormalMap, sampler_WaveNormalMap, waveUV1);
                half4 normSamp2 = SAMPLE_TEXTURE2D(_WaveNormalMap, sampler_WaveNormalMap, waveUV2);
                half3 unpackedN1 = UnpackNormalScale(normSamp1, _WaveNormalScale);
                half3 unpackedN2 = UnpackNormalScale(normSamp2, _WaveNormalScale * 0.7);
                half3 blendedNormalTS = normalize(half3(unpackedN1.xy + unpackedN2.xy, unpackedN1.z));

                half3 N = normalize(input.normalWS + half3(blendedNormalTS.x, 0.0, blendedNormalTS.y));
                half3 V = normalize(GetCameraPositionWS() - input.positionWS);

                // Main directional sunlight lighting & sparkling specular glint
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 L = normalize(mainLight.direction);
                half3 H = normalize(L + V);

                // Blinn-phong sun sparkle
                float NdotH = saturate(dot(N, H));
                float spec = pow(NdotH, 128.0) * _Smoothness;
                half3 specularGlint = mainLight.color * _SpecularTint.rgb * spec * mainLight.shadowAttenuation * 1.8;

                // Subtle Fresnel rim
                float NdotV = saturate(dot(N, V));
                float fresnel = pow(1.0 - NdotV, 3.5) * 0.35;

                waterCol.rgb += specularGlint + fresnel * half3(0.7, 0.9, 1.0);

                return waterCol;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
