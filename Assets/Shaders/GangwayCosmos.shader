// Full-screen "cosmic transit" light for the gangway cutscene: a warped starfield streaming past in a tunnel (depth layers), a slow blue nebula,
// a thin bright lensing ring with a Doppler-like blue/gold split, and a warm core beyond it. Additive over the scene; GangwayWormholeFX scales it.
// Blend One SrcAlpha = additive light plus a darkening of the scene behind (alpha is the scene's remaining brightness): outside the ring the scene sinks into space, inside it stays visible.
// Drawn on a quad parented to the camera (the quad just fills the view), no depth test.
Shader "RailwayRenaissance/GangwayCosmos"
{
    Properties
    {
        _Level ("Level", Range(0, 1)) = 0
        _Warp ("Warp time", Float) = 0
        _Flash ("Flash", Range(0, 2)) = 0
        _Gold ("Gold amount", Range(0, 1)) = 0
        _Aspect ("Aspect", Float) = 1.7778
        _Ring ("Ring radius", Float) = 0.24
        _Roll ("Roll", Float) = 0
        _Speed ("Speed 0..1", Range(0, 1)) = 0
        _Wob ("Ring wobble", Range(0, 0.3)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Level, _Warp, _Flash, _Gold, _Aspect, _Ring, _Roll, _Speed, _Wob;
            CBUFFER_END

            struct Attr { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };

            Vary vert(Attr a) { Vary v; v.cs = TransformObjectToHClip(a.pos.xyz); v.uv = a.uv; return v; }
            float H21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N2(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + 1), f.x), f.y);
            }
            float FBM(float2 p) { float s = 0, a = .5; for (int k = 0; k < 4; k++) { s += a * N2(p); p = p * 2.03 + 7.1; a *= .5; } return s; }

            half4 frag(Vary i) : SV_Target
            {
                float2 p = (i.uv - .5) * float2(_Aspect, 1.0);
                float cr = cos(_Roll), sr = sin(_Roll); p = float2(cr * p.x - sr * p.y, sr * p.x + cr * p.y);
                float r = length(p) + 1e-4, ang = atan2(p.y, p.x), u = ang * 0.15915494 + .5;

                float3 cold = float3(.32, .58, 1.0), warm = float3(1.0, .72, .34), white = float3(.85, .92, 1.0);
                float3 tint = lerp(cold, warm, _Gold);

                // starfield: many small point stars on depth layers, drifting outwards (1/r mapping); they stretch into short streaks only as the speed rises
                float3 stars = 0;
                float slen = lerp(.035, .30, _Speed * _Speed);                       // streak half-length along the flight direction (in cell units)
                for (int L = 0; L < 4; L++)
                {
                    float dens = 70.0 + L * 38.0, sp = .30 + L * .34;
                    float dpt = 1.0 / (r + .05) * .20 * (1.0 + L * .3) + _Warp * sp;
                    float2 cell = float2(u * dens, dpt * (dens / 120.0) * 3.0);
                    float2 id = floor(cell), f = frac(cell);
                    float h = H21(id + L * 17.3);
                    float on = step(.80, h);
                    float2 c = float2(.25 + .5 * H21(id + 5.1), .25 + .5 * H21(id + 9.7));
                    float across = (f.x - c.x) / .085, along = (f.y - c.y) / max(.05, slen * (.6 + .8 * H21(id + 2.2)));
                    float pt = exp(-(across * across)) * exp(-(along * along));
                    float tw = .75 + .25 * sin(_Warp * 6.0 + h * 50.0);
                    float3 sc = lerp(float3(.75, .88, 1.0), float3(1.0, .86, .62), H21(id + 1.3) * (.4 + _Gold * .6));
                    float fade = smoothstep(.04, .30, r) * (1.0 - .35 * smoothstep(.9, 1.7, r));
                    stars += sc * on * pt * tw * fade * (.6 + 1.5 * pow(H21(id + 3.3), 3.0)) / (1.0 + L * .35);
                }

                // nebula: two warped noise layers swirling slowly around the axis; deep blue and violet clouds with gold-lit ridges
                float2 q = p * 2.1 + float2(_Warp * .03, -_Warp * .02);
                float n1 = FBM(q + float2(3.1, 1.7));
                float n2 = FBM(q * 1.7 + n1 * 1.8 + float2(-_Warp * .04, 4.2));
                float cloud = smoothstep(.30, .85, n2);
                float ridge = pow(saturate(1.0 - abs(n2 - .56) * 4.0), 2.0);
                float3 neb = lerp(float3(.012, .03, .11), float3(.07, .16, .50), cloud) + float3(.22, .08, .34) * pow(cloud, 2.0) * smoothstep(.2, 1.0, n1);
                neb += lerp(float3(.25, .5, 1.0), float3(1.0, .62, .26), _Gold) * ridge * (.30 + .45 * n1);
                neb *= (.25 + .75 * smoothstep(.05, .75, r)) * 1.5;

                // lensing ring: very thin, bright; blue on the side that comes at us, gold on the other (Doppler-like split)
                float rw = r * (1.0 + _Wob * sin(ang * 3.0 + _Warp * .6) + _Wob * .5 * sin(ang * 2.0 - _Warp * .35));   // the frame breathes and wobbles
                float rt = max(.004, _Ring);
                float ring = exp(-pow((rw - _Ring) / (.012 + rt * .03), 2.0)) * 1.6 + exp(-pow((rw - _Ring) / (.06 + rt * .15), 2.0)) * .45;
                float3 ringCol = lerp(white, lerp(cold, warm, saturate(.5 - .5 * cos(ang) + _Gold * .5)), .65) * ring * (.7 + .5 * cos(ang * 1.0 - 1.2));
                // the far side seen through the ring: warm light with a soft core
                float core = smoothstep(_Ring, 0.0, rw);
                float3 coreCol = lerp(float3(.55, .36, .16), float3(1.0, .82, .5), core) * core * (.5 + _Gold * .9);
                float inside = 1.0 - smoothstep(_Ring - .01, _Ring + .01, rw);

                float3 col = stars * (1.0 - inside * .85) + neb * (1.0 - inside) + ringCol + coreCol * inside;
                col *= _Level;
                col += lerp(float3(.6, .8, 1.0), float3(1.0, .82, .55), _Gold) * _Flash * (.35 + .65 * smoothstep(.9, .0, r));
                float dark = lerp(.16, 1.0, inside);                                // scene brightness left outside the ring
                float keep = lerp(1.0, dark, saturate(_Level * 1.25));
                return half4(col, keep);
            }
            ENDHLSL
        }
    }
}
