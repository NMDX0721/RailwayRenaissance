// Local mesh-only ground at the mapped Wufeng homes. Uses the existing landscape
// palettes, weather, cloud shadows and sun; never writes terrain or lighting.
Shader "RailwayRenaissance/World/Wufeng Home Ground Fit"
{
    Properties
    {
        [HideInInspector] _IsXiulan("Railway staff home", Float)=0
        [HideInInspector] _IsBank("Earth bank", Float)=0
        [HideInInspector] _FineGround("Contact scale finish", Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Geometry-20" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengSoil.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _IsBank, _IsXiulan, _FineGround;
            CBUFFER_END
            float _AnimeStationDay;
            TEXTURE2D(_WufengEcoMap); SAMPLER(sampler_WufengEcoMap);
            TEXTURE2D(_WufengContactMap); SAMPLER(sampler_WufengContactMap);
            float4 _WufengEcoRect;
            float _WufengEcoOn, _WufengContactScale;

            struct Attr
            {
                float4 pos:POSITION;
                float3 normal:NORMAL;
                float2 route:TEXCOORD0;
                half4 make:COLOR;   // compacted ground, natural cover, drainage, exposed fill
            };
            struct Vary
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 route:TEXCOORD2;
                half4 make:TEXCOORD3;
                float4 shadow:TEXCOORD4;
                half fog:TEXCOORD5;
            };
            Vary Vert(Attr a)
            {
                Vary v;
                VertexPositionInputs pp=GetVertexPositionInputs(a.pos.xyz);
                v.pos=pp.positionCS;
                v.world=pp.positionWS;
                v.n=TransformObjectToWorldNormal(a.normal);
                v.route=a.route;
                v.make=a.make;
                v.shadow=GetShadowCoord(pp);
                v.fog=ComputeFogFactor(pp.positionCS.z);
                return v;
            }

            half Resolved(float px,float hz) { return saturate(1.7-px*hz*2.2); }
            float Grain(float2 p,float px)
            {
                return (WufengWindNoise(p*16.0+13.0)-0.5)*Resolved(px,16.0)*0.1
                     +(WufengWindNoise(p*31.0+19.0)-0.5)*Resolved(px,31.0)*0.09;
            }

            // Angular scattered grains instead of a repeated image of grey masonry.
            half Stone(float2 q,float density,float size,float px,out half rand,out half face)
            {
                float2 k=floor(q),f=frac(q);
                rand=WufengWindHash(k+21.7);
                float2 ctr=0.28+0.44*float2(WufengWindHash(k+2.1),WufengWindHash(k+91.3));
                float2 d=f-ctr;
                float rot=(WufengWindHash(k+57.1)-0.5)*1.4;
                d=float2(d.x+d.y*rot,d.y-d.x*rot);
                float a=abs(d.x),b=abs(d.y);
                float shape=max(a,max(b*1.36,a*.62+b*.82))*(0.85+0.30*WufengWindNoise(d*7.5+k*.71));
                float rad=size*(0.58+0.42*WufengWindHash(k+15.3));
                face=0.74+0.34*saturate(d.y/max(rad,0.005)*0.6+0.6);
                return (1.0h-smoothstep(rad-px,rad+px,shape))*step(rand,density);
            }

            // Irregular hand-set threshold flag. Three quarter-metre-scale shapes,
            // not a new walkway, physics step, raised paver or extra mesh.
            half OldFlag(float2 d,float2 span,float seed,float px,out half edge)
            {
                d+=float2(d.y*.14,-d.x*.14)*seed;
                float2 a=abs(d/span);
                float c=max(a.x,max(a.y,(a.x+a.y)*.64));
                c+=(WufengWindNoise(d*13.1+seed*41.0)-.5)*.15;
                float fade=max(px*3.0,.036);
                edge=1.0h-smoothstep(1.0h,1.36h+fade,(half)c);
                return 1.0h-smoothstep(0.89h,1.01h+fade,(half)c);
            }

            half4 Frag(Vary i):SV_Target
            {
                float3 wp=i.world;
                float2 p=wp.xz;
                half3 n=normalize(i.n);
                float px=max(max(fwidth(p.x),fwidth(p.y)),0.00065);
                float dist=distance(_WorldSpaceCameraPos,wp);
                half3 soil=WufengSoil(p,Resolved(px,1.8));
                float2 warp=float2(WufengWindNoise(p/11.0+5.0),WufengWindNoise(p/11.0+71.0))-0.5;

                // Same ecological palette and actual ground map as the surroundings.
                half3 eco=_WufengEcoOn>0.5 ? SAMPLE_TEXTURE2D(_WufengEcoMap,sampler_WufengEcoMap,
                    (p+warp*10.0-_WufengEcoRect.xy)*_WufengEcoRect.zw).rgb:half3(.5,.5,0.0);
                half3 contact=_WufengEcoOn>0.5 ? SAMPLE_TEXTURE2D(_WufengContactMap,sampler_WufengContactMap,
                    (p+warp*.22)*_WufengContactScale).rgb:half3(0,0,0);
                half damp=smoothstep(0.38h,0.80h,eco.g+(WufengWindNoise(p/6.5+9.0)-.5h)*.35h);
                half dry=1.0h-smoothstep(.20h,.52h,eco.g+(WufengWindNoise(p/9.5+33.0)-.5h)*.35h);
                half open=Resolved(px,2.4);
                half meso=WufengSoft(p/3.7+41.0,.55,.14);
                soil*=lerp(1.0h,lerp(.89h,1.1h,meso),.84h);
                soil*=lerp(half3(1,1,1),half3(.88,.86,.83),damp);
                soil=lerp(soil,soil*half3(1.16,1.12,1.04),dry);
                half broad=WufengWindNoise(p/23.0+11.0)*.55+WufengWindNoise(p/7.3+29.0)*.45;
                half clump=lerp(.5h,WufengWindNoise(p/1.7+5.0),open);
                half tuft=lerp(.5h,WufengWindNoise(p*2.7+17.0),Resolved(px,2.7));
                half hue=smoothstep(.30h,.70h,WufengWindNoise(p/13.0+53.0)*.6+WufengWindNoise(p/3.1+2.0)*.4);
                half3 lush=lerp(half3(.20,.37,.12),half3(.38,.55,.13),hue);
                half3 straw=lerp(half3(.31,.36,.095),half3(.43,.45,.125),hue);
                half3 green=lerp(lush,straw,dry)*half3(1.30,1.24,2.55)*(.93h+.14h*tuft);
                green*=lerp(half3(1,1,1),half3(.84,.94,.92),damp);
                half rag=WufengSoft(p*.64+warp*3.7+6.1,.49,.15)*.72+
                         WufengSoft(p*2.75+7.8,.57,.15)*.28;
                half density=(eco.r-.5h)*1.35h+.54h+(broad-.5h)*.9h+(clump-.5h)*.8h-eco.b*.24h;
                half wash=i.make.z*WufengSoft(p*float2(.72,1.7)+31.6,.47,.15); // interrupted soil moisture at shoulders
                half worn=i.make.r;
                half turf=saturate((i.make.g+(rag-.5h)*.20h)*smoothstep(.08h,.86h,density));
                half3 clay=lerp(soil,soil*half3(1.10,.94,.79),lerp(.51h,.25h,_IsXiulan));
                clay=lerp(clay,half3(.48,.335,.223),worn*lerp(.34h,.24h,_IsXiulan));
                clay=lerp(clay,soil*.92h,i.make.a*.24h);
                clay=lerp(clay,green,turf*(.64h+.26h*tuft));
                clay*=1.0h+Grain(p,px);
                half rnd,tone;
                half pathFlag=1.0h-_IsBank;
                // The worn center is broken across the length: wheel paths at Old Li's,
                // a lesser single pedestrian passage for Xiulan rather than a double road.
                half t=i.route.y;
                half r=abs(i.route.x);
                half wheel=(r-.275h)*7.5h; half treadH=exp(-wheel*wheel);
                half foot=r*4.9h; half treadX=exp(-foot*foot);
                half tread=lerp(treadH,treadX,_IsXiulan)*pathFlag*
                          smoothstep(.15h,.70h,WufengWindNoise(float2(t*1.57,12.7)));
                clay=lerp(clay,soil*half3(.91,.80,.67),tread*.30h*(1.0h-turf));
                half grit=Stone(p*9.3,.13+worn*.23,.17,px*9.3+.014,rnd,tone)*Resolved(px,9.3);
                half3 grainColor=lerp(clay*.77h,half3(.49,.435,.376),smoothstep(.06h,.53h,rnd));
                clay=lerp(clay,grainColor*tone,grit*(1.0h-turf*.69h)*.60h);

                // Only a small burst of grey-set stones ties the older staff threshold to its
                // station landing; no solid strip of tiles or automatic suburban curbs.
                half nearSlab=(1.0h-smoothstep(.17h,1.88h,t))*pathFlag;
                half nearGate=smoothstep(6.43h,7.60h,t)*pathFlag;
                half paved=max(nearSlab*.74h,nearGate*.41h)*(1.0h-turf)*_IsXiulan;
                // Exposed lower bench has scattered shale rubble under thinner cover, never a grey sheet.
                half exposed=_IsBank*i.make.a*(1.0h-turf)*WufengSoft(p*1.4+9.3,.56,.15);
                float2 flakeUv=lerp(p*3.0,float2(i.route.y*3.35, wp.y*5.2+i.route.x*1.2),_IsBank);
                half chip=Stone(flakeUv,.17+max(exposed,paved)*.56,.31,px*4+.021,rnd,tone)*Resolved(px,4);
                half3 slate=lerp(half3(.295,.273,.233),half3(.49,.445,.376),rnd)*tone;
                clay=lerp(clay,slate,chip*(paved+exposed*lerp(.53h,.72h,_IsXiulan)));

                // Fallen petals/litter remain small and isolated under the preserved cherry trees.
                half litter=Stone(p*15.5,.055,.16,px*15.5+.02,rnd,tone)*Resolved(px,15.5)*
                    WufengSoft(p*1.31+41.5,.56,.14)*max(i.make.g,.22h);
                half3 leaves=lerp(half3(.41,.28,.15),half3(.68,.40,.38),_IsXiulan);
                clay=lerp(clay,leaves*tone,litter*lerp(.65h,1.0h,_IsXiulan));

                if(_FineGround>.5h)
                {
                    half3 redEarth=WufengSoil(p,Resolved(px,2.1))*half3(1.03h,.97h,.88h);
                    // The apron has walked-out patches and the grass edge eats into it,
                    // but no sharp graphic stripe down the shoulder.
                    half leach=WufengSoft(p*float2(.78,1.75)+16.4,.56,.16);
                    half dryShoulder=WufengSoft(p*2.5+11.2,.66,.15)*
                        smoothstep(.30h,.68h,i.make.g)*(1.0h-smoothstep(.75h,.97h,i.make.g));
                    half loose=saturate(i.make.g+(.34h*rag-.171h));
                    half lifting=loose*WufengSoft(p*4.9+38.0,.47,.18)*Resolved(px,3.9);
                    half cutBank=_IsBank*i.make.a*(1.0h-turf)*smoothstep(.17h,.42h,i.route.x);
                    half bankWater=WufengSoft(p*float2(.94,2.48)+54.0,.61,.16)*cutBank;
                    clay=lerp(clay,redEarth*half3(1.16h,1.10h,.99h),dryShoulder*.34h);
                    clay=lerp(clay,green*.92h,lifting*(.24h+.36h*i.make.g)*(1.0h-worn*.65h));
                    clay*=1.0h-.10h*bankWater;
                    half littleHoles=Stone(p*19.4,.24+worn*.15,.15,px*19.4+.017,rnd,tone)*Resolved(px,18.5);
                    clay=lerp(clay,clay*(.73h+.48h*rnd),littleHoles*.47h);

                    if(_IsXiulan<.5h)
                    {
                        // Traffic is most apparent where the utility tricycle rolls through the gate.
                        // Two used tracks, soft with scale and dirt, not giant cartoon tread stamps.
                        float offset=(WufengWindNoise(float2(t*.89,81.1))-.5)*.067;
                        half wheelBand=1.0h-smoothstep(.033h,.120h,abs(abs(i.route.x+offset)-.292h));
                        half reads=smoothstep(.1h,1.95h,t)*lerp(.48h,1.0h,smoothstep(14.0h,22.0h,t));
                        half broken=lerp(.42h,1.0h,WufengSoft(float2(t*1.83,r*1.8)+43.0,.52,.16));
                        half wheelWear=wheelBand*reads*broken*pathFlag*(1.0h-turf);
                        clay=lerp(clay,redEarth*half3(.71h,.69h,.64h),wheelWear*.47h);
                        clay=lerp(clay,redEarth*half3(.78h,.80h,.71h),wash*pathFlag*(.16h+.07h*leach));
                        // A lightly widened compacted crossing of footprints at the gate's center.
                        half footStudio=pathFlag*smoothstep(19.8h,23.7h,t)*(1.0h-smoothstep(.16h,.52h,r));
                        clay=lerp(clay,redEarth*half3(1.10h,1.00h,.89h),footStudio*leach*.24h);
                    }
                    else
                    {
                        // Intentionally few stones approaching the original orderly red-brick threshold.
                        // The oldest one off-center and misaligned, then dirt and cherry litter.
                        half e0,e1,e2;
                        float2 q=float2(i.route.x*.91h,t);
                        half f0=OldFlag(q-float2(-.021,7.51),float2(.293,.175),.64,px,e0);
                        half f1=OldFlag(q-float2(.061,7.026),float2(.245,.158),-.56,px,e1);
                        half f2=OldFlag(q-float2(-.084,6.58),float2(.207,.144),.85,px,e2);
                        half stoneWear=max(f0,max(f1,f2))*pathFlag;
                        half hold=max(e0,max(e1,e2))*pathFlag;
                        half3 flatSlate=lerp(half3(.302,.298,.256),half3(.477,.465,.404),leach);
                        flatSlate*=1.0h+Grain(p,px)*1.32h;
                        clay*=1.0h-hold*.21h;
                        clay=lerp(clay,flatSlate,stoneWear*.88h);
                        half pollen=WufengSoft(p*1.34+43.6,.64,.15)*(i.make.g*.77h+.18h)*pathFlag;
                        clay=lerp(clay,clay*half3(.92h,.76h,.64h),pollen*.30h);
                    }
                }
                half againstWall=_IsBank*(1.0h-smoothstep(.035h,.24h,i.route.x))*
                    lerp(.20h,.144h+WufengWindNoise(p*1.7+3.7)*.07h,_FineGround);
                clay*=1.0h-(wash*.13h+againstWall+contact.g*.16h);
                half wet,snow; WufengApplyWeatherSurface(clay,wp,n,.82h,wet,snow);

                Light sun=GetMainLight(i.shadow);
                sun.shadowAttenuation*=WufengCloudShade(wp);
                half day=saturate(WufengDay(_AnimeStationDay));
                half lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation)*WufengSunOn(sun.color);
                half3 fill=lerp(SampleSH(n),half3(.50,.72,1.05)*(.82h+.18h*n.y),day);
                half3 lower=clay*(fill*(.66h-.30h*lit)+sun.color*half3(1.12,1.00,.80)*1.10h*lit*.52h);
                half3 color=lerp(lower,clay*WufengDayLight(lit,n,sun.color),day);
                half3 h=normalize(normalize(_WorldSpaceCameraPos-wp)+sun.direction);
                color+=sun.color*pow(saturate(dot(n,h)),24.0h)*(wet*.042h+wash*.010h)*lit*day*(1.0h-snow);
                color=WufengAir(color,dist,unity_FogColor.rgb,day);
                return half4(lerp(MixFog(color,i.fog),color,day*.75h),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Universal Render Pipeline/Lit"
}
