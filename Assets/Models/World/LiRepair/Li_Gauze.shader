// Stable, filtered netting. The two fabric axes come from Blender parameters,
// not screen pixels: it won't turn into glitter when the player walks.
Shader "RailwayRenaissance/World/LiRepairGauze"
{
    Properties
    {
        _GauzeOpacity ("Fabric opacity", Range(0,0.55)) = 0.404
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass
        {
            Name "Woven gauze"
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _GauzeOpacity;
            CBUFFER_END
            struct App
            {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float4 colour : COLOR;
                float2 uv : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
            };
            struct Stage
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 plotPos : TEXCOORD3;
                half3 col : COLOR;
                half fog : TEXCOORD4;
            };
            Stage vert(App i)
            {
                Stage o;
                o.ws=TransformObjectToWorld(i.pos.xyz);
                o.cs=TransformWorldToHClip(o.ws);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.uv=i.uv;
                o.plotPos=float3(i.localXZ.x,o.ws.y-TransformObjectToWorld(float3(0,0,0)).y,i.localXZ.y);
                o.col=i.colour.rgb*i.colour.rgb;
                o.fog=ComputeFogFactor(o.cs.z);
                return o;
            }
            // Average the strandCover coverage once the weave is smaller than one pixel.
            float filteredThread(float u)
            {
                float px=max(.008,fwidth(u));
                float band=abs(frac(u+.5)-.5);
                float edge=max(.009,.488*px);
                float coverage=1-smoothstep(.11-edge,.11+edge,band);
                return lerp(coverage,.221,smoothstep(.56,1.02,px));
            }
            half4 frag(Stage i):SV_Target
            {
                float2 uv=i.uv-float2(20,0);
                float a=filteredThread(227*uv.x+.52*sin(uv.y*40.));
                float b=filteredThread(313*uv.y+.44*sin(uv.x*31.));
                float warp=.91+.091*sin(uv.x*31.4+2.7*uv.y);
                float strandCover=max(a,b);
                float seam=i.uv.x<19 ? 1 : 0;
                float olive=WufengNoise(i.plotPos.xz*5.3)*.13+.87;
                float3 N=normalize(i.normal);
                float3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                float graze=1-saturate(abs(dot(N,view)));
                float day=WufengDay(1);
                float3 p=i.plotPos-float3(-5.38,.976,6.727);
                float lamp=saturate(.815/(.61+dot(p,p)));
                float3 roomColor=lerp(float3(.516,.507,.545)*day,float3(1.31,.984,.682),lamp);
                half3 color=i.col*roomColor*(.899+.123*strandCover)*olive;
                float alpha=lerp(_GauzeOpacity*(.49+.88*strandCover)*warp*(.79+.43*graze),.82,seam);
                return half4(MixFog(WufengAir(color,distance(_WorldSpaceCameraPos,i.ws),unity_FogColor.rgb,day),i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
