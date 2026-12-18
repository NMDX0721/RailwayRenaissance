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
float _WufengWetness;        // 0..1 outdoor surface wetness
float _WufengSnowAmount;     // 0..1 outdoor snow accumulation
float _WufengRainIntensity;  // 0..1 current rain rate
float _WufengSnowIntensity;  // 0..1 current snow rate
float _WufengLightning;      // 0..1 lightning flash
float _WufengStormCloud;     // 0..1 heavy storm cloud presence
float _WufengSunBreak;       // 0..1 sun breaking through cloud gaps
float _WufengCloudThickness; // 0..1 volumetric stratus/nimbus deck thickness
float _WufengCloudAbsorption;// 0..1 cloud belly light absorption
float _WufengSunVisibility;  // 0..1 sun disc & beam visibility
float4 _WufengAmbientFill;   // linear sky ambient fill
float _WufengDiffuseBoost;   // 0..1 soft overcast diffuse lift
float _WufengLightDiagMode;  // 0=normal, 1=diffuse only, 3=direct sun only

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
    float macro = 1.0 - _WufengCloudShadow * smoothstep(0.55, 0.73, n);

    // Sunshower local cloud-gap lighting: ~42 m rotated, domain-warped bands so foreground/midground catch cool/warm contrast without straight edges
    float sunBreakMask = smoothstep(0.25, 0.65, _WufengStormCloud) * smoothstep(0.45, 0.80, _WufengSunVisibility);
    if (sunBreakMask > 0.01)
    {
        float2 rotXZ = float2(world.x * 0.7986 - world.z * 0.6018, world.x * 0.6018 + world.z * 0.7986);
        float2 localP = (rotXZ + float2(6.0, 14.0) - float2(1.8, 0.7) * (_Time.y + _WufengCloudClock)) / 42.0;
        float2 localWarp = float2(WufengNoise(localP * 1.4 + 3.1), WufengNoise(localP * 1.4 + 19.7)) - 0.5;
        float band = WufengNoise((localP + localWarp * 0.65) * 0.85 + float2(1.7, 3.2)) * 0.68 + WufengNoise(localP * 2.1 + 7.4) * 0.32;
        float localShade = 1.0 - _WufengCloudShadow * 0.85 * smoothstep(0.26, 0.78, band);
        macro = min(macro, lerp(1.0, localShade, sunBreakMask));
    }
    return macro;
}

// the sunlight itself; leans with the colour and strength of the scene's sun, and turns clearly gold at evening
float3 WufengSunLight(float3 sun)
{
    float peak = max(max(sun.r, sun.g), max(sun.b, 0.001));
    float overcastFloor = lerp(0.32, 0.10, saturate(_WufengStormCloud) * (1.0 - saturate(_WufengSunVisibility)));
    float sunTintWeight = lerp(0.35, 0.88, max(_WufengEvening, saturate(_WufengStormCloud) * saturate(_WufengSunVisibility)));
    return float3(1.06, 1.02, 0.90) * lerp(float3(1, 1, 1), sun / peak, sunTintWeight)
           * clamp(peak, lerp(overcastFloor, 0.64, _WufengEvening), 1.04) * smoothstep(0.001, 0.22, peak);   // no floor once the sun is gone
}

// day light on a surface: blue sky fills the shade from above, a little warmth comes up from the ground
float3 WufengDayLight(float lit, float3 N, float3 sun)
{
    float3 clearShade = lerp(float3(0.54, 0.48, 0.55), float3(0.41, 0.51, 0.78), saturate(N.y * 0.5 + 0.5));
    float3 rainShade = lerp(float3(0.46, 0.52, 0.62), float3(0.40, 0.52, 0.72), saturate(N.y * 0.5 + 0.5));
    rainShade = lerp(rainShade, max(rainShade, _WufengAmbientFill.rgb * 1.10), saturate(_WufengDiffuseBoost));
    rainShade *= lerp(1.0, 0.46, saturate(_WufengCloudAbsorption));
    float3 shade = lerp(clearShade, rainShade, saturate(max(_WufengStormCloud, _WufengCloudThickness)) * 0.88);
    shade *= lerp(float3(1, 1, 1), float3(1.04, 0.86, 0.96), _WufengEvening);      // violet shade against the gold
    if (_WufengLightDiagMode > 0.5 && _WufengLightDiagMode < 1.5) return shade;
    if (_WufengLightDiagMode > 2.5 && _WufengLightDiagMode < 3.5) return WufengSunLight(sun) * lit;
    return lerp(shade, max(shade, WufengSunLight(sun)), lit);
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

// Shared outdoor wet darkening & slope-aware Makoto Shinkai snow cover
void WufengApplyWeatherSurface(inout half3 albedo, float3 posWS, half3 N, half snowMaskScale, out half surfaceWet, out half surfaceSnow)
{
    surfaceWet = saturate(_WufengWetness * (1.0h - saturate(_WufengSnowAmount * 1.4h)));
    // 新海诚雨中质感：不发灰，先略微提饱和，再叠加清透翡翠冷青压暗
    half luma = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
    half3 vivid = max(lerp(luma.xxx, albedo, 1.04h), 0.0h);
    albedo = lerp(albedo, vivid * half3(0.74h, 0.81h, 0.88h), surfaceWet * 0.62h);

    float snowAmt = saturate(_WufengSnowAmount * snowMaskScale);
    surfaceSnow = 0.0h;
    if (snowAmt > 0.005)
    {
        float patch = WufengNoise(posWS.xz * 0.18 + 3.1) * 0.65 + WufengNoise(posWS.xz * 0.85 + 11.7) * 0.35;
        float upSlope = smoothstep(0.28, 0.72, N.y);
        float thresh = lerp(1.08, 0.12, snowAmt);
        surfaceSnow = (half)saturate(smoothstep(thresh - 0.16, thresh + 0.14, upSlope + (patch - 0.5) * 0.38));
        // 2 阶清透冷紫蓝雪影 -> 纯净象牙白雪面
        half3 snowAlbedo = lerp(half3(0.76h, 0.84h, 0.96h), half3(0.97h, 0.99h, 1.00h), smoothstep(0.32h, 0.68h, (half)patch));
        albedo = lerp(albedo, snowAlbedo, surfaceSnow);
    }
}

half3 WufengWeatherSpecular(half3 N, half3 V, half3 L, half3 sunCol, half wet, half snow)
{
    half3 H = normalize(L + V);
    half ndh = saturate(dot(N, H));
    // 柔和方向性湿润光泽（避免灌木叶片产生噪点式白斑）
    half wetSpec = pow(ndh, 24.0h) * wet * 0.14h * saturate((half)_WufengSunVisibility * 0.85h + 0.15h);
    half fresnel = pow(1.0h - saturate(dot(N, V)), 3.2h) * wet * 0.18h;
    half snowSpark = smoothstep(0.45h, 0.85h, pow(ndh, 24.0h)) * snow * 0.14h;
    return sunCol * (wetSpec + snowSpark) + half3(0.66h, 0.84h, 0.98h) * fresnel;
}

#endif
