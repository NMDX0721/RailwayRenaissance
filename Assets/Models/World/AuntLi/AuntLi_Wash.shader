// Portable terrace finish. UV0 encodes atlas coordinates or a material class.
// UV1 is measured from the lot, not the camera. Neither the scene sun nor
// the project's global weather/sky settings are changed by this material.
Shader "RailwayRenaissance/World/AuntLi"
{
    Properties
    {
        [MainTexture] _BaseMap ("Printed details + crochet", 2D) = "white" {}
        _RoomGain ("Room fill", Range(0.1,1.8)) = 1
        _LampGain ("Local bulbs", Range(0,1.5)) = 1
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _WFHomeContext ("Mapped site only", Vector) = (0,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Resources/Shaders/WufengLight.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _RoomGain, _LampGain, _Cull;
            float4 _WFHomeContext;
        CBUFFER_END
        struct App
        {
            float4 vertex: POSITION;
            float3 normal: NORMAL;
            float2 uv: TEXCOORD0;
            float2 localXZ: TEXCOORD1;
            float4 col: COLOR;
        };
        struct Frag
        {
            float4 pos: SV_POSITION;
            float3 ws: TEXCOORD0;
            float3 n: TEXCOORD1;
            float3 p: TEXCOORD2;
            float2 uv: TEXCOORD3;
            half fog: TEXCOORD4;
            half4 tint: COLOR;
        };
        Frag Vs(App v)
        {
            Frag o;
            o.ws=TransformObjectToWorld(v.vertex.xyz);
            o.pos=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(v.normal);
            o.p=float3(v.localXZ.x,o.ws.y-TransformObjectToWorld(float3(0,0,0)).y,v.localXZ.y);
            o.uv=v.uv;
            o.tint=half4(lerp(v.col.rgb,SRGBToLinear(v.col.rgb),.607),v.col.a);
            o.fog=ComputeFogFactor(o.pos.z);
            return o;
        }
        half4 printed(float2 uv)
        {
            half4 sample0=half4(1,1,1,1);
            if(uv.x<1.01)
            {
                sample0=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
                clip(sample0.a-.392);
            }
            return sample0;
        }
        ENDHLSL
        Pass
        {
            Name "Terrace"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vs
            #pragma fragment Ps
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            float3 brick(float2 b, float3 a, float mottling, bool paving)
            {
                float2 q=b/(paving?float2(.244,.124):float2(.271,.101));
                q+=.018*(mottling-.5);
                q.x+=.5*frac(floor(q.y)*.5)*2.;
                float2 id=floor(q);
                float seed=WufengHash(id+23.7);
                float2 edge=(.5-abs(frac(q)-.5))*float2(2.0,1.);
                float norm=min(edge.x,edge.y);
                float k=max(.007,.35*max(fwidth(q.x),fwidth(q.y)));
                float joint=1-smoothstep(.036-k,.036+k,norm-.009*(seed-.5));
                float bevel=smoothstep(.038-k,.064+k,norm)*(1-smoothstep(.068,.108+k,norm));
                float top=frac(q.y)>.5?1.0:-1.0;
                a*=.803+.231*seed+.163*mottling;
                // An occasional broken fired edge, not a thick uniform black outline.
                float damage=smoothstep(.69,.94,WufengHash(id+101.64))*
                    smoothstep(.55,.82,WufengNoise(b*31.0+8.12))*(1-smoothstep(.057,.142,norm));
                a=lerp(a,a*float3(.69,.65,.62),damage*.67);
                a*=lerp(float3(.958,.93,.92),float3(1.018,1.081,.986),WufengHash(id+9.36));
                float fade=1-smoothstep(.38,1.09,k);
                return lerp(a,lerp(a*(1+.145*bevel*top),paving?float3(.299,.193,.14):float3(.551,.353,.249),joint*.829),fade);
            }
            float2 vecBias(float z) { return float2(.213*z, 10.4+.157*z); }
            float pulse(float3 p,float3 at,float energy)
            {
                float3 d=p-at;
                return energy/(.408+dot(d,d));
            }
            // Dappled light is local to each actual opening and falls off on the far walls.
            float grille(float2 pos,float2 ext,float2 cells)
            {
                float2 uv=pos/ext+.5;
                float2 a=min(uv,1-uv);
                float frame=smoothstep(-.009,.008,min(a.x,a.y));
                float2 v=abs(frac(uv*cells)-.5);
                float width=max(.009,fwidth(max(v.x,v.y)));
                return frame*(1-smoothstep(.442-width,.494+width,max(v.x,v.y)));
            }
            float casement(float2 b,float2 s)
            {
                float2 u=b/s;
                float seam=min(abs(u.x),min(abs(u.x-.242),abs(u.x+.242)));
                float crossSeam=min(abs(b.y+.025),abs(b.y-s.y*.237));
                float gate=smoothstep(.014,.028,seam)*smoothstep(.016,.031,crossSeam);
                return gate*(1-smoothstep(.459,.506,max(abs(u.x),abs(u.y))));
            }
            half4 Ps(Frag i):SV_Target
            {
                float3 V=GetWorldSpaceNormalizeViewDir(i.ws);
                float3 n=SafeNormalize(i.n);
                n*=dot(n,V)<0?-1:1;
                float3 L=SafeNormalize(TransformWorldToObjectDir(n));
                float3 N=abs(L);
                float3 p=i.p;
                float2 b=N.y>max(N.x,N.z)?p.xz:(N.x>N.z?p.zy:p.xy);
                float rough=.503*WufengNoise(b*12.1)+.264*WufengNoise(b*46.4)+.233*WufengNoise(b*3.78);
                int kind=int(floor(i.uv.x+.5));
                half3 a=i.tint.rgb*printed(i.uv).rgb;
                if (kind==32 || kind==33)
                {
                    a=brick(b,a,rough,kind==33);
                    a*=.81+.19*smoothstep(.015,.491,p.y+step(32.5,kind));
                    a=lerp(a,dot(a,float3(.31,.53,.16)).xxx,.105);
                    if(kind==32)
                    {
                        float macro=.561*WufengNoise(b*float2(1.17,1.96)+vecBias(p.z))+
                            .294*WufengNoise(b*float2(3.4,5.2)+23.17)+.145*rough;
                        float wing=smoothstep(2.63,3.07,abs(p.x));
                        float aged=smoothstep(.49,.767,macro);
                        float damp=(1-smoothstep(.04,.63,p.y))*aged;
                        a*=lerp(float3(1.032,1.044,1.057),float3(.849,.831,.848),wing*aged);
                        a=lerp(a,a*float3(.681,.730,.659),damp*.82);
                        float front=1-smoothstep(.12,.32,abs(p.z-3.04));
                        float repair=smoothstep(.63,.87,macro)*front*(1-wing)*smoothstep(.41,.83,p.y)*
                                     (1-smoothstep(2.49,2.82,p.y));
                        a=lerp(a,a*.65+float3(.237,.174,.123),repair*.32);
                    }
                }
                else if(kind==3 || kind==34 || kind==36)
                {
                    float2 g=(kind==3)?float2(b.x*3.8,b.y*97.):float2(b.x*88.,b.y*5.3);
                    float grains=lerp(WufengNoise(g+rough*2.61),.5,smoothstep(.26,1.24,max(fwidth(g.x),fwidth(g.y))));
                    a*=.841+.208*rough+.139*grains;
                    if(kind==34)
                    {
                        float rim=saturate((.049-abs(p.y-.096))/.035)+.2*(1-smoothstep(0,.45,p.y));
                        float broken=WufengNoise(b*float2(5.61,13.32)+38.17);
                        float patch=smoothstep(.702,.882,rough*.61+grains*.263+.231*broken+.082*rim);
                        a=lerp(a,a*.58+float3(.138,.080,.04),patch*.53);
                    }
                }
                else if(kind==44)
                {
                    float fibre=WufengNoise(float2(b.x*59.0,b.y*3.89)+4.206)+.179*WufengNoise(b*35.1);
                    float keel=1-smoothstep(.069,.451,p.y);
                    float handle=exp(-dot((p.xy-float2(-1.348,.973))*float2(14.9,8.27),
                                         (p.xy-float2(-1.348,.973))*float2(14.9,8.27)));
                    float patch=smoothstep(.684,.963,fibre+.231*keel+.169*handle);
                    a*=.882+.162*rough+.074*fibre;
                    a=lerp(a,a*.48+float3(.213,.131,.072),patch*.66);
                }
                else if(kind==45)
                {
                    float r=length((p.xz-float2(-1.594,2.972))*float2(3.79,7.13));
                    float foot=1-smoothstep(.26,1.71,r+rough*.319);
                    float fleck=smoothstep(.415,.669,WufengNoise(b*43.61));
                    a*=.819+.252*rough;
                    a=lerp(a,a*.845+float3(.031,.024,.016),foot*(.36+fleck*.22));
                }
                else if(kind==46)
                {
                    float aligned=p.x<-1.81?WufengNoise(float2(b.x*91.0,b.y*2.75)):
                                          WufengNoise(float2(b.x*3.16,b.y*77.2));
                    a*=.801+.208*rough+.217*aligned;
                    float2 handX=(p.xz-float2(.357,8.642))*float2(2.47,7.06);
                    float2 clothX=(p.xz-float2(-2.182,4.421))*float2(7.79,2.08);
                    float hand=exp(-dot(handX,handX)), cloth=exp(-dot(clothX,clothX));
                    float usage=(hand+.77*cloth)*N.y*(.50+.5*rough);
                    a=lerp(a,a*.532+float3(.184,.119,.080),usage*.77);
                }
                else if(kind==48)
                {
                    float runoff=.45*WufengNoise(b*float2(4.6,.94)+7.61)+.34*WufengNoise(b*5.66)+.21*rough;
                    float dry=smoothstep(.25,1.42,p.y);
                    float faded=smoothstep(.42,.81,runoff);
                    a*=.871+.153*rough;
                    a=lerp(a,a*float3(.672,.682,.543),.347*faded*(1-dry));
                }
                else if(kind==49)
                {
                    a*=.87+.203*rough;
                }
                else if(kind==47)
                {
                    float oxide=smoothstep(.55,.81,rough+.127*WufengNoise(b*8.101));
                    a=lerp(a,a*float3(.55,.61,.57),oxide*.71);
                }
                else if(kind==4)
                {
                    a=lerp(a,float3(.346,.128,.061),smoothstep(.571,.71,rough));
                }
                else if(kind==5 || kind==6 || kind==10 || kind==11 || kind==38)
                {
                    a*=.864+.24*rough+.061*WufengNoise(b*1.95);
                    if(kind==5) a*=1-.14*(1-smoothstep(.05,.33,p.y));
                    if(kind==6 && abs(p.x)>2.843 && p.y<.011)
                    {
                        float weeds=smoothstep(.30,.72,WufengNoise(b*1.71)+.33*rough);
                        a=lerp(a,float3(.164,.193,.069),weeds*.912);
                    }
                }
                else if(kind==13)a*=.88+.26*rough;
                else if(kind==7 || kind==42) a*=.856+.197*rough;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                float day=WufengDay(1);
                float sky=_WufengAirColor.a>0?saturate(_WufengSkyDay):1.0;
                float visibility=saturate(WufengCloudShade(i.ws)*WufengSunOn(sun.color));
                float lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation*visibility);
                if(kind==13)lit=max(lit,.30*day);
                float3 light=WufengDayLight(lit,n,sun.color)*day*1.32;
                float3 night=float3(.084,.102,.133);
                float indoor=step(abs(p.x),2.746)*step(3.213,p.z)*step(p.z,9.259)*step(p.y,2.86);
                // Light from both rooms fades across the passage instead of a level split.
                float room=smoothstep(5.88,6.31,p.z);
                float3 cam=SafeNormalize(TransformWorldToObjectDir(V));
                float3 task=float3(.841,1.186,8.864);
                float3 hallBulb=float3(-.336,2.395,4.888);
                float3 studyBulb=float3(.375,2.395,7.774);
                float3 hallWindow=float3(-2.714,1.772,4.472);
                float3 backWindow=float3(.38,1.768,9.244);
                float3 frontWindow=float3(.84,1.566,3.227);
                float3 hallBounce=float3(-5.18,2.476,4.062);
                float3 lamp=lerp(hallBulb,studyBulb,room);
                float3 keyPoint=lerp(hallWindow,backWindow,room);
                float3 dir=SafeNormalize(keyPoint-p);

                float3 ts=SafeNormalize(TransformWorldToObjectDir(sun.direction));
                float rearDist=max(0.,9.245-p.z), westDist=max(0.,p.x+2.714);
                float3 onBack=p+ts*(rearDist/max(.11,ts.z));
                float3 onSide=p+ts*(westDist/max(.11,-ts.x));
                float3 onFront=p+ts*(max(0.,p.z-3.226)/max(.11,-ts.z));
                float2 rearRay=onBack.xy-float2(.38,1.686);
                float2 leftRay=onSide.zy-float2(4.455,1.6655);
                float3 onRoof=onSide+ts*((3.627-onSide.y)/max(.095,ts.y));
                float skyGap=smoothstep(-5.04,-4.78,onRoof.x)*(1-smoothstep(-3.03,-2.87,onRoof.x))*
                    smoothstep(3.82,4.01,onRoof.z)*(1-smoothstep(5.38,5.57,onRoof.z));
                // Only the actual scene sun drives direct casement shadows.
                float dnDay=lerp(.445,1.,saturate(sun.shadowAttenuation));
                float beamRear=casement(rearRay,float2(1.54,1.568))*
                    smoothstep(.07,.33,ts.z)*(.18+.82*saturate(dot(L,SafeNormalize(backWindow-p))));
                float beamLeft=casement(leftRay,float2(1.67,1.513))*skyGap*
                    smoothstep(.11,.32,-ts.x)*smoothstep(.09,.26,ts.y)*(.13+.87*saturate(dot(L,SafeNormalize(hallWindow-p))));
                float beamFront=casement(onFront.xy-float2(.84,1.566),float2(1.61,1.328))*
                    smoothstep(.10,.36,-ts.z)*(.12+.88*saturate(dot(L,SafeNormalize(frontWindow-p))));
                float beam=(room*beamRear+(1-room)*min(1.,beamLeft+.43*beamFront))*visibility*dnDay*sky;
                float roomSun=lerp(.712,1.141,_WufengEvening)*beam;
                float mapped=saturate(_WFHomeContext.x);
                float frontOpen=lerp(1.,.53+.47*saturate(_WFHomeContext.y),mapped);
                float rearOpen=lerp(1.,.42+.58*saturate(_WFHomeContext.z),mapped);
                float highOpen=saturate(_WFHomeContext.w);
                float3 skyColour=max(float3(.24,.32,.41),_WufengAirColor.rgb);
                float skyValue=max(.25,dot(skyColour,float3(.2126,.7152,.0722)));
                float3 actualSky=clamp(skyColour/skyValue,float3(.67,.78,.88),float3(1.14,1.16,1.27));
                if(indoor>.5)
                {
                    // Full-window sky and the lit opposite lime wall have finite
                    // area: their pale bounce reaches the desk and fades softly.
                    // They are local shading terms, not added scene lights.
                    float facingLeft=.34+.66*saturate(dot(L,SafeNormalize(hallWindow-p)));
                    float facingBack=.30+.70*saturate(dot(L,SafeNormalize(backWindow-p)));
                    float facingFront=.23+.77*saturate(dot(L,SafeNormalize(frontWindow-p)));
                    float sideFill=pulse(p,hallWindow,.833)*facingLeft;
                    float backFill=pulse(p,backWindow,.953)*facingBack;
                    float frontFill=pulse(p,frontWindow,.343)*facingFront;
                    float3 atBounce=lerp(p,hallBounce,saturate(westDist/max(.14,p.x-hallBounce.x)));
                    float2 bx=(atBounce.zy-float2(4.455,1.6655))/float2(.93,.836);
                    float softSlice=1-smoothstep(.38,1.22,max(abs(bx.x),abs(bx.y)));
                    float bounceShape=softSlice*(.25+.75*saturate(dot(L,SafeNormalize(hallBounce-p))))/
                                       (1.15+.172*westDist*westDist);
                    float daylight=sky*(1-.28*saturate(_WufengCloudAbsorption));
                    float high=smoothstep(.02,1.65,p.y);
                    float3 roomShade=float3(.726,.709,.756)*lerp(.901,1.06,high);
                    float3 hall=sideFill*float3(.421,.463,.518)+frontFill*float3(.47,.453,.428)*frontOpen;
                    hall+=float3(.218,.184,.134)*bounceShape*(.66+.34*visibility)*lerp(1.,.73,mapped);
                    float3 back=backFill*float3(.472,.503,.535)*rearOpen;
                    // At the new site the shaded window picks up open sky, not a second lamp.
                    float windowBlue=lerp(sideFill*.31+frontFill*.25,backFill*(.36+.24*highOpen),room);
                    float skyMix=.36*mapped*saturate(windowBlue);
                    hall*=lerp(1.,actualSky,skyMix);
                    back*=lerp(1.,actualSky,skyMix);
                    // Retain a quiet room-wide exposure, separate from window/direct beam intensity.
                    roomShade*=lerp(1.,.953+.034*highOpen,mapped);
                    light=(lerp(night*.74,roomShade,daylight)+lerp(hall,back,room)*daylight)*_RoomGain;

                    // Warm lamps are small pools with a shade cutoff, not an
                    // orange global wash. At the curtains some cool sky remains.
                    float3 tl=p-task;
                    float align=dot(SafeNormalize(tl),normalize(float3(-.31,-.925,-.173)));
                    float desk=room*(.017+.983*smoothstep(.471,.817,align))*
                        saturate((task.y-p.y+.064)*5.)*.228/(.133+dot(tl,tl));
                    float bulbs=lerp(pulse(p,hallBulb,.439),pulse(p,studyBulb,.491),room);
                    float litByLamp=(bulbs+desk)*_LampGain*lerp(1.060,.146,sky);
                    float3 sunWarm=lerp(float3(1.06,.904,.74),float3(1.19,.879,.622),_WufengEvening);
                    float realShadow=saturate(sun.shadowAttenuation);
                    float siteBeam=lerp(1.,(.568+.432*realShadow)*lerp(frontOpen,rearOpen,room),mapped);
                    light+=sunWarm*roomSun*siteBeam+float3(1.238,1.026,.787)*litByLamp;
                    // Returning a trace of window light to the child-height working surface
                    // keeps the sill and book pages readable, without bleaching the curtain.
                    float pageNear=(.043+.045*sky)*room*mapped*rearOpen*dot(N,float3(0,1,0))*
                        (1-smoothstep(.204,1.386,length(p.xz-float2(.41,8.887))))*
                        (1-smoothstep(.11,.32,abs(p.y-.831)));
                    light+=float3(.61,.74,.88)*actualSky*pageNear;
                    light+=float3(.225,.192,.155)*lit;
                    // Wall-to-floor bounce is subdued away from each aperture; leave dark contact edges.
                    light+=float3(.088,.071,.054)*daylight*high;
                }
                else
                {
                    half wet,snow;
                    WufengApplyWeatherSurface(a,i.ws,n,1,wet,snow);
                    // Small warm lamplight at the open sill and doorstep, not over the street.
                    float h=1-smoothstep(.09,.61,p.y);
                    float dx=(p.x+1.649)/.622;
                    float tread=max(0.,3.215-p.z);
                    float apron=(1-smoothstep(.35,1.19,abs(dx+.194*tread)))*
                        smoothstep(2.29,2.65,p.z)*step(p.z,3.223)*h;
                    light+=mapped*_LampGain*(1-sky)*apron*float3(.316,.196,.112);
                }
                float ao=lerp(.486,1,smoothstep(.14,1.0,i.tint.a));
                half3 c=a*light*ao;
                if (kind==39)
                {
                    float2 glint=float2(p.z,p.y)+.15*cam.zy;
                    c=lerp(c,float3(.326,.318,.341)+float3(.549,.459,.337)*grille(glint-float2(8.,1.347),float2(.284,1.061),float2(3.,4.)),.65*day);
                }
                if(kind==48 || kind==49)
                {
                    // Shade-side wall bounce in the actual lightwell: bounded by scene sky,
                    // stronger high up, preserving the contrast and silhouettes of solid leaves.
                    float high=smoothstep(.482,2.94,p.y);
                    float openness=(.70+.30*(1-smoothstep(.22,1.193,abs(p.z-4.82))));
                    float zone=1-smoothstep(.22,1.64,length((p.zy-float2(4.645,2.663))*float2(1.05,.91)));
                    float diffuseSky=(lerp(.114,.342,high)+.183*zone)*openness*sky*
                        (1-.48*saturate(_WufengCloudAbsorption));
                    float stay=lerp(.85,1.08,saturate(WufengNoise(p.zy*1.483+.785)));
                    c+=a*(kind==48?float3(1.092,1.064,1.03):float3(.706,.77,.625))*diffuseSky*stay;
                }
                if(kind==9) c=lerp(float3(.793,.587,.326),float3(1.97,1.52,.785),1-sky)*_LampGain;
                if(kind==38)
                {
                    float3 refl=reflect(-cam,L);
                    float distanceToWindow=(9.241-p.z)/max(.02,refl.z);
                    float2 reflected=p.xy+refl.xy*distanceToWindow+.037*rough-float2(.38,1.691);
                    float pane=grille(reflected,float2(1.59,1.534),float2(4,3));
                    c+=float3(.205,.155,.103)*beam*(.517+.289*rough)+.018*day*rough;
                    c+=float3(.276,.273,.25)*day*pane*step(.05,refl.z)*room*max(.018,.191*rough)*
                        lerp(1.,rearOpen*.82,mapped);
                }
                if(kind==46)
                {
                    float3 specDir=SafeNormalize(dir+cam);
                    c+=N.y*pow(saturate(dot(L,specDir)),15.)*float3(.079,.054,.031)*sky;
                }
                if(kind==35||kind==37||kind==40||kind==28||kind==30||kind==31||kind==47)
                {
                    float3 fromLocal=SafeNormalize(lerp(keyPoint,lamp,1-sky)-p);
                    float3 halfDir=SafeNormalize(lerp(sun.direction,TransformObjectToWorldDir(fromLocal),indoor)+V);
                    float shine=pow(saturate(dot(n,halfDir)),26.);
                    c+=float3(.262,.215,.141)*shine*day+float3(.034,.031,.023)*pow(1-saturate(dot(V,n)),3.)*day;
                }
                c+=float3(.024,.019,.024)*day;
                if(indoor<.5)c=lerp(c,dot(c,float3(.31,.56,.13)).xxx,.069);
                if(kind==13)c+=float3(.048,.058,.021)*day*rough;
                if(indoor>.5)
                {
                    // Lift the texture back out of highlights on porcelain, bedding and lace.
                    c*=float3(.917,.933,.955);
                    float3 base=min(c,.493);
                    float3 excess=max(0,c-base);
                    c=base+.334*excess/(.334+excess);
                }
                c=WufengAir(c,distance(_WorldSpaceCameraPos,i.ws),unity_FogColor.rgb,day);
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVs
            #pragma fragment Mask
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Frag ShadowVs(App v)
            {
                Frag o=Vs(v);
                float3 dir=_LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    dir=normalize(_LightPosition-o.ws);
                #endif
                float3 N=dot(dir,o.n)<0?-o.n:o.n;
                o.pos=TransformWorldToHClip(ApplyShadowBias(o.ws,N,dir));
                #if UNITY_REVERSED_Z
                    o.pos.z=min(o.pos.z,o.pos.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    o.pos.z=max(o.pos.z,o.pos.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 Mask(Frag i):SV_Target { printed(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vs
            #pragma fragment Depth
            half Depth(Frag i):SV_Target { printed(i.uv); return i.pos.z; }
            ENDHLSL
        }
    }
}

