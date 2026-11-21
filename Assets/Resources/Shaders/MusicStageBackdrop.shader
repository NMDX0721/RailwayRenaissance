// The music app's stage backdrop: a slow domain-warped colour flow with drifting light dust, drawn into a small RenderTexture with Graphics.Blit.
// Colours come from the cover; the three band levels (low, mid, high) of the playing audio move the flow, the glow and the dust.
Shader "Hidden/RailwayRenaissance/MusicStageBackdrop"
{
    Properties { _MainTex ("Unused", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _ColA, _ColB, _Base;
            float _Clock, _Low, _Mid, _High, _Energy, _Aspect, _Seed, _Beat;
            sampler2D _BgTex, _BgBlurTex; float _BgMix, _BgDim, _BgBlur, _BgAspect;   // the player's own picture under the flow
            float _Warp, _DustAmt, _Lights, _Bright;   // the backdrop look of the current lyric style

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = .5;
                [unroll] for (int i = 0; i < 4; i++) { v += a * noise(p); p = p * 2.03 + 17.1; a *= .5; }
                return v;
            }

            // A layer of drifting points: each cell holds one, which rises slowly and twinkles.
            float dust(float2 uv, float scale, float speed, float seed, float twinkle)
            {
                float2 p = uv * scale; p.y -= _Clock * speed;
                float2 cell = floor(p), local = frac(p) - .5;
                float h = hash21(cell + seed);
                float2 offset = (float2(hash21(cell + 3.1 + seed), hash21(cell + 7.7 + seed)) - .5) * .6;
                float d = length(local - offset);
                float size = .035 + h * .05;
                float spark = smoothstep(size, 0.0, d);
                float blink = .55 + .45 * sin(_Clock * (.7 + h * 1.8) * (1.0 + twinkle) + h * 40.0);
                return spark * blink * step(.45, h);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 p = float2(uv.x * _Aspect, uv.y) * 1.5 + _Seed * 9.0;
                float t = _Clock * .045;
                float warp = 2.0 * _Warp;     // the shape never follows the audio (that made it jump); the bands only change brightness
                float2 q = float2(fbm(p + t), fbm(p + float2(5.2, 1.3) - t * .8));
                float2 r = float2(fbm(p + warp * q + float2(1.7, 9.2) + t * .6), fbm(p + warp * q + float2(8.3, 2.8) - t * .5));
                float f = fbm(p + warp * r);

                float3 col = _Base.rgb;
                col = lerp(col, _ColA.rgb, smoothstep(.2, .8, f) * (.75 + _Energy * .4));
                col = lerp(col, _ColB.rgb, smoothstep(.3, .9, length(q)) * (.55 + _Mid * .4));
                col += _ColA.rgb * smoothstep(.55, .95, r.x) * (.12 + _Low * .22);

                // A soft light that sits low and breathes with the low band.
                float2 c = float2(.5 + .22 * sin(t * 3.0 + _Seed * 6.0), .12);
                float glow = exp(-dot((uv - c) * float2(1.0, 1.7), (uv - c) * float2(1.0, 1.7)) * 5.0);
                col += lerp(_ColA.rgb, _ColB.rgb, .4) * glow * (.12 + _Low * .3);

                // Two broad lights wander on slow, unequal paths (about a minute a lap), so no two moments of the song look alike; a beat lifts them.
                float tl = _Clock * .11;
                float2 l1 = float2(.5 + .36 * sin(tl * 1.0 + _Seed * 6.0), .5 + .28 * cos(tl * .83 + _Seed * 3.0));
                float2 l2 = float2(.5 + .4 * cos(tl * .71 + 2.0 + _Seed * 5.0), .5 + .32 * sin(tl * 1.13 + 1.0 + _Seed * 2.0));
                float2 d1 = (uv - l1) * float2(_Aspect, 1.0), d2 = (uv - l2) * float2(_Aspect, 1.0);
                col += _ColA.rgb * exp(-dot(d1, d1) * 5.5) * (.10 + _Mid * .22 + _Beat * .22) * _Lights;
                col += _ColB.rgb * exp(-dot(d2, d2) * 5.5) * (.10 + _Low * .2 + _Beat * .2) * _Lights;
                // The mix of the two cover colours drifts over time.
                float drift = .5 + .5 * sin(_Clock * .05 + _Seed * 6.0);
                col = lerp(col, lerp(_ColA.rgb, _ColB.rgb, drift) * (.5 + f * .7), smoothstep(.35, .9, f) * .22);

                // Marbled ribbons: a bright thin edge where the flow folds, and a deep silhouette where it pools, so the picture has shapes instead of a flat wash.
                float fold = smoothstep(.47, .5, f) * (1.0 - smoothstep(.5, .56, f));
                col += lerp(_ColA.rgb, float3(1, 1, 1), .35) * fold * (.22 + _Mid * .18);
                float pool = smoothstep(.55, .85, fbm(p * .55 + float2(3.7, 1.9) + t * .5 + q * .6));
                col *= 1.0 - pool * .62;

                // Ink-marbling ribbons: long thin bands along the contours of a strongly warped, low-frequency field (big swirls, fine lines), lit with a ragged halftone edge.
                float2 mp = p * .62 + float2(2.3, 4.1);
                float2 mq = float2(fbm(mp + t * .7), fbm(mp + float2(3.1, 7.7) - t * .6));
                float2 mr = float2(fbm(mp + 3.2 * mq + float2(9.1, 2.3) + t * .5), fbm(mp + 3.2 * mq + float2(4.7, 6.1) - t * .4));
                float field = fbm(mp + 3.4 * mr) * 4.0;
                float band = abs(frac(field) - .5);
                float ribbon = 1.0 - smoothstep(.05, .13, band);
                float2 hc = frac(uv * float2(_Aspect * 110.0, 110.0)) - .5;
                float rough = smoothstep(.62, .3, length(hc) + (1.0 - ribbon) * .5);
                col = lerp(col, lerp(_ColB.rgb, float3(1, 1, 1), .1) * .8, saturate(ribbon * (.6 + .4 * rough)) * .5);

                // Slow light shafts fall from the top edge and swell with the mids; they give the flow depth instead of a flat wash.
                float shaft = pow(saturate(noise(float2(uv.x * 5.0 + uv.y * 2.2 - _Clock * .04 + _Seed * 7.0, .37)) * 1.5 - .35), 2.0) * saturate(1.15 - uv.y);
                col += lerp(_ColA.rgb, float3(1, 1, 1), .45) * shaft * (.07 + _Mid * .16 + _Beat * .1) * _Lights;
                // A soft bloom that blooms from the centre on a beat.
                float2 bc = (uv - float2(.5, .46)) * float2(_Aspect, 1.0);
                col += lerp(_ColB.rgb, float3(1, 1, 1), .3) * exp(-dot(bc, bc) * 3.2) * (.04 + _Beat * .2 + _Energy * .05);

                // Dust in two depths; the high band makes it twinkle.
                float2 duv = float2(uv.x * _Aspect, uv.y);
                float d = dust(duv, 9.0, .035, _Seed, _High * 2.5) * .9 + dust(duv, 17.0, .06, _Seed + 11.0, _High * 3.5) * .6;
                col += lerp(float3(1, 1, 1), _ColA.rgb, .35) * d * (.25 + _High * .5) * _DustAmt;

                // The player's picture goes underneath: cover-fit, blurred and dimmed as set; the flow, lights and dust stay on top of it.
                if (_BgMix > 0.0)
                {
                    float2 buv = uv - .5;
                    float screen = _Aspect;
                    if (screen > _BgAspect) buv.y *= _BgAspect / screen; else buv.x *= screen / _BgAspect;
                    buv += .5;
                    float3 bg = lerp(tex2D(_BgTex, buv).rgb, tex2D(_BgBlurTex, buv).rgb, _BgBlur) * (1.0 - _BgDim);
                    col = lerp(col, bg + col * .42, _BgMix);
                }

                // Vignette and a ceiling so lyrics on top stay readable.
                float2 v = uv - .5;
                col *= saturate(1.15 - dot(v, v) * 1.5);
                col *= 1.05 * _Bright; col = col / (1.0 + col * .55);
                // Ordered dithering, as Folia's default background does (8x8 Bayer, 3 px cells, 4 colour steps): the tone is cut into steps and the Bayer threshold decides,
                // cell by cell, which side of a step a pixel falls on. Flat areas stay clean; only the gradients between steps show the screen.
                float2 pix = floor(uv * float2(720.0 * _Aspect, 720.0) / 3.0);
                float bay = 0, wgt = 16;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float bx = fmod(floor(pix.x / exp2(k)), 2), by = fmod(floor(pix.y / exp2(k)), 2);
                    bay += (2.0 * abs(bx - by) + by) * wgt; wgt *= .25;     // the finest coordinate bit carries the highest weight (16), the coarsest the lowest (1)
                }
                float lumaH = dot(col, float3(.299, .587, .114));
                float stepped = floor(lumaH * 4.0 + (bay + .5) / 64.0) / 4.0;
                col *= lerp(1.0, stepped / max(lumaH, .02), .15);

                // A little more colour, then a touch of noise: without it the dark gradients band badly once compressed into a video.
                float luma = dot(col, float3(.299, .587, .114));
                col = saturate(lerp(luma.xxx, col, 1.2));
                col += (hash21(uv * float2(1280.0, 720.0) + frac(_Clock) * 37.0) - .5) * (2.2 / 255.0);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
