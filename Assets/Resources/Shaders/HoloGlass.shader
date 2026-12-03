// Liquid glass for the panels that float in the world (uGUI world-space canvas): the scene behind goes soft, bends near the edge like
// through a thick pane, and a rim of light runs round the rounded shape. Needs the camera's opaque texture.
Shader "RailwayRenaissance/HoloGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Size ("Size in canvas units", Vector) = (700, 450, 0, 0)
        _Radius ("Corner radius", Float) = 44
        _Tint ("Tint", Color) = (0.12, 0.19, 0.40, 0.50)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            float4 _Size;
            float _Radius;
            float4 _Tint;

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 px = (i.uv - 0.5) * _Size.xy;
                float2 q = abs(px) - _Size.xy * 0.5 + _Radius;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Radius;     // negative inside
                float soft = max(fwidth(d), 0.0001);
                float mask = saturate(0.5 - d / soft);
                clip(mask - 0.001);

                // outward direction of the nearest edge
                float2 corner = max(q, 0.0);
                float2 n = dot(corner, corner) > 0.0001 ? normalize(corner) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
                n *= float2(px.x < 0 ? -1 : 1, px.y < 0 ? -1 : 1);

                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float lens = saturate(1.0 + d / 34.0);
                float2 bend = -n * lens * lens * lens * 0.028;
                float aspect = _ScreenParams.y / _ScreenParams.x;
                float3 behind = 0;
                const int Taps = 28;
                for (int k = 0; k < Taps; k++)
                {
                    float a = k * 2.399963;
                    float r = sqrt((k + 0.5) / Taps) * 0.017;
                    behind += SampleSceneColor(screen + bend + float2(cos(a) * r * aspect, sin(a) * r));
                }
                behind /= Taps;
                // a trace of colour splitting where the glass is thickest
                float split = lens * lens * lens;
                behind.r = lerp(behind.r, SampleSceneColor(screen + bend * 1.6).r, split * 0.35);
                behind.b = lerp(behind.b, SampleSceneColor(screen + bend * 0.45).b, split * 0.35);

                float3 col = lerp(behind, _Tint.rgb, _Tint.a);
                col += float3(0.05, 0.07, 0.11) * saturate(i.uv.y - 0.45);              // light pooled in the upper half

                float2 light = normalize(float2(-0.55, 0.83));
                float key = pow(saturate(dot(n, light)), 2.0);
                float back = pow(saturate(-dot(n, light)), 2.0);
                float rim = saturate(1.0 - abs(d + 1.8) / 1.8);
                float inner = saturate(1.0 - abs(d + 9.0) / 3.5);
                float3 tint = lerp(float3(0.36, 0.95, 0.90), float3(0.60, 0.64, 1.0), i.uv.x);
                col = lerp(col, lerp(tint, float3(1, 1, 1), key), saturate(rim * (0.18 + 0.75 * key + 0.5 * back)));
                col += lerp(tint, float3(1, 1, 1), key) * inner * (0.02 + 0.13 * key + 0.08 * back);

                return half4(col, mask * i.color.a);
            }
            ENDHLSL
        }
    }
}
