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

    /// <summary>【P2.5-83 · S6-1】调试面板只允许出现在「编辑器」或「开发版 build」里。
    ///   Release 包（BuildScript 默认走 Release）连 GameObject 都不建 ——
    ///   玩家不该在正式版里看到 F1/F2/F3/F4 那套东西。</summary>
    public static bool Allowed
    {
        get { return Application.isEditor || Debug.isDebugBuild; }
    }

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

    // 【P2-C5】UI 出界自查
    string hudAudit = "(待检测)";
    float hudAuditAt;
    string lastAuditSig = "";
    string lastSizeSig = "";   // 【P2-C2 事故】尺寸非法清单的签名（变了才打日志）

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
        if (!Allowed)   // 【P2.5-83】Release 包不建调试面板
            return;
        var go = new GameObject("DebugPanel");
        instance = go.AddComponent<DebugPanel>();
    }

    void Awake()
    {
        if (!Allowed)   // 【P2.5-83】兜底：万一被别处挂上，也自己销毁
        {
            Destroy(gameObject);
            return;
        }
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
            Debug.Log("[DebugPanel] 面板 " + (visible ? "开" : "关"));
        }
        if (Input.GetKeyDown(KeyCode.F2))
        {
            MaterialWallet.mat += 50;
            Debug.Log("[DebugPanel] 材料 +50 → " + (long)MaterialWallet.mat);
            Toast("材料 +50 → " + (long)MaterialWallet.mat);
        }
        if (Input.GetKeyDown(KeyCode.F3))
        {
            GodMode = !GodMode;
            Debug.Log("[DebugPanel] 无敌 " + (GodMode ? "开" : "关"));
            Toast("无敌 " + (GodMode ? "开" : "关"));
        }
        if (Input.GetKeyDown(KeyCode.F4))
            KillAll();

        // 【P3-10】难度分档热切换：F5 循环 保守 -> 中 -> 激进
        if (Input.GetKeyDown(KeyCode.F5))
        {
            LevelDirector ldl = LevelDirector.instance;
            if (ldl == null) Toast("找不到 LevelDirector");
            else
            {
                int next = (ldl.difficultyTier + 1) % 3;
                ldl.ApplyDifficultyTier(next);
                Toast("难度 = " + LevelDirector.TierName(next)
                    + "（敌人 x" + LevelDirector.TierEnemySpeed[next].ToString("F2")
                    + " / 波间 " + LevelDirector.TierPrepareTime[next].ToString("F1") + "s）");
            }
        }

        // 【P2-C5】F6 在部分笔记本上被 Fn 锁成媒体键 → 同时支持 - = [ ] 和小键盘
        //   更清爽：[ / - / 小键盘- / F6    更明显：] / = / 小键盘+    复位：0
        if (Input.GetKeyDown(KeyCode.F6)
            || Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.LeftBracket)
            || Input.GetKeyDown(KeyCode.KeypadMinus))
            FxScaleStep(1);
        if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.RightBracket)
            || Input.GetKeyDown(KeyCode.KeypadPlus))
            FxScaleStep(-1);
        if (Input.GetKeyDown(KeyCode.Alpha0))
        {
            FxScale.SetValue(0.35f);
            Debug.Log("[DebugPanel] 特效强度复位 0.35");
            Toast("特效强度复位 0.35");
        }
        // 【P2-C5c】爆炸单独调：8 更清爽 / 9 更明显
        if (Input.GetKeyDown(KeyCode.Alpha8))
            FxExplosionStep(-1);
        if (Input.GetKeyDown(KeyCode.Alpha9))
            FxExplosionStep(1);

        if (!built)
            TryBuild();
        if (!visible || root == null)
            return;
        UpdateHudAudit();
        Refresh();
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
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
        rt.sizeDelta = new Vector2(470f, 470f);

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
        sb.AppendLine("F2 材料+50  F3 无敌  F4 秒杀");
        sb.AppendLine("特效：F6 循环 / [ - 更清爽 / ] = 更明显 / 0 复位");
        sb.AppendLine("爆炸：8 更清爽 / 9 更明显");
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
        sb.AppendLine("特效强度  " + FxScale.value.ToString("0.00") + "   [F6/[/]]");
        sb.AppendLine("爆炸系数  " + FxScale.explosionExtra.ToString("0.000") + "   [8/9]  有效 "
                      + (FxScale.value * FxScale.explosionExtra).ToString("0.000"));
        sb.AppendLine();
        sb.AppendLine("── UI 出界自查（每 0.5s 刷）──");
        sb.Append(hudAudit);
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
        Debug.Log("[DebugPanel] 秒杀 " + n + " 只敌人");
        Toast("秒杀 " + n + " 只敌人");
    }

    /// <summary>
    /// 【P2-C5】UI 出界自查：把场景里所有 UI 元素的四角换算成屏幕像素，
    /// 超出 [0, Screen.width] x [0, Screen.height] 的全列出来。
    /// 这样「看不到某个按钮」不用猜，面板上直接给出坐标。
    /// </summary>
    void UpdateHudAudit()
    {
        if (Time.unscaledTime < hudAuditAt)
            return;
        hudAuditAt = Time.unscaledTime + 0.5f;

        var all = FindObjectsOfType<RectTransform>(true);
        var sb = new StringBuilder();
        var sig = new StringBuilder();
        int bad = 0;
        var sizeSb = new StringBuilder();
        var sizeSig = new StringBuilder();
        int badSize = 0;
        var corners = new Vector3[4];
        for (int i = 0; i < all.Length; i++)
        {
            RectTransform rt = all[i];
            if (rt == null || !rt.gameObject.activeInHierarchy)
                continue;
            if (rt.GetComponentInParent<Canvas>() == null)
                continue;

            rt.GetWorldCorners(corners);
            float minX = corners[0].x, minY = corners[0].y, maxX = corners[2].x, maxY = corners[2].y;

            // 【P2-C2 事故】尺寸非法必须**先于**下面的 min/max 判断检查。
            //   原因：负宽矩形的 minX > maxX → (maxX-minX) 为负 → 被当成"太小"直接 continue，
            //   于是"文字竖着铺满屏幕"这种灾难在自查里**完全看不见**（鼎文实测到）。
            //   Text 在 Wrap 模式下装在非正宽度里会每个字折一行 —— 比出界严重得多。
            if (rt.rect.width <= 0.01f || rt.rect.height <= 0.01f)
            {
                if (rt.GetComponent<Text>() != null || rt.GetComponent<Image>() != null)
                {
                    sizeSig.Append(rt.name).Append('|');
                    if (badSize < 4)
                        sizeSb.AppendLine("  !! " + rt.name + "  尺寸 "
                            + rt.rect.width.ToString("0.#") + "x" + rt.rect.height.ToString("0.#"));
                    badSize++;
                }
                continue;
            }

            if (maxX - minX < 2f || maxY - minY < 2f)
                continue;
            if (minX < -1f || minY < -1f || maxX > Screen.width + 1f || maxY > Screen.height + 1f)
            {
                sig.Append(rt.name).Append('|');
                if (bad < 4)
                    sb.AppendLine("  ! " + rt.name + "  x" + minX.ToString("0") + ".." + maxX.ToString("0")
                                  + "  y" + minY.ToString("0") + ".." + maxY.ToString("0"));
                bad++;
            }
        }

        hudAudit = "屏 " + Screen.width + "x" + Screen.height + "\n"
                   + (bad == 0
                        ? "  (无 UI 出界)"
                        : sb.ToString() + (bad > 4 ? "  …共 " + bad + " 个" : ""))
                   + (badSize == 0 ? "" : ("\n  ⚠ 尺寸非法 " + badSize + " 个\n" + sizeSb.ToString()));

        // 【P2-C2】尺寸非法优先报（它比出界严重：文字会每字折一行，看起来像整个 UI 崩了）
        string ssz = sizeSig.ToString();
        if (badSize > 0 && ssz != lastSizeSig)
        {
            lastSizeSig = ssz;
            Debug.LogError("[DebugPanel] ⚠ UI 尺寸非法 " + badSize
                + " 个 —— 文字会每字折一行糊满屏幕！\n" + sizeSb.ToString());
        }
        else if (badSize == 0 && lastSizeSig.Length > 0)
        {
            lastSizeSig = "";
            Debug.Log("[DebugPanel] UI 尺寸已全部合法");
        }

        // 【P2-C5】同一份清单同时打 Console（只在变化时打）——
        //   这样鼎文可以直接复制文本给我，不用辛苦读面板
        string s = sig.ToString();
        if (bad > 0 && s != lastAuditSig)
        {
            lastAuditSig = s;
            Debug.Log("[DebugPanel] UI 出界 " + bad + " 个（参考）\n" + sb.ToString());
        }
        else if (bad == 0 && lastAuditSig.Length > 0)
        {
            lastAuditSig = "";
            Debug.Log("[DebugPanel] UI 出界已全部回到屏内");
        }
    }

    void Toast(string s)
    {
        toast = s;
        toastUntil = Time.unscaledTime + 1.5f;
    }

    /// <summary>【P2-C5c】只调爆炸系数（不动普通枪口）。dir<0 更清爽。</summary>
    void FxExplosionStep(int dir)
    {
        float next = Mathf.Clamp(FxScale.explosionExtra * (dir > 0 ? 1.4f : 0.7f), 0.02f, 1f);
        FxScale.explosionExtra = next;
        Debug.Log("[DebugPanel] 爆炸系数 → " + next.ToString("0.000") + "（有效 " + (FxScale.value * next).ToString("0.000") + "）");
        Toast("爆炸系数 " + next.ToString("0.000"));
    }

    /// <summary>【P2-C5】dir>0 = 更清爽，dir<0 = 更明显。同时写 Console 便于确认按键真生效。</summary>
    void FxScaleStep(int dir)
    {
        float[] st = FxScale.Steps;
        int idx = 0;
        float best = float.MaxValue;
        for (int i = 0; i < st.Length; i++)
        {
            float d = Mathf.Abs(st[i] - FxScale.value);
            if (d < best)
            {
                best = d;
                idx = i;
            }
        }
        int next = Mathf.Clamp(idx + (dir > 0 ? 1 : -1), 0, st.Length - 1);
        FxScale.SetValue(st[next]);
        Debug.Log("[DebugPanel] 特效强度 → " + FxScale.value.ToString("0.00"));
        Toast("特效强度 " + FxScale.value.ToString("0.00"));
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
