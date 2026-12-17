// One wind for everything that grows along the line, so grass and crowns lean into the same gusts.
#ifndef WUFENG_WIND_INCLUDED
#define WUFENG_WIND_INCLUDED

float _WufengWindShift;     // seconds added to the clock; review shots set it to show movement
float4 _WufengWindVec;      // xy = normalized wind dir, z = wind strength (0..1), w = 1 when driven

static const float2 WufengWindDir = float2(0.80, 0.60);

float WufengWindTime() { return _Time.y + _WufengWindShift; }
float2 WufengWindDirNow() { return _WufengWindVec.w > 0.5 ? _WufengWindVec.xy : WufengWindDir; }
float WufengWindScale() { return _WufengWindVec.w > 0.5 ? (0.45 + 1.55 * _WufengWindVec.z) : 1.0; }

float WufengWindHash(float2 p) { p = frac(p * float2(0.3183099, 0.3678794) + 0.1); p *= 17.0; return frac(p.x * p.y * (p.x + p.y)); }
float WufengWindNoise(float2 x)
{
    float2 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(WufengWindHash(i), WufengWindHash(i + float2(1, 0)), f.x),
                lerp(WufengWindHash(i + float2(0, 1)), WufengWindHash(i + float2(1, 1)), f.x), f.y);
}

// 0..1: slow broad gusts travelling downwind, with a shorter swell riding on them
float WufengGust(float2 xz)
{
    float t = WufengWindTime();
    float2 dir = WufengWindDirNow();
    float scale = WufengWindScale();
    float broad = WufengWindNoise((xz - dir * t * (4.2 + 2.6 * scale)) * 0.09);
    float swell = sin(dot(xz, dir) * 0.75 - t * (2.0 + 1.2 * scale) + WufengWindNoise(xz * 0.21) * 4.0) * 0.5 + 0.5;
    return saturate((broad * 0.75 + swell * 0.45 - 0.08) * lerp(0.85, 1.35, saturate(scale * 0.5)));
}

#endif
