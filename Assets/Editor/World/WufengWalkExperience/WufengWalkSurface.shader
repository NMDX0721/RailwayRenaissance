Shader "RailwayRenaissance/Editor/Wufeng Walk Surface"
{
    Properties
    {
        _Colour("Stone or asphalt base", Color)=(.5,.5,.5,1)
        [HideInInspector] _SurfaceMode("Stone / asphalt / roof / coated metal", Float)=0
        [HideInInspector] _Frame("Alignment origin and right",Vector)=(0,0,1,0)
        [HideInInspector] _Chain("Along rail",Vector)=(0,-1,0,0)
        [HideInInspector] _LampLevel("Original eave light gains",Vector)=(0,0,0,0)
        [HideInInspector] _PhysicalDrain("Surveyed downslope", Float)=0
        [HideInInspector] _BenchDeck("One native bench deck level", Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Name "ForwardLit"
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
            #include "Assets/Resources/Shaders/WufengLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _SurfaceMode;
                float4 _Frame,_Chain;
                half4 _LampLevel;
                half _PhysicalDrain;
                float _BenchDeck;
            CBUFFER_END
            float _AnimeStationDay;
            struct Attr {float4 pos:POSITION; float3 normal:NORMAL;};
            struct Vary
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float4 shadow:TEXCOORD2;
                half fog:TEXCOORD3;
            };
            Vary Vert(Attr a)
            {
                Vary v;
                VertexPositionInputs position=GetVertexPositionInputs(a.pos.xyz);
                v.pos=position.positionCS;
                v.world=position.positionWS;
                v.normal=TransformObjectToWorldNormal(a.normal);
                v.shadow=GetShadowCoord(position);
                v.fog=ComputeFogFactor(position.positionCS.z);
                return v;
            }

            half Shelter(float s,float r)
            {
                // S=-30..-12, R=2.675..6.725 are the three existing roof spans,
                // not a camera-dependent screen overlay. Windblown rain can reach the eave.
                half cap=smoothstep(-30.4,-29.3,s)*(1.0h-smoothstep(-12.65,-11.6,s));
                return cap*smoothstep(2.67,3.34,r)*(1.0h-smoothstep(6.51,6.97,r));
            }

            half4 Frag(Vary i):SV_Target
            {
                float2 p=i.world.xz-_Frame.xy;
                float s=dot(p,_Chain.xy), r=dot(p,_Frame.zw);
                half3 n=normalize(i.normal);
                half top=smoothstep(.15h,.74h,n.y);
                float px=max(max(fwidth(s),fwidth(r)),.0007);
                half asphalt=(_SurfaceMode>.5h&&_SurfaceMode<1.5h)?1.0h:0.0h;
                bool bench=_SurfaceMode>4.5h;
                bool bamboo=bench && _SurfaceMode<5.5h;
                if (_SurfaceMode>3.5h && !bench)
                {
                    // Visible sources stay warm without pretending to be a second light.
                    // The lamp's own emitter decides whether this lens is on.
                    half gain=s<-24.0 ? _LampLevel.x : s<-18.0 ? _LampLevel.y : _LampLevel.z;
                    half3 fixture=_Colour.rgb * (half3(.24h,.25h,.27h)+
                        half3(.89h,.66h,.38h)*gain);
                    return half4(MixFog(fixture,i.fog),1.0h);
                }
                float grainScale=lerp(16.,13.,asphalt);
                half grains=(WufengNoise(float2(s,r)*grainScale+12.)-.5h)*saturate(1.25h-2.5h*px*grainScale);
                half pores=(WufengNoise(p*4.9+4.6)-.5h)*saturate(1.15h-6.6h*px);
                half patches=smoothstep(.28h,.77h,WufengNoise(p*.75+19.7));
                half cover=(_SurfaceMode<.5h?1.0h:0.0h)*Shelter(s,r)*top;
                half3 stone=_Colour.rgb*(.92h+patches*.19h+grains*.19h+pores*.14h);
                half oldTire=0;
                half touch=0;
                half drain=0;
                if(bench)
                {
                    float u=s+20.0;
                    float vLocal=r-5.2;
                    float h=i.world.y-_BenchDeck;
                    float mw=saturate(max(fwidth(u),max(fwidth(h),fwidth(vLocal)))*132.0);
                    if(bamboo)
                    {
                        // Seven measured slats, with different tone and grain domains.
                        // Fibre runs along the boards, not vertically over the whole bench.
                        bool sit=h<.505;
                        float across=sit?vLocal:h-.51;
                        float blade=sit?floor((vLocal+.236)/.11):4.+floor((h-.54)/.13);
                        float wander=WufengNoise(float2(u*.96,blade*2.5+6.3))-.5;
                        float2 fineBoard=float2(u*4.8+blade*.418,across*122.6+wander*4.5+blade*27.52);
                        half fiber=(WufengNoise(fineBoard)-.5h)*(1.0h-mw);
                        half ribbon=WufengNoise(float2(u*2.15+blade*2.18,across*29.5+blade*.83));
                        half broad=WufengNoise(float2(u*.85+blade*.31,blade*8.4+vLocal*3.3));
                        half ends=smoothstep(.746h,.869h,abs(u));
                        half contact=1.0h-smoothstep(.19h,.57h,abs(u-.053));
                        half front=1.0h-smoothstep(.038h,.235h,abs(vLocal+.083));
                        float polishedTop=sit?saturate(n.y*.92+.08):saturate(dot(n,-half3(_Frame.z,0,_Frame.w)));
                        touch=contact*(sit?(.44h+.56h*front):(.22h+.28h*broad))*polishedTop*(.61h+.39h*ribbon);
                        half3 raw=_Colour.rgb*(.70h+broad*.34h+ribbon*.14h+fiber*.30h);
                        half3 warm=half3(.648h,.505h,.320h);
                        stone=lerp(raw,warm,touch*.35h)*(1.0h-ends*.17h);
                        if(sit && blade>1.5 && blade<2.5)stone*=half3(.951h,.971h,1.025h);
                        cover=Shelter(s,r)*.77h;
                    }
                    else
                    {
                        // Coat loss stays at hardening around the grips and the six feet.
                        // Noon doesn't turn the zinc or cast green brackets into plastic.
                        half foot=1.0h-smoothstep(.03h,.136h,h);
                        half arm=smoothstep(.44h,.56h,h)*(1.0h-smoothstep(.61h,.72h,h));
                        half spots=smoothstep(.64h,.94h,WufengNoise(float2(u*23.7+h*9.7,vLocal*31.4-h*36.8)));
                        half scald=spots*(1.0h-mw)*saturate(foot*.84h+arm*.53h);
                        stone= _Colour.rgb*(.83h+patches*.20h+pores*.11h);
                        if (_SurfaceMode<6.5h)
                            stone=lerp(stone,half3(.315h,.247h,.169h),scald*.73h);
                        else
                            stone*=.84h+.22h*WufengNoise(float2(u*8.7,vLocal*22.4+h*18.3));
                        touch=arm*.39h*(1.0h-foot);
                        cover=Shelter(s,r)*.79h;
                    }
                }
                else if (asphalt > .5h)
                {
                    // Tyre-polished lanes on the *road*, not the railway. Both wheel paths
                    // and fading repairs follow traffic direction across the original slab.
                    float x=s-185.;
                    float wiggle=WufengNoise(float2(r*.17,x*.43)+5.)*.11;
                    float wheelPair=min(abs(abs(x+wiggle)-.61),abs(abs(x+wiggle)-1.87));
                    oldTire=(1.0h-smoothstep(.10,.37+px,wheelPair))*top*(.6h+patches*.4h);
                    float crackX=x-1.40- .16*(WufengNoise(float2(r*1.86,x*.19)+61.)-.5);
                    half repair=(1.0h-smoothstep(.009,.037+px,abs(crackX)))*top;
                    repair*=smoothstep(.48h,.69h,WufengNoise(float2(.13,r*1.38)+41.));
                    stone*=1.0h-oldTire*.11h-repair*.32h;
                }
                else if(_SurfaceMode < .5h)
                {
                    half siding=smoothstep(6.64,7.13,r);
                    half edgeWet=(1.0h-smoothstep(.07,.38,abs(r-2.70)))*
                        smoothstep(-30.6,-29.0,s)*(1.0h-smoothstep(-12.5,-11.1,s));
                    // Narrow charred-looking salt marks do not fit an inland station:
                    // doorway dust and old mortar only at sheltered feet and the wet edge.
                    stone*=1.0h-(.055h+patches*.045h)*siding*top-
                                edgeWet*saturate(_WufengWetness)*.07h*top;
                    // A short flush course from the real outlet towards the grate.
                    // The painted band never reaches the walking strip or tactile edge.
                    if(_PhysicalDrain>.5h && abs(s+21.0)<.49 && r>6.34 && r<6.98)
                    {
                        float meander = (WufengNoise(float2(13.6,r*7.30))-.5)*.086;
                        float spread=lerp(.080,.164,smoothstep(6.41,6.75,r));
                        half stream=(1.0h-smoothstep(.023,spread+px,abs(s+21.+meander)));
                        half run=smoothstep(6.38,6.50,r)*(1.0h-smoothstep(6.76,6.95,r));
                        drain=stream*run*top*(.68h+.32h*patches)*saturate(_WufengWetness*1.74h);
                        stone*=1.0h-drain*.38h; // moist aggregate, not a painted black sticker
                        cover*=1.0h-drain*.47h;
                    }
                }

                if (_SurfaceMode>1.5h && _SurfaceMode<2.5h)
                {
                    // No alternating tile checker on the underside. Coarse overlap
                    // joins are readable on top only. purlins and rafters are existing meshes.
                    half seam=(1.0h-smoothstep(.027,.092+px,abs(frac((s+.73)*.73)-.5)))*top;
                    stone*=lerp(.88h,1.05h,top)*(1.0h-seam*.16h);
                    stone*=.93h+.13h*WufengNoise(float2(s*.26,r*.80)+16.4);
                }
                else if (_SurfaceMode>2.5h && !bench)
                {
                    // Very sparse enamel chips and soft vertical stains, never on sign type.
                    half stain=WufengNoise(float2((s+r*.43)*11.7,i.world.y*.37)+79.5);
                    half scuff=smoothstep(.68h,.91h,WufengNoise(float2((s-r)*16.3,i.world.y*5.6)))
                        *saturate(1.0h-px*28.0h);
                    stone=lerp(stone*(.84h+.27h*stain),half3(.291h,.255h,.205h),scuff*.32h);
                }

                half wet,snow;
                half3 before=stone;
                WufengApplyWeatherSurface(stone,i.world,n,1.0h-cover*.94h,wet,snow);
                // Reuse the ordinary outdoor snow response but dry sheltered patches.
                stone=lerp(stone,before,saturate(max(cover*.84h,(_SurfaceMode>1.5h?(.91h*(1.0h-top)):0.0h))*(1.0h-snow)));
                wet*=lerp(1.0h,.14h,cover)*(_SurfaceMode>1.5h ? lerp(.08h,.82h,top) : 1.0h);
                wet=saturate(wet+drain*.22h);
                if(bench) wet*=.42h;

                Light sun=GetMainLight(i.shadow);
                half lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation*WufengCloudShade(i.world))*
                    WufengSunOn(sun.color);
                half day=saturate(WufengDay(_AnimeStationDay));
                half3 diffuse=lerp(SampleSH(n)*half3(.83,.92,1.04)*.80h,
                    WufengDayLight(lit,n,sun.color),day);
                diffuse*=1.0h-cover*lerp(.14h,.23h,day);
                half3 v=normalize(_WorldSpaceCameraPos-i.world);
                half3 local=0;
                half3 glint=0;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        half3 flux=lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation;
                        local+=flux*saturate(dot(n,lamp.direction)*.9h+.1h)*.69h;
                        half h=saturate(dot(n,normalize(v+lamp.direction)));
                        glint+=flux*pow(h,lerp(17.0h,31.0h,oldTire))*wet*.024h*top;
                    LIGHT_LOOP_END
                #endif
                half split=lerp(.17h,.24h,oldTire);
                half3 sunReflect=sun.color*pow(saturate(dot(n,normalize(v+sun.direction))),22.0h)*
                    wet*lit*split*.28h*top;
                if (_SurfaceMode < .5h && cover > .001h)
                {
                    // Narrow, diffuse floor bounce (not GI). Soft falloff follows the
                    // surveyed roof and the three existing lamp footprints.
                    half3 ds=(s-float3(-27.,-21.,-15.))*.42;
                    half cross=(r-3.99)*.64;
                    half3 pools=exp2(-2.12h*(ds*ds+cross*cross));
                    half wash=saturate(dot(pools,_LampLevel.xyz))*cover;
                    local+=half3(.86h,.62h,.38h)*wash*.63h;
                }
                half rim=(_SurfaceMode>2.5h && !bench ? pow(1.0h-saturate(dot(n,v)),4.0h)*.025h : 0);
                // Dry contact luster is related to touched faces, not wet varnish.
                // It is intentionally subordinate to the diffuse read.
                half anisSpec=pow(saturate(dot(n,normalize(v+sun.direction))),19.0h);
                if(bench) sunReflect+=sun.color*lit*anisSpec*touch*(bamboo?.025h:.021h);
                half3 colour=stone*(diffuse+local)+sunReflect+glint+rim*SampleSH(n);
                colour=WufengAir(colour,distance(_WorldSpaceCameraPos,i.world),unity_FogColor.rgb,day);
                return half4(lerp(MixFog(colour,i.fog),colour,day*.75h),1.0h);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
