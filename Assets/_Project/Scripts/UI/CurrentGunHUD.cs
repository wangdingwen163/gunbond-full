using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P4-12 ①】当前武器提示：换枪时屏幕中偏下弹一次大字（2.5s），随后收进**左下角常驻**。
///
/// 背景（鼎文原话）：「当前枪提示（2.5s 大字 → 左下角常驻）」。
///   原来换枪只有枪械模型变了，玩家打完一梭子才发现「我手上不是那把」，
///   尤其融合后（30 把）根本记不住自己合出来的是哪把。
///
/// 做法：
///   * 订阅 GunManager.OnWeaponChanged（一次换枪 = 一次提示）
///   * 同一个 Text 两段形态，不做两个对象（避免出现两份残留）：
///       大字：中下 (800, 300)、44px、金色、带描边
///       常驻：左下 (46, 152)、18px、半透明暖白
///   * 2.5s 后 0.35s 内做「缩小 + 移动 + 变色」插值，结束精确落在常驻坐标
///   * 全程 unscaledDeltaTime（换枪可能发生在暂停 / 面板期间）
///   * 第 1 关开场装备默认枪也走同一条路径 → 玩家一开始就知道自己拿的是什么
/// </summary>
public class CurrentGunHUD : MonoBehaviour
{
    static CurrentGunHUD inst;

    Canvas canvas;
    Text label;
    CanvasGroup group;
    string curName = "";

    // 大字形态
    static readonly Vector2 BigPos = new Vector2(800f, 300f);
    const int BigSize = 32;        // 【2026-11-13】44 → 32（鼎文：大字那行整体再小一些）
    static readonly Color BigColor = new Color(1f, 0.878f, 0.596f, 1f);   // (255,224,152)

    // 常驻形态（左下角）
    static readonly Vector2 StayPos = new Vector2(46f, 152f);
    const int StaySize = 16;       // 【2026-11-13 定案】鼎文指定：枪名 16px
    static readonly Color StayColor = new Color(0.86f, 0.84f, 0.79f, 0.92f);

    const float HoldSec = 2.5f;
    const float MoveSec = 0.35f;

    float shownAt = -999f;
    bool settling;
    bool hasShown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { inst = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("CurrentGunHUD");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<CurrentGunHUD>();
    }

    void Awake()
    {
        inst = this;
        GunManager.OnWeaponChanged += OnChanged;
        L.OnChanged += OnLangChanged;   // 【S2-c】切语言后枪名/每发消耗要跟着变
        Build();
    }

    /// <summary>【S2-c】语言变化：按同一套 BuildText 重写，不用重新抽枪。</summary>
    void OnLangChanged()
    {
        if (label == null || string.IsNullOrEmpty(curName)) return;
        label.text = BuildText(BigCostPx);
    }

    void OnDestroy()
    {
        GunManager.OnWeaponChanged -= OnChanged;
        L.OnChanged -= OnLangChanged;
    }

