Shader "RR/LedMatrix"
{
    // Display panel: a grid of LED lenses laid out in the board plane (_BO origin, _BX / _BY axes). _Tint = backlight colour of the unlit lenses.
    Properties { _Tint ("Backlight", Color) = (0,0,0,1) _Cell ("Cell size (m)", Float) = 0.0032 _Base ("Panel", Color) = (0.008,0.008,0.01,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Cell; float4 _Base; float4 _BO; float4 _BX; float4 _BY;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 wp : TEXCOORD0; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.wp); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 r = i.wp - _BO.xyz;
                float2 c = float2(dot(r, _BX.xyz), dot(r, _BY.xyz)) / _Cell;
                float d = length(frac(c) - .5);
                float fw = max(fwidth(c.x), fwidth(c.y)); float dotm = lerp(smoothstep(.5, .3, d), .42, saturate((fw - .18) / .3));
                float3 col = _Base.rgb + float3(.02,.02,.022) * dotm + _Tint.rgb * dotm * 0.07;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
