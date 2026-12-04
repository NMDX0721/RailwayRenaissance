// Same as GUI/Text Shader but depth-tested, so world-space signs are hidden by walls and roofs in front of them.
Shader "RR/WorldText"
{
    Properties { _MainTex ("Font Texture", 2D) = "white" {} _Color ("Text Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Lighting Off Cull Off ZWrite Off ZTest LEqual Fog { Mode Off }
        Blend SrcAlpha OneMinusSrcAlpha
        Pass { Color [_Color] SetTexture [_MainTex] { combine primary, texture * primary } }
    }
}
