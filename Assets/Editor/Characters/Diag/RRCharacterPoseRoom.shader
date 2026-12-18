Shader "Hidden/RR/CharacterPoseRoom"
{
    Properties
    {
        _Guides ("Metric grid", Float) = 0
        _Section ("Ground cut", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Guides;
                float _Section;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float isFloor : TEXCOORD2;
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.local = v.pos;
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.isFloor = abs(v.normal.y);
                return o;
            }
            float MetricGrid(float2 metres, float spacing)
            {
                float2 cells = metres / spacing;
                float2 aa = max(fwidth(cells), 0.0001);
                float2 lines = 1.0 - smoothstep(aa * .4, aa * 1.6, abs(frac(cells + .5) - .5));
                lines *= 1.0 - smoothstep(.2,.45,aa);
                return max(lines.x, lines.y);
            }
            half4 Frag(Varyings p) : SV_Target
            {
                // The neutral sweep stays identical in both light presets. Only the real main-light
                // shadow is picked up by the floor: no painted contact disc to hide a floating foot.
                float2 uv = GetNormalizedScreenSpaceUV(p.clipPos);
                float vignette = saturate(dot(uv - .5, uv - .5) * 1.45);
                float3 colour = lerp(float3(.704,.738,.752),float3(.511,.555,.58), vignette);
                float2 plane = lerp(p.local.xy, p.local.xz, p.isFloor);
                float grid = MetricGrid(plane, .1);
                float fine = MetricGrid(plane, .01);
                float zero = 1 - smoothstep(.00065, .00065 + max(.00001, fwidth(p.local.y)), abs(p.local.y));
                if (p.isFloor > .5)
                {
                    clip(.5 - _Section);
                    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                        float4 coord = ComputeScreenPos(TransformWorldToHClip(p.world));
                    #else
                        float4 coord = TransformWorldToShadowCoord(p.world);
                    #endif
                    colour *= lerp(.76, 1, GetMainLight(coord).shadowAttenuation);
                    colour *= lerp(1, .89, smoothstep(-2, -.75, p.local.z));
                }
                else if (_Section > .5)
                {
                    colour = lerp(colour, float3(.68,.45,.37), step(p.local.y, 0) * .48);
                    colour = lerp(colour, float3(.88,.35,.14), zero);
                }
                colour *= 1 - _Guides * (.102 * grid + .042 * fine * _Section);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    colour = SRGBToLinear(colour);
                #endif
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
