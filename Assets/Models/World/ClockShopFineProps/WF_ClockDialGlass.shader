Shader "Railway/Wufeng/ClockDialGlass"
{
    Properties
    {
        _Tint ("Weak glass tone", Color) = (.9, .92, .9, 1)
        _Thick ("Maximum transmission disturbance", Range(0,0.3)) = .04
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            Blend One OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Thick;
            CBUFFER_END
            struct Attr{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
            struct Out {float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
            Out Vert(Attr i)
            {
                Out o;o.w=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(i.n);o.uv=i.uv;return o;
            }
            half4 Frag(Out i):SV_Target
            {
                half3 v=normalize(_WorldSpaceCameraPos-i.w);
                half3 n=normalize(i.n);
                half grazing=pow(1-saturate(dot(n,v)),2.9h);
                // Reflection of the warm upper room opening, weak enough to read numerals and fingers below.
                half shineWeight=exp(-14*abs(i.uv.x+.34*i.uv.y+.06+v.x*.13))*
                          smoothstep(-.065,.32,i.uv.y);
                half a=clamp(.010h+_Thick*(.34h+.87h*grazing)+.043h*shineWeight,.010h,.18h);
                half3 c=lerp(_Tint.rgb,half3(1,.88,.61),.32h*shineWeight);
                return half4(c*a,a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

