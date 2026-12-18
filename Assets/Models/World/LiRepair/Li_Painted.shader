// The parcel's local XZ field is exported in uv1. Lights follow the house;
// nothing is keyed to the present world position of the H01 dock.
Shader "RailwayRenaissance/World/LiRepair"
{
    Properties
    {
        [MainTexture] _BaseMap ("Printed matter", 2D) = "white" {}
        _Warmth ("Room lamplight", Range(0,2)) = 1
        _PaintGamma ("Vertex colour encoding", Range(0,1)) = 1
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _WFHomeContext ("Mapped site only", Vector) = (0,1,1,1)
    }
    SubShader
    {
        Tags {"RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline"}
        Pass
        {
            Name "Paint"
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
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
                float _Warmth, _PaintGamma, _Cull;
                float4 _WFHomeContext;
            CBUFFER_END
            struct Attributes {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 colour : COLOR;
                float2 printUV : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
            };
            struct Varyings {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 plot : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 col : COLOR;
                half fog : TEXCOORD4;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.ws=TransformObjectToWorld(v.vertex.xyz);
                o.cs=TransformWorldToHClip(o.ws);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.printUV;
                o.plot=float3(v.localXZ.x, o.ws.y-TransformObjectToWorld(float3(0,0,0)).y, v.localXZ.y);
                o.col=half4(lerp(v.colour.rgb,SRGBToLinear(v.colour.rgb),_PaintGamma),v.colour.a);
                o.fog=ComputeFogFactor(o.cs.z);
                return o;
            }
            float pool(float3 p,float3 lamp,float energy)
            {
                float3 q=p-lamp;
                return energy/(.48+dot(q,q));
            }
            static const float3 BenchSource=float3(4.758,1.381,6.607);
            static const float3 BedSource=float3(-5.380,.984,6.726);
            static const float3 BenchAim=float3(-.482,-.871,-.094);
            static const float3 BedAim=float3(-.216,-.965,.148);
            float taskPool(float3 at,float3 source,float3 aim,float3 n,float energy,float edge,float core)
            {
                float3 delta=at-source;
                float r2=dot(delta,delta);
                float3 outRay=delta*rsqrt(max(r2,1.e-5));
                float cone=smoothstep(edge,core,dot(outRay,aim));
                // Downward fixture, not an omnidirectional point. Leftover
                // fill accounts for light rebounding from the chalky room.
                float angle=.12+.88*saturate(dot(n,-outRay));
                return cone*angle*energy/(.221+r2);
            }
            float patchSoft(float2 a,float2 center,float2 scale)
            {
                float2 q=(a-center)/scale;
                return 1-smoothstep(.03,1.0,dot(q,q));
            }
            float rollNoise(float2 p, float amount)
            {
                // Rolling marks/forged grind become an average rather than
                // shimmery stipple once a texel covers multiple ridges.
                float px=max(fwidth(p.x),fwidth(p.y));
                return lerp(WufengNoise(p),.50,smoothstep(.24,1.18,px))*amount;
            }
            float3 workshopTop(float3 a,float2 b,float y,float rough)
            {
                float scratches=rollNoise(float2(b.x*5.18,b.y*79.0)+rough,.17);
                float wash=WufengNoise(b*5.05+9.09);
                float edge=min(b.y-6.367,7.155-b.y);
                float oxide=smoothstep(.631,.795,.47*rough+.51*wash
                            +.087*(1-smoothstep(.038,.30,edge)));
                float underside=patchSoft(b,float2(4.31,6.55),float2(.36,.179));
                float thumb=patchSoft(b,float2(4.10,6.463),float2(.485,.120));
                float dryStain=patchSoft(b,float2(4.78,6.61),float2(.204,.263))*.46;
                float residue=patchSoft(b+float2(.012,-.007)*(rough-.5),
                                  float2(4.46,6.615),float2(.508,.180));
                float soil=(underside*.22+thumb*.12+dryStain*.17+residue*.14)*(.56+.52*wash);
                return lerp(a*(.748+.253*rough+scratches),
                            a*float3(.689,.594,.491),.58*oxide)*(1-soil);
            }
            float3 oldDoor(float3 a,float3 p,float3 facing,float rough)
            {
                // All faces on a board share the same lengthwise fibre. The
                // grain does not flip direction between Open/Closed previews.
                float upright=facing.x>facing.z ? p.z : p.x;
                float u=upright+.012*WufengNoise(float2(upright*7.4,p.y*2.6));
                float fiber=rollNoise(float2(u*160.0,p.y*8.4),.108);
                float coarse=WufengNoise(float2(u*54.4,p.y*2.4)+4.7);
                float darker=WufengNoise(float2(u*72.0,p.y*8.2)+23.4);
                float foot=1-smoothstep(.078,.244+.084*WufengNoise(float2(u*89.6,13.1)),p.y);
                float owner=(1-smoothstep(.025,.127,abs(p.z-4.929)))
                          *(1-smoothstep(.038,.194,abs(p.y-1.001)))
                          *(1-smoothstep(.168,.25,abs(abs(p.x)-.677)));
                float lifted=smoothstep(.665,.821,rough*.49+coarse*.46+foot*.20);
                float swept=smoothstep(.48,.812,darker*.50+.57*coarse);
                float lower=(.03+.15*swept)*foot;
                a*= (.858+.168*coarse+fiber)*(1.-lower);
                a=lerp(a,a*float3(1.21,1.12,1.02),owner*.69);
                // Dry endgrain shows under lost finish, not a giant white noise mat.
                a=lerp(a,lerp(a,float3(.251,.154,.088),.40),lifted*foot*.65);
                float rustRun=(1-smoothstep(.004,.040,abs(p.z-4.929)))*smoothstep(.78,.918,p.y)
                     *(1-smoothstep(.922,.976,p.y))*.22;
                return a*(1-rustRun*owner);
            }
            float3 wornStone(float3 a,float3 p,float2 b,float rough)
            {
                float wear=patchSoft(p.xz,float2(-.055,4.054),float2(.63,.163));
                float damp=1-smoothstep(.007,.037,p.y);
                float dirt=WufengNoise(b*19.3+14.75);
                float grout=smoothstep(.68,.84,.655*rough+.44*dirt);
                float handling=lerp(.76,1.022,wear);
                float map=.778+.305*rough+.095*rollNoise(float2(b.x*29.7,b.y*12.2),.85);
                return a*handling*map*lerp(1.,.71,damp*.77+grout*.21);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 p=i.plot;
                float3 N=normalize(i.normal);
                float3 V=GetWorldSpaceNormalizeViewDir(i.ws);
                N*=dot(N,V)<0?-1:1;
                int kind=(int)floor(i.uv.x+.5);
                // Projection and sample position must share the parcel's basis.
                // Using world-space N here collapses a whole wall into horizontal
                // stripes when the dock rotates the house a quarter turn.
                float3 localNormal=SafeNormalize(TransformWorldToObjectDir(N));
                float3 facing=abs(localNormal);
                float2 b=facing.y>=max(facing.x,facing.z) ? p.xz
                    : (facing.x>facing.z ? p.zy : p.xy);
                float rough=WufengNoise(b*14.73)*.42+WufengNoise(b*49.52)*.24+WufengNoise(b*4.33)*.34;
                half3 a=i.col.rgb;
                if(i.uv.x<1.01) {
                    a*=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                } else if(kind==3) {
                    float grain=WufengNoise(float2((p.x+p.z)*2.2,p.y*63+(p.x-p.z)*1.3)+rough*1.49);
                    a*=.72+.31*grain+.21*rough;
                    a+=max(0,rough-.715)*.037;
                } else if(kind==4) {
                    float stain=rough+.17*WufengNoise(b*3.54);
                    a=lerp(a*(.82+.46*rough),float3(.277,.101,.038),.64*smoothstep(.663,.741,stain));
                } else if(kind==5 || kind==6 || kind==10 || kind==11) {
                    float flake=rough*.65+WufengNoise(b*2.776)*.35;
                    a*=.745+.44*rough+.124*(flake-.49);
                    if(kind==5) {
                        // Plaster lifts in clusters at the base, exposing the
                        // ochre earthen wall. Keep the lit middle wall quieter.
                        float age=WufengNoise(b*1.63+float2(27.63,-9.12));
                        float edge=1-smoothstep(.10,.84,p.y);
                        float lose=smoothstep(.657,.691,.61*flake+.39*age+.122*edge);
                        a=lerp(a,float3(.418,.226,.105)*(.66+.57*rough),lose*.89);
                        a*=.735+.265*smoothstep(.08,.72,p.y);
                    }
                    if(kind==11)a*=.87+.24*step(.43,rough);
                } else if(kind==7) {
                    a*=.878+.237*rough;
                } else if(kind==8) {
                    // Dithered weave rather than a sorted translucent mesh across the bed.
                    float weave=WufengHash(floor(i.cs.xy));
                    clip(weave-.688);
                    a*=.71+.16*rough;
                } else if(kind==9) {
                    // Warm-white bulbs; the nearby enamel/metal never emits.
                    return p.x < -2.9 ? half4(1.50,1.18,.862,1)
                         : p.x > 1.3 ? half4(1.72,1.49,1.11,1)
                         : half4(2.24,1.48,.596,1);
                } else if(kind==12) {
                    a*=.81+.27*rough;
                } else if(kind==13) {
                    a*=.82+.45*rough;
                } else if(kind==14) {
                    // Stabilised rammed mud and shallow lime wash. Moisture tides
                    // climb the footprint irregularly, not a repeated brick map.
                    float longWear=.56*WufengNoise(b*3.03+27.7)+.44*WufengNoise(b*7.75-12.6);
                    float damp=1-smoothstep(.02,.27+.073*WufengNoise(b*1.7+11.0),p.y);
                    float dirt=smoothstep(.63,.782,rough*.686+longWear*.456);
                    a=lerp(a*(.72+.59*longWear),a*float3(.84,.78,.66),dirt);
                    a*=1-.31*damp;
                    // Rain streaks under the real keeper and hinge pinnings,
                    // confined to the inner edges of the two existing piers.
                    if (abs(p.z-.50)<.145 && abs(abs(p.x)-1.166)<.18) {
                        float root=p.x<0 ? .705 : .596;
                        float spread=.018+.012*WufengNoise(float2(p.y*14.,11.0));
                        float path=.491+.013*sin(26*p.y);
                        float stain=(1-smoothstep(spread,spread+.054,abs(p.z-path)))
                                   *smoothstep(root-.36,root-.10,p.y)
                                   *(1.-smoothstep(root-.098,root+.002,p.y));
                        a=lerp(a,a*float3(.751,.583,.443),.42*stain);
                    }
                } else if(kind==15) {
                    // Old rubber, mild dusty shoulders, no metallic glare.
                    a*=.747+.47*rough;
                    a+=smoothstep(.539,.76,rough)*float3(.017,.013,.009);
                } else if(kind==16) {
                    float traffic=.55*WufengNoise(b*1.61+11.9)+.45*WufengNoise(b*6.13);
                    float stone=.78+.23*rough+.31*traffic;
                    a*=stone;
                } else if(kind==17) {
                    // Thin blue-grey paint worn through to primer then old iron.
                    float scars=.64*WufengNoise(b*8.26+27.15)+.36*WufengNoise(b*27.3-10.36);
                    float burnt=WufengNoise(b*3.397-17.7);
                    float chipped=smoothstep(.708,.786,scars+.115*burnt);
                    float oxide=smoothstep(.544,.717,burnt);
                    a=lerp(a*(.79+.41*rough+.134*burnt),float3(.162,.087,.046)*(.66+.559*rough),.87*chipped);
                    a=lerp(a,a*float3(1.113,.874,.747),oxide*.188);
                } else if(kind==18) {
                    // Lacquer wears nearest the hand-polished rim of the table.
                    float worn=.56*WufengNoise(b*5.4+8.53)+.44*WufengNoise(b*41.3);
                    float rim=max(abs(p.x+1.383)/.600,abs(p.z-6.224)/.464);
                    float patch=smoothstep(.764,.827,worn+.108*step(.914,rim));
                    float woodgrain=WufengNoise(float2(p.x*4.2,p.z*89.0+p.y*34.1)+rough*.6);
                    a=lerp(a*(.725+.496*woodgrain),float3(.397,.243,.142)*(.67+.60*rough),.81*patch);
                } else if (kind==19) {
                    // Dark steel on the old hinge/vise has enough face value
                    // to read in close range, only the contact rims are bright.
                    float grain=WufengNoise(float2(b.x*92,b.y*12))*0.38+rough*.62;
                    a*=.735+.505*grain;
                } else if (kind==21) {
                    // Oil and dirt traces share concrete/noise at the edge.
                    // Opacity in UV0.y is interpolated across irregular rings.
                    clip(i.uv.y-.003);
                    float traffic=.55*WufengNoise(b*1.61+11.9)+.45*WufengNoise(b*6.13);
                    float smear=saturate(i.uv.y*(.76+rough*.52));
                    float3 bareMetal=workshopTop(a,b,p.y,rough);
                    float3 concrete=a*(.78+.23*rough+.31*traffic);
                    float3 skin=lerp(concrete,bareMetal,step(.70,p.y));
                    a=lerp(skin,skin*float3(.255,.235,.191),smear*.91);
                } else if (kind==23) {
                    a=workshopTop(a,b,p.y,rough);
                } else if (kind==24) {
                    a=oldDoor(a,p,facing,rough);
                } else if (kind==32) {
                    // The braces really run across the upright boards. Keep
                    // their ray direction and raised fasteners visually legible.
                    float grain=rollNoise(float2(p.y*108.5,p.z*6.2),.153);
                    float eroded=.30*WufengNoise(float2(p.y*74.0,p.z*3.5)+6.0)+.70*rough;
                    a*=.806+.198*eroded+grain;
                } else if (kind==25) {
                    // Patina is darkest in shoulders and bends; handled edges
                    // retain a subdued, greyer steel hue. No gold paint.
                    float forged=rollNoise(float2(b.x*28.9,b.y*117.1)+6.1,.16);
                    float oxidized=smoothstep(.592,.784,.62*rough+.51*WufengNoise(b*15.87));
                    a=lerp(a*(.795+.251*rough+forged),a*float3(.889,.633,.446),.67*oxidized);
                } else if (kind==26) {
                    a=wornStone(a,p,b,rough);
                } else if (kind==27) {
                    float grain=rollNoise(float2(b.x*74.7,b.y*193.1)+rough,.195);
                    float sanded=rollNoise(float2(b.x*8.1,b.y*37.0)+2.71,.154);
                    a*=.806+.141*rough+grain+sanded;
                    a=lerp(a,a*float3(.919,.932,.954),.44);
                } else if (kind==28 || kind==30) {
                    // Heavy cast paint chips in islands; fired enamel only
                    // reveals the edge of small clean scratches. Same atlas.
                    float blotches=.54*WufengNoise(b*14.1+32.42)+.46*WufengNoise(b*41.12-62.8);
                    float aged=smoothstep(kind==28?.687:.768,kind==28?.805:.872,
                            blotches+.06*WufengNoise(b*6.71));
                    float3 exposed=kind==28?float3(.181,.106,.062):float3(.240,.176,.126);
                    float body=.867+.204*rough+rollNoise(b*94.7,.046);
                    a=lerp(a*body,exposed*(.74+.48*rough),aged*(kind==28?.65:.41));
                } else if (kind==31) {
                    float worn=rollNoise(float2(b.x*18.5,b.y*191.1)+9.2,.137);
                    a*=.810+.239*rough+worn;
                } else if (kind==22) {
                    float reflected=.707+.224*rough+.105*saturate(N.y);
                    a*=reflected;
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                float day=WufengDay(1);
                float lit=WufengLit(dot(N,sun.direction),sun.shadowAttenuation*WufengCloudShade(i.ws))*WufengSunOn(sun.color);
                if(kind==13)lit=max(lit,.32*day);
                float3 outside=WufengDayLight(lit,N,sun.color)*day*1.29;
                outside=lerp(outside*float3(.72,.82,1.12),outside,day);
                float hall=step(-5.931,p.x)*step(p.x,.847)*step(4.315,p.z)*step(p.z,8.522)*step(p.y,3.665-.39*abs(p.z-6.42));
                float room=step(p.x,-2.89);
                float shed=step(1.335,p.x)*step(p.x,6.099)*step(2.42,p.z)*step(p.z,7.314)*step(p.y,2.611+.11*(p.z-2.42));
                float dusk=1-saturate(_WufengSkyDay)+.28*_WufengEvening;
                float mapped=saturate(_WFHomeContext.x);
                float frontOpen=.43+.57*saturate(_WFHomeContext.y);
                float rearOpen=.37+.63*saturate(_WFHomeContext.z);
                float upperSky=saturate(_WFHomeContext.w);
                float lamp=pool(p,float3(-1.357,2.366,6.372),3.42);
                float night=1.-saturate(_WufengSkyDay);
                float3 warp=lerp(float3(.949,.803,.640),float3(1.0,.826,.656),night);
                float bedside=0;
                float window=0;
                if (room>.5 && hall>.5)
                {
                    float direct=taskPool(p,BedSource,BedAim,localNormal,.599,.324,.869);
                    float reflect=pool(p,float3(-5.490,.860,6.718),.428)*lerp(1.,.65,mapped);
                    float shade=patchSoft(p.xy,float2(-5.38,1.23),float2(.38,.382))
                               *(1-smoothstep(.073,.240,abs(p.z-6.721)));
                    // A real warm tabletop bounce. Its reflection softens the
                    // surrounding plaster while the blue sill remains separate.
                    float wallBounce=patchSoft(p.yz,float2(.968,6.736),float2(.849,.872))
                                 *(1-smoothstep(.03,.33,abs(p.x+5.946)));
                    bedside=max(0,direct*.92+reflect+.097*wallBounce-shade*.042)*lerp(.656,1.144,night);
                    window=pool(p,float3(-4.265,1.485,8.53),.913)
                         +pool(p,float3(-3.90,1.51,4.285),.198);
                }
                float3 tableLamp=lerp(float3(1.,.779,.519)*lamp*lerp(.76,1.12,saturate(dusk)),warp*bedside,room)*_Warmth;
                float door=pool(p,float3(0,1.34,4.225),.583);
                float3 apertureCool=lerp(float3(.512,.668,.913)*door*(.46+day),
                                          float3(.461,.651,.997)*window*(.59+.82*day),room);
                float3 roomLight=lerp(float3(.381,.384,.515)*day,
                    float3(.400,.430,.551)*day+float3(.042,.045,.054)*night,room)
                    +tableLamp+apertureCool+.08*lit;
                // A soft glow across the earthen threshold at late afternoon,
                // cut by the actual jamb width. No emissive stripe on the road.
                float spill=1-smoothstep(.024,1.873,p.z-4.357);
                float aperture=1-smoothstep(.57,.796,abs(p.x+.201*(p.z-4.36)));
                roomLight+=float3(.642,.363,.171)*spill*aperture*saturate(_WufengSkyDay)*(.33+.32*_WufengEvening);
                if(mapped>.001 && hall>.5)
                {
                    float sky=saturate(_WufengSkyDay);
                    float3 ts=SafeNormalize(TransformWorldToObjectDir(sun.direction));
                    float3 sill=float3(-4.265,1.52,8.474);
                    float3 doorCenter=float3(0,1.087,4.34);
                    float3 facingWindow=sill-p;
                    float3 facingDoor=doorCenter-p;
                    float factor=saturate(WufengCloudShade(i.ws)*WufengSunOn(sun.color));
                    float shadow=lerp(.34,1.,saturate(sun.shadowAttenuation));
                    float spread=.42+.58*saturate(dot(localNormal,SafeNormalize(facingWindow)));
                    float angle=.39+.61*saturate(dot(localNormal,SafeNormalize(facingDoor)));
                    float3 realSky=max(float3(.31,.37,.40),_WufengAirColor.rgb);
                    realSky=clamp(realSky/max(.26,dot(realSky,float3(.213,.715,.072))),
                                  float3(.70,.83,.91),float3(1.15,1.18,1.28));

                    // The shifted house uses its own doorway/window visibility, not a pale point light.
                    float leftL=.738/(.81+dot(facingWindow,facingWindow))*spread*rearOpen;
                    float frontL=.572/(.81+dot(facingDoor,facingDoor))*angle*frontOpen;
                    float3 daylight=lerp(float3(.497,.588,.713)*frontL,
                                         float3(.462,.578,.740)*leftL*(.82+.18*upperSky),room);
                    daylight*=lerp(float3(1,1,1),realSky,.48)*sky;
                    float3 backRay=p+ts*(max(0.,8.477-p.z)/max(.11,ts.z));
                    float3 frontRay=p+ts*(max(0.,p.z-4.365)/max(.11,-ts.z));
                    float rearBounds=max(abs(backRay.x+4.265)/.721,abs(backRay.y-1.516)/.573);
                    float frontBounds=max(abs(frontRay.x)/.641,abs(frontRay.y-1.063)/1.067);
                    float rBeam=(1-smoothstep(.74,1.095,rearBounds))*smoothstep(.09,.34,ts.z)*spread*rearOpen;
                    float fBeam=(1-smoothstep(.76,1.14,frontBounds))*smoothstep(.09,.34,-ts.z)*angle*frontOpen;
                    float beam=lerp(fBeam*.58,rBeam,room)*shadow*factor*sky;
                    float3 newFill=lerp(float3(.354,.365,.44),float3(.383,.403,.467),room)*day;
                    newFill+=float3(.032,.046,.075)*upperSky*sky*room;
                    // Diffuse sky returns from the broad sill and nearer plaster.
                    // The toy and blanket stay readable in the shadow-facing room,
                    // without bringing back the former hot window point.
                    float bayFalloff=.94/(1.578+dot(facingWindow,facingWindow));
                    float nearSill=1-smoothstep(.84,2.64,abs(p.z-8.50));
                    float softSill=bayFalloff*(.58+.42*spread)*
                         (.71+.29*upperSky)*rearOpen*nearSill*sky*room;
                    newFill+=float3(.57,.677,.819)*lerp(float3(1,1,1),realSky,.36)*softSill;
                    float3 newRoom=newFill+daylight+tableLamp*.87+
                        lerp(float3(.49,.446,.374),float3(.685,.524,.364),_WufengEvening)*beam;
                    roomLight=lerp(roomLight,newRoom,mapped);
                }
                else if(mapped>.001)
                {
                    // Very small doorway spill on the actual repaired threshold for an evening approach.
                    float inReach=(1-smoothstep(.42,.813,abs(p.x+.112*(4.30-p.z))))*
                        step(p.z,4.311)*smoothstep(3.49,3.84,p.z)*(1-smoothstep(.065,.557,p.y));
                    outside+=float3(.249,.167,.105)*inReach*mapped*night*_Warmth;
                }
                float3 light=lerp(outside,roomLight,hall);
                float workTask=0;
                if (shed>.5) {
                    float direct=taskPool(p,BenchSource,BenchAim,localNormal,.592,.548,.885);
                    float bounce=pool(p,float3(4.338,.899,6.537),.066);
                    workTask=(direct+bounce*lerp(1.,.74,mapped))*lerp(.862,1.04,saturate(dusk));
                }
                float3 workLamp=float3(1.0,.885,.732)*workTask*_Warmth;
                light=lerp(light,outside*float3(1.127,1.104,1.115)+workLamp+day*float3(.091,.095,.113),shed);
                // Daylight bounced from the yard reaches the three red signs
                // even when their eaves are in shade. This is not self-lighting.
                if(i.uv.x<1.01 && i.uv.y>.75 && i.uv.x<.75)
                    light+=float3(.216,.171,.124)*saturate(_WufengSkyDay);
                if(hall+shed<.1) {
                    half wet,snow;
                    WufengApplyWeatherSurface(a,i.ws,N,1,wet,snow);
                }
                float contact=lerp(.43,1,smoothstep(-.12,1.05,i.col.a));
                // Short floor highlights project from measured slots, moving with the project sun.
                if(shed>.5 && day>.4) {
                    float3 dir=TransformWorldToObjectDir(sun.direction);
                    float2 roofHit=p.xz+dir.xz*(2.81+.112*(p.z-2.5)-p.y)/max(dir.y,.26);
                    float beam=0;
                    static const float2 holes[6] = {
                        float2(2.576,5.24),float2(2.737,5.54),float2(3.625,3.918),
                        float2(4.531,5.36),float2(5.373,4.54),float2(5.982,6.62)
                    };
                    [unroll] for (int k=0;k<6;k++) {
                        float2 uv=abs(roofHit-holes[k]);
                        beam+=1-smoothstep(.54,1.23,length(uv/float2(.165,.344)));
                    }
                    // The sunlight still crosses the big tin roof slots;
                    // a workbench under the lamp has more shade from the
                    // intact overhead sheets and shelf. Keep the hole
                    // beams on the engine/outer path, not as neon stripes.
                    float shelf=(1.-smoothstep(.02,.708,abs(p.y-.8)))
                               *smoothstep(6.07,6.51,p.z);
                    light+=float3(.346,.294,.222)*saturate(beam)*lit*day*(1.-.56*shelf);
                }
                // Directional fill under the porch and cool sill, no illumination outside the house.
                if(hall>.5) {
                    float edge=saturate(1-abs(p.x+2.891)*.832);
                    light+=float3(.117,.088,.061)*edge*day;
                }
                half3 c=a*light*contact;
                // Lift shadow chroma on painted metal without washing out the black tyre tread.
                c+=float3(.009,.009,.011)*lerp(.39,1,day);
                if(kind==4 || kind==2 || kind==17)c+=.025*pow(1-saturate(dot(N,V)),3.0)*day;
                c*=.86+.14*smoothstep(.0,.32,p.y);
                if(kind==4 || kind==2) c+=.032*lit*pow(saturate(dot(N,SafeNormalize(sun.direction+V))),16);
                if (kind==19 || kind==22 || (kind>=25 && kind!=32)) {
                    float3 localView=SafeNormalize(TransformWorldToObjectDir(V));
                    float3 emitPos=lerp(lerp(float3(-1.357,2.366,6.372),BedSource,room),
                                        BenchSource,shed);
                    float3 toLight=emitPos-p;
                    float3 bisect=SafeNormalize(localView+SafeNormalize(toLight));
                    float glint=saturate(dot(localNormal,bisect));
                    float grazed=1.0-saturate(dot(N,V));
                    float warmth=lerp(lerp(.28,bedside,room),workTask,shed)*_Warmth;
                    float attenuation=1.0/(.63+dot(toLight,toLight));
                    float3 highlight=float3(.157,.131,.105);
                    float hot=0;
                    if (kind==19 || kind==22) hot=pow(glint,kind==19?24.0:13.0)*.71*attenuation;
                    if (kind==25) hot=pow(glint,30.0)*.36*attenuation;
                    if (kind==27) {
                        highlight=float3(.173,.188,.201);
                        hot=pow(glint,34.0)*.53*warmth+pow(glint,10.0)*.12;
                    }
                    if (kind==28) hot=pow(glint,10.0)*.14*warmth;
                    if (kind==30) hot=(pow(glint,28.0)*.43+grazed*grazed*.12)*warmth;
                    if (kind==31) {
                        highlight=float3(.209,.209,.190);
                        hot=pow(glint,28.0)*.46*warmth+pow(glint,8.0)*.05;
                    }
                    c+=highlight*hot*saturate(hall+shed);
                    if (kind==22)
                        c+=float3(.058,.074,.087)*grazed*grazed*day;
                    if (kind==25) {
                        float outsideSpark=pow(saturate(dot(N,SafeNormalize(sun.direction+V))),28.0);
                        c+=day*float3(.066,.060,.053)*(outsideSpark*lit*.75+grazed*grazed*.31);
                    }
                    if (kind==26) {
                        float walk=patchSoft(p.xz,float2(-.058,4.048),float2(.54,.166));
                        c+=walk*float3(.041,.038,.033)*day*saturate(N.y)*(.38+.62*lit);
                    }
                }
                c=WufengAir(c,distance(_WorldSpaceCameraPos,i.ws),unity_FogColor.rgb,day);
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "RailwayRenaissance/AnimeInterior/SHADOWCASTER"
        UsePass "RailwayRenaissance/AnimeInterior/DEPTHONLY"
        UsePass "RailwayRenaissance/AnimeInterior/DEPTHNORMALS"
    }
}
