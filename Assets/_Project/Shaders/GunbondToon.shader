// GUNBOND · 卡通着色器（Built-in RP，自包含，不依赖任何包）
//
// 设计要点：
//   1) 顶点色 = 部件主色（RGB）+ 自发光强度（A）
//      → 一个网格 + 一个材质就能把「身体白、帽子白、眼睛发光、枪深灰」全表达出来
//   2) 两趟渲染：先画外扩描边壳（Cull Front），再画本体
//      → 俯视角下"看得清"的命根子
//   3) 阶梯化光照（Ramp Steps）+ 边缘光（Rim）
//      → 胶偶/玩具质感，不是写实 PBR
//
// 用法：材质上用 GUNBOND/ToonLit，网格顶点色由 ArtGen.cs 生成

Shader "GUNBOND/ToonLit"
{
    Properties
    {
        _Color            ("整体着色", Color) = (1,1,1,1)
        _RampSteps        ("光照阶梯数", Float) = 3
        _RampLow          ("暗部亮度", Range(0,1)) = 0.42
        _RampHigh         ("亮部亮度", Range(0,1)) = 1.0
        _EmissionColor    ("自发光颜色", Color) = (1.6,1.6,1.6,1)
        _EmissionStrength ("自发光强度", Range(0,6)) = 1.6
        _RimColor         ("边缘光颜色", Color) = (1,1,1,1)
        _RimPower         ("边缘光锐度", Range(0.5,8)) = 3.0
        _RimStrength      ("边缘光强度", Range(0,2)) = 0.35
        _OutlineColor     ("描边颜色", Color) = (0.04,0.03,0.09,1)
        _OutlineWidth     ("描边宽度", Range(0,0.15)) = 0.030
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // ================= Pass 1 · 描边（外扩壳，只画背面）=================
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float  _OutlineWidth;
            fixed4 _OutlineColor;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f     { float4 pos : SV_POSITION; };

            v2f vert (appdata v)
            {
                v2f o;
                v.vertex.xyz += normalize(v.normal) * _OutlineWidth;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return _OutlineColor; }
            ENDCG
        }

        // ================= Pass 2 · 本体（阶梯光照 + 自发光 + 边缘光）=================
        Pass
        {
            Name "TOON"
            Cull Back
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _Color;
            float  _RampSteps;
            float  _RampLow;
            float  _RampHigh;
            fixed4 _EmissionColor;
            float  _EmissionStrength;
            fixed4 _RimColor;
            float  _RimPower;
            float  _RimStrength;

            // ---- P4-9: procedural surface detail (breaks the flat "plastic" look) ----
            float Hash31(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float VNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos        : SV_POSITION;
                float3 worldNormal: TEXCOORD0;
                float3 worldPos   : TEXCOORD1;
                fixed4 color      : TEXCOORD2;
                SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos         = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos    = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color       = v.color;
                TRANSFER_SHADOW(o)
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float  ndl = saturate(dot(n, l));

                // —— 阶梯化（卡通的关键）——
                float steps = max(1.0, _RampSteps);
                float ramp  = floor(ndl * steps) / steps;
                float atten = SHADOW_ATTENUATION(i);
                ramp = lerp(_RampLow, _RampHigh, ramp * atten);

                // —— 假环境光：朝上的面更亮，给一点体积感 ——
                float amb = 0.18 + 0.28 * saturate(n.y);
                float lum = saturate(ramp * 0.86 + amb);

                fixed3 base = i.color.rgb * _Color.rgb * lum;

                // ---- P4-9: two-octave world-space mottling, +-10% albedo ----
                float3 np = i.worldPos * 0.35;
                float nA = VNoise(np);
                float nB = VNoise(np * 3.7 + 11.0);
                float detail = (nA * 0.6 + nB * 0.4) * 2.0 - 1.0;
                base *= (1.0 + detail * 0.10);

                // —— 自发光：顶点色 alpha 当发光遮罩 ——
                base += i.color.rgb * _EmissionColor.rgb * (i.color.a * _EmissionStrength);

                // —— 边缘光：把小体积从暗背景里"拎"出来 ——
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float  rim = pow(1.0 - saturate(dot(n, viewDir)), _RimPower);
                base += _RimColor.rgb * rim * _RimStrength;

                fixed4 c = fixed4(base, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
