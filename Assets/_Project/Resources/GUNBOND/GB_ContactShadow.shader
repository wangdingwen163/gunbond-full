// P4-9 接触阴影（blob shadow）用：纯黑半透明贴片，按贴图 alpha 做柔和衰减
// 用途：俯视相机下给角色/敌人/道具脚下补一层「接地暗部」，消除悬浮感
// 放在 Resources 下 → Resources.Load 可保证打进包里（不靠 Always Included Shaders）
Shader "GUNBOND/ContactShadow"
{
    Properties
    {
        _MainTex ("Shadow (alpha)", 2D) = "white" {}
        _Color ("Tint (rgb) / Opacity (a)", Color) = (0, 0, 0, 0.55)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-100" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).a * _Color.a;
                return fixed4(_Color.rgb, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
