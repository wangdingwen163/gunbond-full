// GUNBOND · 地面标记（贴花式）
//
// 为什么不用 Unlit/Color：Unlit 是「满亮度直给」，深色地板上看起来像在**发光**；
//   而且 ZTest LEqual + 被更高的地砖/道具挡住 → 环被切成扇形/折角。
//
// 这里：半透明 + 不写深度 + 不测深度（永远整圈可见），颜色由 _Color 给。
Shader "GUNBOND/GroundMark"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.82, 0.18, 0.55)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
    FallBack Off
}
