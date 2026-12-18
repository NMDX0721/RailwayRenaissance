// Only installed on temporary Wufeng pedestrian render slots.
// Keeping the original lane atlas preserves the exact joint and drain placement.
Shader "RailwayRenaissance/World/Wufeng Mapped Ground Finish"
{
    Properties
    {
        _JointMap("Existing route flagstone and drain",2D)="white"{}
        [HideInInspector]_StoneMode("0 existing deck, 1 station street, 2 physical pavers",Float)=0
        [HideInInspector]_SetVar("Original paver variation",Float)=1
        [HideInInspector]_Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengSoil.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _StoneMode,_SetVar;
            CBUFFER_END
            float _AnimeStationDay;
            TEXTURE2D(_JointMap); SAMPLER(sampler_JointMap);

            struct Attr {float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0;};
            struct Vary
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float4 shadow:TEXCOORD3;
                half fog:TEXCOORD4;
            };
            Vary Vert(Attr a)
            {
                Vary v;
                VertexPositionInputs pp=GetVertexPositionInputs(a.pos.xyz);
                v.pos=pp.positionCS;
                v.world=pp.positionWS;
                v.n=TransformObjectToWorldNormal(a.normal);
                v.uv=a.uv;
                v.shadow=GetShadowCoord(pp);
                v.fog=ComputeFogFactor(pp.positionCS.z);
                return v;
            }
            half Resolved(float px,float rate){return saturate(1.7h-px*rate*2.1h);}

            half4 Frag(Vary i):SV_Target
            {
                float2 p=i.world.xz;
                half3 n=normalize(i.n);
                float px=max(max(fwidth(p.x),fwidth(p.y)),.00055);
                const half3 luma=half3(.2126,.7152,.0722);
                half top=smoothstep(.18h,.83h,n.y);
                float faceSalt=WufengWindNoise(p*1.54+31.8);
                half aggregate=(WufengWindNoise(p*12.0+27.0)-.5h)*.15h*Resolved(px,12.0)
                              +(WufengWindNoise(p*31.0+17.2)-.5h)*.10h*Resolved(px,31.0);
                half brush=WufengSoft(p*.47+5.5,.56,.12)*.52+
                           WufengSoft(p*1.47+9.2,.55,.14)*.48;
                half sunDust=WufengSoft(p*float2(1.15,2.75)+17.4,.56,.16)*top;
                half3 stone=lerp(half3(.365,.382,.393),half3(.50,.512,.503),brush);
                half cover=0;
                half cut=0;
                if(_StoneMode<.5h)
                {
                    half old=dot(SAMPLE_TEXTURE2D(_JointMap,sampler_JointMap,i.uv).rgb,luma);
                    // Retain exact authored drainage and joints, compress the near-white tiles.
                    half shine=smoothstep(.13h,.54h,old);
                    // Pick up the atlas's real recessed joint and drain pixels even
                    // where stone-face brightness has been compressed.
                    float offset=.0036;
                    half ax=dot(SAMPLE_TEXTURE2D(_JointMap,sampler_JointMap,i.uv+float2(offset,0)).rgb,luma);
                    half bx=dot(SAMPLE_TEXTURE2D(_JointMap,sampler_JointMap,i.uv-float2(offset,0)).rgb,luma);
                    half ay=dot(SAMPLE_TEXTURE2D(_JointMap,sampler_JointMap,i.uv+float2(0,offset)).rgb,luma);
                    half by=dot(SAMPLE_TEXTURE2D(_JointMap,sampler_JointMap,i.uv-float2(0,offset)).rgb,luma);
                    half recess=smoothstep(.012h,.14h,max(max(ax,bx),max(ay,by))-old);
                    stone=lerp(stone*.67h,stone*1.22h,shine)*(1.0h-recess*.29h);
                    cut=(1.0h-smoothstep(.128h,.230h,old))*top;
                    half atEdge=smoothstep(.075h,.114h,abs(i.uv.x-.5));
                    cover=atEdge*WufengSoft(p*.77+12.0,.63,.13)*top;
                    sunDust*=1.0h-atEdge*.46h;
                }
                else if(_StoneMode<1.5h)
                {
                    // Thin joints in old slabs for faces previously covered with a solid tint.
                    // Real expansion trims, rails, walls and stair steps keep their original geometry.
                    float2 s=p/float2(.57,.79);
                    float row=floor(s.x);
                    s.y+=frac(row*.5)*.5;
                    float2 b=frac(s);
                    float2 edge=min(b,1.0-b)*float2(.57,.79);
                    float dye=(faceSalt-.5)*.011;
                    cut=(1.0h-smoothstep(.007h+max(dye,0.0),.019h+px,min(edge.x,edge.y)))*top;
                    float cell=WufengWindHash(floor(s)+41.0);
                    stone*=.87h+.21h*cell+_SetVar*.035h;
                    cover=cut*WufengSoft(p*1.7+36.0,.61,.14)*.58h;
                }
                else
                {
                    // Each of these is already a physical 42 cm platform slab.
                    // No second grid painted over its modeled joints.
                    stone*=.87h+_SetVar*.070h;
                    stone*=lerp(.81h,1.0h,top);
                    cover=WufengSoft(p*1.9+36.0,.74,.14)*.26h*top;
                }

                half contactDirt=WufengSoft(p*.81+11.1,.63,.13);
                half dust=top*(.032h+sunDust*.12h+contactDirt*.12h);
                half3 dirt=WufengSoil(p,Resolved(px,1.8))*.78h;
                stone=lerp(stone,dirt,dust);
                stone=lerp(stone,half3(.27,.295,.165)*(.75h+.43h*faceSalt),cover*.58h);
                stone*=1.0h-cut*.16h+aggregate;
                half wet,snow;WufengApplyWeatherSurface(stone,i.world,n,.93h,wet,snow);

                Light sun=GetMainLight(i.shadow);
                half lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation*WufengCloudShade(i.world))*WufengSunOn(sun.color);
                half day=saturate(WufengDay(_AnimeStationDay));
                half3 sky=lerp(SampleSH(n),half3(.50,.72,1.05)*(.82h+.18h*n.y),day);
                half3 lower=sky*(.66h-.30h*lit)+sun.color*half3(1.12,1.00,.80)*1.10h*lit*.52h;
                half3 daylight=lerp(lower,WufengDayLight(lit,n,sun.color),day);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lantern=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        daylight+=lantern.color*lantern.distanceAttenuation*lantern.shadowAttenuation
                             *saturate(dot(n,lantern.direction)*.89h+.11h)*.68h;
                    LIGHT_LOOP_END
                #endif
                half3 color=stone*daylight;
                half3 h=normalize(normalize(_WorldSpaceCameraPos-i.world)+sun.direction);
                color+=sun.color*pow(saturate(dot(n,h)),27.0h)*wet*.041h*lit*day*(1.0h-snow);
                color=WufengAir(color,distance(_WorldSpaceCameraPos,i.world),unity_FogColor.rgb,day);
                return half4(lerp(MixFog(color,i.fog),color,day*.75h),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
