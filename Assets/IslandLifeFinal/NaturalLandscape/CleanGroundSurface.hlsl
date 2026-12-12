#ifndef ISLAND_CLEAN_GROUND_SURFACE_INCLUDED
#define ISLAND_CLEAN_GROUND_SURFACE_INCLUDED

// Keep this layout identical in the forward, depth and depth-normal passes.
CBUFFER_START(UnityPerMaterial)
half4 _BaseColor, _GrassColor;
float _Tiling, _BumpScale, _UseColor, _ZWrite, _GroundMode;
float _UseZones, _ShoreBand, _CliffBand;
float4 _ZoneWorld;
CBUFFER_END

#if defined(ISLAND_GROUND_FORWARD)
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_RoughMap); SAMPLER(sampler_RoughMap);
TEXTURE2D(_AOMap); SAMPLER(sampler_AOMap);
TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
TEXTURE2D(_GrassNormal); SAMPLER(sampler_GrassNormal);
TEXTURE2D(_ZoneTex); SAMPLER(sampler_ZoneTex);
TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
TEXTURE2D(_SandNormal); SAMPLER(sampler_SandNormal);
TEXTURE2D(_CliffMap); SAMPLER(sampler_CliffMap);
TEXTURE2D(_CliffNormal); SAMPLER(sampler_CliffNormal);
float _IslandRainWet;

struct IslandGroundSurface
{
    half3 albedo;
    half3 normalTS;
    half smoothness;
    half occlusion;
};

float IslandGroundHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float IslandGroundNoise(float2 p)
{
    float2 a = floor(p), b = frac(p);
    b = b * b * (3 - 2 * b);
    return lerp(lerp(IslandGroundHash(a), IslandGroundHash(a + float2(1, 0)), b.x),
                lerp(IslandGroundHash(a + float2(0, 1)), IslandGroundHash(a + 1), b.x), b.y);
}

IslandGroundSurface IslandEvaluateGround(float3 world, half3 geometryNormal,
                                        half4 vertexColor, bool projectRock)
{
    IslandGroundSurface result;
    bool clean = _UseZones > .5;
    float3 an = abs(normalize(geometryNormal));
    float2 projected = an.y > .65 ? world.xz : (an.x > an.z ? world.zy : world.xy);
    float2 uv = (projectRock && _GroundMode > 2.5 ? projected : world.xz) * _Tiling;
    half3 soil = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
    half3 grassSample = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, world.xz * .78).rgb;
    float dirt = _GroundMode < .5 ? 1 : 0;
    float meadow;

    if (clean)
    {
        // Vertex masks remain the fallback; only the authored zone atlas creates new zones.
        if (_UseColor > .5)
            dirt = smoothstep(.32, .68, saturate(vertexColor.r));
        if (_GroundMode < 1.5 && all(_ZoneWorld.zw > 0))
        {
            float2 zoneUV = (world.xz - _ZoneWorld.xy) * _ZoneWorld.zw;
            if (all(zoneUV >= 0) && all(zoneUV <= 1))
                dirt = saturate(SAMPLE_TEXTURE2D(_ZoneTex, sampler_ZoneTex, zoneUV).r);
        }
        meadow = _GroundMode < 1.5 ? 1 - dirt : 0;

        // Retain the real grass detail while keeping leaf litter from painting brown patches.
        half luminance = dot(grassSample, half3(.2126, .7152, .0722));
        half detail = clamp(sqrt(max(luminance, 0)) * .90 + .55, .78, 1.12);
        result.albedo = lerp(soil * _BaseColor.rgb, _GrassColor.rgb * detail, meadow);
    }
    else
    {
        // Existing materials keep their original appearance until copies opt into the new pass.
        float blend = smoothstep(.25, .75, IslandGroundNoise(world.xz * .73));
        float2 rotated = float2(-uv.y, uv.x) * .63 + float2(3.1, 7.4);
        soil = lerp(soil, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, rotated).rgb, blend * .4);
        half3 grass = lerp(soil * half3(.59, .69, .40), grassSample * .53, .35);
        if (_UseColor > .5)
            dirt = saturate(vertexColor.r);
        meadow = _GroundMode > .5 && _GroundMode < 1.5 ? 1 - dirt : (_UseColor > .5 ? 1 - dirt : 0);
        result.albedo = lerp(soil * _BaseColor.rgb, grass * _GrassColor.rgb, meadow)
                      * lerp(.82, 1.12, IslandGroundNoise(world.xz * .39));
    }

    half3 soilNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
    half3 grassNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal, sampler_GrassNormal, world.xz * .78), .6);
    result.normalTS = normalize(lerp(soilNormal, grassNormal, meadow));
    half soilSmoothness = clamp(1 - SAMPLE_TEXTURE2D(_RoughMap, sampler_RoughMap, uv).r, .025, .16);
    half soilOcclusion = lerp(1, SAMPLE_TEXTURE2D(_AOMap, sampler_AOMap, uv).r, .6);
    float rain = saturate(_IslandRainWet);
    if (clean)
    {
        // Rain alters material response uniformly; puddle meshes provide localized standing water.
        float wet = rain * lerp(1, .30, meadow);
        result.albedo *= lerp(1, .94, wet);
        result.normalTS.xy *= 1 - wet * .10;
        half drySmoothness = lerp(soilSmoothness, .10, meadow);
        result.smoothness = lerp(drySmoothness, lerp(.24, .16, meadow), wet);
        result.occlusion = lerp(soilOcclusion, 1, meadow);
    }
    else
    {
        float wet = smoothstep(.37, .72, IslandGroundNoise(world.xz * .92)
                    + IslandGroundNoise(world.xz * 2.2) * .16) * rain * lerp(1, .24, meadow);
        result.albedo *= lerp(1, .67, wet);
        result.normalTS.xy *= 1 - wet * .35;
        result.smoothness = lerp(soilSmoothness, .52, wet);
        result.occlusion = soilOcclusion;
    }
    if (clean && _ShoreBand > .5)
    {
        // A coast material can also contain an inland trail: only its low shore is sand.
        half shore = 1 - smoothstep(5.5, 5.8, world.y);
        half3 sand = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, world.xz * _Tiling).rgb
                   * half3(.8, .76, .62);
        half3 sandNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal,
                                            world.xz * _Tiling), _BumpScale);
        result.albedo = lerp(result.albedo, sand, shore);
        result.normalTS = normalize(lerp(result.normalTS, sandNormal, shore));
        result.smoothness = lerp(result.smoothness, .06, shore);
        result.occlusion = lerp(result.occlusion, 1, shore);
    }
    if (clean && _CliffBand > .5)
    {
        // Cliff submeshes also contain flatter ground; keep that ground in the shared atlas.
        half cliff = 1 - smoothstep(.65, .85, saturate(normalize(geometryNormal).y));
        half3 rock = SAMPLE_TEXTURE2D(_CliffMap, sampler_CliffMap, projected * _Tiling).rgb
                   * half3(.75, .78, .71);
        half3 rockNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormal, sampler_CliffNormal,
                                            projected * _Tiling), _BumpScale);
        result.albedo = lerp(result.albedo, rock, cliff);
        result.normalTS = normalize(lerp(result.normalTS, rockNormal, cliff));
        result.smoothness = lerp(result.smoothness, .08, cliff);
        result.occlusion = lerp(result.occlusion, 1, cliff);
    }
    return result;
}
#endif

#endif
