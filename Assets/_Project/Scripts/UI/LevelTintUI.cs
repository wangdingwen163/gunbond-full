using UnityEngine;
using UnityEngine.UI;

/// <summary>【2026-10-31 · P4-4 · 2b】层色温滤镜。
///
/// 为什么不用「只调环境光」：实测五层的平均亮度 / R−B 几乎一模一样
/// （56.8/56.4/56.9/56.8/56.8 ｜ R−B 2.9/2.6/3.2/3.2/4.5）——
/// 因为地面亮度由 KeyLight（1.28）主导，环境光只占一小部分，乘色几乎看不出来。
///
/// 所以改用**一层全屏淡色遮罩**（UI Image，alpha 很低）：
///   · 不碰材质 / 不碰灯光 / 不碰 PostFx（P4-9 冻结基线原样保留）
///   · sortingOrder 低于 HUD（20），只盖 3D 画面，不盖文字
///   · 非战斗（菜单 / 结算 / 暂停）自动淡出为 0
/// </summary>
[DisallowMultipleComponent]
public class LevelTintUI : MonoBehaviour
{
    public static LevelTintUI instance;

    static readonly int SortingOrder = 10;

    Image img;
    Color target = new Color(1f, 1f, 1f, 0f);
    float curA;

    public static void Apply(Color tint, float alpha)
    {
        Ensure();
        if (instance == null) return;
        Color c = new Color(Mathf.Clamp01(tint.r), Mathf.Clamp01(tint.g), Mathf.Clamp01(tint.b), Mathf.Clamp01(alpha));
        instance.target = c;
    }

    public static void Clear()
    {
        if (instance != null) instance.target = new Color(1f, 1f, 1f, 0f);
    }

    static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("LevelTintUI");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        go.AddComponent<CanvasScaler>();
        instance = go.AddComponent<LevelTintUI>();
    }

    void Awake()
    {
        instance = this;
        var child = new GameObject("wash");
        child.transform.SetParent(transform, false);
        img = child.AddComponent<Image>();
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    void Update()
    {
        bool inRun = GameManager.State == GameState.Playing
                     && !PauseMenu.isOpen && !ResultScreenUI.isOpen
                     && !CoverUI.IsShowing && !GunSelectUI.IsShowing;
        float wantA = inRun ? target.a : 0f;
        curA = Mathf.MoveTowards(curA, wantA, Time.unscaledDeltaTime * 0.8f);   // ~1.2s 淡入淡出
        if (img != null)
            img.color = new Color(target.r, target.g, target.b, curA);
    }
}
