// The optics of the interface glass, run as a UI Toolkit backdrop filter after the built-in blur: what lies behind is drawn in
// towards the middle at the rounded edge (a thick lens), splits a little into colour there, gains saturation, takes a cool tint,
// and the rim catches light from one side with a second catch opposite. A soft sheen follows the light across the upper face.
Shader "Hidden/RailwayRenaissance/LiquidGlassFilter"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUIEFilter.cginc"

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float4 rect : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _GlassRadius;     // corner radius, panel units: left + 1000 x right (right 0 = the same all round)
            float _GlassWidth;      // width of the element, panel units (gives the pixels per unit)
            float _GlassLight;      // direction the light comes from, radians, 0 = from the right, clockwise on screen
            float _GlassStrength;
            float _GlassDebug;

            // NaN or infinite pixels in the scene behind would turn the glass into a black block; they are dropped and the rest clamped
            float4 Safe(float4 c) { return (any(isnan(c)) || any(isinf(c))) ? float4(0, 0, 0, 0) : clamp(c, 0.0, 8.0); }

            Varyings Vert(FilterVertexInput v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.rect = GetFilterUVRect(GetFilterRectIndex(v));
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // the element's own area inside the texture: x, y, width, height in uv
                float2 origin = i.rect.xy, size = i.rect.zw;
                float2 local = (i.uv - origin) / size;                      // 0..1 over the element
                float2 pixels = abs(size) / _MainTex_TexelSize.xy;
                float unit = pixels.x / max(_GlassWidth, 1.0);              // texture pixels per panel unit
                float2 px = (local - 0.5) * pixels;
                float farEnd = floor(_GlassRadius / 1000.0), nearEnd = _GlassRadius - farEnd * 1000.0;
                float radius = min((px.x > 0.0 && farEnd > 0.5 ? farEnd : nearEnd) * unit, min(pixels.x, pixels.y) * 0.5);
                float2 q = abs(px) - pixels * 0.5 + radius;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;     // negative inside
                float2 corner = max(q, 0.0);
                float2 n = dot(corner, corner) > 0.0001 ? normalize(corner) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
                n *= float2(px.x < 0 ? -1 : 1, px.y < 0 ? -1 : 1);

                float depth = min(13.0 * unit, min(pixels.x, pixels.y) * 0.5);        // how far in the lens reaches
                float lens = saturate(1.0 + d / depth);
                float bend = lens * lens * lens * depth * 0.45;                // gentle: a strong bend repeats what lies behind as a ghost at the edge
                float2 toUv = size / pixels;
                float2 lo = origin + toUv * 0.5, hi = origin + size - toUv * 0.5;
                float2 low = min(lo, hi), high = max(lo, hi);
                #define PICK(k) Safe(tex2D(_MainTex, clamp(i.uv - n * (bend * (k)) * toUv, low, high)))
                float4 mid = PICK(1.0);
                float3 col = float3(PICK(1.06).r, mid.g, PICK(0.94).b);               // colour splits where the glass bends most
                float lum = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(float3(lum, lum, lum), col, 1.28);                         // richer than what lies behind
                // cool body, thinner over dark ground so it never reads as a black plate, deeper over bright ground so type holds
                float3 body = float3(0.10, 0.17, 0.38);
                col = lerp(col, body, (0.04 + 0.24 * smoothstep(0.30, 0.85, lum)) * _GlassStrength);
                col += float3(0.020, 0.030, 0.050) * _GlassStrength;

                // light: the angle is given as seen on screen (clockwise, y down)
                float2 light = float2(cos(_GlassLight), -sin(_GlassLight));      // texture rows run upwards
                float2 pu = px / unit;
                float inside = -d / unit;                                             // panel units from the edge
                float key = pow(saturate(dot(n, light)), 3.0), back = pow(saturate(-dot(n, light)), 3.0);
                float3 hue = lerp(float3(0.36, 0.95, 0.90), float3(0.62, 0.66, 1.0), saturate(local.x));
                float hair = saturate(1.0 - abs(inside - 0.9) / 0.9);
                float glow = exp(-inside / 5.0);                                      // light carried inside the thickness
                float second = saturate(1.0 - abs(inside - 7.0) / 1.6) * lens;
                col = lerp(col, lerp(hue, float3(1, 1, 1), key), saturate(hair * (0.22 + 0.75 * key + 0.55 * back)) * _GlassStrength);
                col += lerp(hue, float3(1, 1, 1), key) * (glow * (0.02 + 0.18 * key + 0.12 * back) + second * 0.0) * _GlassStrength;
                // sheen: a broad soft reflection slanting across the face on the lit side, and a darker foot for thickness
                float2 half = pixels / unit * 0.5;
                float along = dot(pu / max(half, 1.0), light);
                col += float3(0.55, 0.70, 1.0) * pow(saturate(along * 0.5 + 0.5), 4.0) * 0.065 * _GlassStrength;
                col *= 1.0 - 0.10 * pow(saturate(-along), 2.0) * (1.0 - glow) * _GlassStrength;

                if (_GlassDebug > 0.5) return float4(local.x, local.y, 0, 1);
                return float4(col * mid.a, mid.a);
            }
            ENDCG
        }
    }
}
