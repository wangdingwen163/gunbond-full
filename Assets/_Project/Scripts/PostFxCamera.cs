// GUNBOND · 运行时后处理（挂在 Main Camera 上，Built-in RP，不依赖任何包）
//
// 管线：场景(HDR) → 亮部提取 → 双向模糊(两轮) → 合成
//       合成 = 场景 + Bloom → 曝光 → ACES 色调映射 → 饱和度 → 暗部去饱和/压暗 → 暗角
//
// 参数全部暴露到 Inspector，所以跟着场景一起序列化 —— 每层可以给不同的色调。
using UnityEngine;

[RequireComponent(typeof(Camera))]
[AddComponentMenu("GUNBOND/Post FX")]
public class PostFxCamera : MonoBehaviour
{
    [Header("Bloom")]
    [Range(0f, 3f)] public float threshold = 0.70f;
    [Range(0f, 3f)] public float bloomStrength = 0.95f;

    [Header("色调")]
    [Range(0.2f, 4f)] public float exposure = 1.80f;
    [Range(0f, 2f)] public float saturation = 1.15f;
    [Range(0f, 1f)] public float vignette = 0.42f;

    [Header("背景降对比（暗部去饱和 + 压暗）")]
    [Range(0f, 1f)] public float shadowStart = 0.14f;
    [Range(0.01f, 1f)] public float shadowWidth = 0.34f;
    [Range(0f, 1f)] public float shadowDesat = 0.50f;
    [Range(0f, 1f)] public float shadowDarken = 0.10f;

    [Header("调试")]
    [Tooltip("运行时按快捷键切换后处理开/关（默认 F9）")]
    public bool hotkeyEnabled = true;
    public KeyCode hotkey = KeyCode.F9;
    [Tooltip("取消勾选 = 效果关闭（等价于原样）")]
    public bool effectOn = true;

    Material mat;

    void Update()
    {
        if (hotkeyEnabled && Input.GetKeyDown(hotkey))
        {
            effectOn = !effectOn;
            Debug.Log("[PostFx] 后处理 " + (effectOn ? "开" : "关") + "（按 " + hotkey + " 切换）");
        }
    }

    static readonly int ID_Tex = Shader.PropertyToID("_MainTex");
    static readonly int ID_Bloom = Shader.PropertyToID("_BloomTex");

    void OnDisable()
    {
        if (mat != null) { DestroyImmediate(mat); mat = null; }
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (!effectOn) { Graphics.Blit(src, dst); return; }
        if (mat == null)
        {
            var sh = Shader.Find("GUNBOND/PostFx");
            if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        mat.SetFloat("_Threshold", threshold);
        mat.SetFloat("_BloomStrength", bloomStrength);
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_Saturation", saturation);
        mat.SetFloat("_Vignette", vignette);
        mat.SetFloat("_ShadowStart", shadowStart);
        mat.SetFloat("_ShadowWidth", shadowWidth);
        mat.SetFloat("_ShadowDesat", shadowDesat);
        mat.SetFloat("_ShadowDarken", shadowDarken);

        int w = src.width, h = src.height;
        int bw = Mathf.Max(2, w / 2), bh = Mathf.Max(2, h / 2);
        var a = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
        var b = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);

        Graphics.Blit(src, a, mat, 0);                       // 亮部
        for (int i = 0; i < 2; i++)                          // 两轮模糊 = 更宽的晕
        {
            mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
            Graphics.Blit(a, b, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
            Graphics.Blit(b, a, mat, 2);
        }
        mat.SetTexture(ID_Bloom, a);
        Graphics.Blit(src, dst, mat, 3);                     // 合成

        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
    }
}
