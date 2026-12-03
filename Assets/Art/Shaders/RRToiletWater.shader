Shader "RR/ToiletWater"
{
    // Still water in a small basin: clear tinted body, Fresnel sky/room reflection, two drifting ripple layers, a surface that tilts with the car's acceleration (_Slosh, world x/z)
    // and a ripple amplitude that grows with vibration (_Agitation). Drawn transparent; the bowl floor shows through at steep angles.
    Properties
    {
        _Shallow ("Shallow tint", Color) = (.62, .84, .88, 1)
        _Deep ("Deep tint", Color) = (.05, .20, .24, 1)
        _Opacity ("Base opacity", Range(0, 1)) = .18
        _RippleScale ("Ripple scale", Float) = 38
        _RippleAmp ("Ripple amplitude", Range(0, .5)) = .05
        _Gloss ("Reflection sharpness", Range(0, 1)) = .92
        _Slosh ("Slosh tilt (xz)", Vector) = (0, 0, 0, 0)
        _Agitation ("Agitation", Range(0, 3)) = 0
        _Swirl ("Flush swirl", Range(0, 1)) = 0
        _Visible ("Visible", Range(0, 1)) = 1
        _EdgeSoft ("Irregular soft edge (puddle)", Range(0, 1)) = 0
        _SimOn ("Flow sim active", Range(0, 1)) = 0
        _FlowTex ("Flow sim texture (R foam, G flecks, A funnel depth)", 2D) = "black" {}
        _Vortex ("Vortex (spin phase, core, 0, 0)", Vector) = (0, .22, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow; half4 _Deep; half _Opacity; float _RippleScale; half _RippleAmp; half _Gloss; float4 _Slosh; half _Agitation; half _Swirl; half _Visible; half _EdgeSoft; half _SimOn; float4 _Vortex;
            CBUFFER_END
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 os : TEXCOORD1; float3 nws : TEXCOORD2; };
            V vert(A a)
            {   // the flush mesh is already displaced on the CPU (funnel + waves, ToiletVortexSim); normals come with it
                V v; float3 ws = TransformObjectToWorld(a.pos.xyz); v.ws = ws; v.os = a.pos.xz; v.nws = TransformObjectToWorldNormal(a.nrm); v.cs = TransformWorldToHClip(ws); return v;
            }

            float Hh(float2 i) { return frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453); }
            float Vn(float2 q)
            {
                float2 i = floor(q), f = frac(q); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hh(i), Hh(i + float2(1, 0)), f.x), lerp(Hh(i + float2(0, 1)), Hh(i + float2(1, 1)), f.x), f.y);
            }
            float Fld(float2 p, float t) { return Vn(p * .35 + float2(t * .12, t * .07)) + .5 * Vn(p * .8 + float2(-t * .2, t * .15)) + .25 * Vn(p * 1.9 + float2(t * .3, -t * .25)); }
            // organic, non-repeating swell: slope of drifting multi-octave value noise (no sine lattice, so no regular diamond pattern)
            float2 Ripple(float2 p, float t)
            {
                const float e = .35;
                return 1.6 * float2(Fld(p + float2(e, 0), t) - Fld(p - float2(e, 0), t), Fld(p + float2(0, e), t) - Fld(p - float2(0, e), t)) / (2.0 * e);
            }

            half4 frag(V v) : SV_Target
            {
                float t = _Time.y;
                float2 p = v.ws.xz * _RippleScale;
                float2 r = Ripple(p, t);
                float amp = _RippleAmp * (1.0 + _Agitation * 2.5) * saturate(1.0 - length(fwidth(p)) * .30);   // fade the fine ripples that the screen cannot resolve (they alias into blocky speckle)
                float3 n = float3(r.x * amp + _Slosh.x, 1.0, r.y * amp + _Slosh.z);
                half foam = 0;
                half depth = 0;
                if (_SimOn > .5)
                {   // flush: geometry normal of the simulated surface (funnel + waves) plus the sim's foam/fleck/air-core texture
                    float3 nm = normalize(v.nws); n.xz = n.xz * (1.0 - .6 * _Swirl) + nm.xz / max(nm.y, .25);
                    float2 fuv = (v.os * .5 + .5) * (39.0 / 40.0) + .5 / 40.0;
                    half4 ft = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, fuv);
                    // detail noise co-rotates with the vortex (differential rotation: the core turns fastest)
                    float rr = dot(v.os, v.os); float ph = _Vortex.x / (rr + _Vortex.y * _Vortex.y); float cs = cos(ph), sn = sin(ph);
                    float2 q = float2(v.os.x * cs - v.os.y * sn, v.os.x * sn + v.os.y * cs);
                    float dn = Vn(q * 11.0) * .6 + Vn(q * 23.0 + 7.0) * .4;
                    foam = smoothstep(.16, .70, ft.r * (.55 + .9 * dn));
                    foam = max(foam, smoothstep(.55, .9, ft.g * (.6 + .8 * dn)));
                    depth = ft.a;
                }
                n = normalize(n);
                float3 V3 = normalize(GetCameraPositionWS() - v.ws);
                float ndv = saturate(dot(n, V3));
                float fres = pow(1.0 - ndv, 3.0);
                float3 refl = reflect(-V3, n);
                half3 env = GlossyEnvironmentReflection(refl, saturate(1.0 - _Gloss + .6 * _Swirl), 1.0);
                Light ml = GetMainLight();
                half3 hv = normalize(ml.direction + V3);
                half spec = pow(saturate(dot(n, hv)), 220.0) * 1.6 * (1.0 - .85 * _Swirl);   // no glitter on the flush vortex
                half3 body = lerp(_Deep.rgb, _Shallow.rgb, ndv);
                half3 col = body * (.55 + .45 * saturate(SampleSH(n).g * 1.5 + .25)) + env * (.02 + .30 * fres) * (1.0 - .92 * _Swirl) + spec * ml.color + foam * .45;
                col = lerp(col, _Deep.rgb * .45, depth * .55);   // the air core of the funnel reads darker and deeper
                half alpha = saturate(_Opacity + fres * .25 + spec + foam * .5 + depth * .35) * _Visible;
                if (_EdgeSoft > .01)
                {   // a spill is not a clean ellipse: ragged, soft rim and uneven depth inside
                    float rn2 = length(v.os); float n0 = Vn(v.os * 3.2 + v.ws.xz * 7.0) - .5; float n1 = Vn(v.os * 7.0 + 11.0) - .5;
                    float edge = 1.0 - smoothstep(.62 + .35 * n0, .98 + .10 * n0, rn2 + .18 * n1);
                    alpha *= saturate(edge) * (.75 + .5 * Vn(v.ws.xz * 14.0));
                }
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
