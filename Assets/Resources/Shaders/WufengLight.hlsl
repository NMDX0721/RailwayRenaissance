// One sun for everything out of doors (ground, plants, buildings, rocks), after the reference paintings: warm cream where the
// sun falls, deep blue-violet where it does not, a clear step between them, and distance turning blue.
// All values are linear.
#ifndef WUFENG_LIGHT_INCLUDED
#define WUFENG_LIGHT_INCLUDED

// how much of the sun a surface takes: a soft painted terminator, cut by the cast shadow
float WufengLit(float facing, float shadow)
{
    return smoothstep(-0.08, 0.38, facing) * smoothstep(0.15, 0.85, shadow);
}

float _WufengEvening;        // 0 high sun .. 1 sunset
float4 _WufengAirColor;      // linear: the colour the sky lends to distance
float _WufengCloudShadow;    // how dark a passing cloud makes the ground
float _WufengCloudClock;
float4 _WufengDusk;          // rgb = colour the low sun's air lays over the land, a = how much (0 by day)
float _WufengSkyDay;         // 0 night .. 1 day, follows the sun's height without a step
float4 _WufengSunDir;        // toward the sun, also below the horizon

// day factor of the scenery: from the atmosphere controller where there is one, else the caller's own
float WufengDay(float fallback)
{
    // never fully to the unlit path: a third of the painted blue shade stays at night, so the ground can still be read
    return _WufengAirColor.a > 0.0 ? lerp(0.32, 1.0, _WufengSkyDay) : fallback;
}

float WufengHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float WufengNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(WufengHash(i), WufengHash(i + float2(1, 0)), f.x), lerp(WufengHash(i + float2(0, 1)), WufengHash(i + 1.0), f.x), f.y);
}

// 0 once the sun gives no light: without this a lit/shaded split lingers and then vanishes in one frame at dawn and dusk
float WufengSunOn(float3 sun)
{
    return saturate(max(max(sun.r, sun.g), sun.b) * 8.0);
}

// the share of sunlight left under the passing clouds: broad soft patches carried by the wind
float WufengCloudShade(float3 world)
{
    // the clouds stand some 900 m up, so their shadows lie away from the sun; they drift the way the southern sky drifts
    // and about as fast (_CloudSpeed 0.015 seen from about 6 km)
    float2 slant = _WufengSunDir.xz / max(_WufengSunDir.y, 0.2) * max(900.0 - world.y, 0.0);
    float2 p = (world.xz + slant - float2(5.4, 0.0) * (_Time.y + _WufengCloudClock)) / 260.0;
    float2 warp = float2(WufengNoise(p * 1.7 + 11.0), WufengNoise(p * 1.7 + 37.0)) - 0.5;
    float n = WufengNoise(p + warp * 0.9) * 0.70 + WufengNoise(p * 2.9 + 5.0) * 0.30;
    return 1.0 - _WufengCloudShadow * smoothstep(0.55, 0.73, n);
}

// the sunlight itself; leans with the colour and strength of the scene's sun, and turns clearly gold at evening
float3 WufengSunLight(float3 sun)
{
    float peak = max(max(sun.r, sun.g), max(sun.b, 0.001));
    return float3(1.18, 1.13, 0.98) * lerp(float3(1, 1, 1), sun / peak, lerp(0.35, 0.85, _WufengEvening))
           * clamp(peak, lerp(0.35, 0.68, _WufengEvening), 1.12) * smoothstep(0.001, 0.22, peak);   // no floor once the sun is gone
}

// day light on a surface: blue sky fills the shade from above, a little warmth comes up from the ground
float3 WufengDayLight(float lit, float3 N, float3 sun)
{
    float3 shade = lerp(float3(0.54, 0.48, 0.55), float3(0.41, 0.51, 0.78), saturate(N.y * 0.5 + 0.5));
    shade *= lerp(float3(1, 1, 1), float3(1.04, 0.86, 0.96), _WufengEvening);      // violet shade against the gold
    return lerp(shade, WufengSunLight(sun), lit);
}

// air: far land goes toward the colour of the sky, and the farthest land melts into the first range of hills
float3 WufengAir(float3 color, float dist, float3 fog, float day)
{
    float haze = pow(saturate((dist - 55.0) / 900.0), 0.9) * 0.52 + smoothstep(750.0, 2600.0, dist) * 0.30;
    // toward sunset the land loses its day greens and takes the colour of the sky's light, keeping its own light and dark
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    color = lerp(color, luma * _WufengDusk.rgb, _WufengDusk.a);
    // the air colour already follows the sun's height, so toward evening it must not give way to the bright fog colour
    bool sky = _WufengAirColor.a > 0.0;
    float3 air = sky ? _WufengAirColor.rgb * 0.88 * lerp(0.62, 1.0, _WufengSkyDay) : float3(0.27, 0.50, 0.77);
    return lerp(color, lerp(fog, air, (sky ? 1.0 : day) * 0.75), haze);
}

#endif
