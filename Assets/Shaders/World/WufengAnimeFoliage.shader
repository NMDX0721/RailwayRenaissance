Shader "Railway/World/AnimeFoliage"
{
    Properties
    {
        _UseVertexColor ("Use Vertex Color", Float) = 0
        _BaseColor ("Sunlit Foliage Color", Color) = (0.28, 0.76, 0.46, 1)
        _ShadowColor ("Anime Cool Shadow Color", Color) = (0.12, 0.36, 0.38, 1)
        _RimColor ("Backlit Rim Color", Color) = (0.72, 0.98, 0.66, 1)
        _WindSpeed ("Wind Speed", Float) = 1.6
        _WindAmp ("Wind Sway Amplitude", Float) = 0.06
        _CelThreshold ("Cel Shading Threshold", Range(-0.5, 0.8)) = 0.12
        _CelSoftness ("Cel Shading Softness", Range(0.02, 0.6)) = 0.24
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float  fogCoord    : TEXCOORD2;
                float  heightFactor: TEXCOORD3;
                half3  vertCol     : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float _UseVertexColor;
                half4 _BaseColor;
                half4 _ShadowColor;
                half4 _RimColor;
                float _WindSpeed;
                float _WindAmp;
                float _CelThreshold;
                float _CelSoftness;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS0 = TransformObjectToWorld(IN.positionOS.xyz);
                float swayMask = _UseVertexColor > 0.5 ? saturate(IN.uv.y) : saturate(IN.positionOS.y);
                float phase = posWS0.x * 0.45 + posWS0.z * 0.37;
                float t = _Time.y * _WindSpeed;
                float3 posOS = IN.positionOS.xyz;
                posOS.x += sin(t + phase) * _WindAmp * swayMask;
                posOS.z += cos(t * 0.85 + phase * 1.3) * _WindAmp * 0.7 * swayMask;

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                OUT.positionHCS = vpi.positionCS;
                OUT.positionWS = vpi.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogCoord = ComputeFogFactor(vpi.positionCS.z);
                OUT.heightFactor = swayMask;
                OUT.vertCol = _UseVertexColor > 0.5 ? IN.color.rgb : half3(1, 1, 1);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);

                // World-space painterly leaf-cluster breakup (breaks smooth clay/balloon look)
                float dappleFine = ValueNoise3D(IN.positionWS * 2.65);
                float dappleBroad = ValueNoise3D(IN.positionWS * 0.62);
                float breakup = (dappleFine * 0.62 + dappleBroad * 0.38) - 0.5;

                // Per-plant organic hue/value variation across neighboring trees/clumps
                float plantSeed = ValueNoise3D(IN.positionWS * 0.18);
                half3 hueShift = lerp(half3(0.88, 0.96, 1.06), half3(1.10, 1.02, 0.86), plantSeed);

                float NdotL = dot(N, L) + breakup * 0.46;
                float cel = smoothstep(_CelThreshold - _CelSoftness, _CelThreshold + _CelSoftness, NdotL);
                cel = saturate(cel + IN.heightFactor * 0.16);

                // Grounding AO at lower base / underside
                float baseAO = lerp(0.76, 1.0, smoothstep(0.0, 0.38, IN.heightFactor));

                half3 lightTint = max(mainLight.color, half3(0.45, 0.55, 0.70));
                half3 litCol = IN.vertCol * _BaseColor.rgb * hueShift * lightTint;
                // Subtle sunlit leaf flecks on lit crown
                litCol *= lerp(0.92, 1.12, smoothstep(0.52, 0.85, dappleFine));
                half3 shdCol = IN.vertCol * _ShadowColor.rgb * (0.75 + 0.25 * lightTint) * baseAO;
                half3 col = lerp(shdCol, litCol * baseAO, cel);

                // Warm backlit Shinkai rim glow + subsurface leaf translucency
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                float sunAlign = saturate(dot(-V, L) * 0.5 + 0.5);
                float backLight = pow(saturate(dot(-V, L)), 3.0) * (0.45 + 0.55 * IN.heightFactor);
                col += _RimColor.rgb * (fresnel * sunAlign * (0.24 + 0.18 * dappleFine) + backLight * 0.34) * lightTint;

                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
