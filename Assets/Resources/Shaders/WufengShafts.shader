// Slanting shafts of sun in the shade of the trees: marches the view ray through the sun's shadow map and brightens the air
// only where lit and shadowed air lie along the same ray, so open country is not veiled. Drawn once over the scene by
// WufengSunGlow (outdoors only).
Shader "RailwayRenaissance/WufengShafts"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+450" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "WufengLight.hlsl"

            float _AnimeStationDay;
            float _ShaftStrength;

            float4 vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
            #endif
                float3 end = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 eye = _WorldSpaceCameraPos;
                float far = length(end - eye);
                float3 dir = (end - eye) / max(far, 0.001);
                float reach = min(far, 38.0);

                const int Steps = 48;
                float step0 = reach / Steps;
                float jitter = InterleavedGradientNoise(positionCS.xy, 0);
                float lit = 0, dark = 0;
                for (int i = 0; i < Steps; i++)
                {
                    float t = step0 * (i + jitter);
                    float3 p = eye + dir * t;
                    float4 coord = TransformWorldToShadowCoord(p);
                    float sun = (coord.z <= 0.0 || coord.z >= 1.0 || any(coord.xy != saturate(coord.xy))) ? 1.0      // off the map is open sun
                              : SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord.xyz);
                    // the shadow map ends in a hard box: ease into open sun before its edges
                    float2 inside = saturate((0.5 - abs(coord.xy - 0.5)) * 8.0);
                    sun = lerp(1.0, sun, inside.x * inside.y * (1.0 - smoothstep(18.0, 34.0, t)));
                    sun *= lerp(1.0, WufengCloudShade(p), saturate(_WufengStormCloud) * 0.85);
                    float low = exp(-max(p.y - eye.y - 1.0, 0.0) / 5.0);      // the dust that shows a beam hangs low
                    lit += sun * low;
                    dark += (1.0 - sun) * low;
                }
                // lit air shows as a beam only where the same ray also crosses shade (no ratios: they jump at grazing angles)
                float beams = (lit / Steps) * saturate(dark / Steps * 3.5);
                float toward = pow(saturate(dot(dir, _MainLightPosition.xyz) * 0.5 + 0.5), 3.0);
                float rainScatter = pow(saturate(dot(dir, _MainLightPosition.xyz)), 4.0) * saturate(_WufengRainIntensity) * saturate(_WufengSunVisibility) * (lit / Steps);
                float amount = (beams * (0.045 + 0.16 * toward) + rainScatter * 0.085) * saturate(reach / 24.0)
                             * (far > 400.0 ? 0.45 : 1.0);                   // the open sky takes less of the haze
                half3 warm = _MainLightColor.rgb * half3(1.00, 0.898, 0.737);
                return half4(warm * amount * _ShaftStrength * saturate(_AnimeStationDay) * saturate(_WufengSunVisibility), 0);
            }
            ENDHLSL
        }
    }
}
