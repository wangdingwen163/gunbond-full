// GUNBOND · 自写后处理（Built-in RP，不依赖任何包）
// 四个 Pass：
//   Pass 0 亮部提取（阈值 + 软膝）
//   Pass 1 高斯模糊（水平）
//   Pass 2 高斯模糊（垂直）
//   Pass 3 合成：场景 + Bloom → 曝光 → ACES 色调映射 → 暗角
Shader "GUNBOND/PostFx"
{
    Properties
    {
        _MainTex     ("", 2D) = "white" {}
        _BloomTex    ("", 2D) = "black" {}
        _Threshold   ("亮部阈值", Float) = 0.85
        _BloomStrength("Bloom 强度", Float) = 1.10
        _Exposure    ("曝光", Float) = 1.15
        _Vignette    ("暗角", Float) = 0.42
        _Saturation  ("饱和度", Float) = 1.10
        _ShadowStart ("暗部起点", Float) = 0.34
        _ShadowWidth ("暗部过渡宽", Float) = 0.34
        _ShadowDesat ("暗部去饱", Float) = 0.85
        _ShadowDarken("暗部压暗", Float) = 0.24
        _BlurDir     ("", Vector) = (1,0,0,0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // ---------- Pass 0 · 亮部提取 ----------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragT
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Threshold;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 fragT(v2f i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb;
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                float k = max(0.0, l - _Threshold) / max(l, 1e-4);
                return fixed4(c * k, 1.0);
            }
            ENDCG
        }

        // ---------- Pass 1/2 · 高斯模糊（方向由 _BlurDir 决定）----------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragB
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _BlurDir;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 fragB(v2f i) : SV_Target
            {
                float2 d = _BlurDir.xy * _MainTex_TexelSize.xy;
                fixed3 s = tex2D(_MainTex, i.uv).rgb * 0.227027;
                s += tex2D(_MainTex, i.uv + d * 1.3846).rgb * 0.316216;
                s += tex2D(_MainTex, i.uv - d * 1.3846).rgb * 0.316216;
                s += tex2D(_MainTex, i.uv + d * 3.2308).rgb * 0.070270;
                s += tex2D(_MainTex, i.uv - d * 3.2308).rgb * 0.070270;
                return fixed4(s, 1.0);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragB
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _BlurDir;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 fragB(v2f i) : SV_Target
            {
                float2 d = _BlurDir.xy * _MainTex_TexelSize.xy;
                fixed3 s = tex2D(_MainTex, i.uv).rgb * 0.227027;
                s += tex2D(_MainTex, i.uv + d * 1.3846).rgb * 0.316216;
                s += tex2D(_MainTex, i.uv - d * 1.3846).rgb * 0.316216;
                s += tex2D(_MainTex, i.uv + d * 3.2308).rgb * 0.070270;
                s += tex2D(_MainTex, i.uv - d * 3.2308).rgb * 0.070270;
                return fixed4(s, 1.0);
            }
            ENDCG
        }

        // ---------- Pass 3 · 合成 ----------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragC
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _BloomTex;
            float _BloomStrength, _Exposure, _Vignette, _Saturation;
            float _ShadowStart, _ShadowWidth, _ShadowDesat, _ShadowDarken;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

            float3 ACESFilm(float3 x)
            {
                float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            fixed4 fragC(v2f i) : SV_Target
            {
                float3 scene = tex2D(_MainTex, i.uv).rgb;
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                float3 c = scene + bloom * _BloomStrength;
                c *= _Exposure;
                c = ACESFilm(c);
                float g = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(g.xxx, c, _Saturation);

                // 暗部去饱和 + 压暗：背景降对比，亮主体不受影响
                float ll = dot(c, float3(0.2126, 0.7152, 0.0722));
                float k = saturate((ll - _ShadowStart) / max(_ShadowWidth, 1e-4));
                float3 gray = ll.xxx * (1.0 - _ShadowDarken);
                c = lerp(lerp(c, gray, _ShadowDesat), c, k);

                float2 dv = i.uv - 0.5;
                c *= saturate(1.0 - _Vignette * dot(dv, dv) * 2.4);
                return fixed4(saturate(c), 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
