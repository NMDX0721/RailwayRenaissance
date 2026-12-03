Shader "RR/PlanarMirror"
{
    Properties
    {
        _ReflectionTex ("Reflection", 2D) = "black" {}
        _Tint ("Tint", Color) = (.86, .93, .95, 1)
        _Fallback ("Fallback colour (no reflection yet)", Color) = (.55, .59, .61, 1)
        _Strength ("Strength", Range(0, 2)) = 1
        _HasReflection ("Has reflection", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; half4 _Fallback; half _Strength; float _HasReflection;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float4 sp : TEXCOORD0; float3 wp : TEXCOORD1; };
            V vert(A a) { V v; v.cs = TransformObjectToHClip(a.pos.xyz); v.sp = ComputeScreenPos(v.cs); v.wp = TransformObjectToWorld(a.pos.xyz); return v; }
            half4 frag(V v) : SV_Target
            {
                float2 uv = v.sp.xy / v.sp.w;
                uv.x = 1.0 - uv.x;   // the reflection camera is right-handed at the mirrored pose: its image is flipped across the vertical axis
                half3 r = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, uv).rgb;
                half3 refl = r * _Tint.rgb * _Strength * .92 + half3(.07, .075, .08);   // silvering is never perfect: a faint grey veil keeps the glass from reading black
                half3 c = lerp(_Fallback.rgb, refl, _HasReflection);
                float d = (v.wp.x * .8 + v.wp.y * .6);
                c += .09 * saturate(1.0 - abs(frac(d * 2.2) - .5) * 9.0);   // soft diagonal sheen band
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
