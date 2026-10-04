using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-C4】局内调试面板（仅开发用，随游戏一起跑）。
///   F1 显示/隐藏 · F2 材料 +50 · F3 无敌开关 · F4 秒杀全部敌人
///
/// 目的：像「攒够材料 → 合成 30 条武器」这种玩法，靠手玩验证太慢
///       （材料收支是净负的，详见 KNOWN_ISSUES）；有了它几秒就能验到
///       合成 / 霜冻 / 噬血 / 爆裂。
/// 顺带把布局诊断值（画布宽 / 缩放 / 卡片间距）打到面板上 —— 
///       UI 再出界时一眼就能看出是哪一层的问题。
/// </summary>
public class DebugPanel : MonoBehaviour
{
    public static DebugPanel instance;

    /// <summary>无敌：PlayerHealth.takedamage 会直接返回。</summary>
    public static bool GodMode;

    bool visible = true;
    bool built;
    GameObject root;
    Text label;
    Font font;
    Sprite white;

    float fps;
    float fpsAccum;
    int fpsFrames;

    string toast = "";
    float toastUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        GodMode = false;
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("DebugPanel");
        instance = go.AddComponent<DebugPanel>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    void Update()
    {
        fpsAccum += Time.unscaledDeltaTime;
        fpsFrames++;
        if (fpsAccum >= 0.5f)
        {
            fps = fpsFrames / fpsAccum;
            fpsAccum = 0f;
            fpsFrames = 0;
        }

        if (Input.GetKeyDown(KeyCode.F1))
        {
            visible = !visible;
            if (root != null)
                root.SetActive(visible);
        }
        if (Input.GetKeyDown(KeyCode.F2))
        {
            MaterialWallet.mat += 50;
            Toast("材料 +50 → " + (long)MaterialWallet.mat);
        }
        if (Input.GetKeyDown(KeyCode.F3))
        {
            GodMode = !GodMode;
            Toast("无敌 " + (GodMode ? "开" : "关"));
        }
        if (Input.GetKeyDown(KeyCode.F4))
            KillAll();
        if (Input.GetKeyDown(KeyCode.F6))
            CycleFxScale();

        if (!built)
            TryBuild();
        if (!visible || root == null)
            return;
        Refresh();
    }

    void TryBuild()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return;

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        root = new GameObject("DebugPanelRoot", typeof(RectTransform));
        root.layer = 5;
        root.transform.SetParent(canvas.transform, false);

        // 自己带一个嵌套 Canvas，盖在所有面板之上（包括枪械选择面板）
        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 900;

        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(12f, -12f);
        rt.sizeDelta = new Vector2(420f, 270f);

        var bg = root.AddComponent<Image>();
        bg.sprite = white;
        bg.color = new Color(0f, 0f, 0f, 0.62f);
        bg.raycastTarget = false;   // 绝不抢点击

        var go = new GameObject("T", typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(root.transform, false);
        label = go.AddComponent<Text>();
        label.font = font;
        label.fontSize = 16;
        label.color = new Color(0.72f, 1f, 0.78f);
        label.alignment = TextAnchor.UpperLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        var lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.offsetMin = new Vector2(10f, 8f);
        lrt.offsetMax = new Vector2(-10f, -8f);

        root.SetActive(visible);
        built = true;
    }

    void Refresh()
    {
        var sb = new StringBuilder();
        sb.AppendLine("── GUNBOND 调试 · F1 隐藏 ──");
        sb.AppendLine("F2 材料+50  F3 无敌  F4 秒杀  F6 特效强度");
        sb.AppendLine();
        sb.AppendLine("材料      " + (long)MaterialWallet.mat);
        sb.AppendLine("时间缩放  " + Time.timeScale.ToString("0.00"));
        sb.AppendLine("FPS       " + fps.ToString("0"));
        sb.AppendLine();
        sb.AppendLine("画布宽    " + GunSelectUI.DebugCanvasWidth.ToString("0") + "  (设计 1600)");
        sb.AppendLine("布局缩放  " + GunSelectUI.DebugRowScale.ToString("0.000"));
        sb.AppendLine("开局卡行  " + GunSelectUI.DebugLayoutFirst);
        sb.AppendLine("合成卡行  " + GunSelectUI.DebugLayoutFusion);
        sb.AppendLine();
        sb.AppendLine("活敌人    " + AliveEnemyCount());
        sb.AppendLine("无敌      " + (GodMode ? "开" : "关"));
        sb.AppendLine("特效强度  " + FxScale.value.ToString("0.00") + "   [F6]");
        if (Time.unscaledTime < toastUntil)
        {
            sb.AppendLine();
            sb.Append("★ " + toast);
        }
        label.text = sb.ToString();
    }

    static int AliveEnemyCount()
    {
        var list = FindObjectsOfType<EnemyHealth>();
        int n = 0;
        for (int i = 0; i < list.Length; i++)
            if (list[i] != null && !list[i].isdead)
                n++;
        return n;
    }

    void KillAll()
    {
        var list = FindObjectsOfType<EnemyHealth>();
        int n = 0;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null || list[i].isdead)
                continue;
            list[i].takedamage(99999, list[i].transform.position);
            n++;
        }
        Toast("秒杀 " + n + " 只敌人");
    }

    void Toast(string s)
    {
        toast = s;
        toastUntil = Time.unscaledTime + 1.5f;
    }

    /// <summary>【P2-C5】F6 循环特效强度档位，场景里已存在的粒子立即跟着变。</summary>
    void CycleFxScale()
    {
        float[] st = FxScale.Steps;
        int next = 0;
        for (int i = 0; i < st.Length; i++)
        {
            if (Mathf.Abs(st[i] - FxScale.value) < 0.001f)
            {
                next = (i + 1) % st.Length;
                break;
            }
        }
        FxScale.SetValue(st[next]);
        Toast("特效强度 " + FxScale.value.ToString("0.00"));
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
