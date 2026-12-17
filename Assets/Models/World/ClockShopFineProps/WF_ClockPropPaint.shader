Shader "Railway/Wufeng/ClockPropPaint"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Metal ("Soft metal", Range(0,1)) = 0
        _Rough ("Wear roughness", Range(0,1)) = .55
        _Linen ("Weave strength", Range(0,1)) = 0
        _Glow ("Restrained opal glow", Range(0,1)) = 0
        _VermilionDarkResponse ("After-dark vermilion; sign chisel rim only", Range(0,1)) = 0
        _PlaqueWood ("The hand-shaped lintel board only", Range(0,1)) = 0
        _PlaqueFibreMode ("Original authored face, end grain and brush data", Range(0,1)) = 0
        [NoScaleOffset] _ClockPlaqueFibre ("Long fibre R, relief G, end grain B, brush A", 2D) = "gray" {}
        _VermilionNightTint ("Previous night color reference; not the new pigment albedo", Color) = (.616,.286,.220,1)
        _BoardStyle ("Workshop board family", Range(0,3)) = 0
        _CasedShade ("Cased green glass", Range(0,1)) = 0
        _LimeWall ("Existing lime wash", Range(0,1)) = 0
        _Varnish ("Room wood sheen restraint", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Metal;
            half _Rough;
            half _Linen;
            half _Glow;
            half _VermilionDarkResponse;
            half _PlaqueWood;
            half _PlaqueFibreMode;
            half4 _VermilionNightTint;
            half _BoardStyle;
            half _CasedShade;
            half _LimeWall;
            half _Varnish;
        CBUFFER_END
        TEXTURE2D(_ClockPlaqueFibre);
        SAMPLER(sampler_ClockPlaqueFibre);
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 encodedWear : COLOR;
            float2 uv : TEXCOORD0;
        };
        ENDHLSL
        Pass
        {
            Name "Repair bench lit detail"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToSurface
            #pragma fragment Surface
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                half3 n : TEXCOORD1;
                half3 wear : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };
            Varyings ToSurface(Attributes v)
            {
                Varyings o;
                o.w=TransformObjectToWorld(v.positionOS.xyz);
                o.pos=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(v.normalOS);
                o.wear=v.encodedWear.rgb;
                o.uv=v.uv;
                return o;
            }
            half3 Spec(Light l,half3 n,half3 v)
            {
                half3 h=SafeNormalize(l.direction+v);
                half vdot=saturate(dot(n,l.direction));
                half exponent=lerp(lerp(71,14,_Rough),27,_CasedShade);
                half strength=lerp(.076,.44,_Metal)*pow(saturate(dot(n,h)),exponent);
                return l.color*l.distanceAttenuation*l.shadowAttenuation*vdot*strength;
            }
            half3 Diff(Light l,half3 n)
            {
                return l.color*l.distanceAttenuation*l.shadowAttenuation*
                       saturate(.8*dot(n,l.direction)+.12)*lerp(.72,.58,_Metal);
            }

            float MineralHash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float MineralField(float2 p)
            {
                float2 root=floor(p), sub=frac(p);
                sub=sub*sub*(3-2*sub);
                return lerp(lerp(MineralHash(root),MineralHash(root+float2(1,0)),sub.x),
                           lerp(MineralHash(root+float2(0,1)),MineralHash(root+1),sub.x),sub.y);
            }
            // Mip estimates use the actual projected surface footprint. We do not add any global
            // sharpness bias, and the narrow relief naturally tapers as the player steps back.
            half4 PlaqueSample(float2 st)
            {
                return SAMPLE_TEXTURE2D_GRAD(_ClockPlaqueFibre,sampler_ClockPlaqueFibre,st,ddx(st),ddy(st));
            }
            half3 BumpedFibre(half3 flat, float3 world, float metres)
            {
                float3 bx=ddx(world),by=ddy(world);
                float3 right=cross(by,(float3)flat),up=cross((float3)flat,bx);
                float det=dot(bx,right);
                if(abs(det)<1e-9)return flat;
                float3 d=sign(det)*(ddx(metres)*right+ddy(metres)*up)/max(abs(det),1e-9);
                float m=length(d);
                // Matte wood has fibre relief, not pixel-width polished grooves.
                d*=min(1.0,.23/max(.000001,m));
                return (half3)normalize((float3)flat-d);
            }
            half4 Surface(Varyings o) : SV_Target
            {
                half3 n=normalize(o.n);
                half3 fibre=half3(.57h,.56h,0);
                if(_PlaqueFibreMode>.5h && _PlaqueWood>.5h)
                {
                    // The sign export's local axes are length X, grain height Y and thickness Z.
                    // End grain is sampled in the thickness–height cross section, not smeared
                    // over a side using the front UV.
                    float3 a=TransformWorldToObject(o.w);
                    half3 orientation=abs(TransformWorldToObjectDir(n));
                    float longV=a.y+orientation.y*.29*(a.z+.035);
                    float2 faceUV=float2(.5+a.x/1.64,.5+longV/.426);
                    float2 endUV=float2(.5+a.z/.094,.5+a.y/.426);
                    half4 face=PlaqueSample(faceUV);
                    half4 cut=PlaqueSample(endUV);
                    half endWeight=(half)smoothstep(.37,.84,orientation.x);
                    fibre=half3(lerp(face.r,cut.b,endWeight),lerp(face.g,cut.b,endWeight),endWeight);
                    float2 d=max(abs(ddx(faceUV)),abs(ddy(faceUV)))*float2(1024,256);
                    half smoothDetail=1-smoothstep(1.25h,4.2h,(half)max(d.x,d.y));
                    smoothDetail=lerp(smoothDetail,.84h,endWeight);
                    n=BumpedFibre(n,o.w,(fibre.g-.56h)*.00034*smoothDetail);
                }
                half3 v=normalize(_WorldSpaceCameraPos-o.w);
                half3 a=max(half3(.39,.38,.35),SampleSH(n)*.56);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(o.w));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(o.w);
                #endif
                Light key=GetMainLight(shadowCoord);
                half3 spec=Spec(key,n,v);
                half3 ret=a+Diff(key,n);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count=GetAdditionalLightsCount();
                    for(uint j=0;j<count;++j)
                    {
                        Light s=GetAdditionalLight(j,o.w,half4(1,1,1,1));
                        spec+=Spec(s,n,v);ret+=Diff(s,n);
                    }
                #endif
                float2 u=o.uv*6.2831853;
                float spread=max(fwidth(u.x),fwidth(u.y));
                float weave=(sin(u.x)*sin(u.y*1.46)+.33*cos(u.y))*saturate(1.0-spread*.55);
                half3 c=_BaseColor.rgb*max(half3(.55,.55,.55),o.wear)*(1+.049*_Linen*weave);

                if(_BoardStyle>.5 && _BoardStyle<1.5)
                {
                    // Hand-worked desk only: coherent, irregular longitudinal drift and two low-pass scales.
                    // No repeated sine bands, texture grid, or detail at subpixel wavelength.
                    float2 p=o.uv*float2(2.37,9.2);
                    float knot=MineralField(o.uv*float2(3.7,3.1))-.5;
                    p.y+=knot*.64;
                    float lateral=MineralField(p)*.69+.31*MineralField(p*float2(1.42,1.56)+float2(7.82,4.6));
                    half wear=(half)smoothstep(.19,.80,lateral);
                    c*=.938+.137*wear;
                    spec*=.37;
                }
                else if(_BoardStyle>=1.5)
                {
                    // The axis of actual board geometry maps along U. Subtle winter/summer rings at useful distance.
                    float sweep=sin(o.uv.x*7.0+o.uv.y*3.1)*.58+sin(o.uv.x*3.0)*.43;
                    float r=o.uv.y*124.0+sweep+sin(o.uv.x*18.1+o.uv.y*7.2)*.095;
                    half keep=saturate(1.0-.42*fwidth(r));
                    half streak=(sin(r)+.335*sin(r*1.78+.61)+.115*sin(r*3.04))*keep;
                    half woodAmp=_BoardStyle>2.5?.047:_BoardStyle>1.5?.065:.083;
                    c*=1+woodAmp*streak+.022*sin(o.uv.x*6.55+o.uv.y*7.35);
                    // Old burnished edges retain subtle housing-specific material differences, not gloss everywhere.
                    spec*=.51+.25*max(o.wear.r,o.wear.g);
                }

                if(_LimeWall>.5)
                {
                    // Continuously shaded coarse repair islands, tied to the wall rather than tiled UV.
                    float2 p=(abs(n.x)>.77 ? o.w.zy : o.w.xy);
                    float2 warp=float2(MineralField(p*1.37+float2(8.7,3.72)),
                                       MineralField(p*1.21+float2(20.6,5.6)))-.5;
                    float coarse=MineralField(p*.94+warp*.74);
                    float trowel=MineralField(p*1.98+float2(3.94,8.5)+warp*.31);
                    half repair=smoothstep(.40,.62,coarse*.76+trowel*.24);
                    half shoulder=smoothstep(.33,.59,coarse);
                    c=_BaseColor.rgb*lerp(half3(.904,.883,.849),half3(1.040,1.025,.987),repair);
                    c*=.965+.056*shoulder;
                    spec*=.085;
                }
                if(_CasedShade>.1)
                {
                    // Wide reflection motivated by the existing side window on +X; strongest at the curve of the green rim.
                    half3 sideWindow=normalize(half3(.78,.50,-.31));
                    half3 reflected=reflect(-v,n);
                    half skyGlint=pow(saturate(dot(reflected,sideWindow)),9.5);
                    half grazing=pow(saturate(1-dot(n,v)),2.3);
                    half tint=.12*skyGlint+.034*grazing;
                    spec+=tint*_CasedShade*half3(.64,.87,.89);
                }
                if(_PlaqueWood>.5h)
                {
                    // Old oak is warmer where the board plane got cleaned, darker toward its ends.
                    // Low-frequency length grain, no striped texture over the brush or the stucco.
                    float2 uv=o.uv;
                    half along=MineralField(uv*float2(4.9,28.4)+float2(.7,2.3));
                    half rubbed=MineralField(uv*float2(3.9,6.2));
                    half corner=smoothstep(.34,.78,abs(uv.x))*.56+
                        smoothstep(.132,.193,abs(uv.y))*.44;
                    if(_PlaqueFibreMode>.5h)
                    {
                        half split=smoothstep(.22h,.74h,fibre.x);
                        // Actual layered latewood, open vessels and broken rays combine on the
                        // curved board. The weakest values remain warm rather than grey noise.
                        c*=.755h+.348h*fibre.x+.111h*split+.036h*rubbed-.126h*corner;
                        c*=lerp(half3(1.025h,.986h,.932h),half3(1.008h,1.022h,1.042h),
                                split);
                        c*=lerp(half3(1,1,1),half3(.958h,.965h,.944h),fibre.z*.62h);
                        spec*=.659h+.099h*split;
                    }
                    else
                    {
                        c*=.91h+.134h*along+.080h*rubbed-.177h*corner;
                        spec*=.64h+.20h*rubbed;
                    }
                }
                half localGlow=_Glow;
                half3 emissionColor=c;
                if(_VermilionDarkResponse>.5h)
                {
                    // The fixed live review has an actual dusk key. Use its unshadowed scene strength,
                    // not local shadows (a dark doorway at noon should never turn the sign on).
                    half intensity=dot(key.color,half3(.2126h,.7152h,.0722h));
                    half dark=1-smoothstep(.27h,.90h,intensity);
                    float proximity=1-smoothstep(1.82,4.18,distance(_WorldSpaceCameraPos,o.w));
                    half retained=.73h+.27h*smoothstep(.55h,.88h,o.wear.r);
                    half dryExtension=step(4.0h,(half)o.uv.y);
                    localGlow*=dark*(half)proximity*retained*(1-dryExtension);
                    // The dusk glow retains the previous dull spectrum and intensity, even though the
                    // reflected pigment is richer. New texture follows the start/finish of each cut.
                    emissionColor=_VermilionNightTint.rgb*max(half3(.55,.55,.55),o.wear)*.996h;
                    float n=floor(o.uv.x);
                    float lead=frac(o.uv.x), cross=o.uv.y-(float)dryExtension*8.0;
                    float t=MineralHash(float2(n,3.913));
                    float2 bristle=float2(lead*(2.9+t*1.7)+n*.529,cross*(7.0+t*2.8)+n*.335);
                    half finer=MineralField(bristle)*.69h+
                              MineralField(bristle*float2(1.97,1.91)+float2(.93,3.15))*.31h;
                    half resolved=1-smoothstep(.38h,.98h,(half)max(fwidth(bristle.x),fwidth(bristle.y)));
                    half packed=(1-smoothstep(.10h,.38h,(half)lead))*saturate(.92h-.32h*abs((half)cross));
                    half tail=smoothstep(.58h,.99h,(half)lead);
                    half fibre=smoothstep(.27h,.85h,finer);
                    half dry=tail*(.44h+.56h*fibre)*(.35h+.65h*resolved);
                    half coverage=(.94h+.134h*packed-.16h*dry)*( .965h+((finer-.5h)*.135h)*resolved);
                    half3 mortar=half3(.34h,.135h,.067h)*o.wear;
                    c=lerp(mortar,_BaseColor.rgb*max(half3(.55,.55,.55),o.wear),
                            min(1.0h,coverage))*(.94h+.060h*packed);
                    c*=lerp(half3(1.04h,.90h,.85h),half3(.98h,1.03h,1.06h),dry);
                    // Dry and still-touched areas scarcely change the old matte sheen.
                    spec*=.54h+.10h*packed-.06h*dry;
                    if(_PlaqueFibreMode>.5h)
                    {
                        // The atlas alpha is data, not opacity. Its long strands follow actual
                        // calligraphic arc length and leave narrow dull dry borders near the end.
                        float2 swatch=float2(.04+.92*lead,.32+.196*cross+.30*t);
                        half pigment=PlaqueSample(swatch).a;
                        half bristleDeposit=saturate((pigment-.25h)*1.79h);
                        half edge=pow(saturate(abs((half)cross)),1.9h);
                        half dryMark=tail*(1-bristleDeposit)*(.47h+.53h*edge);
                        half3 rubbedPaper=half3(.91h,1.043h,1.093h);
                        c*=lerp(half3(1.045h,1.02h,.991h),rubbedPaper,dryMark*.77h);
                        half factor=.88h+.28h*pigment+.035h*packed;
                        c*=factor;
                        spec*=.89h+.10h*bristleDeposit;
                        // emissionColor/localGlow have already been resolved from R6 values.
                    }
                }
                return half4(c*ret+spec*_Varnish*lerp(half3(1,1,1),c,.40*_Metal)+emissionColor*localGlow,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Repair bench depth"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma vertex Depth
            #pragma fragment Slice
            float4 Depth(Attributes x):SV_POSITION{return TransformObjectToHClip(x.positionOS.xyz);}
            half4 Slice(float4 p:SV_POSITION):SV_Target{return p.z;}
            ENDHLSL
        }

        Pass
        {
            Name "Practical lamp and structure shadow"
            Tags { "LightMode"="ShadowCaster" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ToShade
            #pragma fragment NoColor
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 ToShade(Attributes input) : SV_POSITION
            {
                float3 p=TransformObjectToWorld(input.positionOS.xyz);
                float3 n=TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 d=normalize(_LightPosition-p);
                #else
                    float3 d=_LightDirection;
                #endif
                float4 h=TransformWorldToHClip(ApplyShadowBias(p,n,d));
                #if UNITY_REVERSED_Z
                    h.z=min(h.z,h.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    h.z=max(h.z,h.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return h;
            }
            half4 NoColor() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}

