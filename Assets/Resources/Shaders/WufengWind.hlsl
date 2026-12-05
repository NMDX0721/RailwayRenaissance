// One wind for everything that grows along the line, so grass and crowns lean into the same gusts.
#ifndef WUFENG_WIND_INCLUDED
#define WUFENG_WIND_INCLUDED

float _WufengWindShift;     // seconds added to the clock; review shots set it to show movement

static const float2 WufengWindDir = float2(0.80, 0.60);

float WufengWindTime() { return _Time.y + _WufengWindShift; }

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
    float broad = WufengWindNoise((xz - WufengWindDir * t * 5.0) * 0.09);
    float swell = sin(dot(xz, WufengWindDir) * 0.75 - t * 2.3 + WufengWindNoise(xz * 0.21) * 4.0) * 0.5 + 0.5;
    return saturate(broad * 0.75 + swell * 0.45 - 0.08);
}

#endif
