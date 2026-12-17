// Wufeng: matte road, wood and painted iron share the corridor light and weather.
// UV.x within [0,1] selects printed details; larger values designate a finish.
// Status lamps use the same four instance values on every part, no per-frame material creation.
Shader "RailwayRenaissance/World/Review/Crossing185"
{
    Properties
    {
        [MainTexture] _BaseMap("Printed details", 2D) = "white" {}
        _Road("Road: A/B, operator hold, fault", Vector) = (0,0,0,0)
        _Rail("Rail: stop, proceed, near, occupied", Vector) = (1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "CorridorCrossing"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _Road;
                float4 _Rail;
            CBUFFER_END
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 p : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 local : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half3 tint : COLOR;
            };
            V Vert(A a)
            {
                V o;
                o.ws=TransformObjectToWorld(a.p);
                o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(a.n);
                o.local=a.p;
                o.tint=lerp(a.color.rgb,SRGBToLinear(a.color.rgb),.916);
                o.uv=a.uv;
                return o;
            }
            bool IsOptic(int finish)
            {
                return (finish>=9 && finish<=15) || finish==19;
            }

            // Opaque, depth-writing lens: the coloured transmission is an approximation
            // of light from inside the sealed housing, not screen-space refraction.
            half3 Optic(V i,int finish,float3 view,half day,Light sun)
            {
                bool big=finish==9 || finish==10 || finish==19;
                bool aspect=finish==11 || finish==19;
                bool amber=finish==12 || finish==14;
                float2 q=float2((i.uv.x-finish)/.43,i.uv.y*2-1);
                float radius=length(q);
                float2 radial=q/max(.075,radius);
                float spokes=big ? 88.0 : 41.0;
                float rings=big ? 56.0 : 34.0;
                if(finish==19) rings=47.0;
                // Filter the alternating relief out as the glass recedes from the viewer.
                float lodR=1-smoothstep(.68,2.0,fwidth(radius)*rings);
                float lodV=1-smoothstep(.78,2.0,fwidth(q.x)*spokes);
                float oscillation=sin(radius*rings);
                float grooves=cos(radius*rings);
                float ribs=sin((q.x+.015*grooves)*spokes);
                float quietRim=1-smoothstep(.78,.976,radius);
                float2 micro=(radial*oscillation*lodR*.060+float2(ribs,0)*lodV*.040)*quietRim;
                float bend=finish==19?.716:(big?.63:.67);
                float3 n=SafeNormalize(TransformObjectToWorldNormal(float3(q*bend+micro,1)));
                float facing=saturate(dot(view,n));
                float3 reflected=reflect(-view,n);
                half spread=smoothstep(-.52,.86,reflected.y);
                half horizon=exp2(-8*abs(reflected.y+.015));
                half fresnel=.038+.26*pow(1-facing,4);
                half noon=saturate((day-.30)*1.43);
                half3 cool=lerp(half3(.042,.062,.099),half3(.354,.461,.596),noon);
                half3 skylight=cool*(.31+.48*spread+.29*horizon);
                // The hood cuts the high sky. A muted wedge remains on the glass below it.
                half underHood=1-smoothstep(.16,1.04,q.y)*.73;
                half cloud=WufengCloudShade(i.ws);
                half direct=pow(saturate(dot(reflected,sun.direction)),58) *
                    WufengSunOn(sun.color)*cloud*underHood;
                half edge=pow(saturate(radius),4);
                half haze=1+.10*grooves*lodR*quietRim+.037*ribs*lodV*quietRim;
                half3 tint=half3(.86,.029,.009);
                half3 dark=half3(.106,.018,.015);
                half on=0;
                if(finish==9) on=_Road.x;
                if(finish==10) on=_Road.y;
                if(aspect)
                {
                    on=max(_Rail.x,_Rail.y);
                    tint=lerp(tint,half3(.051,.82,.203),_Rail.y);
                    // The cabinet is a smoky dual-colour jewel; the signal optic follows the active aspect.
                    dark=lerp(half3(.059,.022,.018),half3(.013,.069,.039),_Rail.y);
                }
                if(finish==12) on=_Rail.z;
                if(finish==13) on=_Rail.w;
                if(finish==14) on=_Road.z;
                if(finish==15) on=_Road.w;
                if(amber){tint=half3(1,.465,.019);dark=half3(.089,.043,.012);}
                half spill=pow(quietRim,.7)*(.67h+.47h*exp2(-2.3*dot(q,q)));
                float3 rLocal=TransformWorldToObjectDir(reflected);
                float2 window=(rLocal.xy-float2(-.265,.382))*float2(1.12,2.70);
                half skylightWedge=exp2(-6*dot(window,window))*underHood;
                half3 reflectedLight=(fresnel*skylight+cool*.124*skylightWedge+
                    direct*sun.color*.28)*(.88+.19*_WufengWetness);
                reflectedLight+=cool*edge*.075;        // bevel of the moulded outer rim
                half3 filter=dark*(.25+.27*noon+.36*underHood)*haze*(1-.61*edge);

                if(!amber)
                {
                    half warmCore=exp2(-5.6*radius*radius);
                    tint+=(aspect && _Rail.y>.5?half3(.028,.018,.042):half3(.095,.036,.009))*warmCore;
                }
                // The road flasher is directional, with a broad approach lobe, not a red floodlight.
                // Leave the native aspect and cabinet repeater brightness unchanged.
                bool road=finish==9 || finish==10;
                half strength=finish==19?.97h:(big?1.28h:1.13h);
                if(road) strength=lerp(.91h,1.26h,noon)*
                    lerp(.49h,1.0h,smoothstep(.19,.86,facing));
                half3 source=on*tint*strength*spill*haze*(.69+.31*facing)*lerp(.86,1.0,noon);
                // Any warm glint is much fainter than even the edge of a lit lens.
                return filter+reflectedLight+source;
            }

            half TaskLevel()
            {
                return _WufengAirColor.a>0 ? 1-smoothstep(.18,.56,_WufengSkyDay) : 0;
            }

            half MountShadow(float2 local,float2 mount,float radius)
            {
                // Soft contact immediately under a real protruding lamp seat.
                float2 offset=local-mount;
                float t=smoothstep(.010,.094,-offset.y)*(1-smoothstep(.112,.159,-offset.y));
                half shape=1-smoothstep(radius*.63,radius*1.38,abs(offset.x));
                return 1-.37*t*shape;
            }

            half3 DeskLight(float3 local,float3 N,half rough,half amount)
            {
                // The tiny diffusing strip under the awning is broad across, narrow in depth.
                // Local surface lighting only; not a Unity point light or a change to sky settings.
                float3 source=float3(.024,1.636,.412);
                source.x+=clamp((local.x-source.x)*.69,-.055,.055);
                float3 ray=local-source;
                float len=length(ray);
                float3 fromLamp=ray/max(.004,len);
                float3 beamDir=SafeNormalize(float3(ray.x*.53,ray.y,ray.z));
                half cone=smoothstep(.53,.943,dot(beamDir,SafeNormalize(float3(.005,-1,-.22))));
                half reach=1-smoothstep(.56,1.08,len);
                half shadowLip=(1-smoothstep(1.602,1.639,local.y))*
                    smoothstep(.255,.320,local.z);
                half cosine=saturate(dot(N,SafeNormalize(TransformObjectToWorldDir(-fromLamp))));
                half front=smoothstep(.15,.88,TransformWorldToObjectDir(N).z);
                half end=1-smoothstep(.50,.650,abs(local.x));
                // Pressed lip cuts the direct beam above the opening. Real raised fittings
                // leave small contact shadows on the front; a soft bounced component fills the far labels.
                half shadow=1;
                if(local.y<1.333 && local.y>1.00 && local.z<.352)
                {
                    shadow*=MountShadow(local.xy,float2(-.327,1.361),.035);
                    shadow*=MountShadow(local.xy,float2(0,1.361),.035);
                    shadow*=MountShadow(local.xy,float2(.327,1.361),.035);
                    shadow*=MountShadow(local.xy,float2(.226,1.142),.032);
                    shadow*=MountShadow(local.xy,float2(-.228,1.142),.032);
                }
                half direct=cone*shadow*(.025+.47*cosine)/(.165+len*len);
                half diffuse=front*cone*.114/(.16+len*len);
                return amount*half3(1,.885,.765)*min(.78,direct+diffuse)*
                    shadowLip*reach*end*(.91+.09*rough);
            }

            half4 Frag(V i) : SV_Target
            {
                float3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                float3 n=SafeNormalize(i.n);
                if(dot(view,n)<0) n=-n;
                float3 axis=abs(TransformWorldToObjectDir(n));
                float2 p=axis.y>max(axis.x,axis.z)?i.local.xz:(axis.x>axis.z?i.local.zy:i.local.xy);
                int finish=(int)floor(i.uv.x+.5);
                if (IsOptic(finish))
                {
                    half skyDay=WufengDay(1);
                    Light key=GetMainLight();
                    half3 lens=Optic(i,finish,view,skyDay,key);
                    return half4(WufengAir(lens,distance(_WorldSpaceCameraPos,i.ws),unity_FogColor.rgb,skyDay),1);
                }
                half3 a=i.tint;
                float cabinetRoughness=1, cabinetMetal=0;
                bool engraving=i.uv.x<1.01 && i.uv.y>.545;
                bool stopSign=i.uv.x<.222 && i.uv.y<.225; // isolated UV region of the actual round steel face
                bool boom=finish==26 || finish==27;
                bool cabinet=engraving || finish==20 || (finish>=22 && finish<=25);
                half luminousInk=0;
                float g=WufengNoise(p*19.7);
                float dust=WufengNoise(p*6.8)*.46+g*.33+WufengNoise(p*64.6)*.21;
                float metal=0;
                if(i.uv.x<1.01)
                {
                    half4 print=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                    a=print.rgb*(.90+.20*dust);
                    metal=stopSign?.085:.23;
                    if(stopSign)
                    {
                        a=print.rgb*(.967+.063*dust);
                        luminousInk=saturate((1-print.a)*1.07); // glyph only: the border is deliberately not in the mask
                    }
                    if(engraving)
                    {
                        // The coating follows the actual front face of the pressed metal blank.
                        // Alpha is an etched height field. It never controls visibility.
                        float2 stepUV=_BaseMap_TexelSize.xy*1.26;
                        float dx=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(stepUV.x,0)).a-
                            SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-float2(stepUV.x,0)).a;
                        float dy=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(0,stepUV.y)).a-
                            SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-float2(0,stepUV.y)).a;
                        float near=1-smoothstep(.003,.009,max(fwidth(i.uv.x),fwidth(i.uv.y)));
                        n=SafeNormalize(TransformObjectToWorldNormal(float3(.24*dx*near,-.24*dy*near,1)));
                        // Recessed strokes are a little rougher than the baked enamel.
                        cabinetRoughness=lerp(.69,.37,print.a);
                        cabinetMetal=.25+.33*print.a;
                        // Horizontal tool grain lives on the substrate. Quiet at distance and
                        // weaker in the inked recess, not scratches drawn over the text.
                        float2 brushed=i.local.xy*float2(8,198);
                        float band=1-smoothstep(.47,1.4,fwidth(brushed.y));
                        float fineBrush=WufengNoise(brushed+float2(4.29,2.14))-.5;
                        a*=lerp(.94,1,print.a)*(1+.14*band*fineBrush*print.a);
                        a*=1+near*.095*(dy-dx*.38);
                    }
                }
                else if(finish==2 || finish==3 || finish==16 || boom)
                {
                    metal=finish==3?.74:.32;
                    // A few pinpricks of oxide; untouched fields of colour remain legible from the cab.
                    float patina=smoothstep(.65,.84,dust)*(.55+.45*g);
                    a=lerp(a,half3(.29,.081,.025),patina*.45);
                    a*=.91+dust*.17;
                    if(finish==16 || boom)a*=1.06;
                }
                else if(finish==20)
                {
                    // Dry spray enamel. Near the ground dust settles; abrasion only follows
                    // the hem, pin hinge and the strip passed by the operator's hand.
                    float2 local=p+float2(1.81,.44);
                    float chalk=.68*WufengNoise(local*4.1)+.32*WufengNoise(local*13.2);
                    float fineFade=1-smoothstep(.008,.019,max(fwidth(p.x),fwidth(p.y)));
                    float stipple=(WufengNoise(local*106)-.5)*fineFade;
                    float dry=smoothstep(.38,.78,chalk);
                    float toe=(1-smoothstep(.226,.54,i.local.y))*smoothstep(.27,.81,chalk);
                    float hem=smoothstep(.527,.625,abs(i.local.x))*smoothstep(.60,.84,dust);
                    float2 handle=i.local.xy-float2(-.355,.67);
                    float hand=exp2(-27*dot(handle,handle));
                    float chips=smoothstep(.70,.87,dust+.11*stipple)*(hem*.45+hand*.28);
                    half3 washed=half3(.297,.286,.24);
                    a=lerp(a,washed,toe*.37);
                    a=lerp(a,half3(.23,.217,.189),saturate(chips));
                    a*=.90+.19*dry+.043*stipple;
                    cabinetRoughness=.76+.09*dry-.18*hand-.10*hem;
                    cabinetMetal=.055;
                }
                else if(finish==21)
                {
                    float brush=WufengNoise(p*float2(55,9));
                    a*=.80+brush*.20+dust*.12;
                    metal=.54;
                }
                else if(finish==22 || finish==23)
                {
                    bool isGrip=finish==23;
                    float brush=WufengNoise(p*float2(73,8));
                    float patina=WufengNoise(p*13.4);
                    float near=1-smoothstep(.006,.019,max(fwidth(p.x),fwidth(p.y)));
                    a*=.88+.18*patina+(brush-.5)*.11*near;
                    // Actual polishing on the front of the same handle, not a silver overlay.
                    float2 grasp=float2((i.local.x+.351)*38,(i.local.y-.668)*9.1);
                    float polish=isGrip ? exp2(-4*grasp.x*grasp.x)*
                        (1-smoothstep(.42,1.19,abs(grasp.y)))*
                        smoothstep(.424,.448,i.local.z) : 0;
                    a=lerp(a,a*1.105+half3(.024,.027,.028),polish*.82);
                    cabinetRoughness=(isGrip?.32:.49)+.14*patina-.16*polish;
                    cabinetMetal=(isGrip?.49:.18)+.19*polish;
                }
                else if(finish==24 || finish==25)
                {
                    a*=.86+.18*dust;
                    cabinetRoughness=finish==25?.72:.94;
                }
                else if(finish==4 || finish==7 || finish==6)
                {
                    a*=.69+dust*.47+g*.14;
                    if(finish==7)
                    {
                        float bank=smoothstep(3.19,4.36,abs(i.local.x)+.49*(dust-.5));
                        a=lerp(a,half3(.236,.265,.093)*(.80+g*.45),bank*.90);
                    }
                }
                else if(finish==5)
                {
                    float grain=WufengNoise(float2(p.x*103,p.y*6)+dust*.8);
                    a*=.66+.32*dust+.36*grain;
                    a=lerp(a,half3(.26,.21,.149),.22);
                }
                else if(finish==17)
                {
                    float scuff=WufengNoise(p*float2(38,20));
                    a=lerp(half3(.175,.203,.224),a,.36+.49*smoothstep(.33,.51,dust+.19*(scuff-.5)));
                }
                half wet=0, snow=0;
                WufengApplyWeatherSurface(a,i.ws,n,.93h,wet,snow);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half day=WufengDay(1);
                half lit=WufengLit(dot(n,sun.direction),sun.shadowAttenuation*WufengCloudShade(i.ws))*WufengSunOn(sun.color);
                half3 light=lerp(max(.032h,SampleSH(n)),WufengDayLight(lit,n,sun.color),day)+sun.color*lit*(1-day);
                // Open sky fill on the side facing the village. Preserve the original night response.
                if (finish==0 || finish==1 || finish==2 || finish==3 || finish==16 || boom)
                    light=max(light,half3(.41,.43,.49)*day*day);
                if (finish==20 || finish==21 || (finish>=22 && finish<=25))
                    light=max(light,half3(.39,.415,.426)*day*day);
                if(stopSign)
                {
                    // The non-emissive white enamel reads in dusk sky-fill. This is a soft
                    // surface reflectance floor, not a second lamp or a view-facing overlay.
                    half visible=smoothstep(.08,.69,saturate(dot(n,view)));
                    half3 openSky=lerp(half3(.098,.109,.134),half3(.43,.448,.48),day*day);
                    light=max(light,openSky*(.84+.16*visible));
                }
                half3 color=a*light;
                color+=WufengWeatherSpecular(n,view,sun.direction,sun.color*lit,wet,snow)*(stopSign?.32:1);
                float3 H=SafeNormalize(view+sun.direction);
                half glint=pow(saturate(dot(n,H)),36)*.15;
                if(cabinet)
                {
                    // One diffuse sky sheen; only narrow real facets pick up the sharp sunlight.
                    half rough=saturate(cabinetRoughness);
                    half3 reflection=reflect(-view,n);
                    half sky=saturate((day-.31)*1.44);
                    half horizon=exp2(-abs(reflection.y-.06)*lerp(9,3,rough));
                    half towardSky=smoothstep(-.07,.78,reflection.y);
                    half ndv=saturate(dot(n,view));
                    half grazes=pow(1-ndv,4);
                    half3 air=lerp(half3(.052,.069,.103),
                        half3(.35,.43,.52),sky);
                    air=lerp(air,max(.095h,_WufengAirColor.rgb),.28);
                    half layer=(.035+.115*cabinetMetal)*(1-.54*rough)+(.015+.035*cabinetMetal)*grazes;
                    color+=air*layer*(.25+.73*towardSky+.27*horizon);
                    half spec=pow(saturate(dot(n,H)),lerp(68,13,rough))*
                        (.070+.29*cabinetMetal)*(1-.70*rough);
                    if(engraving)
                    {
                        float3 hLocal=TransformWorldToObjectDir(H);
                        half brushLobe=exp2(-7*hLocal.x*hLocal.x-29*hLocal.y*hLocal.y)*saturate(hLocal.z);
                        color+=brushLobe*lit*sun.color*.12*(1-rough);
                        color+=air*layer*.30*horizon*(1-rough);
                    }
                    color+=spec*lit*sun.color*lerp(.75,1.27,wet);
                    half deskNight=TaskLevel();
                    if(finish==25) color+=deskNight*half3(.48,.373,.250);
                    else if(deskNight>.002h)
                        color+=(a+cabinetMetal*.078)*DeskLight(i.local,n,rough,deskNight);
                }
                else color+=(glint*lit+.016*pow(1-saturate(dot(view,n)),3))*metal*day;
                if(finish==18)color+=(1-day)*half3(1,.73,.36);
                if(stopSign || boom)
                {
                    // Twilight pigment approximation: it is local to the moving rod's pale coating
                    // and the white engraved glyph, not a point light and no HDR glare pass.
                    half twilight=_WufengAirColor.a>0 ? 1-smoothstep(.16,.69,_WufengSkyDay) : 0;
                    half profile=(.88+.12*saturate(dot(n,view)))*(.94+.11*dust);
                    half3 warmMint=half3(.82,1,.884);
                    if(stopSign)
                        color+=warmMint*(.375*twilight*luminousInk*profile);
                    else
                    {
                        half paleCoat=smoothstep(.14,.59,i.tint.g);
                        // A whisper of warm red keeps the stripes coloured, but never resembles a road lamp.
                        color+=twilight*profile*lerp(half3(.018,.004,.003),
                            warmMint*(finish==27?.395:.305),paleCoat);
                    }
                }
                color=WufengAir(color,distance(_WorldSpaceCameraPos,i.ws),unity_FogColor.rgb,day);
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
