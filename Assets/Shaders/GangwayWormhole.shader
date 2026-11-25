// Additive "wormhole" light for the inside of the gangway bellows: light lanes streaming along the tunnel, a bright rim on every pleat crest,
// sparse stars and a slow haze, cold blue-white at the first car fading to warm gold at the second (the look of the Interstellar wormhole
// transit: a thin lensing rim, deep blue haze, warm light beyond). Drawn on a thin shell just inside each bellows ring.
// Per-ring values (_Along, _Step) and the strength (_Intensity) come from GangwayLink through a MaterialPropertyBlock.
Shader "RailwayRenaissance/GangwayWormhole"
{
    Properties
    {
        _Intensity ("Intensity", Range(0, 2)) = 0.2
        _Along ("Along (0..1 at this ring)", Float) = 0
        _Step ("Along step per ring", Float) = 0.1
        _Phase ("Phase", Float) = 0
        _CY ("Tunnel centre height", Float) = 1.06
        _Cold ("Cold colour", Color) = (0.28, 0.55, 1.0, 1)
        _Warm ("Warm colour", Color) = (1.0, 0.74, 0.38, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity, _Along, _Step, _Phase, _CY;
                float4 _Cold, _Warm;
            CBUFFER_END

            struct Attr { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary { float4 cs : SV_POSITION; float3 os : TEXCOORD0; float2 uv : TEXCOORD1; };

            Vary vert(Attr a)
            {
                Vary v; v.cs = TransformObjectToHClip(a.pos.xyz); v.os = a.pos.xyz; v.uv = a.uv; return v;
            }
            float H11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float H21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag(Vary i) : SV_Target
            {
                float t = _Time.y * 0.55 + _Phase;
                float ang = atan2(i.os.y - _CY, i.os.x) * 0.15915494 + 0.5;          // 0..1 around the tunnel
                float s = _Along + saturate(i.uv.y) * _Step;                         // 0..1 along the tunnel

                // light lanes running along the tunnel: each lane has its own speed and offset, only some are lit
                const float N = 56.0;
                float lane = floor(ang * N); float fl = frac(ang * N);
                float r = H11(lane + 1.7);
                float speed = 0.5 + r * 1.5;
                float p = frac(s * 2.6 - t * speed + r * 9.0);
                float streak = pow(saturate(1.0 - p), 7.0);
                float prof = 1.0 - smoothstep(0.0, 0.30, abs(fl - 0.5));
                float lines = streak * prof * step(0.52, H11(lane + 7.3));

                // bright rim along each pleat crest, breathing as it travels
                float tent = 1.0 - abs(2.0 * saturate(i.uv.y) - 1.0);
                float rim = pow(tent, 4.5) * (0.6 + 0.4 * sin(s * 34.0 - t * 3.2));

                // sparse twinkling stars and a slow blue haze
                float2 cell = floor(float2(ang * 260.0, s * 70.0));
                float hs = H21(cell);
                float star = step(0.987, hs) * (0.5 + 0.5 * sin(t * 4.0 + hs * 40.0));
                float n = sin(ang * 20.0 + s * 6.0 - t * 0.7) * sin(s * 11.0 + t * 0.4 + ang * 7.0);
                float haze = pow(saturate(n * 0.5 + 0.5), 2.0) * 0.55;

                float warmMix = smoothstep(0.55, 1.0, s + 0.08 * sin(t * 0.8));
                float3 tint = lerp(_Cold.rgb, _Warm.rgb, warmMix);
                float3 col = tint * (lines * 2.2 + rim * 1.5 + haze) + star * lerp(float3(0.8, 0.9, 1.0), float3(1.0, 0.9, 0.7), warmMix) * 1.4;
                return half4(col * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
}
