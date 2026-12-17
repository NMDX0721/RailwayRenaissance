Shader "RailwayRenaissance/World/Wufeng Ginkgo Yard Ground"
{
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry-15" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengSoil.hlsl"
            float _AnimeStationDay;
            TEXTURE2D(_WufengEcoMap); SAMPLER(sampler_WufengEcoMap);
            float4 _WufengEcoRect;
            float _WufengEcoOn;
            struct Attr{float4 pos:POSITION; float3 n:NORMAL;float2 uv:TEXCOORD0;half4 paint:COLOR;};
            struct Vary{float4 pos:SV_POSITION; float3 world:TEXCOORD0;half3 n:TEXCOORD1;
                float2 loc:TEXCOORD2;half4 paint:TEXCOORD3;float4 shadow:TEXCOORD4;half fog:TEXCOORD5;};
            Vary Vert(Attr a)
            {
                VertexPositionInputs p=GetVertexPositionInputs(a.pos.xyz);
                Vary v;v.pos=p.positionCS;v.world=p.positionWS;v.n=TransformObjectToWorldNormal(a.n);
                v.loc=a.uv;v.paint=a.paint;v.shadow=GetShadowCoord(p);v.fog=ComputeFogFactor(p.positionCS.z);return v;
            }
            half Seen(float p,float n){return saturate(1.65-p*n*2.12);}
            half4 Frag(Vary i):SV_Target
            {
                float3 n=normalize(i.n);
                float2 w=i.world.xz;
                float2 g=i.loc;
                float px=max(max(fwidth(w.x),fwidth(w.y)),.00065);
                half3 clay=WufengSoil(w,Seen(px,1.7))*half3(1.06,1.0,.904);
                float2 warp=float2(WufengWindNoise(w/11.0+5.0),WufengWindNoise(w/11.0+71.0))-.5;
                half3 eco=_WufengEcoOn>0.5 ? SAMPLE_TEXTURE2D(_WufengEcoMap,sampler_WufengEcoMap,
                     (w+warp*10.0-_WufengEcoRect.xy)*_WufengEcoRect.zw).rgb:half3(.5,.5,0);
                half rag=WufengSoft(w*.63+9.8,.50,.14)*.63h+WufengSoft(w*2.83+2.7,.56,.16)*.37h;
                half trodden=i.paint.b*(.67h+.33h*WufengWindNoise(w*float2(2.4,1.2)+7.5));
                half dark=WufengSoft(w*float2(1.31,2.93)+27.6,.56,.13)*(i.paint.a+.22h);
                clay*=1.0h-dark*.12h;
                half3 sand=half3(.51,.376,.263);
                clay=lerp(clay,sand,trodden*.20h);
                half cover=saturate(i.paint.g+(rag-.5h)*.20h)*smoothstep(.16h,.8h,eco.r*.50h+rag*.58h);
                half3 green=lerp(half3(.30,.38,.17),half3(.38,.51,.22),WufengSoft(w*.78+11.6,.57,.16));
                clay=lerp(clay,green,cover*.85h);
                half roots=(1.0h-smoothstep(.12h,1.14h,length(g-float2(-3.55,.75))))*
                    WufengSoft(w*4.7+21.5,.48,.18);
                clay*=1.0h-roots*.23h;
                float2 face=g/float2(.63,.43);
                face.x+=frac(floor(face.y)*.5)*.5;
                float2 f=frac(face);
                float2 seam=min(f,1-f)*float2(.63,.43);
                half crop=smoothstep(.012h,.043h+px,min(seam.x,seam.y));
                half chip=WufengSoft(w*4.73+19.7,.54,.22);
                half need=i.paint.r*lerp(.66h,1.0h,rag)*(1.0h-cover*.58h);
                half patch=chip+need;
                half laid=crop*need*smoothstep(.48h,.84h,patch);
                half grain=WufengWindHash(floor(face)+36.8);
                half3 setStone=lerp(half3(.343,.348,.331),half3(.477,.481,.452),grain);
                clay*=1.0h-(1.0h-crop)*need*.12h;
                clay=lerp(clay,setStone,laid*.81h);
                clay*=(1.0h+(WufengWindNoise(w*17.9+53.6)-.5h)*.21h*Seen(px,18)
                        +(WufengWindNoise(w*31.6+34.5)-.5h)*.09h*Seen(px,31));
                half wet,snow;WufengApplyWeatherSurface(clay,i.world,n,.90h,wet,snow);
                Light sun=GetMainLight(i.shadow);
                half day=saturate(WufengDay(_AnimeStationDay));
                half lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation*WufengCloudShade(i.world))*WufengSunOn(sun.color);
                half3 night=lerp(SampleSH(n),half3(.50,.72,1.05)*(.82h+.18h*n.y),day);
                night=clay*(night*(.66h-.30h*lit)+sun.color*half3(1.12,1,.8)*.58h*lit);
                half3 color=lerp(night,clay*WufengDayLight(lit,n,sun.color),day);
                float3 halfway=normalize(normalize(_WorldSpaceCameraPos-i.world)+sun.direction);
                color+=sun.color*pow(saturate(dot(n,halfway)),24.0h)*wet*.038h*lit*day*(1.0h-snow);
                color=WufengAir(color,distance(_WorldSpaceCameraPos,i.world),unity_FogColor.rgb,day);
                return half4(lerp(MixFog(color,i.fog),color,day*.75h),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Universal Render Pipeline/Lit"
}
