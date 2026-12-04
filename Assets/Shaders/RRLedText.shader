Shader "RR/LedText"
{
    // Font glyphs drawn as lit LED dots on a display; the dot grid is laid out in the board's own plane (_BO origin, _BX / _BY axes) so it lines up with RR/LedMatrix.
    Properties { _MainTex ("Font Atlas", 2D) = "white" {} _Cell ("Cell size (m)", Float) = 0.0032 _Gain ("Brightness", Float) = 8 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Cell; float _Gain; float4 _BO; float4 _BX; float4 _BY;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; float3 wp : TEXCOORD1; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.wp); o.uv = i.uv; o.col = i.col; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 r = i.wp - _BO.xyz;
                float2 c = float2(dot(r, _BX.xyz), dot(r, _BY.xyz)) / _Cell;
                float d = length(frac(c) - .5);
                float fw = max(fwidth(c.x), fwidth(c.y)); float aa = saturate((fw - .18) / .3);
                float g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                float on = smoothstep(.04, .3, g);
                return half4(pow(max(i.col.rgb, 0.0001), 2.2) * _Gain, on * lerp(smoothstep(.5, .12, d), .55, aa));
            }
            ENDHLSL
        }
    }
}
