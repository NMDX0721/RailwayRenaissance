Shader "RailwayRenaissance/XingningLips"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(float3 positionOS:POSITION, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 p = i.uv;
                float x = p.x*2-1;
                float edge = min(min(p.y,1-p.y),.5-abs(p.x-.5));
                float tongue = 1-smoothstep(.50,.60,length(float2(x*.59,p.y-.09)));
                half3 cavity = lerp(half3(.5,.212,.193),half3(.9,.545,.5),tongue);
                float teeth = smoothstep(.8,.86,p.y-.045*x*x)*(1-smoothstep(.62,.77,abs(x)));
                teeth *= 1-smoothstep(.06,.14,fwidth(p.y));
                cavity = lerp(cavity,half3(.99,.902,.826),teeth);
                // Fade interior details as the same surface closes to a hairline.
                float visible = 1-smoothstep(.17,.45,fwidth(p.y));
                half3 rgb = lerp(half3(.45,.232,.212),cavity,visible*smoothstep(.028,.097,edge));
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = SRGBToLinear(rgb);
                #endif
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
