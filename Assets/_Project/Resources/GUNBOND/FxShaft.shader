Shader "GUNBOND/FxShaft"
{
    // 【P4-4 · 二轮】光柱专用：**Cull Back**。
    //   踩过的坑：用 Cull Off 的加色管，近壁+远壁各画一层，再叠上相邻光柱 → 直接刷成白墙（实测 >140 亮度像素占 34%）。
    //   背面剔除后只剩朝向相机的一半，强度砍半，边缘也自然。
    Properties
    {
        _MainTex ("Grad", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color * i.color;
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
