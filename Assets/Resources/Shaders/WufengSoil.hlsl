// The colour and unevenness of the bare earth, shared by the terrain (AnimeTerrain) and the modelled clods
// (AnimeGrass). Painted like a background plate: a few flat tones with clean edges, no grain; the detail on the ground
// is modelled (pebbles, clods, straw), not drawn.
#ifndef WUFENG_SOIL_INCLUDED
#define WUFENG_SOIL_INCLUDED
#include "WufengWind.hlsl"
#include "WufengLight.hlsl"

static const float3 WufengEarth = float3(0.45, 0.33, 0.24);
static const float3 WufengEarthDry = float3(0.60, 0.47, 0.335);
static const float3 WufengEarthDamp = float3(0.315, 0.238, 0.18);
// final colour correction toward a greyer, lighter brown on screen (the grade lifts blue most: after tone mapping the
// warm sun left the soil yellow). Applied to the finished soil colour so terrain and modelled clods stay alike.
static const float3 WufengSoilGrade = float3(1.05, 1.09, 1.24);

// a brushed patch: noise bent by noise so its edge wanders, flat inside, with a short soft border
float WufengBrush(float2 p, float level)
{
    p += (float2(WufengWindNoise(p * 1.9 + 3.1), WufengWindNoise(p * 1.9 + 47.3)) - 0.5) * 0.9;
    return smoothstep(level - 0.05, level + 0.05, WufengWindNoise(p) * 0.72 + WufengWindNoise(p * 2.3 + 9.1) * 0.28);
}

// like WufengBrush, but one tone runs into the next over a broad border
float WufengSoft(float2 p, float level, float width)
{
    p += (float2(WufengWindNoise(p * 1.9 + 3.1), WufengWindNoise(p * 1.9 + 47.3)) - 0.5) * 0.9;
    return smoothstep(level - width, level + width, WufengWindNoise(p) * 0.64 + WufengWindNoise(p * 2.3 + 9.1) * 0.24 + WufengWindNoise(p * 5.9 + 21.0) * 0.12);
}

// dry and damp ground in broad shapes that run into one another, with a drift of cooler and warmer earth over them
// fine: 1 near the eye, 0 where the smallest patches are under a pixel and are not worth computing
float3 WufengSoil(float2 xz, float fine)
{
    float3 soil = lerp(WufengEarth, WufengEarthDry, WufengSoft(xz / 9.0, 0.55, 0.17) * 0.75);
    soil = lerp(soil, WufengEarthDry * 1.06, WufengSoft(xz / 2.3 + 5.1, 0.66, 0.12) * 0.40);
    soil = lerp(soil, WufengEarthDamp, WufengSoft(xz / 5.5 + 31.0, 0.58, 0.14) * 0.72);
    soil = lerp(soil, soil * float3(0.84, 0.90, 0.96), WufengSoft(xz / 17.0 + 63.0, 0.52, 0.18));       // greyer, leached ground
    soil = lerp(soil, soil * float3(1.10, 0.96, 0.86), WufengSoft(xz / 12.0 + 87.0, 0.58, 0.14) * 0.8); // ruddier ground
    float grain = 1.0;
    if (fine > 0.001) grain = lerp(1.0, 0.93 + 0.14 * WufengSoft(xz / 0.55 + 77.0, 0.52, 0.16), fine);
    return soil * grain * WufengSoilGrade;
}

float3 WufengSoil(float2 xz) { return WufengSoil(xz, 1.0); }

// distance to the border between two dried-mud plates
float WufengCrack(float2 p)
{
    p += (float2(WufengWindNoise(p * 1.7), WufengWindNoise(p * 1.7 + 19.7)) - 0.5) * 0.55;
    float2 cell = floor(p), f = p - cell;
    float first = 8.0, second = 8.0;
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float2 n = float2(x, y);
        float2 o = n + float2(WufengWindHash(cell + n), WufengWindHash(cell + n + 37.2)) - f;
        float d = dot(o, o);
        if (d < first) { second = first; first = d; }
        else second = min(second, d);
    }
    return sqrt(second) - sqrt(first);
}

float WufengLie(float2 xz)
{
    return WufengWindNoise(xz / 3.4) * 0.42 + WufengWindNoise(xz / 1.4 + 13.7) * 0.07;
}

// broad hollows and humps the height map is too coarse to hold, as a bend of the normal
float3 WufengUneven(float3 N, float2 xz, float strength)
{
    float e = 0.25;
    float h = WufengLie(xz);
    float2 slope = float2(WufengLie(xz + float2(e, 0)) - h, WufengLie(xz + float2(0, e)) - h) / e;
    return normalize(N - float3(slope.x, 0, slope.y) * strength);
}

#endif
