using UnityEngine;

/// <summary>
/// 【S4-1】一次性「缩放 + 淡出」小件：给爆炸冲击环这类只有一个 MeshRenderer 的元素用。
/// 生命周期结束自杀；材质按实例复制（因为要单独改颜色）。
/// </summary>
public class FxPulse : MonoBehaviour
{
    public float life = 0.35f;
    public Vector3 fromScale = new Vector3(0.6f, 0.6f, 0.6f);
    public Vector3 toScale = new Vector3(3.6f, 3.6f, 3.6f);
    public Color fromColor = new Color(1f, 0.88f, 0.45f, 0.95f);
    public Color toColor = new Color(1f, 0.35f, 0.08f, 0f);

    float t;
    Material mat;

    void Awake()
    {
        var r = GetComponent<Renderer>();
        if (r != null)
        {
            mat = r.material;                   // 实例化，避免污染共享材质
            if (mat != null && mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", fromColor);
            else if (mat != null) mat.color = fromColor;
        }
        transform.localScale = fromScale;
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, life));
        if (mat != null)
        {
            Color c = Color.Lerp(fromColor, toColor, k);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            else mat.color = c;
        }
        transform.localScale = Vector3.Lerp(fromScale, toScale, k);
        if (t >= life) Destroy(gameObject);
    }
}

/// <summary>【S4-1】爆炸瞬时点光：强度按曲线衰减到 0 后关掉自己。</summary>
public class FxLightPulse : MonoBehaviour
{
    public float life = 0.18f;
    public float peakIntensity = 3.2f;

    float t;
    Light lt;

    void Awake()
    {
        lt = GetComponent<Light>();
        if (lt != null) lt.intensity = peakIntensity;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, life));
        if (lt != null) lt.intensity = peakIntensity * (1f - k) * (1f - k);
        if (t >= life)
        {
            if (lt != null) lt.enabled = false;
            Destroy(this);
        }
    }
}
