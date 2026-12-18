// Akari R6 inspection variant generated from RRAnimeToon; no shared shader changes.
Shader "Hidden/RailwayRenaissance/AkariBlinkForeheadPreview"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _AkariForeheadMask("Forehead UV mask",2D)="black" {}
        [NoScaleOffset] _AkariSkinOwnershipR12("True forehead skin UV ownership R12",2D)="black" {}
        _AkariForeheadStrength("Forehead chroma",Range(0,1))=0
        [NoScaleOffset] _AkariLidPatches("Akari eyelid patches",2D) = "black" {}
        [HideInInspector] _AkariBlinkLR("Akari preview eyelids",Vector) = (0,0,0,0)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.0
        [Toggle(_TOON_LIPS)] _ToonLips("UV2 Mouth", Float) = 0
        _CheekWarmth("Cheek warmth", Range(0,1)) = .13
        _XNGaze("Xingning gaze (mm), pupil scale, blink", Vector) = (0,0,1,0)
        _XNEyeStretch("Xingning iris compensation", Float) = 1
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _NormalScale("Normal Strength", Range(0, 1.5)) = 0.85
        [NoScaleOffset] _MaskMap("Mask Map (R=Met, A=Smooth)", 2D) = "white" {}
        _SmoothnessScale("Smoothness Scale", Range(0, 1)) = 0.35

        [Header(Eye Gaze)]
        [NoScaleOffset] _IrisMap("Iris Layer (RGBA)", 2D) = "black" {}
        _UseIris("Use Iris Layer", Float) = 0
        _GazeR("Gaze Offset Right Eye Tile (uv)", Vector) = (0, 0, 0, 0)
        _GazeL("Gaze Offset Left Eye Tile (uv)", Vector) = (0, 0, 0, 0)

        [Header(Cel Shading)]
        _ShadowColor("Shadow Tint", Color) = (0.92, 0.84, 0.86, 1)
        _HairShadowColor("Hair Shadow Tint", Color) = (0.56, 0.50, 0.62, 1)
        _ShadowThreshold("Shadow Threshold", Range(-0.5, 0.9)) = 0.36
        _ShadowSmooth("Shadow Smoothness", Range(0.005, 0.35)) = 0.14
        _AmbientFloor("Ambient Floor", Range(0, 0.6)) = 0.28

        [Header(Natural Face)]
        _FaceNormalScale("Face Normal Strength", Range(0, 1)) = 0.12
        _FaceShadowFloor("Face Cast Shadow Floor", Range(0, 1)) = 0.55
        _FaceShadowSoft("Face Shadow Softness", Range(0, 1)) = 0.65
        _SssColor("Skin Subsurface Tint", Color) = (0.98, 0.72, 0.68, 1)
        _SssIntensity("Skin Subsurface Strength", Range(0, 0.5)) = 0.14

        [Header(Specular and Rim)]
        _SpecColor("Specular Color", Color) = (1, 0.96, 0.94, 1)
        _SpecSmoothness("Specular Tightness", Range(4, 128)) = 28
        _SpecIntensity("Specular Intensity", Range(0, 1)) = 0.20
        _HairSpecIntensity("Hair Specular", Range(0, 1)) = 0.42
        _HairAnisoTightness("Hair Highlight Tightness", Range(8, 40)) = 28
        _HairSatin("Hair Satin Lighting", Range(0, 1)) = 0
        _HairRootDark("Hair Root Contact Darkening", Range(0, 1)) = 0
        _HairRootSpan("Hair Root Span (m)", Range(0.005, 0.12)) = 0.05
        _HairSoft("Hair Texture Softening (mip bias)", Range(0, 3)) = 0
        _ScalpCap("Temple Scalp Hair Cover", Range(0, 1)) = 0
        _ScalpDebug("Scalp Debug", Range(0, 1)) = 0
        _ScalpColor("Scalp Colour", Color) = (0.17, 0.12, 0.19, 1)
        _SkinForm("Skin Form Shading", Range(0, 1)) = 0
        _FittedTrim("Fitted seam from vertex alpha", Range(0,1)) = 0
        _HairDepth("Hair Self-Shadow Depth", Range(0, 1)) = 0
        _HairHemi("Hair Top/Underside Contrast", Range(0, 1)) = 0
        _HairRingTint("Hair Highlight Tint", Color) = (1, 1, 1, 1)
        _RimColor("Rim Color", Color) = (1.0, 0.92, 0.88, 1)
        _RimPower("Rim Power", Range(1, 10)) = 4.2
        _RimIntensity("Rim Intensity", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _TOON_LIPS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _AkariBlinkLR;
                float _AkariForeheadStrength;
                half4 _BaseColor;
                half _Cutoff;
                half _NormalScale;
                half _SmoothnessScale;
                half4 _ShadowColor;
                half4 _HairShadowColor;
                half _ShadowThreshold;
                half _ShadowSmooth;
                half _AmbientFloor;
                half _FaceNormalScale;
                half _CheekWarmth;
                float4 _XNGaze;
                half _XNEyeStretch;
                half _FaceShadowFloor;
                half _FaceShadowSoft;
                half4 _SssColor;
                half _SssIntensity;
                half4 _SpecColor;
                half _SpecSmoothness;
                half _SpecIntensity;
                half _HairSpecIntensity;
                half _HairAnisoTightness;
                half _HairSatin;
                half _SkinForm;
                half _FittedTrim;
                half _ScalpCap;
                half _ScalpDebug;
                half4 _ScalpColor;
                float4x4 _HeadFrame;
                half _HairRootDark;
                half _HairRootSpan;
                half _HairSoft;
                float4 _HeadCenter;
                float _HeadRadius;
                half _HairDepth;
                half _HairHemi;
                half4 _HairRingTint;
                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
                half _UseIris;
                float4 _GazeR;
                float4 _GazeL;
            CBUFFER_END

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);
            float _AkariForeheadQADisableLift;
                TEXTURE2D(_AkariForeheadMask); SAMPLER(sampler_AkariForeheadMask);
            TEXTURE2D(_AkariSkinOwnershipR12); SAMPLER(sampler_AkariSkinOwnershipR12);
            TEXTURE2D(_AkariLidPatches); SAMPLER(sampler_AkariLidPatches);
            TEXTURE2D(_IrisMap);  SAMPLER(sampler_IrisMap);
            float _WufengSunVisibility;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                #if defined(_TOON_LIPS)
                float2 detailUV : TEXCOORD1;
                #endif
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                half3  normalWS    : TEXCOORD2;
                half4  tangentWS   : TEXCOORD3;
                float  fogCoord    : TEXCOORD4;
                half   faceMask    : TEXCOORD5;
                half   hairMask    : TEXCOORD6;
                half   seam        : TEXCOORD8;
                #if defined(_TOON_LIPS)
                float3 detailUV : TEXCOORD7;
                #endif
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = NormalizeNormalPerVertex(nrmInputs.normalWS);
                OUT.tangentWS = half4(nrmInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                OUT.faceMask = (half)IN.color.r;
                OUT.hairMask = (half)IN.color.g;
                OUT.seam = IN.color.a;
                #if defined(_TOON_LIPS)
                OUT.detailUV = float3(IN.detailUV,IN.color.b);
                #endif
                return OUT;
            }

            void EvalToonLight(
                Light light, half3 N, half3 B, half3 V,
                half smoothness, half faceMask, half hairMask,
                out half3 outIrradiance, out half3 outSpec)
            {
                half NdotL = dot(N, light.direction);
                half satin = saturate(hairMask * _HairSatin);
                half hairShadow = lerp(light.shadowAttenuation, 1.0h, satin * 0.93h * (1.0h - 0.85h * _HairDepth));
                half atten = light.distanceAttenuation * hairShadow;
                half skinSoft = max(faceMask, 1.0h - hairMask) * _FaceShadowSoft;
                half softAtten = lerp(atten, lerp(_FaceShadowFloor, 1.0h, atten), skinSoft);
                half halfLambert = NdotL * 0.5h + 0.5h;
                half celTerm = halfLambert * softAtten;
                half aaWidth = max(_ShadowSmooth, fwidth(celTerm) * 1.5h);
                half cel = smoothstep(_ShadowThreshold - aaWidth, _ShadowThreshold + aaWidth, celTerm);
                cel = lerp(cel, smoothstep(0.07h, 0.96h, celTerm), satin * 0.72h * (1.0h - 0.7h * _HairDepth));

                half3 shadowTint = lerp(_ShadowColor.rgb, _HairShadowColor.rgb, hairMask);
                half3 litTerm = lerp(shadowTint, half3(1.0h, 1.0h, 1.0h), cel);
                half sssBand = smoothstep(0.0h, 0.45h, cel) * (1.0h - smoothstep(0.45h, 1.0h, cel)) * lerp(faceMask, 1.0h - hairMask, _SkinForm) * _SssIntensity;
                outIrradiance = (litTerm + _SssColor.rgb * sssBand) * light.color;
                // Skin form shading: soft light-to-shade gradient across the body (zero cast-shadow bands) with a warm terminator
                half skinW = _SkinForm * (1.0h - hairMask);
                half formT = smoothstep(0.12h, 0.88h, halfLambert);
                half3 formTint = lerp(half3(1.0h, 0.87h, 0.85h), half3(1.0h, 1.0h, 1.0h), smoothstep(0.25h, 0.7h, formT));
                outIrradiance *= lerp(half3(1.0h, 1.0h, 1.0h), formTint * (0.66h + 0.42h * formT), skinW);
                // Cast shadows on skin only dim slightly: no hard pink-tinted bands across forehead and neck.
                outIrradiance *= lerp(1.0h, lerp(0.92h, 1.0h, atten), skinSoft);

                // Matte velvety anime skin (zero sharp Blinn-Phong glints on thighs/body) + anisotropic hair angel-ring highlight
                half3 H = SafeNormalize(light.direction + V);
                half NdotH = saturate(dot(N, H));
                half specInt = _HairSpecIntensity * 0.45h * hairMask;
                half spec = pow(NdotH, _SpecSmoothness) * smoothness * specInt * cel;

                half3 hairT = SafeNormalize(B + N * 0.18h);
                half TdotH = dot(hairT, H);
                half sinTH = sqrt(saturate(1.0h - TdotH * TdotH));
                half glint = pow(sinTH, _HairAnisoTightness);
                half silkGlint = (glint * 0.27h + pow(NdotH, 6.0h) * 0.55h) * smoothstep(0.0h, 0.65h, NdotH);
                glint = lerp(glint, silkGlint, satin);
                half3 hairT2 = SafeNormalize(B - N * 0.38h);
                half TdotH2 = dot(hairT2, H);
                half glint2 = pow(sqrt(saturate(1.0h - TdotH2 * TdotH2)), _HairAnisoTightness * 0.55h) * smoothstep(0.0h, 0.6h, NdotH);
                glint += glint2 * 0.34h * satin;
                half angelRing = glint * hairMask * _HairSpecIntensity * 0.65h * cel;

                outSpec = _SpecColor.rgb * light.color * (spec + angelRing * (1.0h + 0.8h * _HairDepth) * lerp(1.0h, _HairRingTint.rgb, hairMask));
            }

            #if defined(_TOON_LIPS)
            // Millimetres in the undeformed UV2 face chart. Each painted
            // lash has its own contour. Only the aperture receives new ink.
            half3 AmberEyes(half3 skin, float2 pos)
            {
                float side = pos.x < 0 ? -1 : 1;
                float x = abs(pos.x);
                float h = pos.y;
                float a = x-45;
                float top = side < 0 ? 1.75+.379*a-.0105*a*a : 2.3+.137*a-.012*a*a;
                float bottom = side < 0 ? -18.1+.17*a+.019*a*a : -19.1+.12*a+.0143*a*a;
                float rim = min(min(top-h,h-bottom), min(x-(side<0 ? 27:21),65-x));
                float aa = clamp(fwidth(h)*.52,.38,1.35);
                half aperture = smoothstep(-1.3*aa,1.3*aa,rim);
                float2 centre = float2(side<0 ? -43.1 : 45.1,-4.2)+_XNGaze.xy;
                float2 q = clamp((pos-centre)/float2(12.95,12.4),-3,3);
                q.y *= _XNEyeStretch;
                float r = length(q);
                float feather = clamp(fwidth(r)*.68,.036,.12);
                half3 white = lerp(half3(.57,.51,.54),half3(.965,.927,.918),smoothstep(-1,9,top-h));
                white *= .90+.10*smoothstep(0,3,h-bottom);
                half3 gold = lerp(half3(1,.77,.29),half3(.35,.193,.117),smoothstep(-.61,.45,q.y));
                // Faint radial streaks, with less contrast as the eye recedes.
                float2 ray = q/max(r,.12);
                float2 ray2 = float2(ray.x*ray.x-ray.y*ray.y,2*ray.x*ray.y);
                float ridge = ray2.x*(4*ray2.x*ray2.x-3);
                gold *= 1+.09*ridge*ray2.y*(1-smoothstep(.06,.12,feather));
                gold = lerp(gold,half3(.21,.122,.086),smoothstep(.78,.97,r));
                float pupil = length((q-float2(0,.035))*float2(1.08,1.02));
                gold = lerp(half3(.19,.098,.076),gold,smoothstep(.32*_XNGaze.z-feather,.36*_XNGaze.z+feather,pupil));
                gold += half3(.15,.135,.088)*smoothstep(-.85,-.61,q.y)*(1-smoothstep(-.54,-.28,q.y))*(1-smoothstep(.28,.78,abs(q.x)));
                gold *= .72+.28*smoothstep(0,6,top-h);
                half3 eye = lerp(gold,white,smoothstep(.99-feather,.99+feather,r));
                float glint = 1-smoothstep(.14-feather,.14+feather,length(q-float2(-.36,.195)));
                glint += .86*(1-smoothstep(.082-feather,.082+feather,length(q-float2(.52,-.31))));
                glint += .28*(1-smoothstep(.09,.21,length(q-float2(.38,.27))));
                eye = lerp(eye,half3(1,.99,.92),saturate(glint));
                eye = lerp(eye,half3(.16,.075,.06),smoothstep(.56,.96,_XNGaze.w));
                #ifndef UNITY_COLORSPACE_GAMMA
                    eye = SRGBToLinear(eye);
                #endif
                return lerp(skin,eye,aperture);
            }
            #endif

            // Original lighting/depth behaviour; override only calibrated eye pixels in a blink.
            half4 AkariEyelidSample(float2 local, float2 panel, float frame, float lod)
            {
                float row=floor(frame / 4);
                float2 corner=panel+float2((frame-row*4)*182,row*268);
                float2 uv=(corner+local)/float2(1024,2048);
                return SAMPLE_TEXTURE2D_LOD(_AkariLidPatches,sampler_AkariLidPatches,float2(uv.x,1.-uv.y),lod);
            }
            void AkariApplyLid(inout half3 rgb,inout half damp, float2 px,float lod,
                float4 rect,float2 origin,float close)
            {
                float2 local=px-rect.xy;
                [branch] if(close>.00005 && all(local>=0.) && all(local<rect.zw))
                {
                    float f=saturate(close)*22.0;
                    float frame=floor(f);
                    half4 first=AkariEyelidSample(local,origin,frame,lod);
                    half4 second=AkariEyelidSample(local,origin,min(frame+1.0,22.0),lod);
                    half4 patch=lerp(first,second,frac(f));
                    half blend=patch.a*smoothstep(0.,.031,close);
                    rgb=lerp(rgb,patch.rgb,blend);
                    damp=max(damp,blend*(half)close);
                }
            }

            float AkariForeheadTap(float2 src,float4 region,float2 tile,float lod)
            {
                float result=0.0;
                float2 offset=src-region.xy;
                [branch] if(all(offset>=0.0) && all(offset<region.zw))
                {
                    float2 uv=(offset+tile)/512.0;
                    result=SAMPLE_TEXTURE2D_LOD(_AkariForeheadMask,sampler_AkariForeheadMask,float2(uv.x,1.0-uv.y),lod).r;
                }
                return result;
            }
            float AkariSkinOwnership12Tap(float2 src,float4 region,float2 tile,float lod)
            {
                float result=0.0;
                float2 offset=src-region.xy;
                [branch] if(all(offset>=0.0) && all(offset<region.zw))
                {
                    float2 uv=(offset+tile)/512.0;
                    result=SAMPLE_TEXTURE2D_LOD(_AkariSkinOwnershipR12,sampler_AkariSkinOwnershipR12,float2(uv.x,1.0-uv.y),lod).r;
                }
                return result;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseSample = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, IN.uv, _HairSoft * IN.hairMask);
                half akariLidDamp=0;
                float2 lidUV=float2(IN.uv.x, 1.-IN.uv.y)*4096.;
                float2 ddxL=ddx(lidUV), ddyL=ddy(lidUV);
                float lidMip=clamp(.5*log2(max(1.,max(dot(ddxL,ddxL),dot(ddyL,ddyL)))),0.,2.);
                // Only author-approved existing R10 skin-UV coverage; no widening to brows,
                // hair root, old unknown cheek patches, or either iris.
                float trustedSkinUv=0.;
                trustedSkinUv=max(trustedSkinUv,AkariForeheadTap(lidUV,float4(1721,2487,216,387),float2(0,0),min(lidMip,1.0)));
                trustedSkinUv=max(trustedSkinUv,AkariForeheadTap(lidUV,float4(2182,3078,28,23),float2(390,0),min(lidMip,1.0)));
                trustedSkinUv=max(trustedSkinUv,AkariForeheadTap(lidUV,float4(2932,1417,138,269),float2(245,0),min(lidMip,1.0)));
                trustedSkinUv=max(trustedSkinUv,AkariForeheadTap(lidUV,float4(2976,2051,41,31),float2(390,60),min(lidMip,1.0)));
                // Continue the original baked texture; correct the misclassification before
                // normals/AO/toon are evaluated. Keep this partial instead of replacing tone.
                float skinUv12=0.;
                skinUv12=max(skinUv12,AkariSkinOwnership12Tap(lidUV,float4(1661,2492,198,370),float2(0,0),min(lidMip,1.0)));
                skinUv12=max(skinUv12,AkariSkinOwnership12Tap(lidUV,float4(2140,3078,63,43),float2(198,0),min(lidMip,1.0)));
                skinUv12=max(skinUv12,AkariSkinOwnership12Tap(lidUV,float4(2934,1420,171,266),float2(261,0),min(lidMip,1.0)));
                skinUv12=max(skinUv12,AkariSkinOwnership12Tap(lidUV,float4(2965,2015,33,54),float2(432,0),min(lidMip,1.0)));
                // Verified UV ownership, not a second threshold on the same noisy vertex color.
                // Wrap only genuine skin, keep all normals, lighting and existing baked root.
                float r12=smoothstep(.02,.93,skinUv12);
                float r11=0.60*smoothstep(.22,.70,trustedSkinUv)*smoothstep(.55,.90,IN.hairMask);
                float skinOwner=lerp(r11,.91,r12);
                half correctedHair=lerp(IN.hairMask,0.h,skinOwner);
                half correctedFace=lerp(IN.faceMask,1.h,lerp(.73,.94,r12)*skinOwner);
                float legacyAssist=lerp(1.-.48*r11,.24,r12);

                [branch] if(max(_AkariBlinkLR.x,_AkariBlinkLR.y)>.00005)
                {
                    AkariApplyLid(baseSample.rgb,akariLidDamp,lidUV,lidMip,float4(1644.0, 2492.0, 127.0, 143.0),float2(0.0, 0.0),_AkariBlinkLR.x);
                    AkariApplyLid(baseSample.rgb,akariLidDamp,lidUV,lidMip,float4(1559.0, 2704.0, 90.0, 112.0),float2(0.0, 143.0),_AkariBlinkLR.y);
                    AkariApplyLid(baseSample.rgb,akariLidDamp,lidUV,lidMip,float4(2141.0, 3134.0, 55.0, 62.0),float2(127.0, 0.0),_AkariBlinkLR.y);
                    AkariApplyLid(baseSample.rgb,akariLidDamp,lidUV,lidMip,float4(3051.0, 1476.0, 88.0, 125.0),float2(90.0, 143.0),_AkariBlinkLR.y);
                }
                half eyeShade = 1.0h;
                if (_UseIris > 0.5h)
                {
                    // Movable iris: base eye (sclera, lashes, lid skin) + iris layer shifted per eye tile, clipped to the sclera.
                    float2 gaze = IN.uv.x < 0.5 ? _GazeR.xy : _GazeL.xy;
                    half4 iris = SAMPLE_TEXTURE2D(_IrisMap, sampler_IrisMap, IN.uv - gaze);
                    half lum = dot(baseSample.rgb, half3(0.299h, 0.587h, 0.114h));
                    half bluish = smoothstep(-0.03h, 0.004h, baseSample.b - baseSample.r); // neutral greys count (lash edge); warm skin (b<r) does not
                    // Anti-aliased lash edge over the iris: blend lash black -> iris by luminance, not the grey base colour (no pale arc).
                    half under = smoothstep(0.10h, 0.46h, lum);
                    half3 irisOver = lerp(half3(0.04h, 0.04h, 0.04h), iris.rgb, under);
                    baseSample.rgb = lerp(baseSample.rgb, irisOver, iris.a * bluish);
                    // Eyeball volume: soft lid shadow just under the lash (samples the lash above in texture space)
                    // and darker rim toward grazing angles, so the eye reads as a sphere from the side.
                    half lidSh = 0.0h;
                    [unroll] for (int k = 1; k <= 5; k++)
                    {
                        half4 up = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv + float2(0.0, 0.0065 * k));
                        half ul = dot(up.rgb, half3(0.299h, 0.587h, 0.114h));
                        lidSh += (1.0h - smoothstep(0.12h, 0.38h, ul)) * up.a * (1.0h - 0.17h * (k - 1));
                    }
                    eyeShade = 1.0h - 0.34h * saturate(lidSh * 0.45h);
                }
                if (_Cutoff > 0.001h) clip(baseSample.a - _Cutoff);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                if (_FittedTrim > 0.0h)
                {
                    // A narrow binding with a shaded inner stitch, shared by
                    // the garment and its backing at the animated seam.
                    half d = IN.seam - .5h;
                    half aa = max(.022h, fwidth(d));
                    half edge = 1-smoothstep(.067h,.067h+aa,abs(d));
                    half thread = 1-smoothstep(.012h,.012h+aa,abs(d+.036h));
                    half3 binding = half3(.48h,.43h,.33h) + .18h*thread;
                    #ifdef UNITY_COLORSPACE_GAMMA
                        binding = sqrt(binding);
                    #endif
                    albedo = lerp(albedo,binding,edge*_FittedTrim);
                }
                #if defined(_TOON_LIPS)
                // Neutralize only the old painted smile under the physical lip mesh.
                albedo *= lerp(half3(1,1,1),half3(1.12,.84,.86),IN.detailUV.z*_CheekWarmth);
                // Short, softly rounded nails on Xingning's distal UV2 islands.
                float2 nail = IN.detailUV.xy-32;
                if (all(abs(nail)<1.25))
                {
                    float2 q = abs(nail);
                    float edge = dot(q*q,q);
                    half plate = 1-smoothstep(.73,1.05,edge);
                    half rim = smoothstep(.47,.85,edge)*(1-smoothstep(.85,1.16,edge));
                    albedo *= lerp(half3(1,1,1),half3(1.10,.92,.93),plate);
                    albedo *= 1-.12h*rim;
                    albedo += plate*(.08h*smoothstep(.52,.83,nail.y)+.046h*exp(-14*dot(nail+.24,nail+.24)));
                }
                float2 lip = (IN.detailUV.xy-.5)*100;
                // Unclamped bind-space chart follows the eyelids and brows.
                float2 eyeUV = float2(abs(lip.x+2),lip.y-66);
                half browInk = smoothstep(10,18,eyeUV.y)*(1-smoothstep(30,36,eyeUV.y))
                    *smoothstep(12,25,eyeUV.x)*(1-smoothstep(69,80,eyeUV.x))
                    *(1-smoothstep(.31h,.62h,albedo.r));
                albedo = lerp(albedo,albedo.ggg*half3(1.42,.91,.78),browInk);
                albedo = AmberEyes(albedo,lip-float2(0,66));
                float oldCrease = lip.y+1-5.9*pow(abs(lip.x/22),1.65);
                float cover = (1-smoothstep(2,6,abs(oldCrease)))*(1-smoothstep(22,29,abs(lip.x)));
                #ifdef UNITY_COLORSPACE_GAMMA
                    albedo = lerp(albedo, half3(.777,.682,.651), cover*.92);
                #else
                    albedo = lerp(albedo, half3(.566,.423,.381), cover*.92);
                #endif
                #endif
                if (_UseIris > 0.5h) albedo *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.80h, 0.85h, 0.96h), 1.0h - eyeShade) * eyeShade;

                if (_ScalpCap > 0.001h)
                {
                    // Temple / above-ear skin that the hair mesh leaves bare gets a dark hair-coloured scalp so the hair reads as covering it.
                    float3 lp = mul(_HeadFrame, float4(IN.positionWS, 1.0)).xyz;
                    float fore = smoothstep(0.035, 0.06, lp.z) * (1.0 - smoothstep(0.055, 0.075, abs(lp.x)));
                    float thr = lerp(-0.004, 0.026, smoothstep(-0.05, 0.065, lp.z)) + 0.0055 * sin(lp.z * 170.0 + lp.x * 55.0) + 0.003 * sin(lp.z * 430.0);
                    float w = smoothstep(thr, thr + 0.02, lp.y) * (1.0 - fore) * smoothstep(0.0, 0.01, 0.2 - lp.y);
                    w *= (1.0 - IN.hairMask) * _ScalpCap;
                    albedo = lerp(albedo, _ScalpColor.rgb, saturate((half)w));
                    if (_ScalpDebug > 0.5h) albedo = lerp(albedo, half3(1, 0, 1), saturate((half)w));
                }
                half4 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);
                half smoothness = maskSample.a * _SmoothnessScale;

                half bodyNrm = lerp(0.0h, _NormalScale, correctedHair);
                half nrmScale = lerp(bodyNrm, _FaceNormalScale, correctedFace) * (1.0h - .48h*akariLidDamp);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), nrmScale);
                half3 bitangentWS = SafeNormalize(IN.tangentWS.w * cross(IN.normalWS, IN.tangentWS.xyz));
                half3x3 TBN = half3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS);
                half3 N = SafeNormalize(mul(normalTS, TBN));
                half3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                if (_UseIris > 0.5h) albedo *= lerp(1.0h, 0.80h, pow(1.0h - saturate(dot(N, V)), 2.2h));   // eyeball rim darkens at grazing angles

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half3 mainIrr, mainSpec;
                EvalToonLight(mainLight, N, bitangentWS, V, smoothness, correctedFace, correctedHair, mainIrr, mainSpec);

                half3 totalIrradiance = mainIrr * 0.85h;
                half3 totalSpec = mainSpec * 0.85h;

                // Ambient SH: soft floor for skin, deeper contrast for hair curls
                half ambFloor = lerp(_AmbientFloor, 0.14h, correctedHair);
                half3 sh = max(SampleSH(N), ambFloor.xxx);
                half hemi = saturate(N.y * 0.5h + 0.5h);
                sh *= lerp(1.0h, lerp(0.3h, 1.5h, hemi), _HairHemi * correctedHair) * lerp(1.0h, 0.8h, _HairDepth * correctedHair);
                totalIrradiance += sh * 0.22h;

                // Additional URP lights (e.g. cabin lamps / station lanterns)
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < lightCount; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    half3 addIrr, addSpec;
                    EvalToonLight(addLight, N, bitangentWS, V, smoothness, correctedFace, correctedHair, addIrr, addSpec);
                    totalIrradiance += addIrr * 0.35h;
                    totalSpec += addSpec * 0.35h;
                }
                #endif

                // Luminance-preserving soft-knee compression on irradiance BEFORE multiplying albedo
                // so close PointLights keep peach skin saturation & cel contrast instead of chalky white
                half lum = dot(totalIrradiance, half3(0.2126h, 0.7152h, 0.0722h));
                half lumComp = lum / (1.0h + max(lum - 0.85h, 0.0h) * 0.85h);
                totalIrradiance *= (lumComp / max(lum, 1e-4h));

                // Fresnel Rim
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half rimMask = saturate(dot(N, mainLight.direction) * 0.5h + 0.5h);
                half3 rimTerm = _RimColor.rgb * mainLight.color * fresnel * rimMask * _RimIntensity;
                half sunBacklit = pow(saturate(dot(-V, mainLight.direction)), 2.2h) * saturate(_WufengSunVisibility);
                half backlitFresnel = pow(1.0h - saturate(dot(N, V)), 2.8h);
                rimTerm += mainLight.color * backlitFresnel * sunBacklit * 0.55h * (0.65h + 0.35h * saturate(N.y * 0.5h + 0.5h));
                rimTerm *= lerp(1.0h, 0.52h, saturate(correctedHair * _HairSatin));

                if (_HairRootDark > 0.001h && correctedHair > 0.5h)
                {
                    half rd = smoothstep(_HeadRadius, _HeadRadius + _HairRootSpan, distance(IN.positionWS, _HeadCenter.xyz));
                    half rootOcc = lerp(1.0h - _HairRootDark, 1.0h, rd);
                    albedo *= rootOcc;
                    totalSpec *= lerp(0.35h, 1.0h, rd);
                }
                half3 color = albedo * totalIrradiance + totalSpec + rimTerm;

                // Preserve luminance: remove only excess cool chroma in the exposed forehead,
                // not the actual directional shadow or warm reflections.
                [branch] if (_AkariForeheadStrength > .001)
                {
                    float mask=0.0;
                    mask=max(mask,AkariForeheadTap(lidUV,float4(1721,2487,216,387),float2(0,0),min(lidMip,1.0)));
                    mask=max(mask,AkariForeheadTap(lidUV,float4(2182,3078,28,23),float2(390,0),min(lidMip,1.0)));
                    mask=max(mask,AkariForeheadTap(lidUV,float4(2932,1417,138,269),float2(245,0),min(lidMip,1.0)));
                    mask=max(mask,AkariForeheadTap(lidUV,float4(2976,2051,41,31),float2(390,60),min(lidMip,1.0)));

                    float3 luma=float3(.2126,.7152,.0722);
                    float shadeY=dot(color,luma);
                    float3 skinChromaticity=albedo/max(dot(albedo,luma),.005);
                    float3 warmSameY=skinChromaticity*shadeY;
                    float blueExcess=(color.b-warmSameY.b)/max(shadeY,.01);
                    float strength=mask*_AkariForeheadStrength*smoothstep(.018,.13,blueExcess);
                    // This forehead skin was tagged as hair by the legacy proximity mask; UV ownership is the guard.
                    color=lerp(color,warmSameY,strength);
                    // Partial diffuse bounce on true forehead skin with legacy hair weighting.
                    // Do not touch hair, or flatten the real falloff of the bangs shadow.
                    // The UV mask owns this decision; the faulty vertex HairMask must not gate it.
                    float rolloff=1.0-.50*smoothstep(.21,.62,shadeY);
                    float bounceY=min(.090,shadeY*.44)*rolloff*pow(mask,1.18);
                    color+=skinChromaticity*bounceY*legacyAssist;
                    // Reference the warm, neutrally lit skin at the mouth of the same forehead slit.
                    // Replace a part of the uneven red/cool tint before giving the deepest points
                    // a little more diffuse bounce. Preserve shadow ordering and hair/background.
                    float postY=dot(color,luma);
                    float allow=(1-saturate(_AkariForeheadQADisableLift))*pow(mask,1.32);
                    float3 naturalSkin = float3(1.262,.930,.874);
                    naturalSkin /= dot(naturalSkin,luma);
                    float softBand=1-.65*smoothstep(.24,.60,postY);
                    float closestShadow=.031*allow*softBand*(1-smoothstep(.17,.39,postY));
                    color=lerp(color,naturalSkin*(postY+closestShadow*legacyAssist),allow*.88*legacyAssist);


                }
                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
