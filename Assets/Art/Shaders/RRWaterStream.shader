Shader "RR/WaterStream"
{
    Properties
    {
        _Color ("Colour", Color) = (.78, .90, .96, .55)
        _Scroll ("Scroll speed", Float) = 3.5
        _Rings ("Ring mode (0 stream, 1 ripple)", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Scroll; float _Rings; half _Alpha;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A a) { V v; v.cs = TransformObjectToHClip(a.pos.xyz); v.uv = a.uv; return v; }
            half4 frag(V v) : SV_Target
            {
                float t = _Time.y * _Scroll;
                float a;
                if (_Rings > .5)
                {
                    float d = length(v.uv - .5) * 2.0;
                    a = saturate(1.0 - d) * (.45 + .55 * smoothstep(.2, .9, frac(d * 3.0 - t * .5)));
                }
                else
                {
                    float s = .55 + .45 * sin(v.uv.y * 38.0 - t * 6.0) * sin(v.uv.y * 17.0 + t * 3.1);
                    a = s * smoothstep(0.0, .25, v.uv.x) * smoothstep(1.0, .75, v.uv.x);
                }
                return half4(_Color.rgb, a * _Color.a * _Alpha);
            }
            ENDHLSL
        }
    }
}
