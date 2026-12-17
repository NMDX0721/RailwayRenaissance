Shader "RailwayRenaissance/CabWindshieldWeather"
{
    Properties
    {
        _RainIntensity ("Rain Intensity", Range(0, 1)) = 0
        _SnowIntensity ("Snow Intensity", Range(0, 1)) = 0
        _FrostAmount ("Frost Amount", Range(0, 1)) = 0
        _TrainSpeed ("Train Speed Mps", Float) = 0
        _WiperAngle ("Wiper Angle Rad", Float) = 0
        _WiperPivot ("Wiper Pivot UV", Vector) = (0.5, -0.15, 0, 0)
        _WiperLength ("Wiper Length", Float) = 1.05
        _WiperSpan ("Wiper Blade HalfWidth Rad", Float) = 0.08
        _Aspect ("Aspect Ratio W/H", Float) = 1.85
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+15" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _RainIntensity;
                float _SnowIntensity;
                float _FrostAmount;
                float _TrainSpeed;
                float _WiperAngle;
                float4 _WiperPivot;
                float _WiperLength;
                float _WiperSpan;
                float _Aspect;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;

                // 极坐标刮雨器扇形清扫遮罩（经宽高比校正）
                float2 delta = uv - _WiperPivot.xy;
                delta.x *= _Aspect;
                float rad = length(delta);
                float ang = atan2(delta.y, delta.x) - 1.5707963; // 0 为正上方

                float inSweep = step(rad, _WiperLength) * step(0.14, rad) * step(abs(ang), 1.05);
                float bladeDist = abs(ang - _WiperAngle);
                float bladeLine = (1.0 - smoothstep(0.012, _WiperSpan * 0.55, bladeDist)) * inSweep;

                // 清扫尾迹：越靠近刮片当前位置越干净，随着时间再次积水
                float trailClear = (1.0 - smoothstep(0.04, 0.78, bladeDist)) * inSweep;

                // 边缘结霜（低温暴雪，刮雨器扇区保持清晰）
                float edge = max(abs(uv.x - 0.5) * 2.0, abs(uv.y - 0.5) * 2.0);
                float frost = smoothstep(0.45, 0.98, edge) * _FrostAmount * (1.0 - trailClear * 0.90);

                // 重力下滑雨滴 + 随车速向两侧吹偏的流线
                float speedSkew = clamp(_TrainSpeed * 0.025, -0.4, 0.4);
                float2 ruv = float2(uv.x * 22.0 + (uv.y - 0.5) * speedSkew * 8.0, uv.y * 12.0 + _Time.y * (0.55 + _RainIntensity * 0.8));
                float2 cell = floor(ruv);
                float2 f = frac(ruv) - 0.5;
                float rnd = Hash21(cell);
                float dropY = sin(_Time.y * (1.8 + rnd) + rnd * 6.28) * 0.28;
                float dDrop = length(float2(f.x, (f.y - dropY) * 0.45));
                float drop = (1.0 - smoothstep(0.14, 0.30, dDrop)) * step(0.38, rnd) * _RainIntensity * (1.0 - trailClear * 0.92);
                float dropRim = (smoothstep(0.10, 0.20, dDrop) - smoothstep(0.20, 0.32, dDrop)) * step(0.38, rnd) * _RainIntensity * (1.0 - trailClear * 0.92);

                // 雨刮片金属暗条与雨滴亮边
                half3 col = lerp(half3(0.80h, 0.90h, 1.00h), half3(0.96h, 0.98h, 1.0h), frost);
                col += half3(0.25h, 0.30h, 0.35h) * dropRim;
                col = lerp(col, half3(0.08h, 0.10h, 0.12h), bladeLine * 0.88h);

                float alpha = saturate(drop * 0.68 + dropRim * 0.45 + frost * 0.68 + bladeLine * 0.88 + _RainIntensity * 0.12 * (1.0 - trailClear * 0.85));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
