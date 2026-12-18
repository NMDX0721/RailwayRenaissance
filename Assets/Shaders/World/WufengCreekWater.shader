Shader "Railway/World/CreekWater"
{
    Properties
    {
        _BumpMap ("Water Normal Map", 2D) = "bump" {}
        _ShallowColor ("Shallow Water Tint", Color) = (0.16, 0.42, 0.40, 0.62)
        _DeepColor ("Deep Water Tint", Color) = (0.05, 0.19, 0.22, 0.88)
        _SkyReflectColor ("Sky Reflection Tint", Color) = (0.56, 0.72, 0.90, 1.0)
        _FoamColor ("Whitewater Foam", Color) = (0.92, 0.96, 0.98, 0.90)
        _FlowSpeed ("Flow Speed", Float) = 1.15
        _BumpScale ("Normal Ripple Strength", Float) = 0.95
        _WaveAmp ("Surface Wave Amplitude", Float) = 0.022
        _SpecularPower ("Sun Sparkle Sharpness", Float) = 190.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 tangentWS   : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv          : TEXCOORD4;
                float4 color       : COLOR;
                float  fogCoord    : TEXCOORD5;
            };

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BumpMap_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyReflectColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _BumpScale;
                float _WaveAmp;
                float _SpecularPower;
            CBUFFER_END
            float _WufengRainIntensity;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * _FlowSpeed;
                float3 posOS = IN.positionOS.xyz;

                // Vertex color: r = turbulence/riffle intensity, g = stream depth (0 shallow bank -> 1 mid channel)
                float turb = saturate(IN.color.r);
                float depthMask = saturate(IN.color.g);
                float wave1 = sin(IN.uv.x * 2.2 - t * 2.8 + IN.uv.y * 5.2);
                float wave2 = cos(IN.uv.x * 4.7 - t * 4.1 - IN.uv.y * 3.7);
                posOS.y += (wave1 * 0.65 + wave2 * 0.35) * _WaveAmp * (0.35 + 0.9 * turb) * depthMask;

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                VertexNormalInputs vni = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionHCS = vpi.positionCS;
                OUT.positionWS = vpi.positionWS;
                OUT.normalWS = vni.normalWS;
                OUT.tangentWS = vni.tangentWS;
                OUT.bitangentWS = vni.bitangentWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogCoord = ComputeFogFactor(vpi.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;

                // Dual scrolling normal layers along stream flow (+U = downstream)
                float2 uvA = float2(IN.uv.x * 0.28 - t * 0.42, IN.uv.y * 1.15 + sin(IN.uv.x * 0.25 + t * 0.5) * 0.03);
                float2 uvB = float2(IN.uv.x * 0.54 - t * 0.68, IN.uv.y * 2.05 - cos(IN.uv.x * 0.35 - t * 0.7) * 0.04);

                half3 nrmA = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvA), _BumpScale);
                half3 nrmB = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvB), _BumpScale * 0.75);
                half3 nrmTS = normalize(half3(nrmA.xy + nrmB.xy, nrmA.z * nrmB.z));
                if (_WufengRainIntensity > 0.03)
                {
                    float2 g = IN.positionWS.xz * 2.3;
                    float2 c = floor(g), f = frac(g) - 0.5;
                    float rnd = frac(sin(dot(c, float2(12.9898, 78.233))) * 43758.5453);
                    float age = frac(_Time.y * 1.6 + rnd * 6.28);
                    float dRing = length(f) - age * 0.45;
                    float wave = sin(dRing * 40.0) * exp(-abs(dRing) * 14.0) * (1.0 - age);
                    nrmTS.xy += normalize(f + 1e-4) * wave * 0.35 * _WufengRainIntensity;
                    nrmTS = normalize(nrmTS);
                }

                float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                float3 N = normalize(mul(nrmTS, tbn));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Schlick Fresnel reflection of dynamic atmospheric sky
                float NdotV = saturate(dot(N, V));
                float fresnel = 0.03 + 0.97 * pow(1.0 - NdotV, 4.5);

                float depthMask = saturate(IN.color.g);
                float turb = saturate(IN.color.r);

                // Water body absorption + diffuse bounce + sky Fresnel reflection
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float NdotL = saturate(dot(N, L) * 0.65 + 0.35);

                half3 bodyCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthMask * (1.0 - 0.35 * fresnel));
                bodyCol *= (0.45 + 0.55 * NdotL) * max(mainLight.color, half3(0.32, 0.36, 0.40));
                half3 col = lerp(bodyCol, _SkyReflectColor.rgb * 1.12, saturate(fresnel * 0.78));

                // Crisp directional sunlight sparkle (Blinn-Phong micro-glints along ripples)
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _SpecularPower) * (1.25 + 0.8 * turb);
                col += mainLight.color * spec;

                // Organic 2D streaky domain-warped foam along rocky banks & turbulence wakes (no 1D zebra bars)
                float bankDist = 1.0 - abs(IN.uv.y * 2.0 - 1.0); // 0 at shore, 1 center
                float edgeMask = 1.0 - smoothstep(0.02, 0.24, bankDist);
                float2 uvFoam = float2(IN.uv.x * 0.22 - t * 0.58 + nrmA.x * 0.14, IN.uv.y * 3.4 + nrmB.y * 0.18);
                half3 nrmF = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvFoam), 1.0);
                float streak = saturate(0.5 + nrmF.x * 1.15 + nrmB.x * 0.75 - abs(nrmA.y) * 0.35);
                float shoreFoam = edgeMask * saturate(0.55 + nrmA.x * 0.9 + nrmF.y * 0.7);
                float wakeFoam = turb * smoothstep(0.46, 0.88, streak) * (0.55 + 0.45 * smoothstep(0.15, 0.7, bankDist));
                float foam = saturate(max(shoreFoam * 0.68, wakeFoam * 0.85));
                col = lerp(col, _FoamColor.rgb * max(mainLight.color, half3(0.45, 0.48, 0.52)), foam);

                // Bank edge transparency taper so creek meets soil/rocks naturally
                float edgeFade = smoothstep(0.0, 0.12, bankDist);
                float alpha = lerp(_ShallowColor.a, _DeepColor.a, depthMask);
                alpha = saturate(max(alpha, foam * _FoamColor.a)) * edgeFade;

                col = MixFog(col, IN.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
