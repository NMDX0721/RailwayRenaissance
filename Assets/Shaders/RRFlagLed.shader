Shader "RR/FlagLed"
{
    // DPRK flag drawn as a glowing LED panel: dot grid, a slow light sweep across the cloth, a breathing star. _Mode 1 = soft coloured halo behind it (additive).
    Properties { _Mode ("0 flag, 1 halo", Float) = 0 _Gain ("Brightness", Float) = 1.7 _Size ("Flag size (m)", Vector) = (0.135, 0.08, 0, 0) _Cell ("Cell (m)", Float) = 0.0022 [HideInInspector] _SrcB ("src", Float) = 1 [HideInInspector] _DstB ("dst", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" "RenderType"="Opaque" }
        Pass
        {
            Blend [_SrcB] [_DstB]
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mode; float _Gain; float4 _Size; float _Cell;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            float Star(float2 p, float Ro)
            {
                float an = 6.2831853 / 5; float Ri = Ro * .40;
                float ang = atan2(p.x, p.y);                      // 0 = pointing up
                ang = abs(fmod(ang + 6.2831853 * 2, an) - an * .5); // 0 at the notch, an/2 at the tip direction
                ang = an * .5 - ang;                               // 0 at the tip
                float rr = length(p); float2 q = rr * float2(cos(ang), sin(ang));
                float2 A = float2(Ro, 0), B = float2(Ri * cos(an * .5), Ri * sin(an * .5));
                float2 e = B - A, w = q - A; return (e.x * w.y - e.y * w.x) > 0 ? 1 : 0;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                if (_Mode > .5)
                {
                    // halo: soft rounded rectangle falling off from the flag's edge, slowly shifting between red and blue
                    float2 c = (i.uv - .5) * 2; float2 e = max(abs(c) - float2(.62, .58), 0);
                    float g = saturate(1 - length(e) * 2.2); g = g * g;
                    float3 col = lerp(float3(1, .12, .1), float3(.2, .45, 1), .5 + .5 * sin(t * 1.1 + c.x * 2.5));
                    return half4(col, g * .55);
                }
                float2 size = _Size.xy; float2 p = i.uv * size;
                float2 gc = p / _Cell; float2 gf = frac(gc) - .5; float fw = max(fwidth(gc.x), fwidth(gc.y));
                float dotm = lerp(smoothstep(.55, .25, length(gf)), .55, saturate((fw - .18) / .3));
                float v = i.uv.y;
                float3 blue = float3(.04, .14, .8), white = float3(1, .96, .88), red = float3(.8, .015, .03);
                float3 col = red;
                if (v < .14 || v > .86) col = blue; else if (v < .19 || v > .81) col = white;
                float2 dc = p - float2(.33 * size.x, .5 * size.y);
                float disc = length(dc) < size.y * .27 ? 1 : 0;
                float breathe = .85 + .15 * sin(t * 2.0);
                float star = disc * Star(dc, size.y * .20);
                if (disc > .5) col = white * .9;
                if (star > .5) col = red * (1.0 + .5 * (breathe - .85) / .15 * .3);
                float sweep = .82 + .28 * pow(saturate(sin(i.uv.x * 6.0 - t * 1.6) * .5 + .5), 3);
                float3 outc = col * (.45 + .55 * dotm) * sweep * _Gain;
                return half4(outc, 1);
            }
            ENDHLSL
        }
    }
}
