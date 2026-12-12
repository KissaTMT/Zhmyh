#ifndef ART_MESH_MOONLIGHT_INCLUDED
#define ART_MESH_MOONLIGHT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

static const float3 ArtMeshLumaWeight = float3(0.2126, 0.7152, 0.0722);
static const float ArtMeshMoonDesaturate = 0.35;
static const float ArtMeshMoonMix = 0.5;
static const float ArtMeshLumaEpsilon = 0.001;

float ArtMeshLuma(float3 color)
{
    return dot(color, ArtMeshLumaWeight);
}

float ArtMeshIntensity(float3 lamp)
{
    return max(lamp.r, max(lamp.g, lamp.b));
}

float3 ArtMeshMoonlight(float3 fill)
{
    float3 lamp = _MainLightColor.rgb;
    float intensity = ArtMeshIntensity(lamp);

    if (intensity <= ArtMeshLumaEpsilon)
        return 0;

    float3 hue = lamp / intensity;
    float fillLuma = ArtMeshLuma(fill);
    float3 gray = fillLuma.xxx;
    float3 cooled = lerp(fill, gray, ArtMeshMoonDesaturate) * hue;
    float cooledLuma = max(ArtMeshLuma(cooled), ArtMeshLumaEpsilon);
    cooled *= fillLuma / cooledLuma;
    return lerp(fill, cooled, ArtMeshMoonMix) * intensity;
}

#endif