    void Build()
    {
        var cgo = new GameObject("GunHudCanvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 40;               // 压在 HUD(0) 之上、面板(>2500) 之下

        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = UiScaler.Reference;    // 1600x900，与主 HUD 同一坐标系
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = UiScaler.Match;

        group = cgo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        label = new GameObject("GunName", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(cgo.transform, false);
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = StayPos;
        rt.sizeDelta = new Vector2(520f, 40f);

        label.font = CjkFont.Get();
        label.fontSize = BigSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.supportRichText = false;
        label.raycastTarget = false;
        label.color = BigColor;

        var sh = label.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);

        group.alpha = 0f;
    }

    void OnChanged(WeaponDefinition d)
    {
        // 【自证】把收到的事件写进日志，验收时不用猜
        // 【S2-c】这里存**原始中文名**，翻译放在 BuildText 里 —— 否则切回中文时
        //   已经变成英文的 curName 再查表也查不回来。
        string nm = d != null ? d.displayName : "";
        if (string.IsNullOrEmpty(nm))
        {
            group.alpha = 0f;          // 卸枪（DisableAll）→ 常驻也收掉
            curName = "";
            return;
        }
        Show(nm, d.ammoCost);
    }

    // 【2026-11-13 鼎文反馈】"0.1 料"那截字太大、和枪名不成比例（60% × 44px = 26px）。
    //   改：大字阶段 45%（44 → 19.8px）；常驻阶段字号本来就小（18px），副字给 72% 保住可读（13px）。
    //   常驻阶段维持原来的 60%（他没有抱怨那里），只把大字阶段的副字压下去。
    const int BigCostPx = 0;       // 0 = 不打 <size> 标签（沿用 label 字号，与改动前观感一致）
    const int StayCostPx = 12;     // 【鼎文指定】绝对 12px，不再用百分比
    float curCost = -1f;

    /// <summary>【2026-11-13 根治】legacy UI.Text 的富文本 `<size=N%>` **不被支持**，会被静默忽略
    ///   ⇒ 这几年副字其实一直按 label 自己的字号渲染（和枪名一样大）。
    ///   改成绝对像素 `<size=12>`：常驻阶段真 12px。
    ///   costPx <= 0 表示「不打 size 标签」→ 沿用 label 字号（大字阶段保持原样，鼎文说不用改）。</summary>
    string BuildText(int costPx)
    {
        string nm = L.T(curName);
        if (curCost <= 0f) return nm;
        // 【4a C】显示实耗（含全局乘区与节省弹药折扣），与选枪卡一致
        float realCost = (float)CombatUtil.AmmoCost((decimal)curCost);
        string cost = "<color=#9AA0A8>" + L.T("每发 {0} 料", realCost.ToString("0.00")) + "</color>";
        if (costPx > 0) cost = "<size=" + costPx + ">" + cost + "</size>";
        return nm + "    " + cost;
    }

    /// <summary>换枪 → 大字 2.5s → 收到左下角常驻。</summary>
    public void Show(string name, float ammoCost = -1f)
    {
        if (label == null) return;
        curName = name;

        curCost = ammoCost;
        label.text = BuildText(BigCostPx);
        label.supportRichText = ammoCost > 0f;   // 只有带消耗时才开富文本
        label.fontSize = BigSize;
        label.color = BigColor;
        Debug.Log("[GUNHUD] 文案 = " + label.text);   // 【S2-c】自证：中英切换后这一行必须跟着变
        var rt = label.rectTransform;
        rt.anchoredPosition = BigPos;
        rt.sizeDelta = new Vector2(560f, 40f);

        // 【验收】探针每一张图都开着全屏面板（order 2500+），40 层会被整个盖住拍不到。
        //   只在 GB_GUNHUDTEST 演示模式下临时顶到最上层，实战维持 40（在 HUD 之上、面板之下）。
        if (System.Environment.GetEnvironmentVariable("GB_GUNHUDTEST") == "1" && canvas != null)
            canvas.sortingOrder = 9800;

        group.alpha = 1f;
        shownAt = Time.unscaledTime;
        settling = false;
        stayLogged = false;
        hasShown = true;

        Debug.Log("[GUNHUD] 换枪提示 → " + curName
            + (ammoCost > 0f ? ("（每发 " + ammoCost.ToString("0.##") + " 料）") : "")
            + " · 大字 " + BigSize + "px @ " + BigPos + " → " + HoldSec.ToString("F1") + "s 后收到左下角 "
            + StaySize + "px @ " + StayPos);
    }

    bool stayLogged;
    bool hudDumped;

    /// <summary>【取证】GB_HUDDUMP=1：12 秒后把所有含「料 / 枪」的 Text 全打一遍
    ///   —— 名字、字号、世界/屏幕坐标、所在画布。玩家说"没变"时用它定位到底是哪一个文本。</summary>
    void DumpHudTexts()
    {
        if (hudDumped) return;
        if (System.Environment.GetEnvironmentVariable("GB_HUDDUMP") != "1") return;
        if (Time.unscaledTime < 12f) return;
        hudDumped = true;

        // 【判据】同一串字：16px vs <size=12> 包裹，preferredWidth 比值应为 0.75；若为 1.000 说明 tag 被忽略
        {
            var mgo = new GameObject("MeasureTxt", typeof(RectTransform));
            mgo.transform.SetParent(transform, false);
            var mt = mgo.AddComponent<Text>();
            mt.font = label != null ? label.font : CjkFont.Get();
            mt.fontSize = 16;
            mt.supportRichText = true;
            mt.horizontalOverflow = HorizontalWrapMode.Overflow;
            mt.verticalOverflow = VerticalWrapMode.Overflow;
            mt.raycastTarget = false;
            mt.text = "料料料料料料料料";
            float wAbs = mt.preferredWidth;
            mt.text = "<size=12>料料料料料料料料</size>";
            float wTag = mt.preferredWidth;
            Debug.Log("[HUDDUMP] size tag 校验：16px 宽 " + wAbs.ToString("F1") + " · <size=12> 宽 " + wTag.ToString("F1")
                + " · 比值 " + (wAbs > 0f ? (wTag / wAbs).ToString("F3") : "n/a")
                + "（生效应 ≈0.750，被忽略则 =1.000）");
            Destroy(mgo);
        }

        var all = Resources.FindObjectsOfTypeAll<Text>();
        Debug.Log("[HUDDUMP] 共 " + all.Length + " 个 Text，列出含「料/枪」的：");
        for (int i = 0; i < all.Length; i++)
        {
            Text t = all[i];
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            if (t.text.IndexOf("料") < 0 && t.text.IndexOf("枪") < 0) continue;

            var r = t.rectTransform;
            Vector3[] c = new Vector3[4];
            r.GetWorldCorners(c);       // ScreenSpaceOverlay ⇒ 世界坐标即屏幕像素
            Canvas cv = t.canvas;
            Debug.Log("[HUDDUMP] 「" + t.text + "」 font=" + t.fontSize + "px  bestFit=" + t.resizeTextForBestFit
                + "  rect=" + r.rect.width.ToString("F0") + "x" + r.rect.height.ToString("F0")
                + "  screen=(" + c[0].x.ToString("F0") + "," + c[0].y.ToString("F0") + ")-(" + c[2].x.ToString("F0") + "," + c[2].y.ToString("F0") + ")"
                + "  canvas=" + (cv != null ? cv.name + "#" + cv.sortingOrder : "null")
                + "  active=" + t.gameObject.activeInHierarchy);
        }
    }

    void Update()
    {
        DumpHudTexts();
        if (label == null || !hasShown) return;

        // 【验收】GB_GUNHUDTEST=1：直接演示一次（探针不跑真关卡，拿不到换枪事件）
        if (System.Environment.GetEnvironmentVariable("GB_GUNHUDTEST") == "1" && Time.unscaledTime > 3f && Time.unscaledTime - shownAt > 6f)
        {
            Show("穿甲狙击", 2f);
        }

        float e = Time.unscaledTime - shownAt;
        var rt = label.rectTransform;

        if (e <= HoldSec) { settling = false; return; }

        if (!settling)
        {
            settling = true;
            label.text = BuildText(StayCostPx);       // 副字比例随阶段切换（常驻要更清楚些）
            Debug.Log("[GUNHUD] 大字结束 → 收到左下角常驻（" + curName + "）· 副字 "
                + (BigCostPx > 0 ? BigCostPx + "px" : "跟随主字号") + " → " + StayCostPx + "px");
        }

        float k = Mathf.Clamp01((e - HoldSec) / MoveSec);
        float ease = 1f - (1f - k) * (1f - k);

        rt.anchoredPosition = Vector2.Lerp(BigPos, StayPos, ease);
        label.fontSize = Mathf.RoundToInt(Mathf.Lerp(BigSize, StaySize, ease));
        label.color = Color.Lerp(BigColor, StayColor, ease);

        if (k >= 1f)
        {
            rt.anchoredPosition = StayPos;        // 精确落位，不留浮点误差
            label.fontSize = StaySize;
            label.color = StayColor;
            if (!stayLogged)                      // 【验收】落位后打一行真实字号与文本宽，不用猜
            {
                stayLogged = true;
                Debug.Log("[GUNHUD] 常驻落位：枪名 " + label.fontSize + "px · 副字 " + StayCostPx + "px · 文本宽 "
                    + Mathf.RoundToInt(label.preferredWidth) + "px · 位置 " + StayPos);
            }
        }
    }
}
