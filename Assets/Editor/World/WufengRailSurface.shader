// CorridorTrackMeshGenerator UV contract: rail U wraps its 12 faces; sleeper U spans 2.50 m;
// bed V is continuous chainage * .45. No terrain, shared material, alignment, or physics edits.
Shader "Railway/Wufeng/RailClosework"
{
    Properties
    {
        _BaseMap("Source plate", 2D) = "white" {}
        _Kind("Rail / seat / keeper / pad / bed / inlay", Float) = 0
        [HideInInspector]_Cull("Cull", Float) = 2
        [HideInInspector]_Cutoff("Opaque", Float) = 0
        [HideInInspector]_WFStationAnchor("Surveyed station datum", Vector) = (0,0,0,0)
        [HideInInspector]_WFStationAxes("Station forward / right", Vector) = (0,-1,1,0)
        [HideInInspector]_WFStationBand("Station span / blend / enable", Vector) = (-32,35,7,0)
        [HideInInspector]_WFReopenHistory("Editor local contact history", 2D) = "black" {}
        [HideInInspector]_WFReopenSettings("Enable, movement, pulse radius and cap",Vector) = (0,0,.86,.0024)
        [HideInInspector]_WFReopenAxles("Actual lead axle coordinates",Vector) = (9000,9000,9000,9000)
        [HideInInspector]_WFReopenBallast("Clean ballast, independent of steel",Float) = 0
        [HideInInspector]_WFReopenTimber("Optional retained timber samples",Float) = 0
        [HideInInspector]_WFShapeFinish("Local station contact and surface shaping",Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _Kind;
            float _Cull;
            float _Cutoff;
            float4 _WFStationAnchor;
            float4 _WFStationAxes;
            float4 _WFStationBand;
            float4 _WFReopenSettings;
            float4 _WFReopenAxles;
            float _WFReopenBallast;
            float _WFReopenTimber;
            float _WFShapeFinish;
        CBUFFER_END
        float2 StationPlane(float3 ws)
        {
            float2 d=ws.xz-_WFStationAnchor.xz;
            return float2(dot(d,_WFStationAxes.xy),dot(d,_WFStationAxes.zw));
        }
        struct Attributes
        {
            float4 pos : POSITION;
            float3 norm : NORMAL;
            float2 uv : TEXCOORD0;
            half4 paint : COLOR;
            uint id : SV_VertexID;
        };
        struct Out
        {
            float4 pos : SV_POSITION;
            float3 ws : TEXCOORD0;
            half3 norm : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half4 paint : TEXCOORD3;
            float fog : TEXCOORD4;
            float lateral : TEXCOORD5;
        };
        Out Vert(Attributes a)
        {
            Out o;
            // Existing sleeper belly is buried 10 mm at mid-span, both ends by 2 mm. Lift the buried
            // profile stations on the visual shell only. The four seat stations, pads and running rails stay put.
            if (_Kind == 1)
            {
                float belly = 1.0 - step(.002,abs(a.uv.x-.8125));
                float end = 1.0 - step(.002,min(min(abs(a.uv.x),abs(a.uv.x-1.625)),abs(a.uv.x-.24)));
                a.pos.y += belly*.019 + end*.015;
            }
            // Each bed section has five separate four-vertex quads with U restarting at each edge.
            // Reassemble a *continuous signed* distance across the source seam, even on superelevated curves.
            o.lateral = 0;
            // A single cast tie is six profile bays (three quads each) plus two end caps.
            if (_Kind == 1) o.lateral = (float)(a.id / 80u);
            if (_Kind == 4)
            {
                uint band = (a.id % 20u) / 4u;
                float u = a.uv.x;
                if (band == 0u) o.lateral = lerp(-3.22,-1.92,u);
                else if (band == 1u) o.lateral = lerp(-1.92,-1.74,u/.28);
                else if (band == 2u) o.lateral = (u/3.4-.5)*3.48;
                else if (band == 3u) o.lateral = lerp(1.74,1.92,u/.28);
                else o.lateral = lerp(1.92,3.22,u);
            }
            o.ws = TransformObjectToWorld(a.pos.xyz);
            // At most one candidate every 2.5 m; bounded 0.86 m either side of each actual
            // axle (no ejection, no motion in physics, no new draw calls or rigidbodies).
            if(_Kind==5 && a.paint.a>.085 && a.paint.a<.115 && _WFReopenSettings.x>.5 && _WFReopenSettings.y>.002)
            {
                float chain=StationPlane(o.ws).x;
                // All vertices on one chip share the bin origin, so this is a small
                // translation of the whole mesh fragment, not per-corner deformation.
                float s=floor(chain/2.5)*2.5+1.56;
                float4 d=abs(s-_WFReopenAxles);
                float nearest=min(min(d.x,d.y),min(d.z,d.w));
                float pulse=(1-smoothstep(.06,_WFReopenSettings.z,nearest))*
                    (1-smoothstep(5,13,distance(o.ws,_WorldSpaceCameraPos)))*_WFReopenSettings.y;
                float phase=_Time.y*45+s*19.0;
                o.ws.y+=sin(phase)*pulse*_WFReopenSettings.w;
                o.ws.x+=cos(phase*.77)*pulse*_WFReopenSettings.w*.19;
            }
            o.pos = TransformWorldToHClip(o.ws);
            o.norm = TransformObjectToWorldNormal(a.norm);
            o.uv = a.uv;
            o.paint = a.paint;
            o.fog = ComputeFogFactor(o.pos.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "RailForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_WFReopenHistory); SAMPLER(sampler_WFReopenHistory);
            TEXTURE2D(_WufengSnowTrailMap);
            float4 _WufengSnowTrailRect;
            float _WufengSnowTrailOn;

            // With 20 stones/m at K8+200, multiplying a float lattice by large constants loses
            // the fractional bits entirely. Hash signed cell *integers*, not fractional world positions.
            uint RailHash(int2 key)
            {
                uint h = asuint(key.x)*0x8da6b343u ^ asuint(key.y)*0xd8163841u;
                h = (h ^ (h >> 16u)) * 0x7feb352du;
                h = (h ^ (h >> 15u)) * 0x846ca68bu;
                return h ^ (h >> 16u);
            }
            float Grain(int2 cell) { return (RailHash(cell) >> 8u) * (1.0/16777216.0); }
            float2 Pair(int2 key)
            {
                uint h = RailHash(key);
                return float2(h & 65535u, h >> 16u) * (1.0/65536.0);
            }
            float RailNoise(float2 p)
            {
                int2 cell = (int2)floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Grain(cell),Grain(cell+int2(1,0)),f.x),
                            lerp(Grain(cell+int2(0,1)),Grain(cell+int2(1,1)),f.x),f.y);
            }

            half LocalStation(float3 ws)
            {
                if (_WFStationBand.w < .5) return 0;
                float2 local=StationPlane(ws);
                float s=local.x,r=local.y;
                half front=smoothstep(_WFStationBand.x,_WFStationBand.x+_WFStationBand.z,s);
                half back=1-smoothstep(_WFStationBand.y-_WFStationBand.z,_WFStationBand.y,s);
                // +R side meets the platform; −R feathers onto a dirt shoulder, short of the other track.
                return front*back*smoothstep(-3.17,-2.14,r)*(1-smoothstep(1.71,2.13,r));
            }

            half3 Steel(float2 uv, float3 ws, half3 n, float px, half station, half contact, out half top)
            {
                float u = uv.x/.35, s = uv.y*2.0;
                float scale = RailNoise(ws.xz*1.21 + ws.y*4.31);
                float patina = RailNoise(float2(s*4.6,ws.y*19.7));
                half3 rust = lerp(half3(.125,.104,.098),half3(.317,.213,.150),scale*.52+patina*.48);
                rust *= lerp(.77,1.11,saturate(n.y*.48+.55));
                // The return side has a U seam to 0, so classify the flat crown by normal as well.
                top = step(.996,n.y)*step(u,1.001);
                float edge = abs(u-.5)*2;
                float groove = smoothstep(.73,.994,edge);
                float scratch = (RailNoise(float2(u*35,s*1.7))-.5)*(1-smoothstep(.001,.008,px));
                half3 tread = lerp(half3(.504,.574,.681),half3(.63,.650,.676),scale);
                tread *= .96 + .08*patina + scratch*.18;
                tread = lerp(tread,half3(.247,.230,.212),groove*.88);
                float join = abs(frac(s/25.0+.5)-.5)*25.0;
                float seam = (1-smoothstep(.001,.0035+min(px,.005),join)) * (1-smoothstep(.004,.03,px));
                float jointGrime = (1-smoothstep(.22,.49,join))*smoothstep(.27,.83,patina);
                float millScale = (RailNoise(float2(s*64.0,ws.y*123.0))-.5)*(1-smoothstep(.002,.026,px));
                rust *= (1-.20*jointGrime) * (1+millScale*.19);
                if(station>.001h)
                {
                    // A satin rail body with irregular oxidation strata, not a painted orange strip.
                    float run=RailNoise(float2(s*1.21,(ws.y-_WFStationAnchor.y)*23.8));
                    float runFine=RailNoise(float2(s*13.2, (ws.y-_WFStationAnchor.y)*147.0));
                    float roughPits=(runFine-.5)*(1-smoothstep(.003,.020,px));
                    float layer=smoothstep(.24,.80,run*.67+patina*.33);
                    half3 stratified=lerp(half3(.105,.100,.099),half3(.285,.178,.126),layer);
                    stratified*=(.86+.22*scale)*(1-.18*jointGrime)*(1+.17*roughPits);
                    if(top>.5h)
                    {
                        // Compress the visible wheel contact width on the existing 65 mm crown.
                        // Long hairlines disappear before a pixel to avoid glitter at player distance.
                        float crosswise=abs(u-.5+(scale-.5)*.049);
                        half polish=1-smoothstep(.23,.389,crosswise);
                        float hair=(RailNoise(float2(u*67,s*.83))-.5)*(1-smoothstep(.0014,.009,px));
                        half3 bloomless=lerp(half3(.336,.354,.367),half3(.433,.445,.451),run);
                        bloomless*=(.93+.091*scale+.119*hair);
                        half3 shoulder=lerp(half3(.235,.218,.202),half3(.337,.300,.259),run);
                        if(contact>=0)
                        {
                            half damp=saturate(_WufengWetness);
                            half3 idle=lerp(half3(.118,.104,.091),half3(.202,.171,.135),run*.86);
                            half3 wiped=lerp(bloomless,bloomless*1.23,saturate(contact));
                            // Damp top looks muted but is still contacted. Never change the rusted web.
                            bloomless=lerp(idle,wiped,sqrt(saturate(contact))) *
                                lerp(half3(1,1,1),half3(.63,.70,.78),damp*.78);
                        }
                        tread=lerp(tread,lerp(shoulder,bloomless,polish),station);
                    }
                    rust=lerp(rust,stratified,station);
                }
                return lerp(rust,tread,top) * (1-.71*seam);
            }

            half3 Concrete(float2 uv, float3 ws, half3 n, float px, float index, half station)
            {
                float x = abs(uv.x/.65-1.25);
                float grains = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,ws.xz*2.68).r;
                float wash = RailNoise(ws.xz*.79) * .58 + RailNoise(ws.xz*4.36)*.42;
                float grit = (RailNoise(ws.xz*136.3)-.5)*(1-smoothstep(.002,.013,px));
                float casting = Grain(int2((int)round(index), 8937));
                float pits = smoothstep(.74,.94,grit+.5);
                float seat = 1-smoothstep(.083,.29+wash*.054,abs(x-.75));
                float border = smoothstep(.088,.111,abs((uv.y-.11))) * smoothstep(.94,.99,n.y);
                half3 body = lerp(half3(.31,.30,.29),half3(.585,.565,.505),wash);
                body *= .842 + .19*casting + (grains-.199)*.54 + grit*.164 - .137*pits;
                body *= .72 + .28*saturate(n.y);
                body *= 1 - border*(.125+.095*wash);
                half3 finish=lerp(body,body*half3(.76,.65,.55),seat*(.46+.53*wash));
                if(station>.001h)
                {
                    float dirt=smoothstep(.34,.76, RailNoise(ws.xz*9.55)*.67+wash*.33);
                    float tip=smoothstep(.91,1.18,x)*dirt;
                    float worn=RailNoise(ws.xz*28.9)*(1-smoothstep(.009,.039,px));
                    half3 stone=finish*half3(.99,1.016,1.04) *
                        (1-.10*tip-.087*seat*dirt + worn*.062);
                    finish=lerp(finish,stone,station);
                }
                if(station>.01h && _WFReopenSettings.x>.5 && _WFReopenTimber>.5)
                {
                    float2 local=StationPlane(ws);
                    // Two demonstration samples only. Native concrete remains everywhere else.
                    float first=abs(local.x-21.875), second=abs(local.x-24.375);
                    if(min(first,second)<.149)
                    {
                        float drift=RailNoise(float2(local.y*2.71,local.x*22));
                        float fibre=RailNoise(float2(local.y*5.4,local.x*164+drift*4.2));
                        float close=1-smoothstep(.005,.036,px);
                        float knots=RailNoise(float2(local.y*7.9,local.x*16));
                        half3 fresh=lerp(half3(.195,.123,.077),half3(.347,.243,.158),
                            .49*drift+.51*fibre);
                        float endRot=smoothstep(.82,1.23,abs(local.y))*smoothstep(.40,.72,knots*.6+.4*drift);
                        float split=smoothstep(.65,.76,fibre)*smoothstep(.73,1.17,abs(local.y))*close;
                        half3 old=lerp(fresh*half3(.85,.98,1.10),half3(.071,.089,.072),endRot*.75);
                        old*=1-.63*split;
                        bool changedOne=_WFReopenTimber>1.5 && second<first;
                        finish=lerp(finish,(changedOne?fresh:old)*(.92+.18*n.y),station);
                    }
                }
                return finish;
            }

            // Angular crushed faces at a consistent world-space grain. Fade to the native mineral under-paint
            // *before* individual chips are smaller than a pixel. Do not depend on a tangent stream (none authored).
            half3 Chips(float2 w, half3 original, inout half3 normal, float visible, float locality, float shoulder, half shape)
            {
                float2 p = mul(float2x2(.917,-.398,.398,.917), w) * float2(19.2,22.4);
                p += .30*(float2(RailNoise(w*14.6),RailNoise(w*17.3+9.54))-.5);
                if(locality>.001)
                {
                    float size=RailNoise(w*1.28);
                    p += locality*(float2(RailNoise(w*.8),RailNoise(w*1.1+9.4))-.5)*1.17;
                    p += locality*(float2(RailNoise(w*31.7+8.3),RailNoise(w*42.1))-.5)*.32;
                    p += locality * float2(shoulder*(size-.5)*1.54, (size-.5)*.41);
                }
                float2 cell = floor(p), local = frac(p);
                float closest = 8, other = 8;
                float2 face = 0, id = 0;
                [unroll] for (int y=-1; y<=1; ++y)
                [unroll] for (int x=-1; x<=1; ++x)
                {
                    float2 node = float2(x,y);
                    float2 h = Pair((int2)(cell+node))*.88+.06;
                    float2 rel = node+h-local;
                    float d = dot(rel,rel);
                    if (d < closest) { other = closest; closest = d; face = rel; id = cell+node; }
                    else other = min(d,other);
                }
                float tone = Grain((int2)id + int2(91,-713));
                float2 tilt = Pair((int2)id + int2(317,592))-.5;
                float gap = sqrt(other)-sqrt(closest);
                float facet = smoothstep(-.04,.04,dot(tilt,face));
                float rim = smoothstep(.003,.08,gap);
                half3 stone = lerp(half3(.151,.172,.210),half3(.408,.4,.365),tone);
                stone *= (.81+lerp(.24,.18,locality)*facet)*lerp(.67+.33*rim,.78+.22*rim,locality);
                stone *= 1 + (.087*facet)*(1-smoothstep(.10,.27,gap));
                float2 breakNormal = tilt*.65 - face*(1-rim)*.93;
                if(shape>.001h)
                {
                    // One broken/mineral facet and a separate recessed joint. This
                    // uses the existing two nearest chips, not another texture or scan.
                    float across = dot(tilt,face);
                    float wedge = smoothstep(-.077,.032,across + (tone-.5)*.040);
                    float lip = smoothstep(.005,lerp(.057,.102,tone),gap);
                    // Ignore many fine seams and let the dark cuts sit on one side of a few
                    // grains only. Full dark cell outlines read as patio paving.
                    float cleft = (1-lip)*lerp(.16,.41,smoothstep(-.06,.12,across+(tone-.5)*.18));
                    cleft *= (1-.67*shoulder)*lerp(.39,1.0,smoothstep(.20,.75,tone));
                    half3 mineralFace = lerp(half3(.92,.96,1.025),half3(1.058,1.041,1.005),wedge);
                    stone *= lerp(half3(1,1,1),mineralFace*(1-cleft+.055*lip*wedge),shape);
                    float2 slope = tilt*(.52+.76*wedge) - face*cleft*2.97;
                    breakNormal = lerp(breakNormal,slope,shape*(.77-.26*shoulder));
                }
                normal = normalize(normal + half3(breakNormal.x,.0,breakNormal.y) * visible);
                return lerp(original,stone,visible);
            }

            half3 Ballast(float2 uv, float3 ws, inout half3 n, float px, float x, half station, half shape)
            {
                float s = uv.y/.45;
                float grainVisibility = 1-smoothstep(.008,.047,px);
                float stain = RailNoise(ws.xz*.36)*.55 + RailNoise(ws.xz*1.73)*.45;
                float lichen = RailNoise(ws.xz*2.71) * .65 + RailNoise(ws.xz*10.24)*.35;
                float mineral = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,ws.xz*1.385).r;
                half3 col = lerp(half3(.176,.19,.216),half3(.337,.333,.298),saturate((mineral-.074)*4.6));
                // Soften the sharp edge of the ballast casting without touching the mesh or its collider.
                float slope = smoothstep(1.74,2.4,x);
                n = normalize(lerp(n,half3(0,1,0),smoothstep(1.52,1.92,x)*(.64-.45*slope)));
                if (grainVisibility > .002) col = Chips(ws.xz,col,n,grainVisibility*.88,station,smoothstep(1.14,2.57,x),shape);
                float track = 1-smoothstep(.055,.37+stain*.12,abs(x-.75));
                float d = abs(frac(s/.625+.5)-.5)*.625;
                float rib = (1-smoothstep(.080,.161,d)) * (1-smoothstep(1.16,1.31,x));
                float occlusion = rib*(1-smoothstep(.025,.125,px));
                col *= 1-.30*occlusion;
                col *= .95 + .10*RailNoise(ws.xz*36.7)*grainVisibility;
                col *= lerp(half3(1,1,1),half3(.93,.77,.64),track*(.75+stain*.25));
                col *= .865+.245*stain;
                // Mineral shoulder softens first to smaller grit and then to the same earthy palette as the verge.
                half3 earth = lerp(half3(.22,.164,.110),half3(.424,.335,.229),stain);
                earth = lerp(earth,half3(.148,.195,.073),smoothstep(.57,.77,lichen*.63+stain*.37));
                float toe = x + (stain-.5)*.62 + (lichen-.5)*.60 + (mineral-.18)*.21;
                float dirt = smoothstep(1.49,2.53,toe)*.89;
                earth = lerp(earth,half3(.316,.367,.222),smoothstep(2.04,2.47,toe)*.61);
                if(station>.001h)
                {
                    // Coarser ballast is strongest in the centre; fine grains
                    // and fixed earth pockets interrupt shoulder bands before they meet the terrain.
                    float pockets=RailNoise(ws.xz*2.46)*.78+RailNoise(ws.xz*8.7)*.22;
                    float fines=(RailNoise(ws.xz*126.5)-.5)*(1-smoothstep(.004,.020,px));
                    float plume=smoothstep(1.24,2.51,toe+(pockets-.5)*.51);
                    dirt=lerp(dirt,max(dirt,plume*(.54+pockets*.30)),station);
                    earth=lerp(earth,earth*half3(.93,1.012,1.055),station);
                    col*=1+station*(fines*.093+(pockets-.5)*.231);
                }
                half3 surface=lerp(col, earth*(.74 + mineral*1.28), dirt);
                if(station>.001h && _WFReopenSettings.x>.5)
                {
                    float fines=RailNoise(ws.xz*6.53)*.61+RailNoise(ws.xz*25.91)*.39;
                    float plugged=smoothstep(.29,.72,fines)*(.79+.21*slope);
                    half3 brown=lerp(half3(.113,.105,.090),half3(.213,.182,.138),stain);
                    half3 poor=lerp(surface,brown,plugged*.83);
                    float exposed=smoothstep(.28,.78,fines*.65+mineral*.35);
                    half3 clean=lerp(surface*half3(.88,.93,1.01),
                        surface*half3(1.14,1.16,1.19),exposed);
                    clean=lerp(clean,earth*(.74+mineral*1.28),dirt*.49);
                    surface=lerp(surface,lerp(poor,clean,_WFReopenBallast),station);
                }
                return surface;
            }

            // Real surveyed stations (sleeper pitch .625 m, rail half span .75 m),
            // no new shadow casters. Subpixel AO is suppressed near the Play view
            // horizon so neither fine grit nor a repeating tie mask turns into moire.
            half StationMicroShape(Out i, float px, half top, half3 lightDir, float3 faceNormalWS,
                inout half3 n, inout half3 pigment, out half relief, out half metalResponse)
            {
                float2 datum=StationPlane(i.ws);
                float x=abs(datum.y), rail=abs(x-.75);
                float ds=(frac((datum.x+_WFStationAnchor.w)/.625+.5)-.5)*.625;
                float tieWidth=lerp(.086,.103,smoothstep(.19,.69,x))-.020*smoothstep(.96,1.25,x);
                float cls=1-smoothstep(.013,.077,px);
                float broad=1-smoothstep(.040,.145,px);
                float3 fwd=float3(_WFStationAxes.x,0,_WFStationAxes.y);
                float3 side=float3(_WFStationAxes.z,0,_WFStationAxes.w);
                relief=0; metalResponse=0;
                if(_Kind==4)
                {
                    float tieMask=1-smoothstep(1.196,1.338,x);
                    // Under the shoulder of the native trapezoid (base flares).
                    // Only the exposed fringe remains visible around the sleeper.
                    float occlTie=(1-smoothstep(tieWidth+.030,tieWidth+.113,abs(ds)))*tieMask;
                    float softOffset=clamp(-dot(lightDir,fwd)/max(lightDir.y,.31)*.029,-.053,.053);
                    float castTie=(1-smoothstep(tieWidth+.017,tieWidth+.074,abs(ds-softOffset)))*tieMask;
                    float across=(1-smoothstep(.055,.114,rail));
                    float plate=(1-smoothstep(.096,.196,rail))*(1-smoothstep(.077,.152,abs(ds)));
                    // Analytical contact, not a claim of changing light sources/shadow maps.
                    relief=.41;
                    return (occlTie*.37+broad*(castTie*.12*saturate(lightDir.y*1.8)+across*.225+plate*.205))*broad;
                }
                if(_Kind==1)
                {
                    // Match the existing beveled section; only the material normal is shaped.
                    bool isTop=n.y>.88h;
                    if(isTop)
                    {
                        float rim=smoothstep(tieWidth-.014,tieWidth+.008,abs(ds))*cls;
                        float tip=smoothstep(1.223,1.251,x)*cls;
                        n=SafeNormalize(n+fwd*rim*sign(ds)*.37+side*tip*sign(datum.y)*.35);
                    }
                    else
                    {
                        // Native shade normal is lifted toward the sky. Use part
                        // of the true tapered side normal to give the flank depth.
                        float3 geom=SafeNormalize(faceNormalWS);
                        geom*=dot(geom,n)<0 ? -1 : 1;
                        if(dot(geom,geom)>.2) n=SafeNormalize(lerp(n,geom,.58));
                        float drop=smoothstep(.016,.059,abs(ds)-tieWidth);
                        pigment*=1-.215*drop;
                    }
                    relief=isTop ? .19h : .49h;
                    float pad=(1-smoothstep(.052,.172,rail))*(1-smoothstep(.074,.115,abs(ds)));
                    float lip=(1-smoothstep(.006,.062,abs(abs(ds)-tieWidth)))*.09;
                    return pad*.37*broad+lip*broad;
                }
                if(_Kind==0 && top<.5h)
                {
                    float u=i.uv.x/.35;
                    float web=max(smoothstep(2.32,3.48,u)*(1-smoothstep(3.91,4.68,u)),
                        smoothstep(8.63,9.23,u)*(1-smoothstep(9.63,10.78,u)));
                    float bevel=max(1-smoothstep(.16,.59,abs(u-1.79)),1-smoothstep(.16,.59,abs(u-10.81)));
                    float rough=RailNoise(float2((datum.x+_WFStationAnchor.w)*5.7,i.ws.y*75));
                    pigment*=1-.21*web + bevel*(.023+rough*.20);
                    metalResponse=bevel*(.56+rough*.39);
                    relief=.19h;
                    return web*.19+(1-smoothstep(.048,.166,abs(ds)))*.08;
                }
                if(_Kind==2 || (_Kind==5 && i.paint.a>.145 && i.paint.a<.875))
                {
                    float rust=RailNoise(i.ws.xz*41.0+i.ws.y*13.0);
                    float up=smoothstep(.33,.91,n.y);
                    // Quiet tops and worn edges, dark steel on the undercut.
                    pigment *= lerp(.78,1.13,up) * lerp(.84,1.14,rust) * (1+.12*up*cls);
                    metalResponse=up*smoothstep(.31,.81,rust)*.82;
                    relief=.47h;
                    return lerp(.20,.048,up);
                }
                if(_Kind==3) return .12;
                return 0;
            }

            half4 Frag(Out i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.norm);
                if (_Kind == 0 && !front) n = -n;
                float3 dwx = ddx(i.ws), dwy = ddy(i.ws);
                float2 dx = dwx.xz, dy = dwy.xz;
                float px = sqrt(max(dot(dx,dx),dot(dy,dy)));
                half3 pigment;
                half station=LocalStation(i.ws);
                half shape=station*_WFShapeFinish;
                half contact=-1;
                if(_Kind==0 && station>.001h && _WFReopenSettings.x>.5)
                {
                    float s=StationPlane(i.ws).x;
                    contact=SAMPLE_TEXTURE2D(_WFReopenHistory,sampler_WFReopenHistory,
                        float2(saturate((s+32)/67.5),.5)).r;
                }
                half top = 0, metal = 0;
                if (_Kind == 0)
                {
                    pigment = Steel(i.uv,i.ws,n,px,station,contact,top);
                    metal = .27+.73*top;
                }
                else if (_Kind == 1) pigment = Concrete(i.uv,i.ws,n,px,i.lateral,station);
                else if (_Kind == 2)
                {
                    float oil = RailNoise(i.ws.xz*3.7);
                    pigment = lerp(half3(.063,.054,.047),half3(.154,.108,.081),oil);
                    metal = .39;
                }
                else if (_Kind == 3) pigment = half3(.026,.024,.024);
                else if (_Kind == 4)
                {
                    float average = sqrt(abs(dx.x*dy.y-dx.y*dy.x));
                    pigment = Ballast(i.uv,i.ws,n,.32*px+.68*average,abs(i.lateral),station,shape);
                }
                else { pigment = i.paint.rgb; metal = (.14 < i.paint.a && i.paint.a < .88) ? .43 : 0; }

                // Keep crown/contact history as authored. The local improvement is depth on
                // the other faces, not extra brightness on the entire rail head.
                half ao=0, relief=0, metalResponse=0;
                if(shape>.001h)
                {
                    half3 microN=n, microPigment=pigment;
                    ao=StationMicroShape(i,px,top,_WufengSunDir.xyz,cross(dwy,dwx),microN,microPigment,relief,metalResponse);
                    n=SafeNormalize(lerp(n,microN,shape));
                    pigment=lerp(pigment,microPigment,shape);
                }
                half wet, snow;
                WufengApplyWeatherSurface(pigment,i.ws,n,1-top*.88,wet,snow);
                if (_WufengSnowTrailOn > .5 && snow > .01)
                {
                    float2 uv = (i.ws.xz-_WufengSnowTrailRect.xy)*_WufengSnowTrailRect.zw;
                    if (all(uv>=0) && all(uv<=1))
                        pigment *= 1 - SAMPLE_TEXTURE2D(_WufengSnowTrailMap,sampler_BaseMap,uv).r*snow*.36;
                }
                half3 view = GetWorldSpaceNormalizeViewDir(i.ws);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadows = ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 shadows = TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun = GetMainLight(shadows);
                half facing = dot(n,sun.direction);
                half lit = WufengLit(facing, sun.shadowAttenuation * WufengCloudShade(i.ws)) * WufengSunOn(sun.color);
                half day = WufengDay(1.0);
                half3 light = lerp(SampleSH(n),WufengDayLight(lit,n,sun.color),day);
                light += sun.color*lit*(1-day);
                #ifdef _ADDITIONAL_LIGHTS
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.ws;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
                        light += l.color*l.distanceAttenuation*l.shadowAttenuation*saturate(dot(n,l.direction));
                    LIGHT_LOOP_END
                #endif
                half nh = saturate(dot(n,SafeNormalize(sun.direction+view)));
                half grazes=1-saturate(dot(n,view));
                half glint=metal * (.31*pow(nh,44)+.086*grazes)*lit;
                if(_Kind==0 && top>.5h)
                {
                    glint=lerp(glint,metal*(.115*pow(nh,27)+.052*grazes)*lit,station);
                    if(contact>=0)glint*=lerp(1,lerp(.42,1.16,contact)*(1-.59*wet),station);
                }
                half3 col = pigment*light + sun.color*glint*(1-snow);
                if(shape>.001h)
                {
                    // Ridged/rough surface reflections are small and broad. Preserve the
                    // sun tint in clear weather and the existing sky fill in wet shade.
                    half occlusion=ao*shape*(1-snow*.75h);
                    half diffuseForm=lerp(.665h,1.075h,saturate(facing*.82h+.22h));
                    half mask=relief*shape*(1-snow*.74h);
                    col*= (1-occlusion*.69h)*lerp(1,diffuseForm,mask*saturate(lit+.28h-wet*.16h));
                    half exposed=smoothstep(.38h,.96h,n.y);
                    half3 skyFill=min(max(_WufengAmbientFill.rgb,0),.81h)*day;
                    col+= pigment*skyFill*exposed*(1-occlusion)*
                        mask*(.096h+.17h*wet)*(1-lit*.89h);
                    col+=sun.color*pow(nh,17.0h)*metalResponse*shape*lit*
                        (.032h-.019h*wet)*(1-snow);
                }
                half wetHighlight=contact>=0 && top>.5h?lerp(1,.42,station):1;
                // Porous ballast and concrete hold water, but most are not shiny
                // puddles. Keep their broad grazing return very soft in the preview.
                if(_Kind==1 || _Kind==4) wetHighlight*=lerp(1,.67h,shape*(1-snow));
                col += WufengWeatherSpecular(n,view,sun.direction,sun.color,wet,snow)*day*.6*wetHighlight;
                col = WufengAir(col,distance(i.ws,_WorldSpaceCameraPos),unity_FogColor.rgb,day);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Out p):SV_TARGET { return p.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment DepthNormal
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormal(Out p):SV_TARGET
            {
                half3 n = NormalizeNormalPerPixel(p.norm);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        // Only the original rails cast shadows. They are not displaced.
        UsePass "RailwayRenaissance/AnimeInterior/SHADOWCASTER"
    }
}
