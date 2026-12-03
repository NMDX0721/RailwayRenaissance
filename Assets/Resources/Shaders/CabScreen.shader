// An instrument display: it gives its own light and takes none, so a lamp near it cannot wash it out. A touch of bloom held
// inside the panel, the pixel structure when seen close, a soft fall-off towards the edges and a faint reflection on the cover glass.
Shader "RailwayRenaissance/CabScreen"
{
    Properties
    {
        _BaseMap ("Printed face (atlas)", 2D) = "black" {}
        _LiveMap ("Live picture", 2D) = "black" {}
        _Rect ("Face in the atlas: u, v, width, height", Vector) = (0, 0, 1, 1)
        _Live ("Use the live picture", Range(0, 1)) = 0
        _Brightness ("Brightness", Range(0.2, 1.4)) = 0.92
        _Pixels ("Pixel count", Vector) = (480, 280, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Screen"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_LiveMap); SAMPLER(sampler_LiveMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Rect, _Pixels;
                float _Live, _Brightness;
            CBUFFER_END

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float3 Face(float2 uv, float2 local)
            {
                float3 printed = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                float3 live = SAMPLE_TEXTURE2D(_LiveMap, sampler_LiveMap, saturate(local)).rgb;
                return lerp(printed, live, _Live);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = (i.uv - _Rect.xy) / max(_Rect.zw, 0.0001);
                float3 col = Face(i.uv, local);
                // light spilling from bright marks into the dark around them
                float3 glow = 0;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 0.785398;
                    float2 off = float2(cos(a), sin(a)) * 0.008 * (k % 2 == 0 ? 1.0 : 1.9);
                    float3 s = Face(i.uv + off * _Rect.zw, local + off);
                    glow += max(s - 0.25, 0);
                }
                col += glow * 0.055;
                // pixel structure, only where there are screen pixels enough to show it
                float2 cell = local * _Pixels.xy;
                float visible = saturate(1.4 - max(fwidth(cell.x), fwidth(cell.y)) * 2.2);
                float2 gap = smoothstep(0.30, 0.50, abs(frac(cell) - 0.5));
                col *= 1.0 - 0.20 * visible * max(gap.x, gap.y);
                float2 c = saturate(local) - 0.5;
                col *= 1.0 - 0.22 * dot(c * float2(1.0, 1.15), c * float2(1.0, 1.15)) * 2.0;
                col = col * _Brightness + float3(0.0025, 0.0045, 0.0085);            // a lit panel is never quite black
                // cover glass: a faint slanting reflection, stronger at a glancing angle
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float graze = pow(1.0 - saturate(abs(dot(view, normalize(i.normalWS)))), 3.0);
                float band = exp(-pow((local.x * 0.55 + local.y - 1.02 + view.y * 0.25) * 5.0, 2.0));
                col += float3(0.30, 0.45, 0.70) * (band * 0.016 + graze * 0.07);
                return half4(min(col, 0.98), 1);                                     // kept under the bloom threshold
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
