// The soft middle of the interface glass, run as a UI Toolkit backdrop filter before the optics: a Gaussian blur, across in the
// first pass and down in the second, full in the middle of the pane and gone at the rim so the edge stays a clear lens.
Shader "Hidden/RailwayRenaissance/LiquidGlassFrost"
{
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "UnityUIEFilter.cginc"

    struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float4 rect : TEXCOORD1; };

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    float _GlassRadius;     // corner radius, panel units: left + 1000 x right (right 0 = the same all round)
    float _GlassWidth;      // width of the element, panel units
    float _FrostSigma;      // sigma in the middle, panel units

    Varyings Vert(FilterVertexInput v)
    {
        Varyings o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.uv;
        o.rect = GetFilterUVRect(GetFilterRectIndex(v));
        return o;
    }

    // One NaN or infinite pixel in the scene behind (a bloom or specular spike while the view moves) would otherwise spread through
    // the whole blur window as a black block; such pixels are dropped and the rest clamped to a sane range.
    float4 Safe(float4 c) { return (any(isnan(c)) || any(isinf(c))) ? float4(0, 0, 0, 0) : clamp(c, 0.0, 8.0); }
    float4 Fetch(float2 uv) { return Safe(tex2Dlod(_MainTex, float4(uv, 0, 0))); }

    float4 Gauss(Varyings i, float2 axis)
    {
        float2 origin = i.rect.xy, size = i.rect.zw;
        float2 pixels = abs(size) / _MainTex_TexelSize.xy;
        float unit = pixels.x / max(_GlassWidth, 1.0);
        float2 px = ((i.uv - origin) / size - 0.5) * pixels;
        float far = floor(_GlassRadius / 1000.0), near = _GlassRadius - far * 1000.0;
        float radius = min((px.x > 0.0 && far > 0.5 ? far : near) * unit, min(pixels.x, pixels.y) * 0.5);
        float2 q = abs(px) - pixels * 0.5 + radius;
        float inside = -(length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius) / unit;
        // small panes reach full strength sooner
        float reach = min(24.0, min(pixels.x, pixels.y) / unit * 0.4);
        float sigma = _FrostSigma * unit * smoothstep(2.0, max(reach, 3.0), inside);
        if (sigma < 0.35) return Fetch(i.uv);
        float2 lo = origin + _MainTex_TexelSize.xy * 0.5 * sign(size), hi = origin + size - _MainTex_TexelSize.xy * 0.5 * sign(size);
        float2 low = min(lo, hi), high = max(lo, hi);
        const int Taps = 12;
        float spacing = sigma * 2.5 / Taps;
        float4 sum = Fetch(i.uv);
        float total = 1.0;
        for (int k = 1; k <= Taps; k++)
        {
            float away = k * spacing, w = exp(-0.5 * away * away / (sigma * sigma));
            float2 step = axis * away * _MainTex_TexelSize.xy;
            sum += w * (Fetch(clamp(i.uv + step, low, high)) + Fetch(clamp(i.uv - step, low, high)));
            total += 2.0 * w;
        }
        return sum / total;
    }

    float4 Across(Varyings i) : SV_Target { return Gauss(i, float2(1, 0)); }
    float4 Down(Varyings i) : SV_Target { return Gauss(i, float2(0, 1)); }
    ENDCG

    SubShader
    {
        Tags { "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Across
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Down
            #pragma target 3.0
            ENDCG
        }
    }
}
